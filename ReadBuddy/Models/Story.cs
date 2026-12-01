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
    }
}