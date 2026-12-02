
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ReadBuddy.Models;
using ReadBuddy.Services;

namespace ReadBuddy.ViewModels;

// One row of the "Mis habilidades" card
public record SkillStat(string Name, double Percent, string PercentText, string Detail, bool HasData);

public partial class ProgressViewModel : BaseViewModel
{
    private bool _loaded;

    [ObservableProperty] private string studentName = string.Empty;
    [ObservableProperty] private int quizzesCompleted;
    [ObservableProperty] private int totalStars;
    [ObservableProperty] private string accuracyText = "0%";
    [ObservableProperty] private List<SkillStat> skills = new();
    [ObservableProperty] private List<QuizResult> recentResults = new();

    [ObservableProperty] private string wordsText = string.Empty;
    [ObservableProperty] private double wordsProgress;
    [ObservableProperty] private string wordsHint = string.Empty;
    [ObservableProperty] private bool hasWords;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasNoData))]
    private bool hasData;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasPracticeHint))]

    private string practiceHint = string.Empty;

    // false until the first load finishes, so the empty message doesn't flash
    public bool HasNoData => _loaded && !HasData;
    public bool HasPracticeHint => PracticeHint.Length > 0;

    public async Task RefreshAsync()
    {
        var student = SessionService.CurrentStudent;

        // Vocabulary progress does not depend on having finished a quiz
        await LoadWordsAsync(student?.Id);

        if (student is null)
        {
            HasData = false;
            FinishLoading();
            return;
        }

        StudentName = student.Name;

        var results = await AppDataService.GetQuizResultsAsync(student.Id);   // every attempt
        var answers = await AppDataService.GetAnswersForStudentAsync(student.Id);

        // Each story counts once, with its best attempt: repeating a quiz can't pile up stars
        var best = QuizStats.BestPerStory(results);
        var bestIds = best.Select(r => r.Id).ToHashSet();
        var counted = answers.Where(a => bestIds.Contains(a.QuizResultId)).ToList();

        QuizzesCompleted = best.Count;
        TotalStars = best.Sum(r => r.CorrectFirstTry);
        AccuracyText = $"{Percent(counted.Count(a => a.CorrectFirstTry), counted.Count)}%";

        Skills = BuildSkillStats(counted);
        PracticeHint = BuildPracticeHint(Skills);
        RecentResults = results.Take(5).ToList();   // the history still shows every attempt

        HasData = results.Count > 0;
        FinishLoading();
    }
    // Words the student marked "¡La sé!" in the flashcards, out of the whole dictionary.
    // Kept apart from the stars on purpose: it is self-reported and can go down.
    private async Task LoadWordsAsync(int? studentId)
    {
        var words = await AppDataService.GetVocabularyWordsAsync();

        var mastery = studentId is int id
            ? await AppDataService.GetMasteryAsync(id)
            : new List<WordMastery>();

        var existing = words.Select(w => w.Id).ToHashSet();
        var mastered = mastery.Count(m => m.IsKnown && existing.Contains(m.VocabularyWordId));

        HasWords = words.Count > 0;
        WordsText = $"{mastered} de {words.Count} palabras dominadas";
        WordsProgress = words.Count == 0 ? 0 : (double)mastered / words.Count;
        WordsHint = words.Count == 0 ? string.Empty
                  : mastered == words.Count ? "¡Dominas todo el diccionario! 🌟"
                  : "Practica con las tarjetas para dominar más palabras.";
    }

    [RelayCommand]
    private Task PracticeWordsAsync() => Shell.Current.GoToAsync(Routes.Flashcards);
    private void FinishLoading()
    {
        _loaded = true;
        OnPropertyChanged(nameof(HasNoData));
    }

    private static int Percent(int part, int total) =>
        total == 0 ? 0 : (int)Math.Round(100.0 * part / total);

    private static List<SkillStat> BuildSkillStats(List<QuestionAnswer> answers)
    {
        // The standard skills first, in a fixed order, then any other name found in old data
        var names = QuestionOptions.Skills
            .Concat(answers.Select(a => a.Skill)
                           .Where(s => !QuestionOptions.Skills.Contains(s))
                           .Distinct())
            .ToList();

        return names.Select(name =>
        {
            var mine = answers.Where(a => a.Skill == name).ToList();
            if (mine.Count == 0)
                return new SkillStat(name, 0, "—", "Sin datos todavía", false);

            var right = mine.Count(a => a.CorrectFirstTry);
            var pct = Percent(right, mine.Count);
            return new SkillStat(name, pct / 100.0, $"{pct}%",
                $"{right} de {mine.Count} a la primera", true);
        }).ToList();
    }

    private static string BuildPracticeHint(List<SkillStat> skills)
    {
        var withData = skills.Where(s => s.HasData).ToList();
        if (withData.Count == 0) return string.Empty;

        var weakest = withData.OrderBy(s => s.Percent).First();
        return weakest.Percent >= 1.0
            ? "¡Dominas todas tus habilidades! 🌟"
            : $"Practica más: {weakest.Name} 💪";
    }

    
}