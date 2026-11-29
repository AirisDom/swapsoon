using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using SwapSoon.Api;
using SwapSoon.Domain;

namespace SwapSoon.Tests;

public class ReplacementsApiTests
{
    private static readonly DateOnly Today = new(2026, 3, 10);

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };

    [Fact]
    public async Task MarkReplaced_UpdatesItemAndHistoryReportsActualInterval()
    {
        using var factory = new SwapSoonFactory();
        using var client = factory.CreateClient();

        var created = await CreateAsync(client, new CreateItemRequest("Water filter", 30, Today.AddDays(-30)));
        Assert.Equal(Urgency.DueThisWeek, created.Urgency);

        var replaced = await MarkReplacedAsync(client, created.Id);
        Assert.Equal(Today, replaced.LastReplacedOn);
        Assert.Equal(Today.AddDays(30), replaced.NextDue);
        Assert.Equal(Urgency.Fine, replaced.Urgency);

        factory.Time.Advance(TimeSpan.FromDays(40));
        var later = Today.AddDays(40);

        var replacedAgain = await MarkReplacedAsync(client, created.Id);
        Assert.Equal(later, replacedAgain.LastReplacedOn);

        var history = await GetHistoryAsync(client, created.Id);
        Assert.Equal(created.Id, history.ItemId);
        Assert.Equal("Water filter", history.Name);
        Assert.Equal(new[] { later, Today, Today.AddDays(-30) }, history.ReplacedOn);
        Assert.Equal(30, history.Stats.SetIntervalDays);
        Assert.Equal(3, history.Stats.ReplacementCount);
        Assert.Equal(35, history.Stats.AverageActualDays);
        Assert.Equal(5, history.Stats.DifferenceDays);
    }

    [Fact]
    public async Task MarkReplaced_TwiceOnSameDay_DoesNotAddDuplicateEntry()
    {
        using var factory = new SwapSoonFactory();
        using var client = factory.CreateClient();

        var created = await CreateAsync(client, new CreateItemRequest("Toothbrush head", 90, Today.AddDays(-95)));

        var first = await MarkReplacedAsync(client, created.Id);
        var second = await MarkReplacedAsync(client, created.Id);

        Assert.Equal(Today, first.LastReplacedOn);
        Assert.Equal(first, second);

        var history = await GetHistoryAsync(client, created.Id);
        Assert.Equal(new[] { Today, Today.AddDays(-95) }, history.ReplacedOn);
        Assert.Equal(2, history.Stats.ReplacementCount);
        Assert.Equal(95, history.Stats.AverageActualDays);
    }

    [Fact]
    public async Task MarkReplaced_ForUnknownItem_ReturnsNotFound()
    {
        using var factory = new SwapSoonFactory();
        using var client = factory.CreateClient();

        var response = await client.PostAsync("/api/items/999/replacements", content: null);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task History_ForUnknownItem_ReturnsNotFound()
    {
        using var factory = new SwapSoonFactory();
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/api/items/999/history");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    private static async Task<ItemResponse> CreateAsync(HttpClient client, CreateItemRequest request)
    {
        var response = await client.PostAsJsonAsync("/api/items", request, Json);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        var item = await response.Content.ReadFromJsonAsync<ItemResponse>(Json);
        Assert.NotNull(item);
        return item;
    }

    private static async Task<ItemResponse> MarkReplacedAsync(HttpClient client, int id)
    {
        var response = await client.PostAsync($"/api/items/{id}/replacements", content: null);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var item = await response.Content.ReadFromJsonAsync<ItemResponse>(Json);
        Assert.NotNull(item);
        return item;
    }

    private static async Task<HistoryResponse> GetHistoryAsync(HttpClient client, int id)
    {
        var history = await client.GetFromJsonAsync<HistoryResponse>($"/api/items/{id}/history", Json);
        Assert.NotNull(history);
        return history;
    }
}
