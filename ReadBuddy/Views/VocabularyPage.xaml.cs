using ReadBuddy.Services;
using ReadBuddy.ViewModels;

namespace ReadBuddy.Views;

public partial class VocabularyPage : ContentPage
{
    private readonly VocabularyViewModel _viewModel = new();

    public VocabularyPage()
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