using ReadBuddy.Services;
using ReadBuddy.ViewModels;

namespace ReadBuddy.Views;

public partial class ProgressPage : ContentPage
{
    private readonly ProgressViewModel _viewModel = new();

    public ProgressPage()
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