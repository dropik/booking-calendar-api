using System.Net;

using BookingCalendarApi.IntegrationTests.Infrastructure;

namespace BookingCalendarApi.IntegrationTests
{
    public class LoggingTests : ApiTest
    {
        public LoggingTests(ApiFixture fixture) : base(fixture) { }

        [Fact]
        public async Task Iperbooking_credentials_are_never_logged()
        {
            // Iperbooking takes its credentials in the query string, so no request url may reach the logs
            var (structure, client) = await StructureWithUserAsync();
            var console = Console.Out;
            using var output = new StringWriter();
            Console.SetOut(TextWriter.Synchronized(output));
            try
            {
                var response = await client.GetAsync("/api/v1/bookings?from=2023-06-01&to=2023-06-02");
                response.StatusCode.Should().Be(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
            }
            finally
            {
                Console.SetOut(console);
            }

            Iperbooking.Requests.Should().Contain(r => r.Query["password"] == structure.IperbookingPassword);
            var logs = output.ToString();
            logs.Should().Contain("/api/v1/bookings", "requests to the API itself are logged");
            logs.Should().NotContain(structure.IperbookingPassword).And.NotContain(structure.IperbookingUsername).And.NotContain("iperbooking.test");
        }
    }
}
