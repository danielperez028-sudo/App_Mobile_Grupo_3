using SQLite;

namespace ReadBuddy.Models
{
    [Table("Questions")]
    public class Question
    {
        [PrimaryKey, AutoIncrement]
        public int Id { get; set; }

        // StoryId + Text form one composite unique index:
        // the same question can't be repeated inside the same story.
        [Indexed("UQ_Question_Story_Text", 1, Unique = true)]
        public int StoryId { get; set; }

        [Indexed("UQ_Question_Story_Text", 2, Unique = true), Collation("NOCASE")]
        public string Text { get; set; } = string.Empty;

        public string Skill { get; set; } = string.Empty;
        public string CorrectAnswer { get; set; } = string.Empty;
        public string Options { get; set; } = string.Empty;

        // Not stored: AppDataService fills it from the story, so a renamed
        // story never leaves a stale copy of its title in this table.
        [Ignore]
        public string StoryTitle { get; set; } = string.Empty;
    }
}