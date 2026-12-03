using WinUpdateGate.Core;
using WinUpdateGate.Windows.Update;

namespace WinUpdateGate.Tests;
public class SelectionTests
{
    static UpdateRow Update(string id = "a", int revision = 1) => new()
    {
        Id = id,
        Revision = revision,
        Title = "Security update"
    };
    [Fact]
    public void InstalledUpdateCannotBeRetriedFromStaleSelection() => Assert.Throws<InvalidOperationException>(() => UpdateSelection.Validate([Update()], []));
    [Fact]
    public void ChangedRevisionRequiresRefresh() => Assert.Throws<InvalidOperationException>(() => UpdateSelection.Validate([Update()], [Update(revision: 2)]));
    [Fact]
    public void DuplicateUpdateCannotBeInstalledTwice() => Assert.Throws<InvalidOperationException>(() => UpdateSelection.Validate([Update(), Update()], [Update()]));
    [Fact]
    public void EmptySelectionIsRejected() => Assert.Throws<InvalidOperationException>(() => UpdateSelection.Validate([], []));
    [Fact]
    public void MatchingIdentityWithChangedDisplayTitleIsValid()
    {
        var selected = Update();
        selected.Title = "Old title";
        UpdateSelection.Validate([selected], [Update()]);
    }

    [Fact]
    public void UnknownOperationIsRejectedWithoutWindowsUpdateAccess()
    {
        var result = WindowsUpdateEngine.Execute(new("execute-command"));
        Assert.False(result.Success);
    }

    [Fact]
    public void NewProtocolCannotExecuteAgainstOldWorker()
    {
        var result = WindowsUpdateEngine.Execute(new("install", Version: 2));
        Assert.False(result.Success);
        Assert.Contains("protocol", result.Message);
    }

    [Theory]
    [InlineData(0, "0 B")]
    [InlineData(512, "512 B")]
    [InlineData(1024, "1 KB")]
    [InlineData(1048576, "1 MB")]
    [InlineData(1073741824, "1 GB")]
    public void SmallAndZeroSizePackagesRemainVisible(int bytes, string expected) => Assert.Equal(expected, WindowsUpdateEngine.FormatSize(bytes));
}
