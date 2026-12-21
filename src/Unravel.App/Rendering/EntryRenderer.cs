using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using Unravel.Core;
using Unravel.Core.Data;
using Unravel.Core.Search;
using Unravel.Core.Speech;

namespace Unravel.App.Rendering;

public sealed class EntryRenderOptions
{
    public double FontSize { get; init; } = 23;
    public double LineSpacing { get; init; } = 1.5;
    public double ReadingWidth { get; init; }
}

/// <summary>A collapsible section of a rendered entry (used by the quick section navigation).</summary>
public sealed class DocSection
{
    public string Name { get; init; } = "";
    public Paragraph Header { get; init; } = null!;
    public List<Block> Body { get; } = new();
    public bool Collapsed { get; set; }
    public Run? Toggle { get; set; }
}

public sealed class RenderedEntry
{
    public List<Hyperlink> MoreLinks { get; } = new();
    public FlowDocument Document { get; init; } = null!;
    public List<DocSection> Sections { get; } = new();
    public EntryData? Entry { get; init; }
}

/// <summary>
/// Turns an entry into a FlowDocument: clear numbered senses, separated examples, grammar labels,
/// collapsible sections and clickable words (any word that has its own entry).
/// </summary>
public sealed class EntryRenderer
{
    private readonly SearchEngine? _search;
    private readonly EntryRenderOptions _o;

    public event Action<string>? WordClicked;
    public event Action<string, Accent>? SpeakRequested;
    public event Action<string>? ToggleSection;

    public EntryRenderer(SearchEngine? search, EntryRenderOptions options)
    {
        _search = search;
        _o = options;
    }

    private double F => _o.FontSize;

    private static Brush R(string key) => (Brush)Application.Current.Resources[key];

    private FlowDocument NewDocument()
    {
        var d = new FlowDocument
        {
            FontFamily = (FontFamily)Application.Current.Resources["ReadingFont"],
            FontSize = F,
            LineHeight = F * _o.LineSpacing,
            PagePadding = new Thickness(Math.Round(F * 1.2), Math.Round(F * 0.7), Math.Round(F * 1.2), Math.Round(F * 1.4)),
            TextAlignment = TextAlignment.Left,
            IsHyphenationEnabled = false,
            IsOptimalParagraphEnabled = false,
            ColumnWidth = double.PositiveInfinity,
            Background = Brushes.Transparent,
        };
        d.SetResourceReference(FlowDocument.ForegroundProperty, "ReadingForeground");
        if (_o.ReadingWidth > 0) d.MaxPageWidth = _o.ReadingWidth;
        return d;
    }

    // ------------------------------------------------------------------ links

    private Hyperlink Link(string text, string target, string styleKey = "WordLink")
    {
        var h = new Hyperlink(new Run(text)) { Tag = target, Focusable = true };
        h.SetResourceReference(FrameworkContentElement.StyleProperty, styleKey);
        h.Click += (_, _) => WordClicked?.Invoke(target);
        h.ToolTip = "";
        h.ToolTipOpening += (s, e) =>
        {
            var hl = (Hyperlink)s;
            if (hl.ToolTip is string t && t.Length > 0) return;
            hl.ToolTip = QuickDefinition(target) ?? "Open “" + target + "”";
        };
        AutomationProperties(h, $"Look up {target}");
        return h;
    }

    private static readonly System.Text.RegularExpressions.Regex RefNoise = new(
        @"\s*(→\s*(OCLC|ISBN|DOI|LCCN|ISSN)[^,;]*|\[(\.\.\.|…)\]|\(\s*(\.\.\.|…)\s*\))", System.Text.RegularExpressions.RegexOptions.Compiled);

    /// <summary>Shortens a quotation reference: drops "[…]", "→OCLC" and similar, and long tails.</summary>
    internal static string TidyReference(string reference)
    {
        var t = RefNoise.Replace(reference, "");
        t = System.Text.RegularExpressions.Regex.Replace(t, @"\s*,(\s*,)+", ",");
        t = System.Text.RegularExpressions.Regex.Replace(t, @"\s{2,}", " ").Trim().TrimEnd(':', ',', ';', ' ');
        if (t.Length > 90)
        {
            var cut = t.LastIndexOf(',', 88);
            t = (cut > 30 ? t[..cut] : t[..88]).TrimEnd(',', ' ') + "…";
        }
        return t;
    }

    private static void AutomationProperties(DependencyObject o, string name) =>
        System.Windows.Automation.AutomationProperties.SetName(o, name);

    private string? QuickDefinition(string word)
    {
        if (_search == null) return null;
        var hit = _search.Resolve(word);
        if (hit == null) return null;
        var e = _search.Database.GetEntry(hit.Id);
        var d = e?.FirstDefinition();
        if (d == null) return null;
        var pos = e!.Pos.FirstOrDefault()?.PartOfSpeech;
        return $"{e.Word} ({pos}): {d}";
    }

    /// <summary>Adds text with every known word made clickable; the headword can be emphasised.</summary>
    private void AddLinkedText(InlineCollection target, string text, string? emphasise = null, string? self = null)
    {
        int pos = 0;
        var selfKey = self == null ? null : TextNormalizer.Key(self);
        var emphKey = emphasise == null ? null : TextNormalizer.Key(emphasise);
        foreach (var (start, len, word) in TextNormalizer.Tokens(text))
        {
            if (start > pos) target.Add(new Run(text[pos..start]));
            var key = TextNormalizer.Key(word);
            bool emph = emphKey != null && (key == emphKey || (key.StartsWith(emphKey, StringComparison.Ordinal) && key.Length - emphKey.Length <= 3 && emphKey.Length >= 3));
            Inline inline;
            if (!emph && key != selfKey && word.Length >= 2 && _search != null && _search.IsKnown(word))
                inline = Link(word, word);
            else
                inline = new Run(word);
            if (emph) inline.FontWeight = FontWeights.Bold;
            target.Add(inline);
            pos = start + len;
        }
        if (pos < text.Length) target.Add(new Run(text[pos..]));
    }

    /// <summary>Speaker icon after a pronunciation or example: a real hyperlink, so it can be reached with Tab and pressed with Enter.</summary>
    private Hyperlink Speaker(string text, Accent accent, string label)
    {
        var icon = new Run("  ") { FontFamily = (FontFamily)Application.Current.Resources["IconFont"], FontSize = F * 0.8 };
        var h = new Hyperlink(icon) { Focusable = true, ToolTip = label };
        h.SetResourceReference(FrameworkContentElement.StyleProperty, "IconLink");
        h.Click += (_, _) => SpeakRequested?.Invoke(text, accent);
        AutomationProperties(h, label);
        return h;
    }

    // ------------------------------------------------------------------ entry

    public RenderedEntry Render(EntryData e, string? arrivedFrom = null, string? arrivedLabel = null, string? userNote = null,
                                Accent exampleAccent = Accent.UK, string? banner = null, IReadOnlyList<FormRef>? alsoForms = null)
    {
        var doc = NewDocument();
        var result = new RenderedEntry { Document = doc, Entry = e };

        if (banner != null)
        {
            var b = new Paragraph(new Run(banner)) { FontFamily = (FontFamily)Application.Current.Resources["UiFont"], FontSize = F * 0.72, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, F * 0.3) };
            b.SetResourceReference(TextElement.ForegroundProperty, "MutedBrush");
            doc.Blocks.Add(b);
        }
        if (arrivedFrom != null && arrivedLabel != null)
        {
            var p = new Paragraph { FontSize = F * 0.85, Margin = new Thickness(0, 0, 0, F * 0.5), Padding = new Thickness(F * 0.5, F * 0.25, F * 0.5, F * 0.25) };
            p.SetResourceReference(TextElement.BackgroundProperty, "NoteBrush");
            p.Inlines.Add(new Run(arrivedFrom) { FontWeight = FontWeights.Bold });
            p.Inlines.Add(new Run($" is the {arrivedLabel}."));
            doc.Blocks.Add(p);
        }

        if (alsoForms is { Count: > 0 })
        {
            var p = new Paragraph { FontSize = F * 0.85, Margin = new Thickness(0, 0, 0, F * 0.5), Padding = new Thickness(F * 0.5, F * 0.25, F * 0.5, F * 0.25) };
            p.SetResourceReference(TextElement.BackgroundProperty, "NoteBrush");
            p.Inlines.Add(new Run("Also: ") { FontWeight = FontWeights.Bold });
            bool first = true;
            foreach (var f in alsoForms.GroupBy(x => x.EntryId).Select(g => g.First()).Take(4))
            {
                if (!first) p.Inlines.Add(new Run(";  "));
                first = false;
                var idx = f.Label.LastIndexOf(" of ", StringComparison.Ordinal);
                var kind = idx > 0 ? f.Label[..idx] : f.Label;
                p.Inlines.Add(new Run($"{f.Form} is the {kind} of "));
                p.Inlines.Add(Link(f.Headword, "#" + f.EntryId.ToString(CultureInfo.InvariantCulture), "ListLink"));
            }
            p.Inlines.Add(new Run("."));
            doc.Blocks.Add(p);
        }

        // Headword line
        var head = new Paragraph { Margin = new Thickness(0, 0, 0, F * 0.2), LineHeight = F * 1.9 };
        var hw = new Run(e.Word) { FontSize = Math.Round(F * 1.65), FontWeight = FontWeights.Bold };
        hw.SetResourceReference(TextElement.ForegroundProperty, "HeadwordBrush");
        head.Inlines.Add(hw);
        if (e.KindLabel.Length > 0)
        {
            var k = new Run("   " + e.KindLabel) { FontStyle = FontStyles.Italic, FontSize = F * 0.9 };
            k.SetResourceReference(TextElement.ForegroundProperty, "MutedBrush");
            head.Inlines.Add(k);
        }
        doc.Blocks.Add(head);

        // Pronunciation line
        var pron = new Paragraph { Margin = new Thickness(0, 0, 0, F * 0.6), FontSize = F * 0.95 };
        bool any = false;
        void AddIpa(string label, List<string>? list, Accent accent)
        {
            if (list == null || list.Count == 0) return;
            if (any) pron.Inlines.Add(new Run("     "));
            var l = new Run(label + " ") { FontFamily = (FontFamily)Application.Current.Resources["UiFont"], FontWeight = FontWeights.SemiBold, FontSize = F * 0.72 };
            l.SetResourceReference(TextElement.ForegroundProperty, "MutedBrush");
            pron.Inlines.Add(l);
            pron.Inlines.Add(new Run(string.Join("  ", list)) { FontFamily = new FontFamily("Segoe UI, Lucida Sans Unicode, Arial Unicode MS") });
            pron.Inlines.Add(Speaker(e.Word, accent, accent == Accent.UK ? "Play British pronunciation (synthesized)" : "Play American pronunciation (synthesized)"));
            any = true;
        }
        AddIpa("UK", e.Pron?.Uk, Accent.UK);
        AddIpa("US", e.Pron?.Us, Accent.US);
        if (!any && e.Pron?.Other is { Count: > 0 } other)
        {
            var l = new Run("IPA ") { FontFamily = (FontFamily)Application.Current.Resources["UiFont"], FontWeight = FontWeights.SemiBold, FontSize = F * 0.72 };
            l.SetResourceReference(TextElement.ForegroundProperty, "MutedBrush");
            pron.Inlines.Add(l);
            pron.Inlines.Add(new Run(string.Join("  ", other)) { FontFamily = new FontFamily("Segoe UI, Lucida Sans Unicode") });
            any = true;
        }
        if (!string.IsNullOrEmpty(e.Syllables) && e.Syllables != e.Word)
        {
            if (any) pron.Inlines.Add(new Run("     "));
            var l = new Run("Syllables ") { FontFamily = (FontFamily)Application.Current.Resources["UiFont"], FontWeight = FontWeights.SemiBold, FontSize = F * 0.72 };
            l.SetResourceReference(TextElement.ForegroundProperty, "MutedBrush");
            pron.Inlines.Add(l);
            pron.Inlines.Add(new Run(e.Syllables));
            any = true;
        }
        if (any) doc.Blocks.Add(pron);
        if (e.AlternativeSpellings is { Count: > 0 } alts)
        {
            var p = new Paragraph { FontSize = F * 0.85, Margin = new Thickness(0, 0, 0, F * 0.5) };
            var l = new Run("Also spelled: ") { FontStyle = FontStyles.Italic };
            l.SetResourceReference(TextElement.ForegroundProperty, "MutedBrush");
            p.Inlines.Add(l);
            AddList(p.Inlines, alts);
            doc.Blocks.Add(p);
        }

        // Definitions, grouped by part of speech
        var defSection = Section(doc, result, "Definitions", "DEFINITIONS");
        int blockNo = 0;
        var posCounts = e.Pos.GroupBy(b => b.PartOfSpeech).ToDictionary(g => g.Key, g => g.Count());
        var posSeen = new Dictionary<string, int>();
        foreach (var block in e.Pos)
        {
            blockNo++;
            posSeen[block.PartOfSpeech] = posSeen.GetValueOrDefault(block.PartOfSpeech) + 1;
            var ph = new Paragraph { Margin = new Thickness(0, F * (blockNo == 1 ? 0.3 : 1.0), 0, F * 0.35), BorderThickness = new Thickness(0, 0, 0, 1.5), Padding = new Thickness(0, 0, 0, F * 0.15) };
            ph.SetResourceReference(Block.BorderBrushProperty, "RuleBrush");
            var posRun = new Run(block.PartOfSpeech.ToUpper(CultureInfo.InvariantCulture)) { FontWeight = FontWeights.Bold, FontSize = F * 0.88, FontFamily = (FontFamily)Application.Current.Resources["UiFont"] };
            posRun.SetResourceReference(TextElement.ForegroundProperty, "HeadwordBrush");
            ph.Inlines.Add(posRun);
            if (posCounts[block.PartOfSpeech] > 1)
            {
                var n = new Run($" ({posSeen[block.PartOfSpeech]})") { FontSize = F * 0.75 };
                n.SetResourceReference(TextElement.ForegroundProperty, "MutedBrush");
                ph.Inlines.Add(n);
            }
            if (block.Grammar is { Count: > 0 } gram)
            {
                var g = new Run("   [" + string.Join(", ", gram.Select(Pretty)) + "]") { FontSize = F * 0.78, FontStyle = FontStyles.Italic };
                g.SetResourceReference(TextElement.ForegroundProperty, "MutedBrush");
                ph.Inlines.Add(g);
            }
            if (block.Irregular)
            {
                var g = new Run("   irregular") { FontSize = F * 0.78, FontWeight = FontWeights.SemiBold };
                g.SetResourceReference(TextElement.ForegroundProperty, "MutedBrush");
                ph.Inlines.Add(g);
            }
            defSection.Body.Add(ph);
            if (block.Forms is { Count: > 0 } forms)
            {
                var fp = new Paragraph { FontSize = F * 0.82, Margin = new Thickness(0, 0, 0, F * 0.4) };
                bool first = true;
                foreach (var grp in forms.Where(f => f.Count == 2).GroupBy(f => f[0]))
                {
                    if (!first) fp.Inlines.Add(new Run("   ·   "));
                    first = false;
                    var l = new Run(grp.Key + ": ") { FontStyle = FontStyles.Italic };
                    l.SetResourceReference(TextElement.ForegroundProperty, "MutedBrush");
                    fp.Inlines.Add(l);
                    fp.Inlines.Add(new Run(string.Join(", ", grp.Select(f => f[1]).Distinct())) { FontWeight = FontWeights.SemiBold });
                }
                fp.Tag = "grammar";
                defSection.Body.Add(fp);
            }
            var st = new SenseState();
            const int cap = 12;
            if (block.Senses.Count <= cap + 3)
                RenderSenses(defSection.Body, block.Senses, e.Word, exampleAccent, st);
            else
            {
                RenderSenses(defSection.Body, block.Senses.Take(cap), e.Word, exampleAccent, st);
                var rest = block.Senses.Skip(cap).ToList();
                var more = new Paragraph { Margin = new Thickness(F * 1.6, F * 0.4, 0, F * 0.4), FontFamily = (FontFamily)Application.Current.Resources["UiFont"], FontSize = F * 0.85 };
                var link = new Hyperlink(new Run($"Show {rest.Count} more meanings ({block.PartOfSpeech}) \u25BE")) { Focusable = true };
                link.SetResourceReference(FrameworkContentElement.StyleProperty, "ListLink");
                var section = defSection;
                var word = e.Word;
                link.Click += (_, _) =>
                {
                    var blocks = new List<Block>();
                    RenderSenses(blocks, rest, word, exampleAccent, st);
                    Block after = more;
                    foreach (var b in blocks) { doc.Blocks.InsertAfter(after, b); after = b; }
                    var idx = section.Body.IndexOf(more);
                    section.Body.InsertRange(idx + 1, blocks);
                    section.Body.Remove(more);
                    doc.Blocks.Remove(more);
                };
                more.Inlines.Add(link);
                defSection.Body.Add(more);
                result.MoreLinks.Add(link);
            }
        }
        Commit(doc, defSection);

        // Word-level lists
        AddListSection(doc, result, "Synonyms", "SYNONYMS", e.Synonyms);
        AddListSection(doc, result, "Antonyms", "ANTONYMS", e.Antonyms);
        AddListSection(doc, result, "Idioms", "IDIOMS AND EXPRESSIONS", e.Idioms);
        AddListSection(doc, result, "Phrasal verbs", "PHRASAL VERBS", e.PhrasalVerbs);
        AddListSection(doc, result, "Phrases", "PHRASES AND COMPOUNDS", e.Phrases);
        AddListSection(doc, result, "Word family", "WORD FAMILY", e.WordFamily);
        AddListSection(doc, result, "Related", "RELATED WORDS", e.Related);

        if (e.Etymology is { Count: > 0 } ety)
        {
            var s = Section(doc, result, "Etymology", "ETYMOLOGY");
            int i = 0;
            foreach (var t in ety)
            {
                i++;
                var p = new Paragraph { FontSize = F * 0.88, Margin = new Thickness(0, F * 0.2, 0, F * 0.3) };
                if (ety.Count > 1) p.Inlines.Add(new Run($"{i}. ") { FontWeight = FontWeights.Bold });
                AddLinkedText(p.Inlines, t, null, e.Word);
                s.Body.Add(p);
            }
            Commit(doc, s);
        }

        if (!string.IsNullOrWhiteSpace(userNote))
        {
            var s = Section(doc, result, "My note", "MY NOTE");
            var p = new Paragraph(new Run(userNote)) { Padding = new Thickness(F * 0.6), Margin = new Thickness(0, F * 0.3, 0, 0) };
            p.SetResourceReference(TextElement.BackgroundProperty, "NoteBrush");
            s.Body.Add(p);
            Commit(doc, s);
        }

        // Attribution
        var src = new Paragraph { FontSize = Math.Max(13, F * 0.62), Margin = new Thickness(0, F * 1.4, 0, 0), FontFamily = (FontFamily)Application.Current.Resources["UiFont"] };
        src.SetResourceReference(TextElement.ForegroundProperty, "MutedBrush");
        var names = new List<string>();
        if (e.Sources?.Contains("W") == true) names.Add("Wiktionary contributors (CC BY-SA 4.0)");
        if (e.Sources?.Contains("O") == true) names.Add("Open English WordNet (CC BY 4.0)");
        src.Inlines.Add(new Run("Source: " + (names.Count > 0 ? string.Join("; ", names) : "Unravel dictionary database") + ". Pronunciation audio is synthesized offline."));
        doc.Blocks.Add(src);
        return result;
    }

    private static string Pretty(string tag) => tag.Replace('-', ' ');

    private sealed class SenseState
    {
        public int N;
        public string? CurrentParent;
        public char Sub = 'a';
        public string? LastTopDefinition;
    }

    private void RenderSenses(List<Block> body, IEnumerable<Sense> senses, string headword, Accent exampleAccent, SenseState st)
    {
        foreach (var s in senses)
        {
            if (s.Parent != null && s.Parent != st.CurrentParent)
            {
                st.CurrentParent = s.Parent;
                st.Sub = 'a';
                if (s.Parent != st.LastTopDefinition)
                {
                    st.N++;
                    var pp = new Paragraph { Margin = new Thickness(F * 1.6, F * 0.45, 0, F * 0.15), TextIndent = -F * 1.6 };
                    pp.Inlines.Add(new Run($"{st.N}.  ") { FontWeight = FontWeights.Bold, FontFamily = (FontFamily)Application.Current.Resources["UiFont"] });
                    AddLinkedText(pp.Inlines, s.Parent, null, headword);
                    body.Add(pp);
                    st.LastTopDefinition = s.Parent;
                }
            }
            else if (s.Parent == null)
            {
                st.CurrentParent = null;
                st.N++;
                st.LastTopDefinition = s.Definition;
            }
            bool isSub = s.Parent != null;
            double indent = isSub ? F * 3.0 : F * 1.6;
            var p = new Paragraph { Margin = new Thickness(indent, F * (isSub ? 0.2 : 0.45), 0, F * 0.15), TextIndent = -F * 1.4 };
            var num = isSub ? $"{st.Sub++})  " : $"{st.N}.  ";
            p.Inlines.Add(new Run(num) { FontWeight = FontWeights.Bold, FontFamily = (FontFamily)Application.Current.Resources["UiFont"] });
            var labels = new List<string>();
            var codes = new List<string>();
            if (s.Tags != null)
                foreach (var t in s.Tags)
                {
                    var code = t switch { "countable" => "C", "uncountable" => "U", "transitive" => "T", "intransitive" => "I", _ => null };
                    if (code != null) codes.Add(code);
                    else if (t != "usually") labels.Add(Pretty(t));
                }
            if (s.Topics != null) labels.AddRange(s.Topics.Take(2).Select(Pretty));
            if (codes.Count > 0)
            {
                var c = new Run("[" + string.Join(", ", codes) + "] ") { FontSize = F * 0.8, FontFamily = (FontFamily)Application.Current.Resources["UiFont"] };
                c.SetResourceReference(TextElement.ForegroundProperty, "MutedBrush");
                c.ToolTip = "C = countable, U = uncountable, T = transitive, I = intransitive";
                p.Inlines.Add(c);
            }
            if (labels.Count > 0)
            {
                var t = new Run("(" + string.Join(", ", labels.Distinct()) + ") ") { FontStyle = FontStyles.Italic, FontSize = F * 0.85 };
                t.SetResourceReference(TextElement.ForegroundProperty, "MutedBrush");
                p.Inlines.Add(t);
            }
            AddLinkedText(p.Inlines, s.Definition, null, headword);
            body.Add(p);

            if (s.Examples != null)
            {
                foreach (var ex in s.Examples)
                {
                    var ep = new Paragraph
                    {
                        Margin = new Thickness(indent + F * 0.2, F * 0.15, 0, F * 0.15),
                        Padding = new Thickness(F * 0.6, F * 0.05, 0, F * 0.05),
                        BorderThickness = new Thickness(3, 0, 0, 0),
                        FontStyle = FontStyles.Italic,
                        FontSize = Math.Round(F * 0.92),
                    };
                    ep.SetResourceReference(Block.BorderBrushProperty, "ExampleBarBrush");
                    ep.SetResourceReference(TextElement.ForegroundProperty, "ExampleBrush");
                    AddLinkedText(ep.Inlines, ex.Text, headword, headword);
                    ep.Inlines.Add(Speaker(ex.Text, exampleAccent, "Read this example aloud (synthesized)"));
                    if (!string.IsNullOrEmpty(ex.Reference))
                    {
                        var r = new Run(" — " + TidyReference(ex.Reference)) { FontStyle = FontStyles.Normal, FontSize = Math.Max(13, F * 0.62), FontFamily = (FontFamily)Application.Current.Resources["UiFont"] };
                        r.SetResourceReference(TextElement.ForegroundProperty, "MutedBrush");
                        ep.Inlines.Add(r);
                    }
                    body.Add(ep);
                }
            }
            if (s.Synonyms is { Count: > 0 } || s.Antonyms is { Count: > 0 })
            {
                var sp = new Paragraph { Margin = new Thickness(indent, F * 0.1, 0, F * 0.2), FontSize = F * 0.82 };
                if (s.Synonyms is { Count: > 0 } syn)
                {
                    var l = new Run("Synonyms: ") { FontWeight = FontWeights.SemiBold };
                    l.SetResourceReference(TextElement.ForegroundProperty, "MutedBrush");
                    sp.Inlines.Add(l);
                    AddList(sp.Inlines, syn);
                }
                if (s.Antonyms is { Count: > 0 } ant)
                {
                    if (s.Synonyms is { Count: > 0 }) sp.Inlines.Add(new Run("    "));
                    var l = new Run("Antonyms: ") { FontWeight = FontWeights.SemiBold };
                    l.SetResourceReference(TextElement.ForegroundProperty, "MutedBrush");
                    sp.Inlines.Add(l);
                    AddList(sp.Inlines, ant);
                }
                body.Add(sp);
            }
        }
    }

    private void AddList(InlineCollection inlines, IEnumerable<string> items)
    {
        bool first = true;
        foreach (var it in items)
        {
            if (!first) inlines.Add(new Run(",  "));
            first = false;
            if (_search != null && _search.IsKnown(it)) inlines.Add(Link(it, it, "ListLink"));
            else inlines.Add(new Run(it));
        }
    }

    private DocSection Section(FlowDocument doc, RenderedEntry r, string name, string title)
    {
        var header = new Paragraph
        {
            Margin = new Thickness(0, F * 1.0, 0, F * 0.3),
            Padding = new Thickness(F * 0.5, F * 0.2, F * 0.5, F * 0.2),
            FontFamily = (FontFamily)Application.Current.Resources["UiFont"],
            FontSize = Math.Round(F * 0.92),
            FontWeight = FontWeights.Bold,
            Tag = name,
        };
        header.SetResourceReference(TextElement.BackgroundProperty, "SectionBrush");
        header.SetResourceReference(TextElement.ForegroundProperty, "BandTextBrush");
        var toggle = new Run("  ") { FontFamily = (FontFamily)Application.Current.Resources["IconFont"], FontSize = F * 0.7 };
        var sec = new DocSection { Name = name, Header = header, Toggle = toggle };
        // keyboard access: the arrow is a hyperlink (Tab to it, Enter toggles the section)
        var toggleLink = new Hyperlink(toggle) { Focusable = true };
        toggleLink.SetResourceReference(FrameworkContentElement.StyleProperty, "IconLink");
        toggleLink.SetResourceReference(TextElement.ForegroundProperty, "BandTextBrush");
        toggleLink.Click += (_, _) => ToggleSection?.Invoke(name);
        AutomationProperties(toggleLink, "Collapse or expand " + title.ToLowerInvariant());
        header.Inlines.Add(toggleLink);
        header.Inlines.Add(new Run(title));
        header.Cursor = System.Windows.Input.Cursors.Hand;
        header.MouseLeftButtonDown += (_, e) =>
        {
            if (ReferenceEquals(e.OriginalSource, toggle) || ReferenceEquals(e.OriginalSource, toggleLink)) return; // the arrow's own Click handles it
            e.Handled = true;
            ToggleSection?.Invoke(name);
        };
        System.Windows.Automation.AutomationProperties.SetName(header, title + " section, click to collapse or expand");
        doc.Blocks.Add(header);
        r.Sections.Add(sec);
        return sec;
    }

    private static void Commit(FlowDocument doc, DocSection s)
    {
        foreach (var b in s.Body) doc.Blocks.Add(b);
    }

    private void AddListSection(FlowDocument doc, RenderedEntry r, string name, string title, List<string>? items)
    {
        if (items == null || items.Count == 0) return;
        var s = Section(doc, r, name, title);
        var p = new Paragraph { Margin = new Thickness(F * 0.5, F * 0.2, 0, F * 0.2), LineHeight = F * _o.LineSpacing * 1.05 };
        AddList(p.Inlines, items);
        s.Body.Add(p);
        Commit(doc, s);
    }

    /// <summary>Collapses or expands a section in place.</summary>
    public static void SetCollapsed(FlowDocument doc, DocSection s, bool collapsed)
    {
        if (s.Collapsed == collapsed) return;
        if (collapsed)
        {
            foreach (var b in s.Body) if (b.Parent == doc) doc.Blocks.Remove(b);
        }
        else
        {
            Block after = s.Header;
            foreach (var b in s.Body)
            {
                doc.Blocks.InsertAfter(after, b);
                after = b;
            }
        }
        s.Collapsed = collapsed;
        if (s.Toggle != null) s.Toggle.Text = collapsed ? "  " : "  ";
    }

    // ------------------------------------------------------------------ other pages

    public FlowDocument Message(string title, string body, IEnumerable<(string Label, string Target)>? links = null, string? linksTitle = null)
    {
        var doc = NewDocument();
        var h = new Paragraph(new Run(title)) { FontSize = Math.Round(F * 1.25), FontWeight = FontWeights.Bold, Margin = new Thickness(0, 0, 0, F * 0.5) };
        h.SetResourceReference(TextElement.ForegroundProperty, "HeadwordBrush");
        doc.Blocks.Add(h);
        foreach (var para in body.Split('\n'))
            doc.Blocks.Add(new Paragraph(new Run(para)) { Margin = new Thickness(0, 0, 0, F * 0.4) });
        if (links != null)
        {
            var list = links.ToList();
            if (list.Count > 0)
            {
                if (linksTitle != null)
                {
                    var lt = new Paragraph(new Run(linksTitle)) { FontWeight = FontWeights.Bold, Margin = new Thickness(0, F * 0.6, 0, F * 0.2) };
                    doc.Blocks.Add(lt);
                }
                foreach (var (label, target) in list)
                {
                    var p = new Paragraph { Margin = new Thickness(F * 0.6, F * 0.1, 0, F * 0.1) };
                    p.Inlines.Add(Link(label, target, "ListLink"));
                    doc.Blocks.Add(p);
                }
            }
        }
        return doc;
    }

    public FlowDocument Results(SearchResults r)
    {
        var doc = NewDocument();
        var h = new Paragraph(new Run($"Results for “{r.Query}”")) { FontSize = Math.Round(F * 1.2), FontWeight = FontWeights.Bold, Margin = new Thickness(0, 0, 0, F * 0.4) };
        h.SetResourceReference(TextElement.ForegroundProperty, "HeadwordBrush");
        doc.Blocks.Add(h);
        if (r.IsEmpty)
        {
            doc.Blocks.Add(new Paragraph(new Run($"No entry was found for “{r.Query}”. Check the spelling, try a shorter form of the word, or search for a phrase.")));
            return doc;
        }
        void Group(string title, IEnumerable<SearchHit> hits)
        {
            var list = hits.ToList();
            if (list.Count == 0) return;
            var t = new Paragraph(new Run(title)) { FontFamily = (FontFamily)Application.Current.Resources["UiFont"], FontWeight = FontWeights.Bold, FontSize = F * 0.85, Margin = new Thickness(0, F * 0.7, 0, F * 0.2), Padding = new Thickness(F * 0.4, F * 0.1, F * 0.4, F * 0.1) };
            t.SetResourceReference(TextElement.BackgroundProperty, "SectionBrush");
            doc.Blocks.Add(t);
            foreach (var hit in list)
            {
                var p = new Paragraph { Margin = new Thickness(F * 0.6, F * 0.05, 0, F * 0.05) };
                p.Inlines.Add(Link(hit.Headword, "#" + hit.Id.ToString(CultureInfo.InvariantCulture), "ListLink"));
                if (hit.Note.Length > 0 && hit.Kind != MatchKind.Fuzzy)
                {
                    var n = new Run("   " + hit.Note) { FontStyle = FontStyles.Italic, FontSize = F * 0.8 };
                    n.SetResourceReference(TextElement.ForegroundProperty, "MutedBrush");
                    p.Inlines.Add(n);
                }
                doc.Blocks.Add(p);
            }
        }
        if (r.Best == null && r.Suggestions.Count > 0)
            doc.Blocks.Add(new Paragraph(new Run($"“{r.Query}” is not in the dictionary. Did you mean one of these?")) { Margin = new Thickness(0, 0, 0, F * 0.2) });
        Group("Did you mean", r.Hits.Where(x => x.Kind == MatchKind.Fuzzy));
        Group("Entries", r.Hits.Where(x => x.Kind is MatchKind.Exact or MatchKind.Inflection or MatchKind.Variant));
        Group("Idioms, phrasal verbs and phrases", r.Hits.Where(x => x.Kind == MatchKind.Phrase));
        Group("Words beginning with “" + r.Query + "”", r.Hits.Where(x => x.Kind == MatchKind.Prefix));
        Group("Found in definitions", r.Hits.Where(x => x.Kind == MatchKind.Definition));
        Group("Found in example sentences", r.Hits.Where(x => x.Kind == MatchKind.Example));
        return doc;
    }

    public FlowDocument WordList(string title, string intro, IReadOnlyList<string> words, string empty)
    {
        var doc = NewDocument();
        var h = new Paragraph(new Run(title)) { FontSize = Math.Round(F * 1.25), FontWeight = FontWeights.Bold, Margin = new Thickness(0, 0, 0, F * 0.4) };
        h.SetResourceReference(TextElement.ForegroundProperty, "HeadwordBrush");
        doc.Blocks.Add(h);
        if (intro.Length > 0) doc.Blocks.Add(new Paragraph(new Run(intro)) { FontSize = F * 0.85 });
        if (words.Count == 0) { doc.Blocks.Add(new Paragraph(new Run(empty)) { FontStyle = FontStyles.Italic }); return doc; }
        foreach (var w in words)
        {
            var p = new Paragraph { Margin = new Thickness(F * 0.5, F * 0.08, 0, F * 0.08) };
            p.Inlines.Add(Link(w, w, "ListLink"));
            var d = _search == null ? null : QuickDefinition(w);
            if (d != null)
            {
                var idx = d.IndexOf(':');
                var r = new Run("  —  " + (idx > 0 ? d[(idx + 1)..].Trim() : d)) { FontSize = F * 0.82 };
                r.SetResourceReference(TextElement.ForegroundProperty, "MutedBrush");
                p.Inlines.Add(r);
            }
            doc.Blocks.Add(p);
        }
        return doc;
    }
}
