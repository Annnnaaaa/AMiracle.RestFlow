using System.Net;
using System.Text.Json.Serialization;
using FluentAssertions;
using Xunit;

namespace AMiracle.RestFlow.Tests;

/// <summary>
/// Exercises the overloads that take a <c>JsonTypeInfo</c> — the ones generated clients and
/// AOT consumers are told to use — plus the body-less write verbs, which used to bind the
/// cancellation token to the <c>object? body</c> parameter and serialize it as the request body.
/// </summary>
public sealed record Order(int Id, string Name);

public sealed record CreateOrder(string Name);

/// <summary>Stands in for the <c>JsonSerializerContext</c> a generated client ships with.</summary>
[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
[JsonSerializable(typeof(Order))]
[JsonSerializable(typeof(CreateOrder))]
[JsonSerializable(typeof(IReadOnlyList<Order>))]
internal partial class Ctx : JsonSerializerContext;

public class AotSurfaceTests
{
    private static (RestClient Client, TestHttpMessageHandler Handler) MakeClient()
    {
        var handler = new TestHttpMessageHandler();
        var client = new RestClient(new HttpClient(handler) { BaseAddress = new Uri("https://api.example.com/") });
        return (client, handler);
    }

    [Fact]
    public async Task GetAsync_with_type_info_deserializes()
    {
        var (client, handler) = MakeClient();
        handler.ResponseBody = """{"id":42,"name":"Widget"}""";

        var order = await client.Request("orders/{id}").WithPath("id", 42).GetAsync(Ctx.Default.Order);

        order.Should().Be(new Order(42, "Widget"));
        handler.LastRequest!.RequestUri!.AbsolutePath.Should().Be("/orders/42");
    }

    [Fact]
    public async Task PostAsync_with_type_info_serializes_body_and_deserializes_response()
    {
        var (client, handler) = MakeClient();
        handler.ResponseBody = """{"id":7,"name":"New"}""";
        handler.ResponseStatus = HttpStatusCode.Created;

        var order = await client.Request("orders")
            .PostAsync(new CreateOrder("New"), Ctx.Default.CreateOrder, Ctx.Default.Order);

        order.Should().Be(new Order(7, "New"));
        (await handler.LastRequest!.Content!.ReadAsStringAsync()).Should().Be("""{"name":"New"}""");
        handler.LastRequest.Content.Headers.ContentType!.MediaType.Should().Be("application/json");
    }

    [Fact]
    public async Task PatchAsync_with_type_info_uses_merge_patch_media_type()
    {
        var (client, handler) = MakeClient();
        handler.ResponseStatus = HttpStatusCode.NoContent;

        await client.Request("orders/1").PatchAsync(new CreateOrder("Edit"), Ctx.Default.CreateOrder);

        handler.LastRequest!.Content!.Headers.ContentType!.MediaType.Should().Be("application/merge-patch+json");
    }

    [Fact]
    public async Task TryGetAsync_with_type_info_surfaces_problem_details()
    {
        var (client, handler) = MakeClient();
        handler.ResponseStatus = HttpStatusCode.NotFound;
        handler.ResponseBody = """{"title":"Not Found","status":404,"detail":"no such order"}""";

        var result = await client.Request("orders/9").TryGetAsync(Ctx.Default.Order);

        result.IsSuccess.Should().BeFalse();
        result.StatusCode.Should().Be(HttpStatusCode.NotFound);
        result.Problem!.Detail.Should().Be("no such order");
    }

    [Theory]
    [InlineData("POST")]
    [InlineData("PUT")]
    [InlineData("PATCH")]
    public async Task Body_less_write_verbs_send_no_body(string verb)
    {
        var (client, handler) = MakeClient();
        handler.ResponseStatus = HttpStatusCode.NoContent;
        var request = client.Request("orders/1/cancel");

        var cancellationToken = CancellationToken.None;
        Task sent = verb switch
        {
            "POST" => request.PostAsync(cancellationToken),
            "PUT" => request.PutAsync(cancellationToken),
            _ => request.PatchAsync(cancellationToken),
        };
        await sent;

        handler.LastRequest!.Method.Method.Should().Be(verb);
        // The token must not have been boxed into the body parameter and serialized.
        var body = handler.LastRequest.Content is null ? string.Empty : await handler.LastRequest.Content.ReadAsStringAsync();
        body.Should().BeEmpty();
    }

    [Fact]
    public async Task Body_less_post_can_still_deserialize_a_response()
    {
        var (client, handler) = MakeClient();
        handler.ResponseBody = """{"id":3,"name":"Reopened"}""";

        var order = await client.Request("orders/3/reopen").PostAsync(Ctx.Default.Order);

        order.Should().Be(new Order(3, "Reopened"));
        handler.LastRequest!.Content.Should().BeNull();
    }

    [Fact]
    public async Task Empty_200_without_content_length_returns_default_for_type_info_get()
    {
        var (client, handler) = MakeClient();
        handler.Responder = (_, _) => Task.FromResult(ChunkedResponse.Create(HttpStatusCode.OK, string.Empty));

        var order = await client.Request("orders/1").GetAsync(Ctx.Default.Order);

        order.Should().BeNull("an empty chunked 200 body is not a JSON parse failure");
    }

    [Fact]
    public async Task SendAsync_carries_a_body_for_verbs_without_a_dedicated_overload()
    {
        var (client, handler) = MakeClient();
        handler.ResponseStatus = HttpStatusCode.NoContent;

        await client.Request("orders/1/items")
            .SendAsync(HttpMethod.Delete, new CreateOrder("drop"), Ctx.Default.CreateOrder);

        handler.LastRequest!.Method.Should().Be(HttpMethod.Delete);
        (await handler.LastRequest.Content!.ReadAsStringAsync()).Should().Be("""{"name":"drop"}""");
    }
}
