using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Maui.Media;
using ReadBuddy.Models;
using ReadBuddy.Services;

namespace ReadBuddy.ViewModels;

public enum WordStatus { New, Reviewing, Mastered }

// One card of the student's dictionary: the word plus what this student knows about it
public partial class DictionaryEntry : ObservableObject
{
    public DictionaryEntry(VocabularyWord word, WordStatus status)
    {
        Word = word;
        Status = status;

        string text;
        string background;
        string foreground;

        switch (status)
        {
            case WordStatus.Mastered:
                text = "✅ La sabes"; background = "#E8F5E9"; foreground = "#2E7D32";
                break;
            case WordStatus.Reviewing:
                text = "🔁 Repasando"; background = "#FFF3E0"; foreground = "#E65100";
                break;
            default:
                text = "✨ Nueva"; background = "#E3F2FD"; foreground = "#1565C0";
                break;
        }

        BadgeText = text;
        BadgeBackground = Color.FromArgb(background);
        BadgeTextColor = Color.FromArgb(foreground);
    }

    public VocabularyWord Word { get; }
    public WordStatus Status { get; }

    public string Term => Word.Term;
    public string Definition => Word.Definition;
    public string Example => Word.Example;
    public bool HasExample => Word.HasExample;

    public string BadgeText { get; }
    public Color BadgeBackground { get; }
    public Color BadgeTextColor { get; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SpeakButtonText))]
    private bool isSpeaking;

    public string SpeakButtonText => IsSpeaking ? "⏹" : "🔊";
}

public partial class DictionaryViewModel : BaseViewModel
{
    private List<DictionaryEntry> _all = new();
    private int _refreshVersion;
    private CancellationTokenSource? _speechCts;
    private DictionaryEntry? _speakingEntry;

    [ObservableProperty] private List<DictionaryEntry> entries = new();
    [ObservableProperty] private string searchText = string.Empty;
    [ObservableProperty] private string selectedFilter = "all";   // all, new, reviewing, mastered
    [ObservableProperty] private string summaryText = string.Empty;
    [ObservableProperty] private string emptyMessage = string.Empty;

    partial void OnSearchTextChanged(string value) => ApplyFilter();
    partial void OnSelectedFilterChanged(string value) => ApplyFilter();

    // Called from the page's OnAppearing, so statuses are up to date after practicing the cards
    public async Task RefreshAsync()
    {
        var version = ++_refreshVersion;

        var words = await AppDataService.GetVocabularyWordsAsync();

        var student = SessionService.CurrentStudent;
        var mastery = student is null
            ? new List<WordMastery>()
            : await AppDataService.GetMasteryAsync(student.Id);

        if (version != _refreshVersion) return;   // a newer refresh started while this one was loading

        var known = mastery.Where(m => m.IsKnown).Select(m => m.VocabularyWordId).ToHashSet();
        var seen = mastery.Select(m => m.VocabularyWordId).ToHashSet();

        // Alphabetical, like a real dictionary
        _all = words
            .OrderBy(w => w.Term, StringComparer.CurrentCultureIgnoreCase)
            .Select(w => new DictionaryEntry(w,
                known.Contains(w.Id) ? WordStatus.Mastered
                : seen.Contains(w.Id) ? WordStatus.Reviewing
                : WordStatus.New))
            .ToList();

        ApplyFilter();
    }

    private void ApplyFilter()
    {
        IEnumerable<DictionaryEntry> query = _all;

        query = SelectedFilter switch
        {
            "new" => query.Where(e => e.Status == WordStatus.New),
            "reviewing" => query.Where(e => e.Status == WordStatus.Reviewing),
            "mastered" => query.Where(e => e.Status == WordStatus.Mastered),
            _ => query
        };

        // Accents and capitals are ignored: "arbol" finds "Árbol"
        var text = VocabularyIndex.Normalize(SearchText ?? string.Empty);
        if (text.Length > 0)
            query = query.Where(e => VocabularyIndex.Normalize(e.Term).Contains(text));

        Entries = query.ToList();

        var mastered = _all.Count(e => e.Status == WordStatus.Mastered);
        SummaryText = _all.Count == 0
            ? string.Empty
            : $"{(_all.Count == 1 ? "1 palabra" : $"{_all.Count} palabras")} · {mastered} dominadas";

        EmptyMessage = _all.Count == 0
            ? "Todavía no hay palabras en el diccionario."
            : "No encontramos palabras con ese filtro o búsqueda.";
    }

    [RelayCommand]
    private void SetFilter(string filter) => SelectedFilter = filter;

    [RelayCommand]
    private Task PracticeAsync() => Shell.Current.GoToAsync(Routes.Flashcards);

    [RelayCommand]
    private Task BackAsync()
    {
        StopSpeaking();
        return Shell.Current.GoToAsync("..");
    }
    // ----- Hear a word -----
    // Not an async command, so pressing ⏹ is never blocked by the speech that is running
    [RelayCommand]
    private void Speak(DictionaryEntry? entry)
    {
        if (entry is null) return;

        if (entry.IsSpeaking)
        {
            StopSpeaking();
            return;
        }

        StopSpeaking();   // only one word speaks at a time
        _ = SpeakEntryAsync(entry);
    }

    private async Task SpeakEntryAsync(DictionaryEntry entry)
    {
        var cts = new CancellationTokenSource();
        _speechCts = cts;
        _speakingEntry = entry;
        entry.IsSpeaking = true;

        try
        {
            var options = await SpeechService.GetOptionsAsync();
            await TextToSpeech.Default.SpeakAsync(
                $"{entry.Term}. {entry.Definition}", options, cts.Token);
        }
        catch (OperationCanceledException)
        {
            // Stopped by the student
        }
        catch
        {
            // No voice available: the meaning is already on screen
        }
        finally
        {
            entry.IsSpeaking = false;

            if (_speechCts == cts)
            {
                _speechCts = null;
                _speakingEntry = null;
            }
        }
    }

    public void StopSpeaking()
    {
        _speechCts?.Cancel();
        _speechCts = null;

        if (_speakingEntry is not null)
            _speakingEntry.IsSpeaking = false;

        _speakingEntry = null;
    }
}