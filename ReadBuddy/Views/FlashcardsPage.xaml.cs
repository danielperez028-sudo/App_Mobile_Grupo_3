using System.ComponentModel;
using ReadBuddy.Services;
using ReadBuddy.ViewModels;

namespace ReadBuddy.Views;

public partial class FlashcardsPage : ContentPage
{
    private const uint HalfFlipMs = 150;   // each half of the turn

    private readonly FlashcardsViewModel _viewModel = new();
    private bool _flipping;

    public FlashcardsPage()
    {
        InitializeComponent();
        BindingContext = _viewModel;
        _viewModel.PropertyChanged += OnViewModelPropertyChanged;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await AppDataService.InitAsync();
        await _viewModel.LoadAsync();
    }

    // Ignore taps while the card is still turning
    private void OnCardTapped(object? sender, TappedEventArgs e)
    {
        if (_flipping) return;
        _viewModel.FlipCommand.Execute(null);
    }

    private async void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(FlashcardsViewModel.IsFlipped)) return;

        // Already showing the right side (a new card was dealt): nothing to animate
        if (_viewModel.IsFlipped == _viewModel.ShowBack) return;

        await FlipCardAsync(_viewModel.IsFlipped);
    }

    private async Task FlipCardAsync(bool toBack)
    {
        _flipping = true;
        try
        {
            // Turn until the card is edge-on, change the side, then turn the rest of the way
            await Card.RotateYTo(90, HalfFlipMs, Easing.CubicIn);
            _viewModel.ShowBack = toBack;
            Card.RotationY = -90;
            await Card.RotateYTo(0, HalfFlipMs, Easing.CubicOut);
        }
        finally
        {
            Card.RotationY = 0;
            _flipping = false;
        }
    }
}