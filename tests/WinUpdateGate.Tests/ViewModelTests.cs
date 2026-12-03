using WinUpdateGate.Core;
using WinUpdateGate.ViewModels;

namespace WinUpdateGate.Tests;
public class ViewModelTests
{
    [Fact]
    public void EmptyResultsNeverProducePhantomRows()
    {
        var vm = new UpdatesViewModel(false);
        vm.ApplyFilter("");
        Assert.Empty(vm.Items);
    }

    [Fact]
    public void FilterKeepsSelectionOnOriginalIdentity()
    {
        var vm = new UpdatesViewModel();
        var row = vm.Rows[0];
        row.Selected = true;
        vm.ApplyFilter("no matching title");
        Assert.Empty(vm.Items);
        vm.ApplyFilter("");
        Assert.Contains(row, vm.Items);
        Assert.True(row.Selected);
    }

    [Fact]
    public void CategoryAndTextAreAppliedTogether()
    {
        var vm = new UpdatesViewModel();
        vm.ApplyFilter("MSI", "Driver");
        Assert.Single(vm.Items);
        vm.ApplyFilter("MSI", "Security");
        Assert.Empty(vm.Items);
    }

    [Fact]
    public void SelectionNotifiesInterface()
    {
        var row = new UpdateRow();
        string? property = null;
        row.PropertyChanged += (_, e) => property = e.PropertyName;
        row.Selected = true;
        Assert.Equal("Selected", property);
    }

    [Fact]
    public void SelectAllAndNoneAffectOnlyVisibleUpdates()
    {
        var vm = new UpdatesViewModel();
        vm.ApplyFilter("", "Driver");
        vm.SetVisibleSelection(true);
        Assert.True(vm.VisibleSelectionState);
        Assert.True(vm.Rows.Single(x => x.Category == "Driver").Selected);
        Assert.All(vm.Rows.Where(x => x.Category != "Driver"), row => Assert.False(row.Selected));
        vm.SetVisibleSelection(false);
        Assert.False(vm.VisibleSelectionState);
        Assert.All(vm.Rows, row => Assert.False(row.Selected));
    }

    [Fact]
    public void PartialSelectionHasMixedStateAndCanSelectAll()
    {
        var vm = new UpdatesViewModel();
        vm.Rows[0].Selected = true;
        Assert.Null(vm.VisibleSelectionState);
        vm.SetVisibleSelection(true);
        Assert.True(vm.VisibleSelectionState);
        Assert.All(vm.Rows, row => Assert.True(row.Selected));
    }

    [Fact]
    public void EmptyFilterHasNoSelectionToToggle()
    {
        var vm = new UpdatesViewModel();
        vm.ApplyFilter("no match");
        vm.SetVisibleSelection(true);
        Assert.False(vm.VisibleSelectionState);
        Assert.All(vm.Rows, row => Assert.False(row.Selected));
    }
}
