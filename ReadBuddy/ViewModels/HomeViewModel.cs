using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Plugin.Maui.OCR;
using ReadBuddy.Models;
using ReadBuddy.Services;

namespace ReadBuddy.ViewModels;

public partial class HomeViewModel : BaseViewModel
{
    private const string TakePhoto = "📷 Tomar una foto";
    private const string PickPhoto = "🖼️ Elegir una foto";

    private Story? _continueStory;   // the story the "Sigue leyendo" card opens

    [ObservableProperty] private string greetingText = "¡Hola, Lector! 👋";
    [ObservableProperty] private string starsText = "⭐ 0";

    [ObservableProperty] private string continueHeader = "SIGUE LEYENDO";
    [ObservableProperty] private string continueTitle = "Cargando...";
    [ObservableProperty] private double continueProgress;
    [ObservableProperty] private string continueDetail = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ScanSubtitle))]
    private bool isScanning;

    public string ScanSubtitle => IsScanning ? "Leyendo tu foto..." : "Toma una Foto y Escucha";

    // Called from the page's OnAppearing, so it is up to date after every quiz
    public async Task RefreshAsync()
    {
        var student = SessionService.CurrentStudent;
        GreetingText = $"¡Hola, {FirstName(student?.Name)}! 👋";

        var results = student is null
            ? new List<QuizResult>()
            : await AppDataService.GetQuizResultsAsync(student.Id);

        StarsText = $"⭐ {QuizStats.BestPerStory(results).Sum(r => r.CorrectFirstTry)}";

        // Only active stories that have questions can be completed
        var stories = await AppDataService.GetStoriesAsync(onlyActive: true);
        var withQuestions = (await AppDataService.GetStoryIdsWithQuestionsAsync()).ToHashSet();
        var playable = stories.Where(s => withQuestions.Contains(s.Id)).ToList();

        var completedIds = results.Select(r => r.StoryId).ToHashSet();
        var done = playable.Count(s => completedIds.Contains(s.Id));
        _continueStory = playable.FirstOrDefault(s => !completedIds.Contains(s.Id));

        if (playable.Count == 0)
        {
            ContinueHeader = "HISTORIAS";
            ContinueTitle = "Aún no hay lecturas";
            ContinueProgress = 0;
            ContinueDetail = "Pronto habrá historias nuevas para ti";
        }
        else if (_continueStory is null)
        {
            ContinueHeader = "¡LO LOGRASTE! 🎉";
            ContinueTitle = "Completaste todas las historias";
            ContinueProgress = 1;
            ContinueDetail = $"{done} de {playable.Count} historias completadas";
        }
        else
        {
            ContinueHeader = "SIGUE LEYENDO";
            ContinueTitle = _continueStory.Title;
            ContinueProgress = (double)done / playable.Count;
            ContinueDetail = $"{done} de {playable.Count} historias completadas";
        }
    }

    private static string FirstName(string? fullName)
    {
        var first = (fullName ?? string.Empty)
            .Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .FirstOrDefault();

        return string.IsNullOrEmpty(first) ? "Lector" : first;
    }

    [RelayCommand]
    private void OpenMenu() => Shell.Current.FlyoutIsPresented = true;

    [RelayCommand]
    private Task OpenStoriesAsync() => Shell.Current.GoToAsync(Routes.StudentStories);

    [RelayCommand]
    private Task OpenVocabularyAsync() => Shell.Current.GoToAsync(Routes.StudentVocabulary);

    [RelayCommand]
    private Task OpenProgressAsync() => Shell.Current.GoToAsync(Routes.Progress);

    // The "Sigue leyendo" card: open the next story, or the list when there is nothing to continue
    [RelayCommand]
    private async Task ContinueReadingAsync()
    {
        if (_continueStory is null)
        {
            await Shell.Current.GoToAsync(Routes.StudentStories);
            return;
        }

        await Shell.Current.GoToAsync(Routes.StoryReader,
            new Dictionary<string, object> { [Routes.StoryParam] = _continueStory });
    }

    // ----- Camera + OCR: photo of a text -> read it out loud -----
    [RelayCommand]
    private async Task ScanTextAsync()
    {
        var choice = await Shell.Current.DisplayActionSheetAsync(
            "Leer un texto", "Cancelar", null, TakePhoto, PickPhoto);

        if (choice != TakePhoto && choice != PickPhoto) return;

        try
        {
            FileResult? photo;

            if (choice == TakePhoto)
            {
                if (!MediaPicker.Default.IsCaptureSupported)
                {
                    await ShowSuccessAsync("Sin cámara",
                        "Este dispositivo no puede tomar fotos. Prueba con “Elegir una foto”.");
                    return;
                }

                photo = await MediaPicker.Default.CapturePhotoAsync();
            }
            else
            {
                photo = await MediaPicker.Default.PickPhotoAsync();
            }

            if (photo is null) return;   // the student cancelled

            IsScanning = true;
            var text = OcrTextCleaner.Clean(await ReadPhotoTextAsync(photo));

            if (string.IsNullOrWhiteSpace(text))
            {
                await ShowSuccessAsync("No encontré texto 🔍",
                    "Prueba con más luz, acércate al texto y que la foto salga derecha.");
                return;
            }

            // A temporary story (never saved, Id = 0) so the reader can read it out loud
            var scanned = new Story
            {
                Id = 0,
                Title = "Texto escaneado",
                Cover = "📷",
                Level = "Mi foto",
                Skill = "Lectura libre",
                Content = text
            };

            await Shell.Current.GoToAsync(Routes.StoryReader,
                new Dictionary<string, object> { [Routes.StoryParam] = scanned });
        }
        catch (PermissionException)
        {
            await ShowSuccessAsync("Necesito permiso",
                "Permite el acceso a la cámara o a las fotos en la configuración del teléfono.");
        }
        catch (Exception)
        {
            await ShowSuccessAsync("No se pudo leer la foto",
                "Algo salió mal al leer la imagen. Inténtalo de nuevo.");
        }
        finally
        {
            IsScanning = false;
        }
    }

    private static async Task<string?> ReadPhotoTextAsync(FileResult photo)
    {
        await using var stream = await photo.OpenReadAsync();
        using var memory = new MemoryStream();
        await stream.CopyToAsync(memory);

        try
        {
            await OcrPlugin.Default.InitAsync();   // fills SupportedLanguages where the platform has them
        }
        catch
        {
            // some platforms need no initialization
        }

        var builder = new OcrOptions.Builder().SetTryHard(true);

        // Ask for Spanish when the platform lists it (iOS and Windows do; Android reads it by default)
        var spanish = (OcrPlugin.Default.SupportedLanguages ?? Array.Empty<string>())
            .FirstOrDefault(l => l.StartsWith("es", StringComparison.OrdinalIgnoreCase));
        if (spanish is not null)
            builder.SetLanguage(spanish);

        var result = await OcrPlugin.Default.RecognizeTextAsync(memory.ToArray(), builder.Build());
        return result.Success ? result.AllText : null;
    }
}