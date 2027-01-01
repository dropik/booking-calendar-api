using BookingCalendarApi.Models.Iperbooking.Bookings;
using BookingCalendarApi.Models.Iperbooking.Guests;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace BookingCalendarApi.Services
{
    public interface IAssignedBookingWithGuestsProvider
    {
        Task<List<AssignedBooking<Guest>>> Get(string from, string to = null, bool exactPeriod = true);

        /// <summary>All the bookings of a date, also with rooms not assigned and guests without a name.</summary>
        Task<List<AssignedBooking<Guest>>> GetComplete(string date);
    }
}
