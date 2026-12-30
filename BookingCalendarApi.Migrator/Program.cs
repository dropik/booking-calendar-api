namespace BookingCalendarApi.Migrator
{
    internal static class Program
    {
        private static Task<int> Main() =>
            DatabaseMigrator.RunAsync(Environment.GetEnvironmentVariable("DB__ConnectionString"), Console.Out);
    }
}
