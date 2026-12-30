using System.Net;

using BookingCalendarApi.IntegrationTests.Infrastructure;

namespace BookingCalendarApi.IntegrationTests
{
    public class LoggingTests : ApiTest
    {
        public LoggingTests(ApiFixture fixture) : base(fixture) { }

        private static async Task<string> LogsOfAsync(Func<Task> action)
        {
            var console = Console.Out;
            using var output = new StringWriter();
            Console.SetOut(TextWriter.Synchronized(output));
            try
            {
                await action();
            }
            finally
            {
                Console.SetOut(console);
            }
            return output.ToString();
        }

        [Fact]
        public async Task Unexpected_errors_are_logged()
        {
            var (_, client) = await StructureWithUserAsync();

            var logs = await LogsOfAsync(() => client.GetAsync("/api/v1/floors/12345"));

            logs.Should().Contain("Unexpected error").And.Contain("System.InvalidOperationException: Sequence contains no elements");
        }

        [Fact]
        public async Task Iperbooking_credentials_are_never_logged()
        {
            // Iperbooking takes its credentials in the query string, so no request url may reach the logs
            var (structure, client) = await StructureWithUserAsync();

            var logs = await LogsOfAsync(async () =>
            {
                var response = await client.GetAsync("/api/v1/bookings?from=2023-06-01&to=2023-06-02");
                response.StatusCode.Should().Be(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
            });

            Iperbooking.Requests.Should().Contain(r => r.Query["password"] == structure.IperbookingPassword);
            logs.Should().Contain("/api/v1/bookings", "requests to the API itself are logged");
            logs.Should().Contain(@"""Service"":""Iperbooking"",""Operation"":""GetBookings.cfm""", "the calls are logged without their url");
            logs.Should().NotContain(structure.IperbookingPassword).And.NotContain(structure.IperbookingUsername).And.NotContain("iperbooking.test");
        }
    }
}
