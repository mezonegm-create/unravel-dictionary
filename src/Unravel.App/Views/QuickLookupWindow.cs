using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using Unravel.App.Services;
using Unravel.Core.Data;
using Unravel.Core.Search;
using Unravel.Core.Speech;

namespace Unravel.App.Views;

/// <summary>The small floating preview shown when a word is looked up from another program.</summary>
public sealed class QuickLookupWindow : GlossyWindow
{
    private readonly MainWindow _main;
    private readonly StackPanel _panel = new();
    private EntryData? _entry;
    public string? ShownWord => _entry?.Word;
    public string LastQuery { get; private set; } = "";

    public QuickLookupWindow(MainWindow main)
    {
        _main = main;
        Title = "Unravel";
        Width = 560;
        MaxHeight = 560;
        SizeToContent = SizeToContent.Height;
        ResizeMode = ResizeMode.NoResize;
        Topmost = true;
        ShowInTaskbar = false;
        WindowStartupLocation = WindowStartupLocation.Manual;
        Content = new ScrollViewer { Content = _panel, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };
        Deactivated += (_, _) => { if (!App.Current.IsSelfTest) Hide(); };
        Closing += (_, e) => { if (!App.Current.ShuttingDown) { e.Cancel = true; Hide(); } };
        System.Windows.Automation.AutomationProperties.SetName(this, "Quick definition");
    }

    public void ShowEntry(string query, EntryData? entry, SearchHit? hit, List<SearchHit> suggestions, LookupSource source)
    {
        LastQuery = query;
        _entry = entry;
        _panel.Children.Clear();
        double f = Math.Max(17, AppServices.Settings.ReadingFontSize * 0.85);
        var reading = (FontFamily)Application.Current.Resources["ReadingFont"];
        if (entry == null)
        {
            _panel.Children.Add(new TextBlock { Text = $"No entry for “{query}”.", FontSize = f + 2, FontFamily = reading, TextWrapping = TextWrapping.Wrap, FontWeight = FontWeights.Bold });
            if (suggestions.Count > 0)
            {
                _panel.Children.Add(Ui.Text("Did you mean:", f * 0.85));
                var wrap = new WrapPanel();
                foreach (var s in suggestions)
                {
                    var b = Ui.Button(s.Headword, async (_, _) => { await _main.ShowQuickLookupAsync(s.Headword, source); });
                    wrap.Children.Add(b);
                }
                _panel.Children.Add(wrap);
            }
            _panel.Children.Add(Ui.Buttons(Ui.Button("Search in Unravel", (_, _) => OpenFull(query))));
        }
        else
        {
            var head = new TextBlock { TextWrapping = TextWrapping.Wrap, FontFamily = reading, Margin = new Thickness(0, 0, 0, 4) };
            var hw = new Run(entry.Word) { FontSize = f * 1.5, FontWeight = FontWeights.Bold };
            hw.SetResourceReference(TextElement.ForegroundProperty, "HeadwordBrush");
            head.Inlines.Add(hw);
            var ipa = entry.Pron?.Uk?.FirstOrDefault() ?? entry.Pron?.Us?.FirstOrDefault() ?? entry.Pron?.Other?.FirstOrDefault();
            if (ipa != null) head.Inlines.Add(new Run("   " + ipa) { FontSize = f, FontFamily = new FontFamily("Segoe UI") });
            _panel.Children.Add(head);
            if (hit != null && hit.Kind is MatchKind.Inflection or MatchKind.Variant)
                _panel.Children.Add(Ui.Text($"“{query}” is the {hit.Note}.", f * 0.8));
            var speak = new WrapPanel { Margin = new Thickness(0, 2, 0, 6) };
            var uk = new Button { Style = (Style)FindResource("SpeakButton"), Content = "UK", Height = 40, MinWidth = 80 };
            uk.Click += async (_, _) => await _main.SpeakAsync(entry.Word, Accent.UK);
            var us = new Button { Style = (Style)FindResource("SpeakButton"), Content = "US", Height = 40, MinWidth = 80 };
            us.Click += async (_, _) => await _main.SpeakAsync(entry.Word, Accent.US);
            System.Windows.Automation.AutomationProperties.SetName(uk, "British pronunciation");
            System.Windows.Automation.AutomationProperties.SetName(us, "American pronunciation");
            speak.Children.Add(uk);
            speak.Children.Add(us);
            speak.Children.Add(new TextBlock { Text = "synthesized", FontSize = 12, VerticalAlignment = VerticalAlignment.Center, Opacity = 0.7 });
            _panel.Children.Add(speak);
            int n = 0;
            foreach (var block in entry.Pos)
            {
                foreach (var s in block.Senses)
                {
                    if (n >= 4) break;
                    n++;
                    var tb = new TextBlock { TextWrapping = TextWrapping.Wrap, FontSize = f, FontFamily = reading, Margin = new Thickness(0, 3, 0, 3) };
                    var pos = new Run(block.PartOfSpeech + "  ") { FontStyle = FontStyles.Italic };
                    pos.SetResourceReference(TextElement.ForegroundProperty, "MutedBrush");
                    tb.Inlines.Add(new Run($"{n}. ") { FontWeight = FontWeights.Bold });
                    tb.Inlines.Add(pos);
                    tb.Inlines.Add(new Run(s.Definition));
                    _panel.Children.Add(tb);
                    var ex = s.Examples?.FirstOrDefault(x => x.Reference == null);
                    if (ex != null)
                    {
                        var et = new TextBlock { Text = ex.Text, TextWrapping = TextWrapping.Wrap, FontStyle = FontStyles.Italic, FontSize = f * 0.9, FontFamily = reading, Margin = new Thickness(22, 0, 0, 4) };
                        et.SetResourceReference(TextBlock.ForegroundProperty, "ExampleBrush");
                        _panel.Children.Add(et);
                    }
                }
            }
            _panel.Children.Add(Ui.Buttons(Ui.Button("Close", (_, _) => Hide()), Ui.Button("Open full entry", (_, _) => OpenFull("#" + entry.Id))));
        }
        PositionNearCursor();
        Show();
        Activate();
    }

    private void OpenFull(string target)
    {
        Hide();
        _main.ShowFromTray();
        _ = _main.NavigateAsync(target);
    }

    private void PositionNearCursor()
    {
        Native.GetCursorPos(out var pt);
        double scale = WindowHelper.DpiScale(_main);
        var p = new Point(pt.X / scale, pt.Y / scale);
        var wa = WindowHelper.WorkAreaAt(_main, p);
        UpdateLayout();
        double w = Width, h = Math.Min(ActualHeight > 0 ? ActualHeight : 360, MaxHeight);
        double left = p.X + 18, top = p.Y + 22;
        if (left + w > wa.Right) left = Math.Max(wa.Left, p.X - w - 18);
        if (top + h > wa.Bottom) top = Math.Max(wa.Top, p.Y - h - 22);
        Left = left;
        Top = top;
    }
}
