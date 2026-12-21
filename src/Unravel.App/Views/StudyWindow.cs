using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Win32;
using Unravel.App.Services;
using Unravel.Core.Learning;
using Unravel.Core.Speech;
using Unravel.Core.UserData;

namespace Unravel.App.Views;

/// <summary>Vocabulary lists, flashcards with spaced repetition, quizzes and progress — all offline.</summary>
public sealed class StudyWindow : GlossyWindow
{
    private readonly MainWindow _main;
    private readonly TabControl _tabs = new() { FontSize = 16 };
    private readonly ListBox _lists = new() { MinWidth = 200, FontSize = 17 };
    private readonly ListBox _words = new() { FontSize = 17 };
    private readonly ComboBox _cardSource = new() { MinWidth = 240, Margin = new Thickness(0, 4, 8, 4) };
    private readonly ComboBox _quizSource = new() { MinWidth = 240, Margin = new Thickness(0, 4, 8, 4) };
    private readonly ComboBox _quizKind = new() { MinWidth = 240, Margin = new Thickness(0, 4, 8, 4) };
    private readonly StackPanel _cardArea = new();
    private readonly StackPanel _quizArea = new();
    private readonly StackPanel _progressArea = new();
    private List<string> _cardQueue = new();
    private List<QuizQuestion> _quiz = new();
    private int _quizIndex, _quizScore;

    public TabControl Tabs => _tabs;

    public StudyWindow(MainWindow main, int tab)
    {
        _main = main;
        Title = "Learning — lists, flashcards and quizzes";
        Width = 900;
        Height = 760;
        MinWidth = 620;
        MinHeight = 520;
        ResizeMode = ResizeMode.CanResize;
        ShowInTaskbar = true;
        _tabs.Items.Add(new TabItem { Header = "Vocabulary lists", Content = ListsTab() });
        _tabs.Items.Add(new TabItem { Header = "Flashcards", Content = CardsTab() });
        _tabs.Items.Add(new TabItem { Header = "Quizzes and practice", Content = QuizTab() });
        _tabs.Items.Add(new TabItem { Header = "Progress", Content = new ScrollViewer { Content = _progressArea, VerticalScrollBarVisibility = ScrollBarVisibility.Auto } });
        _tabs.SelectionChanged += (_, e) => { if (e.Source == _tabs) { RefreshSources(); if (_tabs.SelectedIndex == 3) ShowProgress(); } };
        Content = _tabs;
        _tabs.SelectedIndex = tab;
        RefreshLists();
        RefreshSources();
        ShowProgress();
    }

    // ------------------------------------------------------------ word pools
    private List<(string Key, string Label)> Sources()
    {
        var u = AppServices.User;
        var list = new List<(string, string)>
        {
            ("fav", $"Favorites ({u.Favorites().Count})"),
            ("recent", $"Recently viewed ({u.RecentWords(200).Count})"),
        };
        foreach (var l in u.Lists()) list.Add(("list:" + l.Id, $"List: {l.Name} ({l.Count})"));
        list.Add(("common", "Common English words (random)"));
        return list;
    }

    private void RefreshSources()
    {
        foreach (var cb in new[] { _cardSource, _quizSource })
        {
            var keep = (cb.SelectedItem as ComboBoxItem)?.Tag as string;
            cb.Items.Clear();
            foreach (var (k, l) in Sources()) cb.Items.Add(new ComboBoxItem { Content = l, Tag = k });
            var idx = Sources().FindIndex(s => s.Key == keep);
            cb.SelectedIndex = idx >= 0 ? idx : 0;
        }
    }

    /// <summary>Note shown above flashcards or quiz questions when common words were added to the chosen ones.</summary>
    private string? _poolNote;

    private List<string> Pool(ComboBox cb, int minimum = 8)
    {
        _poolNote = null;
        var u = AppServices.User;
        var key = (cb.SelectedItem as ComboBoxItem)?.Tag as string ?? "fav";
        List<string> words = key switch
        {
            "fav" => u.Favorites(),
            "recent" => u.RecentWords(200),
            _ when key.StartsWith("list:") && long.TryParse(key[5..], out var id) => u.ListItems(id),
            _ => new List<string>(),
        };
        if (words.Count < minimum && AppServices.Dictionary != null)
        {
            int own = words.Count;
            var rng = new Random();
            for (int i = 0; i < 60 && words.Count < Math.Max(minimum, 20); i++)
            {
                var r = AppServices.Dictionary.Random(rng, 3.6, 5.6);
                if (r != null && !words.Contains(r.Headword)) words.Add(r.Headword);
            }
            int added = words.Count - own;
            if (added > 0)
                _poolNote = own == 0
                    ? $"Your chosen words are empty, so {added} common words were used instead."
                    : $"Only {own} of your words were available, so {added} common words were added.";
        }
        return words;
    }

    // ------------------------------------------------------------ lists tab
    private UIElement ListsTab()
    {
        var g = new Grid { Margin = new Thickness(8) };
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(2, GridUnitType.Star) });
        g.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        System.Windows.Automation.AutomationProperties.SetName(_lists, "Vocabulary lists");
        System.Windows.Automation.AutomationProperties.SetName(_words, "Words in the selected list");
        _lists.DisplayMemberPath = "Label";
        _lists.SelectionChanged += (_, _) => RefreshWords();
        _words.MouseDoubleClick += (_, _) => { if (_words.SelectedItem is string w) { _ = _main.NavigateAsync(w); _main.Activate(); } };
        _lists.Margin = new Thickness(0, 0, 8, 0);
        g.Children.Add(_lists);
        Grid.SetColumn(_words, 1);
        g.Children.Add(_words);
        var buttons = new WrapPanel { Margin = new Thickness(0, 8, 0, 0) };
        buttons.Children.Add(Ui.Button("New list", (_, _) =>
        {
            var n = InputWindow.Ask(this, "New list", "Name of the new list:", "");
            if (!string.IsNullOrWhiteSpace(n)) { AppServices.User.CreateList(n); RefreshLists(); }
        }));
        buttons.Children.Add(Ui.Button("Rename", (_, _) =>
        {
            if (SelectedList is not VocabList l) return;
            var n = InputWindow.Ask(this, "Rename list", "New name:", l.Name);
            if (!string.IsNullOrWhiteSpace(n)) { AppServices.User.RenameList(l.Id, n); RefreshLists(); }
        }));
        buttons.Children.Add(Ui.Button("Delete list", (_, _) =>
        {
            if (SelectedList is not VocabList l) return;
            if (MessageWindow.Confirm(this, "Delete list", $"Delete the list “{l.Name}”? The words stay in the dictionary.")) { AppServices.User.DeleteList(l.Id); RefreshLists(); }
        }));
        buttons.Children.Add(Ui.Button("Add word…", (_, _) =>
        {
            if (SelectedList is not VocabList l) return;
            var w = InputWindow.Ask(this, "Add word", $"Word to add to “{l.Name}”:", _main.CurrentEntry?.Word ?? "");
            if (string.IsNullOrWhiteSpace(w)) return;
            var hit = AppServices.Search?.Resolve(w);
            AppServices.User.AddToList(l.Id, hit?.Headword ?? w);
            RefreshLists();
        }));
        buttons.Children.Add(Ui.Button("Remove word", (_, _) =>
        {
            if (SelectedList is VocabList l && _words.SelectedItem is string w) { AppServices.User.RemoveFromList(l.Id, w); RefreshLists(); }
        }));
        buttons.Children.Add(Ui.Button("Open word", (_, _) => { if (_words.SelectedItem is string w) { _ = _main.NavigateAsync(w); _main.Activate(); } }));
        buttons.Children.Add(Ui.Button("Export CSV…", (_, _) =>
        {
            var d = new SaveFileDialog { Filter = "CSV (*.csv)|*.csv", FileName = "Unravel vocabulary.csv" };
            if (d.ShowDialog(this) == true) AppServices.User.ExportCsv(d.FileName);
        }));
        buttons.Children.Add(Ui.Button("Import CSV…", (_, _) =>
        {
            var d = new OpenFileDialog { Filter = "CSV (*.csv)|*.csv|All files|*.*" };
            if (d.ShowDialog(this) == true) { try { AppServices.User.ImportCsv(d.FileName); } catch (Exception ex) { MessageWindow.Show(this, "Import failed", ex.Message); } RefreshLists(); }
        }));
        Grid.SetRow(buttons, 1);
        Grid.SetColumnSpan(buttons, 2);
        g.Children.Add(buttons);
        return g;
    }

    private sealed record ListRow(VocabList? List, string Label, string Key);

    private VocabList? SelectedList => (_lists.SelectedItem as ListRow)?.List;

    private void RefreshLists()
    {
        var keepKey = (_lists.SelectedItem as ListRow)?.Key;
        var rows = new List<ListRow> { new(null, $"★ Favorites ({AppServices.User.Favorites().Count})", "fav") };
        rows.AddRange(AppServices.User.Lists().Select(l => new ListRow(l, $"{l.Name} ({l.Count})", "list:" + l.Id)));
        _lists.ItemsSource = rows;
        _lists.SelectedIndex = Math.Max(0, rows.FindIndex(r => r.Key == keepKey));
        RefreshWords();
        RefreshSources();
    }

    private void RefreshWords()
    {
        if (_lists.SelectedItem is not ListRow r) { _words.ItemsSource = null; return; }
        _words.ItemsSource = r.List == null ? AppServices.User.Favorites() : AppServices.User.ListItems(r.List.Id);
    }

    // ------------------------------------------------------------ flashcards
    private UIElement CardsTab()
    {
        var root = new DockPanel { Margin = new Thickness(8) };
        var top = new WrapPanel();
        top.Children.Add(new TextBlock { Text = "Study words from: ", VerticalAlignment = VerticalAlignment.Center });
        System.Windows.Automation.AutomationProperties.SetName(_cardSource, "Flashcard words");
        top.Children.Add(_cardSource);
        top.Children.Add(Ui.Button("Start", (_, _) => StartCards()));
        DockPanel.SetDock(top, Dock.Top);
        root.Children.Add(top);
        root.Children.Add(new ScrollViewer { Content = _cardArea, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
        _cardArea.Children.Add(Ui.Text("Flashcards use spaced repetition: words you know come back after longer and longer intervals; words you miss come back soon. Choose the words and press Start.", 16));
        return root;
    }

    public void StartCards()
    {
        // Flashcards keep a review history per word, so common words are only used when the chosen words are empty.
        _cardQueue = AppServices.User.DueWords(Pool(_cardSource, minimum: 1), DateTime.UtcNow, 20);
        NextCard();
    }

    private void NextCard()
    {
        _cardArea.Children.Clear();
        if (_cardQueue.Count == 0)
        {
            _cardArea.Children.Add(Ui.Text("No cards are due right now. Well done! Come back later, or choose other words.", 20, bold: true));
            ShowProgress();
            return;
        }
        var word = _cardQueue[0];
        var hit = AppServices.Search?.Resolve(word);
        var entry = hit == null ? null : AppServices.Dictionary?.GetEntry(hit.Id);
        if (_poolNote != null) _cardArea.Children.Add(Ui.Text(_poolNote, 14));
        _cardArea.Children.Add(Ui.Text($"{_cardQueue.Count} card(s) left", 14));
        var front = new TextBlock { Text = word, FontSize = 44, FontWeight = FontWeights.Bold, TextAlignment = TextAlignment.Center, Margin = new Thickness(0, 20, 0, 10), FontFamily = (FontFamily)FindResource("ReadingFont"), TextWrapping = TextWrapping.Wrap };
        front.SetResourceReference(TextBlock.ForegroundProperty, "HeadwordBrush");
        _cardArea.Children.Add(front);
        var speak = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Center };
        speak.Children.Add(Ui.Button("UK", async (_, _) => await _main.SpeakAsync(word, Accent.UK)));
        speak.Children.Add(Ui.Button("US", async (_, _) => await _main.SpeakAsync(word, Accent.US)));
        _cardArea.Children.Add(speak);
        var back = new StackPanel { Visibility = Visibility.Collapsed, Margin = new Thickness(0, 12, 0, 0) };
        if (entry != null)
        {
            int n = 0;
            foreach (var b in entry.Pos)
                foreach (var s in b.Senses.Take(2))
                {
                    if (++n > 4) break;
                    back.Children.Add(new TextBlock { Text = $"{n}. ({b.PartOfSpeech}) {s.Definition}", FontSize = 20, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 4, 0, 4), FontFamily = (FontFamily)FindResource("ReadingFont") });
                }
        }
        else back.Children.Add(Ui.Text("This word is not in the installed dictionary.", 18));
        var grades = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 14, 0, 0) };
        void Grade(string label, ReviewGrade g) => grades.Children.Add(Ui.Button(label, (_, _) =>
        {
            var card = AppServices.User.GetCard(word) ?? SpacedRepetition.NewCard(word, DateTime.UtcNow);
            card = SpacedRepetition.Review(card, g, DateTime.UtcNow);
            AppServices.User.SaveCard(card);
            _cardQueue.RemoveAt(0);
            if (g == ReviewGrade.Again) _cardQueue.Add(word);
            NextCard();
        }));
        Grade("Again", ReviewGrade.Again);
        Grade("Hard", ReviewGrade.Hard);
        Grade("Good", ReviewGrade.Good);
        Grade("Easy", ReviewGrade.Easy);
        back.Children.Add(grades);
        var show = Ui.Button("Show meaning", (_, _) => { });
        show.HorizontalAlignment = HorizontalAlignment.Center;
        show.Click += (_, _) => { back.Visibility = Visibility.Visible; show.Visibility = Visibility.Collapsed; };
        _cardArea.Children.Add(show);
        _cardArea.Children.Add(back);
    }

    // ------------------------------------------------------------ quizzes
    private static readonly (QuizKind Kind, string Label)[] Kinds =
    {
        (QuizKind.Meaning, "Meaning matching — choose the word for a definition"),
        (QuizKind.Synonym, "Synonym quiz"),
        (QuizKind.Antonym, "Antonym quiz"),
        (QuizKind.FillInBlank, "Fill in the blank (example sentences)"),
        (QuizKind.Listening, "Listening practice — choose the word you hear"),
        (QuizKind.Spelling, "Spelling practice — type the word you hear"),
    };

    private UIElement QuizTab()
    {
        var root = new DockPanel { Margin = new Thickness(8) };
        var top = new StackPanel();
        var r1 = new WrapPanel();
        r1.Children.Add(new TextBlock { Text = "Exercise: ", VerticalAlignment = VerticalAlignment.Center, MinWidth = 90 });
        foreach (var (k, l) in Kinds) _quizKind.Items.Add(new ComboBoxItem { Content = l, Tag = k });
        _quizKind.SelectedIndex = 0;
        System.Windows.Automation.AutomationProperties.SetName(_quizKind, "Exercise type");
        r1.Children.Add(_quizKind);
        var r2 = new WrapPanel();
        r2.Children.Add(new TextBlock { Text = "Words: ", VerticalAlignment = VerticalAlignment.Center, MinWidth = 90 });
        System.Windows.Automation.AutomationProperties.SetName(_quizSource, "Quiz words");
        r2.Children.Add(_quizSource);
        r2.Children.Add(Ui.Button("Start", (_, _) => StartQuiz()));
        top.Children.Add(r1);
        top.Children.Add(r2);
        DockPanel.SetDock(top, Dock.Top);
        root.Children.Add(top);
        root.Children.Add(new ScrollViewer { Content = _quizArea, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
        _quizArea.Children.Add(Ui.Text("Questions are built from real dictionary entries. A word is skipped when the dictionary has no suitable data (for example, no antonym).", 16));
        return root;
    }

    public QuizKind SelectedQuizKind
    {
        get => (QuizKind)((ComboBoxItem)_quizKind.SelectedItem).Tag;
        set => _quizKind.SelectedIndex = Array.FindIndex(Kinds, k => k.Kind == value);
    }

    public int QuizQuestionCount => _quiz.Count;
    public QuizQuestion? CurrentQuestion => _quizIndex < _quiz.Count ? _quiz[_quizIndex] : null;

    public void StartQuiz()
    {
        if (AppServices.Search == null) return;
        var kind = SelectedQuizKind;
        var pool = Pool(_quizSource, kind is QuizKind.Synonym or QuizKind.Antonym ? 40 : 10);
        _quiz = new QuizGenerator(AppServices.Search).Build(kind, pool, 10);
        _quizIndex = 0;
        _quizScore = 0;
        ShowQuestion();
    }

    private void ShowQuestion()
    {
        _quizArea.Children.Clear();
        if (_quiz.Count == 0) { _quizArea.Children.Add(Ui.Text("Not enough data for this exercise with these words. Try another exercise or more words.", 18)); return; }
        if (_quizIndex >= _quiz.Count)
        {
            _quizArea.Children.Add(Ui.Text($"Finished: {_quizScore} of {_quiz.Count} correct.", 24, bold: true));
            _quizArea.Children.Add(Ui.Buttons(Ui.Button("Try again", (_, _) => StartQuiz())));
            ShowProgress();
            return;
        }
        var q = _quiz[_quizIndex];
        if (_poolNote != null && _quizIndex == 0) _quizArea.Children.Add(Ui.Text(_poolNote, 14));
        _quizArea.Children.Add(Ui.Text($"Question {_quizIndex + 1} of {_quiz.Count}   ·   Score {_quizScore}", 14));
        _quizArea.Children.Add(new TextBlock { Text = q.Prompt, FontSize = 22, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 8, 0, 8), FontFamily = (FontFamily)FindResource("ReadingFont") });
        if (q.SpeakText != null)
        {
            var sp = new WrapPanel();
            sp.Children.Add(Ui.Button("Play UK", async (_, _) => await _main.SpeakAsync(q.SpeakText, Accent.UK)));
            sp.Children.Add(Ui.Button("Play US", async (_, _) => await _main.SpeakAsync(q.SpeakText, Accent.US)));
            _quizArea.Children.Add(sp);
            _ = _main.SpeakAsync(q.SpeakText, Accent.UK, quiet: true);
        }
        var feedback = Ui.Text("", 18, bold: true);
        void Answer(string response)
        {
            bool ok = q.Check(response);
            if (ok) _quizScore++;
            AppServices.User.RecordAnswer(q.Kind.ToString(), q.Headword, ok);
            feedback.Text = ok ? "Correct!" : $"Not quite. The answer is “{q.Answer}”.";
            feedback.Foreground = ok ? Brushes.SeaGreen : Brushes.IndianRed;
            var next = Ui.Button(_quizIndex + 1 < _quiz.Count ? "Next question" : "See result", (_, _) => { _quizIndex++; ShowQuestion(); }, isDefault: true);
            _quizArea.Children.Add(Ui.Buttons(Ui.Button("Open entry", (_, _) => { _ = _main.NavigateAsync(q.Headword); }), next));
            foreach (var c in _quizArea.Children.OfType<WrapPanel>().SelectMany(w => w.Children.OfType<Button>()).Where(b => b.Tag as string == "option")) c.IsEnabled = false;
        }
        if (q.IsMultipleChoice)
        {
            var opts = new WrapPanel();
            foreach (var o in q.Options)
            {
                var b = Ui.Button(o, (_, _) => Answer(o));
                b.Tag = "option";
                b.FontSize = 19;
                opts.Children.Add(b);
            }
            _quizArea.Children.Add(opts);
        }
        else
        {
            var box = new TextBox { FontSize = 22, MinWidth = 320, Margin = new Thickness(0, 6, 8, 6), Padding = new Thickness(6) };
            System.Windows.Automation.AutomationProperties.SetName(box, "Your answer");
            var row = new WrapPanel();
            row.Children.Add(box);
            var check = Ui.Button("Check", (_, _) => Answer(box.Text), isDefault: true);
            check.Tag = "option";
            row.Children.Add(check);
            _quizArea.Children.Add(row);
            box.Focus();
        }
        _quizArea.Children.Add(feedback);
    }

    // ------------------------------------------------------------ progress
    private void ShowProgress()
    {
        _progressArea.Children.Clear();
        var u = AppServices.User;
        var (learned, due, total) = u.SrsSummary(DateTime.UtcNow);
        _progressArea.Children.Add(Ui.Text("Your learning progress", 22, bold: true));
        _progressArea.Children.Add(Ui.Text($"Flashcards studied: {total}    ·    Well learned (interval of 3 weeks or more): {learned}    ·    Due now: {due}", 17));
        _progressArea.Children.Add(Ui.Text($"Favorites: {u.Favorites().Count}    ·    Lists: {u.Lists().Count}    ·    Notes: {u.Notes().Count}    ·    Words viewed: {u.RecentWords(100000).Count}", 17));
        _progressArea.Children.Add(Ui.Text("Quiz results", 19, bold: true));
        var stats = u.QuizStats();
        if (stats.Count == 0) _progressArea.Children.Add(Ui.Text("No quizzes taken yet.", 16));
        foreach (var s in stats)
        {
            double pct = s.Total == 0 ? 0 : 100.0 * s.Correct / s.Total;
            var row = new Grid { Margin = new Thickness(0, 4, 0, 4) };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(220) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.Children.Add(new TextBlock { Text = $"{s.Kind}: {s.Correct}/{s.Total}", FontSize = 16 });
            var bar = new ProgressBar { Value = pct, Maximum = 100, Height = 18 };
            Grid.SetColumn(bar, 1);
            row.Children.Add(bar);
            _progressArea.Children.Add(row);
        }
    }
}
