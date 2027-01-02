using BookingCalendarApi.Models.Iperbooking.Bookings;
using BookingCalendarApi.Models.Iperbooking.Guests;
using BookingCalendarApi.Models.Responses;
using System.Collections.Generic;

namespace BookingCalendarApi.Services
{
    public interface IPoliceRecordsReader
    {
        /// <summary>Tells what would be sent for the bookings, which are all those of a date, and which guests would not be.</summary>
        PoliceRecordsResponse Read(List<AssignedBooking<Guest>> bookings);
    }
}
