namespace NetSentinel.Models;

/// <summary>
/// A target after input parsing. <see cref="AssignedName"/> keeps a user supplied
/// hostname so results can display it before reverse DNS is attempted.
/// </summary>
public sealed record ScanTarget(string Address, string? AssignedName = null);
