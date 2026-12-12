using System.Net;
using FluentAssertions;
using Xunit;

namespace AMiracle.RestFlow.Tests;

public class RestClientTests
{
    private sealed record Order(int Id, string Name);
    private sealed record CreateOrder(string Name);

    private static (RestClient Client, TestHttpMessageHandler Handler) MakeClient()
    {
        var handler = new TestHttpMessageHandler();
        var client = new RestClient(new HttpClient(handler) { BaseAddress = new Uri("https://api.example.com/") });
        return (client, handler);
    }

    [Fact]
    public async Task GetAsync_deserializes_response()
    {
        var (client, handler) = MakeClient();
        handler.ResponseBody = """{"id":42,"name":"Widget"}""";

#pragma warning disable IL2026, IL3050
        var order = await client.GetAsync<Order>("api/orders/{id}", ("id", 42));
#pragma warning restore IL2026, IL3050

        order.Should().NotBeNull();
        order!.Id.Should().Be(42);
        order.Name.Should().Be("Widget");
        handler.LastRequest!.Method.Should().Be(HttpMethod.Get);
        handler.LastRequest.RequestUri!.AbsolutePath.Should().Be("/api/orders/42");
    }

    [Fact]
    public async Task PostAsync_serializes_body_and_deserializes_response()
    {
        var (client, handler) = MakeClient();
        handler.ResponseBody = """{"id":7,"name":"New"}""";
        handler.ResponseStatus = HttpStatusCode.Created;

#pragma warning disable IL2026, IL3050
        var order = await client.PostAsync<Order>("api/orders", new CreateOrder("New"));
#pragma warning restore IL2026, IL3050

        order.Should().NotBeNull();
        order!.Id.Should().Be(7);

        handler.LastRequest!.Method.Should().Be(HttpMethod.Post);
        var body = await handler.LastRequest.Content!.ReadAsStringAsync();
        body.Should().Be("""{"name":"New"}""");
        handler.LastRequest.Content!.Headers.ContentType!.MediaType.Should().Be("application/json");
    }

    [Fact]
    public async Task PutAsync_without_response_body_succeeds()
    {
        var (client, handler) = MakeClient();
        handler.ResponseStatus = HttpStatusCode.NoContent;

#pragma warning disable IL2026, IL3050
        await client.PutAsync("api/orders/{id}", new CreateOrder("Updated"), ("id", 1));
#pragma warning restore IL2026, IL3050

        handler.LastRequest!.Method.Should().Be(HttpMethod.Put);
        handler.LastRequest.RequestUri!.AbsolutePath.Should().Be("/api/orders/1");
    }

    [Fact]
    public async Task PatchAsync_uses_http_patch_method()
    {
        var (client, handler) = MakeClient();
        handler.ResponseStatus = HttpStatusCode.NoContent;

#pragma warning disable IL2026, IL3050
        await client.PatchAsync("api/orders/{id}", new CreateOrder("Patched"), ("id", 1));
#pragma warning restore IL2026, IL3050

        handler.LastRequest!.Method.Should().Be(HttpMethod.Patch);
    }

    [Fact]
    public async Task PatchAsync_defaults_to_application_json_content_type()
    {
        var (client, handler) = MakeClient();
        handler.ResponseStatus = HttpStatusCode.NoContent;

#pragma warning disable IL2026, IL3050
        await client.PatchAsync("api/orders/{id}", new CreateOrder("Patched"), ("id", 1));
#pragma warning restore IL2026, IL3050

        handler.LastRequest!.Content!.Headers.ContentType!.MediaType.Should().Be("application/json");
    }

    [Fact]
    public async Task PatchAsync_uses_configured_PatchMediaType()
    {
        var handler = new TestHttpMessageHandler { ResponseStatus = HttpStatusCode.NoContent };
        var client = new RestClient(
            new HttpClient(handler) { BaseAddress = new Uri("https://api.example.com/") },
            new RestClientOptions { PatchMediaType = "application/merge-patch+json" });

#pragma warning disable IL2026, IL3050
        await client.PatchAsync("api/orders/{id}", new CreateOrder("Patched"), ("id", 1));
        await client.PostAsync("api/orders", new CreateOrder("Posted"));
#pragma warning restore IL2026, IL3050

        handler.Requests[0].Content!.Headers.ContentType!.MediaType.Should().Be("application/merge-patch+json");
        handler.Requests[1].Content!.Headers.ContentType!.MediaType.Should().Be("application/json", "only PATCH bodies use PatchMediaType");
    }

    [Fact]
    public async Task PostAsync_keeps_plain_application_json_content_type()
    {
        var (client, handler) = MakeClient();
        handler.ResponseBody = """{"id":1,"name":"X"}""";

#pragma warning disable IL2026, IL3050
        await client.PostAsync<Order>("api/orders", new CreateOrder("X"));
#pragma warning restore IL2026, IL3050

        handler.LastRequest!.Content!.Headers.ContentType!.MediaType.Should().Be("application/json");
    }

    [Fact]
    public async Task DeleteAsync_sends_delete()
    {
        var (client, handler) = MakeClient();
        handler.ResponseStatus = HttpStatusCode.NoContent;

        await client.DeleteAsync("api/orders/{id}", ("id", 1));

        handler.LastRequest!.Method.Should().Be(HttpMethod.Delete);
        handler.LastRequest.RequestUri!.AbsolutePath.Should().Be("/api/orders/1");
    }

    [Fact]
    public async Task Error_response_throws_ApiException_with_problem_details()
    {
        var (client, handler) = MakeClient();
        handler.ResponseStatus = HttpStatusCode.BadRequest;
        handler.ResponseBody = """{"type":"about:blank","title":"Bad","status":400,"detail":"Name required"}""";
        handler.ResponseContentType = "application/problem+json";

#pragma warning disable IL2026, IL3050
        var act = async () => await client.GetAsync<Order>("api/orders");
#pragma warning restore IL2026, IL3050

        var ex = await act.Should().ThrowAsync<ApiException>();
        ex.Which.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        ex.Which.Problem.Should().NotBeNull();
        ex.Which.Problem!.Title.Should().Be("Bad");
        ex.Which.Problem.Detail.Should().Be("Name required");
        ex.Which.Message.Should().Be("Name required");
    }

    [Fact]
    public async Task Error_response_with_validation_errors_parses_as_ValidationProblemDetails()
    {
        var (client, handler) = MakeClient();
        handler.ResponseStatus = HttpStatusCode.BadRequest;
        handler.ResponseBody = """{"title":"Bad","status":400,"errors":{"Name":["Required"]}}""";
        handler.ResponseContentType = "application/problem+json";

#pragma warning disable IL2026, IL3050
        var act = async () => await client.GetAsync<Order>("api/orders");
#pragma warning restore IL2026, IL3050

        var ex = await act.Should().ThrowAsync<ApiException>();
        ex.Which.Problem.Should().BeOfType<ValidationProblemDetails>();
        var vp = (ValidationProblemDetails)ex.Which.Problem!;
        vp.Errors.Should().ContainKey("Name");
        vp.Errors["Name"].Should().Equal("Required");
    }

    [Fact]
    public async Task TryGetAsync_returns_failure_without_throwing()
    {
        var (client, handler) = MakeClient();
        handler.ResponseStatus = HttpStatusCode.NotFound;
        handler.ResponseBody = """{"title":"Missing","status":404}""";
        handler.ResponseContentType = "application/problem+json";

#pragma warning disable IL2026, IL3050
        var result = await client.Request("api/orders/{id}").WithPath("id", 99).TryGetAsync<Order>();
#pragma warning restore IL2026, IL3050

        result.IsSuccess.Should().BeFalse();
        result.StatusCode.Should().Be(HttpStatusCode.NotFound);
        result.Problem!.Title.Should().Be("Missing");
        result.Value.Should().BeNull();
    }

    [Fact]
    public async Task TryGetAsync_returns_success_with_value()
    {
        var (client, handler) = MakeClient();
        handler.ResponseBody = """{"id":1,"name":"A"}""";

#pragma warning disable IL2026, IL3050
        var result = await client.Request("api/orders/{id}").WithPath("id", 1).TryGetAsync<Order>();
#pragma warning restore IL2026, IL3050

        result.IsSuccess.Should().BeTrue();
        result.Value!.Id.Should().Be(1);
    }

    [Fact]
    public async Task NoContent_response_returns_default_for_typed_get()
    {
        var (client, handler) = MakeClient();
        handler.ResponseStatus = HttpStatusCode.NoContent;

#pragma warning disable IL2026, IL3050
        var result = await client.GetAsync<Order>("api/orders/{id}", ("id", 1));
#pragma warning restore IL2026, IL3050

        result.Should().BeNull();
    }

    [Fact]
    public async Task Chunked_harness_reproduces_the_shape_the_old_guard_missed()
    {
        var response = ChunkedResponse.Create(HttpStatusCode.OK, string.Empty);

        // Both of these are what made the old check ineffective against a real server:
        // no Content-Length to compare against 0, and a stream that cannot report its length.
        response.Content.Headers.ContentLength.Should().BeNull();
        (await response.Content.ReadAsStreamAsync()).CanSeek.Should().BeFalse();
    }

    [Fact]
    public async Task Empty_200_without_content_length_returns_default_for_typed_get()
    {
        var (client, handler) = MakeClient();
        handler.Responder = (_, _) => Task.FromResult(ChunkedResponse.Create(HttpStatusCode.OK, string.Empty));

#pragma warning disable IL2026, IL3050
        var result = await client.GetAsync<Order>("api/orders/{id}", ("id", 1));
#pragma warning restore IL2026, IL3050

        result.Should().BeNull("an empty chunked 200 body is not a JSON parse failure");
    }

    [Fact]
    public async Task Empty_200_without_content_length_returns_default_for_try_send()
    {
        var (client, handler) = MakeClient();
        handler.Responder = (_, _) => Task.FromResult(ChunkedResponse.Create(HttpStatusCode.OK, string.Empty));

#pragma warning disable IL2026, IL3050
        var result = await client.Request("api/orders/1").TryGetAsync<Order>();
#pragma warning restore IL2026, IL3050

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().BeNull();
    }

    [Fact]
    public async Task Chunked_response_without_content_length_still_deserializes()
    {
        var (client, handler) = MakeClient();
        handler.Responder = (_, _) => Task.FromResult(
            ChunkedResponse.Create(HttpStatusCode.OK, """{"id":42,"name":"Widget"}"""));

#pragma warning disable IL2026, IL3050
        var order = await client.GetAsync<Order>("api/orders/{id}", ("id", 42));
#pragma warning restore IL2026, IL3050

        order.Should().NotBeNull();
        order!.Id.Should().Be(42);
        order.Name.Should().Be("Widget", "the peeked first byte must still reach the deserializer");
    }

    [Fact]
    public async Task Validation_problem_is_parsed_when_errors_is_a_root_object()
    {
        var (client, handler) = MakeClient();
        handler.ResponseStatus = HttpStatusCode.BadRequest;
        handler.ResponseBody = """{"title":"Invalid","status":400,"errors":{"name":["required"]}}""";

#pragma warning disable IL2026, IL3050
        var result = await client.Request("api/orders").TryGetAsync<Order>();
#pragma warning restore IL2026, IL3050

        result.IsSuccess.Should().BeFalse();
        result.Problem.Should().BeOfType<ValidationProblemDetails>()
            .Which.Errors.Should().ContainKey("name");
    }

    [Fact]
    public async Task Body_merely_mentioning_errors_is_not_a_validation_problem()
    {
        var (client, handler) = MakeClient();
        handler.ResponseStatus = HttpStatusCode.BadRequest;
        handler.ResponseBody = """{"title":"Bad Request","status":400,"detail":"3 errors were found upstream"}""";

#pragma warning disable IL2026, IL3050
        var result = await client.Request("api/orders").TryGetAsync<Order>();
#pragma warning restore IL2026, IL3050

        result.IsSuccess.Should().BeFalse();
        result.Problem.Should().NotBeOfType<ValidationProblemDetails>(
            "the word appears in detail, not as a root errors object");
        result.Problem!.Detail.Should().Be("3 errors were found upstream");
    }

    [Fact]
    public async Task Default_headers_are_sent()
    {
        var handler = new TestHttpMessageHandler { ResponseStatus = HttpStatusCode.NoContent };
        var options = new RestClientOptions { BaseAddress = "https://api.example.com/" };
        options.DefaultHeaders["X-Tenant"] = "acme";
        var client = new RestClient(new HttpClient(handler), options);

        await client.DeleteAsync("api/x");

        handler.LastRequest!.Headers.GetValues("X-Tenant").Should().Equal("acme");
    }

    [Fact]
    public async Task Per_request_header_overrides_default()
    {
        var handler = new TestHttpMessageHandler { ResponseStatus = HttpStatusCode.NoContent };
        var options = new RestClientOptions { BaseAddress = "https://api.example.com/" };
        options.DefaultHeaders["X-Tenant"] = "acme";
        var client = new RestClient(new HttpClient(handler), options);

        await client.Request("api/x").WithHeader("X-Tenant", "umbrella").DeleteAsync();

        handler.LastRequest!.Headers.GetValues("X-Tenant").Should().Equal("umbrella");
    }
}
