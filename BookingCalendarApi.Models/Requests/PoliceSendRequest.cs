using System.Collections.Generic;

namespace BookingCalendarApi.Models.Requests
{
    public class PoliceSendRequest
    {
        public string Date { get; set; } = "";

        /// <summary>The records that the user has seen. When given, nothing is sent if they are not the current ones.</summary>
        public List<string> Lines { get; set; } = null;
    }
}
