using CommunityToolkit.Mvvm.ComponentModel;
using ReadBuddy.Models;

namespace ReadBuddy.ViewModels;

public partial class QuestionItemViewModel : ObservableObject
{
    private static readonly Color DefaultColor = Color.FromArgb("#F3F4F6");
    private static readonly Color CorrectColor = Color.FromRgba(76, 175, 80, 50);
    private static readonly Color WrongColor = Color.FromRgba(244, 67, 54, 50);

    public QuestionItemViewModel(Question question)
    {
        Question = question;
        Options = QuestionOptions.Parse(question.Options);
    }

    public Question Question { get; }
    public string Text => Question.Text;
    public string Skill => Question.Skill;
    public IReadOnlyList<string> Options { get; }

    // What the student did: the quiz saves this when it is submitted
    public int Attempts { get; private set; }
    public bool IsCorrect { get; private set; }          // is the current answer right?
    public bool FirstTryCorrect { get; private set; }    // was the very first answer right?

    [ObservableProperty] private string? selectedAnswer;
    [ObservableProperty] private Color pickerColor = DefaultColor;

    partial void OnSelectedAnswerChanged(string? value)
    {
        // Setting SelectedAnswer = null (reset) also lands here, so ignore empty values.
        if (string.IsNullOrWhiteSpace(value)) return;
        _ = EvaluateAsync(value);
    }

    private async Task EvaluateAsync(string answer)
    {
        var isRight = answer.Trim().Equals(
            Question.CorrectAnswer.Trim(), StringComparison.OrdinalIgnoreCase);

        Attempts++;
        if (Attempts == 1) FirstTryCorrect = isRight;   // only the first answer counts as "first try"
        IsCorrect = isRight;

        if (isRight)
        {
            PickerColor = CorrectColor;
            await Shell.Current.DisplayAlertAsync(
                "¡Excelente! 🎉", "¡Tu respuesta es correcta!", "¡Súper!");
        }
        else
        {
            PickerColor = WrongColor;
            await Shell.Current.DisplayAlertAsync(
                "Inténtalo de nuevo 🦊", "Esa no es la respuesta correcta. ¡Sigue buscando!", "Intentar otra vez");

            SelectedAnswer = null;
            PickerColor = DefaultColor;
        }
    }
}