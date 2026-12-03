namespace WinUpdateGate.Core;
public sealed class UpdateRow : System.ComponentModel.INotifyPropertyChanged
{
    bool selected;
    public bool Selected
    {
        get => selected;
        set
        {
            if (selected == value)
                return;
            selected = value;
            PropertyChanged?.Invoke(this, new(nameof(Selected)));
        }
    }

    public event System.ComponentModel.PropertyChangedEventHandler? PropertyChanged;
    public string Id { get; set; } = "";
    public int Revision { get; set; }
    public string Title { get; set; } = "";
    public string Category { get; set; } = "";
    public string Size { get; set; } = "";
    public string State { get; set; } = "";
    public bool Hidden { get; set; }
}
