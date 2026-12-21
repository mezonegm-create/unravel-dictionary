using Unravel.Core.Data;

namespace Unravel.Core.Search;

public enum MatchKind
{
    Exact,
    Inflection,
    Variant,
    Prefix,
    Phrase,
    Fuzzy,
    Definition,
    Example,
}

public sealed record SearchHit(int Id, string Headword, MatchKind Kind, string Note = "", double Zipf = 0)
{
    public string Display => Note.Length > 0 ? $"{Headword}  —  {Note}" : Headword;
}

public sealed class SearchResults
{
    public string Query { get; init; } = "";
    public List<SearchHit> Hits { get; } = new();
    /// <summary>Best entry to open directly (exact match, inflection or variant), if any.</summary>
    public SearchHit? Best => Hits.FirstOrDefault(h => h.Kind is MatchKind.Exact or MatchKind.Inflection or MatchKind.Variant);
    public List<SearchHit> Suggestions => Hits.Where(h => h.Kind == MatchKind.Fuzzy).ToList();
    public bool IsEmpty => Hits.Count == 0;
}

/// <summary>
/// Search over the dictionary: exact, inflected forms (went → go), spelling variants
/// (colour → color), prefixes, phrases/idioms, typo correction and full-text search.
/// Only headword keys are held in memory; entry content stays in SQLite.
/// </summary>
public sealed class SearchEngine
{
    private readonly DictionaryDatabase _db;
    private readonly int[] _ids;
    private readonly string[] _keys;
    private readonly string[] _heads;
    private readonly float[] _zipf;
    private readonly HashSet<string> _headKeys;
    private readonly HashSet<string> _formKeys;
    private readonly Dictionary<int, int> _indexById;

    public SearchEngine(DictionaryDatabase db)
    {
        _db = db;
        (_ids, _keys, _heads, _zipf) = db.LoadIndex();
        _headKeys = new HashSet<string>(_keys, StringComparer.Ordinal);
        _formKeys = db.LoadFormKeys();
        _indexById = new Dictionary<int, int>(_ids.Length);
        for (int i = 0; i < _ids.Length; i++) _indexById[_ids[i]] = i;
    }

    public DictionaryDatabase Database => _db;
    public int HeadwordCount => _ids.Length;

    /// <summary>True when a token (as written in text) can be opened as a dictionary entry.</summary>
    public bool IsKnown(string token)
    {
        var k = TextNormalizer.Key(token);
        return _headKeys.Contains(k) || _formKeys.Contains(k);
    }

    public bool IsHeadword(string token) => _headKeys.Contains(TextNormalizer.Key(token));

    /// <summary>Resolves a word or phrase to the entry it should open, or null.</summary>
    public SearchHit? Resolve(string text)
    {
        var key = TextNormalizer.Key(text);
        if (key.Length == 0) return null;
        var exact = _db.FindExact(key);
        var forms = _db.ResolveForm(key);
        if (exact.Count > 0)
        {
            // prefer the spelling that matches case exactly (Polish vs polish)
            var e = exact.FirstOrDefault(x => x.Headword == TextNormalizer.Clean(text)) ?? exact[0];
            var other = forms.Where(f => f.EntryId != e.Id).ToList();
            if (other.Count > 0 && MayRedirect(e, other[0]) && IsMinorComparedTo(e.Id, other[0].EntryId))
            {
                var f0 = other[0];
                return new SearchHit(f0.EntryId, f0.Headword, IsVariant(f0.Label) ? MatchKind.Variant : MatchKind.Inflection, f0.Label);
            }
            return new SearchHit(e.Id, e.Headword, MatchKind.Exact, "", e.Zipf);
        }
        if (forms.Count > 0)
        {
            var f = forms[0];
            return new SearchHit(f.EntryId, f.Headword, IsVariant(f.Label) ? MatchKind.Variant : MatchKind.Inflection, f.Label);
        }
        return null;
    }

    /// <summary>
    /// Whether a headword that has its own entry may be sent to another entry it is a form of.
    /// Never for single letters (b, c, m), never for a spelling "variant" that is really a different word
    /// (it's / it, isn't / is, every day / everyday) — only case variants (He / he) — and never for a
    /// "plural of" link when the headword itself is not a noun (its / it).
    /// </summary>
    private bool MayRedirect(HeadwordRef headword, FormRef target)
    {
        var key = TextNormalizer.Key(headword.Headword);
        if (key.Length <= 1) return false;
        if (IsVariant(target.Label)) return key == TextNormalizer.Key(target.Headword);
        return IsPlausibleForm(headword.Id, target.Label);
    }

    /// <summary>
    /// False for a "plural of" link on a pronoun or determiner (Wiktionary lists "its" and "them" as plurals of "it",
    /// "hers" of "her", "us" of the letter U). Other entries keep the link: "mice" (only a verb entry) is still
    /// the plural of "mouse", "oxen" of "ox".
    /// </summary>
    private bool IsPlausibleForm(int entryId, string label)
    {
        if (!label.StartsWith("plural", StringComparison.OrdinalIgnoreCase)) return true;
        var e = _db.GetEntry(entryId);
        return e == null || !e.Pos.Any(p => p.PartOfSpeech is "pronoun" or "determiner");
    }

    /// <summary>Sense labels that mark a meaning as marginal for a learner.</summary>
    public static readonly HashSet<string> MinorTags = new(StringComparer.Ordinal)
    {
        "obsolete", "archaic", "dated", "rare", "dialectal", "nonstandard", "regional", "historical", "proscribed",
        "Scotland", "Northern-England", "Ireland", "uncommon", "nonce-word", "humorous",
    };

    /// <summary>
    /// True when a headword that is also an inflected form (went, mice) should open its base entry instead:
    /// all its own senses are archaic/rare/regional, or it has at most two senses while the base has five or more.
    /// </summary>
    private bool IsMinorComparedTo(int entryId, int baseId)
    {
        var e = _db.GetEntry(entryId);
        if (e == null) return true;
        var senses = e.AllSenses().ToList();
        if (senses.Count == 0 || senses.All(s => s.Tags != null && s.Tags.Any(MinorTags.Contains))) return true;
        if (senses.Count <= 2)
        {
            var b = _db.GetEntry(baseId);
            if (b != null && b.AllSenses().Count() >= 5) return true;
        }
        return false;
    }

    /// <summary>Other entries this exact headword is an inflection or variant of ("saw" → past tense of "see").</summary>
    public List<FormRef> AlsoFormOf(string headword, int entryId)
    {
        var key = TextNormalizer.Key(headword);
        // Only grammatical relations (saw: past tense of see). Case variants (love / Love) and
        // "alternative spelling of" links from a common word to a rare one (set / sett) are noise.
        return _db.ResolveForm(key).Where(f => f.EntryId != entryId && TextNormalizer.Key(f.Headword) != key && !IsVariant(f.Label) && IsPlausibleForm(entryId, f.Label))
            .GroupBy(f => f.EntryId).Select(g => g.First()).Take(4).ToList();
    }

    /// <summary>
    /// Other entries a typed form also belongs to, besides the one that was opened
    /// ("leaves" opened "leave"; it is also the plural of "leaf").
    /// </summary>
    public List<FormRef> OtherBasesOf(string typedForm, int openedEntryId)
    {
        var key = TextNormalizer.Key(typedForm);
        return _db.ResolveForm(key).Where(f => f.EntryId != openedEntryId && TextNormalizer.Key(f.Headword) != key && !IsVariant(f.Label))
            .GroupBy(f => f.EntryId).Select(g => g.First()).Take(3).ToList();
    }

    private static bool IsVariant(string label) =>
        label.StartsWith("alternative", StringComparison.OrdinalIgnoreCase) || label.Contains("spelling", StringComparison.OrdinalIgnoreCase) ||
        label.Contains(" form of ", StringComparison.OrdinalIgnoreCase) && !label.StartsWith("comparative", StringComparison.Ordinal);

    /// <summary>Fast suggestions while the user types (prefix + resolved form).</summary>
    public List<SearchHit> Suggest(string text, int limit = 12)
    {
        var key = TextNormalizer.Key(text);
        var list = new List<SearchHit>();
        if (key.Length == 0) return list;
        var seen = new HashSet<int>();
        foreach (var f in _db.ResolveForm(key).Take(3))
            if (seen.Add(f.EntryId))
                list.Add(new SearchHit(f.EntryId, f.Headword, IsVariant(f.Label) ? MatchKind.Variant : MatchKind.Inflection, f.Label));
        foreach (var p in _db.Prefix(key, limit))
            if (seen.Add(p.Id))
                list.Insert(p.Headword.Length == key.Length && TextNormalizer.Key(p.Headword) == key ? 0 : list.Count,
                    new SearchHit(p.Id, p.Headword, TextNormalizer.Key(p.Headword) == key ? MatchKind.Exact : MatchKind.Prefix, KindNote(p.Kind), p.Zipf));
        if (list.Count == 0 && key.Length >= 3)
            list.AddRange(Fuzzy(key, 8));
        return list.Take(limit).ToList();
    }

    private static string KindNote(string kind) => kind switch
    {
        "idiom" => "idiom",
        "phrasal_verb" => "phrasal verb",
        _ => "",
    };

    /// <summary>Full search when the user presses Enter.</summary>
    public SearchResults Search(string text, bool includeFullText = true)
    {
        var res = new SearchResults { Query = text };
        var key = TextNormalizer.Key(text);
        if (key.Length == 0) return res;
        var seen = new HashSet<int>();
        void Add(SearchHit h) { if (seen.Add(h.Id)) res.Hits.Add(h); }

        foreach (var e in _db.FindExact(key)) Add(new SearchHit(e.Id, e.Headword, MatchKind.Exact, KindNote(e.Kind), e.Zipf));
        foreach (var f in _db.ResolveForm(key))
            Add(new SearchHit(f.EntryId, f.Headword, IsVariant(f.Label) ? MatchKind.Variant : MatchKind.Inflection, f.Label));
        if (key.Contains(' '))
        {
            foreach (var p in _db.PhrasesContaining(key, 15)) Add(new SearchHit(p.Id, p.Headword, MatchKind.Phrase, KindNote(p.Kind), p.Zipf));
        }
        foreach (var p in _db.Prefix(key, 15)) Add(new SearchHit(p.Id, p.Headword, MatchKind.Prefix, KindNote(p.Kind), p.Zipf));
        if (!key.Contains(' '))
            foreach (var p in _db.PhrasesContaining(key, 15)) Add(new SearchHit(p.Id, p.Headword, MatchKind.Phrase, KindNote(p.Kind), p.Zipf));
        if (res.Best == null)
            foreach (var f in Fuzzy(key, 10)) Add(f);
        if (includeFullText)
        {
            foreach (var d in _db.FullText(text, true, false, 25)) Add(new SearchHit(d.Id, d.Headword, MatchKind.Definition, "in a definition", d.Zipf));
            foreach (var d in _db.FullText(text, false, true, 25)) Add(new SearchHit(d.Id, d.Headword, MatchKind.Example, "in an example", d.Zipf));
        }
        return res;
    }

    /// <summary>Typo-tolerant lookup using restricted Damerau–Levenshtein distance.</summary>
    public List<SearchHit> Fuzzy(string key, int limit = 8)
    {
        int maxDist = key.Length <= 4 ? 1 : key.Length <= 8 ? 2 : 3;
        var best = new List<(int Dist, float Zipf, int Index)>();
        for (int i = 0; i < _keys.Length; i++)
        {
            var k = _keys[i];
            if (Math.Abs(k.Length - key.Length) > maxDist) continue;
            int d = Distance(key, k, maxDist);
            if (d <= maxDist) best.Add((d, _zipf[i], i));
        }
        return best
            .OrderBy(b => b.Dist).ThenByDescending(b => b.Zipf)
            .Take(limit)
            .Select(b => new SearchHit(_ids[b.Index], _heads[b.Index], MatchKind.Fuzzy, "did you mean?", b.Zipf))
            .ToList();
    }

    /// <summary>Optimal string alignment distance with an early exit once <paramref name="max"/> is exceeded.</summary>
    public static int Distance(string a, string b, int max)
    {
        int n = a.Length, m = b.Length;
        if (Math.Abs(n - m) > max) return max + 1;
        var prev2 = new int[m + 1];
        var prev = new int[m + 1];
        var cur = new int[m + 1];
        for (int j = 0; j <= m; j++) prev[j] = j;
        for (int i = 1; i <= n; i++)
        {
            cur[0] = i;
            int rowMin = cur[0];
            for (int j = 1; j <= m; j++)
            {
                int cost = a[i - 1] == b[j - 1] ? 0 : 1;
                int v = Math.Min(Math.Min(prev[j] + 1, cur[j - 1] + 1), prev[j - 1] + cost);
                if (i > 1 && j > 1 && a[i - 1] == b[j - 2] && a[i - 2] == b[j - 1])
                    v = Math.Min(v, prev2[j - 2] + 1);
                cur[j] = v;
                if (v < rowMin) rowMin = v;
            }
            if (rowMin > max) return max + 1;
            (prev2, prev, cur) = (prev, cur, prev2);
        }
        return prev[m];
    }

    /// <summary>Headword reference for previous/next navigation.</summary>
    public HeadwordRef? Neighbor(int id, int delta) => _db.Neighbor(id, delta);

    public string? HeadwordOf(int id) => _indexById.TryGetValue(id, out var i) ? _heads[i] : null;
}
