using SwapSoon.Domain;

namespace SwapSoon.Tests;

public class IntervalStatsCalculatorTests
{
    private static readonly DateOnly Start = new(2026, 1, 1);

    [Fact]
    public void Calculate_WithNoDates_ReturnsNullAverageAndZeroCount()
    {
        var stats = IntervalStatsCalculator.Calculate(30, []);

        Assert.Equal(30, stats.SetIntervalDays);
        Assert.Equal(0, stats.ReplacementCount);
        Assert.Null(stats.AverageActualDays);
        Assert.Null(stats.DifferenceDays);
    }

    [Fact]
    public void Calculate_WithSingleDate_ReturnsNullAverageAndCountOfOne()
    {
        var stats = IntervalStatsCalculator.Calculate(30, [Start]);

        Assert.Equal(30, stats.SetIntervalDays);
        Assert.Equal(1, stats.ReplacementCount);
        Assert.Null(stats.AverageActualDays);
        Assert.Null(stats.DifferenceDays);
    }

    [Fact]
    public void Calculate_WithGapsOf30And40Days_AveragesTo35()
    {
        DateOnly[] dates = [Start, Start.AddDays(30), Start.AddDays(70)];

        var stats = IntervalStatsCalculator.Calculate(30, dates);

        Assert.Equal(3, stats.ReplacementCount);
        Assert.Equal(35, stats.AverageActualDays);
        Assert.Equal(5, stats.DifferenceDays);
    }

    [Fact]
    public void Calculate_WithUnorderedDates_SortsBeforeComputingGaps()
    {
        DateOnly[] dates = [Start.AddDays(70), Start, Start.AddDays(30)];

        var stats = IntervalStatsCalculator.Calculate(30, dates);

        Assert.Equal(3, stats.ReplacementCount);
        Assert.Equal(35, stats.AverageActualDays);
        Assert.Equal(5, stats.DifferenceDays);
    }

    [Fact]
    public void Calculate_WhenReplacedEarlierThanInterval_ReturnsNegativeDifference()
    {
        DateOnly[] dates = [Start, Start.AddDays(80), Start.AddDays(160)];

        var stats = IntervalStatsCalculator.Calculate(90, dates);

        Assert.Equal(80, stats.AverageActualDays);
        Assert.Equal(-10, stats.DifferenceDays);
    }

    [Fact]
    public void Calculate_WithUnevenGaps_RoundsToOneDecimal()
    {
        DateOnly[] dates = [Start, Start.AddDays(10), Start.AddDays(21), Start.AddDays(31)];

        var stats = IntervalStatsCalculator.Calculate(10, dates);

        Assert.Equal(10.3, stats.AverageActualDays);
        Assert.Equal(0.3, stats.DifferenceDays);
    }

    [Fact]
    public void Calculate_WithNullDates_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => IntervalStatsCalculator.Calculate(30, null!));
    }
}
