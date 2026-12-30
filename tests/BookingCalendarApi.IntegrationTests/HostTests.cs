using System.Net;

using BookingCalendarApi.IntegrationTests.Infrastructure;

using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;

namespace BookingCalendarApi.IntegrationTests
{
    public class HostTests : ApiTest
    {
        public HostTests(ApiFixture fixture) : base(fixture) { }

        private WebApplicationFactory<Program> FactoryWith(string setting, string? value) => Fixture.Factory().WithWebHostBuilder(builder =>
            builder.ConfigureAppConfiguration((_, configuration) => configuration.AddInMemoryCollection(new Dictionary<string, string?> { [setting] = value })));

        [Fact]
        public async Task Health_reports_the_version_and_the_database()
        {
            await using var factory = FactoryWith("APP_COMMIT_SHA", "abc123");

            var response = await factory.CreateClient().GetAsync("/health");

            response.StatusCode.Should().Be(HttpStatusCode.OK);
            (await response.Content.ReadAsStringAsync()).Should().Be("""{"commit":"abc123","database":"ok"}""");
        }

        [Fact]
        public async Task Health_fails_without_details_when_the_database_is_unreachable()
        {
            await using var factory = FactoryWith("DB:ConnectionString", "Server=127.0.0.1;Port=1;Uid=someone;Pwd=secret");

            var response = await factory.CreateClient().GetAsync("/health");

            response.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);
            (await response.Content.ReadAsStringAsync()).Should().Be("""{"commit":"unknown","database":"fail"}""");
        }

        [Theory]
        [InlineData("DB:ConnectionString", "")]
        [InlineData("JWT:Key", "")]
        [InlineData("JWT:Key", "only-31-bytes-long-signing-key!")]
        [InlineData("JWT:Issuer", "")]
        [InlineData("FrontendUrl", "")]
        [InlineData("FrontendUrl", "calendar.test")]
        [InlineData("ApiSettings:Environment", "")]
        [InlineData("ApiSettings:Environment", "Prod")]
        public async Task Startup_fails_when_a_setting_is_missing_or_invalid(string setting, string value)
        {
            await using var factory = FactoryWith(setting, value);

            var message = factory.Invoking(f => f.CreateClient()).Should().Throw<InvalidOperationException>().Which.Message;

            message.Should().StartWith("Invalid settings: " + setting).And.NotContain(";");
            if (value != "")
            {
                message.Should().NotContain($"{value} ").And.NotEndWith(value);
            }
        }
    }
}
