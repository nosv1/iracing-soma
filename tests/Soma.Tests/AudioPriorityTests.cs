using NAudio.Wave;
using Soma.App;

namespace Soma.Tests;

/// <summary>The voice first (01-01, his: "The alarm needs to come behind the engineer calls. Engineer should have priority"):
/// while an engineer line plays, the grid alarm (and a "Still there") isn't played over it; once it's done, it is. On the
/// machine's sound device, so it's skipped where there's none (CI).</summary>
public class AudioPriorityTests
{
    [Fact]
    [Trait("Category", "Slow")]
    public void TheAlarmWaitsBehindAnEngineerLine()
    {
        using var audio = new AudioOut { Volume = 0 }; // silent: the test plays through his speakers otherwise
        byte[] line = Silence(1.5);
        try
        {
            Assert.True(audio.TryPlayEngineer(line, onCut: _ => { }));
        }
        catch (NAudio.MmException)
        {
            return; // no sound device here (CI)
        }
        Assert.False(audio.TryPlaySpotter(AudioOut.AlarmClip()));
        Assert.True(SpinUntil(() => !audio.IsPlaying, TimeSpan.FromSeconds(10)));
        Assert.True(audio.TryPlaySpotter(AudioOut.AlarmClip()));
    }

    private static byte[] Silence(double seconds)
    {
        const int rate = 24_000;
        using var memory = new MemoryStream();
        using (var writer = new WaveFileWriter(memory, new WaveFormat(rate, 16, 1)))
        {
            int bytes = (int)(rate * seconds) * 2;
            writer.Write(new byte[bytes], 0, bytes);
        }
        return memory.ToArray();
    }

    private static bool SpinUntil(Func<bool> done, TimeSpan limit)
    {
        var timer = System.Diagnostics.Stopwatch.StartNew();
        while (timer.Elapsed < limit)
        {
            if (done())
            {
                return true;
            }
            Thread.Sleep(50);
        }
        return done();
    }
}
