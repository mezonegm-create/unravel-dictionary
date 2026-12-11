using Unravel.Core.Speech;

namespace Unravel.Core.Tests;

/// <summary>
/// Compares the C# eSpeak phonemiser with tools/voice_eval/espeak_phonemize.py (expected strings below were
/// produced by it). Runs when UNRAVEL_PIPER_DIR points to a Piper 2023.11.14-2 folder (CI downloads one).
/// </summary>
public class PhonemizerTests
{
    private static readonly Dictionary<string, string> Diphthongs = new()
    {
        ["aɪ"] = "", ["aʊ"] = "", ["ɔɪ"] = "", ["eɪ"] = "", ["oʊ"] = "",
    };

    public static TheoryData<string, string> Cases => new()
    {
        { "love", "lˈʌv" },
        { "schedule", "skˈɛdʒuːl" },
        { "water", "wˈɔːɾɚ" },
        { "better", "bˈɛɾɚ" },
        { "pronunciation", "pɹənˌʌnsɪˈʃən" },
        { "It was pure serendipity that we met on the train to Edinburgh.", "ɪt wʌz pjˈʊɹ sˌɛɹəndˈɪpᵻɾi ðæt wiː mˈɛt ɔnðə tɹˈn tʊ ˈɛdɪnbʌɹə." },
        { "I like my nice bike, how now brown cow, boy toy!", " lˈk m nˈs bˈk, hˌ nˈ bɹˈn kˈ, bˈ tˈ!" },
        { "Is it tomato?", "ɪz ɪt təmˈɾ?" },
    };

    [Theory]
    [MemberData(nameof(Cases))]
    public void MatchesReferencePhonemiser(string text, string expected)
    {
        var dir = Environment.GetEnvironmentVariable("UNRAVEL_PIPER_DIR");
        if (string.IsNullOrEmpty(dir)) return; // engine not available on this machine
        var p = EspeakPhonemizer.Open(dir);
        Assert.Equal(expected.Normalize(System.Text.NormalizationForm.FormD), p.Phonemize(text, "en-us", Diphthongs));
    }

    [Fact]
    public void BritishPhonemesDifferForSchedule()
    {
        var dir = Environment.GetEnvironmentVariable("UNRAVEL_PIPER_DIR");
        if (string.IsNullOrEmpty(dir)) return;
        var p = EspeakPhonemizer.Open(dir);
        Assert.Equal("ʃˈɛdjuːl", p.Phonemize("schedule", "en"));
        Assert.Equal("skˈɛdʒuːl", p.Phonemize("schedule", "en-us"));
    }
}
