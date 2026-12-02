using ReadBuddy.Services;
using ReadBuddy.ViewModels;

namespace ReadBuddy.Views;

public partial class VocabularyPage : ContentPage
{
    private readonly DictionaryViewModel _viewModel = new();

    public VocabularyPage()
    {
        InitializeComponent();
        BindingContext = _viewModel;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await AppDataService.InitAsync();
        await _viewModel.RefreshAsync();   // statuses change after practicing the flashcards
    }

    protected override void OnDisappearing()
    {
        base.OnDisappearing();
        _viewModel.StopSpeaking();   // don't keep talking after leaving the screen
    }
}