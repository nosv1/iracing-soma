using System.Security.Cryptography;

namespace Soma.App;

/// <summary>Whisper's small.en model, quantized to 8 bits (ggml q8_0), 264 MB, in voices/ beside Kokoro's (gitignored). On his
/// clips it heard as the full one did (34 of Motegi's 35 the same words, the other closer to his) a seventh faster (12-30). Kokoro's is put there by hand
/// (README); this one Soma fetches itself, once, from whisper.cpp's own copy on Hugging Face, on the hearing thread at start, so
/// a race never waits on it. Checked by size, and once downloaded by its SHA-256, before it's used.</summary>
internal static class WhisperModel
{
    public const string FileName = "ggml-small.en-q8_0.bin";
    public const string Url = "https://huggingface.co/ggerganov/whisper.cpp/resolve/main/ggml-small.en-q8_0.bin";

    /// <summary>Its size and SHA-256 as Hugging Face lists them (12-30).</summary>
    public const long Bytes = 264_477_561;
    public const string Sha256 = "67a179f608ea6114bd3fdb9060e762b588a3fb3bd00c4387971be4d177958067";

    /// <summary>Rule 2: the whole download; at 2 MB/s it takes 2 minutes.</summary>
    public static readonly TimeSpan Timeout = TimeSpan.FromMinutes(30);

    private const int BufferBytes = 1 << 20;

    /// <summary>The model is at <paramref name="path"/>, its size right (the hash was checked when it came).</summary>
    public static bool IsThere(string path) => File.Exists(path) && new FileInfo(path).Length == Bytes;

    /// <summary>Downloads it to <paramref name="path"/> (via a .part file, moved into place once checked); null when done, else why
    /// not. <paramref name="percent"/> hears the progress.</summary>
    public static string? Download(string path, Action<int> percent)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        ArgumentNullException.ThrowIfNull(percent);
        string part = path + ".part";
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
            string? failed = Fetch(part, percent) ?? Verified(part);
            if (failed is null)
            {
                File.Move(part, path, overwrite: true);
            }
            return failed;
        }
        catch (Exception e) when (e is HttpRequestException or IOException or UnauthorizedAccessException or OperationCanceledException or ObjectDisposedException)
        {
            return e.Message; // the network, the disk, or the timeout: all mean no model this run
        }
        finally
        {
            if (File.Exists(part))
            {
                File.Delete(part); // a half or a wrong download is never kept
            }
        }
    }

    /// <summary>The body into <paramref name="part"/>, at most <see cref="Bytes"/> (rule 3); null when it all came.</summary>
    private static string? Fetch(string part, Action<int> percent)
    {
        using var http = new HttpClient { Timeout = Timeout };
        using var stop = new CancellationTokenSource(Timeout);
        using var request = new HttpRequestMessage(HttpMethod.Get, Url);
        using HttpResponseMessage response = http.Send(request, HttpCompletionOption.ResponseHeadersRead, stop.Token);
        if (!response.IsSuccessStatusCode)
        {
            return $"HTTP {(int)response.StatusCode} from {Url}";
        }
        if (response.Content.Headers.ContentLength is { } offered && offered != Bytes)
        {
            return $"{offered} bytes offered, {Bytes} expected: not the model this Soma knows";
        }
        using CancellationTokenRegistration onTimeout = stop.Token.Register(response.Dispose); // a stalled read ends at the timeout
        using Stream body = response.Content.ReadAsStream(stop.Token);
        using FileStream file = File.Create(part);
        var buffer = new byte[BufferBytes];
        long got = 0;
        int shown = -1;
        for (long i = 0; i <= (Bytes / BufferBytes) + Bytes; i++)
        {
            int n = body.Read(buffer, 0, buffer.Length);
            if (n == 0 || got + n > Bytes)
            {
                return n == 0 && got == Bytes ? null : $"{got + n} bytes came, {Bytes} expected";
            }
            file.Write(buffer, 0, n);
            got += n;
            if ((int)(got * 100 / Bytes) is var now && now != shown)
            {
                shown = now;
                percent(now);
            }
        }
        return "the download didn't end";
    }

    /// <summary>Null when the file's SHA-256 is the model's.</summary>
    private static string? Verified(string part)
    {
        using FileStream file = File.OpenRead(part);
        string hash = Convert.ToHexStringLower(SHA256.HashData(file));
        return hash == Sha256 ? null : $"its SHA-256 is {hash}, not the model's";
    }
}
