namespace Markwardt.ControlScript;

/// <summary>
/// The <c>System</c> namespace.
/// </summary>
/// <param name="accessor">Finds the calling instance.</param>
/// <param name="probe">Reads machine facts.</param>
/// <param name="session">Controls the session and power.</param>
/// <param name="opener">Opens files and URLs.</param>
/// <param name="signals">Sends signals.</param>
/// <param name="folders">The runtime folders.</param>
/// <param name="clock">The clock, for polling streams.</param>
internal sealed class SystemLibrary(IInstanceContextAccessor accessor, ISystemProbe probe, ISessionControl session, IDesktopOpener opener, ISignalSender signals, IRuntimeFolders folders, IClock clock) : IBuiltinLibrary
{
    private readonly TimeSpan batteryInterval = TimeSpan.FromSeconds(5);

    private ScriptValue BatteryChanges()
    {
        string? last = null;
        bool first = true;
        return new StreamHandle(async cancellation =>
        {
            while (true)
            {
                ScriptValue battery = await probe.Battery(cancellation);
                string signature = battery is RecordValue record ? record.Describe() : string.Empty;
                if (first)
                {
                    first = false;
                    last = signature;
                }
                else if (signature != last && battery is RecordValue)
                {
                    last = signature;
                    return battery;
                }

                last = signature;
                await clock.Sleep(batteryInterval, cancellation);
            }
        }, () => ValueTask.CompletedTask);
    }

    private string Target(string target, IInstanceContext context)
    {
        if (Uri.TryCreate(target, UriKind.Absolute, out Uri? url) && url.Scheme is "http" or "https" or "mailto" or "ftp")
        {
            return target;
        }

        string path = Path.GetFullPath(target, context.WorkingDirectory);
        return Path.Exists(path) ? path : throw ScriptException.NotFoundError($"'{target}' is neither a URL nor an existing file");
    }

    /// <inheritdoc />
    public void Register(IBuiltinRegistry registry)
    {
        string owner = "System";
        registry.Register(HostRecords.SystemInformation);
        registry.Register(HostRecords.MemoryInformation);
        registry.Register(HostRecords.DiskInformation);
        registry.Register(HostRecords.ProcessInformation);
        registry.Register(HostRecords.BatteryInformation);
        registry.Register(HostRecords.NetworkInterfaceInformation);
        registry.Constant(owner, "Platform", "The operating system.", BuiltinEnumerations.Find("Platform")!.Member("Linux"));
        registry.Constant(owner, "Architecture", "The processor architecture.", BuiltinEnumerations.Find("Architecture")!.Member(RuntimeInformation.OSArchitecture == Architecture.Arm64 ? "Arm64" : "X64"));
        registry.Constant(owner, "HomeDirectory", "The user's home directory.", folders.HomeDirectory);
        registry.Constant(owner, "UserName", "The user's login name.", Environment.UserName);
        registry.Constant(owner, "HostName", "The machine's host name.", Environment.MachineName);
        registry.Constant(owner, "ProcessorCount", "The number of logical processors.", Environment.ProcessorCount);
        registry.FunctionSlot(owner, "WorkingDirectory()", "The instance's working directory.", _ => accessor.Current.WorkingDirectory);
        registry.FunctionTaskSlot(owner, "Information()", "A SystemInformation record.", async (_, cancellation) => await probe.Information(cancellation), true);
        registry.FunctionTaskSlot(owner, "Memory()", "A MemoryInformation record.", async (_, cancellation) => await probe.Memory(cancellation), true);
        registry.FunctionTaskSlot(owner, "ProcessorUsage()", "The fraction of processor time used since the previous call.", async (_, cancellation) => await probe.ProcessorUsage(cancellation), true);
        registry.FunctionTaskSlot(owner, "Disks()", "A list of DiskInformation records.", async (_, cancellation) => await probe.Disks(cancellation), true);
        registry.FunctionTaskSlot(owner, "Processes()", "A list of ProcessInformation records.", async (_, cancellation) =>
        {
            accessor.Current.Permissions.Require("ReadProcesses", "Listing processes");
            return await probe.Processes(cancellation);
        }, true, "ReadProcesses");
        registry.FunctionSlot(owner, "SendSignal(processId, signalToSend = Signal.Terminate)", "Sends a signal to a process the user may signal.", arguments =>
        {
            accessor.Current.Permissions.Require("Shell", "Sending a signal");
            int processId = checked((int)arguments.Integer(0));
            if (processId <= 0)
            {
                throw ScriptException.ValueError("The process id must be positive");
            }

            return signals.Send(processId, signals.Number(arguments.Member(1, BuiltinEnumerations.Find("Signal")!))) ? NullValue.Instance : throw ScriptException.ProcessError($"Cannot signal process {processId}: it does not exist or belongs to another user");
        }, "Shell");
        registry.FunctionTaskSlot(owner, "Battery()", "A BatteryInformation record, or null when there is no battery.", async (_, cancellation) => await probe.Battery(cancellation), true);
        registry.FunctionTaskSlot(owner, "NetworkInterfaces()", "A list of NetworkInterfaceInformation records.", async (_, cancellation) => await probe.NetworkInterfaces(cancellation), true);
        registry.FunctionSlot(owner, "BatteryChanges()", "A Stream of BatteryInformation records, one whenever it changes.", _ => BatteryChanges());
        registry.FunctionTaskSlot(owner, "Lock()", "Locks the session.", async (_, cancellation) =>
        {
            accessor.Current.Permissions.Require("Power", "Locking the session");
            await session.Lock(cancellation);
            return NullValue.Instance;
        }, true, "Power");
        registry.FunctionTaskSlot(owner, "Suspend()", "Suspends the machine.", async (_, cancellation) =>
        {
            accessor.Current.Permissions.Require("Power", "Suspending the machine");
            await session.Suspend(cancellation);
            return NullValue.Instance;
        }, true, "Power");
        registry.FunctionTaskSlot(owner, "PowerOff()", "Powers the machine off.", async (_, cancellation) =>
        {
            accessor.Current.Permissions.Require("Power", "Powering off the machine");
            await session.PowerOff(cancellation);
            return NullValue.Instance;
        }, true, "Power");
        registry.FunctionTaskSlot(owner, "Reboot()", "Reboots the machine.", async (_, cancellation) =>
        {
            accessor.Current.Permissions.Require("Power", "Rebooting the machine");
            await session.Reboot(cancellation);
            return NullValue.Instance;
        }, true, "Power");
        registry.FunctionTaskSlot(owner, "Open(target)", "Opens a file or URL with the default application.", async (arguments, cancellation) =>
        {
            IInstanceContext context = accessor.Current;
            context.Permissions.Require("Shell", "Opening a target");
            await opener.Open(Target(arguments.Text(0), context), cancellation);
            return NullValue.Instance;
        }, true, "Shell");
    }
}
