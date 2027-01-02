using BookingCalendarApi.Models.AlloggiatiService;
using BookingCalendarApi.Models.Iperbooking.Bookings;
using BookingCalendarApi.Models.Iperbooking.Guests;
using BookingCalendarApi.Models.Responses;
using System;
using System.Collections.Generic;
using System.Linq;

namespace BookingCalendarApi.Services
{
    public class PoliceRecordsReader : IPoliceRecordsReader
    {
        private readonly ITrackedRecordsComposer _composer;
        private readonly DataContext _dataContext;

        public PoliceRecordsReader(ITrackedRecordsComposer composer, DataContext dataContext)
        {
            _composer = composer;
            _dataContext = dataContext;
        }

        public PoliceRecordsResponse Read(List<AssignedBooking<Guest>> bookings)
        {
            var report = _composer.Report(bookings.ExcludeNotAssigned().ExcludeNotNamed());

            return new PoliceRecordsResponse
            {
                Records = report.Records.Select(ReadRecord).ToList(),
                LeftOut = GetNotAssigned(bookings)
                    .Concat(GetNotNamed(bookings))
                    .Concat(GetNotComposed(report.LeftOut))
                    .ToList()
            };
        }

        private PoliceRecordResponse ReadRecord(ComposedRecord composed)
        {
            // read from the line, not from the data it was made of: this is what the police gets
            var line = composed.Line;
            var response = new PoliceRecordResponse
            {
                BookingId = composed.Booking.BookingNumber.ToString(),
                BookingName = GetName(composed.Booking),
                Line = line,
                Type = Cut(line, 0, 2),
                Arrival = Cut(line, 2, 10),
                Nights = Cut(line, 12, 2),
                Surname = Cut(line, 14, 50),
                Name = Cut(line, 64, 30),
                Sex = Cut(line, 94, 1),
                BirthDate = Cut(line, 95, 10),
                PlaceOfBirth = GetPlace(Cut(line, 105, 9)),
                ProvinceOfBirth = Cut(line, 114, 2),
                StateOfBirth = GetNation(Cut(line, 116, 9)),
                Citizenship = GetNation(Cut(line, 125, 9)),
                DocType = Cut(line, 134, 5),
                DocNumber = Cut(line, 139, 20),
                DocIssuer = GetPlace(Cut(line, 159, 9)),
            };

            AddDifferences(response, composed);

            return response;
        }

        private static void AddDifferences(PoliceRecordResponse response, ComposedRecord composed)
        {
            var guest = composed.Guest;

            AddIfDifferent("surname", response.Surname, composed.Record.Surname, guest.LastName);
            AddIfDifferent("name", response.Name, composed.Record.Name, guest.FirstName);
            AddIfDifferent("docNumber", response.DocNumber, composed.Record.DocNumber, guest.DocNumber);

            // the closest name is sent, which is not always the right one
            if (response.PlaceOfBirth != null && !IsSamePlace(guest.BirthCity, response.PlaceOfBirth))
            {
                response.Differences["placeOfBirth"] = guest.BirthCity;
            }

            if (response.DocIssuer != null && !string.IsNullOrWhiteSpace(guest.DocCity) && (guest.DocCountry ?? "IT") == "IT" && !IsSamePlace(guest.DocCity, response.DocIssuer))
            {
                response.Differences["docIssuer"] = guest.DocCity;
            }

            // Italy is sent when the country is not known, and an electronic identity card when the document is not
            if (guest.Citizenship == null)
            {
                response.Differences["citizenship"] = "";
            }

            if (guest.DocType == Guest.DocumentType.XX && !string.IsNullOrWhiteSpace(guest.DocNumber))
            {
                response.Differences["docType"] = "";
            }

            void AddIfDifferent(string field, string sent, string expected, string original)
            {
                if ((expected ?? "").Trim() != (sent ?? ""))
                {
                    response.Differences[field] = original;
                }
            }
        }

        private static bool IsSamePlace(string description, PoliceCodeResponse place) =>
            GetLetters(description) == GetLetters(place.Name ?? "");

        // accents, apostrophes and spaces are written in many ways
        private static string GetLetters(string name) => string.Concat(PlaceConverter.Format(name.ToLowerInvariant()).Where(char.IsLetter));

        private static IEnumerable<PoliceLeftOutResponse> GetNotAssigned(List<AssignedBooking<Guest>> bookings) =>
            bookings
                .Select(booking => new
                {
                    booking.Booking,
                    Rooms = booking.Rooms.Where(room => room.RoomId == null).ToList()
                })
                .Where(booking => booking.Rooms.Any())
                .Select(booking => LeftOut(
                    booking.Booking,
                    LeftOutReason.RoomNotAssigned,
                    booking.Rooms.SelectMany(room => room.Guests).Where(guest => guest.FirstName != ""),
                    booking.Rooms.Sum(room => GetPersons(booking.Booking, room))));

        private static IEnumerable<PoliceLeftOutResponse> GetNotNamed(List<AssignedBooking<Guest>> bookings) =>
            bookings
                .Select(booking => new
                {
                    booking.Booking,
                    Count = booking.Rooms
                        .Where(room => room.RoomId != null)
                        .Sum(room => GetPersons(booking.Booking, room) - room.Guests.Count(guest => guest.FirstName != ""))
                })
                .Where(booking => booking.Count > 0)
                .Select(booking => LeftOut(booking.Booking, LeftOutReason.MissingName, Enumerable.Empty<Guest>(), booking.Count));

        private static IEnumerable<PoliceLeftOutResponse> GetNotComposed(IEnumerable<LeftOutGuest> leftOut) =>
            leftOut
                .GroupBy(guest => new { guest.Booking, guest.Reason })
                .Select(group => LeftOut(group.Key.Booking, group.Key.Reason, group.Select(guest => guest.Guest), group.Count(), group.Any(guest => guest.Error != null)));

        /// <summary>The booking tells for how many persons it is, even when Iperbooking has no entry for some of them.</summary>
        private static int GetPersons(Booking booking, AssignedRoom<Guest> room) =>
            Math.Max(room.Guests.Count, booking.Rooms.First(bookingRoom => bookingRoom.StayId == room.StayId).Guests.Count);

        private static PoliceLeftOutResponse LeftOut(Booking booking, string reason, IEnumerable<Guest> guests, int count, bool blocking = false) =>
            new PoliceLeftOutResponse
            {
                BookingId = booking.BookingNumber.ToString(),
                BookingName = GetName(booking),
                Reason = reason,
                Count = count,
                Guests = guests.Select(guest => $"{guest.FirstName} {guest.LastName}").ToList(),
                Blocking = blocking
            };

        private static string GetName(Booking booking) => $"{booking.FirstName} {booking.LastName}";

        // a field that is too long shifts the following ones: the line may also be longer than it should, never shorter
        private static string Cut(string line, int start, int length)
        {
            var value = line.Substring(start, length).Trim();
            return value != "" ? value : null;
        }

        // an issuer may also be a country
        private PoliceCodeResponse GetPlace(string code) =>
            code == null
                ? null
                : new PoliceCodeResponse
                {
                    Code = code,
                    Name = _dataContext.Places.FirstOrDefault(place => place.Codice.ToString() == code)?.Descrizione ?? GetNation(code).Name
                };

        private PoliceCodeResponse GetNation(string code) =>
            new PoliceCodeResponse { Code = code, Name = _dataContext.Nations.FirstOrDefault(nation => nation.Code.ToString() == code)?.Description };
    }
}
