using SQLite;

namespace ReadBuddy.Models
{
    [Table("Students")]
    public class Student
    {
        [PrimaryKey, AutoIncrement]
        public int Id { get; set; }

        public string Name { get; set; } = string.Empty;
        public string Password { get; set; } = string.Empty;
        public int Age { get; set; }
        public string Avatar { get; set; } = string.Empty;

        [Unique, Collation("NOCASE")]
        public string UserName { get; set; } = string.Empty;
    }
}