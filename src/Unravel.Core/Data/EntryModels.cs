using System.Text.Json.Serialization;

namespace Unravel.Core.Data;

/// <summary>One dictionary headword as stored (compressed JSON) in the <c>entries.data</c> column.</summary>
public sealed class EntryData
{
    [JsonPropertyName("w")] public string Word { get; set; } = "";
    [JsonPropertyName("k")] public string Kind { get; set; } = "word";
    [JsonPropertyName("pr")] public Pronunciations? Pron { get; set; }
    [JsonPropertyName("syl")] public string? Syllables { get; set; }
    [JsonPropertyName("alt")] public List<string>? AlternativeSpellings { get; set; }
    [JsonPropertyName("pos")] public List<PosBlock> Pos { get; set; } = new();
    [JsonPropertyName("syn")] public List<string>? Synonyms { get; set; }
    [JsonPropertyName("ant")] public List<string>? Antonyms { get; set; }
    [JsonPropertyName("fam")] public List<string>? WordFamily { get; set; }
    [JsonPropertyName("idi")] public List<string>? Idioms { get; set; }
    [JsonPropertyName("pv")] public List<string>? PhrasalVerbs { get; set; }
    [JsonPropertyName("phr")] public List<string>? Phrases { get; set; }
    [JsonPropertyName("rel")] public List<string>? Related { get; set; }
    [JsonPropertyName("ety")] public List<string>? Etymology { get; set; }
    [JsonPropertyName("src")] public List<string>? Sources { get; set; }

    [JsonIgnore] public int Id { get; set; }

    public IEnumerable<Sense> AllSenses() => Pos.SelectMany(p => p.Senses);

    public string? FirstDefinition() => AllSenses().Select(s => s.Definition).FirstOrDefault(d => !string.IsNullOrWhiteSpace(d));

    public string KindLabel => Kind switch
    {
        "idiom" => "idiom",
        "phrasal_verb" => "phrasal verb",
        "affix" => "affix",
        "abbreviation" => "abbreviation",
        "phrase" => "phrase",
        _ => "",
    };
}

public sealed class Pronunciations
{
    [JsonPropertyName("uk")] public List<string>? Uk { get; set; }
    [JsonPropertyName("us")] public List<string>? Us { get; set; }
    [JsonPropertyName("x")] public List<string>? Other { get; set; }
}

public sealed class PosBlock
{
    [JsonPropertyName("p")] public string PartOfSpeech { get; set; } = "";
    [JsonPropertyName("senses")] public List<Sense> Senses { get; set; } = new();
    [JsonPropertyName("gram")] public List<string>? Grammar { get; set; }
    [JsonPropertyName("forms")] public List<List<string>>? Forms { get; set; }
    [JsonPropertyName("irregular")] public bool Irregular { get; set; }
    [JsonPropertyName("ety")] public int? EtymologyIndex { get; set; }
    [JsonPropertyName("src")] public string? Source { get; set; }
}

public sealed class Sense
{
    [JsonPropertyName("d")] public string Definition { get; set; } = "";
    [JsonPropertyName("parent")] public string? Parent { get; set; }
    [JsonPropertyName("tags")] public List<string>? Tags { get; set; }
    [JsonPropertyName("topics")] public List<string>? Topics { get; set; }
    [JsonPropertyName("ex")] public List<Example>? Examples { get; set; }
    [JsonPropertyName("syn")] public List<string>? Synonyms { get; set; }
    [JsonPropertyName("ant")] public List<string>? Antonyms { get; set; }
}

public sealed class Example
{
    [JsonPropertyName("t")] public string Text { get; set; } = "";
    [JsonPropertyName("ref")] public string? Reference { get; set; }
}

public sealed record HeadwordRef(int Id, string Headword, string Kind = "word", double Zipf = 0);

public sealed record FormRef(int EntryId, string Headword, string Form, string Label);

public sealed class DictionaryInfo
{
    public string DbVersion { get; init; } = "";
    public int SchemaVersion { get; init; }
    public int Headwords { get; init; }
    public int Senses { get; init; }
    public int Examples { get; init; }
    public int Idioms { get; init; }
    public int PhrasalVerbs { get; init; }
    public string License { get; init; } = "";
    public string Sources { get; init; } = "";
    public string BuiltUtc { get; init; } = "";
    public IReadOnlyDictionary<string, string> Raw { get; init; } = new Dictionary<string, string>();
}
