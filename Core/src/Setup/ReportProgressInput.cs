namespace Markwardt.AutoSystem;

/// <summary>Input of the report_progress tool.</summary>
/// <param name="PercentDone">How much of the current setup step is done, from 0 to 100.</param>
/// <param name="Activity">What you are doing now, in a few words.</param>
public sealed record ReportProgressInput(int PercentDone, string Activity);
