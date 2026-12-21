using System.ComponentModel;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Unravel.App.Rendering;
using Unravel.App.Services;
using Unravel.App.Views;
using Unravel.Core;
using Unravel.Core.Data;
using Unravel.Core.Search;
using Unravel.Core.Speech;

namespace Unravel.App;

public sealed record NavState(int Id, string? ArrivedFrom = null, string? ArrivedLabel = null, string? Banner = null, string? Page = null);

public partial class MainWindow : Window
{
    private readonly Stack<NavState> _back = new();
    private readonly Stack<NavState> _forward = new();
    private NavState? _current;
    private EntryData? _entry;
    private RenderedEntry? _rendered;
    private EntryRenderer? _renderer;
    private readonly DispatcherTimer _suggestTimer;
    private CancellationTokenSource? _suggestCts;
    private GlobalLookup? _lookup;
    private TrayIcon? _tray;
    private QuickLookupWindow? _quick;
    private bool _exiting;
    private bool _trayHintShown;
    private Rect _restoreBounds;
    private string? _pendingPage;

    public bool IndexReady => AppServices.Search != null;
    public EntryData? CurrentEntry => _entry;
    public RenderedEntry? CurrentRendered => _rendered;
    public FlowDocumentScrollViewer ReadingViewer => Viewer;
    public GlobalLookup? Lookup => _lookup;
    public event Action? EntryShown;

    public MainWindow()
    {
        InitializeComponent();
        _suggestTimer = new DispatcherTimer(TimeSpan.FromMilliseconds(110), DispatcherPriority.Input, async (_, _) => await UpdateSuggestionsAsync(), Dispatcher);
        _suggestTimer.Stop();
        SourceInitialized += (_, _) => WindowHelper.EnableWorkAreaMaximize(this);
        Loaded += OnLoaded;
        Viewer.SizeChanged += (_, _) => Dispatcher.BeginInvoke(UpdateAdaptiveLayout, DispatcherPriority.Background);
        Closing += OnClosing;
        StateChanged += (_, _) => UpdateMaximizeGlyph();
        PreviewKeyDown += OnPreviewKeyDown;
        RestorePlacement();
    }

    // ================================================================== start-up

    private void RestorePlacement()
    {
        var s = AppServices.Settings;
        var ws = s.CompactMode ? s.CompactWindow : s.Window;
        var primary = SystemParameters.WorkArea;
        var size = s.CompactMode ? new Size(Math.Min(640, primary.Width * 0.9), Math.Min(720, primary.Height * 0.9)) : WindowHelper.DefaultSize(primary);
        Width = !double.IsNaN(ws.Width) ? ws.Width : size.Width;
        Height = !double.IsNaN(ws.Height) ? ws.Height : size.Height;
        if (!double.IsNaN(ws.Left) && !double.IsNaN(ws.Top))
        {
            Left = ws.Left;
            Top = ws.Top;
            WindowStartupLocation = WindowStartupLocation.Manual;
        }
        else
        {
            Left = primary.Left + (primary.Width - Width) / 2;
            Top = primary.Top + (primary.Height - Height) / 2;
            WindowStartupLocation = WindowStartupLocation.Manual;
        }
        Width = Math.Min(Width, primary.Width);
        Height = Math.Min(Height, primary.Height);
        Topmost = s.AlwaysOnTop;
        TopmostButton.IsChecked = s.AlwaysOnTop;
    }

    private void EnsureOnScreen()
    {
        var r = new Rect(Left, Top, Width, Height);
        if (!WindowHelper.IsOnScreen(this, r))
        {
            var wa = SystemParameters.WorkArea;
            var size = WindowHelper.DefaultSize(wa);
            Width = size.Width;
            Height = size.Height;
            Left = wa.Left + (wa.Width - Width) / 2;
            Top = wa.Top + (wa.Height - Height) / 2;
        }
        else
        {
            // keep the whole window inside the monitor it is on
            var wa = WindowHelper.WorkAreaAt(this, new Point(Left + Width / 2, Top + Height / 2));
            Width = Math.Min(Width, wa.Width);
            Height = Math.Min(Height, wa.Height);
            Left = Math.Max(wa.Left, Math.Min(Left, wa.Right - Width));
            Top = Math.Max(wa.Top, Math.Min(Top, wa.Bottom - Height));
        }
        if (AppServices.Settings.Window.Maximized && !AppServices.Settings.CompactMode) WindowState = WindowState.Maximized;
    }

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        EnsureOnScreen();
        ApplyAppearance();
        ApplyCompact(AppServices.Settings.CompactMode, save: false);
        UpdateNavButtons();
        if (AppServices.Dictionary == null)
        {
            ShowMessage("The dictionary database could not be opened",
                (AppServices.DictionaryError ?? "The file is missing.") + "\nReinstall Unravel or restore the database through Menu → Check for updates.");
            SetStatus("Dictionary not available");
            return;
        }
        ShowMessage("Unravel", "Loading the dictionary index…");
        SetStatus("Loading…");
        await Task.Run(AppServices.LoadSearchIndex);
        _renderer = null;
        SetupLookup();
        SetupTray();
        var info = AppServices.Dictionary.Info;
        SetStatus($"{info.Headwords:N0} headwords · database {info.DbVersion} · works offline");
        SearchHint.Visibility = Visibility.Visible;
        if (_pendingPage != null) { var p = _pendingPage; _pendingPage = null; await NavigateAsync(p); }
        else await ShowWordOfTheDayAsync();
        SearchBox.Focus();
        App.Current.NotifyStartupComplete();
        if (!App.Current.IsSelfTest && !App.Current.IsDemo) _ = RunAutomaticUpdateCheckAsync(TimeSpan.FromSeconds(20));
    }

    /// <summary>
    /// "Check for updates automatically once a week" (Settings → Privacy &amp; updates, off by default).
    /// Only reads the signed release information; nothing is downloaded. Returns a short result for the self-test.
    /// </summary>
    public async Task<string> RunAutomaticUpdateCheckAsync(TimeSpan delay, bool ignoreSchedule = false)
    {
        var s = AppServices.Settings;
        if (!s.AutoCheckUpdates) return "off";
        if (!ignoreSchedule && s.LastUpdateCheckUtc is { } last && DateTime.UtcNow - last < TimeSpan.FromDays(7)) return "not due";
        try
        {
            if (delay > TimeSpan.Zero) await Task.Delay(delay);
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(45));
            Version? db = Version.TryParse(AppServices.Dictionary?.Info.DbVersion, out var v) ? v : null;
            var r = await new Unravel.Core.Updates.UpdateService().CheckAsync(AppServices.AppVersion, db, cts.Token);
            s.LastUpdateCheckUtc = DateTime.UtcNow;
            s.Save();
            if (!r.AppUpdateAvailable && !r.DbUpdateAvailable) return "up to date";
            var what = r.AppUpdateAvailable ? $"Unravel {r.Manifest!.App!.Version}" : $"dictionary {r.Manifest!.Database!.Version}";
            SetStatus($"An update is available ({what}). Open Menu → Check for updates… to install it.");
            if (s.LastAnnouncedUpdate != what)
            {
                _tray?.ShowHint($"An update is available: {what}. Open Unravel's menu and choose Check for updates.");
                s.LastAnnouncedUpdate = what;
                s.Save();
            }
            return "available: " + what;
        }
        catch (Exception ex)
        {
            AppServices.Log("Automatic update check failed: " + ex.Message);
            return "failed: " + ex.GetType().Name;
        }
    }

    private void SetupLookup()
    {
        try
        {
            _lookup = new GlobalLookup(this);
            _lookup.LookupRequested += OnExternalLookup;
            _lookup.ApplySettings(AppServices.Settings);
            UpdateHotkeyText();
        }
        catch (Exception ex) { AppServices.Log("Lookup setup failed: " + ex); }
    }

    private void SetupTray()
    {
        try
        {
            _tray = new TrayIcon(this);
        }
        catch (Exception ex) { AppServices.Log("Tray setup failed: " + ex); }
    }

    private void UpdateHotkeyText()
    {
        var s = AppServices.Settings;
        if (_lookup?.HotkeyActive == true) HotkeyText.Text = $"Look up selected text anywhere: {s.HotkeyModifiers}+{s.HotkeyKey}";
        else if (_lookup?.LastError != null) HotkeyText.Text = _lookup.LastError;
        else HotkeyText.Text = "Floating lookup shortcut is off";
    }

    private double _appliedZoom = 1.0;
    private bool _tight;
    private double _tightSaved;

    public void ApplyAppearance()
    {
        var s = AppServices.Settings;
        ThemeManager.Apply(s.Theme);
        var zoom = EffectiveZoom();
        ZoomRoot.LayoutTransform = Math.Abs(zoom - 1.0) < 0.001 ? Transform.Identity : new ScaleTransform(zoom, zoom);
        if (Math.Abs(zoom - _appliedZoom) > 0.001)
        {
            // A larger interface needs a larger window: grow it (within the screen) so the reading area stays usable.
            if (zoom > _appliedZoom && WindowState == WindowState.Normal && !IsFullScreen && IsLoaded)
            {
                var wa = WindowHelper.WorkAreaAt(this, new Point(Left + Width / 2, Top + Height / 2));
                double w = Math.Min(wa.Width, Math.Max(Width, 1000 * zoom * 0.92));
                double h = Math.Min(wa.Height, Math.Max(Height, 900 * zoom * 0.92));
                Width = w;
                Height = h;
                Left = Math.Max(wa.Left, Math.Min(Left, wa.Right - w));
                Top = Math.Max(wa.Top, Math.Min(Top, wa.Bottom - h));
            }
            _appliedZoom = zoom;
            if (zoom < s.InterfaceZoom - 0.001 && IsLoaded)
                SetStatus($"Interface zoom limited to {zoom * 100:0}% so the definitions stay visible on this screen.");
        }
        _renderer = null;
        if (_current != null) _ = ShowStateAsync(_current, push: false, keepScroll: true);
    }

    /// <summary>
    /// The interface zoom actually used: the chosen zoom, limited by the height of the screen the window is on
    /// (about 520 logical pixels per 100%), so the toolbar and buttons never cover the definitions.
    /// </summary>
    public double EffectiveZoom()
    {
        var s = AppServices.Settings;
        var wa = IsLoaded ? WindowHelper.WorkAreaAt(this, new Point(Left + Width / 2, Top + Height / 2)) : SystemParameters.WorkArea;
        double max = Math.Floor(wa.Height / 520.0 * 20) / 20;
        return Math.Clamp(Math.Min(s.InterfaceZoom, max), 0.75, 2.0);
    }

    /// <summary>
    /// Keeps the reading area usable when the window is short (small screens, large interface zoom):
    /// secondary rows (brand line, section shortcuts, captions) are hidden until there is room again.
    /// </summary>
    private void UpdateAdaptiveLayout()
    {
        double viewer = Viewer.ActualHeight;
        if (!_tight && viewer < 220)
        {
            _tightSaved = BrandLine.ActualHeight + SectionChips.ActualHeight + VoiceCaption.ActualHeight;
            _tight = true;
            BrandLine.Visibility = Visibility.Collapsed;
            SectionChips.Visibility = Visibility.Collapsed;
            VoiceCaption.Visibility = Visibility.Collapsed;
            StatusText.Visibility = HotkeyText.Visibility = Visibility.Collapsed;
        }
        else if (_tight && viewer - _tightSaved - 60 > 260)
        {
            _tight = false;
            if (!AppServices.Settings.CompactMode) { BrandLine.Visibility = Visibility.Visible; HotkeyText.Visibility = Visibility.Visible; }
            SectionChips.Visibility = Visibility.Visible;
            VoiceCaption.Visibility = Visibility.Visible;
            StatusText.Visibility = Visibility.Visible;
        }
    }

    public void ApplyLookupSettings()
    {
        _lookup?.ApplySettings(AppServices.Settings);
        UpdateHotkeyText();
    }

    private EntryRenderer Renderer
    {
        get
        {
            if (_renderer != null) return _renderer;
            var s = AppServices.Settings;
            _renderer = new EntryRenderer(AppServices.Search, new EntryRenderOptions { FontSize = s.ReadingFontSize, LineSpacing = s.LineSpacing, ReadingWidth = s.ReadingWidth });
            _renderer.WordClicked += w => _ = NavigateAsync(w);
            _renderer.SpeakRequested += (t, a) => _ = SpeakAsync(t, a);
            _renderer.ToggleSection += ToggleSection;
            return _renderer;
        }
    }

    public void SetStatus(string text) => StatusText.Text = text;

    // ================================================================== navigation

    /// <summary>Opens a word, phrase, "#id" link or special page.</summary>
    public async Task NavigateAsync(string target, string? banner = null)
    {
        if (string.IsNullOrWhiteSpace(target)) return;
        if (AppServices.Search == null) { _pendingPage = target; return; }
        if (target.StartsWith('#') && int.TryParse(target[1..], out var id))
        {
            await ShowStateAsync(new NavState(id, Banner: banner));
            return;
        }
        if (target.StartsWith("page:", StringComparison.Ordinal))
        {
            await ShowStateAsync(new NavState(0, Page: target));
            return;
        }
        var hit = await Task.Run(() => AppServices.Search.Resolve(target));
        if (hit != null)
        {
            bool viaForm = hit.Kind is MatchKind.Inflection or MatchKind.Variant;
            await ShowStateAsync(new NavState(hit.Id, viaForm ? TextNormalizer.Clean(target) : null, viaForm ? hit.Note : null, banner));
        }
        else await ShowSearchResultsAsync(target);
    }

    public async Task ShowSearchResultsAsync(string query)
    {
        if (AppServices.Search == null) return;
        var res = await Task.Run(() => AppServices.Search.Search(query));
        if (AppServices.Settings.RecordHistory) AppServices.User.AddSearch(query);
        if (res.Best != null && res.Hits.Count(h => h.Kind is MatchKind.Exact) <= 1)
        {
            bool viaForm = res.Best.Kind is MatchKind.Inflection or MatchKind.Variant;
            await ShowStateAsync(new NavState(res.Best.Id, viaForm ? query : null, viaForm ? res.Best.Note : null));
            return;
        }
        ShowDocument(Renderer.Results(res), $"Search: {query}", null);
        PushPage("page:results:" + query);
    }

    private void PushPage(string page)
    {
        if (_current != null && _current.Page != page) { _back.Push(_current); _forward.Clear(); }
        _current = new NavState(0, Page: page);
        _entry = null;
        UpdateNavButtons();
    }

    private async Task ShowStateAsync(NavState state, bool push = true, bool keepScroll = false)
    {
        if (state.Page != null)
        {
            await ShowPageAsync(state.Page, push);
            return;
        }
        var entry = await Task.Run(() => AppServices.Dictionary?.GetEntry(state.Id));
        if (entry == null) { ShowMessage("Entry not found", "This entry is not in the installed dictionary."); return; }
        double offset = keepScroll ? GetScrollViewer()?.VerticalOffset ?? 0 : 0;
        if (push && _current != null && !(_current.Id == state.Id && _current.Page == null)) { _back.Push(_current); _forward.Clear(); }
        _current = state;
        _entry = entry;
        var accent = AppServices.Settings.ExampleAccent == "US" ? Accent.US : Accent.UK;
        var also = AppServices.Search == null ? null
            : state.ArrivedFrom == null ? AppServices.Search.AlsoFormOf(entry.Word, entry.Id)
            : AppServices.Search.OtherBasesOf(state.ArrivedFrom, entry.Id);
        _rendered = Renderer.Render(entry, state.ArrivedFrom, state.ArrivedLabel, AppServices.User.GetNote(entry.Word), accent, state.Banner, also);
        ShowDocument(_rendered.Document, null, entry);
        BuildChips();
        FavoriteButton.IsChecked = AppServices.User.IsFavorite(entry.Word);
        FavoriteButton.Content = FavoriteButton.IsChecked == true ? "" : "";
        if (AppServices.Settings.RecordHistory && push) AppServices.User.AddHistory(entry.Word);
        UpdateNavButtons();
        if (keepScroll) await Dispatcher.InvokeAsync(() => GetScrollViewer()?.ScrollToVerticalOffset(offset), DispatcherPriority.Loaded);
        if (push && AppServices.Settings.AutoPronounce)
            _ = SpeakAsync(entry.Word, AppServices.Settings.AutoPronounceAccent == "US" ? Accent.US : Accent.UK, quiet: true);
        EntryShown?.Invoke();
    }

    private void ShowDocument(FlowDocument doc, string? title, EntryData? entry)
    {
        Viewer.Document = doc;
        GetScrollViewer()?.ScrollToTop();
        BandTitle.Inlines.Clear();
        if (entry != null)
        {
            BandTitle.Inlines.Add(new Run(entry.Word) { FontWeight = FontWeights.Bold });
            var pos = string.Join(" · ", entry.Pos.Select(p => p.PartOfSpeech).Distinct());
            if (pos.Length > 0) BandTitle.Inlines.Add(new Run(", " + pos) { FontStyle = FontStyles.Italic });
            UkButton.IsEnabled = UsButton.IsEnabled = true;
            UkButton.ToolTip = "British English: " + AppServices.Audio.VoiceLabel(Accent.UK) + " (Ctrl+1)";
            UsButton.ToolTip = "American English: " + AppServices.Audio.VoiceLabel(Accent.US) + " (Ctrl+2)";
            FavoriteButton.IsEnabled = NoteButton.IsEnabled = ListButton.IsEnabled = true;
        }
        else
        {
            BandTitle.Inlines.Add(new Run(title ?? "Unravel") { FontWeight = FontWeights.Bold });
            SectionChips.Children.Clear();
            _rendered = null;
            UkButton.IsEnabled = UsButton.IsEnabled = false;
            FavoriteButton.IsEnabled = NoteButton.IsEnabled = ListButton.IsEnabled = false;
            FavoriteButton.IsChecked = false;
        }
        Title = entry != null ? $"{entry.Word} — Unravel" : "Unravel — Advanced English Dictionary";
    }

    public void ShowMessage(string title, string body)
    {
        ShowDocument(Renderer.Message(title, body), title, null);
    }

    private ScrollViewer? GetScrollViewer() => FindChild<ScrollViewer>(Viewer);

    public static T? FindChild<T>(DependencyObject root) where T : DependencyObject
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
        {
            var c = VisualTreeHelper.GetChild(root, i);
            if (c is T t) return t;
            var r = FindChild<T>(c);
            if (r != null) return r;
        }
        return null;
    }

    private void BuildChips()
    {
        SectionChips.Children.Clear();
        if (_rendered == null) return;
        foreach (var s in _rendered.Sections)
        {
            var b = new Button { Content = s.Name, Style = (Style)FindResource("ChipButton"), Tag = s };
            System.Windows.Automation.AutomationProperties.SetName(b, "Go to " + s.Name);
            b.Click += (o, _) =>
            {
                var sec = (DocSection)((Button)o).Tag;
                if (sec.Collapsed && _rendered != null) EntryRenderer.SetCollapsed(_rendered.Document, sec, false);
                sec.Header.BringIntoView();
            };
            SectionChips.Children.Add(b);
        }
        var grammar = _rendered.Document.Blocks.FirstOrDefault(b => b.Tag as string == "grammar");
        if (grammar != null)
        {
            var g = new Button { Content = "Grammar", Style = (Style)FindResource("ChipButton") };
            g.Click += (_, _) => grammar.BringIntoView();
            SectionChips.Children.Insert(Math.Min(1, SectionChips.Children.Count), g);
        }
    }

    private void ToggleSection(string name)
    {
        var s = _rendered?.Sections.FirstOrDefault(x => x.Name == name);
        if (s != null && _rendered != null) EntryRenderer.SetCollapsed(_rendered.Document, s, !s.Collapsed);
    }

    private void UpdateNavButtons()
    {
        BackButton.IsEnabled = _back.Count > 0;
        ForwardButton.IsEnabled = _forward.Count > 0;
        PrevWordButton.IsEnabled = NextWordButton.IsEnabled = _entry != null;
    }

    public async Task GoBackAsync()
    {
        if (_back.Count == 0) return;
        if (_current != null) _forward.Push(_current);
        var s = _back.Pop();
        await ShowStateAsync(s, push: false);
        _current = s;
        UpdateNavButtons();
    }

    public async Task GoForwardAsync()
    {
        if (_forward.Count == 0) return;
        if (_current != null) _back.Push(_current);
        var s = _forward.Pop();
        await ShowStateAsync(s, push: false);
        _current = s;
        UpdateNavButtons();
    }

    public int BackCount => _back.Count;
    public int ForwardCount => _forward.Count;

    public async Task MoveWordAsync(int delta)
    {
        if (_entry == null || AppServices.Search == null) return;
        var n = AppServices.Search.Neighbor(_entry.Id, delta);
        if (n != null) await ShowStateAsync(new NavState(n.Id));
    }

    // ================================================================== special pages

    private async Task ShowPageAsync(string page, bool push)
    {
        var r = Renderer;
        var u = AppServices.User;
        FlowDocument doc;
        string title;
        switch (page)
        {
            case "page:favorites":
                title = "Favorites";
                doc = r.WordList("Favorites", "Words you starred. Click a word to open it.", u.Favorites(), "No favorites yet. Use the star button to add the current word.");
                break;
            case "page:recent":
                title = "Recently viewed";
                doc = r.WordList("Recently viewed", "", u.RecentWords(100), "Nothing viewed yet.");
                break;
            case "page:searches":
                title = "Search history";
                doc = r.WordList("Search history", "Your recent searches.", u.SearchHistory(100), "No searches yet.");
                break;
            case "page:notes":
                title = "My notes";
                doc = r.WordList("My notes", "Words with a personal note.", u.Notes().Select(n => n.Headword).ToList(), "No notes yet. Use the pencil button to write one.");
                break;
            case "page:help":
                title = "Help";
                doc = r.Message("Using Unravel", HelpText());
                break;
            default:
                if (page.StartsWith("page:list:", StringComparison.Ordinal) && long.TryParse(page[10..], out var lid))
                {
                    var list = u.Lists().FirstOrDefault(l => l.Id == lid);
                    title = list?.Name ?? "List";
                    doc = r.WordList(title, "Vocabulary list", u.ListItems(lid), "This list is empty.");
                }
                else if (page.StartsWith("page:browse:", StringComparison.Ordinal))
                {
                    var from = page[12..];
                    var items = await Task.Run(() => AppServices.Dictionary!.Browse(TextNormalizer.Key(from), 60));
                    title = "Browse A–Z";
                    doc = r.WordList("Browse A–Z", $"Entries in alphabetical order from “{from}”.", items.Select(i => i.Headword).ToList(), "No entries.");
                }
                else if (page.StartsWith("page:results:", StringComparison.Ordinal))
                {
                    var q = page[13..];
                    var res = await Task.Run(() => AppServices.Search!.Search(q));
                    title = "Search: " + q;
                    doc = r.Results(res);
                }
                else return;
                break;
        }
        if (push) PushPage(page);
        else { _current = new NavState(0, Page: page); _entry = null; }
        ShowDocument(doc, title, null);
        UpdateNavButtons();
    }

    public Task ShowPage(string page) => ShowPageAsync(page, true);

    private static string HelpText() => string.Join("\n", new[]
    {
        "Type a word or phrase in the search box and press Enter. Inflected forms (went, children), British and American spellings and small spelling mistakes are recognised.",
        "Click any word in a definition or example to open its entry. Double-click a word to look it up. Back and Forward return to earlier entries; the up and down arrows move to the previous or next word in alphabetical order.",
        "UK and US play British and American pronunciation. Both voices are synthesized offline by neural speech models. The small speaker after an example reads the sentence aloud.",
        "Floating lookup: select a word in another program (Word, Edge, Chrome, Notepad, a PDF reader...) and press the shortcut shown at the bottom right (Ctrl+Alt+D by default).",
        "Keyboard: Ctrl+F search · Alt+Left/Right back/forward · Ctrl+Up/Down previous/next word · Ctrl+1 UK · Ctrl+2 US · Ctrl+R repeat · Ctrl+D favorite · Ctrl+N note · Ctrl+plus/minus text size · Ctrl+0 reset size · F11 full screen · F10 menu.",
        "Everything works offline. Your favorites, notes, lists and progress are stored only on this computer.",
    });

    public async Task ShowWordOfTheDayAsync()
    {
        var w = await Task.Run(() => AppServices.Dictionary?.WordOfTheDay(DateOnly.FromDateTime(DateTime.Today)));
        if (w != null) await ShowStateAsync(new NavState(w.Id, Banner: "WORD OF THE DAY · " + DateTime.Today.ToString("d MMMM yyyy", CultureInfo.InvariantCulture)));
    }

    public async Task ShowRandomWordAsync()
    {
        var w = await Task.Run(() => AppServices.Dictionary?.Random(new Random()));
        if (w != null) await ShowStateAsync(new NavState(w.Id, Banner: "RANDOM WORD"));
    }

    // ================================================================== search box

    private void SearchBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        SearchHint.Visibility = SearchBox.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
        _suggestTimer.Stop();
        if (SearchBox.Text.Trim().Length == 0) { SuggestPopup.IsOpen = false; return; }
        _suggestTimer.Start();
    }

    private async Task UpdateSuggestionsAsync()
    {
        _suggestTimer.Stop();
        var text = SearchBox.Text;
        if (AppServices.Search == null || text.Trim().Length == 0 || !SearchBox.IsKeyboardFocusWithin) return;
        _suggestCts?.Cancel();
        var cts = _suggestCts = new CancellationTokenSource();
        var list = await Task.Run(() => AppServices.Search.Suggest(text, 12));
        if (cts.IsCancellationRequested || text != SearchBox.Text) return;
        SuggestList.ItemsSource = list;
        SuggestPopup.IsOpen = list.Count > 0;
        if (list.Count > 0) SuggestList.SelectedIndex = -1;
    }

    private async void SearchBox_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Down && SuggestPopup.IsOpen && SuggestList.Items.Count > 0)
        {
            SuggestList.SelectedIndex = 0;
            (SuggestList.ItemContainerGenerator.ContainerFromIndex(0) as ListBoxItem)?.Focus();
            e.Handled = true;
        }
        else if (e.Key == Key.Enter)
        {
            e.Handled = true;
            await SubmitSearchAsync();
        }
        else if (e.Key == Key.Escape)
        {
            SuggestPopup.IsOpen = false;
        }
    }

    public async Task SubmitSearchAsync(string? text = null)
    {
        text ??= SearchBox.Text;
        SuggestPopup.IsOpen = false;
        _suggestTimer.Stop();
        if (text.Trim().Length == 0) return;
        if (AppServices.Search == null) { _pendingPage = text; return; }
        var hit = await Task.Run(() => AppServices.Search.Resolve(text));
        if (AppServices.Settings.RecordHistory) AppServices.User.AddSearch(text.Trim());
        if (hit != null)
        {
            bool viaForm = hit.Kind is MatchKind.Inflection or MatchKind.Variant;
            await ShowStateAsync(new NavState(hit.Id, viaForm ? text.Trim() : null, viaForm ? hit.Note : null));
        }
        else await ShowSearchResultsAsync(text.Trim());
        SearchBox.SelectAll();
    }

    private async void SearchGo_Click(object sender, RoutedEventArgs e) => await SubmitSearchAsync();

    private async void SuggestList_MouseUp(object sender, MouseButtonEventArgs e)
    {
        if (SuggestList.SelectedItem is SearchHit h) await OpenSuggestionAsync(h);
    }

    private async void SuggestList_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter && SuggestList.SelectedItem is SearchHit h) { e.Handled = true; await OpenSuggestionAsync(h); }
        else if (e.Key == Key.Escape) { SuggestPopup.IsOpen = false; SearchBox.Focus(); }
        else if (e.Key == Key.Up && SuggestList.SelectedIndex == 0) { SearchBox.Focus(); e.Handled = true; }
    }

    private async Task OpenSuggestionAsync(SearchHit h)
    {
        SuggestPopup.IsOpen = false;
        var typed = SearchBox.Text.Trim();
        SearchBox.Text = h.Headword;
        SearchBox.CaretIndex = SearchBox.Text.Length;
        _suggestTimer.Stop();
        bool viaForm = h.Kind is MatchKind.Inflection or MatchKind.Variant;
        if (viaForm && AppServices.Settings.RecordHistory) AppServices.User.AddSearch(typed);
        await ShowStateAsync(new NavState(h.Id, viaForm ? typed : null, viaForm ? h.Note : null));
        SearchBox.Focus();
        SearchBox.SelectAll();
    }

    private async void Viewer_DoubleClick(object sender, MouseButtonEventArgs e)
    {
        await Dispatcher.InvokeAsync(() => { }, DispatcherPriority.Input);
        var sel = Viewer.Selection?.Text;
        var word = TextNormalizer.TidySelection(sel);
        if (word.Length > 1 && word.Split(' ').Length <= 4) await NavigateAsync(word);
    }

    // ================================================================== pronunciation

    public async Task<SpeechResult?> SpeakAsync(string text, Accent accent, bool quiet = false)
    {
        try
        {
            SetStatus($"Preparing {(accent == Accent.UK ? "British" : "American")} pronunciation…");
            var r = await AppServices.Audio.SpeakAsync(text, accent, AppServices.Settings.SpeechSpeed);
            SetStatus($"{(accent == Accent.UK ? "UK" : "US")}: {r.VoiceLabel} — synthesized speech, played offline");
            return r;
        }
        catch (Exception ex)
        {
            AppServices.Log("Speech failed: " + ex);
            if (!quiet) SetStatus("Pronunciation unavailable: " + ex.Message);
            return null;
        }
    }

    private async void Uk_Click(object sender, RoutedEventArgs e) { if (_entry != null) await SpeakAsync(_entry.Word, Accent.UK); }
    private async void Us_Click(object sender, RoutedEventArgs e) { if (_entry != null) await SpeakAsync(_entry.Word, Accent.US); }
    private void Repeat_Click(object sender, RoutedEventArgs e) { if (!AppServices.Audio.Repeat() && _entry != null) _ = SpeakAsync(_entry.Word, Accent.UK); }

    // ================================================================== toolbar

    private async void Back_Click(object sender, RoutedEventArgs e) => await GoBackAsync();
    private async void Forward_Click(object sender, RoutedEventArgs e) => await GoForwardAsync();
    private async void PrevWord_Click(object sender, RoutedEventArgs e) => await MoveWordAsync(-1);
    private async void NextWord_Click(object sender, RoutedEventArgs e) => await MoveWordAsync(+1);

    private void Favorite_Click(object sender, RoutedEventArgs e) => ToggleFavorite();

    public void ToggleFavorite()
    {
        if (_entry == null) { FavoriteButton.IsChecked = false; return; }
        bool on = AppServices.User.ToggleFavorite(_entry.Word);
        FavoriteButton.IsChecked = on;
        FavoriteButton.Content = on ? "" : "";
        SetStatus(on ? $"“{_entry.Word}” added to favorites" : $"“{_entry.Word}” removed from favorites");
    }

    private void Note_Click(object sender, RoutedEventArgs e)
    {
        if (_entry == null) return;
        var dlg = new NoteWindow(_entry.Word, AppServices.User.GetNote(_entry.Word)) { Owner = this };
        if (dlg.ShowDialog() == true)
        {
            AppServices.User.SetNote(_entry.Word, dlg.NoteText);
            if (_current != null) _ = ShowStateAsync(_current, push: false, keepScroll: true);
        }
    }

    private void AddToList_Click(object sender, RoutedEventArgs e)
    {
        if (_entry == null) return;
        var word = _entry.Word;
        var menu = new ContextMenu { FontSize = 16, PlacementTarget = ListButton, Placement = PlacementMode.Bottom };
        foreach (var l in AppServices.User.Lists())
        {
            var mi = new MenuItem { Header = $"Add to “{l.Name}” ({l.Count})" };
            var id = l.Id;
            var name = l.Name;
            mi.Click += (_, _) => { AppServices.User.AddToList(id, word); SetStatus($"“{word}” added to {name}"); };
            menu.Items.Add(mi);
        }
        menu.Items.Add(new Separator());
        var nl = new MenuItem { Header = "New list…" };
        nl.Click += (_, _) =>
        {
            var name = InputWindow.Ask(this, "New vocabulary list", "Name of the new list:", "");
            if (!string.IsNullOrWhiteSpace(name))
            {
                var id = AppServices.User.CreateList(name);
                AppServices.User.AddToList(id, word);
                SetStatus($"“{word}” added to the new list {name}");
            }
        };
        menu.Items.Add(nl);
        menu.IsOpen = true;
    }

    public void ChangeFontSize(double delta)
    {
        var s = AppServices.Settings;
        s.ReadingFontSize = Math.Clamp(s.ReadingFontSize + delta, 14, 40);
        s.Save();
        _renderer = null;
        if (_current != null) _ = ShowStateAsync(_current, push: false, keepScroll: true);
        SetStatus($"Text size {s.ReadingFontSize:0}");
    }

    private void FontSmaller_Click(object sender, RoutedEventArgs e) => ChangeFontSize(-2);
    private void FontLarger_Click(object sender, RoutedEventArgs e) => ChangeFontSize(+2);

    private void Topmost_Click(object sender, RoutedEventArgs e) => SetTopmost(TopmostButton.IsChecked == true);

    public void SetTopmost(bool on)
    {
        Topmost = on;
        TopmostButton.IsChecked = on;
        AppServices.Settings.AlwaysOnTop = on;
        AppServices.Settings.Save();
        SetStatus(on ? "Always on top: on" : "Always on top: off");
    }

    private void FullScreen_Click(object sender, RoutedEventArgs e) => ToggleFullScreen();

    public bool IsFullScreen => Tag as string == "fullscreen";

    public void ToggleFullScreen()
    {
        if (!IsFullScreen)
        {
            _restoreBounds = new Rect(Left, Top, Width, Height);
            Tag = "fullscreen";
            if (WindowState == WindowState.Maximized) WindowState = WindowState.Normal;
            OuterGrid.Margin = new Thickness(0);
            FrameBorder.CornerRadius = new CornerRadius(0);
            ShadowBorder.Visibility = Visibility.Collapsed;
            WindowState = WindowState.Maximized;
            FullScreenButton.Content = "";
        }
        else
        {
            Tag = null;
            WindowState = WindowState.Normal;
            OuterGrid.Margin = new Thickness(10);
            FrameBorder.CornerRadius = new CornerRadius(46);
            ShadowBorder.Visibility = Visibility.Visible;
            if (_restoreBounds.Width > 0) { Left = _restoreBounds.Left; Top = _restoreBounds.Top; Width = _restoreBounds.Width; Height = _restoreBounds.Height; }
            FullScreenButton.Content = "";
        }
    }

    public void ApplyCompact(bool compact, bool save = true)
    {
        var s = AppServices.Settings;
        if (save && compact != s.CompactMode)
        {
            var from = s.CompactMode ? s.CompactWindow : s.Window;
            if (WindowState == WindowState.Normal) { from.Left = Left; from.Top = Top; from.Width = Width; from.Height = Height; }
            var to = compact ? s.CompactWindow : s.Window;
            var wa = SystemParameters.WorkArea;
            var def = compact ? new Size(Math.Min(640, wa.Width * 0.9), Math.Min(720, wa.Height * 0.9)) : WindowHelper.DefaultSize(wa);
            Width = double.IsNaN(to.Width) ? def.Width : to.Width;
            Height = double.IsNaN(to.Height) ? def.Height : to.Height;
            if (!double.IsNaN(to.Left)) { Left = to.Left; Top = to.Top; }
            s.CompactMode = compact;
            s.Save();
            EnsureOnScreen();
        }
        var vis = compact ? Visibility.Collapsed : Visibility.Visible;
        BrandLine.Visibility = vis;
        FontSmallerButton.Visibility = FontLargerButton.Visibility = FullScreenButton.Visibility = ListButton.Visibility = NoteButton.Visibility = vis;
        HotkeyText.Visibility = vis;
    }

    private void Minimize_Click(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;

    private void Maximize_Click(object sender, RoutedEventArgs e)
    {
        if (IsFullScreen) { ToggleFullScreen(); return; }
        WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
    }

    private void UpdateMaximizeGlyph()
    {
        bool max = WindowState == WindowState.Maximized;
        MaximizeButton.Content = max ? "" : "";
        MaximizeButton.ToolTip = max ? "Restore" : "Maximize";
        System.Windows.Automation.AutomationProperties.SetName(MaximizeButton, max ? "Restore" : "Maximize");
        if (!IsFullScreen)
        {
            OuterGrid.Margin = max ? new Thickness(0) : new Thickness(10);
            FrameBorder.CornerRadius = max ? new CornerRadius(0) : new CornerRadius(46);
            ShadowBorder.Visibility = max ? Visibility.Collapsed : Visibility.Visible;
        }
    }

    private void Close_Click(object sender, RoutedEventArgs e) => Close();

    private void DragArea_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.OriginalSource is DependencyObject d && FindAncestor<ButtonBase>(d) != null) return;
        if (e.ClickCount == 2) { Maximize_Click(sender, e); return; }
        if (WindowState == WindowState.Maximized && !IsFullScreen)
        {
            var p = e.GetPosition(this);
            double ratio = p.X / ActualWidth;
            WindowState = WindowState.Normal;
            Left = PointToScreenDip(e).X - Width * ratio;
            Top = PointToScreenDip(e).Y - 30;
        }
        try { DragMove(); } catch (InvalidOperationException) { }
    }

    private Point PointToScreenDip(MouseEventArgs e)
    {
        var p = PointToScreen(e.GetPosition(this));
        var s = WindowHelper.DpiScale(this);
        return new Point(p.X / s, p.Y / s);
    }

    private static T? FindAncestor<T>(DependencyObject d) where T : DependencyObject
    {
        while (d != null && d is not T)
            d = d is Visual or System.Windows.Media.Media3D.Visual3D ? VisualTreeHelper.GetParent(d) : LogicalTreeHelper.GetParent(d);
        return d as T;
    }

    // ================================================================== menu

    private void Menu_Click(object sender, RoutedEventArgs e) => OpenMenu();

    public void OpenMenu()
    {
        var m = new ContextMenu { FontSize = 17, PlacementTarget = MenuButton, Placement = PlacementMode.Top };
        void Item(string header, Action action, string? gesture = null, bool? check = null)
        {
            var mi = new MenuItem { Header = header, InputGestureText = gesture ?? "" };
            if (check != null) { mi.IsCheckable = true; mi.IsChecked = check.Value; }
            mi.Click += (_, _) => action();
            m.Items.Add(mi);
        }
        Item("Word of the Day", () => _ = ShowWordOfTheDayAsync());
        Item("Random word", () => _ = ShowRandomWordAsync());
        Item("Browse A–Z", () => _ = ShowPage("page:browse:" + (_entry?.Word ?? "a")));
        m.Items.Add(new Separator());
        Item("Favorites", () => _ = ShowPage("page:favorites"));
        Item("Recently viewed", () => _ = ShowPage("page:recent"));
        Item("Search history", () => _ = ShowPage("page:searches"));
        Item("My notes", () => _ = ShowPage("page:notes"));
        m.Items.Add(new Separator());
        Item("Vocabulary lists and learning…", () => OpenStudy(0));
        Item("Flashcards", () => OpenStudy(1));
        Item("Quizzes and practice", () => OpenStudy(2));
        m.Items.Add(new Separator());
        Item("Look up selected text now", () => _ = LookupSelectionAsync(), $"{AppServices.Settings.HotkeyModifiers}+{AppServices.Settings.HotkeyKey}");
        Item("Compact mode", () => ApplyCompact(!AppServices.Settings.CompactMode), null, AppServices.Settings.CompactMode);
        Item("Full-screen reading", ToggleFullScreen, "F11", IsFullScreen);
        Item("Always on top", () => SetTopmost(!Topmost), null, Topmost);
        m.Items.Add(new Separator());
        Item("Settings…", OpenSettings);
        Item("Check for updates…", OpenUpdates);
        Item("Help and keyboard shortcuts", () => _ = ShowPage("page:help"), "F1");
        Item("About Unravel", OpenAbout);
        m.Items.Add(new Separator());
        Item("Exit", ExitApp);
        m.IsOpen = true;
    }

    public void OpenStudy(int tab)
    {
        var w = new StudyWindow(this, tab) { Owner = this };
        w.Show();
    }

    public void OpenSettings()
    {
        var w = new SettingsWindow(this) { Owner = this };
        w.ShowDialog();
    }

    public void OpenUpdates()
    {
        var w = new UpdateWindow(this) { Owner = this };
        w.ShowDialog();
    }

    public void OpenAbout()
    {
        var w = new AboutWindow { Owner = this };
        w.ShowDialog();
    }

    public void ShowFromTray()
    {
        Show();
        if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
        Activate();
        Topmost = true;
        Topmost = AppServices.Settings.AlwaysOnTop;
        SearchBox.Focus();
    }

    public void ExitApp()
    {
        _exiting = true;
        Close();
    }

    // ================================================================== floating lookup

    private async void OnExternalLookup(string text, LookupSource source)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            if (source == LookupSource.Hotkey)
            {
                ShowFromTray();
                SetStatus("No selected text was found. Select a word in the other program first, or type it here.");
            }
            return;
        }
        if (AppServices.Settings.HotkeyAction == "Full" && source == LookupSource.Hotkey)
        {
            ShowFromTray();
            SearchBox.Text = text;
            await SubmitSearchAsync(text);
            return;
        }
        await ShowQuickLookupAsync(text, source);
    }

    public async Task ShowQuickLookupAsync(string text, LookupSource source)
    {
        if (AppServices.Search == null) return;
        var hit = await Task.Run(() => AppServices.Search.Resolve(text));
        var suggestions = hit == null ? await Task.Run(() => AppServices.Search.Fuzzy(TextNormalizer.Key(text), 5)) : new();
        var entry = hit == null ? null : await Task.Run(() => AppServices.Dictionary!.GetEntry(hit.Id));
        if (_quick == null || !_quick.IsLoaded)
        {
            _quick = new QuickLookupWindow(this);
        }
        _quick.ShowEntry(text, entry, hit, suggestions, source);
    }

    public QuickLookupWindow? QuickWindow => _quick;

    public async Task LookupSelectionAsync()
    {
        if (_lookup == null) return;
        var t = await _lookup.GetSelectedTextAsync();
        OnExternalLookup(t ?? "", LookupSource.Hotkey);
    }

    // ================================================================== keyboard

    private async void OnPreviewKeyDown(object sender, KeyEventArgs e)
    {
        var mods = Keyboard.Modifiers;
        var key = e.Key == Key.System ? e.SystemKey : e.Key;
        if (mods == ModifierKeys.Alt && key == Key.Left) { e.Handled = true; await GoBackAsync(); }
        else if (mods == ModifierKeys.Alt && key == Key.Right) { e.Handled = true; await GoForwardAsync(); }
        else if (mods == ModifierKeys.Control && key == Key.Up) { e.Handled = true; await MoveWordAsync(-1); }
        else if (mods == ModifierKeys.Control && key == Key.Down) { e.Handled = true; await MoveWordAsync(+1); }
        else if ((mods == ModifierKeys.Control && key == Key.F) || key == Key.F3) { e.Handled = true; SearchBox.Focus(); SearchBox.SelectAll(); }
        else if (mods == ModifierKeys.Control && key == Key.D) { e.Handled = true; ToggleFavorite(); }
        else if (mods == ModifierKeys.Control && key == Key.N) { e.Handled = true; Note_Click(this, e); }
        else if (mods == ModifierKeys.Control && key == Key.R) { e.Handled = true; Repeat_Click(this, e); }
        else if (mods == ModifierKeys.Control && (key == Key.D1 || key == Key.NumPad1)) { e.Handled = true; Uk_Click(this, e); }
        else if (mods == ModifierKeys.Control && (key == Key.D2 || key == Key.NumPad2)) { e.Handled = true; Us_Click(this, e); }
        else if (mods == ModifierKeys.Control && (key == Key.OemPlus || key == Key.Add)) { e.Handled = true; ChangeFontSize(+2); }
        else if (mods == ModifierKeys.Control && (key == Key.OemMinus || key == Key.Subtract)) { e.Handled = true; ChangeFontSize(-2); }
        else if (mods == ModifierKeys.Control && (key == Key.D0 || key == Key.NumPad0)) { e.Handled = true; ChangeFontSize(23 - AppServices.Settings.ReadingFontSize); }
        else if (key == Key.F11) { e.Handled = true; ToggleFullScreen(); }
        else if (key == Key.F10) { e.Handled = true; OpenMenu(); }
        else if (key == Key.F1) { e.Handled = true; await ShowPage("page:help"); }
        else if (key == Key.Escape && IsFullScreen) { e.Handled = true; ToggleFullScreen(); }
    }

    // ================================================================== closing

    private void OnClosing(object? sender, CancelEventArgs e)
    {
        var s = AppServices.Settings;
        if (!_exiting && s.KeepInTray && _tray != null && !App.Current.IsSelfTest)
        {
            e.Cancel = true;
            Hide();
            if (!_trayHintShown) { _tray.ShowHint("Unravel is still running in the notification area so the lookup shortcut keeps working. Right-click the icon to exit."); _trayHintShown = true; }
            SavePlacement();
            return;
        }
        SavePlacement();
        App.Current.MarkShuttingDown();
        _lookup?.Dispose();
        _tray?.Dispose();
        _quick?.Close();
        Application.Current.Shutdown();
    }

    public void SavePlacement()
    {
        var s = AppServices.Settings;
        var ws = s.CompactMode ? s.CompactWindow : s.Window;
        if (!IsFullScreen)
        {
            ws.Maximized = WindowState == WindowState.Maximized;
            var b = WindowState == WindowState.Normal ? new Rect(Left, Top, Width, Height) : RestoreBounds;
            if (!b.IsEmpty && b.Width > 100) { ws.Left = b.Left; ws.Top = b.Top; ws.Width = b.Width; ws.Height = b.Height; }
        }
        try { s.Save(); } catch (Exception ex) { AppServices.Log("Settings save failed: " + ex.Message); }
    }
}
