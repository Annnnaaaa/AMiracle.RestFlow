using System.Text;
using AMiracle.RestFlow.Internal;
using FluentAssertions;
using Xunit;

namespace AMiracle.RestFlow.Tests;

/// <summary>
/// The wire format, checked against the WHATWG HTML "event stream interpretation" rules. Each
/// expected value is derived by hand from the spec text, not from the implementation.
/// </summary>
public class SseParserTests
{
    private static async Task<List<ServerSentEvent<string>>> ParseAsync(string wire, int bytesPerRead = int.MaxValue)
    {
        var stream = new TrickleStream(Encoding.UTF8.GetBytes(wire), bytesPerRead);
        var events = new List<ServerSentEvent<string>>();
        await foreach (var e in SseParser.ParseAsync(stream, CancellationToken.None))
            events.Add(e);
        return events;
    }

    [Fact]
    public async Task A_blank_line_dispatches_the_event()
    {
        var events = await ParseAsync("data: hello\n\n");

        events.Should().Equal(new ServerSentEvent<string>("message", "hello", null, null));
    }

    [Fact]
    public async Task Multiple_data_lines_join_with_line_feeds()
    {
        var events = await ParseAsync("data: first\ndata: second\n\n");

        events.Single().Data.Should().Be("first\nsecond");
    }

    [Fact]
    public async Task Event_field_sets_the_type_for_one_event_only()
    {
        var events = await ParseAsync("event: update\ndata: a\n\ndata: b\n\n");

        events.Select(e => e.EventType).Should().Equal("update", "message");
    }

    [Fact]
    public async Task Comment_lines_are_ignored()
    {
        var events = await ParseAsync(": keep-alive\ndata: a\n: another\n\n");

        events.Should().ContainSingle().Which.Data.Should().Be("a");
    }

    [Theory]
    [InlineData("data:nospace\n\n", "nospace")]
    [InlineData("data: one space\n\n", "one space")]
    [InlineData("data:  two spaces\n\n", " two spaces")]
    [InlineData("data: a:b:c\n\n", "a:b:c")]
    public async Task Exactly_one_leading_space_is_stripped_from_the_value(string wire, string expected)
    {
        var events = await ParseAsync(wire);

        events.Single().Data.Should().Be(expected);
    }

    [Fact]
    public async Task Crlf_cr_and_lf_all_end_a_line()
    {
        var events = await ParseAsync("data: a\r\n\r\ndata: b\r\rdata: c\n\n");

        events.Select(e => e.Data).Should().Equal("a", "b", "c");
    }

    [Fact]
    public async Task Last_event_id_carries_over_to_later_events()
    {
        var events = await ParseAsync("id: 7\ndata: a\n\ndata: b\n\nid: 8\ndata: c\n\n");

        events.Select(e => e.LastEventId).Should().Equal("7", "7", "8");
    }

    [Fact]
    public async Task Id_without_data_still_updates_the_last_event_id()
    {
        // The first block has no data, so nothing is dispatched — but its id sticks.
        var events = await ParseAsync("id: 3\n\ndata: a\n\n");

        events.Should().ContainSingle().Which.LastEventId.Should().Be("3");
    }

    [Fact]
    public async Task Id_containing_null_is_ignored()
    {
        var events = await ParseAsync("id: 1\ndata: a\n\nid: x\0y\ndata: b\n\n");

        events.Select(e => e.LastEventId).Should().Equal("1", "1");
    }

    [Fact]
    public async Task Retry_with_only_digits_sets_the_reconnection_interval()
    {
        var events = await ParseAsync("retry: 2500\ndata: a\n\nretry: soon\ndata: b\n\nretry: 12a\ndata: c\n\n");

        // Non-numeric retry values are ignored; the last valid one stays in effect.
        events.Select(e => e.ReconnectionInterval).Should().Equal(
            TimeSpan.FromMilliseconds(2500), TimeSpan.FromMilliseconds(2500), TimeSpan.FromMilliseconds(2500));
    }

    [Fact]
    public async Task A_block_without_data_is_not_dispatched_and_resets_the_type()
    {
        var events = await ParseAsync("event: ping\n\ndata: a\n\n");

        events.Should().Equal(new ServerSentEvent<string>("message", "a", null, null));
    }

    [Theory]
    [InlineData("data\n\n")]
    [InlineData("data:\n\n")]
    public async Task An_empty_data_field_dispatches_an_empty_event(string wire)
    {
        var events = await ParseAsync(wire);

        events.Should().ContainSingle().Which.Data.Should().BeEmpty();
    }

    [Fact]
    public async Task An_unterminated_event_at_end_of_stream_is_discarded()
    {
        var events = await ParseAsync("data: complete\n\ndata: cut off");

        events.Select(e => e.Data).Should().Equal("complete");
    }

    [Fact]
    public async Task Unknown_fields_are_ignored()
    {
        var events = await ParseAsync("foo: bar\ndata: a\n\n");

        events.Should().ContainSingle().Which.Data.Should().Be("a");
    }

    [Fact]
    public async Task A_leading_byte_order_mark_is_skipped()
    {
        // Without stripping it, the first field name would be "﻿data" and the event lost.
        var events = await ParseAsync("﻿data: a\n\n");

        events.Should().ContainSingle().Which.Data.Should().Be("a");
    }

    [Fact]
    public async Task Reads_split_at_every_byte_produce_the_same_events()
    {
        // One byte per read splits CR from LF and cuts the two-byte 'é' in half.
        var events = await ParseAsync("event: e\r\ndata: héllo\r\n\r\ndata: b\r\r", bytesPerRead: 1);

        events.Should().Equal(
            new ServerSentEvent<string>("e", "héllo", null, null),
            new ServerSentEvent<string>("message", "b", null, null));
    }
}
