using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using SwapSoon.Api;
using SwapSoon.Domain;

namespace SwapSoon.Tests;

public class ItemsApiTests
{
    private static readonly DateOnly Today = new(2026, 3, 10);

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };

    [Fact]
    public async Task List_ReturnsItemsOrderedByUrgency()
    {
        using var factory = new SwapSoonFactory();
        using var client = factory.CreateClient();

        // Created in an order that differs from the expected urgency order.
        await CreateAsync(client, new CreateItemRequest("HVAC filter", 90, Today.AddDays(-60)));      // due in 30 days
        await CreateAsync(client, new CreateItemRequest("Water filter", 30, Today.AddDays(-40)));     // 10 days overdue
        await CreateAsync(client, new CreateItemRequest("Toothbrush head", 90, Today.AddDays(-87)));  // due in 3 days

        var items = await client.GetFromJsonAsync<List<ItemResponse>>("/api/items", Json);

        Assert.NotNull(items);
        Assert.Equal(
            new[] { Urgency.Overdue, Urgency.DueThisWeek, Urgency.Fine },
            items.Select(i => i.Urgency));
        Assert.Equal(
            new[] { "Water filter", "Toothbrush head", "HVAC filter" },
            items.Select(i => i.Name));
        Assert.Equal(new[] { -10, 3, 30 }, items.Select(i => i.DaysUntilDue));
    }

    [Fact]
    public async Task Create_WithEmptyName_ReturnsBadRequest()
    {
        using var factory = new SwapSoonFactory();
        using var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync(
            "/api/items",
            new CreateItemRequest("", 30, Today),
            Json);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);

        using var problem = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var errors = problem.RootElement.GetProperty("errors");
        Assert.True(errors.TryGetProperty(nameof(CreateItemRequest.Name), out _));
    }

    [Fact]
    public async Task Delete_ReturnsNoContentThenNotFound()
    {
        using var factory = new SwapSoonFactory();
        using var client = factory.CreateClient();

        var created = await CreateAsync(client, new CreateItemRequest("Razor blades", 14, Today));

        var first = await client.DeleteAsync($"/api/items/{created.Id}");
        Assert.Equal(HttpStatusCode.NoContent, first.StatusCode);

        var second = await client.DeleteAsync($"/api/items/{created.Id}");
        Assert.Equal(HttpStatusCode.NotFound, second.StatusCode);

        var items = await client.GetFromJsonAsync<List<ItemResponse>>("/api/items", Json);
        Assert.NotNull(items);
        Assert.Empty(items);
    }

    private static async Task<ItemResponse> CreateAsync(HttpClient client, CreateItemRequest request)
    {
        var response = await client.PostAsJsonAsync("/api/items", request, Json);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        var item = await response.Content.ReadFromJsonAsync<ItemResponse>(Json);
        Assert.NotNull(item);
        return item;
    }
}
