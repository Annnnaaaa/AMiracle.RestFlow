using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace AMiracle.RestFlow.Gen.Core.Internal;

/// <summary>
/// Lowers the parts of OpenAPI 3.1 that the Microsoft.OpenApi 1.6 reader does not natively
/// understand onto their 3.0 equivalents, so downstream parsing can proceed unchanged.
/// This is deliberately narrow: it only rewrites what the generator actually consumes.
///
/// Supported rewrites:
/// <list type="bullet">
///   <item><description><c>type: ["string", "null"]</c> → <c>type: "string", nullable: true</c></description></item>
///   <item><description><c>type: ["null"]</c> (degenerate) → dropped; <c>nullable: true</c> is set</description></item>
///   <item><description><c>$schema</c> / <c>$id</c> top-level keywords are removed (ignored)</description></item>
///   <item><description><c>openapi: "3.1.x"</c> is rewritten to <c>"3.0.3"</c></description></item>
/// </list>
/// </summary>
internal static class OpenApi31Shim
{
    /// <summary>
    /// Returns <paramref name="bytes"/> unchanged if the spec is not OpenAPI 3.1. If it is,
    /// returns a new UTF-8 JSON buffer with 3.1-only constructs lowered to 3.0.
    /// </summary>
    public static byte[] NormalizeIfNeeded(byte[] bytes)
    {
        // Only JSON specs are handled here. YAML callers should convert upstream.
        if (bytes.Length == 0 || bytes[0] != (byte)'{')
            return bytes;

        JsonNode? root;
        try
        {
            root = JsonNode.Parse(bytes);
        }
        catch (JsonException)
        {
            return bytes;
        }
        if (root is not JsonObject doc) return bytes;

        var versionNode = doc["openapi"];
        if (versionNode is null) return bytes;
        var version = versionNode.GetValue<string>();
        if (!version.StartsWith("3.1", StringComparison.Ordinal)) return bytes;

        // Drop non-semantic JSON Schema keywords at the root.
        doc.Remove("$schema");
        doc.Remove("$id");

        doc["openapi"] = "3.0.3";

        Walk(doc);

        return Encoding.UTF8.GetBytes(doc.ToJsonString());
    }

    private static void Walk(JsonNode? node)
    {
        switch (node)
        {
            case JsonObject obj:
                RewriteTypeArray(obj);
                foreach (var kv in obj.ToArray())
                    Walk(kv.Value);
                break;
            case JsonArray arr:
                foreach (var item in arr)
                    Walk(item);
                break;
        }
    }

    private static void RewriteTypeArray(JsonObject obj)
    {
        if (obj["type"] is not JsonArray typeArr) return;

        var kept = new List<string>();
        bool sawNull = false;
        foreach (var item in typeArr)
        {
            if (item is null) { sawNull = true; continue; }
            if (item.GetValueKind() != JsonValueKind.String) continue;
            var s = item.GetValue<string>();
            if (string.Equals(s, "null", StringComparison.Ordinal)) sawNull = true;
            else kept.Add(s);
        }

        // Replace array with a scalar; set nullable if we saw "null".
        obj.Remove("type");
        if (kept.Count == 1)
            obj["type"] = kept[0];
        else if (kept.Count > 1)
        {
            // Heterogeneous union: the generator downgrades these to JsonElement via
            // IsNonDiscriminatedUnion. Emit anyOf to keep that path; leave type unset.
            var anyOf = new JsonArray();
            foreach (var t in kept) anyOf.Add(new JsonObject { ["type"] = t });
            obj["anyOf"] = anyOf;
        }
        // If kept.Count == 0 we leave type unset — schema effectively becomes "any".

        if (sawNull)
            obj["nullable"] = true;
    }
}
