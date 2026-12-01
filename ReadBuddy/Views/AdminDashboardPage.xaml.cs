using ReadBuddy.Services;
using ReadBuddy.ViewModels;

namespace ReadBuddy.Views;

public partial class AdminDashboardPage : ContentPage
{
    private readonly AdminDashboardViewModel _viewModel = new();

    public AdminDashboardPage()
    {
        InitializeComponent();
        BindingContext = _viewModel;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await AppDataService.InitAsync();
        await _viewModel.RefreshAsync();   // pick up students registered since last time
    }
}