using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ReadBuddy.Models;
using ReadBuddy.Services;

namespace ReadBuddy.ViewModels;

public partial class AdminDashboardViewModel : BaseViewModel
{
    [ObservableProperty] private List<Student> students = new();

    // Called from the page's OnAppearing, so students registered meanwhile show up
    public async Task RefreshAsync() => Students = await AppDataService.GetStudentsAsync();

    [RelayCommand]
    private void OpenMenu() => Shell.Current.FlyoutIsPresented = true;

    [RelayCommand] private Task AddStoryAsync() => Shell.Current.GoToAsync(Routes.StoryForm);
    [RelayCommand] private Task AddQuestionAsync() => Shell.Current.GoToAsync(Routes.QuestionForm);
    [RelayCommand] private Task AddVocabularyAsync() => Shell.Current.GoToAsync(Routes.VocabularyForm);

    [RelayCommand] private Task ManageStoriesAsync() => Shell.Current.GoToAsync(Routes.ManageStories);
    [RelayCommand] private Task ManageQuestionsAsync() => Shell.Current.GoToAsync(Routes.ManageQuestions);
    [RelayCommand] private Task ManageVocabularyAsync() => Shell.Current.GoToAsync(Routes.ManageVocabulary);
}