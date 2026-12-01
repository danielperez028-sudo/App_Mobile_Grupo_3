using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ReadBuddy.Models;
using ReadBuddy.Services;

namespace ReadBuddy.ViewModels;

[QueryProperty(nameof(StoryId), "storyId")]
[QueryProperty(nameof(StoryTitle), "storyTitle")]
public partial class QuestionsViewModel : BaseViewModel
{
    [ObservableProperty] private string storyId = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(StoryTitleText))]
    private string storyTitle = string.Empty;

    [ObservableProperty] private List<QuestionItemViewModel> questions = new();

    public string StoryTitleText => StoryTitle.Length == 0
        ? "Historia: Cargando..."
        : $"Historia: {Uri.UnescapeDataString(StoryTitle)}";

    // Shell sets StoryId when the page opens: load that story's questions
    partial void OnStoryIdChanged(string value) => _ = LoadQuestionsAsync(value);

    private async Task LoadQuestionsAsync(string value)
    {
        // Shell query parameters always arrive as text
        if (!int.TryParse(value, out var id)) return;

        var items = await AppDataService.GetQuestionsAsync(id);
        Questions = items.Select(q => new QuestionItemViewModel(q)).ToList();
    }

    [RelayCommand]
    private async Task SubmitAsync()
    {
        if (Questions.Count == 0)
        {
            await Shell.Current.GoToAsync("..");
            return;
        }

        // Results are saved only for a finished quiz
        var pending = Questions.Count(q => !q.IsCorrect);
        if (pending > 0)
        {
            await ShowSuccessAsync("¡Casi lo logras! 🦊",
                pending == 1
                    ? "Te falta 1 pregunta por responder correctamente."
                    : $"Te faltan {pending} preguntas por responder correctamente.");
            return;
        }

        var student = SessionService.CurrentStudent;
        if (student is null || !int.TryParse(StoryId, out var storyIdValue))
        {
            await Shell.Current.GoToAsync("..");
            return;
        }

        var firstTry = Questions.Count(q => q.FirstTryCorrect);

        var result = new QuizResult
        {
            StudentId = student.Id,
            StoryId = storyIdValue,
            StoryTitle = Questions[0].Question.StoryTitle,
            CompletedAt = DateTime.Now,
            TotalQuestions = Questions.Count,
            CorrectFirstTry = firstTry
        };

        var answers = Questions.Select(q => new QuestionAnswer
        {
            QuestionId = q.Question.Id,
            Skill = q.Skill,
            Attempts = q.Attempts,
            CorrectFirstTry = q.FirstTryCorrect
        }).ToList();

        await AppDataService.SaveQuizResultAsync(result, answers);

        await ShowSuccessAsync("¡Cuestionario terminado! 🎉",
            $"Acertaste {firstTry} de {Questions.Count} a la primera. ⭐ {firstTry}");

        await Shell.Current.GoToAsync("..");
    }
}