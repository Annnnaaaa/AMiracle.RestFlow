namespace AMiracle.RestFlow.Gen.Core.Model;

/// <summary>A group of operations — typically one per OpenAPI tag.</summary>
public sealed class ServiceModel
{
    /// <summary>Tag name as it appears in the spec.</summary>
    public required string Tag { get; init; }

    /// <summary>Emitted interface name (e.g. <c>IOrders</c>).</summary>
    public required string InterfaceName { get; init; }

    /// <summary>Emitted implementation class name (e.g. <c>Orders</c>).</summary>
    public required string ClassName { get; init; }

    public string? Description { get; init; }

    public IReadOnlyList<OperationModel> Operations { get; init; } = Array.Empty<OperationModel>();
}

/// <summary>A single operation (one path + method combination).</summary>
public sealed class OperationModel
{
    /// <summary>C# method name (e.g. <c>GetOrderByIdAsync</c>).</summary>
    public required string MethodName { get; init; }

    /// <summary>Operation id from the spec (if any), or a synthesized id.</summary>
    public required string OperationId { get; init; }

    /// <summary>HTTP method: GET/POST/PUT/PATCH/DELETE/HEAD/OPTIONS.</summary>
    public required string HttpMethod { get; init; }

    /// <summary>Path template with <c>{name}</c> placeholders (as in the spec).</summary>
    public required string PathTemplate { get; init; }

    public string? Summary { get; init; }
    public string? Description { get; init; }

    public IReadOnlyList<ParameterModel> PathParameters { get; init; } = Array.Empty<ParameterModel>();
    public IReadOnlyList<ParameterModel> QueryParameters { get; init; } = Array.Empty<ParameterModel>();
    public IReadOnlyList<ParameterModel> HeaderParameters { get; init; } = Array.Empty<ParameterModel>();

    public BodyModel? Body { get; init; }

    /// <summary>2xx response type, or <c>null</c> when the op returns no body.</summary>
    public TypeRef? ResponseType { get; init; }

    /// <summary>
    /// When true, a <c>FieldMask&lt;T&gt;</c> parameter is emitted and mapped to the
    /// query parameter named <see cref="FieldMaskKey"/>.
    /// </summary>
    public bool HasFieldMask { get; init; }
    public string? FieldMaskKey { get; init; }
}

/// <summary>A parameter on an operation.</summary>
public sealed class ParameterModel
{
    /// <summary>Wire-level name (as declared in the spec).</summary>
    public required string WireName { get; init; }

    /// <summary>C# parameter name (camelCase, keyword-escaped).</summary>
    public required string CSharpName { get; init; }

    public required TypeRef Type { get; init; }
    public bool IsRequired { get; init; }
    public string? Description { get; init; }
}

/// <summary>Request body descriptor — currently JSON only.</summary>
public sealed class BodyModel
{
    public required TypeRef Type { get; init; }
    public bool IsRequired { get; init; }
    public string ContentType { get; init; } = "application/json";
    public string? Description { get; init; }
}
