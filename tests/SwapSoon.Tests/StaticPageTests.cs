using System.Net;

namespace SwapSoon.Tests;

public class StaticPageTests
{
    [Fact]
    public async Task Root_ServesIndexPageWithScriptAndExportLink()
    {
        using var factory = new SwapSoonFactory();
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("text/html", response.Content.Headers.ContentType?.MediaType);

        var html = await response.Content.ReadAsStringAsync();
        Assert.Contains("<script src=\"app.js\"></script>", html);
        Assert.Contains("href=\"/api/calendar.ics\"", html);
    }

    [Fact]
    public async Task AppScript_IsServed()
    {
        using var factory = new SwapSoonFactory();
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/app.js");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("text/javascript", response.Content.Headers.ContentType?.MediaType);
    }
}
