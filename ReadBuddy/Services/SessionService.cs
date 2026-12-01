using ReadBuddy.Models;

namespace ReadBuddy.Services;

// Remembers which student is logged in (needed to save and show their progress)
public static class SessionService
{
    public static Student? CurrentStudent { get; private set; }

    public static void SignIn(Student student) => CurrentStudent = student;

    public static void SignOut() => CurrentStudent = null;
}