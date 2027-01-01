using BookingCalendarApi.Models.Iperbooking.Bookings;
using BookingCalendarApi.Models.Iperbooking.Guests;
using System;
using System.Collections.Generic;
using System.Linq;

namespace BookingCalendarApi.Services
{
    public static class AssignedBookingExtensions
    {
        public static IEnumerable<AssignedBooking<TGuest>> ExcludeNotAssigned<TGuest>(this IEnumerable<AssignedBooking<TGuest>> bookings) =>
            bookings
            .Select(booking => new AssignedBooking<TGuest>(booking.Booking)
            {
                Rooms = booking.Rooms
                    .Where(room => room.RoomId != null)
                    .ToList()
            })
            .Where(booking => booking.Rooms.Any());

        /// <summary>Leaves out the guests whose data has not been entered yet, and the rooms that have only those.</summary>
        public static IEnumerable<AssignedBooking<Guest>> ExcludeNotNamed(this IEnumerable<AssignedBooking<Guest>> bookings) =>
            bookings
            .Select(booking => new AssignedBooking<Guest>(booking.Booking)
            {
                Rooms = booking.Rooms
                    .Select(room => new AssignedRoom<Guest>(room.StayId, room.RoomName, room.Arrival, room.Departure, room.RateId)
                    {
                        RoomId = room.RoomId,
                        Guests = room.Guests
                            .Where(guest => guest.FirstName != "")
                            .ToList()
                    })
                    .Where(room => room.Guests.Any())
                    .ToList()
            })
            .Where(booking => booking.Rooms.Any());

        public static IEnumerable<AssignedBooking<TGuest>> SelectByArrival<TGuest>(this IEnumerable<AssignedBooking<TGuest>> bookings, DateTime arrival) =>
            bookings
            .Select(booking => new AssignedBooking<TGuest>(booking.Booking)
            {
                Rooms = booking.Rooms
                    .Where(room => (DateTime.ParseExact(room.Arrival, "yyyyMMdd", null) - arrival).Days == 0)
                    .ToList()
            })
            .Where(booking => booking.Rooms.Any());
    }
}
