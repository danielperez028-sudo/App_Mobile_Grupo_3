using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ReadBuddy.Models;
using ReadBuddy.Services;

namespace ReadBuddy.ViewModels;

public partial class StoriesViewModel : BaseViewModel
{
    private readonly bool _onlyActive;

    // onlyActive = true for the student catalog (hidden stories are not shown)
    public StoriesViewModel(bool onlyActive = false) => _onlyActive = onlyActive;

    [ObservableProperty] private List<Story> stories = new();
    [ObservableProperty] private string searchText = string.Empty;
    [ObservableProperty] private string selectedLevel = "Todas";

    private int _refreshVersion;

    partial void OnSearchTextChanged(string value) => _ = RefreshAsync();
    partial void OnSelectedLevelChanged(string value) => _ = RefreshAsync();

    public async Task RefreshAsync()
    {
        var version = ++_refreshVersion;
        var all = await AppDataService.GetStoriesAsync(_onlyActive);

        // The student catalog also needs each story's badge (new / completed / read-only)
        if (_onlyActive)
            await AddStudentProgressAsync(all);

        if (version != _refreshVersion) return;   // a newer refresh started while this one was loading
        var query = all.AsEnumerable();

        if (!SelectedLevel.Equals("Todas", StringComparison.OrdinalIgnoreCase))
            query = query.Where(s => s.Level.Equals(SelectedLevel, StringComparison.OrdinalIgnoreCase));

        var text = SearchText?.Trim() ?? string.Empty;
        if (text.Length > 0)
            query = query.Where(s => s.Title.Contains(text, StringComparison.OrdinalIgnoreCase));

        Stories = query.ToList();
    }

    // Fills the per-student badge data of the catalog: a story is completed when this student
    // has finished its quiz (the best attempt counts, the same rule as the stars)
    private static async Task AddStudentProgressAsync(List<Story> stories)
    {
        var withQuestions = (await AppDataService.GetStoryIdsWithQuestionsAsync()).ToHashSet();

        var student = SessionService.CurrentStudent;
        var bestByStory = student is null
            ? new Dictionary<int, QuizResult>()
            : QuizStats.BestPerStory(await AppDataService.GetQuizResultsAsync(student.Id))
                       .ToDictionary(r => r.StoryId);

        foreach (var story in stories)
        {
            story.HasQuestions = withQuestions.Contains(story.Id);

            if (bestByStory.TryGetValue(story.Id, out var best))
            {
                story.IsCompleted = true;
                story.BestStars = best.CorrectFirstTry;
                story.BestTotal = best.TotalQuestions;
            }
        }
    }

    [RelayCommand]
    private void Filter(string level) => SelectedLevel = level;

    [RelayCommand]
    private async Task OpenStoryAsync(Story? story)
    {
        if (story is null) return;
        await Shell.Current.GoToAsync(Routes.StoryReader,
            new Dictionary<string, object> { [Routes.StoryParam] = story });
    }

    [RelayCommand]
    private Task AddAsync() => Shell.Current.GoToAsync(Routes.StoryForm);

    [RelayCommand]
    private async Task EditAsync(Story? story)
    {
        if (story is null) return;
        await Shell.Current.GoToAsync(Routes.StoryForm,
            new Dictionary<string, object> { [Routes.StoryParam] = story });
    }

    [RelayCommand]
    private async Task DeleteAsync(Story? story)
    {
        if (story is null) return;

        var count = await AppDataService.CountQuestionsForStoryAsync(story.Id);
        var warning = count > 0
            ? $"Se eliminarán también sus {count} pregunta(s). ¿Continuar?"
            : "Esta acción no se puede deshacer. ¿Continuar?";

        if (!await ConfirmAsync($"Eliminar \"{story.Title}\"", warning)) return;

        await AppDataService.DeleteStoryAsync(story);
        await RefreshAsync();
        await ShowSuccessAsync("Historia eliminada", "La historia se eliminó correctamente.");
    }

    [RelayCommand]
    private Task BackAsync() => Shell.Current.GoToAsync("..");
}