namespace Markwardt.ControlScript.Tests;

internal sealed class SdlEventPusher(uint windowId) : IDisposable
{
    private readonly List<nint> allocations = [];

    public void Motion(double x, double y)
    {
        SDL3.SDL.Event sdlEvent = default;
        sdlEvent.Motion = new SDL3.SDL.MouseMotionEvent { Type = SDL3.SDL.EventType.MouseMotion, WindowID = windowId, X = (float)x, Y = (float)y };
        Push(sdlEvent);
    }

    public void Button(double x, double y, byte button, bool down, byte clicks = 1)
    {
        SDL3.SDL.Event sdlEvent = default;
        sdlEvent.Button = new SDL3.SDL.MouseButtonEvent { Type = down ? SDL3.SDL.EventType.MouseButtonDown : SDL3.SDL.EventType.MouseButtonUp, WindowID = windowId, Button = button, Down = down, Clicks = clicks, X = (float)x, Y = (float)y };
        Push(sdlEvent);
    }

    public void Click(double x, double y, byte button = 1, byte clicks = 1)
    {
        Motion(x, y);
        Button(x, y, button, true, clicks);
        Button(x, y, button, false, clicks);
    }

    public void Wheel(double x, double y, double deltaX, double deltaY)
    {
        SDL3.SDL.Event sdlEvent = default;
        sdlEvent.Wheel = new SDL3.SDL.MouseWheelEvent { Type = SDL3.SDL.EventType.MouseWheel, WindowID = windowId, X = (float)deltaX, Y = (float)deltaY, MouseX = (float)x, MouseY = (float)y };
        Push(sdlEvent);
    }

    public void Key(SDL3.SDL.Keycode key, SDL3.SDL.Keymod modifiers = SDL3.SDL.Keymod.None, bool down = true, bool repeat = false)
    {
        SDL3.SDL.Event sdlEvent = default;
        sdlEvent.Key = new SDL3.SDL.KeyboardEvent { Type = down ? SDL3.SDL.EventType.KeyDown : SDL3.SDL.EventType.KeyUp, WindowID = windowId, Key = key, Mod = modifiers, Down = down, Repeat = repeat };
        Push(sdlEvent);
    }

    public void Text(string text)
    {
        SDL3.SDL.Event sdlEvent = default;
        sdlEvent.Text = new SDL3.SDL.TextInputEvent { Type = SDL3.SDL.EventType.TextInput, WindowID = windowId, Text = Allocate(text) };
        Push(sdlEvent);
    }

    public void Composition(string text, int start, int length)
    {
        SDL3.SDL.Event sdlEvent = default;
        sdlEvent.Edit = new SDL3.SDL.TextEditingEvent { Type = SDL3.SDL.EventType.TextEditing, WindowID = windowId, Text = Allocate(text), Start = start, Length = length };
        Push(sdlEvent);
    }

    public void CloseRequest()
    {
        SDL3.SDL.Event sdlEvent = default;
        sdlEvent.Window = new SDL3.SDL.WindowEvent { Type = SDL3.SDL.EventType.WindowCloseRequested, WindowID = windowId };
        Push(sdlEvent);
    }

    public void Focus(bool gained)
    {
        SDL3.SDL.Event sdlEvent = default;
        sdlEvent.Window = new SDL3.SDL.WindowEvent { Type = gained ? SDL3.SDL.EventType.WindowFocusGained : SDL3.SDL.EventType.WindowFocusLost, WindowID = windowId };
        Push(sdlEvent);
    }

    public void DropFile(string path, double x, double y)
    {
        SDL3.SDL.Event begin = default;
        begin.Drop = new SDL3.SDL.DropEvent { Type = SDL3.SDL.EventType.DropBegin, WindowID = windowId };
        Push(begin);
        SDL3.SDL.Event file = default;
        file.Drop = new SDL3.SDL.DropEvent { Type = SDL3.SDL.EventType.DropFile, WindowID = windowId, X = (float)x, Y = (float)y, Data = Allocate(path) };
        Push(file);

        SDL3.SDL.Event complete = default;
        complete.Drop = new SDL3.SDL.DropEvent { Type = SDL3.SDL.EventType.DropComplete, WindowID = windowId };
        Push(complete);
    }

    public void Dispose()
    {
        foreach (nint allocation in allocations)
        {
            Marshal.FreeCoTaskMem(allocation);
        }

        allocations.Clear();
    }

    private nint Allocate(string text)
    {
        nint native = Marshal.StringToCoTaskMemUTF8(text);
        allocations.Add(native);
        return native;
    }

    private void Push(SDL3.SDL.Event sdlEvent)
    {
        if (!SDL3.SDL.PushEvent(ref sdlEvent))
        {
            throw new InvalidOperationException($"SDL refused the event: {SDL3.SDL.GetError()}");
        }
    }
}
