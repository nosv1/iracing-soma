namespace Soma.App;

/// <summary>Engineer lines rendered before their moment (his, 12-23: "when we know they need to be said, they should be at
/// that moment pre-rendered"). A line is rendered sentence by sentence (<see cref="Parts"/>), so one changed number costs its
/// own sentence and no more. One at a time on one thread; a sentence is kept after it's said, for a repeat.</summary>
internal sealed class LinesAhead : IDisposable
{
    /// <summary>Rule 3: sentences kept or waiting; past it the oldest goes.</summary>
    public const int MaxKept = 24;

    /// <summary>Rule 2: sentences in one line.</summary>
    public const int MaxParts = 8;

    private const int IdleWaitMs = 1000;

    /// <summary>A line due now waits this long for its sentence rendering ahead, then renders it itself (01-01: the wait had no
    /// limit, and a render that never finished held the engineer with it).</summary>
    public const int TakeLimitMs = 3000;

    private sealed class Part(string text)
    {
        public string Text { get; } = text;
        /// <summary>Its render has begun; under the lock.</summary>
        public bool Started { get; set; }
        /// <summary>The clip; null when the render failed.</summary>
        public TaskCompletionSource<byte[]?> Done { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
    }

    private readonly Func<string, byte[]> _render;
    private readonly Action _yield;
    private readonly Lock _lock = new();
    private readonly List<Part> _parts = []; // oldest first
    private readonly AutoResetEvent _added = new(initialState: false);
    private readonly Thread _thread;
    private volatile bool _stopping;

    /// <param name="render">Renders one sentence in the engineer's voice.</param>
    /// <param name="yield">Called before each render: waits while a line due now is rendering.</param>
    public LinesAhead(Func<string, byte[]> render, Action yield)
    {
        _render = render ?? throw new ArgumentNullException(nameof(render));
        _yield = yield ?? throw new ArgumentNullException(nameof(yield));
        _thread = new Thread(Run) { IsBackground = true, Priority = ThreadPriority.BelowNormal, Name = "lines ahead" };
        _thread.Start();
    }

    /// <summary>A line's sentences: each of its lines.</summary>
    public static IReadOnlyList<string> Parts(string line)
    {
        ArgumentNullException.ThrowIfNull(line);
        return line.Split('\n', MaxParts, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
    }

    /// <summary>Queues a sentence to render; nothing when it's here already.</summary>
    public void Prepare(string text)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(text);
        lock (_lock)
        {
            if (_parts.Exists(p => p.Text == text))
            {
                return;
            }
            Add(new Part(text));
        }
        _added.Set();
    }

    /// <summary>A sentence that had to be rendered when it was said, kept for a repeat.</summary>
    public void Keep(string text, byte[] clip)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(text);
        ArgumentNullException.ThrowIfNull(clip);
        var part = new Part(text) { Started = true };
        part.Done.SetResult(clip);
        lock (_lock)
        {
            _parts.RemoveAll(p => p.Text == text);
            Add(part);
        }
    }

    /// <summary>The sentence's clip, waiting for one that's rendering now. Null: not here, not begun (sooner rendered by
    /// the caller than waited for behind others) or failed.</summary>
    public byte[]? Take(string text)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(text);
        Part? part;
        lock (_lock)
        {
            part = _parts.Find(p => p.Text == text);
            if (part is { Started: false })
            {
                _parts.Remove(part);
                return null;
            }
        }
        if (part is null)
        {
            return null;
        }
        if (!part.Done.Task.Wait(TakeLimitMs))
        {
            Log.Info($"line rendering ahead not ready in {TakeLimitMs / 1000} s, rendered when said: {text}");
            return null;
        }
        return part.Done.Task.Result;
    }

    /// <summary>Forgets everything: the voice or its speed changed.</summary>
    public void Clear()
    {
        lock (_lock)
        {
            _parts.Clear();
        }
    }

    public void Dispose()
    {
        _stopping = true;
        _added.Set();
        if (_thread.Join(TimeSpan.FromSeconds(5)))
        {
            _added.Dispose();
        }
        else
        {
            Log.Info("lines ahead thread did not stop in 5 s");
        }
    }

    /// <summary>Under the lock.</summary>
    private void Add(Part part)
    {
        if (_parts.Count >= MaxKept)
        {
            _parts.RemoveAt(0);
        }
        _parts.Add(part);
    }

    private Part? Next()
    {
        lock (_lock)
        {
            Part? next = _parts.Find(p => !p.Started);
            if (next is not null)
            {
                next.Started = true;
            }
            return next;
        }
    }

    private void Run()
    {
        while (!_stopping)
        {
            _added.WaitOne(IdleWaitMs);
            for (int i = 0; i < MaxKept && !_stopping; i++)
            {
                _yield(); // before it's claimed: a line due now never waits on one that's waiting for it
                if (Next() is not { } part)
                {
                    break;
                }
                RenderPart(part);
            }
        }
    }

    private void RenderPart(Part part)
    {
        byte[]? clip = null;
        try
        {
            clip = _render(part.Text);
        }
        catch (Exception e) when (e is InvalidOperationException or ArgumentException or OutOfMemoryException or Microsoft.ML.OnnxRuntime.OnnxRuntimeException)
        {
            Log.Error($"line not rendered ahead; rendered when said: {part.Text}", e);
            lock (_lock)
            {
                _parts.Remove(part);
            }
        }
        finally
        {
            part.Done.SetResult(clip); // always: Take may be waiting
        }
    }
}
