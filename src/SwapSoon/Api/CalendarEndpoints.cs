using System.Globalization;
using System.Text;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using SwapSoon.Calendar;
using SwapSoon.Data;
using SwapSoon.Domain;

namespace SwapSoon.Api;

public static class CalendarEndpoints
{
    public const string ContentType = "text/calendar";
    public const string FileName = "swapsoon.ics";

    public static IEndpointRouteBuilder MapCalendarEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/calendar.ics", ExportCalendar);

        return app;
    }

    private static async Task<FileContentHttpResult> ExportCalendar(
        AppDbContext db,
        UrgencyCalculator calculator,
        TimeProvider timeProvider,
        CancellationToken cancellationToken)
    {
        var items = await db.Items
            .AsNoTracking()
            .Select(i => new { i.Id, i.Name, i.IntervalDays, i.LastReplacedOn })
            .ToListAsync(cancellationToken);

        var today = calculator.Today();

        var events = items
            .Select(item =>
            {
                var nextDue = UrgencyCalculator.NextDue(item.LastReplacedOn, item.IntervalDays);

                // Overdue items are moved to today so they still show up in the calendar.
                var date = nextDue < today ? today : nextDue;

                // The UID is tied to the due cycle, so re-importing updates the event
                // instead of creating a duplicate, and a new cycle gets a new event.
                var uid = string.Create(
                    CultureInfo.InvariantCulture,
                    $"item-{item.Id}-{nextDue:yyyyMMdd}@swapsoon");

                return new IcsEvent(
                    uid,
                    date,
                    $"Replace {item.Name}",
                    $"Every {item.IntervalDays} days");
            })
            .OrderBy(e => e.Date)
            .ThenBy(e => e.Summary, StringComparer.OrdinalIgnoreCase)
            .ToList();

        var ics = IcsSerializer.Serialize(events, timeProvider.GetUtcNow());

        return TypedResults.File(Encoding.UTF8.GetBytes(ics), ContentType, FileName);
    }
}
