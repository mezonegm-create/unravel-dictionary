using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using Unravel.Core.Data;
using Unravel.Core.Learning;
using Unravel.Core.Search;
using Unravel.Core.Updates;
using Unravel.Core.UserData;

namespace Unravel.Core.Tests;

public class NormalizerTests
{
    [Theory]
    [InlineData("Café", "cafe")]
    [InlineData("  don’t  ", "don't")]
    [InlineData("Well–known", "well-known")]
    [InlineData("LOVE", "love")]
    public void Key_matches_builder_rules(string input, string expected) => Assert.Equal(expected, TextNormalizer.Key(input));

    [Fact]
    public void Tokens_find_words_with_offsets()
    {
        var t = TextNormalizer.Tokens("A strong, deep love.").ToList();
        Assert.Equal(new[] { "A", "strong", "deep", "love" }, t.Select(x => x.Word));
        Assert.Equal(16, t[3].Start);
    }

    [Fact]
    public void TidySelection_strips_punctuation() => Assert.Equal("serendipity", TextNormalizer.TidySelection("“serendipity,” "));
}

public class SearchTests : IDisposable
{
    private readonly string _dir = TestDatabase.TempDir();
    private readonly DictionaryDatabase _db;
    private readonly SearchEngine _s;

    public SearchTests()
    {
        _db = new DictionaryDatabase(TestDatabase.Create(_dir));
        _s = new SearchEngine(_db);
    }

    public void Dispose() => _db.Dispose();

    [Theory]
    [InlineData("love", "love", MatchKind.Exact)]
    [InlineData("Love", "love", MatchKind.Exact)]
    [InlineData("went", "go", MatchKind.Inflection)]
    [InlineData("running", "run", MatchKind.Inflection)]
    [InlineData("children", "child", MatchKind.Inflection)]
    [InlineData("better", "good", MatchKind.Inflection)]
    [InlineData("colour", "color", MatchKind.Variant)]
    public void Resolve_finds_entry(string query, string headword, MatchKind kind)
    {
        var hit = _s.Resolve(query);
        Assert.NotNull(hit);
        Assert.Equal(headword, hit!.Headword);
        Assert.Equal(kind, hit.Kind);
    }

    [Fact]
    public void Unknown_word_resolves_to_nothing_and_offers_no_invented_result()
    {
        Assert.Null(_s.Resolve("qwxzzy"));
        var r = _s.Search("qwxzzy");
        Assert.Null(r.Best);
        Assert.All(r.Hits, h => Assert.NotEqual(MatchKind.Exact, h.Kind));
    }

    [Theory]
    [InlineData("serendipty", "serendipity")]
    [InlineData("affecton", "affection")]
    [InlineData("chlid", "child")]
    public void Fuzzy_suggests_corrections(string typo, string expected) =>
        Assert.Contains(_s.Fuzzy(TextNormalizer.Key(typo)), h => h.Headword == expected);

    [Fact]
    public void Prefix_suggestions() => Assert.Contains(_s.Suggest("lo"), h => h.Headword == "love");

    [Fact]
    public void Phrase_search_finds_idioms_and_phrasal_verbs()
    {
        Assert.Contains(_s.Search("love").Hits, h => h.Headword == "fall in love" && h.Kind == MatchKind.Phrase);
        Assert.Contains(_s.Search("give").Hits, h => h.Headword == "give up");
    }

    [Fact]
    public void Full_text_search_in_definitions_and_examples()
    {
        Assert.Contains(_db.FullText("fondness", definitions: true, examples: false), h => h.Headword == "affection");
        Assert.Contains(_db.FullText("school", definitions: false, examples: true), h => h.Headword == "go");
    }

    [Fact]
    public void Clickable_word_detection_uses_headwords_and_forms()
    {
        Assert.True(_s.IsKnown("Children"));
        Assert.True(_s.IsKnown("love"));
        Assert.False(_s.IsKnown("blorp"));
    }

    [Fact]
    public void Previous_and_next_navigation_is_alphabetical()
    {
        var love = _s.Resolve("love")!;
        Assert.Equal("hatred", _s.Neighbor(love.Id, -1)!.Headword);
        Assert.Equal("run", _s.Neighbor(love.Id, +1)!.Headword);
    }

    [Fact]
    public void Entry_decodes_with_all_sections()
    {
        var e = _db.GetEntry(_s.Resolve("love")!.Id)!;
        Assert.Equal(2, e.Pos.Count);
        Assert.Equal("/lʌv/", e.Pron!.Uk![0]);
        Assert.Contains("hatred", e.Antonyms!);
        Assert.Equal("Her love for her family is very strong.", e.Pos[0].Senses[0].Examples![0].Text);
        Assert.Equal("plural", e.Pos[0].Forms![0][0]);
    }

    [Fact]
    public void Distance_is_damerau()
    {
        Assert.Equal(1, SearchEngine.Distance("form", "from", 3));
        Assert.Equal(2, SearchEngine.Distance("kitten", "sitting", 3) - 1);
    }

    [Fact]
    public void Word_of_the_day_is_stable_for_a_day()
    {
        var a = _db.WordOfTheDay(new DateOnly(2026, 12, 11));
        var b = _db.WordOfTheDay(new DateOnly(2026, 12, 11));
        Assert.Equal(a?.Id, b?.Id);
    }
}

public class UserDataTests
{
    [Fact]
    public void Favorites_notes_lists_history()
    {
        var dir = TestDatabase.TempDir();
        using var u = new UserDatabase(Path.Combine(dir, "user.db"));
        Assert.True(u.ToggleFavorite("love"));
        Assert.True(u.IsFavorite("love"));
        Assert.False(u.ToggleFavorite("love"));
        u.ToggleFavorite("serendipity");
        u.SetNote("serendipity", "Met my friend by serendipity.");
        Assert.Equal("Met my friend by serendipity.", u.GetNote("serendipity"));
        var id = u.CreateList("Exam words");
        u.AddToList(id, "ubiquitous");
        u.AddToList(id, "accomplish");
        Assert.Equal(2, u.ListItems(id).Count);
        u.AddHistory("love"); u.AddHistory("run"); u.AddHistory("love");
        Assert.Equal(new[] { "love", "run" }, u.RecentWords());
    }

    [Fact]
    public void Csv_export_import_round_trip()
    {
        var dir = TestDatabase.TempDir();
        using var a = new UserDatabase(Path.Combine(dir, "a.db"));
        a.ToggleFavorite("love");
        var l = a.CreateList("Travel, \"2027\"");
        a.AddToList(l, "itinerary");
        a.SetNote("itinerary", "plan, with comma");
        var csv = Path.Combine(dir, "x.csv");
        a.ExportCsv(csv);
        using var b = new UserDatabase(Path.Combine(dir, "b.db"));
        Assert.True(b.ImportCsv(csv) >= 2);
        Assert.True(b.IsFavorite("love"));
        Assert.Contains(b.Lists(), x => x.Name == "Travel, \"2027\"" && x.Count == 1);
        Assert.Equal("plan, with comma", b.GetNote("itinerary"));
    }

    [Fact]
    public void Backup_and_restore()
    {
        var dir = TestDatabase.TempDir();
        using var u = new UserDatabase(Path.Combine(dir, "user.db"));
        u.ToggleFavorite("love");
        var bak = Path.Combine(dir, "backup.unravel-backup");
        u.Backup(bak);
        u.ToggleFavorite("love");
        u.ToggleFavorite("run");
        u.Restore(bak);
        Assert.True(u.IsFavorite("love"));
        Assert.False(u.IsFavorite("run"));
    }

    [Fact]
    public void Restore_rejects_foreign_file()
    {
        var dir = TestDatabase.TempDir();
        using var u = new UserDatabase(Path.Combine(dir, "user.db"));
        var bogus = TestDatabase.Create(Path.Combine(dir, "other"));
        Assert.ThrowsAny<Exception>(() => u.Restore(bogus));
    }
}

public class LearningTests
{
    [Fact]
    public void Sm2_intervals_grow_and_reset()
    {
        var now = new DateTime(2026, 12, 11, 0, 0, 0, DateTimeKind.Utc);
        var c = SpacedRepetition.NewCard("love", now);
        c = SpacedRepetition.Review(c, ReviewGrade.Good, now);
        Assert.Equal(1, c.IntervalDays);
        c = SpacedRepetition.Review(c, ReviewGrade.Good, now);
        Assert.Equal(6, c.IntervalDays);
        c = SpacedRepetition.Review(c, ReviewGrade.Good, now);
        Assert.True(c.IntervalDays > 6);
        c = SpacedRepetition.Review(c, ReviewGrade.Again, now);
        Assert.Equal(0, c.Repetitions);
        Assert.Equal(1, c.Lapses);
        Assert.True(c.DueUtc <= now.AddMinutes(10));
    }

    [Fact]
    public void Quizzes_use_real_entries()
    {
        var dir = TestDatabase.TempDir();
        using var db = new DictionaryDatabase(TestDatabase.Create(dir));
        var s = new SearchEngine(db);
        var gen = new QuizGenerator(s, new Random(1));
        var meaning = gen.Create(QuizKind.Meaning, "serendipity")!;
        Assert.Contains("fortunate discovery", meaning.Prompt);
        Assert.Contains("serendipity", meaning.Options);
        Assert.True(meaning.Check("Serendipity"));
        var syn = gen.Create(QuizKind.Synonym, "love")!;
        Assert.Equal("affection", syn.Answer);
        var ant = gen.Create(QuizKind.Antonym, "love")!;
        Assert.Equal("hatred", ant.Answer);
        var fill = gen.Create(QuizKind.FillInBlank, "serendipity")!;
        Assert.Contains("_____", fill.Prompt);
        Assert.DoesNotContain("serendipity", fill.Prompt.Split('\n')[1]);
        Assert.Null(gen.Create(QuizKind.Antonym, "child"));
    }
}

public class UpdateTests
{
    private static (ECDsa Key, string Pub) NewKey()
    {
        var k = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        return (k, Convert.ToBase64String(k.ExportSubjectPublicKeyInfo()));
    }

    private static byte[] ManifestJson(string url = "https://github.com/mezonegm-create/unravel-dictionary/releases/download/v1.0.1/x.zip", string sha = null!) =>
        Encoding.UTF8.GetBytes($$$"""
            {"manifest_version":1,"product":"Unravel","published_utc":"2026-12-11T00:00:00Z",
             "app":{"version":"1.0.1","asset":"Unravel-Setup-1.0.1.exe","url":"{{{url}}}","size":10,"sha256":"{{{sha ?? new string('a', 64)}}}"},
             "database":{"version":"2027.1.1","asset":"x.zip","url":"{{{url}}}","size":10,"sha256":"{{{new string('b', 64)}}}","schema":1,"headwords":60000,"added_headwords":500}}
            """);

    [Fact]
    public void Signature_verification_accepts_valid_and_rejects_tampered()
    {
        var (key, pub) = NewKey();
        var json = ManifestJson();
        var sig = Encoding.ASCII.GetBytes(Convert.ToBase64String(key.SignData(json, HashAlgorithmName.SHA256, DSASignatureFormat.Rfc3279DerSequence)));
        Assert.True(UpdateService.VerifySignature(json, sig, pub));
        var tampered = (byte[])json.Clone();
        tampered[^5] ^= 1;
        Assert.False(UpdateService.VerifySignature(tampered, sig, pub));
        var (_, otherPub) = NewKey();
        Assert.False(UpdateService.VerifySignature(json, sig, otherPub));
    }

    [Fact]
    public void Embedded_public_key_is_valid() =>
        ECDsa.Create().ImportSubjectPublicKeyInfo(Convert.FromBase64String(ManifestKey.PublicKey), out _);

    [Fact]
    public void Manifest_validation_rejects_untrusted_urls()
    {
        Assert.NotNull(UpdateManifest.Parse(ManifestJson()));
        Assert.Throws<InvalidDataException>(() => UpdateManifest.Parse(ManifestJson("http://github.com/x.zip")));
        Assert.Throws<InvalidDataException>(() => UpdateManifest.Parse(ManifestJson("https://evil.example.com/x.zip")));
        Assert.Throws<InvalidDataException>(() => UpdateManifest.Parse(ManifestJson(sha: "123")));
    }

    [Fact]
    public void Check_result_compares_versions()
    {
        var m = UpdateManifest.Parse(ManifestJson());
        var r = new UpdateCheckResult { Manifest = m, CurrentApp = new Version(1, 0, 0), CurrentDb = new Version(2026, 12, 1) };
        Assert.True(r.AppUpdateAvailable);
        Assert.True(r.DbUpdateAvailable);
        var same = new UpdateCheckResult { Manifest = m, CurrentApp = new Version(1, 0, 1), CurrentDb = new Version(2027, 1, 1) };
        Assert.False(same.AppUpdateAvailable);
        Assert.False(same.DbUpdateAvailable);
    }

    [Fact]
    public void Checksum_mismatch_is_rejected_and_file_deleted()
    {
        var dir = TestDatabase.TempDir();
        var f = Path.Combine(dir, "a.bin");
        File.WriteAllText(f, "hello");
        Assert.Throws<InvalidDataException>(() => UpdateService.VerifyFile(f, 5, new string('0', 64)));
        Assert.False(File.Exists(f));
        File.WriteAllText(f, "hello");
        UpdateService.VerifyFile(f, 5, UpdateService.Sha256Of(f));
    }

    [Fact]
    public void Database_install_replaces_atomically_and_rolls_back()
    {
        var dir = TestDatabase.TempDir();
        var target = Path.Combine(dir, "installed");
        var v1 = TestDatabase.Create(Path.Combine(dir, "v1"), "2026.12.1");
        var v2 = TestDatabase.Create(Path.Combine(dir, "v2"), "2027.1.1", extraWords: 20);
        DatabaseInstaller.Install(v1, target);
        Assert.Equal("2026.12.1", DatabaseInstaller.Validate(Path.Combine(target, DatabaseInstaller.DbFileName)).Version);
        DatabaseInstaller.Install(v2, target);
        var after = DatabaseInstaller.Validate(Path.Combine(target, DatabaseInstaller.DbFileName));
        Assert.Equal("2027.1.1", after.Version);
        Assert.Equal(32, after.Headwords);
        Assert.True(DatabaseInstaller.Rollback(target));
        Assert.Equal("2026.12.1", DatabaseInstaller.Validate(Path.Combine(target, DatabaseInstaller.DbFileName)).Version);
    }

    [Fact]
    public void Corrupt_database_is_rejected_and_current_one_kept()
    {
        var dir = TestDatabase.TempDir();
        var target = Path.Combine(dir, "installed");
        DatabaseInstaller.Install(TestDatabase.Create(Path.Combine(dir, "v1")), target);
        var bad = Path.Combine(dir, "bad.db");
        File.WriteAllBytes(bad, RandomNumberGenerator.GetBytes(8192));
        Assert.Throws<InvalidDataException>(() => DatabaseInstaller.Install(bad, target));
        Assert.True(DatabaseInstaller.Validate(Path.Combine(target, DatabaseInstaller.DbFileName)).Ok);
    }

    [Fact]
    public void Personal_data_survives_dictionary_update()
    {
        var dir = TestDatabase.TempDir();
        var paths = new AppPaths(dir, Path.Combine(dir, "data"));
        using var user = new UserDatabase(paths.UserDatabase);
        user.ToggleFavorite("love");
        user.SetNote("love", "my note");
        DatabaseInstaller.Install(TestDatabase.Create(Path.Combine(dir, "v2"), "2027.1.1"), paths.UpdatedDictionaryDirectory);
        Assert.True(user.IsFavorite("love"));
        Assert.Equal("my note", user.GetNote("love"));
        Assert.Equal(Path.Combine(paths.UpdatedDictionaryDirectory, DatabaseInstaller.DbFileName), paths.ActiveDictionary);
    }
}

public class SettingsTests
{
    [Fact]
    public void Settings_are_clamped_and_saved()
    {
        var dir = TestDatabase.TempDir();
        var s = AppSettings.Load(Path.Combine(dir, "settings.json"));
        Assert.Equal(23, s.ReadingFontSize);
        s.ReadingFontSize = 99;
        s.InterfaceZoom = 0.1;
        s.Save();
        var t = AppSettings.Load(Path.Combine(dir, "settings.json"));
        Assert.Equal(40, t.ReadingFontSize);
        Assert.Equal(0.75, t.InterfaceZoom);
    }
}

/// <summary>Runs only when UNRAVEL_DB points at the real, fully built database (CI sets it).</summary>
public class RealDatabaseTests
{
    private static string? Db => Environment.GetEnvironmentVariable("UNRAVEL_DB");

    [Fact]
    public void Representative_words_and_benchmarks()
    {
        if (Db == null || !File.Exists(Db)) return;
        var report = new StringBuilder();
        var sw = Stopwatch.StartNew();
        using var db = new DictionaryDatabase(Db);
        var s = new SearchEngine(db);
        report.AppendLine($"index_load_ms={sw.ElapsedMilliseconds} headwords={s.HeadwordCount}");
        foreach (var w in new[] { "love", "run", "go", "set", "get", "take", "make", "break", "beautiful", "happiness", "knowledge",
                                  "accomplish", "ubiquitous", "serendipity", "antidisestablishmentarianism" })
        {
            sw.Restart();
            var hit = s.Resolve(w);
            Assert.True(hit != null, $"missing {w}");
            var e = db.GetEntry(hit!.Id)!;
            report.AppendLine($"{w}: lookup+decode_ms={sw.Elapsed.TotalMilliseconds:F1} pos={e.Pos.Count} senses={e.AllSenses().Count()} " +
                              $"uk={(e.Pron?.Uk?.FirstOrDefault() ?? "-")} us={(e.Pron?.Us?.FirstOrDefault() ?? "-")}");
        }
        foreach (var (form, head) in new[] { ("went", "go"), ("running", "run"), ("children", "child"), ("better", "good"), ("colour", "color"), ("organisation", "organization") })
        {
            var hit = s.Resolve(form);
            report.AppendLine($"resolve {form} -> {hit?.Headword} ({hit?.Kind} {hit?.Note})");
            Assert.NotNull(hit);
        }
        sw.Restart();
        var fz = s.Fuzzy("serendipty");
        report.AppendLine($"fuzzy_ms={sw.ElapsedMilliseconds} serendipty -> {string.Join(", ", fz.Take(3).Select(f => f.Headword))}");
        Assert.Contains(fz, f => f.Headword == "serendipity");
        sw.Restart();
        for (int i = 0; i < 100; i++) s.Suggest("acc" + (char)('a' + i % 26));
        report.AppendLine($"suggest_avg_ms={sw.Elapsed.TotalMilliseconds / 100:F2}");
        sw.Restart();
        var ft = db.FullText("affection");
        report.AppendLine($"fulltext_ms={sw.ElapsedMilliseconds} hits={ft.Count}");
        sw.Restart();
        var full = s.Search("love");
        report.AppendLine($"full_search_ms={sw.ElapsedMilliseconds} hits={full.Hits.Count}");
        var outFile = Environment.GetEnvironmentVariable("UNRAVEL_BENCH_OUT");
        if (outFile != null) File.WriteAllText(outFile, report.ToString());
    }
}
