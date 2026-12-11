using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using Unravel.App.Services;
using Unravel.Core.Speech;

namespace Unravel.App.Views;

/// <summary>Settings: reading comfort, pronunciation, floating lookup, privacy/updates and personal data.</summary>
public sealed class SettingsWindow : GlossyWindow
{
    private readonly MainWindow _main;

    public TabControl Tabs { get; }

    public SettingsWindow(MainWindow main)
    {
        _main = main;
        Title = "Settings";
        Width = 760;
        Height = 720;
        MinWidth = 560;
        MinHeight = 480;
        ResizeMode = ResizeMode.CanResize;
        var tabs = new TabControl { FontSize = 16 };
        Tabs = tabs;
        tabs.Items.Add(new TabItem { Header = "Reading", Content = Scroll(ReadingTab()) });
        tabs.Items.Add(new TabItem { Header = "Pronunciation", Content = Scroll(SpeechTab()) });
        tabs.Items.Add(new TabItem { Header = "Floating lookup", Content = Scroll(LookupTab()) });
        tabs.Items.Add(new TabItem { Header = "Privacy & updates", Content = Scroll(PrivacyTab()) });
        tabs.Items.Add(new TabItem { Header = "My data", Content = Scroll(DataTab()) });
        var root = new DockPanel();
        var close = Ui.Buttons(Ui.Button("Done", (_, _) => Close(), isDefault: true));
        DockPanel.SetDock(close, Dock.Bottom);
        root.Children.Add(close);
        root.Children.Add(tabs);
        Content = root;
        Closed += (_, _) => AppServices.Settings.Save();
    }

    private static ScrollViewer Scroll(UIElement content) => new()
    {
        Content = new Border { Padding = new Thickness(14, 10, 14, 10), Child = content },
        VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
        HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
    };

    private static TextBlock Heading(string t) => new() { Text = t, FontSize = 18, FontWeight = FontWeights.Bold, Margin = new Thickness(0, 12, 0, 4), TextWrapping = TextWrapping.Wrap };

    private static FrameworkElement SliderRow(string label, double min, double max, double value, double step, Func<double, string> format, Action<double> changed)
    {
        var g = new Grid { Margin = new Thickness(0, 4, 0, 4) };
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(2, GridUnitType.Star) });
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var l = new TextBlock { Text = label, VerticalAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 10, 0) };
        var s = new Slider { Minimum = min, Maximum = max, Value = value, TickFrequency = step, IsSnapToTickEnabled = true, VerticalAlignment = VerticalAlignment.Center, SmallChange = step, LargeChange = step * 2 };
        System.Windows.Automation.AutomationProperties.SetName(s, label);
        var v = new TextBlock { Text = format(value), MinWidth = 70, VerticalAlignment = VerticalAlignment.Center, TextAlignment = TextAlignment.Right, FontWeight = FontWeights.SemiBold };
        s.ValueChanged += (_, e) => { v.Text = format(e.NewValue); changed(e.NewValue); };
        Grid.SetColumn(s, 1);
        Grid.SetColumn(v, 2);
        g.Children.Add(l);
        g.Children.Add(s);
        g.Children.Add(v);
        return g;
    }

    private static CheckBox Check(string label, bool value, Action<bool> changed)
    {
        var c = new CheckBox { IsChecked = value, Margin = new Thickness(0, 6, 0, 6), Content = new TextBlock { Text = label, TextWrapping = TextWrapping.Wrap } };
        System.Windows.Automation.AutomationProperties.SetName(c, label);
        c.Checked += (_, _) => changed(true);
        c.Unchecked += (_, _) => changed(false);
        return c;
    }

    private static ComboBox Combo(IEnumerable<(string Value, string Label)> items, string current, Action<string> changed, string name)
    {
        var cb = new ComboBox { MinWidth = 260, Margin = new Thickness(0, 4, 0, 4), HorizontalAlignment = HorizontalAlignment.Left };
        foreach (var (v, l) in items) cb.Items.Add(new ComboBoxItem { Content = l, Tag = v, IsSelected = v == current });
        cb.SelectionChanged += (_, _) => { if (cb.SelectedItem is ComboBoxItem i) changed((string)i.Tag); };
        System.Windows.Automation.AutomationProperties.SetName(cb, name);
        return cb;
    }

    private StackPanel ReadingTab()
    {
        var s = AppServices.Settings;
        var p = new StackPanel();
        p.Children.Add(Heading("Theme"));
        p.Children.Add(Combo(ThemeManager.Themes.Select(t => (t, ThemeManager.DisplayName(t))), s.Theme, v => { s.Theme = v; s.Save(); _main.ApplyAppearance(); }, "Theme"));
        p.Children.Add(Heading("Text"));
        p.Children.Add(SliderRow("Reading text size", 14, 40, s.ReadingFontSize, 1, v => $"{v:0} px", v => { s.ReadingFontSize = v; s.Save(); _main.ApplyAppearance(); }));
        p.Children.Add(SliderRow("Line spacing", 1.1, 2.4, s.LineSpacing, 0.1, v => $"{v:0.0}×", v => { s.LineSpacing = Math.Round(v, 1); s.Save(); _main.ApplyAppearance(); }));
        p.Children.Add(SliderRow("Reading width (0 = fill the window)", 0, 1800, s.ReadingWidth, 60, v => v < 480 ? "full" : $"{v:0} px",
            v => { s.ReadingWidth = v < 480 ? 0 : v; s.Save(); _main.ApplyAppearance(); }));
        p.Children.Add(Heading("Interface"));
        p.Children.Add(SliderRow("Interface zoom", 75, 200, s.InterfaceZoom * 100, 5, v => $"{v:0}%", v => { s.InterfaceZoom = v / 100.0; s.Save(); _main.ApplyAppearance(); }));
        p.Children.Add(Check("Compact window (smaller, fewer buttons)", s.CompactMode, v => _main.ApplyCompact(v)));
        p.Children.Add(Check("Keep the window above other programs (always on top)", s.AlwaysOnTop, v => _main.SetTopmost(v)));
        p.Children.Add(Ui.Text("Text sizes are in logical pixels and follow your Windows display scaling.", 14));
        return p;
    }

    private StackPanel SpeechTab()
    {
        var s = AppServices.Settings;
        var a = AppServices.Audio;
        var p = new StackPanel();
        p.Children.Add(Heading("Installed voices"));
        p.Children.Add(Ui.Text("UK: " + a.VoiceLabel(Accent.UK)));
        p.Children.Add(Ui.Text("US: " + a.VoiceLabel(Accent.US)));
        p.Children.Add(Ui.Text("Both voices are synthesized by neural text-to-speech running on this computer. They are not recordings of human speakers, and they never need the internet.", 14));
        p.Children.Add(Heading("Playback"));
        p.Children.Add(SliderRow("Speed", 50, 150, s.SpeechSpeed * 100, 5, v => $"{v:0}%", v => { s.SpeechSpeed = v / 100.0; s.Save(); }));
        p.Children.Add(Combo(new[] { ("UK", "Read examples with the British voice"), ("US", "Read examples with the American voice") }, s.ExampleAccent, v => { s.ExampleAccent = v; s.Save(); _main.ApplyAppearance(); }, "Example voice"));
        p.Children.Add(Check("Pronounce each word automatically when it opens", s.AutoPronounce, v => { s.AutoPronounce = v; s.Save(); }));
        p.Children.Add(Combo(new[] { ("UK", "Automatic pronunciation: British"), ("US", "Automatic pronunciation: American") }, s.AutoPronounceAccent, v => { s.AutoPronounceAccent = v; s.Save(); }, "Automatic pronunciation accent"));
        var test = new WrapPanel();
        test.Children.Add(Ui.Button("Test UK voice", async (_, _) => await _main.SpeakAsync("Every word made clear.", Accent.UK)));
        test.Children.Add(Ui.Button("Test US voice", async (_, _) => await _main.SpeakAsync("Every word made clear.", Accent.US)));
        p.Children.Add(test);
        var cache = Ui.Text($"Audio cache: {AppServices.Speech.CacheSizeBytes() / 1048576.0:0.0} MB", 14);
        p.Children.Add(cache);
        p.Children.Add(Ui.Buttons(Ui.Button("Clear audio cache", (_, _) => { AppServices.Speech.ClearCache(); cache.Text = "Audio cache: 0.0 MB"; })));
        return p;
    }

    private StackPanel LookupTab()
    {
        var s = AppServices.Settings;
        var p = new StackPanel();
        p.Children.Add(Heading("Keyboard shortcut"));
        p.Children.Add(Ui.Text("Select a word in another program and press the shortcut to see its definition. Unravel reads the selection through Windows UI Automation; if a program does not share it, Unravel copies it with Ctrl+C and then puts your previous clipboard back.", 14));
        p.Children.Add(Check("Enable the lookup shortcut", s.HotkeyEnabled, v => { s.HotkeyEnabled = v; s.Save(); _main.ApplyLookupSettings(); }));
        var row = new WrapPanel();
        row.Children.Add(Combo(new[] { ("Ctrl+Alt", "Ctrl + Alt"), ("Ctrl+Shift", "Ctrl + Shift"), ("Alt+Shift", "Alt + Shift"), ("Ctrl+Alt+Shift", "Ctrl + Alt + Shift"), ("Win+Alt", "Windows + Alt") },
            s.HotkeyModifiers, v => { s.HotkeyModifiers = v; s.Save(); _main.ApplyLookupSettings(); }, "Shortcut modifier keys"));
        var keys = Enumerable.Range('A', 26).Select(c => ((char)c).ToString()).Concat(Enumerable.Range(1, 12).Select(i => "F" + i)).Append("Space");
        var keyCombo = Combo(keys.Select(k => (k, k)), s.HotkeyKey, v => { s.HotkeyKey = v; s.Save(); _main.ApplyLookupSettings(); }, "Shortcut key");
        keyCombo.MinWidth = 110;
        keyCombo.Margin = new Thickness(10, 4, 0, 4);
        row.Children.Add(keyCombo);
        p.Children.Add(row);
        p.Children.Add(Combo(new[] { ("Popup", "Show a quick definition next to the mouse"), ("Full", "Open the full entry in the main window") }, s.HotkeyAction,
            v => { s.HotkeyAction = v; s.Save(); }, "What the shortcut does"));
        if (_main.Lookup?.LastError is { } err) p.Children.Add(Ui.Text(err, 14, bold: true));
        p.Children.Add(Heading("Optional lookup methods (off by default)"));
        p.Children.Add(Check("Clipboard lookup: when you copy a short word or phrase in another program, show its definition", s.ClipboardLookup, v => { s.ClipboardLookup = v; s.Save(); _main.ApplyLookupSettings(); }));
        p.Children.Add(Check("Hover lookup: hold Ctrl and rest the mouse on a word (works in programs that support Windows UI Automation text, such as Word, Edge and Notepad)", s.HoverLookup, v => { s.HoverLookup = v; s.Save(); _main.ApplyLookupSettings(); }));
        p.Children.Add(Check("Double-click lookup: double-click a word in another program (uses a mouse hook; the word is read through UI Automation)", s.DoubleClickLookup, v => { s.DoubleClickLookup = v; s.Save(); _main.ApplyLookupSettings(); }));
        p.Children.Add(Heading("Notification area"));
        p.Children.Add(Check("Keep Unravel running in the notification area when the window is closed (needed for the shortcut)", s.KeepInTray, v => { s.KeepInTray = v; s.Save(); }));
        p.Children.Add(Check("When started with Windows (--tray), start hidden in the notification area", s.StartMinimizedToTray, v => { s.StartMinimizedToTray = v; s.Save(); }));
        p.Children.Add(Ui.Text("Lookup never records your typing and never sends text anywhere. All processing happens on this computer.", 14));
        return p;
    }

    private StackPanel PrivacyTab()
    {
        var s = AppServices.Settings;
        var p = new StackPanel();
        p.Children.Add(Heading("Privacy"));
        p.Children.Add(Ui.Text("Unravel has no advertising, no tracking and no telemetry. It does not need an account. Your searches, notes and lists stay on this computer.", 15));
        p.Children.Add(Check("Remember my search history and recently viewed words", s.RecordHistory, v => { s.RecordHistory = v; s.Save(); }));
        p.Children.Add(Ui.Buttons(Ui.Button("Clear history now", (_, _) =>
        {
            if (MessageWindow.Confirm(this, "Clear history", "Delete your search history and the list of recently viewed words? Favorites, notes and lists are kept."))
                AppServices.User.ClearHistory();
        })));
        p.Children.Add(Heading("Updates"));
        p.Children.Add(Ui.Text("Updates are optional and come from the project's public GitHub Releases page. Nothing is downloaded without your confirmation.", 14));
        p.Children.Add(Check("Check for updates automatically once a week (only contacts github.com)", s.AutoCheckUpdates, v => { s.AutoCheckUpdates = v; s.Save(); }));
        p.Children.Add(Ui.Buttons(Ui.Button("Check for updates now…", (_, _) => { Close(); _main.OpenUpdates(); })));
        return p;
    }

    private StackPanel DataTab()
    {
        var u = AppServices.User;
        var p = new StackPanel();
        p.Children.Add(Heading("Backup and restore"));
        p.Children.Add(Ui.Text("A backup contains your favorites, notes, vocabulary lists, history and learning progress. Dictionary updates never change this data.", 14));
        var status = Ui.Text("", 14, bold: true);
        p.Children.Add(Ui.Buttons(
            Ui.Button("Back up…", (_, _) =>
            {
                var d = new SaveFileDialog { Filter = "Unravel backup (*.unravel-backup)|*.unravel-backup", FileName = $"Unravel backup {DateTime.Now:yyyy-MM-dd}.unravel-backup" };
                if (d.ShowDialog(this) == true) { u.Backup(d.FileName); status.Text = "Backup saved: " + d.FileName; }
            }),
            Ui.Button("Restore…", (_, _) =>
            {
                var d = new OpenFileDialog { Filter = "Unravel backup (*.unravel-backup)|*.unravel-backup|All files|*.*" };
                if (d.ShowDialog(this) != true) return;
                if (!MessageWindow.Confirm(this, "Restore backup", "Replace your current favorites, notes, lists and progress with the backup? A safety copy of the current data is kept.")) return;
                try { u.Restore(d.FileName); status.Text = "Backup restored."; }
                catch (Exception ex) { status.Text = "Restore failed: " + ex.Message; }
            })));
        p.Children.Add(Heading("Vocabulary as CSV"));
        p.Children.Add(Ui.Text("Export or import favorites, lists and notes as a CSV file (columns: list, headword, note) for use in a spreadsheet.", 14));
        p.Children.Add(Ui.Buttons(
            Ui.Button("Export CSV…", (_, _) =>
            {
                var d = new SaveFileDialog { Filter = "CSV (*.csv)|*.csv", FileName = "Unravel vocabulary.csv" };
                if (d.ShowDialog(this) == true) { u.ExportCsv(d.FileName); status.Text = "Exported: " + d.FileName; }
            }),
            Ui.Button("Import CSV…", (_, _) =>
            {
                var d = new OpenFileDialog { Filter = "CSV (*.csv)|*.csv|All files|*.*" };
                if (d.ShowDialog(this) != true) return;
                try { status.Text = $"Imported {u.ImportCsv(d.FileName)} words."; }
                catch (Exception ex) { status.Text = "Import failed: " + ex.Message; }
            })));
        p.Children.Add(status);
        p.Children.Add(Heading("Where your data is stored"));
        p.Children.Add(Ui.Text(AppServices.Paths.DataDirectory, 14));
        return p;
    }
}
