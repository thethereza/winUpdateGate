using System.Collections.ObjectModel;
using WinUpdateGate.Core;

namespace WinUpdateGate.ViewModels;
// No Windows API calls: safe to construct in the Visual Studio designer.
public sealed class UpdatesViewModel
{
    public List<UpdateRow> Rows { get; } = [];
    public ObservableCollection<UpdateRow> Items { get; } = [];

    public UpdatesViewModel() : this(true)
    {
    }

    public UpdatesViewModel(bool sampleData)
    {
        if (sampleData)
            Rows.AddRange(Samples());
        ApplyFilter("");
    }

    public void ApplyFilter(string text, string category = "All categories")
    {
        Items.Clear();
        foreach (var row in Rows.Where(x => x.Title.Contains(text, StringComparison.OrdinalIgnoreCase) && (category == "All categories" || x.Category == category)))
            Items.Add(row);
    }

    public bool? VisibleSelectionState => Items.Count == 0 ? false : Items.All(x => x.Selected) ? true : Items.Any(x => x.Selected) ? null : false;

    public void SetVisibleSelection(bool selected)
    {
        foreach (var row in Items)
            row.Selected = selected;
    }

    public static List<UpdateRow> Samples() => [new()
    {
        Title = "Cumulative security update for Windows",
        Category = "Security",
        Size = "684 MB",
        State = "Available"
    }, new()
    {
        Title = "Security update for Microsoft .NET",
        Category = "Software",
        Size = "54 MB",
        State = "Available"
    }, new()
    {
        Title = "MSI Software Component Interface",
        Category = "Driver",
        Size = "142 KB",
        State = "Hidden",
        Hidden = true
    }

    ];
}
