namespace WinUpdateGate.Core;
public sealed record Request(string Operation, List<UpdateRow>? Updates = null, bool AllowUnblock = false, string? Time = null, int Version = 1);
