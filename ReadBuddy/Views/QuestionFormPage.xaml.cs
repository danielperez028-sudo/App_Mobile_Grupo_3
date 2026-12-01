using ReadBuddy.ViewModels;

namespace ReadBuddy.Views;

public partial class QuestionFormPage : ContentPage
{
    private readonly QuestionFormViewModel _viewModel = new();

    public QuestionFormPage()
    {
        InitializeComponent();
        BindingContext = _viewModel;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await _viewModel.LoadAsync();   // load the stories for the Picker
    }
}