using SQLite;

namespace ReadBuddy.Models
{
    [Table("VocabularyWords")]
    public class VocabularyWord
    {
        [PrimaryKey, AutoIncrement]
        public int Id { get; set; }

        [Unique, Collation("NOCASE")]
        public string Term { get; set; } = string.Empty;

        public string Definition { get; set; } = string.Empty;
        public string Example { get; set; } = string.Empty;

        [Ignore]
        public string ExampleLabel => string.IsNullOrWhiteSpace(Example)
            ? "Sin ejemplo"
            : $"Ej: {Example}";

        [Ignore]
        public bool HasExample => !string.IsNullOrWhiteSpace(Example);
    }
}