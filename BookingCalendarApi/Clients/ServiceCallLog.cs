using System.Diagnostics;
using System.ServiceModel.Channels;
using System.ServiceModel.Description;
using System.ServiceModel.Dispatcher;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Web;
using System.Xml.Linq;

namespace BookingCalendarApi.Clients
{
    /// <summary>
    /// Logs how the external services behave in production, to build realistic fakes of them for the tests: one line for each
    /// call, with its duration, its outcome and a <see cref="ResponseSummary"/>. It never logs urls, requests or data, and
    /// never changes or fails a call.
    /// </summary>
    public class ServiceCallLog : DelegatingHandler
    {
        private static readonly JsonSerializerOptions _json = new()
        {
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
            Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        };

        private readonly string _service;
        private readonly ILogger _logger;

        public ServiceCallLog(string service, ILogger<ServiceCallLog> logger)
        {
            _service = service;
            _logger = logger;
        }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var sent = request.Content == null ? "" : await request.Content.ReadAsStringAsync(cancellationToken);
            var watch = Stopwatch.StartNew();
            try
            {
                var response = await base.SendAsync(request, cancellationToken);
                // read here to measure it, the client then gets it from memory
                await response.Content.LoadIntoBufferAsync(cancellationToken);
                await LogAsync(request, sent, watch.ElapsedMilliseconds, response);
                return response;
            }
            catch (Exception exception)
            {
                Log(request, sent, watch.ElapsedMilliseconds, new Call { Error = Describe(exception) });
                throw;
            }
        }

        // only the types: the messages can contain addresses
        private static string Describe(Exception exception)
        {
            var type = exception.GetType().Name;
            return exception is HttpRequestException { HttpRequestError: var error } ? $"{type} {error}" : type;
        }

        private async Task LogAsync(HttpRequestMessage request, string sent, long duration, HttpResponseMessage response)
        {
            var call = new Call
            {
                Status = (int)response.StatusCode,
                ContentType = response.Content.Headers.ContentType?.ToString(),
            };
            try
            {
                var body = await response.Content.ReadAsStringAsync();
                call.Length = body.Length;
                call.Fields = ResponseSummary.Of(body, SentValues(request, sent));
            }
            catch (Exception exception)
            {
                call.Unreadable = exception.GetType().Name;
            }
            Log(request, sent, duration, call);
        }

        private void Log(HttpRequestMessage request, string sent, long duration, Call call)
        {
            call.Service = _service;
            call.Milliseconds = duration;
            try
            {
                call.Operation = Operation(request, sent);
            }
            catch (Exception)
            {
                call.Operation = "unknown";
            }
            _logger.LogInformation("Service call {Call}", JsonSerializer.Serialize(call, _json));
        }

        private static IEnumerable<string> SentValues(HttpRequestMessage request, string sent)
        {
            var query = HttpUtility.ParseQueryString(request.RequestUri!.Query);
            var values = query.AllKeys.Select(key => query[key] ?? "");
            return sent.Length == 0 ? values : values.Concat(ResponseSummary.ValuesOf(sent));
        }

        // of a SOAP message it is the only element of the body, otherwise the page that is called
        private static string Operation(HttpRequestMessage request, string sent) =>
            sent.StartsWith('<')
                ? XDocument.Parse(sent).Root!.Elements().Last().Elements().First().Name.LocalName
                : request.RequestUri!.Segments.Last();

        private class Call
        {
            public string Service { get; set; } = "";
            public string Operation { get; set; } = "";
            public long Milliseconds { get; set; }
            public string? Error { get; set; }
            public int? Status { get; set; }
            public string? ContentType { get; set; }
            public int? Length { get; set; }
            public string? Unreadable { get; set; }
            public SortedDictionary<string, SortedDictionary<string, int>>? Fields { get; set; }
        }

        /// <summary>Puts the log below a generated SOAP client.</summary>
        public class Behavior : IEndpointBehavior
        {
            private readonly string _service;
            private readonly ILogger<ServiceCallLog> _logger;

            public Behavior(string service, ILogger<ServiceCallLog> logger)
            {
                _service = service;
                _logger = logger;
            }

            public void AddBindingParameters(ServiceEndpoint endpoint, BindingParameterCollection bindingParameters)
                => bindingParameters.Add(new Func<HttpClientHandler, HttpMessageHandler>(network => new ServiceCallLog(_service, _logger) { InnerHandler = network }));

            public void ApplyClientBehavior(ServiceEndpoint endpoint, ClientRuntime clientRuntime) { }
            public void ApplyDispatchBehavior(ServiceEndpoint endpoint, EndpointDispatcher endpointDispatcher) { }
            public void Validate(ServiceEndpoint endpoint) { }
        }
    }
}
