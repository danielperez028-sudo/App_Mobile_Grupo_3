using Microsoft.Maui.Media;

namespace ReadBuddy.Services;

public static class SpeechService
{
    public static async Task<SpeechOptions> GetOptionsAsync()
    {
        var options = new SpeechOptions();

        try
        {
            var locales = await TextToSpeech.Default.GetLocalesAsync();
            options.Locale = locales.FirstOrDefault(l =>
                l.Language.StartsWith("es", StringComparison.OrdinalIgnoreCase));
        }
        catch
        {
            // no voice list available: keep the default voice
        }

        return options;
    }
}