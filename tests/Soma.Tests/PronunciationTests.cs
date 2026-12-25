using KokoroSharp.Processing;
using Soma.App;

namespace Soma.Tests;

/// <summary>Car makes and names as the voice says them (12-25, his: "it's pronouncing McLaren as M C Laren"), in Kokoro's phonemes.</summary>
public class PronunciationTests
{
    private static string Said(string text, bool british) => Tokenizer.Phonemize(Pronunciation.For(text, british), british ? "en-gb" : "en-us", true);

    [Theory]
    [InlineData("Smith in the McLaren is taking tires", "məklˈaɹən", "məklˈæɹən")]
    [InlineData("Smith in the Aston Martin ahead", "ˈastən mˈɑːtɪn", "ˈæstən mˈɑɹtᵊn")]
    [InlineData("Smith in the Mercedes", "mɜːsˈAdiːz", "məɹsˈAdiz")]
    [InlineData("Smith in the Renault. He will exit right with you", "ɹˈɛnQ", "ɹənˈO")]
    [InlineData("Smith in the Ligier", "lˈiːʒɪA", "lˈiʒiA")]
    [InlineData("Gap to P4 McMillan ahead", "məkmˈɪlən", "məkmˈɪlən")]
    public void SaidRight(string text, string british, string american)
    {
        Assert.Contains(british, Said(text, british: true), StringComparison.Ordinal);
        Assert.Contains(american, Said(text, british: false), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("Gap to P8 Smith ahead is 2.0 seconds")]
    [InlineData("MacDonald behind")]
    [InlineData("Astonished")]
    public void OtherWordsAreLeftAlone(string text) => Assert.Equal(text, Pronunciation.For(text, british: true));
}
