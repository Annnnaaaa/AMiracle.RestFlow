using System.Collections;

namespace AMiracle.RestFlow.Patches;

/// <summary>
/// RFC 6902 JSON Patch document — an ordered list of operations.
/// Serialize via the built-in JSON options; send with <c>Content-Type: application/json-patch+json</c>.
/// </summary>
/// <example>
/// <code>
/// var patch = JsonPatch.Operations()
///     .Replace("/name", "newName")
///     .Remove("/tempField")
///     .Add("/tags/-", "hot");
///
/// await client.Request("api/orders/{id}")
///     .WithPath("id", 42)
///     .WithHeader("Content-Type", "application/json-patch+json")
///     .PatchAsync(patch);
/// </code>
/// </example>
public sealed class JsonPatch : IReadOnlyList<JsonPatchOperation>
{
    private readonly List<JsonPatchOperation> _ops = [];

    /// <summary>Create an empty patch document.</summary>
    public static JsonPatch Operations() => new();

    /// <summary>Number of operations in this document.</summary>
    public int Count => _ops.Count;

    /// <summary>Access an operation by index.</summary>
    public JsonPatchOperation this[int index] => _ops[index];

    /// <summary>Append an <c>add</c> operation.</summary>
    public JsonPatch Add(string path, object? value)
    {
        _ops.Add(new JsonPatchOperation("add", path, value));
        return this;
    }

    /// <summary>Append a <c>remove</c> operation.</summary>
    public JsonPatch Remove(string path)
    {
        _ops.Add(new JsonPatchOperation("remove", path));
        return this;
    }

    /// <summary>Append a <c>replace</c> operation.</summary>
    public JsonPatch Replace(string path, object? value)
    {
        _ops.Add(new JsonPatchOperation("replace", path, value));
        return this;
    }

    /// <summary>Append a <c>move</c> operation.</summary>
    public JsonPatch Move(string from, string path)
    {
        _ops.Add(new JsonPatchOperation("move", path, from: from));
        return this;
    }

    /// <summary>Append a <c>copy</c> operation.</summary>
    public JsonPatch Copy(string from, string path)
    {
        _ops.Add(new JsonPatchOperation("copy", path, from: from));
        return this;
    }

    /// <summary>Append a <c>test</c> operation.</summary>
    public JsonPatch Test(string path, object? value)
    {
        _ops.Add(new JsonPatchOperation("test", path, value));
        return this;
    }

    /// <summary>Append a pre-built operation.</summary>
    public JsonPatch Operation(JsonPatchOperation op)
    {
        _ops.Add(op ?? throw new ArgumentNullException(nameof(op)));
        return this;
    }

    /// <inheritdoc />
    public IEnumerator<JsonPatchOperation> GetEnumerator() => _ops.GetEnumerator();
    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
}
