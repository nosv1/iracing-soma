using System.Net;
using System.Text;
using System.Text.Json;

namespace Soma.App;

/// <summary>The settings page at http://localhost:5317/ while Soma runs. Changes apply live.</summary>
internal sealed class WebUi : IDisposable
{
    public const string Url = "http://localhost:5317/";

    /// <summary>Rule 3: a request body bigger than this is refused.</summary>
    private const int MaxBodyBytes = 64 * 1024;

    private static readonly FactInfo[] Catalog =
    [
        new("caughtCall", "Caught call", "Caught P5 by 0.4 seconds, gap 1.3", true, [Moment.Spot1, Moment.Spot2]),
        new("slowestAhead", "Slowest car ahead", "Slowest ahead is P3, 0.2 quicker (laps you caught nobody; quiet after 3 such laps)", true, [Moment.Spot1, Moment.Spot2]),
        new("raceMilestone", "Race milestones", "15 minutes left, 25 laps to go, 5 laps to go, Last lap", true, [Moment.Spot1, Moment.Spot2]),
        new("fastestBehind", "Fastest car behind", "P5 gained 0.4, 1.8 behind (or: Fastest behind is P5, 0.2 slower)", true, [Moment.Spot1, Moment.Spot2]),
        new("gapAhead", "Gap to the car ahead", "Gap to P4 is 0.9 seconds (the fallback when Slowest car ahead is off)", true, [Moment.Spot1, Moment.Spot2]),
        new("flags", "Flags", "Green, Yellow, White flag, Debris, Meatball...", true, [Moment.OnChange]),
        new("spotIntro", "Where the spots are", "Radio call 1, Radio call 2 as you pass the spots, first lap of practice and qualifying", true, [Moment.OnChange]),
        new("qualifyingResult", "Qualifying result", "P6, 3.5 off P1, 1.2 off P4 for iRating; then Down to P7 as results come in", true, [Moment.OnChange]),
        new("lappedComing", "Car lapping you", "P1 lapping you, 5 seconds back ... 3 seconds ... 1 second", true, [Moment.OnChange]),
        new("pitStop", "Pit repairs", "Repairs 6 minutes 33, optional 2 minutes 12 ... 1 minute, 30 seconds ... Required repairs done", true, [Moment.OnChange]),
        new("tyres", "Tyres vs track", "Track is moderately wet and you're on dry tyres (on change, getting in, each lap)", true, [Moment.OnChange]),
        new("positionGained", "After a pass", "Gap to P4 is 2.0 seconds, their last lap was a 1:30.2, plus 14 iRating available (once 0.5 s clear of the car passed)", true, [Moment.OnChange]),
        new("incidents", "Incidents", "2x, 6 total. 11 to the penalty, over budget by 2", true, [Moment.OnChange]),
        new("sessionTiming", "Session timing", "Gridding has started, 1 minute until gridding closes, 30 seconds ... 3, 2, 1; 5 minutes left in practice", true, [Moment.OnChange]),
        new("familiarDrivers", "Drivers you've raced", "You've raced 3 of these drivers before: Smith twice, ...", true, [Moment.Joining]),
        new("paceCar", "Pace car", "Pace car is rolling, Pace car in the pits", true, [Moment.OnChange]),
        new("somaReady", "Soma ready", "Said once when Soma starts", true, [Moment.OnChange]),
        new("connected", "Connected", "Said when iRacing connects", true, [Moment.OnChange]),
        new("sessionChanged", "Session changed", "Practice to qualifying, server switch", true, [Moment.OnChange]),
        new("iRatingLine", "iRating line", "P15 or better gains iRating (estimate, your class; races only)", true, [Moment.Joining, Moment.RaceStart]),
        new("strengthOfField", "Strength of field", "Strength of field 1893. You're 15th of 30 by iRating (races only)", true, [Moment.Joining, Moment.RaceStart]),
        new("fastCarComing", "Fast car coming through", "P2 is 1.5 s a lap quicker, 12 s back (backlog)", false, [Moment.OnChange, Moment.WhenAsked]),
    ];

    private readonly HttpListener _listener = new();
    private readonly SettingsStore _settings;
    private readonly Func<object> _status;
    private readonly Action<string> _preview;
    private readonly Action _requestStop;
    private readonly TrackMaps _maps;
    /// <summary>Environment.TickCount64 of the last page poll (/api/state); 0 = none yet.</summary>
    private long _lastPageMs;

    /// <summary>A closed window gets this long for a page to come back (a reload) before Soma stops.</summary>
    public const int CloseGraceMs = 5000;

    /// <summary>Soma is stopping because its window closed (not a stop request or Ctrl+C).</summary>
    public bool ClosedByWindow { get; private set; }

    /// <summary>Milliseconds since a page last asked for the state; null if none has.</summary>
    public long? MsSinceLastPage =>
        Volatile.Read(ref _lastPageMs) is var last and > 0 ? Environment.TickCount64 - last : null;
    private readonly string _pagePath;
    private readonly Task _loop;
    private readonly CancellationTokenSource _stop = new();

    public WebUi(SettingsStore settings, Func<object> status, Action<string> preview, Action stop, TrackMaps maps)
    {
        _settings = settings ?? throw new ArgumentNullException(nameof(settings));
        _status = status ?? throw new ArgumentNullException(nameof(status));
        _preview = preview ?? throw new ArgumentNullException(nameof(preview));
        _requestStop = stop ?? throw new ArgumentNullException(nameof(stop));
        _maps = maps ?? throw new ArgumentNullException(nameof(maps));
        _pagePath = Path.Combine(AppContext.BaseDirectory, "ui", "settings.html");
        _listener.Prefixes.Add(Url);
        _listener.Start();
        _loop = Task.Run(() => Serve(_stop.Token));
    }

    public void Dispose()
    {
        _stop.Cancel();
        _listener.Stop();
        try
        {
            _loop.Wait(TimeSpan.FromSeconds(2));
        }
        catch (AggregateException)
        {
            // the listener's stop ends the pending accept with an exception; nothing to do
        }
        _listener.Close();
        _stop.Dispose();
    }

    private async Task Serve(CancellationToken stop)
    {
        while (!stop.IsCancellationRequested)
        {
            HttpListenerContext context;
            try
            {
                context = await _listener.GetContextAsync().WaitAsync(stop).ConfigureAwait(false);
            }
            catch (Exception e) when (e is HttpListenerException or OperationCanceledException or ObjectDisposedException)
            {
                return;
            }
            try
            {
                Handle(context);
            }
            catch (Exception e) when (e is JsonException or ArgumentException or IOException or HttpListenerException
                or KeyNotFoundException or InvalidOperationException)
            {
                Log.Error($"settings page: {context.Request.HttpMethod} {context.Request.Url?.AbsolutePath}", e);
                Respond(context, 400, "text/plain", e.Message);
            }
        }
    }

    private void Handle(HttpListenerContext context)
    {
        string path = context.Request.Url?.AbsolutePath ?? "/";
        if (context.Request.HttpMethod != "POST")
        {
            HandleGet(context, path);
        }
        else if (IsJson(context.Request))
        {
            HandlePost(context, path);
        }
        else
        {
            // Every POST is JSON: a page on another site can't send that without a preflight the
            // listener never answers, so it can't change settings or stop Soma.
            Respond(context, 415, "text/plain", "JSON only");
        }
    }

    private void HandleGet(HttpListenerContext context, string path)
    {
        switch (path)
        {
            case "/":
                Respond(context, 200, "text/html; charset=utf-8", File.ReadAllText(_pagePath));
                break;
            // The installed app's name and icon; fixed names only, nothing from the request reaches the disk.
            case "/manifest.webmanifest":
                RespondFile(context, "application/manifest+json", "manifest.webmanifest");
                break;
            case "/icon-192.png":
                RespondFile(context, "image/png", "icon-192.png");
                break;
            case "/icon-512.png":
                RespondFile(context, "image/png", "icon-512.png");
                break;
            case "/api/tracks":
                Respond(context, 200, "application/json", JsonSerializer.Serialize(
                    _maps.Known().Select(t => new { id = t.Id, name = t.Name }), SettingsStore.Json));
                break;
            case "/api/trackmap":
                int trackId = int.TryParse(context.Request.QueryString["id"], System.Globalization.NumberStyles.Integer,
                    System.Globalization.CultureInfo.InvariantCulture, out int id) ? id : 0;
                TrackMap? map = _maps.Get(trackId);
                Respond(context, map is null ? 404 : 200, "application/json", JsonSerializer.Serialize(map, SettingsStore.Json));
                break;
            case "/api/state":
                Volatile.Write(ref _lastPageMs, Environment.TickCount64);
                Respond(context, 200, "application/json", State());
                break;
            default:
                Respond(context, 404, "text/plain", "not found");
                break;
        }
    }

    private void HandlePost(HttpListenerContext context, string path)
    {
        switch (path)
        {
            case "/api/closing":
                Respond(context, 200, "application/json", "{}");
                StopIfNoPageReturns();
                break;
            case "/api/settings":
                SomaSettings next = JsonSerializer.Deserialize<SomaSettings>(ReadBody(context), SettingsStore.Json)
                    ?? throw new ArgumentException("empty settings");
                _settings.Update(next);
                Respond(context, 200, "application/json", State());
                break;
            // Stop Soma cleanly (recording flushed), for restarts from scripts.
            case "/api/stop":
                Respond(context, 200, "application/json", "{}");
                Log.Info("stop requested from the settings page");
                _requestStop();
                break;
            case "/api/tracks/scan":
                bool started = _maps.ScanInBackground();
                Respond(context, 202, "application/json", started ? "{\"started\":true}" : "{\"started\":false}");
                break;
            case "/api/preview":
                using (JsonDocument doc = JsonDocument.Parse(ReadBody(context)))
                {
                    _preview(doc.RootElement.GetProperty("voice").GetString() ?? throw new ArgumentException("no voice"));
                }
                Respond(context, 200, "application/json", "{}");
                break;
            default:
                Respond(context, 404, "text/plain", "not found");
                break;
        }
    }

    /// <summary>The window is closing (Chris, 12-08: the X closes Soma). A reload sends this too,
    /// so stop only if no page asks for the state within <see cref="CloseGraceMs"/>.</summary>
    private void StopIfNoPageReturns()
    {
        long closedAt = Environment.TickCount64;
        _ = Task.Delay(CloseGraceMs).ContinueWith(_ =>
        {
            if (Volatile.Read(ref _lastPageMs) < closedAt)
            {
                Log.Info("settings window closed");
                ClosedByWindow = true;
                _requestStop();
            }
        }, TaskScheduler.Default);
    }

    private string State() => JsonSerializer.Serialize(new
    {
        settings = _settings.Current,
        voices = VoiceBank.EnglishVoices(),
        facts = Catalog,
        status = _status(),
        scanningTracks = _maps.Scanning,
    }, SettingsStore.Json);

    private static string ReadBody(HttpListenerContext context)
    {
        if (context.Request.ContentLength64 > MaxBodyBytes)
        {
            throw new ArgumentException($"request over {MaxBodyBytes} bytes");
        }
        using var reader = new StreamReader(context.Request.InputStream, Encoding.UTF8);
        return reader.ReadToEnd();
    }

    private static void Respond(HttpListenerContext context, int code, string type, string body) =>
        Respond(context, code, type, Encoding.UTF8.GetBytes(body));

    private static bool IsJson(HttpListenerRequest request) =>
        request.ContentType?.StartsWith("application/json", StringComparison.OrdinalIgnoreCase) == true;

    private static void RespondFile(HttpListenerContext context, string type, string name) =>
        Respond(context, 200, type, File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "ui", name)));

    private static void Respond(HttpListenerContext context, int code, string type, byte[] bytes)
    {
        context.Response.StatusCode = code;
        context.Response.ContentType = type;
        context.Response.Headers["Cache-Control"] = "no-store";
        context.Response.ContentLength64 = bytes.Length;
        context.Response.OutputStream.Write(bytes);
        context.Response.Close();
    }

    private sealed record FactInfo(string Key, string Label, string Example, bool Built, Moment[] Moments);
}
