using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Unravel.App.Services;
using Unravel.Core.Speech;

namespace Unravel.App.Views;

public sealed class AboutWindow : GlossyWindow
{
    public const string RepoUrl = "https://github.com/mezonegm-create/unravel-dictionary";

    public AboutWindow()
    {
        Title = "About Unravel";
        Width = 720;
        Height = 820;
        MinHeight = 500;
        ResizeMode = ResizeMode.CanResize;
        var p = new StackPanel { HorizontalAlignment = HorizontalAlignment.Stretch };
        var img = new Image { Source = new BitmapImage(new Uri("pack://application:,,,/Assets/unravel-256.png")), Width = 112, Height = 112, Margin = new Thickness(0, 4, 0, 6) };
        p.Children.Add(img);
        TextBlock Center(string t, double size, FontWeight w, FontStyle? style = null, string? brush = null)
        {
            var tb = new TextBlock { Text = t, FontSize = size, FontWeight = w, TextAlignment = TextAlignment.Center, TextWrapping = TextWrapping.Wrap, FontFamily = (FontFamily)FindResource("ReadingFont"), Margin = new Thickness(0, 1, 0, 1) };
            if (style != null) tb.FontStyle = style.Value;
            if (brush != null) tb.SetResourceReference(TextBlock.ForegroundProperty, brush);
            return tb;
        }
        p.Children.Add(Center("Unravel", 38, FontWeights.Bold, null, "HeadwordBrush"));
        p.Children.Add(Center("Advanced English Dictionary", 22, FontWeights.SemiBold));
        p.Children.Add(Center("Every Word Made Clear.", 20, FontWeights.Normal, FontStyles.Italic));
        p.Children.Add(Center("Created by Moaz Negm", 18, FontWeights.SemiBold));
        p.Children.Add(Center("Copyright © 2026 Moaz Negm", 16, FontWeights.Normal));
        p.Children.Add(Center("Version " + AppServices.AppVersionText, 16, FontWeights.Normal));
        p.Children.Add(Center("Free and Open Source Software", 16, FontWeights.Normal));

        var link = new TextBlock { TextAlignment = TextAlignment.Center, Margin = new Thickness(0, 6, 0, 10), FontSize = 15, TextWrapping = TextWrapping.Wrap };
        var h = new Hyperlink(new Run(RepoUrl)) { NavigateUri = new Uri(RepoUrl) };
        h.RequestNavigate += (_, e) => { try { Process.Start(new ProcessStartInfo(e.Uri.AbsoluteUri) { UseShellExecute = true }); } catch { } };
        link.Inlines.Add(h);
        p.Children.Add(link);

        var info = AppServices.Dictionary?.Info;
        var details = new TextBlock { FontSize = 15, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 4, 0, 4) };
        void Line(string label, string value)
        {
            details.Inlines.Add(new Run(label + ": ") { FontWeight = FontWeights.SemiBold });
            details.Inlines.Add(new Run(value));
            details.Inlines.Add(new LineBreak());
        }
        Line("Dictionary database version", info?.DbVersion ?? "not installed");
        Line("Installed headwords", info != null ? info.Headwords.ToString("N0") : "0");
        Line("Senses / examples", info != null ? $"{info.Senses:N0} / {info.Examples:N0}" : "-");
        Line("British voice (UK)", AppServices.Audio.VoiceLabel(Accent.UK));
        Line("American voice (US)", AppServices.Audio.VoiceLabel(Accent.US));
        Line("Application licence", "MIT License (original application code)");
        Line("Dictionary content licence", "CC BY-SA 4.0 (Wiktionary-derived text) and CC BY 4.0 (Open English WordNet)");
        p.Children.Add(details);

        p.Children.Add(new TextBlock { Text = "Third-party acknowledgements", FontSize = 17, FontWeight = FontWeights.Bold, Margin = new Thickness(0, 8, 0, 2) });
        p.Children.Add(new TextBlock
        {
            FontSize = 14, TextWrapping = TextWrapping.Wrap,
            Text = string.Join("\n", new[]
            {
                "• Definitions, examples, pronunciations (IPA), etymologies and related words: Wiktionary contributors, extracted with Wiktextract by Tatu Ylonen (kaikki.org). Licensed CC BY-SA 4.0 (also GFDL). The database is shared under CC BY-SA 4.0.",
                "• Open English WordNet (CC BY 4.0), incorporating Princeton WordNet 3.0 (WordNet 3.0 licence).",
                "• Word frequencies for ranking: wordfreq by Robyn Speer (data CC BY-SA 4.0).",
                "• Speech: Piper text-to-speech by Michael Hansen / Rhasspy (MIT), ONNX Runtime (MIT), espeak-ng phonemizer (GPL-3.0, separate program files; source available on the release page).",
                "• Voices: en_GB-cori-high by Bryce Beattie (trained on public-domain LibriVox recordings) and en_US-kathleen-medium (Open Home Foundation voice-datasets, CC0; base model trained on the Hi-Fi Multi-Speaker English TTS Dataset by NVIDIA, CC BY 4.0), distributed in rhasspy/piper-voices.",
                "• Microsoft.Data.Sqlite and SQLite (public domain), .NET and WPF (MIT).",
                "Full texts: THIRD_PARTY_NOTICES.md and DATA_LICENSES.md in the program folder.",
                "Unravel is not affiliated with Oxford University Press or any other dictionary publisher. It contains no content from commercial dictionaries.",
            }),
        });
        var buttons = Ui.Buttons(Ui.Button("Close", (_, _) => Close(), isDefault: true, isCancel: true));
        p.Children.Add(buttons);
        Content = new ScrollViewer { Content = p, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };
    }
}
