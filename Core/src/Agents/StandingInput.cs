namespace Markwardt.AutoSystem;

/// <summary>Input of the standing_requests tool.</summary>
/// <param name="Action">add, list or remove.</param>
/// <param name="Request">For add: what you are to be asked, complete enough to be understood on its own.</param>
/// <param name="Trigger">For add: when, such as every 2h, in 20m (a reminder, once), at 2026-12-31 15:30 (once), daily 03:00, weekly sun 03:00, boot, service-failed, disk-low 10, drive-added LABEL or file-changes /path.</param>
/// <param name="Id">For remove: the number of the standing request.</param>
public sealed record StandingInput(string Action, string? Request = null, string? Trigger = null, int? Id = null);
