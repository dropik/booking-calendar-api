using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace BookingCalendarApi.Repository.NETCore
{
    /// <summary>
    /// Used by the EF Core tools only, so that they need neither the API nor its settings.
    /// The database comes from DB__ConnectionString or from the --connection option of the tools.
    /// </summary>
    public class BookingCalendarContextFactory : IDesignTimeDbContextFactory<BookingCalendarContext>
    {
        public BookingCalendarContext CreateDbContext(string[] args)
        {
            var connectionString = Environment.GetEnvironmentVariable("DB__ConnectionString") ?? "Server=localhost";
            return new BookingCalendarContext(new DbContextOptionsBuilder<BookingCalendarContext>()
                .UseMySql(connectionString, new MySqlServerVersion(new Version(8, 0, 29)))
                .Options);
        }
    }
}
