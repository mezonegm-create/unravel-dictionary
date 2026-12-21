using System.Globalization;
using System.Text;
using Microsoft.Data.Sqlite;

namespace Unravel.Core.UserData;

public sealed record WordNote(string Headword, string Text, DateTime UpdatedUtc);
public sealed record VocabList(long Id, string Name, int Count);
public sealed record HistoryItem(string Headword, DateTime ViewedUtc);
public sealed record QuizStat(string Kind, int Correct, int Total);

/// <summary>
/// The user's personal data (favourites, notes, lists, history, learning progress).
/// Stored in its own SQLite file so that dictionary updates never touch it.
/// </summary>
public sealed class UserDatabase : IDisposable
{
    public const int SchemaVersion = 1;
    private readonly string _cs;
    public string FilePath { get; }

    public UserDatabase(string path)
    {
        FilePath = Path.GetFullPath(path);
        Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
        _cs = new SqliteConnectionStringBuilder { DataSource = FilePath, Mode = SqliteOpenMode.ReadWriteCreate, Pooling = true }.ToString();
        Migrate();
    }

    private SqliteConnection Open()
    {
        var c = new SqliteConnection(_cs);
        c.Open();
        return c;
    }

    private void Exec(string sql, params (string, object?)[] ps)
    {
        using var c = Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText = sql;
        foreach (var (n, v) in ps) cmd.Parameters.AddWithValue(n, v ?? DBNull.Value);
        cmd.ExecuteNonQuery();
    }

    private T? Scalar<T>(string sql, params (string, object?)[] ps)
    {
        using var c = Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText = sql;
        foreach (var (n, v) in ps) cmd.Parameters.AddWithValue(n, v ?? DBNull.Value);
        var o = cmd.ExecuteScalar();
        if (o == null || o is DBNull) return default;
        return (T)Convert.ChangeType(o, typeof(T), CultureInfo.InvariantCulture);
    }

    private void Migrate()
    {
        using var c = Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText = """
            PRAGMA journal_mode=WAL;
            CREATE TABLE IF NOT EXISTS info(key TEXT PRIMARY KEY, value TEXT);
            CREATE TABLE IF NOT EXISTS favorites(headword TEXT PRIMARY KEY, added_utc TEXT NOT NULL);
            CREATE TABLE IF NOT EXISTS history(id INTEGER PRIMARY KEY AUTOINCREMENT, headword TEXT NOT NULL, viewed_utc TEXT NOT NULL);
            CREATE INDEX IF NOT EXISTS ix_history_time ON history(viewed_utc);
            CREATE TABLE IF NOT EXISTS searches(id INTEGER PRIMARY KEY AUTOINCREMENT, query TEXT NOT NULL, searched_utc TEXT NOT NULL);
            CREATE TABLE IF NOT EXISTS notes(headword TEXT PRIMARY KEY, text TEXT NOT NULL, updated_utc TEXT NOT NULL);
            CREATE TABLE IF NOT EXISTS lists(id INTEGER PRIMARY KEY AUTOINCREMENT, name TEXT NOT NULL UNIQUE, created_utc TEXT NOT NULL);
            CREATE TABLE IF NOT EXISTS list_items(list_id INTEGER NOT NULL REFERENCES lists(id) ON DELETE CASCADE,
                headword TEXT NOT NULL, added_utc TEXT NOT NULL, PRIMARY KEY(list_id, headword));
            CREATE TABLE IF NOT EXISTS srs(headword TEXT PRIMARY KEY, ease REAL NOT NULL, interval_days REAL NOT NULL,
                repetitions INTEGER NOT NULL, lapses INTEGER NOT NULL, due_utc TEXT NOT NULL, last_utc TEXT);
            CREATE TABLE IF NOT EXISTS quiz_results(id INTEGER PRIMARY KEY AUTOINCREMENT, kind TEXT NOT NULL,
                headword TEXT, correct INTEGER NOT NULL, answered_utc TEXT NOT NULL);
            INSERT OR IGNORE INTO info(key, value) VALUES('schema_version', '1');
            INSERT OR IGNORE INTO lists(name, created_utc) VALUES('My words', strftime('%Y-%m-%dT%H:%M:%SZ','now'));
            """;
        cmd.ExecuteNonQuery();
    }

    private static string Now() => DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture);
    private static DateTime Parse(string s) => DateTime.Parse(s, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal);

    // ---------------- favourites ----------------
    public bool IsFavorite(string headword) => Scalar<long>("SELECT COUNT(*) FROM favorites WHERE headword=$h", ("$h", headword)) > 0;

    public bool ToggleFavorite(string headword)
    {
        if (IsFavorite(headword)) { Exec("DELETE FROM favorites WHERE headword=$h", ("$h", headword)); return false; }
        Exec("INSERT OR REPLACE INTO favorites VALUES($h,$t)", ("$h", headword), ("$t", Now()));
        return true;
    }

    public List<string> Favorites() => Strings("SELECT headword FROM favorites ORDER BY added_utc DESC");

    // ---------------- history ----------------
    public void AddHistory(string headword)
    {
        Exec("INSERT INTO history(headword, viewed_utc) VALUES($h,$t)", ("$h", headword), ("$t", Now()));
        Exec("DELETE FROM history WHERE id NOT IN (SELECT id FROM history ORDER BY id DESC LIMIT 2000)");
    }

    public List<string> RecentWords(int limit = 50) =>
        Strings("SELECT headword FROM history GROUP BY headword ORDER BY MAX(id) DESC LIMIT $n", ("$n", limit));

    public void AddSearch(string query)
    {
        Exec("INSERT INTO searches(query, searched_utc) VALUES($q,$t)", ("$q", query), ("$t", Now()));
        Exec("DELETE FROM searches WHERE id NOT IN (SELECT id FROM searches ORDER BY id DESC LIMIT 2000)");
    }

    public List<string> SearchHistory(int limit = 50) =>
        Strings("SELECT query FROM searches GROUP BY query ORDER BY MAX(id) DESC LIMIT $n", ("$n", limit));

    public void ClearHistory()
    {
        Exec("DELETE FROM history");
        Exec("DELETE FROM searches");
    }

    // ---------------- notes ----------------
    public string? GetNote(string headword) => Scalar<string>("SELECT text FROM notes WHERE headword=$h", ("$h", headword));

    public void SetNote(string headword, string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) Exec("DELETE FROM notes WHERE headword=$h", ("$h", headword));
        else Exec("INSERT OR REPLACE INTO notes VALUES($h,$x,$t)", ("$h", headword), ("$x", text.Trim()), ("$t", Now()));
    }

    public List<WordNote> Notes()
    {
        var list = new List<WordNote>();
        using var c = Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText = "SELECT headword, text, updated_utc FROM notes ORDER BY updated_utc DESC";
        using var r = cmd.ExecuteReader();
        while (r.Read()) list.Add(new WordNote(r.GetString(0), r.GetString(1), Parse(r.GetString(2))));
        return list;
    }

    // ---------------- vocabulary lists ----------------
    public List<VocabList> Lists()
    {
        var list = new List<VocabList>();
        using var c = Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText = "SELECT l.id, l.name, (SELECT COUNT(*) FROM list_items i WHERE i.list_id=l.id) FROM lists l ORDER BY l.id";
        using var r = cmd.ExecuteReader();
        while (r.Read()) list.Add(new VocabList(r.GetInt64(0), r.GetString(1), r.GetInt32(2)));
        return list;
    }

    public long CreateList(string name)
    {
        name = name.Trim();
        if (name.Length == 0) throw new ArgumentException("List name is empty.");
        Exec("INSERT OR IGNORE INTO lists(name, created_utc) VALUES($n,$t)", ("$n", name), ("$t", Now()));
        return Scalar<long>("SELECT id FROM lists WHERE name=$n", ("$n", name));
    }

    public void RenameList(long id, string name) => Exec("UPDATE lists SET name=$n WHERE id=$i", ("$n", name.Trim()), ("$i", id));

    public void DeleteList(long id)
    {
        Exec("DELETE FROM list_items WHERE list_id=$i", ("$i", id));
        Exec("DELETE FROM lists WHERE id=$i", ("$i", id));
    }

    public void AddToList(long listId, string headword) =>
        Exec("INSERT OR IGNORE INTO list_items VALUES($l,$h,$t)", ("$l", listId), ("$h", headword), ("$t", Now()));

    public void RemoveFromList(long listId, string headword) =>
        Exec("DELETE FROM list_items WHERE list_id=$l AND headword=$h", ("$l", listId), ("$h", headword));

    public List<string> ListItems(long listId) =>
        Strings("SELECT headword FROM list_items WHERE list_id=$l ORDER BY added_utc", ("$l", listId));

    // ---------------- spaced repetition ----------------
    public SrsCard? GetCard(string headword)
    {
        using var c = Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText = "SELECT ease, interval_days, repetitions, lapses, due_utc, last_utc FROM srs WHERE headword=$h";
        cmd.Parameters.AddWithValue("$h", headword);
        using var r = cmd.ExecuteReader();
        if (!r.Read()) return null;
        return new SrsCard(headword, r.GetDouble(0), r.GetDouble(1), r.GetInt32(2), r.GetInt32(3), Parse(r.GetString(4)),
            r.IsDBNull(5) ? null : Parse(r.GetString(5)));
    }

    public void SaveCard(SrsCard card) =>
        Exec("INSERT OR REPLACE INTO srs VALUES($h,$e,$i,$r,$l,$d,$t)", ("$h", card.Headword), ("$e", card.Ease), ("$i", card.IntervalDays),
            ("$r", card.Repetitions), ("$l", card.Lapses), ("$d", card.DueUtc.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture)),
            ("$t", card.LastReviewUtc?.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture)));

    public List<string> DueWords(IEnumerable<string> pool, DateTime nowUtc, int limit = 20)
    {
        var due = new List<(string, DateTime)>();
        foreach (var w in pool.Distinct())
        {
            var card = GetCard(w);
            if (card == null) due.Add((w, DateTime.MinValue));
            else if (card.DueUtc <= nowUtc) due.Add((w, card.DueUtc));
        }
        return due.OrderBy(d => d.Item2).Take(limit).Select(d => d.Item1).ToList();
    }

    public (int Learned, int Due, int Total) SrsSummary(DateTime nowUtc)
    {
        int total = (int)Scalar<long>("SELECT COUNT(*) FROM srs");
        int due = (int)Scalar<long>("SELECT COUNT(*) FROM srs WHERE due_utc <= $n", ("$n", nowUtc.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture)));
        int learned = (int)Scalar<long>("SELECT COUNT(*) FROM srs WHERE interval_days >= 21");
        return (learned, due, total);
    }

    // ---------------- quizzes ----------------
    public void RecordAnswer(string kind, string? headword, bool correct) =>
        Exec("INSERT INTO quiz_results(kind, headword, correct, answered_utc) VALUES($k,$h,$c,$t)", ("$k", kind), ("$h", headword), ("$c", correct ? 1 : 0), ("$t", Now()));

    public List<QuizStat> QuizStats()
    {
        var list = new List<QuizStat>();
        using var c = Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText = "SELECT kind, SUM(correct), COUNT(*) FROM quiz_results GROUP BY kind ORDER BY kind";
        using var r = cmd.ExecuteReader();
        while (r.Read()) list.Add(new QuizStat(r.GetString(0), r.GetInt32(1), r.GetInt32(2)));
        return list;
    }

    // ---------------- CSV import / export ----------------
    /// <summary>Exports favourites, list items and notes as CSV (columns: list, headword, note).</summary>
    public void ExportCsv(string path)
    {
        var sb = new StringBuilder();
        sb.AppendLine("list,headword,note");
        var notes = Notes().ToDictionary(n => n.Headword, n => n.Text);
        var written = new HashSet<string>();
        // Each note is written once, on the first row of its word, so importing gives the same notes back.
        string? NoteOnce(string h) => notes.TryGetValue(h, out var t) && written.Add(h) ? t : null;
        foreach (var f in Favorites()) sb.AppendLine(Csv("Favorites", f, NoteOnce(f)));
        foreach (var l in Lists())
            foreach (var h in ListItems(l.Id)) sb.AppendLine(Csv(l.Name, h, NoteOnce(h)));
        foreach (var n in notes.Where(n => !written.Contains(n.Key)))
            sb.AppendLine(Csv("", n.Key, n.Value));
        File.WriteAllText(path, sb.ToString(), new UTF8Encoding(true));
    }

    // A cell that starts with one of these is run as a formula by Excel and other spreadsheets;
    // such cells get a leading apostrophe (shown as plain text) that ImportCsv removes again.
    private static readonly char[] FormulaStarts = { '=', '+', '-', '@', '\t', '\r' };

    private static string Csv(params string?[] cells) => string.Join(",", cells.Select(c =>
    {
        c ??= "";
        if (c.Length > 0 && (FormulaStarts.Contains(c[0]) || c[0] == '\'')) c = "'" + c;
        return c.IndexOfAny(new[] { ',', '"', '\n', '\r' }) >= 0 ? "\"" + c.Replace("\"", "\"\"") + "\"" : c;
    }));

    private static string Uncell(string c) =>
        c.Length >= 2 && c[0] == '\'' && (FormulaStarts.Contains(c[1]) || c[1] == '\'') ? c[1..] : c;

    public static List<string[]> ParseCsv(string text)
    {
        var rows = new List<string[]>();
        var row = new List<string>();
        var cell = new StringBuilder();
        bool quoted = false;
        for (int i = 0; i < text.Length; i++)
        {
            char ch = text[i];
            if (quoted)
            {
                if (ch == '"' && i + 1 < text.Length && text[i + 1] == '"') { cell.Append('"'); i++; }
                else if (ch == '"') quoted = false;
                else cell.Append(ch);
            }
            else if (ch == '"') quoted = true;
            else if (ch == ',') { row.Add(cell.ToString()); cell.Clear(); }
            else if (ch == '\n' || ch == '\r')
            {
                if (ch == '\r' && i + 1 < text.Length && text[i + 1] == '\n') i++;
                row.Add(cell.ToString()); cell.Clear();
                if (row.Any(x => x.Length > 0)) rows.Add(row.ToArray());
                row = new List<string>();
            }
            else cell.Append(ch);
        }
        row.Add(cell.ToString());
        if (row.Any(x => x.Length > 0)) rows.Add(row.ToArray());
        return rows;
    }

    /// <summary>Imports a CSV written by <see cref="ExportCsv"/> (or any CSV whose second column is a word). Returns rows imported.</summary>
    public int ImportCsv(string path)
    {
        var rows = ParseCsv(File.ReadAllText(path).TrimStart('﻿'));
        int n = 0;
        foreach (var r in rows)
        {
            if (r.Length >= 2 && r[0] == "list" && r[1] == "headword") continue;
            for (int i = 0; i < r.Length; i++) r[i] = Uncell(r[i]);
            string list = r.Length >= 2 ? r[0].Trim() : "Imported";
            string word = (r.Length >= 2 ? r[1] : r[0]).Trim();
            if (word.Length == 0 || word.Length > 100) continue;
            if (list.Equals("Favorites", StringComparison.OrdinalIgnoreCase)) { if (!IsFavorite(word)) ToggleFavorite(word); }
            else if (list.Length > 0) AddToList(CreateList(list), word);
            if (r.Length >= 3 && r[2].Trim().Length > 0) SetNote(word, r[2]);
            n++;
        }
        return n;
    }

    // ---------------- backup / restore ----------------
    public void Backup(string destinationPath)
    {
        if (File.Exists(destinationPath)) File.Delete(destinationPath);
        using var src = Open();
        using var dst = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = destinationPath, Pooling = false }.ToString());
        dst.Open();
        src.BackupDatabase(dst);
        // The copy inherits WAL mode; switch it to a single self-contained file so no -wal/-shm files are left
        // next to the backup and it can be copied or emailed on its own.
        using (var cmd = dst.CreateCommand()) { cmd.CommandText = "PRAGMA journal_mode=DELETE"; cmd.ExecuteScalar(); }
    }

    /// <summary>Replaces all personal data with the contents of a backup file (validated first).</summary>
    public void Restore(string backupPath)
    {
        using (var test = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = backupPath, Mode = SqliteOpenMode.ReadOnly, Pooling = false }.ToString()))
        {
            test.Open();
            using var cmd = test.CreateCommand();
            cmd.CommandText = "SELECT value FROM info WHERE key='schema_version'";
            if (cmd.ExecuteScalar() is not string v || v != SchemaVersion.ToString(CultureInfo.InvariantCulture))
                throw new InvalidDataException("This file is not an Unravel backup.");
            cmd.CommandText = "PRAGMA integrity_check";
            if ((string?)cmd.ExecuteScalar() != "ok") throw new InvalidDataException("The backup file is damaged.");
        }
        var safety = FilePath + ".before-restore";
        Backup(safety);
        try
        {
            using var src = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = backupPath, Mode = SqliteOpenMode.ReadOnly, Pooling = false }.ToString());
            src.Open();
            using var dst = Open();
            src.BackupDatabase(dst);
        }
        catch
        {
            using var s = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = safety, Pooling = false }.ToString());
            s.Open();
            using var d = Open();
            s.BackupDatabase(d);
            throw;
        }
    }

    private List<string> Strings(string sql, params (string, object?)[] ps)
    {
        var list = new List<string>();
        using var c = Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText = sql;
        foreach (var (n, v) in ps) cmd.Parameters.AddWithValue(n, v ?? DBNull.Value);
        using var r = cmd.ExecuteReader();
        while (r.Read()) list.Add(r.GetString(0));
        return list;
    }

    public void Dispose() => SqliteConnection.ClearAllPools();
}
