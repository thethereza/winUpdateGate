namespace WinUpdateGate.Core;
public static class UpdateSelection
{
    public static void Validate(IReadOnlyCollection<UpdateRow>? selected, IReadOnlyCollection<UpdateRow> available)
    {
        if (selected is null || selected.Count == 0)
            throw new InvalidOperationException("Select at least one update.");
        if (selected.Count > 500 || selected.Any(x => string.IsNullOrWhiteSpace(x.Id) || x.Revision < 0))
            throw new InvalidOperationException("Invalid update selection.");
        if (selected.Select(x => (x.Id, x.Revision)).Distinct().Count() != selected.Count)
            throw new InvalidOperationException("The selection contains duplicate updates.");
        if (selected.Any(x => !available.Any(a => a.Id == x.Id && a.Revision == x.Revision)))
            throw new InvalidOperationException("The selection changed or an update is already installed. Refresh before continuing.");
    }
}
