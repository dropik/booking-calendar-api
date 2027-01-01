using System.Net;
using System.Net.Http.Json;

using BookingCalendarApi.IntegrationTests.Infrastructure;
using BookingCalendarApi.Models.Exceptions;
using BookingCalendarApi.Models.Responses;

using Microsoft.EntityFrameworkCore;

namespace BookingCalendarApi.IntegrationTests
{
    public class StructuresTests : ApiTest
    {
        public StructuresTests(ApiFixture fixture) : base(fixture) { }

        [Fact]
        public async Task Api_keys_of_the_current_structure_can_be_read_and_changed()
        {
            var (structure, client) = await StructureWithUserAsync("sunrise");
            var other = await Fixture.SeedStructureAsync("other");

            var keys = await client.GetFromJsonAsync<APIKeysResponse>("/api/v1/structures/current/api-keys", Json);
            (keys!.IperbookingUsername, keys.ASUtente, keys.C59Username, keys.C59Struttura).Should().Be(("sunrise-ib-user", "sunrise-as-user", "sunrise-c59-user", 555L));

            var update = new APIKeysResponse
            {
                IperbookingHotel = "999",
                IperbookingUsername = "ib",
                IperbookingPassword = "ib-pwd",
                ASUtente = "as",
                ASPassword = "as-pwd",
                ASWsKey = "as-key",
                C59Username = "c59",
                C59Password = "c59-pwd",
                C59Struttura = 777,
            };
            (await client.PatchAsync("/api/v1/structures/current/api-keys", JsonContent.Create(update))).EnsureSuccessStatusCode();

            (await client.GetFromJsonAsync<APIKeysResponse>("/api/v1/structures/current/api-keys", Json)).Should().BeEquivalentTo(update);
            await using var context = Fixture.CreateContext();
            (await context.Structures.SingleAsync(s => s.Id == structure.Id)).Name.Should().Be("sunrise");
            (await context.Structures.SingleAsync(s => s.Id == other.Id)).IperbookingUsername.Should().Be("other-ib-user");
        }

        [Fact]
        public async Task Theme_color_of_the_current_structure_can_be_set_and_reset()
        {
            var (_, client) = await StructureWithUserAsync("sunrise");
            var (_, other) = await StructureWithUserAsync("other");
            (await ThemeColorAsync(client)).Should().BeNull();

            (await PatchThemeAsync(client, "#a43944")).EnsureSuccessStatusCode();

            (await ThemeColorAsync(client)).Should().Be("#A43944");
            (await ThemeColorAsync(other)).Should().BeNull();

            (await PatchThemeAsync(client, null)).EnsureSuccessStatusCode();

            (await ThemeColorAsync(client)).Should().BeNull();
        }

        [Fact]
        public async Task Invalid_theme_color_is_a_bad_request()
        {
            var (_, client) = await StructureWithUserAsync();

            await ShouldBeErrorAsync(await PatchThemeAsync(client, "red"), HttpStatusCode.BadRequest, BCError.INVALID_PARAMETER);
        }

        private static Task<HttpResponseMessage> PatchThemeAsync(HttpClient client, string? color)
            => client.PatchAsync("/api/v1/structures/current/theme", JsonContent.Create(new { color }));

        private static async Task<string?> ThemeColorAsync(HttpClient client)
            => (await ReadJsonAsync(await client.GetAsync("/api/v1/users/current")))["themeColor"]?.GetValue<string>();
    }
}
