namespace SwapSoon.Domain;

public record IntervalStats(
    int SetIntervalDays,
    int ReplacementCount,
    double? AverageActualDays,
    double? DifferenceDays);

public static class IntervalStatsCalculator
{
    public static IntervalStats Calculate(int setIntervalDays, IEnumerable<DateOnly> replacementDates)
    {
        ArgumentNullException.ThrowIfNull(replacementDates);

        var dates = replacementDates.Order().ToList();

        if (dates.Count < 2)
        {
            return new IntervalStats(setIntervalDays, dates.Count, null, null);
        }

        var gaps = dates.Zip(dates.Skip(1), (a, b) => b.DayNumber - a.DayNumber);
        var average = Math.Round(gaps.Average(), 1);
        var difference = Math.Round(average - setIntervalDays, 1);

        return new IntervalStats(setIntervalDays, dates.Count, average, difference);
    }
}
