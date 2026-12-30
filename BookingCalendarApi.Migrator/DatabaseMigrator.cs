using BookingCalendarApi.Repository;

using Microsoft.EntityFrameworkCore;

using MySqlConnector;

namespace BookingCalendarApi.Migrator
{
    /// <summary>
    /// Applies the migrations to an existing database during a deploy. It refuses a database that these migrations did not
    /// create, and never writes where the database is or who connects to it: the logs of the deploys are public.
    /// </summary>
    public static class DatabaseMigrator
    {
        // EF Core names its lock after the database, and MySQL allows 64 characters
        private const int MAX_DATABASE_NAME_LENGTH = 45;

        /// <returns>The exit code of the program.</returns>
        public static async Task<int> RunAsync(string? connectionString, TextWriter output)
        {
            var connection = new MySqlConnectionStringBuilder();
            try
            {
                connection.ConnectionString = connectionString;
                if (connection.Server.Length == 0 || connection.Database.Length == 0)
                {
                    throw new RefusedException("The connection string has no server or no database.");
                }
                if (connection.Database.Length > MAX_DATABASE_NAME_LENGTH)
                {
                    throw new RefusedException($"The name of the database is longer than {MAX_DATABASE_NAME_LENGTH} characters.");
                }
                await MigrateAsync(connection.ConnectionString, output);
                return 0;
            }
            catch (RefusedException exception)
            {
                await output.WriteLineAsync($"Not migrated. {exception.Message}");
            }
            catch (MySqlException exception)
            {
                await output.WriteLineAsync($"Failed: {exception.ErrorCode}. {Redact(exception.Message, connection)}");
            }
            catch (Exception exception)
            {
                // the message could repeat a part of the connection string that was not understood
                await output.WriteLineAsync($"Failed: {exception.GetType().Name}.");
            }
            return 1;
        }

        private static async Task MigrateAsync(string connectionString, TextWriter output)
        {
            await using var context = new BookingCalendarContext(new DbContextOptionsBuilder<BookingCalendarContext>()
                .UseMySql(connectionString, new MySqlServerVersion(new Version(8, 0, 29)))
                .Options);

            var known = context.Database.GetMigrations().ToList();
            var applied = (await context.Database.GetAppliedMigrationsAsync()).ToList();
            var pending = known.Except(applied).ToList();

            if (applied.Count == 0)
            {
                throw new RefusedException("The database does not exist or has no migrations. If it is a new one, create it by hand first.");
            }
            if (pending.Count == 0)
            {
                // more are applied than known when an older version is deployed again
                await output.WriteLineAsync($"Nothing to migrate, {applied.Count} migrations are applied.");
                return;
            }
            if (!applied.SequenceEqual(known.Take(applied.Count)))
            {
                throw new RefusedException("The migrations applied to the database are not the ones of this application.");
            }

            await output.WriteLineAsync($"Applying: {string.Join(", ", pending)}");
            await context.Database.MigrateAsync();
            await output.WriteLineAsync("Migrated.");
        }

        private static string Redact(string message, MySqlConnectionStringBuilder connection) =>
            new[] { connection.ConnectionString, connection.Server, connection.UserID, connection.Password, connection.Database }
                .Where(value => value.Length > 0)
                .OrderByDescending(value => value.Length)
                .Aggregate(message, (text, value) => text.Replace(value, "***", StringComparison.OrdinalIgnoreCase));

        private class RefusedException : Exception
        {
            public RefusedException(string message) : base(message) { }
        }
    }
}
