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

    // Where the student's voice and tone choices are remembered
    private const string VoicePref = "tts_voice";
    private const string PitchPref = "tts_pitch";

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

    // Voice tones: label + SpeechOptions.Pitch
    private static readonly (string Label, float Pitch)[] Pitches =
    {
        ("🔉 Grave", 0.75f),
        ("🙂 Normal", 1.0f),
        ("🔊 Aguda", 1.3f),
    };

    private CancellationTokenSource? _cts;
    private CancellationTokenSource? _definitionCts;   // speech of the word card
    private VocabularyWord? _shownWord;                // the word the card is showing
    private Task? _localeTask;
    private List<Locale> _voices = new();   // Spanish voices found on this device
    private Locale? _selectedVoice;
    private int _currentIndex;              // sentence to read next (or to resume from)
    private int _speedIndex = 1;
    private int _pitchIndex = Math.Clamp(Preferences.Default.Get(PitchPref, 1), 0, Pitches.Length - 1);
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

    // ----- The word card (shown when the student taps a word) -----
    [ObservableProperty] private bool isDefinitionVisible;
    [ObservableProperty] private string definitionTerm = string.Empty;
    [ObservableProperty] private string definitionText = string.Empty;
    [ObservableProperty] private bool canListenDefinition;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasDefinitionExample))]
    private string definitionExample = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ListenButtonText))]
    private bool isSpeakingDefinition;

    public bool HasDefinitionExample => DefinitionExample.Length > 0;
    public string ListenButtonText => IsSpeakingDefinition ? "⏹ Detener" : "🔊 Escuchar";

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
        _ = EnsureVoicesAsync();   // wake the speech engine now, not on the first Play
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
    private void WordTapped(WordItem? word)
    {
        if (word is null) return;

        // Reading and defining at the same time is confusing: pause the voice first
        if (SpeechState == SpeechState.Playing)
            Pause();

        StopDefinitionSpeech();   // the student tapped another word while one was being read

        _shownWord = word.Definition;

        if (word.Definition is { } definition)
        {
            DefinitionTerm = definition.Term;
            DefinitionText = definition.Definition;
            DefinitionExample = definition.HasExample ? definition.ExampleLabel : string.Empty;
            CanListenDefinition = true;
        }
        else
        {
            DefinitionTerm = VocabularyIndex.Clean(word.Text);
            DefinitionText = "Aún no tenemos la definición de esta palabra. ¡Pronto la agregaremos!";
            DefinitionExample = string.Empty;
            CanListenDefinition = false;
        }

        IsDefinitionVisible = true;
    }

    // The card stays open while the meaning is read: this button listens or stops
    // (not an async command, so the "Detener" press is never blocked)
    [RelayCommand]
    private void ListenDefinition()
    {
        if (IsSpeakingDefinition)
            StopDefinitionSpeech();
        else
            _ = SpeakDefinitionAsync();
    }

    [RelayCommand]
    private void CloseDefinition()
    {
        StopDefinitionSpeech();
        IsDefinitionVisible = false;
    }

    private async Task SpeakDefinitionAsync()
    {
        var word = _shownWord;
        if (word is null) return;

        _definitionCts?.Cancel();
        var cts = new CancellationTokenSource();
        _definitionCts = cts;
        IsSpeakingDefinition = true;

        try
        {
            await EnsureVoicesAsync();
            await TextToSpeech.Default.SpeakAsync(
                $"{word.Term}. {word.Definition}", BuildSpeechOptions(), cts.Token);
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
            // Only the newest speech resets the button
            if (_definitionCts == cts)
            {
                _definitionCts = null;
                IsSpeakingDefinition = false;
            }
        }
    }

    private void StopDefinitionSpeech()
    {
        _definitionCts?.Cancel();
        _definitionCts = null;
        IsSpeakingDefinition = false;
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

    // Voice + speed + tone in one place, used by every spoken sentence
    private SpeechOptions BuildSpeechOptions() => new()
    {
        Locale = _selectedVoice,
        Rate = Speeds[_speedIndex].Rate,
        Pitch = Pitches[_pitchIndex].Pitch
    };

    private async Task PlayAsync()
    {
        if (Sentences.Count == 0) return;

        CloseDefinition();   // reading the story again: the word card goes away

        _cts?.Cancel();
        var cts = new CancellationTokenSource();
        _cts = cts;
        SpeechState = SpeechState.Playing;

        try
        {
            await EnsureVoicesAsync();

            while (_currentIndex < Sentences.Count)
            {
                HighlightSentence(_currentIndex);

                await TextToSpeech.Default.SpeakAsync(
                    Sentences[_currentIndex].Text, BuildSpeechOptions(), cts.Token);

                // Some platforms return instead of throwing when cancelled
                cts.Token.ThrowIfCancellationRequested();

                _currentIndex++;
            }

            // Reached the end: back to the start, ready to listen again
            StopSpeaking();
        }
        catch (OperationCanceledException)
        {
            // Paused, stopped or restarted with a new setting: the state is already set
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
        CloseDefinition();
    }

    private void HighlightSentence(int index)
    {
        for (var i = 0; i < Sentences.Count; i++)
            Sentences[i].IsCurrent = i == index;

        if (index >= 0)
            CurrentSentenceChanged?.Invoke(index);
    }

    // ----- Choose the voice and the tone -----
    [RelayCommand]
    private async Task ChooseVoiceAsync()
    {
        await EnsureVoicesAsync();

        const string changeVoice = "👤 Cambiar la voz";
        const string changeTone = "🎵 Cambiar el tono";

        var what = await Shell.Current.DisplayActionSheetAsync(
            "Voz de lectura", "Cancelar", null, changeVoice, changeTone);

        if (what == changeVoice)
            await PickVoiceAsync();
        else if (what == changeTone)
            await PickToneAsync();
    }

    private async Task PickVoiceAsync()
    {
        if (_voices.Count == 0)
        {
            await ShowSuccessAsync("Sin voces en español",
                "Tu dispositivo no tiene voces en español. Puedes agregarlas en la configuración de texto a voz del teléfono.");
            return;
        }

        if (_voices.Count == 1)
        {
            await ShowSuccessAsync("Solo hay una voz",
                $"Tu dispositivo solo tiene una voz en español ({VoiceName(_voices[0])}). Puedes agregar más en la configuración de texto a voz del teléfono.");
            return;
        }

        var labels = _voices.Select(v => (v == _selectedVoice ? "✓ " : string.Empty) + VoiceName(v)).ToArray();
        var picked = await Shell.Current.DisplayActionSheetAsync("Elige una voz", "Cancelar", null, labels);

        var index = Array.IndexOf(labels, picked);
        if (index < 0) return;

        _selectedVoice = _voices[index];
        Preferences.Default.Set(VoicePref, VoiceKey(_selectedVoice));

        await HearTheChangeAsync();
    }

    private async Task PickToneAsync()
    {
        var labels = Pitches.Select((p, i) => (i == _pitchIndex ? "✓ " : string.Empty) + p.Label).ToArray();
        var picked = await Shell.Current.DisplayActionSheetAsync("Elige un tono", "Cancelar", null, labels);

        var index = Array.IndexOf(labels, picked);
        if (index < 0) return;

        _pitchIndex = index;
        Preferences.Default.Set(PitchPref, index);

        await HearTheChangeAsync();
    }

    // While reading, restart the current sentence with the new voice; otherwise say a sample
    private async Task HearTheChangeAsync()
    {
        if (SpeechState == SpeechState.Playing)
        {
            _ = PlayAsync();
            return;
        }

        try
        {
            await TextToSpeech.Default.SpeakAsync("Hola, así suena mi voz.", BuildSpeechOptions());
        }
        catch
        {
            // No voice available: nothing to play
        }
    }

    private static string VoiceKey(Locale voice) => $"{voice.Language}|{voice.Country}|{voice.Id}";

    private static string VoiceName(Locale voice) =>
        !string.IsNullOrWhiteSpace(voice.Name) ? voice.Name : $"{voice.Language}-{voice.Country}";

    // Finds the Spanish voices once (and restores the one the student chose last time).
    // Asking for the voices also wakes up the speech engine, which is slow the first time.
    private Task EnsureVoicesAsync() => _localeTask ??= LoadVoicesAsync();

    private async Task LoadVoicesAsync()
    {
        try
        {
            var locales = await TextToSpeech.Default.GetLocalesAsync();

            _voices = locales
                .Where(l => l.Language.StartsWith("es", StringComparison.OrdinalIgnoreCase))
                .GroupBy(VoiceKey)
                .Select(g => g.First())
                .ToList();

            var saved = Preferences.Default.Get(VoicePref, string.Empty);
            _selectedVoice = _voices.FirstOrDefault(v => VoiceKey(v) == saved) ?? _voices.FirstOrDefault();
        }
        catch
        {
            // no voice list available: the default voice is used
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