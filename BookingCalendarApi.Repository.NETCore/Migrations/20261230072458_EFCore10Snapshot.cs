using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BookingCalendarApi.Repository.NETCore.Migrations
{
    /// <summary>
    /// Empty on purpose: EF Core 10 writes the auto increment of the ids into the model snapshot,
    /// the columns have always been created that way.
    /// </summary>
    public partial class EFCore10Snapshot : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder) { }

        protected override void Down(MigrationBuilder migrationBuilder) { }
    }
}
