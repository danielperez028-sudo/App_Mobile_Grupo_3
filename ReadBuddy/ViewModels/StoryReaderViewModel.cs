using System.Text.RegularExpressions;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Maui.Media;
using ReadBuddy.Models;
using ReadBuddy.Services;

namespace ReadBuddy.ViewModels;

public enum SpeechState { Stopped, Playing, Paused }

// One word of a sentence. Definition is null when the word isn't in the dictionary.
public class WordItem
{
    public WordItem(string text, VocabularyWord? definition)
    {
        Text = text;
        Definition = definition;
    }

    public string Text { get; }
    public VocabularyWord? Definition { get; }
    public bool HasDefinition => Definition is not null;
}

// One sentence of the story. IsCurrent highlights the one being read aloud.
public partial class SentenceItem : ObservableObject
{
    public SentenceItem(string text, bool startsParagraph,
        Dictionary<string, VocabularyWord> vocabulary)
    {
        Text = text;
        Words = text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)
                    .Select(w => new WordItem(w, VocabularyIndex.Find(vocabulary, w)))
                    .ToList();

        // A little extra space above the first sentence of each new paragraph
        BlockMargin = new Thickness(0, startsParagraph ? 14 : 0, 0, 0);
    }

    public string Text { get; }
    public List<WordItem> Words { get; }
    public Thickness BlockMargin { get; }

    [ObservableProperty] private bool isCurrent;
}

[QueryProperty(nameof(CurrentStory), Routes.StoryParam)]
public partial class StoryReaderViewModel : BaseViewModel
{
    private const double MinFontSize = 16;
    private const double MaxFontSize = 32;
    private const double FontStep = 2;

    // Splits after . ! ? … (and any closing quote or bracket that follows them)
    private static readonly Regex SentenceBreak =
        new(@"(?<=[.!?…][""”»)]*)\s+", RegexOptions.Compiled);

    // Read-aloud speeds: button label + SpeechOptions.Rate
    private static readonly (string Label, float Rate)[] Speeds =
    {
        ("🐢 Lenta", 0.7f),
        ("🙂 Normal", 1.0f),
        ("🐇 Rápida", 1.4f),
    };

    private CancellationTokenSource? _cts;
    private Locale? _spanishLocale;
    private Task? _localeTask;
    private int _currentIndex;      // sentence to read next (or to resume from)
    private int _speedIndex = 1;
    private Dictionary<string, VocabularyWord> _vocabulary = new();

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowQuestionsButton))]
    private Story? currentStory;
    [ObservableProperty] private List<SentenceItem> sentences = new();
    [ObservableProperty] private double fontSize = 20;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasQuestions))]

    [NotifyPropertyChangedFor(nameof(QuestionsButtonText))]
    private int questionCount;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PlayButtonText))]
    [NotifyPropertyChangedFor(nameof(CanStop))]
    private SpeechState speechState = SpeechState.Stopped;

    [ObservableProperty] private string speedLabel = Speeds[1].Label;

    public bool HasQuestions => QuestionCount > 0;
    // A scanned photo is a temporary story (Id = 0): it has no questions
    public bool ShowQuestionsButton => CurrentStory is { Id: > 0 };

    public string QuestionsButtonText => QuestionCount switch
    {
        0 => "Esta historia aún no tiene preguntas",
        1 => "Responder 1 pregunta 🏅",
        _ => $"Responder {QuestionCount} preguntas 🏅"
    };

    public string PlayButtonText => SpeechState switch
    {
        SpeechState.Playing => "⏸ Pausar",
        SpeechState.Paused => "▶ Continuar",
        _ => "▶ Escuchar"
    };

    public bool CanStop => SpeechState != SpeechState.Stopped;

    // The page listens to this to scroll to the sentence being read
    public event Action<int>? CurrentSentenceChanged;

    // Shell sets CurrentStory when the page opens
    partial void OnCurrentStoryChanged(Story? value)
    {
        StopSpeaking();
        _ = EnsureLocaleAsync();   // wake the speech engine now, not on the first Play
        _ = LoadStoryAsync(value);
    }

    private async Task LoadStoryAsync(Story? story)
    {
        // The dictionary is needed first: words are marked as defined while the story is split
        var words = await AppDataService.GetVocabularyWordsAsync();
        _vocabulary = VocabularyIndex.Build(words);

        Sentences = SplitIntoSentences(story?.Content, _vocabulary);

        QuestionCount = story is null
            ? 0
            : await AppDataService.CountQuestionsForStoryAsync(story.Id);
    }

    // Paragraphs come from line breaks; each paragraph is then split into sentences.
    // Works the same if the admin typed the whole story as one block.
    private static List<SentenceItem> SplitIntoSentences(
        string? content, Dictionary<string, VocabularyWord> vocabulary)
    {
        var items = new List<SentenceItem>();

        var paragraphs = (content ?? string.Empty).Split(
            new[] { '\r', '\n' },
            StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        foreach (var paragraph in paragraphs)
        {
            var first = true;
            foreach (var piece in SentenceBreak.Split(paragraph))
            {
                var text = piece.Trim();
                if (text.Length == 0) continue;

                items.Add(new SentenceItem(text, startsParagraph: first && items.Count > 0, vocabulary));
                first = false;
            }
        }

        return items;
    }

    // ----- Font size -----
    [RelayCommand]
    private void IncreaseFont() => FontSize = Math.Min(MaxFontSize, FontSize + FontStep);

    [RelayCommand]
    private void DecreaseFont() => FontSize = Math.Max(MinFontSize, FontSize - FontStep);

    // ----- Tap a word to see what it means -----
    [RelayCommand]
    private async Task WordTappedAsync(WordItem? word)
    {
        if (word is null) return;

        // Reading and defining at the same time is confusing: pause the voice first
        if (SpeechState == SpeechState.Playing)
            Pause();

        var definition = word.Definition;
        if (definition is null)
        {
            await ShowSuccessAsync("📖 Palabra nueva",
                $"Aún no tenemos la definición de “{VocabularyIndex.Clean(word.Text)}”. ¡Pronto la agregaremos!");
            return;
        }

        var message = definition.HasExample
            ? $"{definition.Definition}\n\n{definition.ExampleLabel}"
            : definition.Definition;

        var listen = await ConfirmAsync($"📖 {definition.Term}", message, "🔊 Escuchar", "Cerrar");
        if (listen)
            await SpeakDefinitionAsync(definition);
    }

    private async Task SpeakDefinitionAsync(VocabularyWord word)
    {
        try
        {
            await EnsureLocaleAsync();
            var options = new SpeechOptions
            {
                Locale = _spanishLocale,
                Rate = Speeds[_speedIndex].Rate
            };
            await TextToSpeech.Default.SpeakAsync($"{word.Term}. {word.Definition}", options);
        }
        catch
        {
            // No voice available: the definition is already on screen
        }
    }

    // ----- Read aloud -----
    // Not an async command on purpose: an async command stays "running" for the whole
    // reading, which would block the Pause button.
    [RelayCommand]
    private void TogglePlay()
    {
        if (SpeechState == SpeechState.Playing)
            Pause();
        else
            _ = PlayAsync();
    }

    [RelayCommand]
    private void Stop() => StopSpeaking();

    [RelayCommand]
    private void ChangeSpeed()
    {
        _speedIndex = (_speedIndex + 1) % Speeds.Length;
        SpeedLabel = Speeds[_speedIndex].Label;

        // While reading, hear the new speed right away: PlayAsync cancels the
        // sentence being spoken and re-reads it at the new rate
        if (SpeechState == SpeechState.Playing)
            _ = PlayAsync();
    }

    private async Task PlayAsync()
    {
        if (Sentences.Count == 0) return;

        _cts?.Cancel();
        var cts = new CancellationTokenSource();
        _cts = cts;
        SpeechState = SpeechState.Playing;

        try
        {
            await EnsureLocaleAsync();

            while (_currentIndex < Sentences.Count)
            {
                HighlightSentence(_currentIndex);

                var options = new SpeechOptions
                {
                    Locale = _spanishLocale,
                    Rate = Speeds[_speedIndex].Rate
                };

                await TextToSpeech.Default.SpeakAsync(
                    Sentences[_currentIndex].Text, options, cts.Token);

                // Some platforms return instead of throwing when cancelled
                cts.Token.ThrowIfCancellationRequested();

                _currentIndex++;
            }

            // Reached the end: back to the start, ready to listen again
            StopSpeaking();
        }
        catch (OperationCanceledException)
        {
            // Paused, stopped or restarted at a new speed: the state is already set
        }
        catch (Exception)
        {
            StopSpeaking();
            await ShowSuccessAsync("No se pudo leer en voz alta",
                "Tu dispositivo no tiene una voz disponible. Revisa la configuración de voz del teléfono.");
        }
    }

    private void Pause()
    {
        SpeechState = SpeechState.Paused;
        _cts?.Cancel();   // _currentIndex stays: resuming restarts this sentence
    }

    public void StopSpeaking()
    {
        _cts?.Cancel();
        _cts = null;
        _currentIndex = 0;
        HighlightSentence(-1);
        SpeechState = SpeechState.Stopped;
    }

    private void HighlightSentence(int index)
    {
        for (var i = 0; i < Sentences.Count; i++)
            Sentences[i].IsCurrent = i == index;

        if (index >= 0)
            CurrentSentenceChanged?.Invoke(index);
    }

    // Looks for a Spanish voice once; if the device has none, the default voice is used.
    // Asking for the voices also wakes up the speech engine, which is slow the first time.
    private Task EnsureLocaleAsync() => _localeTask ??= LoadLocaleAsync();

    private async Task LoadLocaleAsync()
    {
        try
        {
            var locales = await TextToSpeech.Default.GetLocalesAsync();
            _spanishLocale = locales.FirstOrDefault(l =>
                l.Language.StartsWith("es", StringComparison.OrdinalIgnoreCase));
        }
        catch
        {
            // no locale list available: keep the default voice
        }
    }

    // ----- Navigation -----
    [RelayCommand]
    private async Task GoToQuestionsAsync()
    {
        if (CurrentStory is null || !HasQuestions) return;

        StopSpeaking();
        await Shell.Current.GoToAsync(
            $"{Routes.StoryQuestions}?storyId={CurrentStory.Id}&storyTitle={Uri.EscapeDataString(CurrentStory.Title)}");
    }

    [RelayCommand]
    private Task BackAsync()
    {
        StopSpeaking();
        return Shell.Current.GoToAsync("..");
    }
}