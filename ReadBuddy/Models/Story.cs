using SQLite;

namespace ReadBuddy.Models
{
    [Table("Stories")]
    public class Story
    {
        [PrimaryKey, AutoIncrement]
        public int Id { get; set; }

        [Unique, Collation("NOCASE")]
        public string Title { get; set; } = string.Empty;

        public string Level { get; set; } = string.Empty;
        public string Skill { get; set; } = string.Empty;
        public string Category { get; set; } = string.Empty;
        public string Content { get; set; } = string.Empty;
        public string Cover { get; set; } = "📘";
        public bool IsActive { get; set; } = true;

        [Ignore]
        public string StatusLabel => IsActive ? "Activa" : "Oculta";

        // ----- Per-student state for the student catalog -----
        // Filled by StoriesViewModel when the catalog loads. Not stored in the table.
        [Ignore] public bool HasQuestions { get; set; }
        [Ignore] public bool IsCompleted { get; set; }
        [Ignore] public int BestStars { get; set; }
        [Ignore] public int BestTotal { get; set; }

        [Ignore]
        public string ProgressLabel =>
            IsCompleted ? $"✅ ⭐ {BestStars}/{BestTotal}"
            : HasQuestions ? "✨ Nueva"
            : "📖 Solo lectura";
    }
}