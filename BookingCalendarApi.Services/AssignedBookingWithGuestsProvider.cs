using BookingCalendarApi.Models.Iperbooking.Bookings;
using BookingCalendarApi.Models.Iperbooking.Guests;
using BookingCalendarApi.Repository;
using BookingCalendarApi.Repository.Extensions;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace BookingCalendarApi.Services
{
    public class AssignedBookingWithGuestsProvider : IAssignedBookingWithGuestsProvider
    {
        private readonly IRepository _repository;
        private readonly IAssignedBookingComposer _assignedBookingComposer;
        private readonly IIperbooking _iperbooking;
        private readonly DataContext _dataContext;

        public AssignedBookingWithGuestsProvider(
            IRepository repository,
            IAssignedBookingComposer assignedBookingComposer,
            IIperbooking iperbooking,
            DataContext dataContext)
        {
            _repository = repository;
            _assignedBookingComposer = assignedBookingComposer;
            _iperbooking = iperbooking;
            _dataContext = dataContext;
        }

        public async Task<List<AssignedBooking<Guest>>> Get(string from, string to = null, bool exactPeriod = true)
        {
            if (to == null)
            {
                to = DateTime.ParseExact(from, "yyyy-MM-dd", null).AddDays(1).ToString("yyyy-MM-dd");
            }

            var assignedBookings = (await GetAssignedBookings(from, to, exactPeriod))
                .ExcludeNotAssigned()
                .ToList();

            var guestResponse = await _iperbooking.GetGuests(GetBookingIds(assignedBookings));

            return assignedBookings
                .Join(
                    guestResponse.Reservations,
                    booking => booking.Booking.BookingNumber,
                    reservation => reservation.ReservationId,
                    (booking, reservation) => WithGuests(booking, reservation.Guests)
                )
                .ExcludeNotNamed()
                .ToList();
        }

        public async Task<List<AssignedBooking<Guest>>> GetComplete(string date)
        {
            var nextDate = DateTime.ParseExact(date, "yyyy-MM-dd", null).AddDays(1).ToString("yyyy-MM-dd");
            var bookings = await GetAssignedBookings(date, nextDate, true);
            if (!bookings.Any())
            {
                return new List<AssignedBooking<Guest>>();
            }

            var guestResponse = await _iperbooking.GetGuests(GetBookingIds(bookings));
            var guests = guestResponse.Reservations.ToLookup(reservation => reservation.ReservationId);

            return bookings
                .Select(booking => WithGuests(booking, guests[booking.Booking.BookingNumber].SelectMany(reservation => reservation.Guests)))
                .ToList();
        }

        private async Task<List<AssignedBooking<BookingGuest>>> GetAssignedBookings(string from, string to, bool exactPeriod)
        {
            var bookings = (await _iperbooking.GetBookings(from, to, exactPeriod))
                .ExcludeCancelled();

            var stayIds = bookings
                .SelectMany(
                    booking => booking.Rooms,
                    (booking, room) => $"{room.StayId}-{room.Arrival}-{room.Departure}"
            );

            _dataContext.RoomAssignments.AddRange(await _repository.RoomAssignments.Where(assignment => stayIds.Contains(assignment.Id)).ToListAsync());

            return bookings
                .UseComposer(_assignedBookingComposer)
                .ToList();
        }

        private static string GetBookingIds(List<AssignedBooking<BookingGuest>> bookings)
        {
            var bookingIds = "";
            foreach (var booking in bookings)
            {
                bookingIds += $"{booking.Booking.BookingNumber},";
            }

            return bookingIds;
        }

        private static AssignedBooking<Guest> WithGuests(AssignedBooking<BookingGuest> booking, IEnumerable<Guest> guests) =>
            new AssignedBooking<Guest>(booking.Booking)
            {
                Rooms = booking.Rooms
                    .Select(
                        room => new AssignedRoom<Guest>(
                        stayId: room.StayId,
                        roomName: room.RoomName,
                        arrival: room.Arrival,
                        departure: room.Departure,
                        rateId: room.RateId)
                        {
                            RoomId = room.RoomId,
                            Guests = guests
                                .Where(guest => guest.ReservationRoomId == room.StayId)
                                .ToList()
                        })
                    .ToList()
            };
    }
}
