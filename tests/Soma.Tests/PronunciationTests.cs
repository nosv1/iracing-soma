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

    /// <summary>A place keeps its number (12-25, his: "I'm still hearing times when it says P and then the name without the position").
    /// The first two are Michigan's (`20261225-154637`, 16:07:46 and 16:08:46), said "P Fertig" and "P Moose".</summary>
    [Theory]
    [InlineData("P13 Fertig in the Chevrolet went off, lost 5 seconds, now 2.8 ahead", "pˈiː θˌɜːtˈiːn fˈɜːtɪɡ")]
    [InlineData("P15 Moose behind is faster than you by 0.9 seconds a lap", "pˈiː fˌɪftˈiːn mˈuːs")]
    [InlineData("2 blue flags ahead of P4 Fresn, 3 seconds", "pˈiː fˈɔː fɹˈɛsən")]
    [InlineData("P1 to P5 group ahead", "pˈiː wˈʌn tə pˈiː fˈIv")]
    [InlineData("You're P11", "pˈiː ɪlˈɛvᵊn")]
    public void APlaceKeepsItsNumber(string text, string british) => Assert.Contains(british, Said(text, british: true), StringComparison.Ordinal);

    /// <summary>Every place of a full field with names that lost it (Lane and Bereal lost even P1 to P9), in both accents.</summary>
    [Theory]
    [InlineData("P{0} {1} behind")]
    [InlineData("P{0} {1} in the Chevrolet went off")]
    [InlineData("Slowest ahead is P{0} {1}, 0.1 quicker")]
    public void EveryPlaceWithEveryName(string shape)
    {
        ArgumentNullException.ThrowIfNull(shape);
        string[] names = ["Smith", "Fertig", "Moose", "Lane", "Bereal", "Warner", "Wilder", "Roper", "Barham", "Gerard", "Christensen", "O'Neil", "de la Cruz"];
        foreach (bool british in new[] { true, false })
        {
            for (int place = 1; place <= 64; place++)
            {
                string number = Said($"{place}", british);
                string with = $"{(british ? "pˈiː" : "pˈi")} {number} ";
                Assert.All(names, name => Assert.Contains(with, Said(shape.Replace("{0}", $"{place}", StringComparison.Ordinal).Replace("{1}", name, StringComparison.Ordinal), british), StringComparison.Ordinal));
            }
        }
    }

    [Theory]
    [InlineData("13 laps to go")]
    [InlineData("Fastest lap, 37.54")]
    [InlineData("a prototype behind, 15 seconds, 1:30.2")]
    [InlineData("MacDonald behind")]
    [InlineData("Astonished")]
    public void OtherWordsAreLeftAlone(string text) => Assert.Equal(text, Pronunciation.For(text, british: true));
}
