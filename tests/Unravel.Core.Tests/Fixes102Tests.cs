using System.Text.Json;
using Microsoft.Data.Sqlite;
using Unravel.Core.Data;
using Unravel.Core.Speech;
using Unravel.Core.Updates;
using Unravel.Core.UserData;

namespace Unravel.Core.Tests;

/// <summary>Regression tests for the 1.0.2 audit fixes (see docs/reports and CHANGELOG).</summary>
public class Fixes102Tests
{
    // L2: undo uses up the backup, so undoing twice returns to the dictionary that came with the app
    [Fact]
    public void Rollback_uses_up_the_backup_and_leaves_no_staged_file()
    {
        var dir = TestDatabase.TempDir();
        var target = Path.Combine(dir, "installed");
        DatabaseInstaller.Install(TestDatabase.Create(Path.Combine(dir, "v1"), "2026.12.1"), target);
        DatabaseInstaller.Install(TestDatabase.Create(Path.Combine(dir, "v2"), "2027.1.1", extraWords: 5), target);
        Assert.False(File.Exists(Path.Combine(target, DatabaseInstaller.DbFileName + ".new")));
        Assert.True(DatabaseInstaller.Rollback(target));
        Assert.Equal("2026.12.1", DatabaseInstaller.Validate(Path.Combine(target, DatabaseInstaller.DbFileName)).Version);
        Assert.False(File.Exists(Path.Combine(target, DatabaseInstaller.DbFileName + ".bak")));
        Assert.False(DatabaseInstaller.Rollback(target)); // the app then deletes the updated copy and uses the bundled one
    }

    // L2: a file that cannot be replaced leaves no ".new" behind
    [Fact]
    public void Failed_install_removes_the_staged_copy()
    {
        if (!OperatingSystem.IsWindows()) return; // file locking that blocks File.Replace is Windows behaviour
        var dir = TestDatabase.TempDir();
        var target = Path.Combine(dir, "installed");
        DatabaseInstaller.Install(TestDatabase.Create(Path.Combine(dir, "v1")), target);
        var installed = Path.Combine(target, DatabaseInstaller.DbFileName);
        using (new FileStream(installed, FileMode.Open, FileAccess.Read, FileShare.None))
            Assert.ThrowsAny<IOException>(() => DatabaseInstaller.Install(TestDatabase.Create(Path.Combine(dir, "v2"), "2027.1.1"), target));
        Assert.False(File.Exists(installed + ".new"));
        Assert.Equal("2026.12.1", DatabaseInstaller.Validate(installed).Version);
    }

    // L3: a backup is one self-contained file
    [Fact]
    public void Backup_is_not_in_wal_mode()
    {
        var dir = TestDatabase.TempDir();
        using var u = new UserDatabase(Path.Combine(dir, "user.db"));
        u.ToggleFavorite("love");
        var bak = Path.Combine(dir, "b.unravel-backup");
        u.Backup(bak);
        SqliteConnection.ClearAllPools();
        using var c = new SqliteConnection($"Data Source={bak};Mode=ReadOnly;Pooling=False");
        c.Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText = "PRAGMA journal_mode";
        Assert.Equal("delete", ((string)cmd.ExecuteScalar()!).ToLowerInvariant());
    }

    // L4: each note once; formula-like cells are neutralised in the file and restored on import
    [Fact]
    public void Csv_writes_each_note_once_and_guards_formulas()
    {
        var dir = TestDatabase.TempDir();
        using var a = new UserDatabase(Path.Combine(dir, "a.db"));
        a.ToggleFavorite("love");
        var l1 = a.CreateList("One");
        var l2 = a.CreateList("=HYPERLINK(\"x\")");
        a.AddToList(l1, "love");
        a.AddToList(l2, "love");
        a.SetNote("love", "=1+1 is not a formula");
        var csv = Path.Combine(dir, "x.csv");
        a.ExportCsv(csv);
        var text = File.ReadAllText(csv);
        Assert.Equal(1, text.Split("is not a formula").Length - 1);
        foreach (var line in text.Split('\n').Skip(1).Where(x => x.Length > 0))
            foreach (var cell in UserDatabase.ParseCsv(line)[0])
                Assert.False(cell.Length > 0 && "=+-@".Contains(cell[0]), $"cell starts like a formula: {cell}");
        using var b = new UserDatabase(Path.Combine(dir, "b.db"));
        b.ImportCsv(csv);
        Assert.Equal("=1+1 is not a formula", b.GetNote("love"));
        Assert.Contains(b.Lists(), x => x.Name == "=HYPERLINK(\"x\")");
    }

    // M3: vulgar or offensive main senses are not offered unasked
    [Theory]
    [InlineData("""{"w":"x","pos":[{"p":"noun","senses":[{"d":"a","tags":["vulgar"]},{"d":"b"},{"d":"c"}]}]}""", true)]
    [InlineData("""{"w":"x","pos":[{"p":"noun","senses":[{"d":"a"},{"d":"b","tags":["derogatory"]},{"d":"c","tags":["offensive"]}]}]}""", true)]
    [InlineData("""{"w":"x","pos":[{"p":"noun","senses":[{"d":"a"},{"d":"b"},{"d":"c","tags":["offensive"]}]}]}""", false)]
    [InlineData("""{"w":"x","pos":[{"p":"noun","senses":[{"d":"a","tags":["informal"]}]}]}""", false)]
    public void Offensive_words_are_not_suggested(string json, bool unsuitable) =>
        Assert.Equal(unsuitable, DictionaryDatabase.IsUnsuitableForSuggestions(JsonSerializer.Deserialize<EntryData>(json)!));

    // C1: the length limit lets real words through and rejects babble
    [Theory]
    [InlineData("and", 0.55, true)]
    [InlineData("and", 5.65, false)]      // 1.0.1: "and" lasted 5.65 s
    [InlineData("pronunciation", 1.16, true)]
    [InlineData("of", 3.03, false)]
    public void Speech_length_limit(string word, double seconds, bool accepted) =>
        Assert.Equal(accepted, seconds <= PiperEngine.MaxPlausibleSpeech(word));

    [Fact]
    public void Slower_speech_allows_longer_clips() =>
        Assert.True(PiperEngine.MaxPlausibleSpeech("serendipity", 0.6) > PiperEngine.MaxPlausibleSpeech("serendipity", 1.4) * 2);
}
