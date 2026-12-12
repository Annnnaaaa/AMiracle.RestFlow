using AMiracle.RestFlow.FieldMask;
using FluentAssertions;
using Xunit;

namespace AMiracle.RestFlow.Tests;

public class FieldMaskTests
{
    private sealed record Address(string Street, string City);
    private sealed record Customer(string Name, Address Address);
    private sealed record Order(int Id, string Name, Customer Customer, DateTime CreatedAt);

    [Fact]
    public void For_extracts_top_level_members()
    {
        var mask = FieldMask<Order>.For(o => o.Id, o => o.Name);

        mask.Paths.Should().Equal("Id", "Name");
    }

    [Fact]
    public void For_extracts_dotted_nested_path()
    {
        var mask = FieldMask<Order>.For(o => o.Customer.Address.City);

        mask.Paths.Should().Equal("Customer.Address.City");
    }

    [Fact]
    public void For_unwraps_boxing_convert_for_value_type_members()
    {
        // `o => o.Id` returns object?, which the compiler wraps as Convert(o.Id, object).
        // MemberPath must unwrap the Convert to reach the MemberExpression.
        var mask = FieldMask<Order>.For(o => o.Id, o => o.CreatedAt);

        mask.Paths.Should().Equal("Id", "CreatedAt");
    }

    [Fact]
    public void FromPaths_accepts_raw_strings_without_validating()
    {
        var mask = FieldMask<Order>.FromPaths("id", "customer.address.city");

        mask.Paths.Should().Equal("id", "customer.address.city");
    }

    [Fact]
    public void Include_deduplicates_in_insertion_order()
    {
        var mask = FieldMask<Order>.Create()
            .Include(o => o.Id)
            .Include("Id")              // duplicate — ignored
            .Include(o => o.Name);

        mask.Paths.Should().Equal("Id", "Name");
        mask.Count.Should().Be(2);
    }

    [Fact]
    public void Empty_mask_reports_IsEmpty()
    {
        var mask = FieldMask<Order>.Create();

        mask.IsEmpty.Should().BeTrue();
        mask.Count.Should().Be(0);
    }

    [Fact]
    public void Include_rejects_identity_selector()
    {
        var mask = FieldMask<Order>.Create();

        var act = () => mask.Include(o => o);
        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Include_rejects_method_call_in_selector()
    {
        var mask = FieldMask<Order>.Create();

        var act = () => mask.Include(o => o.Name.ToUpper());
        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Include_rejects_empty_string_path()
    {
        var mask = FieldMask<Order>.Create();

        ((Action)(() => mask.Include((string)null!))).Should().Throw<ArgumentException>();
        ((Action)(() => mask.Include(""))).Should().Throw<ArgumentException>();
        ((Action)(() => mask.Include("   "))).Should().Throw<ArgumentException>();
    }

    // ---------- Formatter tests ----------

    [Fact]
    public void CommaSeparated_emits_single_kv()
    {
        var target = new List<KeyValuePair<string, string>>();
        FieldMaskFormatters.CommaSeparated.Format("fields", new[] { "Id", "Customer.Name" }, target);

        target.Should().ContainSingle();
        target[0].Key.Should().Be("fields");
        target[0].Value.Should().Be("Id,Customer.Name");
    }

    [Fact]
    public void RepeatedKey_emits_one_kv_per_path()
    {
        var target = new List<KeyValuePair<string, string>>();
        FieldMaskFormatters.RepeatedKey.Format("fields", new[] { "Id", "Customer.Name" }, target);

        target.Should().HaveCount(2);
        target[0].Should().Be(new KeyValuePair<string, string>("fields", "Id"));
        target[1].Should().Be(new KeyValuePair<string, string>("fields", "Customer.Name"));
    }

    [Fact]
    public void BracketArray_appends_brackets_to_key()
    {
        var target = new List<KeyValuePair<string, string>>();
        FieldMaskFormatters.BracketArray.Format("fields", new[] { "Id", "Name" }, target);

        target.Should().HaveCount(2);
        target[0].Key.Should().Be("fields[]");
        target[0].Value.Should().Be("Id");
        target[1].Key.Should().Be("fields[]");
        target[1].Value.Should().Be("Name");
    }

    [Fact]
    public void Formatters_emit_nothing_for_empty_mask()
    {
        var target = new List<KeyValuePair<string, string>>();

        FieldMaskFormatters.CommaSeparated.Format("fields", Array.Empty<string>(), target);
        FieldMaskFormatters.RepeatedKey.Format("fields", Array.Empty<string>(), target);
        FieldMaskFormatters.BracketArray.Format("fields", Array.Empty<string>(), target);

        target.Should().BeEmpty();
    }

    // ---------- End-to-end via ApiRequest.WithFieldMask ----------

    [Fact]
    public async Task WithFieldMask_repeated_key_default_produces_repeated_query_params()
    {
        var handler = new TestHttpMessageHandler { ResponseStatus = System.Net.HttpStatusCode.NoContent };
        var client = new RestClient(new HttpClient(handler) { BaseAddress = new Uri("https://api.example.com/") });

        var mask = FieldMask<Order>.For(o => o.Id, o => o.Customer.Name);

        await client.Request("api/orders").WithFieldMask(mask).DeleteAsync();

        handler.LastRequest!.RequestUri!.Query.Should().Be("?fields=Id&fields=Customer.Name");
    }

    [Fact]
    public async Task WithFieldMask_comma_formatter_override_produces_single_key()
    {
        var handler = new TestHttpMessageHandler { ResponseStatus = System.Net.HttpStatusCode.NoContent };
        var client = new RestClient(new HttpClient(handler) { BaseAddress = new Uri("https://api.example.com/") });

        var mask = FieldMask<Order>.For(o => o.Id, o => o.Name);

        await client.Request("api/orders")
            .WithFieldMask(mask, formatter: FieldMaskFormatters.CommaSeparated)
            .DeleteAsync();

        // comma gets URL-encoded as %2C by Uri.EscapeDataString
        handler.LastRequest!.RequestUri!.Query.Should().Be("?fields=Id%2CName");
    }

    [Fact]
    public async Task WithFieldMask_custom_key_overrides_default()
    {
        var handler = new TestHttpMessageHandler { ResponseStatus = System.Net.HttpStatusCode.NoContent };
        var options = new RestClientOptions { BaseAddress = "https://api.example.com/" };
        var client = new RestClient(new HttpClient(handler), options);

        var mask = FieldMask<Order>.For(o => o.Id);

        await client.Request("api/orders").WithFieldMask(mask, key: "select").DeleteAsync();

        handler.LastRequest!.RequestUri!.Query.Should().Be("?select=Id");
    }

    [Fact]
    public async Task WithFieldMask_options_default_formatter_is_used()
    {
        var handler = new TestHttpMessageHandler { ResponseStatus = System.Net.HttpStatusCode.NoContent };
        var options = new RestClientOptions
        {
            BaseAddress = "https://api.example.com/",
            FieldMaskFormatter = FieldMaskFormatters.CommaSeparated,
        };
        var client = new RestClient(new HttpClient(handler), options);

        var mask = FieldMask<Order>.For(o => o.Id, o => o.Name);

        await client.Request("api/orders").WithFieldMask(mask).DeleteAsync();

        handler.LastRequest!.RequestUri!.Query.Should().Be("?fields=Id%2CName");
    }

    // ---------- Exclude + composition ----------

    [Fact]
    public void Exclude_removes_member_path()
    {
        var mask = FieldMask<Order>.For(o => o.Id, o => o.Name)
            .Exclude(o => o.Id);

        mask.Paths.Should().Equal("Name");
    }

    [Fact]
    public void Exclude_removes_string_path()
    {
        var mask = FieldMask<Order>.FromPaths("Id", "Name")
            .Exclude("Id");

        mask.Paths.Should().Equal("Name");
    }

    [Fact]
    public void Exclude_of_absent_path_is_noop()
    {
        var mask = FieldMask<Order>.For(o => o.Id)
            .Exclude(o => o.Name);

        mask.Paths.Should().Equal("Id");
    }

    [Fact]
    public void Exclude_rejects_empty_string_path()
    {
        var mask = FieldMask<Order>.Create();

        ((Action)(() => mask.Exclude((string)null!))).Should().Throw<ArgumentException>();
        ((Action)(() => mask.Exclude(""))).Should().Throw<ArgumentException>();
    }

    [Fact]
    public void UnionWith_adds_paths_deduplicated()
    {
        var a = FieldMask<Order>.For(o => o.Id, o => o.Name);
        var b = FieldMask<Order>.For(o => o.Name, o => o.Customer.Address.City);

        a.UnionWith(b);

        a.Paths.Should().Equal("Id", "Name", "Customer.Address.City");
    }

    [Fact]
    public void UnionWith_self_is_noop()
    {
        var a = FieldMask<Order>.For(o => o.Id);
        a.UnionWith(a);

        a.Paths.Should().Equal("Id");
    }

    [Fact]
    public void ExceptWith_removes_all_paths_of_other()
    {
        var a = FieldMask<Order>.For(o => o.Id, o => o.Name, o => o.Customer.Name);
        var b = FieldMask<Order>.For(o => o.Name, o => o.Customer.Name);

        a.ExceptWith(b);

        a.Paths.Should().Equal("Id");
    }

    [Fact]
    public void ExceptWith_self_clears_the_mask()
    {
        var a = FieldMask<Order>.For(o => o.Id, o => o.Name);
        a.ExceptWith(a);

        a.IsEmpty.Should().BeTrue();
    }

    [Fact]
    public void Static_Union_merges_without_mutating_inputs()
    {
        var a = FieldMask<Order>.For(o => o.Id);
        var b = FieldMask<Order>.For(o => o.Name);

        var merged = FieldMask<Order>.Union(a, b);

        merged.Paths.Should().Equal("Id", "Name");
        a.Paths.Should().Equal("Id");
        b.Paths.Should().Equal("Name");
    }

    [Fact]
    public async Task WithFieldMask_empty_mask_is_noop()
    {
        var handler = new TestHttpMessageHandler { ResponseStatus = System.Net.HttpStatusCode.NoContent };
        var client = new RestClient(new HttpClient(handler) { BaseAddress = new Uri("https://api.example.com/") });

        var mask = FieldMask<Order>.Create();

        await client.Request("api/orders").WithFieldMask(mask).DeleteAsync();

        handler.LastRequest!.RequestUri!.Query.Should().BeEmpty();
    }

    [Fact]
    public void Selectors_use_JsonPropertyName_when_present()
    {
        // Generated models carry [JsonPropertyName]; the mask must name the wire field, not the C# one.
        var mask = FieldMask<WireOrder>.For(o => o.Id, o => o.Buyer.FullName, o => o.Untagged);

        mask.Paths.Should().Equal("order_id", "buyer.full_name", "Untagged");
    }

    public sealed record WireBuyer([property: System.Text.Json.Serialization.JsonPropertyName("full_name")] string FullName);

    public sealed record WireOrder(
        [property: System.Text.Json.Serialization.JsonPropertyName("order_id")] int Id,
        [property: System.Text.Json.Serialization.JsonPropertyName("buyer")] WireBuyer Buyer,
        string Untagged);
}
