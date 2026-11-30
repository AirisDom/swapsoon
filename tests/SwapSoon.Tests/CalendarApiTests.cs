using System.Net;
using System.Net.Http.Json;
using SwapSoon.Api;

namespace SwapSoon.Tests;

public class CalendarApiTests
{
    private static readonly DateOnly Today = new(2026, 3, 10);

    [Fact]
    public async Task Export_ReturnsCalendarFileWithEventPerItem()
    {
        using var factory = new SwapSoonFactory();
        using var client = factory.CreateClient();

        // Due ten days ago, so the event should be moved to today.
        var created = await client.PostAsJsonAsync(
            "/api/items",
            new CreateItemRequest("Water filter", 30, Today.AddDays(-40)));
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);

        var response = await client.GetAsync("/api/calendar.ics");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("text/calendar", response.Content.Headers.ContentType?.MediaType);
        Assert.Equal("swapsoon.ics", response.Content.Headers.ContentDisposition?.FileName);

        var ics = await response.Content.ReadAsStringAsync();
        var lines = ics.Split("\r\n");

        Assert.Contains("SUMMARY:Replace Water filter", lines);
        Assert.Contains("DESCRIPTION:Every 30 days", lines);
        Assert.Contains("DTSTART;VALUE=DATE:20260310", lines);
        Assert.Contains("DTSTAMP:20260310T120000Z", lines);
        Assert.Contains(lines, l => l.StartsWith("UID:item-") && l.EndsWith("-20260228@swapsoon"));
    }
}
