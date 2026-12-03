using Microsoft.Win32;
using System.Text.Json;
using WinUpdateGate.Windows.Deployment;

namespace WinUpdateGate.Tests;
public class SnapshotTests
{
    [Fact]
    public void MigrationPreservesZeroPolicyValues()
    {
        using var doc = JsonDocument.Parse("""{"UX":{},"AU":{"NoAutoUpdate":0,"AUOptions":null}}""");
        var values = PolicySnapshot.ConvertLegacy(doc.RootElement);
        var zero = Assert.Single(values, x => x.Name == "NoAutoUpdate");
        Assert.True(zero.Exists);
        Assert.Equal(0, zero.Number);
        Assert.Equal(RegistryValueKind.DWord, zero.Kind);
        Assert.False(values.Single(x => x.Name == "AUOptions").Exists);
    }

    [Fact]
    public void MigrationPreservesOriginalPauseStrings()
    {
        using var doc = JsonDocument.Parse("""{"UX":{"PauseUpdatesExpiryTime":"2026-01-01T00:00:00Z"},"AU":{}}""");
        var value = Assert.Single(PolicySnapshot.ConvertLegacy(doc.RootElement));
        Assert.True(value.Exists);
        Assert.Equal("2026-01-01T00:00:00Z", value.Text);
    }
}
