using System.Text;
using SwapSoon.Calendar;

namespace SwapSoon.Tests;

public class IcsSerializerTests
{
    private const string Crlf = "\r\n";

    private static readonly DateTimeOffset Stamp = new(2026, 3, 1, 9, 30, 0, TimeSpan.Zero);

    private static IcsEvent Event(
        string summary = "Water filter",
        string description = "Replace the water filter",
        DateOnly? date = null) =>
        new("item-1@swapsoon", date ?? new DateOnly(2026, 3, 15), summary, description);

    private static string[] PhysicalLines(string ics) =>
        ics[..^Crlf.Length].Split(Crlf);

    private static string Unfold(string ics) => ics.Replace(Crlf + " ", string.Empty);

    [Fact]
    public void Serialize_StartsWithBeginAndEndsWithEndPlusCrlf()
    {
        var ics = IcsSerializer.Serialize([Event()], Stamp);

        Assert.StartsWith("BEGIN:VCALENDAR" + Crlf, ics);
        Assert.EndsWith("END:VCALENDAR" + Crlf, ics);
    }

    [Fact]
    public void Serialize_WithNoEvents_ProducesValidEmptyCalendar()
    {
        var ics = IcsSerializer.Serialize([], Stamp);

        Assert.StartsWith("BEGIN:VCALENDAR" + Crlf, ics);
        Assert.EndsWith("END:VCALENDAR" + Crlf, ics);
        Assert.Contains("VERSION:2.0" + Crlf, ics);
        Assert.Contains("PRODID:-//SwapSoon//EN" + Crlf, ics);
        Assert.DoesNotContain("BEGIN:VEVENT", ics);
    }

    [Fact]
    public void Serialize_WithNullEvents_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => IcsSerializer.Serialize(null!, Stamp));
    }

    [Fact]
    public void Serialize_EveryLineEndsInCrlfWithNoLoneLineFeeds()
    {
        var events = new[]
        {
            Event(summary: "Toothbrush head", description: "Line one\nLine two\r\nLine three"),
            Event(summary: "HVAC filter", description: new string('x', 200)),
        };

        var ics = IcsSerializer.Serialize(events, Stamp);

        Assert.EndsWith(Crlf, ics);
        for (var i = 0; i < ics.Length; i++)
        {
            if (ics[i] == '\n')
            {
                Assert.True(i > 0 && ics[i - 1] == '\r', $"Lone LF found at index {i}.");
            }

            if (ics[i] == '\r')
            {
                Assert.True(i + 1 < ics.Length && ics[i + 1] == '\n', $"Lone CR found at index {i}.");
            }
        }
    }

    [Fact]
    public void Serialize_AllDayEvent_WritesDateOnlyStartAndFollowingDayEnd()
    {
        var ics = IcsSerializer.Serialize([Event(date: new DateOnly(2026, 3, 15))], Stamp);

        Assert.Contains(Crlf + "DTSTART;VALUE=DATE:20260315" + Crlf, ics);
        Assert.Contains(Crlf + "DTEND;VALUE=DATE:20260316" + Crlf, ics);
    }

    [Fact]
    public void Serialize_EventOnLastDayOfYear_EndsOnFirstDayOfNextYear()
    {
        var ics = IcsSerializer.Serialize([Event(date: new DateOnly(2026, 12, 31))], Stamp);

        Assert.Contains(Crlf + "DTSTART;VALUE=DATE:20261231" + Crlf, ics);
        Assert.Contains(Crlf + "DTEND;VALUE=DATE:20270101" + Crlf, ics);
    }

    [Fact]
    public void Serialize_WritesDtStampInUtc()
    {
        var localStamp = new DateTimeOffset(2026, 3, 1, 10, 30, 0, TimeSpan.FromHours(1));

        var ics = IcsSerializer.Serialize([Event()], localStamp);

        Assert.Contains(Crlf + "DTSTAMP:20260301T093000Z" + Crlf, ics);
    }

    [Fact]
    public void Serialize_EscapesCommasAndSemicolonsInSummary()
    {
        var ics = IcsSerializer.Serialize([Event(summary: "Filter, kitchen; main")], Stamp);

        Assert.Contains(Crlf + @"SUMMARY:Filter\, kitchen\; main" + Crlf, ics);
    }

    [Theory]
    [InlineData(@"back\slash", @"back\\slash")]
    [InlineData("a,b", @"a\,b")]
    [InlineData("a;b", @"a\;b")]
    [InlineData("one\ntwo", @"one\ntwo")]
    [InlineData("one\r\ntwo", @"one\ntwo")]
    [InlineData("one\rtwo", @"one\ntwo")]
    [InlineData("", "")]
    [InlineData(null, "")]
    public void EscapeText_EscapesSpecialCharacters(string? input, string expected)
    {
        Assert.Equal(expected, IcsSerializer.EscapeText(input));
    }

    [Fact]
    public void Serialize_LongDescription_IsFoldedToAtMost75Octets()
    {
        var description = string.Concat(Enumerable.Repeat("Replace the cartridge and rinse. ", 10));

        var ics = IcsSerializer.Serialize([Event(description: description)], Stamp);

        var lines = PhysicalLines(ics);
        Assert.All(lines, line => Assert.True(
            Encoding.UTF8.GetByteCount(line) <= 75,
            $"Line is {Encoding.UTF8.GetByteCount(line)} octets: {line}"));
        Assert.Contains(lines, line => line.StartsWith(' '));
        Assert.Contains(Crlf + "DESCRIPTION:" + description + Crlf, Unfold(ics));
    }

    [Fact]
    public void Serialize_LongMultiByteDescription_FoldsWithoutSplittingCharacters()
    {
        var description = string.Concat(Enumerable.Repeat("żółć🙂", 40));

        var ics = IcsSerializer.Serialize([Event(description: description)], Stamp);

        Assert.All(PhysicalLines(ics), line =>
        {
            Assert.True(Encoding.UTF8.GetByteCount(line) <= 75);
            Assert.False(char.IsLowSurrogate(line.TrimStart(' ').FirstOrDefault()));
        });
        Assert.Contains(Crlf + "DESCRIPTION:" + description + Crlf, Unfold(ics));
    }

    [Fact]
    public void Serialize_ShortLines_AreNotFolded()
    {
        var ics = IcsSerializer.Serialize([Event()], Stamp);

        Assert.DoesNotContain(Crlf + " ", ics);
    }
}
