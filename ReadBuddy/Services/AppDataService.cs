using ReadBuddy.Models;
using SQLite;

namespace ReadBuddy.Services;

public static class AppDataService
{
    private const string DbFileName = "readbuddy.db3";

    private const SQLiteOpenFlags Flags =
        SQLiteOpenFlags.ReadWrite |
        SQLiteOpenFlags.Create |
        SQLiteOpenFlags.SharedCache;

    private static SQLiteAsyncConnection? _db;
    private static readonly SemaphoreSlim InitLock = new(1, 1);

    public static string DatabasePath => Path.Combine(FileSystem.AppDataDirectory, DbFileName);

    // ---------- Lazy initialization ----------
    // Safe to call from any page, any number of times, even concurrently:
    // the connection and the tables are created only once.
    public static async Task InitAsync()
    {
        if (_db is not null) return;

        await InitLock.WaitAsync();
        try
        {
            if (_db is not null) return;

            var db = new SQLiteAsyncConnection(DatabasePath, Flags);
            await db.CreateTablesAsync<Student, Story, Question, VocabularyWord, QuizResult>();
            await db.CreateTableAsync<QuestionAnswer>();
            await db.CreateTableAsync<WordMastery>();
            _db = db;
        }
        finally
        {
            InitLock.Release();
        }
    }

    // Every public method goes through here, so no call can reach the database
    // before it exists, even if a page forgot to call InitAsync.
    private static async Task<SQLiteAsyncConnection> GetDbAsync()
    {
        await InitAsync();
        return _db!;
    }

    // ---------- Students ----------
    public static async Task AddStudentAsync(Student student)
    {
        var db = await GetDbAsync();
        await db.InsertAsync(student);   // fills student.Id (AutoIncrement)
    }

    public static async Task<List<Student>> GetStudentsAsync()
    {
        var db = await GetDbAsync();
        return await db.Table<Student>().OrderBy(s => s.Id).ToListAsync();
    }

    public static async Task<Student?> GetStudentByCredentialsAsync(string userName, string password)
    {
        var db = await GetDbAsync();
        // UserName has NOCASE collation (case-insensitive); Password stays case-sensitive.
        return await db.Table<Student>()
            .Where(s => s.UserName == userName && s.Password == password)
            .FirstOrDefaultAsync();
    }

    // ---------- Stories ----------
    public static async Task<List<Story>> GetStoriesAsync(bool onlyActive = false)
    {
        var db = await GetDbAsync();
        var table = db.Table<Story>();
        if (onlyActive)
            table = table.Where(s => s.IsActive == true);

        return await table.OrderBy(s => s.Id).ToListAsync();
    }

    public static async Task AddStoryAsync(Story story)
    {
        var db = await GetDbAsync();
        await db.InsertAsync(story);
    }

    public static async Task UpdateStoryAsync(Story story)
    {
        var db = await GetDbAsync();
        await db.UpdateAsync(story);
    }

    public static async Task<int> CountQuestionsForStoryAsync(int storyId)
    {
        var db = await GetDbAsync();
        return await db.Table<Question>().Where(q => q.StoryId == storyId).CountAsync();
    }

    public static async Task DeleteStoryAsync(Story story)
    {
        var db = await GetDbAsync();

        // A question can't exist without its story. SQLite-net doesn't cascade,
        // so both deletes run in one transaction: all or nothing.
        await db.RunInTransactionAsync(conn =>
        {
            conn.Execute("DELETE FROM Questions WHERE StoryId = ?", story.Id);
            conn.Delete<Story>(story.Id);
        });
    }

    // Ids of the stories that have at least one question (only those can be completed)
    public static async Task<List<int>> GetStoryIdsWithQuestionsAsync()
    {
        var db = await GetDbAsync();
        return await db.QueryScalarsAsync<int>("SELECT DISTINCT StoryId FROM Questions");
    }

    // ---------- Questions ----------
    // storyId = null returns every question; otherwise only that story's questions.
    public static async Task<List<Question>> GetQuestionsAsync(int? storyId = null)
    {
        var db = await GetDbAsync();

        var questions = storyId is int id
            ? await db.Table<Question>().Where(q => q.StoryId == id).OrderBy(q => q.Id).ToListAsync()
            : await db.Table<Question>().OrderBy(q => q.Id).ToListAsync();

        // StoryTitle isn't stored in the table: fill it from the stories.
        var stories = await db.QueryAsync<Story>("SELECT Id, Title FROM Stories");
        var titles = stories.ToDictionary(s => s.Id, s => s.Title);
        foreach (var q in questions)
            q.StoryTitle = titles.GetValueOrDefault(q.StoryId, string.Empty);

        return questions;
    }

    public static async Task AddQuestionAsync(Question question)
    {
        var db = await GetDbAsync();
        await db.InsertAsync(question);
    }

    public static async Task UpdateQuestionAsync(Question question)
    {
        var db = await GetDbAsync();
        await db.UpdateAsync(question);
    }

    public static async Task DeleteQuestionAsync(Question question)
    {
        var db = await GetDbAsync();
        await db.DeleteAsync(question);
    }

    // ---------- Vocabulary ----------
    public static async Task<List<VocabularyWord>> GetVocabularyWordsAsync()
    {
        var db = await GetDbAsync();
        return await db.Table<VocabularyWord>().ToListAsync();
    }

    public static async Task AddVocabularyWordAsync(VocabularyWord word)
    {
        var db = await GetDbAsync();
        await db.InsertAsync(word);
    }

    public static async Task UpdateVocabularyWordAsync(VocabularyWord word)
    {
        var db = await GetDbAsync();
        await db.UpdateAsync(word);
    }

    public static async Task DeleteVocabularyWordAsync(VocabularyWord word)
    {
        var db = await GetDbAsync();

        await db.RunInTransactionAsync(conn =>
        {
            conn.Execute("DELETE FROM WordMasteries WHERE VocabularyWordId = ?", word.Id);
            conn.Delete(word);
        });
    }
    // ---------- Quiz results ----------
    // The result and all its answers are saved together or not at all.
    public static async Task SaveQuizResultAsync(QuizResult result, List<QuestionAnswer> answers)
    {
        var db = await GetDbAsync();

        await db.RunInTransactionAsync(conn =>
        {
            conn.Insert(result);   // fills result.Id

            foreach (var answer in answers)
                answer.QuizResultId = result.Id;

            conn.InsertAll(answers);
        });
    }

    public static async Task<List<QuizResult>> GetQuizResultsAsync(int studentId)
    {
        var db = await GetDbAsync();
        return await db.Table<QuizResult>()
            .Where(r => r.StudentId == studentId)
            .OrderByDescending(r => r.CompletedAt)
            .ToListAsync();
    }

    // Every answer the student has ever given (used for the skill analytics)
    public static async Task<List<QuestionAnswer>> GetAnswersForStudentAsync(int studentId)
    {
        var db = await GetDbAsync();
        return await db.QueryAsync<QuestionAnswer>(
            "SELECT a.* FROM QuestionAnswers a " +
            "INNER JOIN QuizResults r ON a.QuizResultId = r.Id " +
            "WHERE r.StudentId = ?", studentId);
    }

    // ---------- Flashcards: what each student knows ----------
    public static async Task<List<WordMastery>> GetMasteryAsync(int studentId)
    {
        var db = await GetDbAsync();
        return await db.Table<WordMastery>()
            .Where(m => m.StudentId == studentId)
            .ToListAsync();
    }

    // Creates the row the first time a student answers a word, updates it afterwards
    public static async Task SaveMasteryAsync(int studentId, int wordId, bool isKnown)
    {
        var db = await GetDbAsync();

        var mastery = await db.Table<WordMastery>()
            .Where(m => m.StudentId == studentId && m.VocabularyWordId == wordId)
            .FirstOrDefaultAsync();

        if (mastery is null)
        {
            await db.InsertAsync(new WordMastery
            {
                StudentId = studentId,
                VocabularyWordId = wordId,
                IsKnown = isKnown,
                TimesReviewed = 1,
                LastReviewedAt = DateTime.Now
            });
            return;
        }

        mastery.IsKnown = isKnown;
        mastery.TimesReviewed++;
        mastery.LastReviewedAt = DateTime.Now;
        await db.UpdateAsync(mastery);
    }
}