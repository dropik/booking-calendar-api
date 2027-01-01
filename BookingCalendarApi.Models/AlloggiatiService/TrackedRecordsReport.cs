using BookingCalendarApi.Models.Exceptions;
using BookingCalendarApi.Models.Iperbooking.Bookings;
using BookingCalendarApi.Models.Iperbooking.Guests;
using System.Collections.Generic;

namespace BookingCalendarApi.Models.AlloggiatiService
{
    /// <summary>The records of the guests, and the guests that do not get one.</summary>
    public class TrackedRecordsReport
    {
        public List<ComposedRecord> Records { get; private set; } = new List<ComposedRecord>();
        public List<LeftOutGuest> LeftOut { get; private set; } = new List<LeftOutGuest>();
    }

    public class ComposedRecord
    {
        public Booking Booking { get; set; }
        public Guest Guest { get; set; }
        public TrackedRecord Record { get; set; }
        public string Line { get; set; }
    }

    public class LeftOutGuest
    {
        public Booking Booking { get; set; }
        public Guest Guest { get; set; }
        public string Reason { get; set; }

        /// <summary>Not null when no record of the day can be sent until this is corrected.</summary>
        public BookingCalendarException Error { get; set; }
    }

    public static class LeftOutReason
    {
        public const string RoomNotAssigned = "roomNotAssigned";
        public const string MissingName = "missingName";
        public const string MissingBirthCountry = "missingBirthCountry";
        public const string MissingBirthPlace = "missingBirthPlace";
        public const string MissingBirthProvince = "missingBirthProvince";
        public const string NoHead = "noHead";
        public const string InvalidBirthDate = "invalidBirthDate";
        public const string StayTooLong = "stayTooLong";
        public const string UnknownNation = "unknownNation";
    }
}
