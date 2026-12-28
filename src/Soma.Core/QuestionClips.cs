namespace Soma;

/// <summary>One button on a game controller (his, 12-27: the question key is on the wheel). <paramref name="Device"/> is
/// DirectInput's instance id, the same on this PC from run to run; <paramref name="Button"/> counts from 1, as Windows'
/// controller page does. <see cref="Name"/> is only for the page: two buttons are the same by device and number.</summary>
internal sealed record WheelButton(string Device, int Button)
{
    /// <summary>DirectInput's buttons per device.</summary>
    public const int MaxButton = 128;

    public string Name { get; init; } = "";

    public bool Equals(WheelButton? other) =>
        other is not null && other.Button == Button && string.Equals(other.Device, Device, StringComparison.OrdinalIgnoreCase);

    public override int GetHashCode() => HashCode.Combine(Device.ToUpperInvariant(), Button);
}

/// <summary>The question key: one button, or several held together (his, 12-27).</summary>
internal static class Chord
{
    /// <summary>Most buttons in one key: two hands on the wheel.</summary>
    public const int MaxButtons = 4;

    /// <summary>True while every button of <paramref name="chord"/> is held; never for an empty chord.</summary>
    public static bool IsHeld(IReadOnlyCollection<WheelButton> chord, IReadOnlyCollection<WheelButton> held)
    {
        ArgumentNullException.ThrowIfNull(chord);
        ArgumentNullException.ThrowIfNull(held);
        return chord.Count > 0 && chord.All(held.Contains);
    }

    /// <summary>A saved chord, cleaned: real buttons only, each once, at most <see cref="MaxButtons"/>.</summary>
    public static WheelButton[] Checked(IEnumerable<WheelButton>? chord) =>
        chord is null ? [] : [.. chord
            .Where(b => b is not null && !string.IsNullOrWhiteSpace(b.Device) && b.Button is >= 1 and <= WheelButton.MaxButton)
            .Distinct().Take(MaxButtons)];
}

/// <summary>Setting the question key on the page: press and hold the buttons, let go. The key is the most buttons held at
/// once (up to <see cref="Chord.MaxButtons"/>), so pressing them one after another still counts them all.</summary>
internal sealed class ChordCapture
{
    private readonly List<WheelButton> _most = new(Chord.MaxButtons);

    /// <summary>The key once every button is let go after a press; null until then.</summary>
    public WheelButton[]? Update(IReadOnlyCollection<WheelButton> held)
    {
        ArgumentNullException.ThrowIfNull(held);
        if (held.Count > 0)
        {
            if (held.Count > _most.Count && held.Count <= Chord.MaxButtons)
            {
                _most.Clear();
                _most.AddRange(held);
            }
            return null;
        }
        return _most.Count == 0 ? null : [.. _most.OrderBy(b => b.Device, StringComparer.Ordinal).ThenBy(b => b.Button)];
    }
}

/// <summary>One question's audio (his, 12-27): the mic runs all the time into a short ring, so a clip starts
/// <c>prerollBytes</c> before the key went down (the first word is said as it's pressed), and ends <c>tailBytes</c> after
/// it came up. A clip held past <c>maxClipBytes</c> ends there. Fixed buffers, made once (rule 3).</summary>
internal sealed class ClipBuffer
{
    private readonly byte[] _ring;
    private readonly byte[] _clip;
    private readonly int _tailBytes;
    private int _ringAt;
    private bool _ringFull;
    private int _clipLength;
    private int _tailLeft = -1;

    public ClipBuffer(int prerollBytes, int maxClipBytes, int tailBytes)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(prerollBytes);
        ArgumentOutOfRangeException.ThrowIfLessThan(maxClipBytes, prerollBytes);
        ArgumentOutOfRangeException.ThrowIfNegative(tailBytes);
        _ring = new byte[prerollBytes];
        _clip = new byte[maxClipBytes];
        _tailBytes = tailBytes;
    }

    public bool Recording { get; private set; }

    /// <summary>The key went down: the clip starts with the ring's audio, oldest first.</summary>
    public void Start()
    {
        int older = _ringFull ? _ring.Length - _ringAt : 0;
        Array.Copy(_ring, _ringAt, _clip, 0, older);
        Array.Copy(_ring, 0, _clip, older, _ringAt);
        _clipLength = older + _ringAt;
        _tailLeft = -1;
        Recording = true;
    }

    /// <summary>The key came up: the clip ends after the tail.</summary>
    public void Release()
    {
        if (Recording && _tailLeft < 0)
        {
            _tailLeft = _tailBytes;
        }
    }

    /// <summary>The next audio from the mic. Returns the finished clip on the write that ends it, else null.</summary>
    public byte[]? Write(ReadOnlySpan<byte> audio)
    {
        ToRing(audio);
        if (!Recording)
        {
            return null;
        }
        int take = Math.Min(audio.Length, _clip.Length - _clipLength);
        if (_tailLeft >= 0)
        {
            take = Math.Min(take, _tailLeft);
            _tailLeft -= take;
        }
        audio[..take].CopyTo(_clip.AsSpan(_clipLength));
        _clipLength += take;
        if (_tailLeft != 0 && _clipLength < _clip.Length)
        {
            return null;
        }
        Recording = false;
        return _clip.AsSpan(0, _clipLength).ToArray();
    }

    private void ToRing(ReadOnlySpan<byte> audio)
    {
        ReadOnlySpan<byte> last = audio.Length > _ring.Length ? audio[^_ring.Length..] : audio;
        int first = Math.Min(last.Length, _ring.Length - _ringAt);
        last[..first].CopyTo(_ring.AsSpan(_ringAt));
        last[first..].CopyTo(_ring);
        _ringFull |= _ringAt + last.Length >= _ring.Length;
        _ringAt = (_ringAt + last.Length) % _ring.Length;
    }
}
