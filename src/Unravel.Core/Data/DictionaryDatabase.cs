using System.IO.Compression;
using System.Text.Json;
using Microsoft.Data.Sqlite;

namespace Unravel.Core.Data;

/// <summary>
/// Read-only access to the replaceable dictionary content database (unravel-dictionary.db).
/// Personal data lives in a separate database (see <see cref="UserData.UserDatabase"/>).
/// </summary>
public sealed class DictionaryDatabase : IDisposable
{
    public const int SupportedSchemaVersion = 1;
    private readonly string _connectionString;

    public string FilePath { get; }
    public DictionaryInfo Info { get; }

    public DictionaryDatabase(string path)
    {
        if (!File.Exists(path)) throw new FileNotFoundException("Dictionary database not found.", path);
        FilePath = Path.GetFullPath(path);
        _connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = FilePath,
            Mode = SqliteOpenMode.ReadOnly,
            Cache = SqliteCacheMode.Private,
            Pooling = true,
        }.ToString();
        Info = ReadInfo();
        if (Info.SchemaVersion > SupportedSchemaVersion)
            throw new InvalidDataException($"Dictionary schema {Info.SchemaVersion} is newer than this version of Unravel supports ({SupportedSchemaVersion}).");
    }

    private SqliteConnection Open()
    {
        var c = new SqliteConnection(_connectionString);
        c.Open();
        return c;
    }

    private DictionaryInfo ReadInfo()
    {
        var raw = new Dictionary<string, string>();
        using var c = Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText = "SELECT key, value FROM meta";
        using var r = cmd.ExecuteReader();
        while (r.Read()) raw[r.GetString(0)] = r.GetString(1);
        int I(string k) => raw.TryGetValue(k, out var v) && int.TryParse(v, out var n) ? n : 0;
        string S(string k) => raw.TryGetValue(k, out var v) ? v : "";
        return new DictionaryInfo
        {
            DbVersion = S("db_version"), SchemaVersion = I("schema_version"), Headwords = I("headwords"),
            Senses = I("senses"), Examples = I("examples"), Idioms = I("idioms"), PhrasalVerbs = I("phrasal_verbs"),
            License = S("license"), Sources = S("sources"), BuiltUtc = S("built_utc"), Raw = raw,
        };
    }

    public static EntryData Decode(byte[] blob)
    {
        using var ms = new MemoryStream(blob);
        using var z = new ZLibStream(ms, CompressionMode.Decompress);
        return JsonSerializer.Deserialize<EntryData>(z) ?? new EntryData();
    }

    public EntryData? GetEntry(int id)
    {
        using var c = Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText = "SELECT data FROM entries WHERE id = $id";
        cmd.Parameters.AddWithValue("$id", id);
        if (cmd.ExecuteScalar() is not byte[] blob) return null;
        var e = Decode(blob);
        e.Id = id;
        return e;
    }

    public int Count()
    {
        using var c = Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText = "SELECT COUNT(*) FROM entries";
        return Convert.ToInt32(cmd.ExecuteScalar());
    }

    private static List<HeadwordRef> ReadRefs(SqliteCommand cmd)
    {
        var list = new List<HeadwordRef>();
        using var r = cmd.ExecuteReader();
        while (r.Read()) list.Add(new HeadwordRef(r.GetInt32(0), r.GetString(1), r.GetString(2), r.GetDouble(3)));
        return list;
    }

    /// <summary>Headwords whose normalised key equals <paramref name="key"/> (e.g. "polish" and "Polish").</summary>
    public List<HeadwordRef> FindExact(string key)
    {
        using var c = Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText = "SELECT id, headword, kind, zipf FROM entries WHERE norm = $k ORDER BY (headword = lower(headword)) DESC, zipf DESC";
        cmd.Parameters.AddWithValue("$k", key);
        return ReadRefs(cmd);
    }

    /// <summary>Prefix search on the normalised key, most frequent first.</summary>
    public List<HeadwordRef> Prefix(string keyPrefix, int limit = 20)
    {
        if (string.IsNullOrEmpty(keyPrefix)) return new();
        using var c = Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText = """
            SELECT id, headword, kind, zipf FROM entries
            WHERE norm >= $lo AND norm < $hi
            ORDER BY (norm = $lo) DESC, zipf DESC, length(norm), norm LIMIT $n
            """;
        cmd.Parameters.AddWithValue("$lo", keyPrefix);
        cmd.Parameters.AddWithValue("$hi", keyPrefix + "￿");
        cmd.Parameters.AddWithValue("$n", limit);
        return ReadRefs(cmd);
    }

    /// <summary>Alphabetical slice starting at the given key (for browsing).</summary>
    public List<HeadwordRef> Browse(string fromKey, int limit = 50)
    {
        using var c = Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText = "SELECT id, headword, kind, zipf FROM entries WHERE norm >= $k ORDER BY id LIMIT $n";
        cmd.Parameters.AddWithValue("$k", fromKey);
        cmd.Parameters.AddWithValue("$n", limit);
        return ReadRefs(cmd);
    }

    public HeadwordRef? Neighbor(int id, int delta)
    {
        using var c = Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText = "SELECT id, headword, kind, zipf FROM entries WHERE id = $id";
        cmd.Parameters.AddWithValue("$id", id + delta);
        return ReadRefs(cmd).FirstOrDefault();
    }

    public HeadwordRef? GetRef(int id) => Neighbor(id, 0);

    /// <summary>Inflected forms and spelling variants that point at a headword (went → go, colour → color).</summary>
    public List<FormRef> ResolveForm(string key)
    {
        var list = new List<FormRef>();
        using var c = Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText = """
            SELECT f.entry_id, e.headword, f.form, f.label FROM forms f JOIN entries e ON e.id = f.entry_id
            WHERE f.form_norm = $k ORDER BY e.zipf DESC LIMIT 20
            """;
        cmd.Parameters.AddWithValue("$k", key);
        using var r = cmd.ExecuteReader();
        while (r.Read()) list.Add(new FormRef(r.GetInt32(0), r.GetString(1), r.GetString(2), r.GetString(3)));
        return list;
    }

    /// <summary>Multiword headwords (idioms, phrasal verbs, phrases) containing the given words.</summary>
    public List<HeadwordRef> PhrasesContaining(string key, int limit = 30, string? kind = null)
    {
        using var c = Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText = $"""
            SELECT id, headword, kind, zipf FROM entries
            WHERE kind IN ('idiom','phrasal_verb','phrase') {(kind != null ? "AND kind = $kind" : "")}
              AND (' ' || norm || ' ') LIKE $pat ESCAPE '\'
            ORDER BY zipf DESC, length(norm) LIMIT $n
            """;
        var esc = key.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_");
        cmd.Parameters.AddWithValue("$pat", "% " + esc + " %");
        cmd.Parameters.AddWithValue("$n", limit);
        if (kind != null) cmd.Parameters.AddWithValue("$kind", kind);
        return ReadRefs(cmd);
    }

    /// <summary>Full-text search within definitions and/or examples (SQLite FTS5, Porter stemming).</summary>
    public List<HeadwordRef> FullText(string query, bool definitions = true, bool examples = true, int limit = 50)
    {
        var terms = TextNormalizer.Tokens(query).Select(t => t.Word.Replace("\"", "")).Where(t => t.Length > 0).ToList();
        if (terms.Count == 0) return new();
        var phrase = "\"" + string.Join(" ", terms) + "\"";
        string match = (definitions, examples) switch
        {
            (true, false) => "defs : " + phrase,
            (false, true) => "examples : " + phrase,
            _ => phrase,
        };
        using var c = Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText = """
            SELECT e.id, e.headword, e.kind, e.zipf FROM fts JOIN entries e ON e.id = fts.rowid
            WHERE fts MATCH $q ORDER BY rank LIMIT $n
            """;
        cmd.Parameters.AddWithValue("$q", match);
        cmd.Parameters.AddWithValue("$n", limit);
        try { return ReadRefs(cmd); }
        catch (SqliteException) { return new(); }
    }

    /// <summary>All headwords (id, key, zipf) in id order — used for fuzzy search and clickable-word detection.</summary>
    public (int[] Ids, string[] Keys, string[] Headwords, float[] Zipf) LoadIndex()
    {
        int n = Count();
        var ids = new int[n]; var keys = new string[n]; var heads = new string[n]; var zipf = new float[n];
        using var c = Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText = "SELECT id, norm, headword, zipf FROM entries ORDER BY id";
        using var r = cmd.ExecuteReader();
        int i = 0;
        while (r.Read() && i < n)
        {
            ids[i] = r.GetInt32(0); keys[i] = r.GetString(1); heads[i] = r.GetString(2); zipf[i] = (float)r.GetDouble(3);
            i++;
        }
        return (ids, keys, heads, zipf);
    }

    public HashSet<string> LoadFormKeys()
    {
        var set = new HashSet<string>(StringComparer.Ordinal);
        using var c = Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText = "SELECT DISTINCT form_norm FROM forms";
        using var r = cmd.ExecuteReader();
        while (r.Read()) set.Add(r.GetString(0));
        return set;
    }

    private static readonly HashSet<string> OffensiveTags = new(StringComparer.OrdinalIgnoreCase)
        { "vulgar", "offensive", "derogatory", "slur", "ethnic slur", "pejorative", "ethnic" };

    /// <summary>
    /// True when a word should not be offered unasked (Word of the Day, Random word, quiz options):
    /// its first sense, or at least half of its senses, are tagged vulgar, offensive, derogatory or a slur.
    /// Looking such a word up still works normally.
    /// </summary>
    public static bool IsUnsuitableForSuggestions(EntryData e)
    {
        var senses = e.AllSenses().ToList();
        if (senses.Count == 0) return false;
        static bool Flag(Sense s) => (s.Tags ?? new()).Concat(s.Topics ?? new()).Any(OffensiveTags.Contains);
        return Flag(senses[0]) || senses.Count(Flag) * 2 >= senses.Count;
    }

    /// <summary>Random common headword (single word, reasonably frequent), never a vulgar or offensive one.</summary>
    public HeadwordRef? Random(Random rng, double minZipf = 3.0, double maxZipf = 7.5)
    {
        HeadwordRef? last = null;
        for (int tries = 0; tries < 40; tries++)
        {
            var r = RandomAny(rng, minZipf, maxZipf);
            if (r == null) return null;
            last = r;
            var e = GetEntry(r.Id);
            if (e == null || !IsUnsuitableForSuggestions(e)) return r;
        }
        return last;
    }

    private HeadwordRef? RandomAny(Random rng, double minZipf, double maxZipf)
    {
        using var c = Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText = "SELECT COUNT(*) FROM entries WHERE kind='word' AND zipf BETWEEN $a AND $b";
        cmd.Parameters.AddWithValue("$a", minZipf);
        cmd.Parameters.AddWithValue("$b", maxZipf);
        int n = Convert.ToInt32(cmd.ExecuteScalar());
        if (n == 0) return null;
        cmd.CommandText = "SELECT id, headword, kind, zipf FROM entries WHERE kind='word' AND zipf BETWEEN $a AND $b ORDER BY id LIMIT 1 OFFSET $o";
        cmd.Parameters.AddWithValue("$o", rng.Next(n));
        return ReadRefs(cmd).FirstOrDefault();
    }

    /// <summary>Deterministic Word of the Day: the same word all day, a different one each day.</summary>
    public HeadwordRef? WordOfTheDay(DateOnly date)
    {
        var seed = date.Year * 1000 + date.DayOfYear;
        return Random(new Random(seed), 2.8, 4.2);
    }

    public static void ReleaseFileHandles() => SqliteConnection.ClearAllPools();

    public void Dispose() => ReleaseFileHandles();
}
