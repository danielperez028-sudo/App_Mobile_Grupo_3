using SQLite;

namespace ReadBuddy.Models
{
    [Table("QuizResults")]
    public class QuizResult
    {
        [PrimaryKey, AutoIncrement]
        public int Id { get; set; }

        [Indexed]
        public int StudentId { get; set; }

        public int StoryId { get; set; }

        // History snapshot: stays correct even if the story is renamed or deleted later
        public string StoryTitle { get; set; } = string.Empty;

        public DateTime CompletedAt { get; set; }
        public int TotalQuestions { get; set; }
        public int CorrectFirstTry { get; set; }

        [Ignore]
        public string ScoreLabel => $"⭐ {CorrectFirstTry}/{TotalQuestions}";

        [Ignore]
        public string DateLabel => CompletedAt.ToString("dd/MM/yyyy HH:mm");
    }
}