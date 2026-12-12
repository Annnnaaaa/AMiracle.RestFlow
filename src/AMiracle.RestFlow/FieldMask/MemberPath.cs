using System.Linq.Expressions;
using System.Reflection;
using System.Text.Json.Serialization;

namespace AMiracle.RestFlow.FieldMask;

/// <summary>
/// Extracts a dotted member path from a <see cref="LambdaExpression"/>.
/// Unwraps <c>Convert</c>/<c>ConvertChecked</c> nodes (boxing for <c>object?</c> returns).
/// Supports only member access chains rooted at the lambda parameter.
/// Each segment is the member's <see cref="JsonPropertyNameAttribute"/> name when it has one —
/// the name on the wire, matching what the <c>FieldsOf</c> generator emits — else its C# name.
/// </summary>
internal static class MemberPath
{
    public static string Extract(LambdaExpression lambda)
    {
        var body = Unwrap(lambda.Body);
        var parts = new List<string>(4);
        var current = body;

        while (current is MemberExpression member)
        {
            parts.Add(WireName(member.Member));
            current = Unwrap(member.Expression ?? throw new ArgumentException(
                "Static member access is not supported in field masks.", nameof(lambda)));
        }

        if (current is not ParameterExpression)
        {
            throw new ArgumentException(
                $"Field mask selector must be a simple member access chain (e.g. x => x.A.B). Got: {lambda.Body}.",
                nameof(lambda));
        }

        if (parts.Count == 0)
        {
            throw new ArgumentException(
                "Field mask selector cannot be the parameter itself (e.g. x => x).",
                nameof(lambda));
        }

        parts.Reverse();
        return string.Join(".", parts);
    }

    private static string WireName(MemberInfo member)
        => member.GetCustomAttribute<JsonPropertyNameAttribute>()?.Name ?? member.Name;

    private static Expression Unwrap(Expression e)
    {
        while (e is UnaryExpression { NodeType: ExpressionType.Convert or ExpressionType.ConvertChecked } u)
        {
            e = u.Operand;
        }
        return e;
    }
}
