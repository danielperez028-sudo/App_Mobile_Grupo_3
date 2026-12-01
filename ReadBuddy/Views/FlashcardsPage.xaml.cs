using ReadBuddy.Services;
using ReadBuddy.ViewModels;

namespace ReadBuddy.Views;

public partial class FlashcardsPage : ContentPage
{
    private readonly FlashcardsViewModel _viewModel = new();

    public FlashcardsPage()
    {
        InitializeComponent();
        BindingContext = _viewModel;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await AppDataService.InitAsync();
        await _viewModel.LoadAsync();
    }
}