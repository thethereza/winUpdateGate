using WinUpdateGate.Windows.Background;

namespace WinUpdateGate.Tests;

public class DeploymentTests
{
    [Fact]
    public void LegacyDetectionHandlesAnAbsentTask()
    {
        // Read-only integration check: a clean Windows machine has no legacy tasks.
        // COM can map the missing-task HRESULT to FileNotFoundException.
        var error = Record.Exception(() => BackgroundService.LegacyActive());
        Assert.Null(error);
    }
}
