using BookingCalendarApi.IntegrationTests.Infrastructure;
using BookingCalendarApi.Migrator;
using BookingCalendarApi.Repository;

using Microsoft.EntityFrameworkCore;

using MySqlConnector;

namespace BookingCalendarApi.IntegrationTests
{
    public class DatabaseMigratorTests : ApiTest, IAsyncLifetime
    {
        private readonly MySqlConnectionStringBuilder _database;

        public DatabaseMigratorTests(ApiFixture fixture) : base(fixture)
        {
            _database = new MySqlConnectionStringBuilder(fixture.ConnectionString) { Database = $"bca_migrator_{Guid.NewGuid():N}" };
        }

        // only the history of the migrations: that is what the migrator decides on
        async Task IAsyncLifetime.InitializeAsync()
        {
            await using var context = Fixture.CreateContext();
            await context.Database.ExecuteSqlRawAsync($"CREATE DATABASE `{_database.Database}`; CREATE TABLE `{_database.Database}`.__EFMigrationsHistory AS SELECT * FROM __EFMigrationsHistory; ALTER TABLE `{_database.Database}`.__EFMigrationsHistory ADD PRIMARY KEY (MigrationId)");
        }

        async Task IAsyncLifetime.DisposeAsync()
        {
            await using var context = Fixture.CreateContext();
            await context.Database.ExecuteSqlRawAsync($"DROP DATABASE IF EXISTS `{_database.Database}`");
        }

        private async Task<List<string>> HistoryAsync(string change = "DO 0")
        {
            await using var connection = new MySqlConnection(_database.ConnectionString);
            await connection.OpenAsync();
            await new MySqlCommand(change, connection).ExecuteNonQueryAsync();
            await using var reader = await new MySqlCommand("SELECT MigrationId FROM __EFMigrationsHistory ORDER BY MigrationId", connection).ExecuteReaderAsync();
            var history = new List<string>();
            while (await reader.ReadAsync())
            {
                history.Add(reader.GetString(0));
            }
            return history;
        }

        private async Task<(int ExitCode, string Output)> MigrateAsync()
        {
            var output = new StringWriter();
            return (await DatabaseMigrator.RunAsync(_database.ConnectionString, output), output.ToString().Trim());
        }

        [Fact]
        public async Task Pending_migrations_are_applied()
        {
            // the migration is really run, so here the tables are needed too
            await using var context = new BookingCalendarContext(new DbContextOptionsBuilder<BookingCalendarContext>()
                .UseMySql(_database.ConnectionString, new MySqlServerVersion(new Version(8, 0, 29)))
                .Options);
            var all = context.Database.GetMigrations().ToList();
            await context.Database.EnsureDeletedAsync();
            await context.Database.MigrateAsync(all[^2]);
            (await HistoryAsync()).Should().Equal(all.SkipLast(1));

            var (exitCode, output) = await MigrateAsync();

            exitCode.Should().Be(0, output);
            output.Should().Contain($"Applying: {all[^1]}").And.EndWith("Migrated.");
            (await HistoryAsync()).Should().Equal(all);
        }

        [Fact]
        public async Task Up_to_date_database_is_left_alone()
        {
            (await MigrateAsync()).Should().Be((0, $"Nothing to migrate, {(await HistoryAsync()).Count} migrations are applied."));
        }

        [Fact]
        public async Task Older_version_can_be_deployed_again()
        {
            var history = await HistoryAsync("INSERT INTO __EFMigrationsHistory VALUES ('29990101000000_Newer', '10')");

            (await MigrateAsync()).ExitCode.Should().Be(0);

            (await HistoryAsync()).Should().Equal(history);
        }

        [Fact]
        public async Task Database_of_other_migrations_is_refused()
        {
            var history = await HistoryAsync("UPDATE __EFMigrationsHistory SET MigrationId = CONCAT(MigrationId, '_Framework')");

            var (exitCode, output) = await MigrateAsync();

            exitCode.Should().Be(1);
            output.Should().Be("Not migrated. The migrations applied to the database are not the ones of this application.");
            (await HistoryAsync()).Should().Equal(history);
        }

        [Fact]
        public async Task Database_without_migrations_is_refused()
        {
            await HistoryAsync("DELETE FROM __EFMigrationsHistory");

            var (exitCode, output) = await MigrateAsync();

            exitCode.Should().Be(1);
            output.Should().StartWith("Not migrated. The database does not exist or has no migrations.");
            (await HistoryAsync()).Should().BeEmpty();
        }

        [Fact]
        public async Task Mistyped_database_is_not_created()
        {
            var existing = _database.Database;
            _database.Database = $"bca_missing_{Guid.NewGuid():N}";

            (await MigrateAsync()).ExitCode.Should().Be(1);

            await using var context = Fixture.CreateContext();
            var names = await context.Database.SqlQueryRaw<string>("SELECT SCHEMA_NAME AS Value FROM information_schema.SCHEMATA").ToListAsync();
            names.Should().Contain(existing).And.NotContain(_database.Database);
            _database.Database = existing;
        }

        [Fact]
        public async Task Errors_do_not_tell_where_the_database_is()
        {
            _database.UserID = "secret-user";
            _database.Password = "secret-password";

            var (exitCode, output) = await MigrateAsync();

            exitCode.Should().Be(1);
            output.Should().Contain("AccessDenied").And.Contain("***");
            output.Should().NotContain("secret").And.NotContain(_database.Server).And.NotContain(_database.Database);
        }

        [Theory]
        [InlineData(null, "Not migrated. The connection string has no server or no database.")]
        [InlineData("placeholder", "Failed: ArgumentException.")]
        [InlineData("Server=secret-host", "Not migrated. The connection string has no server or no database.")]
        [InlineData("Server=secret-host;Database=a_name_that_is_longer_than_forty_five_characters", "Not migrated. The name of the database is longer than 45 characters.")]
        public async Task Wrong_connection_strings_are_refused(string? connectionString, string expected)
        {
            var output = new StringWriter();

            (await DatabaseMigrator.RunAsync(connectionString, output)).Should().Be(1);

            output.ToString().Trim().Should().Be(expected);
        }
    }
}
