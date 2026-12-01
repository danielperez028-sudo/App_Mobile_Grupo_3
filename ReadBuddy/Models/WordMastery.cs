using SQLite;

namespace ReadBuddy.Models
{
    [Table("WordMasteries")]
    public class WordMastery
    {
        [PrimaryKey, AutoIncrement]
        public int Id { get; set; }

        // One row per student and word
        [Indexed("UQ_Mastery_Student_Word", 1, Unique = true)]
        public int StudentId { get; set; }

        [Indexed("UQ_Mastery_Student_Word", 2, Unique = true)]
        public int VocabularyWordId { get; set; }

        public bool IsKnown { get; set; }
        public int TimesReviewed { get; set; }
        public DateTime LastReviewedAt { get; set; }
    }
}