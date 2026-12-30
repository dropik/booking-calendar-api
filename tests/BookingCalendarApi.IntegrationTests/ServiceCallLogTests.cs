using System.Net;
using System.Net.Sockets;
using System.ServiceModel;
using System.Text;

using BookingCalendarApi.Clients;
using BookingCalendarApi.IntegrationTests.Infrastructure;

using C59Service;

namespace BookingCalendarApi.IntegrationTests
{
    public class ServiceCallLogTests
    {
        private readonly LogRecorder _logs = new();

        private class Network : HttpMessageHandler
        {
            public Func<HttpResponseMessage> Answer { get; set; } = () => new HttpResponseMessage();
            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) => Task.FromResult(Answer());
        }

        // breaks while the answer is being read
        private class BrokenContent : HttpContent
        {
            protected override Task SerializeToStreamAsync(Stream stream, TransportContext? context) => throw new HttpRequestException(HttpRequestError.ResponseEnded, "secret.test");
            protected override bool TryComputeLength(out long length) { length = 0; return false; }
        }

        private Task<HttpResponseMessage> CallAsync(Func<HttpResponseMessage> answer)
        {
            var client = new HttpMessageInvoker(new ServiceCallLog("Test", _logs) { InnerHandler = new Network { Answer = answer } });
            return client.SendAsync(new HttpRequestMessage(HttpMethod.Get, "https://secret.test/v1/Get.cfm?password=secret"), CancellationToken.None);
        }

        [Fact]
        public async Task Unreadable_answers_are_passed_on()
        {
            var response = await CallAsync(() => new HttpResponseMessage(HttpStatusCode.BadGateway) { Content = new StringContent("<html><p>Mario Rossi", Encoding.UTF8, "text/html") });

            (await response.Content.ReadAsStringAsync()).Should().Be("<html><p>Mario Rossi");
            _logs.Lines.Should().ContainSingle().Which.Should().Contain(@"""Status"":502,""ContentType"":""text/html; charset=utf-8"",""Length"":20,""Unreadable"":""XmlException""").And.NotContain("Rossi");
        }

        [Fact]
        public async Task Failed_calls_are_logged_by_type_and_still_fail()
        {
            await FluentActions.Awaiting(() => CallAsync(() => throw new HttpRequestException(HttpRequestError.NameResolutionError, "secret.test")))
                .Should().ThrowAsync<HttpRequestException>();
            await FluentActions.Awaiting(() => CallAsync(() => new HttpResponseMessage { Content = new BrokenContent() }))
                .Should().ThrowAsync<HttpRequestException>();
            await FluentActions.Awaiting(() => CallAsync(() => throw new TaskCanceledException("secret")))
                .Should().ThrowAsync<TaskCanceledException>();

            _logs.Lines.Should().HaveCount(3).And.OnlyContain(line => line.Contains(@"""Operation"":""Get.cfm""") && !line.Contains("secret"));
            _logs.Lines[0].Should().Contain(@"""Error"":""HttpRequestException NameResolutionError""");
            _logs.Lines[1].Should().Contain(@"""Error"":""HttpRequestException ResponseEnded""");
            _logs.Lines[2].Should().Contain(@"""Error"":""TaskCanceledException""");
        }

        [Fact]
        public async Task Requests_are_the_same_bytes_with_and_without_the_log()
        {
            var plain = await SentBytesAsync(_ => { });
            var logged = await SentBytesAsync(client => client.Endpoint.EndpointBehaviors.Add(new ServiceCallLog.Behavior("Istat", _logs)));

            plain.Should().StartWith("POST /c59service HTTP/1.1").And.Contain("ultimoC59");
            logged.Should().Be(plain);
            _logs.Lines.Should().ContainSingle();
        }

        /// <summary>What a SOAP client writes on a local connection.</summary>
        private static async Task<string> SentBytesAsync(Action<EC59ServiceEndpointClient> configure)
        {
            using var listener = new TcpListener(IPAddress.Loopback, 0);
            listener.Start();
            var client = new EC59ServiceEndpointClient(new BasicHttpBinding(), new EndpointAddress($"http://127.0.0.1:{((IPEndPoint)listener.LocalEndpoint).Port}/c59service"));
            configure(client);

            var call = client.ultimoC59Async(new ultimoC59("user", "password", 555));
            using var connection = await listener.AcceptTcpClientAsync();
            var stream = connection.GetStream();
            var request = new StringBuilder();
            var buffer = new byte[8192];
            while (!request.ToString().Contains("Envelope>"))
            {
                var read = await stream.ReadAsync(buffer).AsTask().WaitAsync(TimeSpan.FromSeconds(10));
                read.Should().BePositive();
                request.Append(Encoding.UTF8.GetString(buffer, 0, read));
            }
            const string answer = @"<s:Envelope xmlns:s=""http://schemas.xmlsoap.org/soap/envelope/""><s:Body><n:ultimoC59Response xmlns:n=""http://movimentazione.manager.web.module.dtu.infotn.it/""/></s:Body></s:Envelope>";
            await stream.WriteAsync(Encoding.UTF8.GetBytes($"HTTP/1.1 200 OK\r\nContent-Type: text/xml; charset=utf-8\r\nContent-Length: {answer.Length}\r\nConnection: close\r\n\r\n{answer}"));
            await call;
            return System.Text.RegularExpressions.Regex.Replace(request.ToString(), @"127\.0\.0\.1:\d+", "host");
        }
    }
}
