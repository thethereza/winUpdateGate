using System.Text.Json;
using WinUpdateGate.Services;

namespace WinUpdateGate.Tests;
public class DisclaimerPreferencesTests
{
    [Fact]
    public void ExistingThemeOnlyPreferencesRequireAcknowledgement()
    {
        var settings = JsonSerializer.Deserialize<Preferences>("""{"Theme":"Dark"}""")!;
        Assert.Equal("Dark", settings.Theme);
        Assert.True(settings.NeedsDisclaimer);
    }

    [Fact]
    public void SavedAcknowledgementSurvivesSerializationAndThemeChanges()
    {
        var settings = new Preferences("Dark", Preferences.CurrentDisclaimerVersion);
        var restored = JsonSerializer.Deserialize<Preferences>(JsonSerializer.Serialize(settings))!;
        Assert.False(restored.NeedsDisclaimer);
        Assert.False((restored with { Theme = "Light" }).NeedsDisclaimer);
    }
}
