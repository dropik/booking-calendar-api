using System.Net;
using System.Runtime.CompilerServices;
using System.ServiceModel.Channels;
using System.ServiceModel.Description;
using System.ServiceModel.Dispatcher;
using System.Text;
using System.Xml.Linq;

namespace BookingCalendarApi.IntegrationTests.Infrastructure
{
    /// <summary>
    /// Replaces the network below a generated SOAP client: bindings, addresses and serialization are the real ones,
    /// the http request is captured and answered with <see cref="ResponseBody"/>.
    /// </summary>
    public class SoapRecorder : HttpMessageHandler, IEndpointBehavior
    {
        private const string UPDATE_VARIABLE = "UPDATE_SOAP_MESSAGES";

        /// <summary>Content of the soap body to answer with.</summary>
        public string ResponseBody { get; set; } = "";
        public HttpStatusCode ResponseStatus { get; set; } = HttpStatusCode.OK;

        public Uri? Url { get; private set; }
        public string? ContentType { get; private set; }
        public string? SoapAction { get; private set; }
        public string Request { get; private set; } = "";

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Url = request.RequestUri;
            ContentType = request.Content!.Headers.ContentType!.ToString();
            SoapAction = request.Headers.TryGetValues("SOAPAction", out var values) ? values.Single() : null;
            Request = await request.Content.ReadAsStringAsync(cancellationToken);

            var envelope = XDocument.Parse(Request).Root!.Name.NamespaceName;
            var mediaType = request.Content.Headers.ContentType!.MediaType!;
            return new HttpResponseMessage(ResponseStatus)
            {
                Content = new StringContent($"<s:Envelope xmlns:s=\"{envelope}\"><s:Body>{ResponseBody}</s:Body></s:Envelope>", Encoding.UTF8, mediaType),
            };
        }

        /// <summary>
        /// Compares the last request with SoapMessages/{name}.xml. Prefixes and formatting are ignored, everything else counts.
        /// Set UPDATE_SOAP_MESSAGES=1 to record again after a deliberate change.
        /// </summary>
        public void ShouldMatch(string name, [CallerFilePath] string testFile = "")
        {
            var path = Path.Combine(Path.GetDirectoryName(testFile)!, "SoapMessages", $"{name}.xml");
            var actual = Normalize(XDocument.Parse(Request).Root!).ToString();
            if (System.Environment.GetEnvironmentVariable(UPDATE_VARIABLE) == "1")
            {
                File.WriteAllText(path, actual + "\n");
            }
            actual.Should().Be(File.ReadAllText(path).ReplaceLineEndings().TrimEnd());
        }

        // default namespaces instead of prefixes, so that only names, values and order are compared
        private static XElement Normalize(XElement element) => new(
            element.Name,
            element.Attributes().Where(a => !a.IsNamespaceDeclaration).OrderBy(a => a.Name.ToString()),
            element.HasElements ? element.Elements().Select(Normalize) : element.Value);

        void IEndpointBehavior.AddBindingParameters(ServiceEndpoint endpoint, BindingParameterCollection bindingParameters)
        {
            // what the application puts on top of the network stays, only the network is replaced
            var application = bindingParameters.Remove<Func<HttpClientHandler, HttpMessageHandler>>();
            bindingParameters.Add(new Func<HttpClientHandler, HttpMessageHandler>(network =>
            {
                if (application?.Invoke(network) is not DelegatingHandler handler)
                {
                    return this;
                }
                handler.InnerHandler = this;
                return handler;
            }));
        }

        void IEndpointBehavior.ApplyClientBehavior(ServiceEndpoint endpoint, ClientRuntime clientRuntime) { }
        void IEndpointBehavior.ApplyDispatchBehavior(ServiceEndpoint endpoint, EndpointDispatcher endpointDispatcher) { }
        void IEndpointBehavior.Validate(ServiceEndpoint endpoint) { }
    }
}
