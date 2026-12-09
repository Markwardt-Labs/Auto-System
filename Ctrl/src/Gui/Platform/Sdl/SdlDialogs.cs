namespace Markwardt.ControlScript;

/// <summary>
/// Native dialogs through SDL. File choosers complete when SDL calls back while events are pumped, message boxes block the UI thread until answered.
/// </summary>
internal sealed class SdlDialogs : IPlatformDialogs
{
    private readonly List<SDL3.SDL.DialogFileCallback> callbacks = [];

    /// <inheritdoc />
    public async Task<IReadOnlyList<string>?> OpenFiles(FileDialogOptions options, CancellationToken cancellation = default)
    {
        SDL3.SDL.DialogFileFilter[] filters = ToFilters(options.Filters);
        try
        {
            return await Show(callback => SDL3.SDL.ShowOpenFileDialog(callback, 0, ParentHandle(options), filters, filters.Length, options.StartDirectory, options.AllowMultiple), cancellation);
        }
        finally
        {
            DisposeFilters(filters);
        }
    }

    /// <inheritdoc />
    public async Task<string?> SaveFile(FileDialogOptions options, CancellationToken cancellation = default)
    {
        SDL3.SDL.DialogFileFilter[] filters = ToFilters(options.Filters);
        string? location = options.StartDirectory is null ? options.FileName : Path.Combine(options.StartDirectory, options.FileName ?? string.Empty);
        try
        {
            return (await Show(callback => SDL3.SDL.ShowSaveFileDialog(callback, 0, ParentHandle(options), filters, filters.Length, location), cancellation))?.FirstOrDefault();
        }
        finally
        {
            DisposeFilters(filters);
        }
    }

    /// <inheritdoc />
    public async Task<string?> PickFolder(FileDialogOptions options, CancellationToken cancellation = default)
        => (await Show(callback => SDL3.SDL.ShowOpenFolderDialog(callback, 0, ParentHandle(options), options.StartDirectory, false), cancellation))?.FirstOrDefault();

    /// <inheritdoc />
    public Task<DialogButton> ShowMessage(MessageDialogOptions options, CancellationToken cancellation = default)
    {
        IReadOnlyList<DialogButton> buttons = options.Buttons.Count > 0 ? options.Buttons : [DialogButton.Okay];
        SDL3.SDL.MessageBoxButtonData[] data = [.. buttons.Select((button, index) => new SDL3.SDL.MessageBoxButtonData
        {
            ButtonID = index,
            Text = button == DialogButton.Okay ? "OK" : button.ToString(),
            Flags = (index == 0 ? SDL3.SDL.MessageBoxButtonFlags.ReturnkeyDefault : 0) | (index == buttons.Count - 1 && buttons.Count > 1 ? SDL3.SDL.MessageBoxButtonFlags.EscapekeyDefault : 0),
        })];
        int size = Marshal.SizeOf<SDL3.SDL.MessageBoxButtonData>();
        nint native = Marshal.AllocHGlobal(size * data.Length);
        try
        {
            for (int index = 0; index < data.Length; index++)
            {
                Marshal.StructureToPtr(data[index], native + (index * size), false);
            }

            SDL3.SDL.MessageBoxData box = new()
            {
                Flags = (options.IsError ? SDL3.SDL.MessageBoxFlags.Error : SDL3.SDL.MessageBoxFlags.Information) | SDL3.SDL.MessageBoxFlags.ButtonsLeftToRight,
                Window = ParentHandle(options.Parent),
                Title = options.Title ?? string.Empty,
                Message = options.Text,
                NumButtons = data.Length,
                Buttons = native,
            };
            bool shown = SDL3.SDL.ShowMessageBox(in box, out int pressed);
            return Task.FromResult(shown && pressed >= 0 && pressed < buttons.Count ? buttons[pressed] : buttons[^1]);
        }
        finally
        {
            for (int index = 0; index < data.Length; index++)
            {
                Marshal.DestroyStructure<SDL3.SDL.MessageBoxButtonData>(native + (index * size));
            }

            Marshal.FreeHGlobal(native);
        }
    }

    private nint ParentHandle(FileDialogOptions options)
        => ParentHandle(options.Parent);

    private nint ParentHandle(IPlatformWindow? parent)
        => parent is SdlPlatformWindow window ? window.Handle : 0;

    private SDL3.SDL.DialogFileFilter[] ToFilters(IReadOnlyList<FileDialogFilter> filters)
        => [.. filters.Select(filter => new SDL3.SDL.DialogFileFilter(filter.Name, string.Join(';', filter.Patterns.Select(pattern => pattern is "*" or "*.*" ? "*" : pattern.TrimStart('*').TrimStart('.')))))];

    private void DisposeFilters(SDL3.SDL.DialogFileFilter[] filters)
    {
        foreach (SDL3.SDL.DialogFileFilter filter in filters)
        {
            filter.Dispose();
        }
    }

    private async Task<IReadOnlyList<string>?> Show(Action<SDL3.SDL.DialogFileCallback> start, CancellationToken cancellation = default)
    {
        TaskCompletionSource<IReadOnlyList<string>?> completion = new(TaskCreationOptions.RunContinuationsAsynchronously);
        SDL3.SDL.DialogFileCallback callback = (userData, fileList, filter) =>
        {
            List<string> paths = [];
            if (fileList != 0)
            {
                for (int index = 0; ; index++)
                {
                    nint entry = Marshal.ReadIntPtr(fileList, index * nint.Size);
                    if (entry == 0)
                    {
                        break;
                    }

                    paths.Add(Marshal.PtrToStringUTF8(entry) ?? string.Empty);
                }
            }

            completion.TrySetResult(paths.Count == 0 ? null : paths);
        };
        lock (callbacks)
        {
            callbacks.Add(callback);
        }

        try
        {
            start(callback);
            using CancellationTokenRegistration registration = cancellation.Register(() => completion.TrySetCanceled(cancellation));
            return await completion.Task;
        }
        finally
        {
            lock (callbacks)
            {
                callbacks.Remove(callback);
            }
        }
    }
}
