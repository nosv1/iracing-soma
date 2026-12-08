namespace Soma;

/// <summary>A recording (or a live frame) is missing something Soma needs.</summary>
public sealed class CorruptRecordingException : Exception
{
    public CorruptRecordingException()
    {
    }

    public CorruptRecordingException(string message) : base(message)
    {
    }

    public CorruptRecordingException(string message, Exception inner) : base(message, inner)
    {
    }
}
