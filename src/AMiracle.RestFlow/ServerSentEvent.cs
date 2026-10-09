namespace AMiracle.RestFlow;

/// <summary>
/// One event read from a <c>text/event-stream</c> response.
/// </summary>
/// <typeparam name="T">
/// Type of <see cref="Data"/>: <see cref="string"/> for the raw payload, or the type a
/// <see cref="System.Text.Json.Serialization.Metadata.JsonTypeInfo{T}"/> deserialized it into.
/// A JSON <c>null</c> payload yields <c>default</c>.
/// </typeparam>
/// <param name="EventType">The <c>event:</c> field, or <c>"message"</c> when the server sent none.</param>
/// <param name="Data">The event payload — every <c>data:</c> line, joined with <c>\n</c>.</param>
/// <param name="LastEventId">
/// The most recent <c>id:</c> the stream has sent, whether or not it was on this event — the value
/// to send back as <c>Last-Event-ID</c> when reconnecting. <c>null</c> until the first <c>id:</c>.
/// </param>
/// <param name="ReconnectionInterval">
/// The most recent <c>retry:</c> the stream has sent, or <c>null</c> if none. Reported, not acted
/// on: RestFlow does not reconnect on its own.
/// </param>
public readonly record struct ServerSentEvent<T>(
    string EventType,
    T Data,
    string? LastEventId,
    TimeSpan? ReconnectionInterval);
