namespace Markwardt.AutoSystem.Service;

/// <summary>Gives the agent its standing requests when their time or event has come.</summary>
internal interface IStandingRunner
{
    /// <summary>Looks at every standing request once and starts those that are due.</summary>
    /// <param name="cancellation">Cancels the call.</param>
    Task Tick(CancellationToken cancellation = default);
}

/// <inheritdoc />
internal sealed class StandingRunner(IStandingRequests requests, IAgentService service, ISystemWatch watch, TimeProvider clock) : IStandingRunner
{
    private readonly Dictionary<int, string> changing = [];

    /// <inheritdoc />
    public async Task Tick(CancellationToken cancellation = default)
    {
        foreach (StandingRequest request in await requests.List(cancellation))
        {
            if (!request.Enabled || (request.LastSession is string last && service.IsWorking(last)))
            {
                continue;
            }

            Trigger trigger;
            try
            {
                trigger = Trigger.Parse(request.Trigger);
            }
            catch (ArgumentException)
            {
                continue;
            }

            (string? reason, string? seen) = await Look(request, trigger, cancellation);
            if (reason is null)
            {
                if (seen != request.Seen)
                {
                    await requests.Change(request.Id, current => current with { Seen = seen }, cancellation);
                }

                continue;
            }

            bool started = await Run(request, reason, seen, cancellation);
            if (trigger.Kind == TriggerKind.Once)
            {
                // A reminder that could not be started is kept, switched off, so that it is not tried every few seconds and is not lost.
                if (started)
                {
                    await requests.Remove(request.Id, cancellation);
                }
                else
                {
                    await requests.Change(request.Id, current => current with { Enabled = false }, cancellation);
                }
            }
        }
    }

    private async Task<(string? Reason, string? Seen)> Look(StandingRequest request, Trigger trigger, CancellationToken cancellation)
    {
        DateTimeOffset now = clock.GetUtcNow();
        DateTimeOffset since = request.LastRun ?? request.Added;
        switch (trigger.Kind)
        {
            case TriggerKind.Every:
                return (now - since >= trigger.Interval ? "its time has come" : null, request.Seen);
            case TriggerKind.Once:
                DateTimeOffset due = trigger.Moment is DateTime moment
                    ? new DateTimeOffset(moment, clock.LocalTimeZone.GetUtcOffset(moment))
                    : request.Added + trigger.Interval;
                return (due <= now ? "its time has come" : null, request.Seen);
            case TriggerKind.Daily:
            case TriggerKind.Weekly:
                return (Next(trigger, since) <= now ? "its time has come" : null, request.Seen);
            case TriggerKind.Boot:
                string boot = watch.BootId;
                return (request.Seen is not null && request.Seen != boot ? "the computer started" : null, boot);
            case TriggerKind.ServiceFailed:
                IReadOnlyList<string> failed = await watch.FailedUnits(cancellation);
                string[] fresh = request.Seen is null ? [] : [.. failed.Except(request.Seen.Split(' '))];
                return (fresh.Length > 0 ? "these services failed: " + string.Join(", ", fresh) : null, string.Join(' ', failed));
            case TriggerKind.DiskLow:
                int free = watch.FreePercent();
                bool low = free < trigger.Percent;
                return (low && request.Seen != "low" ? $"only {free}% of the disk is free" : null, low ? "low" : "enough");
            case TriggerKind.DriveAdded:
                IReadOnlyList<string> drives = watch.Drives();
                string[] added = request.Seen is null ? [] : [.. drives.Except(request.Seen.Split('\n')).Where(drive => trigger.Argument.Length == 0 || drive == trigger.Argument)];
                return (added.Length > 0 ? "a drive was plugged in: " + string.Join(", ", added) : null, string.Join('\n', drives));
            default:
                string stamp = watch.Stamp(trigger.Argument);
                if (request.Seen is null || stamp == request.Seen)
                {
                    changing.Remove(request.Id);
                    return (null, stamp);
                }

                // What is still being written is waited for.
                if (!changing.TryGetValue(request.Id, out string? before) || before != stamp)
                {
                    changing[request.Id] = stamp;
                    return (null, request.Seen);
                }

                changing.Remove(request.Id);
                return ($"{trigger.Argument} changed", stamp);
        }
    }

    private DateTimeOffset Next(Trigger trigger, DateTimeOffset since)
    {
        TimeZoneInfo zone = clock.LocalTimeZone;
        DateTime local = TimeZoneInfo.ConvertTime(since, zone).DateTime;
        DateTime next = local.Date + trigger.Time.ToTimeSpan();
        while (next <= local || (trigger.Kind == TriggerKind.Weekly && next.DayOfWeek != trigger.Day))
        {
            next = next.AddDays(1);
        }

        return new DateTimeOffset(next, zone.GetUtcOffset(next));
    }

    private async Task<bool> Run(StandingRequest request, string reason, string? seen, CancellationToken cancellation)
    {
        // Recorded first: when it cannot be, as on a full disk, nothing is started, and so nothing is started again every few seconds.
        await requests.Change(request.Id, current => current with { LastRun = clock.GetUtcNow(), Seen = seen }, cancellation);
        string? session = null;
        bool started = false;
        try
        {
            session = await service.Create(cancellation: cancellation);
            string name = "Standing: " + request.Request.ReplaceLineEndings(" ");
            await service.Rename(session, name.Length > 36 ? name[..36] + "..." : name, cancellation);
            await service.Send(session, request.Request, $"This is standing request number {request.Id} ({request.Trigger}), which the user arranged earlier; it runs now because {reason}. The user may not be watching. This was added by the system; the user did not write it.", cancellation: cancellation);
            started = true;
        }
        catch (Exception exception) when (exception is AgentServiceException or IOException or UnauthorizedAccessException)
        {
            Console.Error.WriteLine($"Standing request {request.Id} could not run: {exception.Message}");
        }

        await requests.Change(request.Id, current => current with { LastSession = session }, cancellation);
        return started;
    }
}
