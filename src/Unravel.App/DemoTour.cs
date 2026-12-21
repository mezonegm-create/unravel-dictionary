using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Threading;
using Unravel.App.Services;
using Unravel.App.Views;
using Unravel.Core.Learning;
using Unravel.Core.Speech;

namespace Unravel.App;

/// <summary>
/// Scripted walk-through of the real application (run with --demo) used to record the demonstration
/// video. Every step uses the same code paths as a user would; nothing is mocked.
/// </summary>
public sealed class DemoTour
{
    private readonly MainWindow _w;
    public DemoTour(MainWindow w) => _w = w;

    private static async Task Pause(int ms)
    {
        await Task.Delay(ms);
        await Application.Current.Dispatcher.InvokeAsync(() => { }, DispatcherPriority.ApplicationIdle);
    }

    private async Task Type(string text)
    {
        _w.SearchBox.Focus();
        _w.SearchBox.Text = "";
        foreach (var ch in text)
        {
            _w.SearchBox.Text += ch;
            _w.SearchBox.CaretIndex = _w.SearchBox.Text.Length;
            await Pause(110);
        }
        await Pause(700);
        await _w.SubmitSearchAsync();
        _w.SuggestPopup.IsOpen = false;
        await Pause(1200);
    }

    private Window? _caption;
    private System.Windows.Controls.TextBlock? _captionText;

    /// <summary>Large caption beside the window, so the video explains each step.</summary>
    private void Caption(string text)
    {
        // Clean recording for the explainer video: no caption window, no status text; the step and its
        // start time are logged instead so the video's own titles can be timed to the real footage.
        if (Environment.GetEnvironmentVariable("UNRAVEL_DEMO_CLEAN") == "1")
        {
            try
            {
                File.AppendAllText(Path.Combine(AppServices.Paths.DataDirectory, "demo-marks.txt"),
                    $"{DateTime.UtcNow:O}\t{text}\n");
            }
            catch { }
            return;
        }
        _w.SetStatus(text);
        if (_caption == null)
        {
            _captionText = new System.Windows.Controls.TextBlock
            {
                Foreground = System.Windows.Media.Brushes.White, FontSize = 30, TextWrapping = TextWrapping.Wrap,
                FontFamily = new System.Windows.Media.FontFamily("Segoe UI Semibold"), LineHeight = 40,
            };
            _caption = new Window
            {
                WindowStyle = WindowStyle.None, AllowsTransparency = true, Topmost = true, ShowActivated = false,
                ShowInTaskbar = false, ResizeMode = ResizeMode.NoResize, IsHitTestVisible = false, Focusable = false,
                Background = System.Windows.Media.Brushes.Transparent, SizeToContent = SizeToContent.Height,
                Content = new System.Windows.Controls.Border
                {
                    CornerRadius = new CornerRadius(18), Padding = new Thickness(28, 22, 28, 24),
                    Background = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromArgb(225, 16, 48, 110)),
                    BorderBrush = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(255, 207, 64)),
                    BorderThickness = new Thickness(0, 0, 0, 5),
                    Child = _captionText,
                },
            };
        }
        _captionText!.Text = text;
        var left = _w.Left;
        var area = SystemParameters.WorkArea;
        if (left - area.Left >= 340)
        {
            _caption.Width = Math.Min(430, left - area.Left - 40);
            _caption.Left = area.Left + 20;
            _caption.Top = _w.Top + 120;
        }
        else
        {
            _caption.Width = Math.Min(900, area.Width - 40);
            _caption.Left = area.Left + (area.Width - _caption.Width) / 2;
            _caption.Top = area.Bottom - 150;
        }
        if (!_caption.IsVisible) _caption.Show();
    }

    /// <summary>Speaks like the UK/US buttons do and logs when each sound started, so the
    /// recording step can lay the same audio files under the silent screen video.</summary>
    private async Task Say(string text, Accent accent)
    {
        var r = await _w.SpeakAsync(text, accent);
        if (r == null || !File.Exists(r.File)) return;
        try
        {
            File.AppendAllText(Path.Combine(AppServices.Paths.DataDirectory, "demo-audio.txt"),
                $"{DateTime.UtcNow:O}\t{r.File}\n");
        }
        catch { }
    }

    private async Task Scroll(double fraction, int ms = 1600)
    {
        var sv = MainWindow.FindChild<System.Windows.Controls.ScrollViewer>(_w.ReadingViewer);
        if (sv == null) return;
        double target = sv.ScrollableHeight * fraction;
        double start = sv.VerticalOffset;
        int steps = 30;
        for (int i = 1; i <= steps; i++)
        {
            sv.ScrollToVerticalOffset(start + (target - start) * i / steps);
            await Pause(ms / steps);
        }
    }

    public async Task RunAsync()
    {
        try { File.Delete(Path.Combine(AppServices.Paths.DataDirectory, "demo-audio.txt")); } catch { }
        for (int i = 0; i < 600 && !_w.IndexReady; i++) await Task.Delay(100);
        // Keep the mouse pointer away from the reading area so hover previews do not pop up in the video.
        var wa = SystemParameters.WorkArea;
        Native.SetCursorPos((int)(wa.Right - 40), (int)(wa.Bottom - 40));
        await Pause(2500);
        Caption("Unravel starts with the Word of the Day in a large, comfortable window");
        await Pause(3500);
        Caption("Searching for a word");
        await Type("serendipity");
        Caption("British pronunciation (synthesized offline voice)");
        await Say("serendipity", Accent.UK);
        await Pause(2200);
        Caption("American pronunciation (a different synthesized voice)");
        await Say("serendipity", Accent.US);
        await Pause(2200);
        Caption("Definitions and example sentences");
        await Scroll(0.5);
        await Pause(1500);
        Caption("An example sentence read aloud");
        await Say("It was pure serendipity that we met.", Accent.UK);
        await Pause(3200);
        Caption("A word with many meanings, grammar labels and forms");
        await Type("love");
        await Pause(1500);
        await Scroll(0.25);
        await Pause(1200);
        Caption("Synonyms, antonyms, idioms and phrasal verbs");
        await Scroll(0.85, 2500);
        await Pause(2000);
        await Scroll(0, 800);
        Caption("Clicking a word inside a definition opens it");
        var link = _w.ReadingViewer.Document?.Blocks.OfType<System.Windows.Documents.Paragraph>()
            .SelectMany(p => p.Inlines.OfType<System.Windows.Documents.Hyperlink>()).FirstOrDefault(h => h.Tag is string s && s.Length > 4);
        if (link != null) link.RaiseEvent(new RoutedEventArgs(System.Windows.Documents.Hyperlink.ClickEvent, link));
        await Pause(2600);
        Caption("Back returns to the previous word");
        await _w.GoBackAsync();
        await Pause(2000);
        Caption("Inflected forms are recognised: went → go");
        await Type("went");
        await Pause(2200);
        Caption("Phrasal verbs and idioms");
        await Type("give up");
        await Pause(1800);
        await Type("piece of cake");
        await Pause(1800);
        Caption("Spelling mistakes get suggestions");
        await Type("acommodation");
        await Pause(2500);
        Caption("Larger text for comfortable reading");
        await _w.NavigateAsync("ubiquitous");
        await Pause(1200);
        _w.ChangeFontSize(+6);
        await Pause(2200);
        _w.ChangeFontSize(-6);
        await Pause(1200);
        Caption("Favorites and personal notes");
        if (!AppServices.User.IsFavorite("ubiquitous")) _w.ToggleFavorite();
        AppServices.User.SetNote("ubiquitous", "Smartphones are ubiquitous now.");
        await _w.NavigateAsync("ubiquitous");
        await Pause(1800);
        await Scroll(1, 1500);
        await Pause(1500);
        Caption("Floating lookup: select a word in another program and press Ctrl+Alt+D");
        var file = Path.Combine(Path.GetTempPath(), "unravel-demo.txt");
        File.WriteAllText(file, "The museum was a ubiquitous meeting point.\r\n\r\nSelect a word and press Ctrl+Alt+D:\r\n\r\nknowledge");
        Process? np = null;
        try
        {
            np = Process.Start(new ProcessStartInfo("notepad.exe", "\"" + file + "\"") { UseShellExecute = true });
            await Pause(2500);
            Native.SendKeyChord(Native.VK_CONTROL, 0x23); // Ctrl+End
            await Pause(400);
            Native.SendKeyChord(Native.VK_SHIFT, 0x24); // Shift+Home selects the last line ("knowledge")
            await Pause(1200);
            Native.SendKeyChord(Native.VK_CONTROL, Native.VK_MENU, 0x44); // Ctrl+Alt+D
            await Pause(4500);
            _w.QuickWindow?.Hide();
        }
        catch (Exception ex) { AppServices.Log("Demo notepad: " + ex.Message); }
        finally { try { np?.Kill(true); } catch { } }
        _w.ShowFromTray();
        await Pause(800);
        Caption("Vocabulary learning: flashcards and quizzes");
        var study = new StudyWindow(_w, 1) { Owner = _w };
        study.Show();
        await Pause(1200);
        study.StartCards();
        await Pause(2500);
        study.Tabs.SelectedIndex = 2;
        study.SelectedQuizKind = QuizKind.Meaning;
        study.StartQuiz();
        await Pause(3500);
        study.Close();
        Caption("Reading themes: dark, warm and high contrast");
        foreach (var t in new[] { "DarkReading", "Warm", "HighContrast", "Classic" })
        {
            AppServices.Settings.Theme = t;
            _w.ApplyAppearance();
            await Pause(1700);
        }
        Caption("Settings: text size, line spacing, themes, voices, lookup shortcut, privacy and backups");
        var settings = new SettingsWindow(_w) { Owner = _w };
        settings.Show();
        await Pause(3500);
        settings.Tabs.SelectedIndex = 1;
        await Pause(3500);
        settings.Tabs.SelectedIndex = 2;
        await Pause(3500);
        settings.Tabs.SelectedIndex = 4;
        await Pause(3000);
        settings.Close();
        Caption("Full-screen reading mode (F11)");
        await _w.NavigateAsync("knowledge");
        await Pause(800);
        _w.ToggleFullScreen();
        await Pause(4000);
        _w.ToggleFullScreen();
        await Pause(1000);
        Caption("Compact mode for a smaller window");
        _w.ApplyCompact(true, save: false);
        await Pause(3500);
        _w.ApplyCompact(false, save: false);
        await Pause(1000);
        Caption("Random word and Word of the Day for discovery");
        await _w.ShowRandomWordAsync();
        await Pause(3000);
        await _w.ShowWordOfTheDayAsync();
        await Pause(3000);
        Caption("Check for Updates (optional, uses GitHub Releases)");
        var up = new UpdateWindow(_w) { Owner = _w };
        up.Show();
        await up.CheckAsync();
        await Pause(3500);
        up.Close();
        Caption("Everything shown works offline");
        var about = new AboutWindow { Owner = _w };
        about.Show();
        await Pause(5000);
        about.Close();
        Caption("Unravel — Every Word Made Clear.");
        await _w.NavigateAsync("knowledge");
        await Pause(3000);
        App.Current.MarkShuttingDown();
        Application.Current.Shutdown(0);
    }
}
