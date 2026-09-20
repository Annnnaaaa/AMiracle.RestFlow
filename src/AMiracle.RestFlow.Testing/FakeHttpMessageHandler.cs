using System.Net;
using System.Net.Http.Headers;
using System.Text;

namespace AMiracle.RestFlow.Testing;

/// <summary>
/// In-memory <see cref="HttpMessageHandler"/> for unit-testing code that uses
/// <see cref="HttpClient"/>. Records every request via <see cref="Recorder"/>
/// and responds via (in priority order):
/// <list type="number">
///   <item>a matching rule configured with <see cref="When"/>,</item>
///   <item>the queue set up by <see cref="EnqueueResponse"/> / <see cref="EnqueueJson"/>,</item>
///   <item>the default fallback (<see cref="DefaultStatus"/>, <see cref="DefaultBody"/>, <see cref="DefaultContentType"/>).</item>
/// </list>
/// </summary>
/// <example>
/// <code>
/// var fake = new FakeHttpMessageHandler();
/// fake.When(req =&gt; req.Method == HttpMethod.Get &amp;&amp; req.RequestUri!.AbsolutePath == "/api/orders/42")
///     .RespondJson("""{"id":42,"name":"Widget"}""");
///
/// var client = new HttpClient(fake) { BaseAddress = new Uri("https://api.example.com/") };
/// var rest = new RestClient(client);
///
/// var order = await rest.GetAsync&lt;Order&gt;("api/orders/{id}", ("id", 42));
///
/// fake.Recorder.Requests.Should().HaveCount(1);
/// </code>
/// </example>
public sealed class FakeHttpMessageHandler : HttpMessageHandler
{
    private readonly List<Rule> _rules = new();
    private readonly Queue<CannedResponse> _queue = new();

    /// <summary>Captures every request that reaches this handler.</summary>
    public RequestRecorder Recorder { get; } = new();

    /// <summary>Default response status when no rule matches and the queue is empty.</summary>
    public HttpStatusCode DefaultStatus { get; set; } = HttpStatusCode.OK;

    /// <summary>Default response body.</summary>
    public string DefaultBody { get; set; } = string.Empty;

    /// <summary>Default response content type.</summary>
    public string DefaultContentType { get; set; } = "application/json";

    /// <summary>Start a new rule with a predicate over the request.</summary>
    public RuleBuilder When(Func<HttpRequestMessage, bool> predicate)
    {
        var rule = new Rule(predicate);
        _rules.Add(rule);
        return new RuleBuilder(rule);
    }

    /// <summary>Enqueue a single canned response. Consumed in FIFO order.</summary>
    public FakeHttpMessageHandler EnqueueResponse(HttpStatusCode status, string body = "", string contentType = "application/json")
    {
        _queue.Enqueue(new CannedResponse(status, body, contentType));
        return this;
    }

    /// <summary>Enqueue a JSON response body with the given status.</summary>
    public FakeHttpMessageHandler EnqueueJson(string json, HttpStatusCode status = HttpStatusCode.OK)
        => EnqueueResponse(status, json, "application/json");

    /// <inheritdoc />
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        await Recorder.RecordAsync(request, cancellationToken).ConfigureAwait(false);

        foreach (var rule in _rules)
        {
            if (!rule.Matches(request)) continue;
            rule.HitCount++;
            if (rule.Responder is not null)
                return await rule.Responder(request, cancellationToken).ConfigureAwait(false);
            if (rule.Canned is { } canned)
                return Build(canned);
        }

        if (_queue.Count > 0) return Build(_queue.Dequeue());

        return Build(new CannedResponse(DefaultStatus, DefaultBody, DefaultContentType));
    }

    private static HttpResponseMessage Build(CannedResponse canned)
    {
        var res = new HttpResponseMessage(canned.Status);
        if (canned.Body.Length > 0)
        {
            res.Content = new StringContent(canned.Body, Encoding.UTF8);
            res.Content.Headers.ContentType = new MediaTypeHeaderValue(canned.ContentType);
        }
        else
        {
            res.Content = new ByteArrayContent([]);
        }
        return res;
    }

    internal readonly record struct CannedResponse(HttpStatusCode Status, string Body, string ContentType);

    internal sealed class Rule
    {
        public Rule(Func<HttpRequestMessage, bool> predicate) { Predicate = predicate; }
        public Func<HttpRequestMessage, bool> Predicate { get; }
        public Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>>? Responder { get; set; }
        public CannedResponse? Canned { get; set; }
        public int HitCount { get; set; }
        public bool Matches(HttpRequestMessage req) => Predicate(req);
    }

    /// <summary>Fluent configuration of a single matched rule.</summary>
    public sealed class RuleBuilder
    {
        private readonly Rule _rule;
        internal RuleBuilder(Rule rule) { _rule = rule; }

        /// <summary>How many requests this rule has matched so far — assert call counts per route.</summary>
        public int HitCount => _rule.HitCount;

        /// <summary>Respond with the given status, body, and content type.</summary>
        /// <returns>This builder, so the rule can be held on to and its <see cref="HitCount"/> asserted.</returns>
        public RuleBuilder Respond(HttpStatusCode status, string body = "", string contentType = "application/json")
        {
            _rule.Canned = new CannedResponse(status, body, contentType);
            return this;
        }

        /// <summary>Respond with a JSON body (content-type <c>application/json</c>).</summary>
        public RuleBuilder RespondJson(string json, HttpStatusCode status = HttpStatusCode.OK)
            => Respond(status, json, "application/json");

        /// <summary>Respond with an RFC 7807 Problem Details body (content-type <c>application/problem+json</c>).</summary>
        public RuleBuilder RespondProblem(string json, HttpStatusCode status)
            => Respond(status, json, "application/problem+json");

        /// <summary>Respond with a fully custom handler delegate.</summary>
        public RuleBuilder RespondWith(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> responder)
        {
            _rule.Responder = responder;
            return this;
        }
    }
}
