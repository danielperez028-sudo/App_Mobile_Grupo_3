using SQLite;

namespace ReadBuddy.Models
{
    [Table("QuestionAnswers")]
    public class QuestionAnswer
    {
        [PrimaryKey, AutoIncrement]
        public int Id { get; set; }

        [Indexed]
        public int QuizResultId { get; set; }

        public int QuestionId { get; set; }

        // Snapshot of the question's skill when it was answered
        public string Skill { get; set; } = string.Empty;

        public int Attempts { get; set; }
        public bool CorrectFirstTry { get; set; }
    }
}