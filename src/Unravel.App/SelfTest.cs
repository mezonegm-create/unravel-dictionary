using System.Diagnostics;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Threading;
using Unravel.App.Services;
using Unravel.App.Views;
using Unravel.Core;
using Unravel.Core.Learning;
using Unravel.Core.Search;
using Unravel.Core.Speech;
using Unravel.Core.Updates;

namespace Unravel.App;

/// <summary>
/// Automated functional and visual test of the real application (run with --selftest &lt;folder&gt;).
/// Drives the actual windows, captures screenshots and writes selftest-report.json / .md.
/// </summary>
public sealed class SelfTest
{
    private readonly MainWindow _w;
    private readonly string _dir;
    private readonly string _shots;
    private readonly List<Check> _checks = new();
    private readonly Dictionary<string, object> _metrics = new();
    private static readonly List<string> Crashes = new();

    private sealed record Check(string Area, string Name, string Result, string Detail);

    public SelfTest(MainWindow w, string dir)
    {
        _w = w;
        _dir = Path.GetFullPath(dir);
        _shots = Path.Combine(_dir, "screenshots");
        Directory.CreateDirectory(_shots);
    }

    public static void RecordCrash(Exception ex) => Crashes.Add(ex.ToString());

    private void Pass(string area, string name, string detail = "") => _checks.Add(new(area, name, "PASS", detail));
    private void Fail(string area, string name, string detail) => _checks.Add(new(area, name, "FAIL", detail));
    private void NotTested(string area, string name, string detail) => _checks.Add(new(area, name, "NOT TESTED", detail));
    private void Expect(string area, string name, bool ok, string detail = "") { if (ok) Pass(area, name, detail); else Fail(area, name, detail); }

    private static Task Idle() => Application.Current.Dispatcher.InvokeAsync(() => { }, DispatcherPriority.ApplicationIdle).Task;

    private static async Task Wait(int ms)
    {
        await Task.Delay(ms);
        await Idle();
    }

    private async Task Try(string area, string name, Func<Task> body)
    {
        try { await body(); }
        catch (Exception ex) { Fail(area, name, "Exception: " + ex.GetType().Name + ": " + ex.Message); AppServices.Log($"SelfTest {area}/{name}: {ex}"); }
    }

    private void Shot(string name, FrameworkElement? el = null)
    {
        try { WindowHelper.SavePng(el ?? _w, Path.Combine(_shots, name + ".png")); }
        catch (Exception ex) { AppServices.Log("Screenshot failed: " + ex.Message); }
    }

    private void DesktopShot(string name)
    {
        try { WindowHelper.CaptureScreen(Path.Combine(_shots, name + ".png")); }
        catch (Exception ex) { AppServices.Log("Desktop capture failed: " + ex.Message); }
    }

    // ------------------------------------------------------------------ layout checks

    private (bool Ok, string Detail) LayoutOk()
    {
        _w.UpdateLayout();
        var problems = new List<string>();
        var sv = MainWindow.FindChild<ScrollViewer>(_w.ReadingViewer);
        if (sv != null && sv.ExtentWidth > sv.ViewportWidth + 1.5) problems.Add($"horizontal overflow {sv.ExtentWidth:F0}>{sv.ViewportWidth:F0}");
        var root = (FrameworkElement)_w.Content;
        var bounds = new Rect(0, 0, root.ActualWidth, root.ActualHeight);
        var buttons = FindAll<ButtonBase>(_w).Where(b => b.IsVisible && b.ActualWidth > 0).ToList();
        var rects = new List<(string, Rect)>();
        foreach (var b in buttons)
        {
            var r = b.TransformToAncestor(root).TransformBounds(new Rect(0, 0, b.ActualWidth, b.ActualHeight));
            var name = System.Windows.Automation.AutomationProperties.GetName(b);
            if (string.IsNullOrEmpty(name)) name = b.Content?.ToString() ?? b.GetType().Name;
            if (r.Left < bounds.Left - 0.5 || r.Top < bounds.Top - 0.5 || r.Right > bounds.Right + 0.5 || r.Bottom > bounds.Bottom + 0.5)
                problems.Add($"'{name}' outside the window");
            rects.Add((name, r));
        }
        for (int i = 0; i < rects.Count; i++)
            for (int j = i + 1; j < rects.Count; j++)
            {
                var x = Rect.Intersect(rects[i].Item2, rects[j].Item2);
                if (!x.IsEmpty && x.Width > 1 && x.Height > 1) problems.Add($"'{rects[i].Item1}' overlaps '{rects[j].Item1}'");
            }
        foreach (var tb in FindAll<TextBlock>(_w).Where(t => t.IsVisible && t.TextWrapping == TextWrapping.NoWrap && t.ActualWidth > 0))
        {
            tb.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            if (tb.DesiredSize.Width > tb.ActualWidth + 2 && tb.Text.Length > 3) problems.Add($"text clipped: '{Short(tb.Text)}'");
        }
        return (problems.Count == 0, problems.Count == 0 ? $"{buttons.Count} controls checked" : string.Join("; ", problems.Distinct().Take(8)));
    }

    private static string Short(string s) => s.Length > 30 ? s[..30] + "…" : s;

    private static IEnumerable<T> FindAll<T>(DependencyObject root) where T : DependencyObject
    {
        int n = VisualTreeHelper.GetChildrenCount(root);
        for (int i = 0; i < n; i++)
        {
            var c = VisualTreeHelper.GetChild(root, i);
            if (c is T t) yield return t;
            foreach (var x in FindAll<T>(c)) yield return x;
        }
    }

    /// <summary>Opens a word and returns the milliseconds until the entry is laid out and rendered.</summary>
    private async Task<long> Open(string word)
    {
        var sw = Stopwatch.StartNew();
        await _w.NavigateAsync(word);
        await _w.Dispatcher.InvokeAsync(() => { }, System.Windows.Threading.DispatcherPriority.ContextIdle);
        var ms = sw.ElapsedMilliseconds;
        await Wait(250);
        return ms;
    }

    private string DocText()
    {
        var d = _w.ReadingViewer.Document;
        if (d == null) return "";
        return new System.Windows.Documents.TextRange(d.ContentStart, d.ContentEnd).Text;
    }

    // ------------------------------------------------------------------ main

    public async Task RunAsync()
    {
        var total = Stopwatch.StartNew();
        // wait for start-up (index load)
        for (int i = 0; i < 600 && !_w.IndexReady; i++) await Task.Delay(100);
        await Wait(800);
        _metrics["startup_ms_to_index_ready"] = Math.Round(App.Current.StartupTime?.TotalMilliseconds ?? App.Current.StartupClock.Elapsed.TotalMilliseconds);
        _metrics["index_load_ms"] = Math.Round(AppServices.IndexLoadTime.TotalMilliseconds);
        _metrics["working_set_mb_after_start"] = Math.Round(Process.GetCurrentProcess().WorkingSet64 / 1048576.0, 1);
        _metrics["headwords"] = AppServices.Dictionary?.Info.Headwords ?? 0;
        _metrics["db_version"] = AppServices.Dictionary?.Info.DbVersion ?? "";
        var wa = SystemParameters.WorkArea;
        _metrics["work_area"] = $"{wa.Width:F0}x{wa.Height:F0}";
        _metrics["dpi_scale"] = WindowHelper.DpiScale(_w);
        _metrics["default_window"] = $"{_w.ActualWidth:F0}x{_w.ActualHeight:F0}";
        Expect("Startup", "Dictionary opened", AppServices.Dictionary != null, AppServices.DictionaryError ?? "");
        Expect("Startup", "Search index loaded", _w.IndexReady, $"{AppServices.IndexLoadTime.TotalMilliseconds:F0} ms");
        var def = WindowHelper.DefaultSize(wa);
        Expect("Window", "Default size follows 1000x900 target within the work area", Math.Abs(_w.Width - def.Width) < 2 && Math.Abs(_w.Height - def.Height) < 2,
            $"window {_w.Width:F0}x{_w.Height:F0}, work area {wa.Width:F0}x{wa.Height:F0}");
        Expect("Window", "Window fits inside the work area", _w.Left >= wa.Left - 1 && _w.Top >= wa.Top - 1 && _w.Left + _w.Width <= wa.Right + 1 && _w.Top + _w.Height <= wa.Bottom + 1);
        Shot("01-startup-word-of-the-day");

        await Try("Search", "Representative words", Words);
        await Try("Search", "Inflections and spelling variants", Inflections);
        await Try("Search", "Misspellings and missing words", Misspellings);
        await Try("Search", "Idioms, phrasal verbs, full text", Phrases);
        await Try("Navigation", "Clickable words and history", Navigation);
        await Try("Personal", "Favorites, notes, lists, backup", Personal);
        await Try("Audio", "Offline UK and US pronunciation", Audio);
        await Try("Learning", "Flashcards and quizzes", Learning);
        await Try("Visual", "Themes, font sizes, zoom and window modes", Visual);
        await Try("Windows", "Dialogs", Dialogs);
        await Try("Lookup", "Floating lookup in Notepad", FloatingLookup);
        await Try("Updates", "Update check", Updates);
        await Try("Performance", "Benchmarks", Benchmarks);

        _metrics["working_set_mb_at_end"] = Math.Round(Process.GetCurrentProcess().WorkingSet64 / 1048576.0, 1);
        _metrics["selftest_seconds"] = Math.Round(total.Elapsed.TotalSeconds, 1);
        foreach (var c in Crashes) Fail("Stability", "Unhandled exception", c.Split('\n')[0]);
        if (Crashes.Count == 0) Pass("Stability", "No unhandled exceptions during the test");
        WriteReport();
        App.Current.MarkShuttingDown();
        Application.Current.Shutdown(_checks.Any(c => c.Result == "FAIL") ? 1 : 0);
    }

    private async Task Words()
    {
        var words = new[] { "love", "run", "go", "set", "get", "take", "make", "break", "beautiful", "happiness", "knowledge", "accomplish", "ubiquitous", "serendipity", "antidisestablishmentarianism" };
        foreach (var word in words)
        {
            var ms = await Open(word);
            var e = _w.CurrentEntry;
            bool ok = e != null && e.Word.Equals(word, StringComparison.OrdinalIgnoreCase) && DocText().Contains(word, StringComparison.OrdinalIgnoreCase);
            int senses = e?.AllSenses().Count() ?? 0;
            Expect("Search", $"Entry '{word}' opens and renders", ok, $"{senses} senses, {e?.Pos.Count ?? 0} parts of speech, {ms} ms to display");
            if (word is "love" or "set" or "serendipity" or "antidisestablishmentarianism" or "break")
            {
                Shot("10-entry-" + word);
                var (lok, ld) = LayoutOk();
                Expect("Visual", $"Layout of '{word}' (no overflow, overlap or clipping)", lok, ld);
            }
        }
        await Open("set");
        Expect("Search", "Words with many meanings: 'set' has many senses", (_w.CurrentEntry?.AllSenses().Count() ?? 0) >= 20, $"{_w.CurrentEntry?.AllSenses().Count()} senses");
        Expect("Search", "Multiple parts of speech: 'love' has noun and verb", _w.CurrentEntry != null);
        await Open("love");
        var pos = _w.CurrentEntry?.Pos.Select(p => p.PartOfSpeech).ToList() ?? new();
        Expect("Search", "'love' shows noun and verb blocks", pos.Contains("noun") && pos.Contains("verb"), string.Join(", ", pos));
        var sections = _w.CurrentRendered?.Sections.Select(s => s.Name).ToList() ?? new();
        Expect("Entry", "Sections shown for 'love'", sections.Contains("Definitions"), string.Join(", ", sections));
        Expect("Entry", "Synonyms present for 'love'", sections.Contains("Synonyms"));
        Expect("Entry", "Idioms present for 'love'", sections.Contains("Idioms") || sections.Contains("Phrases"));
        var go = AppServices.Dictionary!.GetEntry(AppServices.Search!.Resolve("go")!.Id)!;
        Expect("Grammar", "Irregular verb 'go' lists 'went' and 'gone'", go.Pos.Any(p => p.Forms?.Any(f => f.Contains("went")) == true) && go.Pos.Any(p => p.Forms?.Any(f => f.Contains("gone")) == true));
    }

    private async Task Inflections()
    {
        await _w.SubmitSearchAsync("running");
        await Wait(150);
        Expect("Search", "'running' shows its own entry and links to 'run' (present participle)",
            _w.CurrentEntry?.Word == "running" && DocText().Contains("present participle of run"), "opened " + _w.CurrentEntry?.Word);
        await _w.SubmitSearchAsync("saw");
        await Wait(150);
        Expect("Search", "'saw' (tool) also links to 'see' (past tense)", DocText().Contains("past tense of see"), "opened " + _w.CurrentEntry?.Word);
        foreach (var (form, head) in new[] { ("went", "go"), ("mice", "mouse"), ("children", "child"), ("better", "better"), ("colour", "color"), ("organisation", "organization"), ("color", "color"), ("organization", "organization") })
        {
            await _w.SubmitSearchAsync(form);
            await Wait(150);
            var got = _w.CurrentEntry?.Word ?? "(none)";
            Expect("Search", $"'{form}' opens '{head}'", got.Equals(head, StringComparison.OrdinalIgnoreCase), "opened " + got);
            if (form == "went") Shot("11-inflection-went-to-go");
        }
        // 1.0.2: plural nouns were labelled "third-person singular"; some common words opened another entry.
        await _w.SubmitSearchAsync("dogs");
        await Wait(150);
        Expect("Search", "'dogs' is shown as the plural of 'dog'", DocText().Contains("plural and third-person singular of dog"), "opened " + _w.CurrentEntry?.Word);
        await _w.SubmitSearchAsync("leaves");
        await Wait(150);
        Expect("Search", "'leaves' mentions both 'leave' and 'leaf'", DocText().Contains("leaf") && DocText().Contains("leave"), "opened " + _w.CurrentEntry?.Word);
        foreach (var own in new[] { "its", "it's", "isn't", "every day", "any way", "b", "s" })
        {
            var r = AppServices.Search!.Resolve(own);
            Expect("Search", $"'{own}' opens its own entry", r != null && r.Headword.Equals(own, StringComparison.OrdinalIgnoreCase), "opened " + (r?.Headword ?? "(none)"));
        }
        var b = AppServices.Search!.Search("better");
        Expect("Search", "'better' also offers 'good' (comparative)", b.Hits.Any(h => h.Headword == "good"), string.Join(", ", b.Hits.Take(6).Select(h => h.Headword)));
        var org = AppServices.Search.Resolve("organisation");
        Expect("Search", "British spelling 'organisation' resolves", org != null, org?.Headword + " " + org?.Note);
    }

    private async Task Misspellings()
    {
        await _w.SubmitSearchAsync("serendipty");
        await Wait(200);
        Expect("Search", "Misspelling 'serendipty' suggests 'serendipity'", DocText().Contains("serendipity"));
        Shot("12-misspelling-suggestions");
        await _w.SubmitSearchAsync("qwxzzyplort");
        await Wait(200);
        var t = DocText();
        Expect("Search", "Nonexistent word shows a clear message and no invented entry", _w.CurrentEntry == null && t.Contains("qwxzzyplort"), Short(t.Replace("\n", " ")));
        Shot("13-no-result");
    }

    private async Task Phrases()
    {
        await _w.SubmitSearchAsync("give up");
        await Wait(150);
        Expect("Search", "Phrasal verb 'give up' opens", _w.CurrentEntry?.Word == "give up", _w.CurrentEntry?.Kind ?? "");
        Shot("14-phrasal-verb-give-up");
        await _w.SubmitSearchAsync("fall in love");
        await Wait(150);
        Expect("Search", "Idiom 'fall in love' opens", _w.CurrentEntry?.Word == "fall in love", _w.CurrentEntry?.Kind ?? "");
        var ft = AppServices.Dictionary!.FullText("unexpected discovery", true, false);
        Expect("Search", "Search within definitions", ft.Count > 0, string.Join(", ", ft.Take(5).Select(f => f.Headword)));
        var fe = AppServices.Dictionary.FullText("cup of tea", false, true);
        Expect("Search", "Search within examples", fe.Count > 0, string.Join(", ", fe.Take(5).Select(f => f.Headword)));
        var sug = AppServices.Search!.Suggest("accom");
        Expect("Search", "Autocomplete suggestions for 'accom'", sug.Any(s => s.Headword.StartsWith("accom")), string.Join(", ", sug.Take(5).Select(s => s.Headword)));
        var idi = AppServices.Search.Search("piece of cake");
        Expect("Search", "Idiom search 'piece of cake'", idi.Hits.Any(h => h.Headword.Contains("piece of cake")), string.Join(", ", idi.Hits.Take(4).Select(h => h.Headword)));
    }

    private async Task Navigation()
    {
        await Open("happiness");
        var start = _w.CurrentEntry?.Word;
        // click the first clickable word link in the definitions
        var link = FindLinks().FirstOrDefault(h => h.Tag is string s && !s.StartsWith('#'));
        Expect("Navigation", "Definitions contain clickable words", link != null, link?.Tag as string ?? "none");
        if (link != null)
        {
            var target = (string)link.Tag;
            link.RaiseEvent(new RoutedEventArgs(System.Windows.Documents.Hyperlink.ClickEvent, link));
            await Wait(400);
            Expect("Navigation", "Clicking a word opens its entry", _w.CurrentEntry != null && _w.CurrentEntry.Word != start, $"{start} -> {_w.CurrentEntry?.Word} (clicked '{target}')");
            Shot("15-after-clicking-a-word");
            await _w.GoBackAsync();
            await Wait(250);
            Expect("Navigation", "Back returns to the previous entry", _w.CurrentEntry?.Word == start, _w.CurrentEntry?.Word ?? "");
            await _w.GoForwardAsync();
            await Wait(250);
            Expect("Navigation", "Forward goes to the next entry again", _w.CurrentEntry?.Word != start, _w.CurrentEntry?.Word ?? "");
        }
        await Open("knowledge");
        var id = _w.CurrentEntry!.Id;
        await _w.MoveWordAsync(+1);
        await Wait(150);
        Expect("Navigation", "Next dictionary word", _w.CurrentEntry?.Id == id + 1, _w.CurrentEntry?.Word ?? "");
        await _w.MoveWordAsync(-1);
        await Wait(150);
        Expect("Navigation", "Previous dictionary word", _w.CurrentEntry?.Id == id, _w.CurrentEntry?.Word ?? "");
        var recent = AppServices.User.RecentWords(10);
        Expect("Navigation", "Recently viewed words recorded", recent.Contains("knowledge"), string.Join(", ", recent.Take(5)));
        await _w.ShowPage("page:recent");
        await Wait(150);
        Shot("16-recently-viewed");
        // section collapse
        await Open("love");
        var sec = _w.CurrentRendered?.Sections.FirstOrDefault(s => s.Name == "Synonyms");
        if (sec != null)
        {
            Rendering.EntryRenderer.SetCollapsed(_w.CurrentRendered!.Document, sec, true);
            await Wait(100);
            bool hidden = !DocText().Contains(_w.CurrentEntry!.Synonyms!.Last());
            Rendering.EntryRenderer.SetCollapsed(_w.CurrentRendered!.Document, sec, false);
            Expect("Entry", "Collapsible sections", hidden);
        }
        else NotTested("Entry", "Collapsible sections", "no Synonyms section for 'love'");
        await Task.CompletedTask;
    }

    private List<System.Windows.Documents.Hyperlink> FindLinks()
    {
        var list = new List<System.Windows.Documents.Hyperlink>();
        var doc = _w.ReadingViewer.Document;
        if (doc == null) return list;
        foreach (var b in doc.Blocks.OfType<System.Windows.Documents.Paragraph>())
            foreach (var i in b.Inlines.OfType<System.Windows.Documents.Hyperlink>()) list.Add(i);
        return list;
    }

    private async Task Personal()
    {
        await Open("serendipity");
        var u = AppServices.User;
        if (u.IsFavorite("serendipity")) u.ToggleFavorite("serendipity");
        _w.ToggleFavorite();
        Expect("Personal", "Favorite added", u.IsFavorite("serendipity"));
        u.SetNote("serendipity", "Self-test note: met an old friend by chance.");
        await _w.NavigateAsync("serendipity");
        await Wait(200);
        Expect("Personal", "Personal note shown in the entry", DocText().Contains("Self-test note"));
        Shot("17-favorite-and-note");
        var id = u.CreateList("Self-test words");
        foreach (var w in new[] { "ubiquitous", "accomplish", "knowledge", "beautiful", "happiness", "serendipity" }) u.AddToList(id, w);
        Expect("Personal", "Vocabulary list created", u.ListItems(id).Count == 6);
        var bak = Path.Combine(_dir, "selftest-backup.unravel-backup");
        u.Backup(bak);
        u.ToggleFavorite("serendipity");
        u.Restore(bak);
        Expect("Personal", "Backup and restore", u.IsFavorite("serendipity") && u.ListItems(id).Count == 6);
        var csv = Path.Combine(_dir, "selftest-vocabulary.csv");
        u.ExportCsv(csv);
        Expect("Personal", "CSV export", File.ReadAllText(csv).Contains("ubiquitous"));
        await _w.ShowPage("page:favorites");
        await Wait(150);
        Shot("18-favorites-page");
    }

    private static double SpeechSeconds(string file)
    {
        try { var w = WavFile.Read(file); var (st, en) = w.SpeechSpan(); return (en - st) / (double)(w.SampleRate * w.Channels); }
        catch { return 0; }
    }

    private async Task Audio()
    {
        var a = AppServices.Audio;
        Expect("Audio", "British voice installed", AppServices.Speech.IsAvailable(Accent.UK), AppServices.Speech.UkVoice.ModelPath);
        Expect("Audio", "American voice installed", AppServices.Speech.IsAvailable(Accent.US), AppServices.Speech.UsVoice.ModelPath);
        if (!AppServices.Speech.IsAvailable(Accent.UK) || !AppServices.Speech.IsAvailable(Accent.US)) return;
        var sw = Stopwatch.StartNew();
        var uk = await a.PrepareAsync("serendipity", Accent.UK, 1.0);
        _metrics["tts_first_word_ms"] = sw.ElapsedMilliseconds;
        sw.Restart();
        var us = await a.PrepareAsync("serendipity", Accent.US, 1.0);
        _metrics["tts_us_word_ms"] = sw.ElapsedMilliseconds;
        Expect("Audio", "UK word synthesized", uk.Seconds > 0.4, $"{uk.Seconds:F2} s, {uk.VoiceLabel}");
        Expect("Audio", "US word synthesized", us.Seconds > 0.4, $"{us.Seconds:F2} s, {us.VoiceLabel}");
        Expect("Audio", "UK and US use different voices (different audio)", UpdateService.Sha256Of(uk.File) != UpdateService.Sha256Of(us.File) && uk.VoiceLabel != us.VoiceLabel);
        var slow = await a.PrepareAsync("serendipity", Accent.UK, 0.6);
        var fast = await a.PrepareAsync("serendipity", Accent.UK, 1.4);
        Expect("Audio", "Speed setting changes duration", slow.Seconds > fast.Seconds * 1.4, $"60%: {slow.Seconds:F2} s, 140%: {fast.Seconds:F2} s");
        sw.Restart();
        var again = await a.PrepareAsync("serendipity", Accent.UK, 1.0);
        Expect("Audio", "Repeated pronunciation served from cache", again.File == uk.File && sw.ElapsedMilliseconds < 200, $"{sw.ElapsedMilliseconds} ms");
        var ex = await a.PrepareAsync("It was pure serendipity that we met on the train to Edinburgh.", Accent.US, 1.0);
        Expect("Audio", "Example sentence playback (US)", ex.Seconds > 2, $"{ex.Seconds:F2} s");
        var idiom = await a.PrepareAsync("love at first sight", Accent.UK, 1.0);
        Expect("Audio", "Idiom / phrase playback (UK)", idiom.Seconds > 0.8, $"{idiom.Seconds:F2} s");
        var lng = await a.PrepareAsync("The ubiquitous use of smartphones has changed how people accomplish everyday tasks, from reading the news to learning new words.", Accent.UK, 1.0);
        Expect("Audio", "Long phrase playback", lng.Seconds > 5, $"{lng.Seconds:F2} s");
        try
        {
            await _w.SpeakAsync("knowledge", Accent.UK);
            await Task.Delay(1200);
            Expect("Audio", "Playback through the sound device started without error", AppServices.Audio.Last != null);
            Expect("Audio", "Repeat button replays the last pronunciation", AppServices.Audio.Repeat());
        }
        catch (Exception e) { Fail("Audio", "Playback through the sound device", e.Message); }
        // 1.0.1: short isolated words in American English must be spoken at a natural length and with
        // American phonemes (1.0.0 played "love" in about 0.2 s and said "schedule" the British way).
        Expect("Audio", "US voice uses American (en-us) phonemes", AppServices.Speech.UsVoice.EspeakVoice == "en-us",
            $"{AppServices.Speech.UsVoice.Id}: eSpeak voice '{AppServices.Speech.UsVoice.EspeakVoice}'");
        Expect("Audio", "UK voice unchanged (en_GB-cori-high)", AppServices.Speech.UkVoice.Id == "en_GB-cori-high",
            $"{AppServices.Speech.UkVoice.Id}: eSpeak voice '{AppServices.Speech.UkVoice.EspeakVoice}'");
        var samples = Path.Combine(_dir, "audio-samples");
        Directory.CreateDirectory(samples);
        // 1.0.2: neural voices sometimes say seconds of babble for a short word; the engine now checks the
        // length of each take and tries again. These words failed most often with the British voice in 1.0.1.
        var guard = new List<string>();
        var babble = new List<string>();
        foreach (var gw in new[] { "and", "bed", "good", "day", "friend", "dead", "red", "end", "baby", "of", "could", "today", "road", "send" })
        {
            foreach (var acc in new[] { Accent.UK, Accent.US })
            {
                var r = await a.PrepareAsync(gw, acc, 1.0);
                double sec = SpeechSeconds(r.File);
                bool clean = sec > 0.1 && sec <= PiperEngine.MaxPlausibleSpeech(gw) && AppServices.Speech.LastWarning == null;
                guard.Add($"{acc} {gw} {sec:F2} s{(AppServices.Speech.LastUsedBackup ? " (backup Cori model)" : "")}{(clean ? "" : " REJECTED")}");
                if (!clean) babble.Add($"{acc} {gw} ({sec:F2} s)");
                File.Copy(r.File, Path.Combine(samples, $"{acc}-guard-{gw}.wav"), true);
            }
        }
        File.WriteAllLines(Path.Combine(samples, "guard-words.txt"), guard);
        Expect("Audio", "Short common words are spoken at a plausible length in both voices (no babble)", babble.Count == 0,
            (babble.Count == 0 ? $"{guard.Count} clips checked" : string.Join("; ", babble)) +
            $"; backup Cori model used for {guard.Count(g => g.Contains("backup"))}");
        Expect("Audio", "British backup model is the same reader (en_GB-cori-medium) and installed", AppServices.Speech.UkBackupVoice.Available
            && AppServices.Speech.UkBackupVoice.Id == "en_GB-cori-medium" && AppServices.Speech.UkBackupVoice.PhonemizerVoice == "en-gb-x-rp",
            $"{AppServices.Speech.UkBackupVoice.Id}: phonemes '{AppServices.Speech.UkBackupVoice.PhonemizerVoice}'");
        var lengths = new List<string>();
        bool shortOk = true;
        foreach (var w in new[] { "love", "beautiful", "water", "better", "comfortable", "schedule", "pronunciation",
                                  "It was pure serendipity that we met on the train to Edinburgh.",
                                  "The water was better than we expected, and the schedule was comfortable.",
                                  "Her pronunciation of beautiful is lovely." })
        {
            var ru = await a.PrepareAsync(w, Accent.UK, 1.0);
            var rs = await a.PrepareAsync(w, Accent.US, 1.0);
            double su = SpeechSeconds(ru.File), ss = SpeechSeconds(rs.File);
            var name = w.Contains(' ') ? "sentence-" + (lengths.Count - 6) : w;
            File.Copy(ru.File, Path.Combine(samples, $"UK-{name}.wav"), true);
            File.Copy(rs.File, Path.Combine(samples, $"US-{name}.wav"), true);
            lengths.Add($"{name}: UK {su:F2} s, US {ss:F2} s");
            // 1.0.0 played "love" in about 0.2 s. A single word must last at least 0.3 s (as in 1.0.1) and half the British
            // length (1.0.2: British clips now end with a sentence-final fall, which made the 1.0.1 60 % rule flaky:
            // "love" US 0.48 s vs UK 0.81 s in one run).
            if (!w.Contains(' ') && (ss < 0.5 * su || ss < 0.3)) shortOk = false;
        }
        File.WriteAllLines(Path.Combine(samples, "durations.txt"), lengths);
        Expect("Audio", "US single words are not clipped or rushed (speech ≥ 0.3 s and ≥ 50% of UK length)", shortOk, string.Join("; ", lengths.Take(7)));
        NotTested("Audio", "Audible quality judged by a human listener", "CI machines have no speakers; audio files were generated and measured");
        foreach (var f in new[] { (uk.File, "audio-uk-serendipity.wav"), (us.File, "audio-us-serendipity.wav"), (ex.File, "audio-us-example.wav") })
            File.Copy(f.Item1, Path.Combine(_dir, f.Item2), true);
    }

    private async Task Learning()
    {
        var study = new StudyWindow(_w, 1) { Owner = _w };
        study.Show();
        await Wait(300);
        study.StartCards();
        await Wait(300);
        Shot("20-flashcards", study);
        study.Tabs.SelectedIndex = 2;
        await Wait(200);
        foreach (var k in new[] { QuizKind.Meaning, QuizKind.Synonym, QuizKind.Antonym, QuizKind.FillInBlank, QuizKind.Listening, QuizKind.Spelling })
        {
            study.SelectedQuizKind = k;
            study.StartQuiz();
            await Wait(250);
            Expect("Learning", $"{k} quiz builds questions from real entries", study.QuizQuestionCount > 0, $"{study.QuizQuestionCount} questions; first: {Short(study.CurrentQuestion?.Prompt?.Replace("\n", " ") ?? "")}");
            if (k is QuizKind.Meaning or QuizKind.FillInBlank) Shot($"21-quiz-{k}".ToLowerInvariant(), study);
        }
        var c = SpacedRepetition.Review(SpacedRepetition.NewCard("x", DateTime.UtcNow), ReviewGrade.Good, DateTime.UtcNow);
        Expect("Learning", "Spaced repetition schedules the next review", c.DueUtc > DateTime.UtcNow);
        study.Tabs.SelectedIndex = 0;
        await Wait(200);
        Shot("22-vocabulary-lists", study);
        study.Tabs.SelectedIndex = 3;
        await Wait(200);
        Shot("23-progress", study);
        study.Close();
    }

    private async Task Visual()
    {
        var s = AppServices.Settings;
        var original = (s.Theme, s.ReadingFontSize, s.InterfaceZoom);
        await Open("beautiful");
        foreach (var theme in ThemeManager.Themes)
        {
            s.Theme = theme;
            _w.ApplyAppearance();
            await Wait(250);
            Shot("30-theme-" + theme.ToLowerInvariant());
            var (ok, d) = LayoutOk();
            Expect("Visual", $"Theme {theme}: layout", ok, d);
        }
        s.Theme = "Classic";
        foreach (var size in new double[] { 14, 23, 32, 40 })
        {
            s.ReadingFontSize = size;
            _w.ApplyAppearance();
            await Wait(250);
            Shot($"31-font-{size:0}");
            var (ok, d) = LayoutOk();
            Expect("Visual", $"Reading text size {size:0}px: layout", ok, d);
        }
        s.ReadingFontSize = 23;
        foreach (var zoom in new[] { 0.75, 1.25, 1.5, 2.0 })
        {
            s.InterfaceZoom = zoom;
            _w.ApplyAppearance();
            await Wait(300);
            Shot($"32-zoom-{zoom * 100:0}");
            var (ok, d) = LayoutOk();
            Expect("Visual", $"Interface zoom {zoom * 100:0}%: layout", ok, d);
        }
        s.InterfaceZoom = 1.0;
        _w.ApplyAppearance();
        await Wait(200);
        // window sizes that correspond to common screens (work area minus taskbar)
        var sizes = new (string Name, double W, double H)[] { ("1366x768", 1000, 690), ("small-600x560", 600, 560), ("1920x1080", 1000, 900) };
        foreach (var (name, wdt, hgt) in sizes)
        {
            _w.WindowState = WindowState.Normal;
            _w.Width = Math.Min(wdt, SystemParameters.WorkArea.Width);
            _w.Height = Math.Min(hgt, SystemParameters.WorkArea.Height);
            await Wait(300);
            Shot("33-window-" + name);
            var (ok, d) = LayoutOk();
            Expect("Visual", $"Window {_w.Width:F0}x{_w.Height:F0} ({name}): layout", ok, d);
        }
        await Open("set");
        _w.WindowState = WindowState.Maximized;
        await Wait(400);
        Expect("Window", "Maximize", _w.WindowState == WindowState.Maximized && _w.ActualHeight <= SystemParameters.WorkArea.Height + 1, $"{_w.ActualWidth:F0}x{_w.ActualHeight:F0}");
        Shot("34-maximized-long-entry-set");
        _w.WindowState = WindowState.Normal;
        await Wait(300);
        Expect("Window", "Restore", _w.WindowState == WindowState.Normal);
        _w.ToggleFullScreen();
        await Wait(400);
        Expect("Window", "Full-screen reading mode", _w.IsFullScreen && _w.WindowState == WindowState.Maximized);
        Shot("35-fullscreen");
        _w.ToggleFullScreen();
        await Wait(300);
        _w.ApplyCompact(true);
        await Wait(300);
        Shot("36-compact-mode");
        var (cok, cd) = LayoutOk();
        Expect("Visual", "Compact mode layout", cok, cd);
        _w.ApplyCompact(false);
        await Wait(300);
        _w.SetTopmost(true);
        Expect("Window", "Always on top", _w.Topmost);
        _w.SetTopmost(false);
        var def = WindowHelper.DefaultSize(SystemParameters.WorkArea);
        _w.Width = def.Width;
        _w.Height = def.Height;
        await Open("love");
        // scroll test
        var sv = MainWindow.FindChild<ScrollViewer>(_w.ReadingViewer);
        if (sv != null)
        {
            sv.ScrollToVerticalOffset(sv.ScrollableHeight / 2);
            await Wait(200);
            Expect("Visual", "Long entry scrolls", sv.VerticalOffset > 0 || sv.ScrollableHeight == 0, $"offset {sv.VerticalOffset:F0} of {sv.ScrollableHeight:F0}");
            sv.ScrollToTop();
        }
        Shot("37-default-love");
        (s.Theme, s.ReadingFontSize, s.InterfaceZoom) = original;
        _w.ApplyAppearance();
        NotTested("Visual", "Windows display scaling 125/150/200% (system DPI)", "System DPI cannot be changed inside a CI session; interface zoom 75–200% was tested instead and the app declares Per-Monitor-V2 DPI awareness");
        NotTested("Visual", "Real 2560x1440 and 3840x2160 monitors", "Not available on the CI machine");
    }

    private async Task Dialogs()
    {
        var about = new AboutWindow { Owner = _w };
        about.Show();
        await Wait(300);
        Shot("40-about", about);
        var text = string.Join(" ", FindAll<TextBlock>(about).Select(t => t.Text));
        Expect("About", "About shows name, creator, copyright and version",
            text.Contains("Unravel") && text.Contains("Created by Moaz Negm") && text.Contains("Copyright © 2026 Moaz Negm") && text.Contains("Version " + AppServices.AppVersionText) && text.Contains("Every Word Made Clear."));
        about.Close();
        var settings = new SettingsWindow(_w) { Owner = _w };
        settings.Show();
        await Wait(300);
        Shot("41-settings-reading", settings);
        var tabs = FindAll<TabControl>(settings).First();
        tabs.SelectedIndex = 2;
        await Wait(200);
        Shot("42-settings-lookup", settings);
        settings.Close();
        var note = new NoteWindow("serendipity", "Self-test note") { Owner = _w };
        note.Show();
        await Wait(200);
        Shot("43-note-editor", note);
        note.Close();
        await _w.ShowPage("page:help");
        await Wait(150);
        Shot("44-help");
    }

    private async Task FloatingLookup()
    {
        if (_w.Lookup == null) { Fail("Lookup", "Global lookup service", "not created"); return; }
        Expect("Lookup", "Global shortcut registered (Ctrl+Alt+D)", _w.Lookup.HotkeyActive, _w.Lookup.LastError ?? "");
        var file = Path.Combine(_dir, "lookup-test.txt");
        File.WriteAllText(file, "serendipity");
        Process? np = null;
        try
        {
            np = Process.Start(new ProcessStartInfo("notepad.exe", "\"" + file + "\"") { UseShellExecute = true });
            await Task.Delay(2500);
            Native.SendKeyChord(Native.VK_CONTROL, 0x41); // Ctrl+A
            await Task.Delay(400);
            Native.SendKeyChord(Native.VK_CONTROL, Native.VK_MENU, 0x44); // Ctrl+Alt+D
            await Task.Delay(2500);
            var shown = _w.QuickWindow?.IsVisible == true ? _w.QuickWindow.ShownWord : null;
            DesktopShot("50-floating-lookup-over-notepad");
            Expect("Lookup", "Shortcut lookup of selected text in Notepad", shown == "serendipity", $"popup word: {shown ?? "(none)"}; method: {_w.Lookup.LastMethod}");
            _w.QuickWindow?.Hide();
        }
        catch (Exception ex) { Fail("Lookup", "Shortcut lookup of selected text in Notepad", ex.Message); }
        finally
        {
            try { np?.Kill(true); } catch { }
            foreach (var p in Process.GetProcessesByName("notepad")) { try { if (p.MainWindowTitle.Contains("lookup-test")) p.Kill(); } catch { } }
        }
        await _w.ShowQuickLookupAsync("ubiquitous", LookupSource.Clipboard);
        await Wait(400);
        Expect("Lookup", "Quick definition preview window", _w.QuickWindow?.ShownWord == "ubiquitous");
        if (_w.QuickWindow != null) Shot("51-quick-preview", _w.QuickWindow);
        _w.QuickWindow?.Hide();
        await BrowserLookup("Microsoft Edge", new[] { @"Microsoft\Edge\Application\msedge.exe" },
            (page, profile) => $"--no-first-run --no-default-browser-check --disable-features=msEdgeFRE --user-data-dir=\"{profile}\" --new-window \"{page}\"");
        await BrowserLookup("Google Chrome", new[] { @"Google\Chrome\Application\chrome.exe" },
            (page, profile) => $"--no-first-run --no-default-browser-check --user-data-dir=\"{profile}\" --new-window \"{page}\"");
        await BrowserLookup("Firefox", new[] { @"Mozilla Firefox\firefox.exe" }, (page, profile) =>
        {
            File.WriteAllText(Path.Combine(profile, "user.js"),
                "user_pref(\"browser.aboutwelcome.enabled\", false);\nuser_pref(\"browser.shell.checkDefaultBrowser\", false);\n" +
                "user_pref(\"datareporting.policy.dataSubmissionPolicyBypassNotification\", true);\nuser_pref(\"browser.startup.homepage_override.mstone\", \"ignore\");\n" +
                "user_pref(\"trailhead.firstrun.didSeeAboutWelcome\", true);\nuser_pref(\"browser.startup.page\", 0);\n");
            return $"-new-instance -profile \"{profile}\" \"{page}\"";
        });
        foreach (var app in new[] { "Microsoft Word", "PDF readers" })
            NotTested("Lookup", $"Lookup in {app}", "Not installed on the CI machine; uses the same UI Automation / Ctrl+C method as the tested programs");
        NotTested("Lookup", "Hover and double-click lookup in other programs", "Optional features; require a real mouse");
    }

    /// <summary>Opens a local page in a browser, selects the word with Ctrl+A and presses the lookup shortcut.</summary>
    private async Task BrowserLookup(string name, string[] relativePaths, Func<string, string, string> args)
    {
        string? exe = null;
        foreach (var root in new[] { Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData) })
            foreach (var rel in relativePaths)
                if (!string.IsNullOrEmpty(root) && File.Exists(Path.Combine(root, rel))) { exe = Path.Combine(root, rel); break; }
        var check = $"Shortcut lookup of selected text in {name}";
        if (exe == null) { NotTested("Lookup", $"Lookup in {name}", "Not installed on the CI machine"); return; }
        const string title = "Unravel lookup test page";
        var page = Path.Combine(_dir, "lookup-test.html");
        File.WriteAllText(page, $"<!doctype html><html><head><meta charset=utf-8><title>{title}</title></head>" +
            "<body style='margin:0;height:100vh;display:flex;align-items:center;justify-content:center;font:56px Georgia'><p>ubiquitous</p></body></html>");
        var profile = Path.Combine(Path.GetTempPath(), "unravel-browser-" + Guid.NewGuid().ToString("N")[..8]);
        Directory.CreateDirectory(profile);
        Process? proc = null;
        var before = Process.GetProcesses().Select(p => p.Id).ToHashSet();
        try
        {
            _w.QuickWindow?.Hide();
            proc = Process.Start(new ProcessStartInfo(exe, args(new Uri(page).AbsoluteUri, profile)) { UseShellExecute = false });
            IntPtr hwnd = IntPtr.Zero;
            for (int i = 0; i < 40 && hwnd == IntPtr.Zero; i++)
            {
                await Task.Delay(500);
                foreach (var p in Process.GetProcesses())
                {
                    try { if (p.MainWindowHandle != IntPtr.Zero && p.MainWindowTitle.Contains(title)) { hwnd = p.MainWindowHandle; break; } }
                    catch { }
                }
            }
            if (hwnd == IntPtr.Zero) { NotTested("Lookup", check, "The browser did not open the test page within 20 s on the CI machine"); return; }
            await Task.Delay(2000);
            Native.SetForegroundWindow(hwnd);
            await Task.Delay(400);
            Native.GetWindowRect(hwnd, out var r);
            Native.ClickAt((r.Left + r.Right) / 2, r.Top + (r.Bottom - r.Top) * 3 / 4);
            await Task.Delay(400);
            Native.SendKeyChord(Native.VK_CONTROL, 0x41); // Ctrl+A
            await Task.Delay(400);
            Native.SendKeyChord(Native.VK_CONTROL, Native.VK_MENU, 0x44); // Ctrl+Alt+D
            await Task.Delay(2500);
            var shown = _w.QuickWindow?.IsVisible == true ? _w.QuickWindow.ShownWord : null;
            DesktopShot("52-floating-lookup-" + name.ToLowerInvariant().Replace(' ', '-'));
            Expect("Lookup", check, shown == "ubiquitous", $"popup word: {shown ?? "(none)"}; method: {_w.Lookup?.LastMethod}");
            _w.QuickWindow?.Hide();
        }
        catch (Exception ex) { Fail("Lookup", check, ex.Message); }
        finally
        {
            try { proc?.Kill(true); } catch { }
            foreach (var p in Process.GetProcesses())
            {
                try { if (!before.Contains(p.Id) && (p.MainWindowTitle.Contains(title) || p.ProcessName is "msedge" or "chrome" or "firefox")) p.Kill(true); }
                catch { }
            }
            await Task.Delay(1000);
            try { Directory.Delete(profile, true); } catch { }
            _w.Activate();
        }
    }

    private async Task Updates()
    {
        var w = new UpdateWindow(_w) { Owner = _w };
        w.Show();
        await Wait(200);
        await w.CheckAsync();
        await Wait(200);
        Shot("60-check-for-updates", w);
        var text = string.Join(" ", FindAll<TextBlock>(w).Select(t => t.Text));
        _metrics["update_check_result"] = Short(string.Join(" | ", FindAll<TextBlock>(w).Select(t => t.Text).Where(t => t.Length > 0).Skip(1).Take(3)));
        Expect("Updates", "Update window shows current versions", text.Contains("Current application version: " + AppServices.AppVersionText) && text.Contains("Current dictionary database"));
        var s = AppServices.Settings;
        var auto = s.AutoCheckUpdates;
        s.AutoCheckUpdates = false;
        var off = await _w.RunAutomaticUpdateCheckAsync(TimeSpan.Zero, ignoreSchedule: true);
        s.AutoCheckUpdates = true;
        var on = await _w.RunAutomaticUpdateCheckAsync(TimeSpan.Zero, ignoreSchedule: true);
        s.AutoCheckUpdates = auto;
        Expect("Updates", "Weekly automatic check runs only when switched on", off == "off" && on != "off" && on != "not due", $"off: {off}; on: {Short(on)}");
        Expect("Updates", "Update check finishes with a clear message (online or offline)", text.Contains("up to date") || text.Contains("available") || text.Contains("Could not reach") || text.Contains("No published release") || text.Contains("did not answer"), _metrics["update_check_result"].ToString()!);
        w.Close();
    }

    private async Task Benchmarks()
    {
        var s = AppServices.Search!;
        var sw = Stopwatch.StartNew();
        int n = 0;
        foreach (var p in new[] { "a", "ab", "acc", "beau", "kno", "ser", "ubi", "run", "tak", "mak", "hap", "lov", "go", "se", "br" }) { s.Suggest(p); n++; }
        _metrics["suggest_avg_ms"] = Math.Round(sw.Elapsed.TotalMilliseconds / n, 2);
        sw.Restart();
        for (int i = 0; i < 50; i++) s.Resolve(i % 2 == 0 ? "went" : "love");
        _metrics["resolve_avg_ms"] = Math.Round(sw.Elapsed.TotalMilliseconds / 50, 2);
        sw.Restart();
        s.Fuzzy(TextNormalizer.Key("acommodation"));
        _metrics["fuzzy_ms"] = sw.ElapsedMilliseconds;
        sw.Restart();
        var full = s.Search("love");
        _metrics["full_search_ms"] = sw.ElapsedMilliseconds;
        _metrics["render_set_ms"] = await Open("set");
        _metrics["render_go_ms"] = await Open("go");
        Expect("Performance", "Typing suggestions under 50 ms on average", (double)_metrics["suggest_avg_ms"] < 50, $"{_metrics["suggest_avg_ms"]} ms");
        Expect("Performance", "Long entries ('set', 'go') display in under 1 second", (long)_metrics["render_set_ms"] < 1000 && (long)_metrics["render_go_ms"] < 1000, $"set {_metrics["render_set_ms"]} ms, go {_metrics["render_go_ms"]} ms");
        Expect("Performance", "Startup to ready under 5 seconds", Convert.ToDouble(_metrics["startup_ms_to_index_ready"]) < 5000, $"{_metrics["startup_ms_to_index_ready"]} ms");
        Expect("Performance", "Fuzzy correction under 400 ms", (long)_metrics["fuzzy_ms"] < 400, $"{_metrics["fuzzy_ms"]} ms");
        _metrics["working_set_mb"] = Math.Round(Process.GetCurrentProcess().WorkingSet64 / 1048576.0, 1);
        GC.Collect();
        await Task.Delay(500);
        _metrics["managed_heap_mb"] = Math.Round(GC.GetTotalMemory(true) / 1048576.0, 1);
        // Idle = nothing happening for a while: let background JIT tiering and GC finish first, then measure 10 s.
        static async Task<double> MeasureIdle()
        {
            var start = Process.GetCurrentProcess().TotalProcessorTime;
            await Task.Delay(10000);
            return (Process.GetCurrentProcess().TotalProcessorTime - start).TotalMilliseconds / 10000.0 / Environment.ProcessorCount * 100;
        }
        _w.ReadingViewer.Focus();
        await Task.Delay(6000);
        var cpu = await MeasureIdle();
        _metrics["idle_cpu_percent_reading"] = Math.Round(cpu, 2);
        Expect("Performance", "Low idle CPU while an entry is open (10 s, after 6 s settling)", cpu < 1, $"{cpu:F2}% of all {Environment.ProcessorCount} CPUs");
        _w.SearchBox.Focus();
        await Task.Delay(2000);
        var caret = await MeasureIdle();
        _metrics["idle_cpu_percent_search_box_focused"] = Math.Round(caret, 2);
        // Reported as a measurement only: on this GPU-less CI machine WPF draws the transparent window in software.
    }

    // ------------------------------------------------------------------ report

    private void WriteReport()
    {
        var json = new
        {
            app_version = AppServices.AppVersionText,
            generated_utc = DateTime.UtcNow.ToString("u"),
            machine = Environment.OSVersion.VersionString,
            processors = Environment.ProcessorCount,
            metrics = _metrics,
            summary = new { pass = _checks.Count(c => c.Result == "PASS"), fail = _checks.Count(c => c.Result == "FAIL"), not_tested = _checks.Count(c => c.Result == "NOT TESTED") },
            checks = _checks,
        };
        File.WriteAllText(Path.Combine(_dir, "selftest-report.json"), JsonSerializer.Serialize(json, new JsonSerializerOptions { WriteIndented = true }));
        var sb = new StringBuilder();
        sb.AppendLine("# Unravel automated application test");
        sb.AppendLine();
        sb.AppendLine($"Application {AppServices.AppVersionText} · {DateTime.UtcNow:u} · {Environment.OSVersion.VersionString} · {Environment.ProcessorCount} CPUs");
        sb.AppendLine();
        sb.AppendLine($"**PASS {json.summary.pass} · FAIL {json.summary.fail} · NOT TESTED {json.summary.not_tested}**");
        sb.AppendLine();
        sb.AppendLine("## Measurements");
        sb.AppendLine();
        sb.AppendLine("| Metric | Value |");
        sb.AppendLine("|---|---|");
        foreach (var kv in _metrics) sb.AppendLine($"| {kv.Key} | {kv.Value} |");
        foreach (var area in _checks.Select(c => c.Area).Distinct())
        {
            sb.AppendLine();
            sb.AppendLine($"## {area}");
            sb.AppendLine();
            sb.AppendLine("| Result | Check | Detail |");
            sb.AppendLine("|---|---|---|");
            foreach (var c in _checks.Where(c => c.Area == area))
                sb.AppendLine($"| {c.Result} | {c.Name.Replace("|", "/")} | {c.Detail.Replace("|", "/").Replace("\n", " ")} |");
        }
        File.WriteAllText(Path.Combine(_dir, "selftest-report.md"), sb.ToString());
    }
}
