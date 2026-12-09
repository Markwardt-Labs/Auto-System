namespace Markwardt.ControlScript;

/// <summary>
/// Reduces what a crash or a debugger of the same user can read from the runtime process.
/// </summary>
internal interface IProcessHardening
{
    /// <summary>
    /// Disables core dumps and marks the process non-dumpable.
    /// </summary>
    /// <returns>Whether both settings were applied.</returns>
    bool Apply();
}

/// <inheritdoc />
internal sealed class ProcessHardening : IProcessHardening
{
    [DllImport("libc", EntryPoint = "prctl")]
    private static extern int NativeControl(int option, ulong first, ulong second, ulong third, ulong fourth);

    [DllImport("libc", EntryPoint = "setrlimit")]
    private static extern int NativeLimit(int resource, ref ResourceLimit limit);

    private readonly int setDumpable = 4;
    private readonly int coreLimit = 4;

    /// <summary>
    /// The <c>rlimit</c> structure of <c>setrlimit(2)</c>.
    /// </summary>
    [StructLayout(LayoutKind.Sequential)]
    private struct ResourceLimit
    {
        /// <summary>
        /// The soft limit.
        /// </summary>
        public ulong Current;
        /// <summary>
        /// The hard limit.
        /// </summary>
        public ulong Maximum;
    }

    /// <inheritdoc />
    public bool Apply()
    {
        try
        {
            bool dumpable = NativeControl(setDumpable, 0, 0, 0, 0) == 0;
            ResourceLimit none = default;
            bool limited = NativeLimit(coreLimit, ref none) == 0;
            return dumpable && limited;
        }
        catch (Exception exception) when (exception is DllNotFoundException or EntryPointNotFoundException)
        {
            return false;
        }
    }
}
