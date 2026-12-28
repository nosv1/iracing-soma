using SharpGen.Runtime;
using Vortice.DirectInput;

namespace Soma.App;

/// <summary>The buttons held on every game controller (his, 12-27: the question key is on the wheel, one button or several
/// together). DirectInput in the background, so they count while iRacing has the focus, and all 128 of a wheel base's
/// buttons (Windows' older joystick calls see 32). Polled at 50 Hz on its own thread; controllers looked for again every
/// 5 s while one has been lost or none was found.</summary>
internal sealed class WheelInput : IDisposable
{
    public const int MaxDevices = 8;
    private const int PollMs = 20;
    private const long RescanMs = 5000;

    private readonly Lock _lock = new();
    private readonly CancellationTokenSource _stop = new();
    private readonly Thread _thread;
    private WheelButton[] _held = [];
    private ChordCapture? _capture;
    private long _captureUntilMs;

    public WheelInput()
    {
        _thread = new Thread(Run) { IsBackground = true, Name = "wheel buttons" };
        _thread.Start();
    }

    /// <summary>A key set on the page: the buttons, held together and let go.</summary>
    public event Action<WheelButton[]>? Captured;

    /// <summary>Every button held now, on every controller.</summary>
    public IReadOnlyCollection<WheelButton> Held
    {
        get { lock (_lock) { return _held; } }
    }

    /// <summary>True while the page waits for the buttons of a new key.</summary>
    public bool Capturing
    {
        get { lock (_lock) { return _capture is not null; } }
    }

    /// <summary>The next buttons held and let go, within <paramref name="forMs"/>, become the key (<see cref="Captured"/>).</summary>
    public void BeginCapture(int forMs)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(forMs);
        lock (_lock)
        {
            _capture = new ChordCapture();
            _captureUntilMs = Environment.TickCount64 + forMs;
        }
    }

    public void Dispose()
    {
        _stop.Cancel();
        _thread.Join(TimeSpan.FromSeconds(2));
        _stop.Dispose();
    }

    private void Run()
    {
        try
        {
            using IDirectInput8 input = DInput.DirectInput8Create();
            var devices = new List<Controller>(MaxDevices);
            bool lost = true;
            long scannedAt = long.MinValue / 2;
            string seen = "";
            while (!_stop.IsCancellationRequested) // the app's life; one read of each controller a pass
            {
                if (lost && Environment.TickCount64 - scannedAt >= RescanMs)
                {
                    Close(devices);
                    Open(input, devices);
                    scannedAt = Environment.TickCount64;
                    string now = devices.Count == 0 ? "none found" : string.Join(", ", devices.Select(d => $"{d.Name} ({d.Buttons} buttons)"));
                    if (now != seen)
                    {
                        Log.Info($"wheel buttons: {now}"); // once per change, not every scan
                        seen = now;
                    }
                }
                List<WheelButton> held = Read(devices, out lost);
                Publish(held);
                _stop.Token.WaitHandle.WaitOne(PollMs);
            }
            Close(devices);
        }
        catch (SharpGenException e)
        {
            Log.Error("wheel buttons not read: no question key this run", e);
        }
    }

    private static void Open(IDirectInput8 input, List<Controller> devices)
    {
        foreach (DeviceInstance found in input.GetDevices(DeviceClass.GameControl, DeviceEnumerationFlags.AttachedOnly).Take(MaxDevices))
        {
            IDirectInputDevice8? device = null;
            try
            {
                device = input.CreateDevice(found.InstanceGuid);
                device.SetDataFormat<RawJoystickState>();
                device.SetCooperativeLevel(IntPtr.Zero, CooperativeLevel.Background | CooperativeLevel.NonExclusive);
                int buttons = device.Capabilities.ButtonCount;
                if (buttons == 0)
                {
                    device.Dispose(); // pedals: nothing to press
                    continue;
                }
                device.Acquire();
                devices.Add(new Controller(device, found.InstanceGuid.ToString(), found.ProductName.Trim(), buttons));
            }
            catch (SharpGenException)
            {
                device?.Dispose(); // taken or gone: the next scan tries again, and the device list in the log shows it missing
            }
        }
    }

    /// <summary>Every button held now; <paramref name="lost"/> when a controller stopped answering (unplugged).</summary>
    private static List<WheelButton> Read(List<Controller> devices, out bool lost)
    {
        lost = devices.Count == 0;
        var held = new List<WheelButton>();
        foreach (Controller c in devices)
        {
            try
            {
                c.Device.Poll();
                bool[] buttons = c.Device.GetCurrentJoystickState().Buttons;
                for (int i = 0; i < buttons.Length && i < WheelButton.MaxButton; i++)
                {
                    if (buttons[i])
                    {
                        held.Add(new WheelButton(c.Id, i + 1) { Name = c.Name });
                    }
                }
            }
            catch (SharpGenException)
            {
                lost = true; // unplugged or taken: looked for again at the next scan
            }
        }
        return held;
    }

    private void Publish(List<WheelButton> held)
    {
        WheelButton[]? key = null;
        lock (_lock)
        {
            _held = [.. held];
            if (_capture is not null)
            {
                key = _capture.Update(_held);
                if (key is not null || Environment.TickCount64 > _captureUntilMs)
                {
                    _capture = null;
                }
            }
        }
        if (key is not null)
        {
            Log.Info($"question key set: {string.Join(" + ", key.Select(b => $"{b.Name} {b.Button}"))}");
            Captured?.Invoke(key);
        }
    }

    private static void Close(List<Controller> devices)
    {
        foreach (Controller c in devices)
        {
            c.Device.Dispose();
        }
        devices.Clear();
    }

    private sealed record Controller(IDirectInputDevice8 Device, string Id, string Name, int Buttons);
}
