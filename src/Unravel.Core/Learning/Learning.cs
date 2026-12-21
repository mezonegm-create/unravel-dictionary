using Unravel.Core.Data;
using Unravel.Core.Search;

namespace Unravel.Core.UserData
{
    public sealed record SrsCard(string Headword, double Ease, double IntervalDays, int Repetitions, int Lapses, DateTime DueUtc, DateTime? LastReviewUtc);
}

namespace Unravel.Core.Learning
{
    using Unravel.Core.UserData;

    public enum ReviewGrade { Again = 0, Hard = 3, Good = 4, Easy = 5 }

    /// <summary>SM-2 spaced repetition (the algorithm popularised by SuperMemo / Anki).</summary>
    public static class SpacedRepetition
    {
        public static SrsCard NewCard(string headword, DateTime nowUtc) => new(headword, 2.5, 0, 0, 0, nowUtc, null);

        public static SrsCard Review(SrsCard card, ReviewGrade grade, DateTime nowUtc)
        {
            int q = (int)grade;
            double ease = card.Ease;
            int reps = card.Repetitions;
            int lapses = card.Lapses;
            double interval;
            if (q < 3)
            {
                reps = 0;
                lapses++;
                interval = 0; // see again in this session / within 10 minutes
            }
            else
            {
                reps++;
                interval = reps switch
                {
                    1 => 1,
                    2 => 6,
                    _ => Math.Round(card.IntervalDays * ease, 1),
                };
                if (grade == ReviewGrade.Hard) interval = Math.Max(1, Math.Round(interval * 0.6, 1));
                if (grade == ReviewGrade.Easy) interval = Math.Round(interval * 1.3, 1);
            }
            ease = Math.Max(1.3, ease + (0.1 - (5 - q) * (0.08 + (5 - q) * 0.02)));
            var due = interval <= 0 ? nowUtc.AddMinutes(10) : nowUtc.AddDays(interval);
            return new SrsCard(card.Headword, Math.Round(ease, 3), interval, reps, lapses, due, nowUtc);
        }
    }

    public enum QuizKind { Meaning, Synonym, Antonym, FillInBlank, Listening, Spelling }

    public sealed class QuizQuestion
    {
        public QuizKind Kind { get; init; }
        public string Prompt { get; init; } = "";
        public string Answer { get; init; } = "";
        public List<string> Options { get; init; } = new();
        /// <summary>Text to speak aloud for listening / spelling questions.</summary>
        public string? SpeakText { get; init; }
        public string Headword { get; init; } = "";
        public bool IsMultipleChoice => Options.Count > 0;

        public bool Check(string response) =>
            string.Equals(TextNormalizer.Key(response).Trim(), TextNormalizer.Key(Answer).Trim(), StringComparison.Ordinal);
    }

    /// <summary>Builds vocabulary exercises from real dictionary entries (nothing is invented).</summary>
    public sealed class QuizGenerator
    {
        private readonly SearchEngine _search;
        private readonly Random _rng;

        public QuizGenerator(SearchEngine search, Random? rng = null)
        {
            _search = search;
            _rng = rng ?? new Random();
        }

        private EntryData? Load(string word)
        {
            var hit = _search.Resolve(word);
            return hit == null ? null : _search.Database.GetEntry(hit.Id);
        }

        private List<string> Distractors(string answer, int count)
        {
            var list = new List<string>();
            for (int tries = 0; list.Count < count && tries < 60; tries++)
            {
                var r = _search.Database.Random(_rng, 3.2, 5.5);
                if (r != null && !r.Headword.Equals(answer, StringComparison.OrdinalIgnoreCase) && !list.Contains(r.Headword))
                    list.Add(r.Headword);
            }
            return list;
        }

        private List<string> Shuffle(IEnumerable<string> items) => items.OrderBy(_ => _rng.Next()).ToList();

        private static string Blank(string sentence, string word, out bool found)
        {
            found = false;
            var tokens = TextNormalizer.Tokens(sentence).ToList();
            var key = TextNormalizer.Key(word);
            foreach (var t in tokens.OrderByDescending(t => t.Start))
            {
                var k = TextNormalizer.Key(t.Word);
                if (k == key || (k.StartsWith(key, StringComparison.Ordinal) && k.Length - key.Length <= 3))
                {
                    found = true;
                    sentence = sentence[..t.Start] + "_____" + sentence[(t.Start + t.Length)..];
                }
            }
            return sentence;
        }

        /// <summary>Creates a question of the given kind for one of the words, or null when the data cannot support it.</summary>
        public QuizQuestion? Create(QuizKind kind, string word)
        {
            var e = Load(word);
            if (e == null) return null;
            var def = e.FirstDefinition();
            switch (kind)
            {
                case QuizKind.Meaning:
                    if (def == null) return null;
                    return new QuizQuestion
                    {
                        Kind = kind, Headword = e.Word, Answer = e.Word,
                        Prompt = $"Which word means: “{Blank(def, e.Word, out _)}”?",
                        Options = Shuffle(Distractors(e.Word, 3).Append(e.Word)),
                    };
                case QuizKind.Synonym:
                case QuizKind.Antonym:
                {
                    var pool = kind == QuizKind.Synonym
                        ? (e.Synonyms ?? new()).Concat(e.AllSenses().SelectMany(s => s.Synonyms ?? new()))
                        : (e.Antonyms ?? new()).Concat(e.AllSenses().SelectMany(s => s.Antonyms ?? new()));
                    var good = pool.Where(w => !w.Contains(' ') && _search.IsHeadword(w)).Distinct().ToList();
                    if (good.Count == 0) return null;
                    var answer = good[_rng.Next(good.Count)];
                    return new QuizQuestion
                    {
                        Kind = kind, Headword = e.Word, Answer = answer,
                        Prompt = kind == QuizKind.Synonym ? $"Choose a synonym of “{e.Word}”." : $"Choose an antonym (opposite) of “{e.Word}”.",
                        Options = Shuffle(Distractors(answer, 3).Append(answer)),
                    };
                }
                case QuizKind.FillInBlank:
                {
                    foreach (var ex in e.AllSenses().SelectMany(s => s.Examples ?? new()).Where(x => x.Reference == null))
                    {
                        var blanked = Blank(ex.Text, e.Word, out bool found);
                        if (!found) continue;
                        return new QuizQuestion
                        {
                            Kind = kind, Headword = e.Word, Answer = e.Word,
                            Prompt = $"Fill in the blank:\n{blanked}",
                            Options = Shuffle(Distractors(e.Word, 3).Append(e.Word)),
                        };
                    }
                    return null;
                }
                case QuizKind.Listening:
                    return new QuizQuestion
                    {
                        Kind = kind, Headword = e.Word, Answer = e.Word, SpeakText = e.Word,
                        Prompt = "Listen and choose the word you hear.",
                        Options = Shuffle(Distractors(e.Word, 3).Append(e.Word)),
                    };
                case QuizKind.Spelling:
                    return new QuizQuestion
                    {
                        Kind = kind, Headword = e.Word, Answer = e.Word, SpeakText = e.Word,
                        Prompt = def != null ? $"Listen and type the word.\nHint: {Blank(def, e.Word, out _)}" : "Listen and type the word.",
                    };
            }
            return null;
        }

        /// <summary>Builds up to <paramref name="count"/> questions, skipping words that cannot support the kind.</summary>
        public List<QuizQuestion> Build(QuizKind kind, IReadOnlyList<string> words, int count)
        {
            var list = new List<QuizQuestion>();
            foreach (var w in Shuffle(words))
            {
                var q = Create(kind, w);
                if (q != null) list.Add(q);
                if (list.Count >= count) break;
            }
            return list;
        }
    }
}
