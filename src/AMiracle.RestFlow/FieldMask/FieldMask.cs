using System.Linq.Expressions;

namespace AMiracle.RestFlow.FieldMask;

/// <summary>
/// A strongly-typed set of field paths for <typeparamref name="T"/>. Used to express
/// partial-response/partial-update selectors as dotted paths (e.g. <c>"name"</c>,
/// <c>"address.city"</c>). Rendered to the wire by an <see cref="IFieldMaskFormatter"/>.
/// </summary>
/// <example>
/// <code>
/// var mask = FieldMask&lt;Order&gt;.For(
///     o =&gt; o.Id,
///     o =&gt; o.Customer.Name);
///
/// // or via raw paths:
/// var mask = FieldMask&lt;Order&gt;.FromPaths("Id", "Customer.Name");
/// </code>
/// </example>
public sealed class FieldMask<T>
{
    private readonly List<string> _paths = new();

    /// <summary>Create an empty mask.</summary>
    public static FieldMask<T> Create() => new();

    /// <summary>Create a mask from strongly-typed member selectors.</summary>
    public static FieldMask<T> For(params Expression<Func<T, object?>>[] selectors)
    {
        var mask = new FieldMask<T>();
        if (selectors is null) return mask;
        foreach (var s in selectors) mask.Include(s);
        return mask;
    }

    /// <summary>Create a mask from raw dotted paths (no validation against <typeparamref name="T"/>).</summary>
    public static FieldMask<T> FromPaths(params string[] paths)
    {
        var mask = new FieldMask<T>();
        if (paths is null) return mask;
        foreach (var p in paths) mask.Include(p);
        return mask;
    }

    /// <summary>Append a member selector. Chainable.</summary>
    public FieldMask<T> Include(Expression<Func<T, object?>> selector)
    {
        if (selector is null) throw new ArgumentNullException(nameof(selector));
        var path = MemberPath.Extract(selector);
        if (!_paths.Contains(path, StringComparer.Ordinal)) _paths.Add(path);
        return this;
    }

    /// <summary>Append a raw dotted path. Chainable.</summary>
    public FieldMask<T> Include(string path)
    {
        if (string.IsNullOrWhiteSpace(path)) throw new ArgumentException("Path cannot be empty.", nameof(path));
        if (!_paths.Contains(path, StringComparer.Ordinal)) _paths.Add(path);
        return this;
    }

    /// <summary>Remove a previously-included member selector. No-op if absent. Chainable.</summary>
    public FieldMask<T> Exclude(Expression<Func<T, object?>> selector)
    {
        if (selector is null) throw new ArgumentNullException(nameof(selector));
        var path = MemberPath.Extract(selector);
        _paths.Remove(path);
        return this;
    }

    /// <summary>Remove a previously-included raw dotted path. No-op if absent. Chainable.</summary>
    public FieldMask<T> Exclude(string path)
    {
        if (string.IsNullOrWhiteSpace(path)) throw new ArgumentException("Path cannot be empty.", nameof(path));
        _paths.Remove(path);
        return this;
    }

    /// <summary>Add every path from <paramref name="other"/> to this mask (deduplicated). Chainable.</summary>
    public FieldMask<T> UnionWith(FieldMask<T> other)
    {
        if (other is null) throw new ArgumentNullException(nameof(other));
        if (ReferenceEquals(other, this)) return this;
        foreach (var p in other._paths)
            if (!_paths.Contains(p, StringComparer.Ordinal)) _paths.Add(p);
        return this;
    }

    /// <summary>Remove every path in <paramref name="other"/> from this mask. Chainable.</summary>
    public FieldMask<T> ExceptWith(FieldMask<T> other)
    {
        if (other is null) throw new ArgumentNullException(nameof(other));
        if (ReferenceEquals(other, this)) { _paths.Clear(); return this; }
        foreach (var p in other._paths) _paths.Remove(p);
        return this;
    }

    /// <summary>Merge two masks into a new instance (neither argument is mutated).</summary>
    public static FieldMask<T> Union(FieldMask<T> left, FieldMask<T> right)
    {
        if (left is null) throw new ArgumentNullException(nameof(left));
        if (right is null) throw new ArgumentNullException(nameof(right));
        var merged = new FieldMask<T>();
        foreach (var p in left._paths) merged._paths.Add(p);
        foreach (var p in right._paths)
            if (!merged._paths.Contains(p, StringComparer.Ordinal)) merged._paths.Add(p);
        return merged;
    }

    /// <summary>All collected paths, in insertion order, with duplicates removed.</summary>
    public IReadOnlyList<string> Paths => _paths;

    /// <summary>Number of paths.</summary>
    public int Count => _paths.Count;

    /// <summary>True when no paths have been added.</summary>
    public bool IsEmpty => _paths.Count == 0;
}
