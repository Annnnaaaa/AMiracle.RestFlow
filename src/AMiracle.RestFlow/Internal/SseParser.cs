using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text;

namespace AMiracle.RestFlow.Internal;

/// <summary>
/// Reads a <c>text/event-stream</c> body into events, following the WHATWG HTML
/// "event stream interpretation" algorithm (https://html.spec.whatwg.org/multipage/server-sent-events.html).
/// </summary>
/// <remarks>
/// Kept in-house so the core package takes no dependency on <c>System.Net.ServerSentEvents</c>,
/// which is a NuGet package on net8.0. The algorithm is short and fully specified; the tests pin it
/// against the spec's edge cases.
/// </remarks>
internal static class SseParser
{
    private const string DefaultEventType = "message";

    /// <summary>
    /// Always UTF-8 per the spec, whatever the Content-Type says. No preamble, so the decoder
    /// leaves a leading BOM in place and the parser can strip it explicitly — detecting BOMs
    /// would also let a UTF-16 BOM switch the decoding, which the spec forbids.
    /// </summary>
    private static readonly UTF8Encoding Utf8 = new(encoderShouldEmitUTF8Identifier: false);

    public static async IAsyncEnumerable<ServerSentEvent<string>> ParseAsync(
        Stream stream,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        // StreamReader ends a line at CRLF, LF or CR — exactly the spec's set — and copes with
        // a CR and LF arriving in separate reads.
        using var reader = new StreamReader(stream, Utf8, detectEncodingFromByteOrderMarks: false, bufferSize: 4096, leaveOpen: true);

        var data = new StringBuilder();
        string eventType = string.Empty;
        string? lastEventId = null;
        TimeSpan? retry = null;
        bool firstLine = true;

        while (await reader.ReadLineAsync(cancellationToken).ConfigureAwait(false) is { } line)
        {
            if (firstLine)
            {
                firstLine = false;
                if (line.Length > 0 && line[0] == '﻿') line = line[1..];
            }

            if (line.Length == 0)
            {
                // Dispatch. A block with no data line sends nothing, but still clears the type.
                if (data.Length > 0)
                {
                    data.Length--; // drop the trailing LF the last data line appended
                    yield return new ServerSentEvent<string>(
                        eventType.Length == 0 ? DefaultEventType : eventType,
                        data.ToString(),
                        lastEventId,
                        retry);
                }
                data.Clear();
                eventType = string.Empty;
                continue;
            }

            if (line[0] == ':') continue; // comment

            string field, value;
            int colon = line.IndexOf(':');
            if (colon < 0)
            {
                field = line;
                value = string.Empty;
            }
            else
            {
                field = line[..colon];
                int start = colon + 1;
                if (start < line.Length && line[start] == ' ') start++;
                value = line[start..];
            }

            switch (field)
            {
                case "event":
                    eventType = value;
                    break;
                case "data":
                    data.Append(value).Append('\n');
                    break;
                case "id":
                    if (!value.Contains('\0')) lastEventId = value;
                    break;
                case "retry":
                    if (value.Length > 0 && IsAsciiDigits(value)
                        && int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out int ms))
                        retry = TimeSpan.FromMilliseconds(ms);
                    break;
                // Any other field is ignored.
            }
        }

        // End of stream: an event without its closing blank line is discarded, per the spec.
    }

    private static bool IsAsciiDigits(string value)
    {
        foreach (char c in value)
            if (c is < '0' or > '9') return false;
        return true;
    }
}
