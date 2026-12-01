using ReadBuddy.ViewModels;

namespace ReadBuddy.Views;

public partial class StoryReaderPage : ContentPage
{
    private readonly StoryReaderViewModel _viewModel = new();

    public StoryReaderPage()
    {
        InitializeComponent();
        BindingContext = _viewModel;
        _viewModel.CurrentSentenceChanged += OnCurrentSentenceChanged;
    }

    // Keep the sentence being read in the middle of the screen
    private async void OnCurrentSentenceChanged(int index)
    {
        if (SentencesLayout.Children[index] is View sentence)
            await StoryScroll.ScrollToAsync(sentence, ScrollToPosition.MakeVisible, false);
    }

    protected override void OnDisappearing()
    {
        base.OnDisappearing();
        _viewModel.StopSpeaking();   // never keep talking after leaving the page
    }
}