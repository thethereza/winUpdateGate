using System.Windows.Controls;

namespace WinUpdateGate.Controls;
public sealed class SelectionToggle : CheckBox
{
    protected override void OnToggle() => SetCurrentValue(IsCheckedProperty, IsChecked != true);
}
