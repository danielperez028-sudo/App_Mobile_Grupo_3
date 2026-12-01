using ReadBuddy.Services;
using ReadBuddy.ViewModels;

namespace ReadBuddy.Views;

public partial class ManageVocabularyPage : ContentPage
{
    private readonly VocabularyViewModel _viewModel = new();

    public ManageVocabularyPage()
    {
        InitializeComponent();
        BindingContext = _viewModel;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await AppDataService.InitAsync();
        await _viewModel.RefreshAsync();
    }
}