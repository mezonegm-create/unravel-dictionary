using System.Diagnostics;
using System.Text;
using Microsoft.Data.Sqlite;
using Unravel.Core.Data;
using Unravel.Core.Search;
using Unravel.Core.Speech;
using Unravel.Core.Updates;

namespace Unravel.Core.Tests;

/// <summary>Audit probes (branch audit/deep-check-2026-12-21 only). They report; they do not fail the build.
/// Run when UNRAVEL_AUDIT_OUT is set and UNRAVEL_DB points at the real database.</summary>
public class AuditTests
{
    private static string? Db => Environment.GetEnvironmentVariable("UNRAVEL_DB");
    private static string? Out => Environment.GetEnvironmentVariable("UNRAVEL_AUDIT_OUT");
    private static string? SpeechDir => Environment.GetEnvironmentVariable("UNRAVEL_SPEECH");
    private static bool Ready => Out != null && Db != null && File.Exists(Db);

    private static void Write(string name, StringBuilder sb)
    {
        Directory.CreateDirectory(Out!);
        File.WriteAllText(Path.Combine(Out!, name + ".txt"), sb.ToString());
    }

    private static readonly HashSet<string> Offensive = new(StringComparer.OrdinalIgnoreCase)
        { "vulgar", "offensive", "derogatory", "slur", "ethnic", "pejorative" };

    [Fact]
    public void A_key_parity_with_builder()
    {
        if (!Ready) return;
        var sb = new StringBuilder();
        int bad = 0, n = 0, fbad = 0, fn = 0;
        using var c = new SqliteConnection($"Data Source={Db};Mode=ReadOnly");
        c.Open();
        using (var cmd = c.CreateCommand())
        {
            cmd.CommandText = "SELECT headword, norm FROM entries";
            using var r = cmd.ExecuteReader();
            while (r.Read())
            {
                n++;
                var h = r.GetString(0); var norm = r.GetString(1);
                var k = TextNormalizer.Key(h);
                if (k != norm) { bad++; if (bad <= 40) sb.AppendLine($"entry key mismatch: '{h}' builder='{norm}' app='{k}'"); }
            }
        }
        using (var cmd = c.CreateCommand())
        {
            cmd.CommandText = "SELECT form, form_norm FROM forms";
            using var r = cmd.ExecuteReader();
            while (r.Read())
            {
                fn++;
                var f = r.GetString(0); var norm = r.GetString(1);
                var k = TextNormalizer.Key(f);
                if (k != norm) { fbad++; if (fbad <= 40) sb.AppendLine($"form key mismatch: '{f}' builder='{norm}' app='{k}'"); }
            }
        }
        sb.Insert(0, $"entries={n} mismatches={bad}; forms={fn} mismatches={fbad}\n");
        Write("A-key-parity", sb);
    }

    [Fact]
    public void B_every_headword_opens_its_entry()
    {
        if (!Ready) return;
        var sb = new StringBuilder();
        using var db = new DictionaryDatabase(Db!);
        var s = new SearchEngine(db);
        var sw = Stopwatch.StartNew();
        int n = 0, other = 0, none = 0, redirectedToBase = 0;
        var samples = new List<string>();
        using var c = new SqliteConnection($"Data Source={Db};Mode=ReadOnly");
        c.Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText = "SELECT id, headword, zipf FROM entries ORDER BY zipf DESC";
        using var r = cmd.ExecuteReader();
        while (r.Read())
        {
            n++;
            int id = r.GetInt32(0); var h = r.GetString(1); var z = r.GetDouble(2);
            var hit = s.Resolve(h);
            if (hit == null) { none++; if (samples.Count < 60) samples.Add($"NONE  {h} (zipf {z:F2})"); }
            else if (hit.Id != id)
            {
                other++;
                if (hit.Kind is MatchKind.Inflection or MatchKind.Variant) redirectedToBase++;
                if (samples.Count < 60 && z >= 3.0) samples.Add($"OTHER {h} (zipf {z:F2}) -> {hit.Headword} [{hit.Kind} {hit.Note}]");
            }
        }
        sb.AppendLine($"headwords={n} resolve_none={none} resolve_other_entry={other} (of which redirected to a base form: {redirectedToBase}) time_s={sw.Elapsed.TotalSeconds:F0}");
        foreach (var x in samples) sb.AppendLine(x);
        Write("B-reachability", sb);
    }

    [Fact]
    public void C_word_of_the_day_2027()
    {
        if (!Ready) return;
        var sb = new StringBuilder();
        using var db = new DictionaryDatabase(Db!);
        int flagged = 0;
        for (var d = new DateOnly(2027, 1, 1); d.Year == 2027; d = d.AddDays(1))
        {
            var w = db.WordOfTheDay(d);
            var e = w == null ? null : db.GetEntry(w.Id);
            var first = e?.AllSenses().FirstOrDefault();
            var tags = (first?.Tags ?? new()).Concat(first?.Topics ?? new()).ToList();
            bool bad = tags.Any(Offensive.Contains);
            if (bad) flagged++;
            sb.AppendLine($"{d:yyyy-MM-dd}\t{w?.Headword}\t{(bad ? "FLAG " : "")}{string.Join(",", tags)}\t{first?.Definition?[..Math.Min(80, first.Definition.Length)]}");
        }
        sb.Insert(0, $"days=365 first-sense vulgar/offensive/derogatory flagged={flagged}\n");
        Write("C-word-of-the-day-2027", sb);
    }

    [Fact]
    public void D_search_timings()
    {
        if (!Ready) return;
        var sb = new StringBuilder();
        using var db = new DictionaryDatabase(Db!);
        var s = new SearchEngine(db);
        foreach (var q in new[] { "a", "e", "the", "set", "xqzv", "accomodate", "recieve", "definately", "pronounciation",
                                  "antidisestablishmentarianizm", "take it easy", "kick the bucket", "the quick brown fox jumps", "café", "naïve", "co-operate" })
        {
            var sw = Stopwatch.StartNew();
            var res = s.Search(q);
            var t1 = sw.Elapsed.TotalMilliseconds;
            sw.Restart();
            var sug = s.Suggest(q);
            var t2 = sw.Elapsed.TotalMilliseconds;
            sb.AppendLine($"'{q}': search_ms={t1:F0} hits={res.Hits.Count} best={res.Best?.Headword} | suggest_ms={t2:F1} first={sug.FirstOrDefault()?.Headword}");
        }
        var proc = Process.GetCurrentProcess();
        sb.AppendLine($"working_set_MB={proc.WorkingSet64 / 1048576} managed_MB={GC.GetTotalMemory(true) / 1048576}");
        Write("D-search-timings", sb);
    }

    [Fact]
    public void E_second_dictionary_update_while_open()
    {
        if (!Ready) return;
        var sb = new StringBuilder();
        var dir = Path.Combine(Path.GetTempPath(), "unravel-audit-db-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            var target = DatabaseInstaller.Install(Db!, dir);
            sb.AppendLine("first install OK");
            var open = new DictionaryDatabase(target);
            open.GetEntry(1); open.FullText("love");
            var search = new SearchEngine(open);
            try { DatabaseInstaller.Install(Db!, dir); sb.AppendLine("second install with the dictionary open (idle pooled connections): OK"); }
            catch (Exception ex) { sb.AppendLine("second install with the dictionary open: FAILED " + ex.GetType().Name + ": " + ex.Message); }
            // in-flight reader (e.g. a search running during the install)
            using var c = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = target, Mode = SqliteOpenMode.ReadOnly }.ToString());
            c.Open();
            using var cmd = c.CreateCommand();
            cmd.CommandText = "SELECT id FROM entries";
            using var r = cmd.ExecuteReader();
            r.Read();
            try { DatabaseInstaller.Install(Db!, dir); sb.AppendLine("third install while a query is running: OK"); }
            catch (Exception ex) { sb.AppendLine("third install while a query is running: FAILED " + ex.GetType().Name + ": " + ex.Message); }
            sb.AppendLine("files: " + string.Join(", ", Directory.GetFiles(dir).Select(Path.GetFileName)));
        }
        catch (Exception ex) { sb.AppendLine("ERROR " + ex); }
        finally { SqliteConnection.ClearAllPools(); try { Directory.Delete(dir, true); } catch { } }
        Write("E-db-update-while-open", sb);
    }

    [Fact]
    public async Task F_speech_concurrency_and_odd_input()
    {
        if (Out == null || SpeechDir == null || !Directory.Exists(SpeechDir)) return;
        var sb = new StringBuilder();
        var cache = Path.Combine(Path.GetTempPath(), "unravel-audit-cache-" + Guid.NewGuid().ToString("N"));
        var p = new PiperEngine(SpeechDir, cache);
        sb.AppendLine($"engine={p.EngineAvailable} uk={p.UkVoice.Available} us={p.UsVoice.Available}");
        foreach (var accent in new[] { Accent.UK, Accent.US })
        {
            var tasks = Enumerable.Range(0, 6).Select(_ => p.SynthesizeAsync("concurrency", accent)).ToArray();
            int failed = 0;
            foreach (var t in tasks) { try { await t; } catch (Exception ex) { failed++; sb.AppendLine($"  {accent} parallel failure: {ex.GetType().Name}: {ex.Message}"); } }
            sb.AppendLine($"{accent}: 6 parallel requests for the same uncached word -> failures={failed}");
        }
        foreach (var text in new[] { "lead", "read", "live", "wind", "tear", "bass", "St. Paul's", "e.g.", "C++", "3.14", "naïve café", "مرحبا", "日本", "👍", "x" , new string('a', 700) })
            foreach (var accent in new[] { Accent.UK, Accent.US })
            {
                var sw = Stopwatch.StartNew();
                try
                {
                    var f = await p.SynthesizeAsync(text, accent);
                    var w = WavFile.Read(f);
                    var (a, b) = w.SpeechSpan();
                    sb.AppendLine($"{accent} '{(text.Length > 20 ? text[..20] + "…" : text)}': OK {w.Seconds:F2}s speech={(b - a) / (double)w.SampleRate:F2}s ms={sw.ElapsedMilliseconds}");
                }
                catch (Exception ex) { sb.AppendLine($"{accent} '{(text.Length > 20 ? text[..20] + "…" : text)}': ERROR {ex.GetType().Name}: {ex.Message} ms={sw.ElapsedMilliseconds}"); }
            }
        try { Directory.Delete(cache, true); } catch { }
        Write("F-speech", sb);
    }

    [Fact]
    public async Task G_live_update_check_from_1_0_1()
    {
        if (Out == null) return;
        var sb = new StringBuilder();
        try
        {
            var r = await new UpdateService().CheckAsync(new Version(1, 0, 1), new Version(2026, 12, 1));
            sb.AppendLine($"signature_verified={r.SignatureVerified} app_update={r.AppUpdateAvailable} db_update={r.DbUpdateAvailable} manifest_app={r.Manifest?.App?.Version} db={r.Manifest?.Database?.Version}");
            var r0 = await new UpdateService().CheckAsync(new Version(1, 0, 0), new Version(2026, 12, 1));
            sb.AppendLine($"from 1.0.0: app_update={r0.AppUpdateAvailable}");
        }
        catch (Exception ex) { sb.AppendLine("ERROR " + ex); }
        Write("G-live-update-check", sb);
    }
}
