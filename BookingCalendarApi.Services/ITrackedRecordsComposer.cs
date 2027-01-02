using BookingCalendarApi.Models.AlloggiatiService;
using BookingCalendarApi.Models.Iperbooking.Bookings;
using BookingCalendarApi.Models.Iperbooking.Guests;
using System.Collections.Generic;

namespace BookingCalendarApi.Services
{
    public interface ITrackedRecordsComposer : IComposer<AssignedBooking<Guest>, string>
    {
        /// <summary>The same records as <c>Compose</c>, with the guests they belong to and those that are left out.</summary>
        TrackedRecordsReport Report(IEnumerable<AssignedBooking<Guest>> source);
    }
}
