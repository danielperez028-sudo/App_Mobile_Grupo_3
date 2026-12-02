using ReadBuddy.Models;

namespace ReadBuddy.Services;

public static class QuizStats
{
    // Each story counts once, with the attempt that earned the most first-try answers
    // (the latest one on a tie). Repeating a quiz can't pile up stars.
    public static List<QuizResult> BestPerStory(IEnumerable<QuizResult> results) =>
        results
            .GroupBy(r => r.StoryId)
            .Select(g => g
                .OrderByDescending(r => r.CorrectFirstTry)
                .ThenByDescending(r => r.CompletedAt)
                .First())
            .ToList();
}