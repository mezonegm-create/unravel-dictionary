using System.IO.Compression;
using System.Text;
using System.Text.Json;
using Microsoft.Data.Sqlite;
using Unravel.Core;

namespace Unravel.Core.Tests;

/// <summary>Creates a small dictionary database with exactly the schema written by tools/dbbuild/build_db.py.</summary>
public static class TestDatabase
{
    public static string Create(string dir, string version = "2026.12.1", int extraWords = 0)
    {
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, "unravel-dictionary.db");
        if (File.Exists(path)) { SqliteConnection.ClearAllPools(); File.Delete(path); }
        using var c = new SqliteConnection($"Data Source={path};Pooling=False");
        c.Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText = """
            CREATE TABLE meta(key TEXT PRIMARY KEY, value TEXT NOT NULL);
            CREATE TABLE entries(id INTEGER PRIMARY KEY, headword TEXT NOT NULL, norm TEXT NOT NULL, kind TEXT NOT NULL,
                pos TEXT NOT NULL, zipf REAL NOT NULL, senses INTEGER NOT NULL, data BLOB NOT NULL);
            CREATE TABLE forms(form_norm TEXT NOT NULL, form TEXT NOT NULL, entry_id INTEGER NOT NULL, label TEXT NOT NULL);
            CREATE VIRTUAL TABLE fts USING fts5(defs, examples, content='', tokenize='porter unicode61 remove_diacritics 2');
            CREATE INDEX ix_entries_norm ON entries(norm);
            CREATE INDEX ix_forms_norm ON forms(form_norm);
            """;
        cmd.ExecuteNonQuery();

        var words = new List<(string W, string Kind, string Pos, double Z, object Data, string Defs, string Ex)>
        {
            ("affection", "word", "noun", 3.9, Entry("affection", "noun", "A feeling of fondness.", "She showed great affection for her dog."), "A feeling of fondness.", "She showed great affection for her dog."),
            ("break", "word", "verb", 5.5, Entry("break", "verb", "To separate into pieces.", "Don't break the glass."), "To separate into pieces.", "Don't break the glass."),
            ("child", "word", "noun", 5.4, Entry("child", "noun", "A young person.", "The child is playing."), "A young person.", "The child is playing."),
            ("color", "word", "noun", 4.9, Entry("color", "noun", "The appearance of something resulting from reflected light.", "What color is it?"), "The appearance of something resulting from reflected light.", "What color is it?"),
            ("fall in love", "idiom", "verb", 3.5, Entry("fall in love", "verb", "To begin to love someone romantically.", "They fell in love in Paris.", "idiom"), "To begin to love someone romantically.", ""),
            ("give up", "phrasal_verb", "verb", 4.5, Entry("give up", "verb", "To stop trying.", "Never give up.", "phrasal_verb"), "To stop trying.", "Never give up."),
            ("go", "word", "verb", 6.0, Entry("go", "verb", "To move from one place to another.", "We go to school every day."), "To move from one place to another.", "We go to school every day."),
            ("good", "word", "adjective", 6.0, Entry("good", "adjective", "Having positive qualities.", "It is a good book."), "Having positive qualities.", "It is a good book."),
            ("hatred", "word", "noun", 3.8, Entry("hatred", "noun", "Strong dislike.", "His hatred was obvious."), "Strong dislike.", "His hatred was obvious."),
            ("love", "word", "noun,verb", 5.8, LoveEntry(), "A strong affection. To enjoy very much.", "Her love for her family is very strong. I love reading books."),
            ("run", "word", "verb", 5.6, Entry("run", "verb", "To move quickly on foot.", "I run every morning."), "To move quickly on foot.", "I run every morning."),
            ("serendipity", "word", "noun", 2.7, Entry("serendipity", "noun", "A fortunate discovery made by chance.", "It was pure serendipity that we met."), "A fortunate discovery made by chance.", "It was pure serendipity that we met."),
        };
        for (int i = 0; i < extraWords; i++)
        {
            var w = "zz" + i.ToString("D5");
            words.Add((w, "word", "noun", 1, Entry(w, "noun", "Filler " + i, ""), "Filler", ""));
        }
        words = words.OrderBy(w => TextNormalizer.Key(w.W), StringComparer.Ordinal).ToList();
        int id = 0;
        foreach (var w in words)
        {
            id++;
            using var ins = c.CreateCommand();
            ins.CommandText = "INSERT INTO entries VALUES($i,$h,$n,$k,$p,$z,1,$d)";
            ins.Parameters.AddWithValue("$i", id);
            ins.Parameters.AddWithValue("$h", w.W);
            ins.Parameters.AddWithValue("$n", TextNormalizer.Key(w.W));
            ins.Parameters.AddWithValue("$k", w.Kind);
            ins.Parameters.AddWithValue("$p", w.Pos);
            ins.Parameters.AddWithValue("$z", w.Z);
            ins.Parameters.AddWithValue("$d", Compress(w.Data));
            ins.ExecuteNonQuery();
            ins.CommandText = "INSERT INTO fts(rowid, defs, examples) VALUES($i,$a,$b)";
            ins.Parameters.Clear();
            ins.Parameters.AddWithValue("$i", id);
            ins.Parameters.AddWithValue("$a", w.Defs);
            ins.Parameters.AddWithValue("$b", w.Ex);
            ins.ExecuteNonQuery();
        }
        int IdOf(string h) => words.FindIndex(x => x.W == h) + 1;
        var forms = new (string Form, string Base, string Label)[]
        {
            ("went", "go", "past tense of go"), ("gone", "go", "past participle of go"),
            ("running", "run", "present participle of run"), ("ran", "run", "past tense of run"),
            ("children", "child", "plural of child"), ("better", "good", "comparative of good"),
            ("colour", "color", "British spelling of color"), ("loved", "love", "past tense of love"),
        };
        foreach (var f in forms)
        {
            using var ins = c.CreateCommand();
            ins.CommandText = "INSERT INTO forms VALUES($n,$f,$i,$l)";
            ins.Parameters.AddWithValue("$n", TextNormalizer.Key(f.Form));
            ins.Parameters.AddWithValue("$f", f.Form);
            ins.Parameters.AddWithValue("$i", IdOf(f.Base));
            ins.Parameters.AddWithValue("$l", f.Label);
            ins.ExecuteNonQuery();
        }
        var meta = new Dictionary<string, string>
        {
            ["schema_version"] = "1", ["db_version"] = version, ["headwords"] = words.Count.ToString(),
            ["senses"] = words.Count.ToString(), ["examples"] = "10", ["license"] = "CC BY-SA 4.0", ["sources"] = "test",
        };
        foreach (var kv in meta)
        {
            using var ins = c.CreateCommand();
            ins.CommandText = "INSERT INTO meta VALUES($k,$v)";
            ins.Parameters.AddWithValue("$k", kv.Key);
            ins.Parameters.AddWithValue("$v", kv.Value);
            ins.ExecuteNonQuery();
        }
        return path;
    }

    private static object Entry(string w, string pos, string def, string ex, string kind = "word") => new
    {
        w, k = kind,
        pos = new[] { new { p = pos, senses = new[] { new { d = def, ex = string.IsNullOrEmpty(ex) ? Array.Empty<object>() : new object[] { new { t = ex } } } } } },
        src = new[] { "W" },
    };

    private static object LoveEntry() => new
    {
        w = "love", k = "word",
        pr = new { uk = new[] { "/lʌv/" }, us = new[] { "/lʌv/" } },
        pos = new object[]
        {
            new { p = "noun", gram = new[] { "countable", "uncountable" }, forms = new[] { new[] { "plural", "loves" } },
                senses = new[] { new { d = "A strong affection.", ex = new[] { new { t = "Her love for her family is very strong." } }, syn = new[] { "affection" }, ant = new[] { "hatred" } } } },
            new { p = "verb", senses = new[] { new { d = "To enjoy very much.", ex = new[] { new { t = "I love reading books." } } } } },
        },
        syn = new[] { "affection", "fondness" }, ant = new[] { "hatred" }, idi = new[] { "fall in love" },
        ety = new[] { "From Old English lufu." }, src = new[] { "W", "O" },
    };

    private static byte[] Compress(object o)
    {
        var json = JsonSerializer.SerializeToUtf8Bytes(o);
        using var ms = new MemoryStream();
        using (var z = new ZLibStream(ms, CompressionLevel.Optimal, true)) z.Write(json);
        return ms.ToArray();
    }

    public static string TempDir()
    {
        var d = Path.Combine(Path.GetTempPath(), "unravel-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(d);
        return d;
    }
}
