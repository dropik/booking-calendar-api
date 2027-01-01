namespace BookingCalendarApi.Models.Requests
{
    public class UpdateThemeRequest
    {
        /// <summary>#RRGGBB, or null to go back to the default colour.</summary>
        public string Color { get; set; }
    }
}
