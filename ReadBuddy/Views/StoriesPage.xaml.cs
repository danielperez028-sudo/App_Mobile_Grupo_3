using ReadBuddy.Services;
using ReadBuddy.ViewModels;

namespace ReadBuddy.Views;

public partial class StoriesPage : ContentPage
{
    private readonly StoriesViewModel _viewModel = new(onlyActive: true);

    public StoriesPage()
    {
        InitializeComponent();
        BindingContext = _viewModel;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await AppDataService.InitAsync();   // lazy: creates the database the first time any list appears
        await _viewModel.RefreshAsync();
    }
}