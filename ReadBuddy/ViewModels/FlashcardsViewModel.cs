using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ReadBuddy.Models;
using ReadBuddy.Services;

namespace ReadBuddy.ViewModels;

public enum FlashcardsState { Loading, Empty, Studying, Finished }

public partial class FlashcardsViewModel : BaseViewModel
{
    private readonly Queue<VocabularyWord> _deck = new();
    private readonly HashSet<int> _knownIds = new();   // words the student knows
    private readonly HashSet<int> _seenIds = new();    // words the student has answered before
    private int _totalWords;
    private int _reviews;                              // cards answered in this session
    private bool _loaded;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsStudying))]
    [NotifyPropertyChangedFor(nameof(IsEmpty))]
    [NotifyPropertyChangedFor(nameof(IsFinished))]
    private FlashcardsState state = FlashcardsState.Loading;

    [ObservableProperty] private VocabularyWord? currentWord;

    [ObservableProperty] private bool isFlipped;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowFront))]
    private bool showBack;
    [ObservableProperty] private string cardBadge = string.Empty;
    [ObservableProperty] private string progressText = string.Empty;
    [ObservableProperty] private double progressValue;
    [ObservableProperty] private string summaryText = string.Empty;

    public bool IsStudying => State == FlashcardsState.Studying;
    public bool IsEmpty => State == FlashcardsState.Empty;
    public bool IsFinished => State == FlashcardsState.Finished;
    public bool ShowFront => !ShowBack;

    // Called from the page's OnAppearing
    public async Task LoadAsync()
    {
        if (_loaded) return;
        _loaded = true;

        var words = await AppDataService.GetVocabularyWordsAsync();

        var student = SessionService.CurrentStudent;
        var mastery = student is null
            ? new List<WordMastery>()
            : await AppDataService.GetMasteryAsync(student.Id);

        foreach (var m in mastery)
        {
            _seenIds.Add(m.VocabularyWordId);
            if (m.IsKnown) _knownIds.Add(m.VocabularyWordId);
        }

        _totalWords = words.Count;
        if (_totalWords == 0)
        {
            State = FlashcardsState.Empty;
            return;
        }

        // Words not mastered yet come first (shuffled); words already known go last
        foreach (var word in words
                     .OrderBy(w => _knownIds.Contains(w.Id))
                     .ThenBy(_ => Random.Shared.Next()))
        {
            _deck.Enqueue(word);
        }

        ShowNext();
    }

    private void ShowNext()
    {
        ShowBack = false;   // no animation when a new card is dealt
        IsFlipped = false;

        if (_deck.Count == 0)
        {
            Finish();
            return;
        }

        CurrentWord = _deck.Dequeue();
        CardBadge = _knownIds.Contains(CurrentWord.Id) ? "✅ La sabías"
                  : _seenIds.Contains(CurrentWord.Id) ? "🔁 Repasando"
                  : "✨ Nueva";

        ProgressText = $"{_knownIds.Count} de {_totalWords} palabras dominadas";
        ProgressValue = (double)_knownIds.Count / _totalWords;

        State = FlashcardsState.Studying;
    }

    private void Finish()
    {
        CurrentWord = null;
        SummaryText = $"¡Dominas las {_totalWords} palabras! Respondiste {_reviews} tarjeta(s) en esta sesión.";
        State = FlashcardsState.Finished;
    }

    [RelayCommand]
    private void Flip() => IsFlipped = !IsFlipped;

    [RelayCommand]
    private Task KnowItAsync() => AnswerAsync(known: true);

    [RelayCommand]
    private Task ReviewAsync() => AnswerAsync(known: false);

    private async Task AnswerAsync(bool known)
    {
        var word = CurrentWord;
        if (word is null || !IsFlipped) return;   // the student must see the answer first

        _reviews++;
        _seenIds.Add(word.Id);

        if (known)
        {
            _knownIds.Add(word.Id);
        }
        else
        {
            _knownIds.Remove(word.Id);
            _deck.Enqueue(word);   // it comes back at the end of the pile
        }

        var student = SessionService.CurrentStudent;
        if (student is not null)
            await AppDataService.SaveMasteryAsync(student.Id, word.Id, known);

        ShowNext();
    }

    [RelayCommand]
    private async Task RestartAsync()
    {
        _deck.Clear();
        _knownIds.Clear();
        _seenIds.Clear();
        _reviews = 0;
        _loaded = false;
        State = FlashcardsState.Loading;

        await LoadAsync();
    }

    [RelayCommand]
    private Task BackAsync() => Shell.Current.GoToAsync("..");
}