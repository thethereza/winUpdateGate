namespace WinUpdateGate.Core;
public sealed record Reply(bool Success, string Message, List<UpdateRow>? Updates = null, bool CanRetryUnblocked = false, int Version = 1);
