using BookingCalendarApi.Models.AlloggiatiService;
using BookingCalendarApi.Models.Exceptions;
using BookingCalendarApi.Models.Iperbooking.Bookings;
using BookingCalendarApi.Models.Iperbooking.Guests;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using static BookingCalendarApi.Models.AlloggiatiService.TrackedRecord;

namespace BookingCalendarApi.Services
{
    public class TrackedRecordsComposer : ITrackedRecordsComposer
    {
        private readonly INationConverter _nationConverter;
        private readonly IPlaceConverter _placeConverter;

        public TrackedRecordsComposer(INationConverter nationConverter, IPlaceConverter placeConverter)
        {
            _nationConverter = nationConverter;
            _placeConverter = placeConverter;
        }

        public IEnumerable<string> Compose(IEnumerable<AssignedBooking<Guest>> source)
        {
            var report = Report(source);
            var blocking = report.LeftOut.FirstOrDefault(guest => guest.Error != null);
            if (blocking != null)
            {
                throw blocking.Error;
            }

            return report.Records.Select(record => record.Line).ToList();
        }

        public TrackedRecordsReport Report(IEnumerable<AssignedBooking<Guest>> source)
        {
            var report = new TrackedRecordsReport();

            foreach (var booking in source)
            {
                var block = new List<ComposedRecord>();
                foreach (var room in booking.Rooms)
                {
                    foreach (var guest in room.Guests)
                    {
                        try
                        {
                            var record = CreateRecord(room, guest);
                            var missingPlace = GetMissingPlace(record, guest);
                            if (missingPlace == null)
                            {
                                block.Add(new ComposedRecord { Booking = booking.Booking, Guest = guest, Record = record });
                            }
                            else
                            {
                                report.LeftOut.Add(new LeftOutGuest { Booking = booking.Booking, Guest = guest, Reason = missingPlace });
                            }
                        }
                        catch (BookingCalendarException exception)
                        {
                            report.LeftOut.Add(new LeftOutGuest { Booking = booking.Booking, Guest = guest, Reason = GetReason(exception), Error = exception });
                        }
                    }
                }

                var records = block.Select(composed => composed.Record).ToList();
                foreach (var record in records)
                {
                    GuessType(record, records);
                }

                var hasHead = records
                    .Where(record =>
                    // Stryker disable once Logical : GuessType assigns SingleGuest only to blocks of one record
                        record.Type == AccomodatedType.SingleGuest && records.Count == 1 ||
                        record.Type == AccomodatedType.FamilyHead ||
                        record.Type == AccomodatedType.GroupHead
                     )
                    .Any();

                if (hasHead)
                {
                    foreach (var composed in block.OrderBy(composed => composed.Record.Type))
                    {
                        composed.Line = SerializeRecord(composed.Record);
                        report.Records.Add(composed);
                    }
                }
                else
                {
                    report.LeftOut.AddRange(block.Select(composed => new LeftOutGuest
                    {
                        Booking = composed.Booking,
                        Guest = composed.Guest,
                        Reason = LeftOutReason.NoHead
                    }));
                }
            }

            return report;
        }

        private TrackedRecord CreateRecord(AssignedRoom<Guest> room, Guest guest)
        {
            var sex = Gender.Male;
            if (guest.Gender == Guest.Sex.F)
            {
                sex = Gender.Female;
            }

            DocumentType? docType = null;
            switch (guest.DocType)
            {
                case Guest.DocumentType.ID:
                    docType = DocumentType.Ident;
                    break;
                case Guest.DocumentType.PP:
                    docType = DocumentType.Pasor;
                    break;
                case Guest.DocumentType.DL:
                    docType = DocumentType.Paten;
                    break;
                case Guest.DocumentType.XX:
                    docType = DocumentType.Idele;
                    break;
                default:
                    break;
            }

            return new TrackedRecord()
            {
                Arrival = DateTime.ParseExact(room.Arrival, "yyyyMMdd", null),
                Nights = (ushort)(DateTime.ParseExact(room.Departure, "yyyyMMdd", null) - DateTime.ParseExact(room.Arrival, "yyyyMMdd", null)).Days,
                Surname = guest.LastName,
                Name = guest.FirstName,
                Sex = sex,
                BirthDate = ParseBirthDate(guest),
                PlaceOfBirth = guest.BirthCountry != null && guest.BirthCountry == "IT" && guest.BirthCity != null && guest.BirthCity.Trim() != ""
                    ? _placeConverter.GetPlaceCodeByDescription(guest.BirthCity)
                    : null,
                ProvinceOfBirth = guest.BirthCounty,
                StateOfBirth = _nationConverter.GetCodeByIso(guest.BirthCountry ?? "IT"),
                Citizenship = _nationConverter.GetCodeByIso(guest.Citizenship ?? "IT"),
                DocType = docType,
                DocNumber = guest.DocNumber,
                DocIssuer = GetDocIssuer(guest)
            };
        }

        // the converter finds a similar place for any text, so the town of a foreign document must not reach it
        private long? GetDocIssuer(Guest guest)
        {
            var isForeign = !string.IsNullOrWhiteSpace(guest.DocCountry) && guest.DocCountry != "IT";
            var place = isForeign || string.IsNullOrWhiteSpace(guest.DocCity)
                ? null
                : _placeConverter.GetPlaceCodeByDescription(guest.DocCity);

            return place ?? (string.IsNullOrWhiteSpace(guest.DocCountry) ? default(long?) : _nationConverter.GetCodeByIso(guest.DocCountry));
        }

        private static string GetMissingPlace(TrackedRecord record, Guest guest)
        {
            if (record.StateOfBirth != 100000100 || record.PlaceOfBirth != null && record.ProvinceOfBirth?.Length == 2)
            {
                return null;
            }

            if (guest.BirthCountry == null)
            {
                return LeftOutReason.MissingBirthCountry;
            }

            return record.PlaceOfBirth == null ? LeftOutReason.MissingBirthPlace : LeftOutReason.MissingBirthProvince;
        }

        private static string GetReason(BookingCalendarException exception)
        {
            switch (exception.ErrorCode)
            {
                case BCError.MAX_STAY_EXCEEDED: return LeftOutReason.StayTooLong;
                case BCError.MISSING_NATION: return LeftOutReason.UnknownNation;
                default: return LeftOutReason.InvalidBirthDate;
            }
        }

        // skipping the guest instead would leave them out of a mandatory report unnoticed
        private static DateTime ParseBirthDate(Guest guest) =>
            DateTime.TryParseExact(guest.BirthDate, "yyyyMMdd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var birthDate)
                ? birthDate
                : throw new BookingCalendarException(BCError.MISSING_ORIGIN_DATA, $"Birth date of {guest.FirstName} {guest.LastName} is missing or not valid");

        private static void GuessType(TrackedRecord recordToSolve, IEnumerable<TrackedRecord> recordsBlock)
        {
            // Stryker disable once Block : SingleGuest is the default type
            if (recordsBlock.Count() == 1)
            {
                recordToSolve.Type = AccomodatedType.SingleGuest;
            }
            else if (recordsBlock.Where(record => record.Type == AccomodatedType.FamilyHead).Any())
            {
                recordToSolve.Type = AccomodatedType.FamilyMember;
            }
            else if (recordsBlock.Where(record => record.Type == AccomodatedType.GroupHead).Any())
            {
                recordToSolve.Type = AccomodatedType.GroupMember;
            }
            else
            {
                var canBeHead =
                    recordToSolve.DocType != null &&
                    recordToSolve.DocNumber != null &&
                    recordToSolve.DocIssuer != null &&
                    Utils.GetAgeAtArrival(recordToSolve.BirthDate.ToString("yyyyMMdd"), recordToSolve.Arrival.ToString("yyyyMMdd")) >= 18;

                var mightBeFamily =
                    (
                        recordsBlock.Count() == 2 &&
                        recordsBlock.Where(record => record.Sex == Gender.Male).Any() &&
                        recordsBlock.Where(record => record.Sex == Gender.Female).Any()
                    ) ||
                    (
                        recordsBlock.Count() > 2 &&
                        recordsBlock.Count() <= 5 &&
                        recordsBlock.Where(record => Utils.GetAgeAtArrival(record.BirthDate.ToString("yyyyMMdd"), record.Arrival.ToString("yyyyMMdd")) >= 18).Count() < recordsBlock.Count()
                    ) ||
                    recordsBlock.Where(record => record.Surname == recordToSolve.Surname).Count() > 2;

                recordToSolve.Type = canBeHead
                    ? mightBeFamily ? AccomodatedType.FamilyHead : AccomodatedType.GroupHead
                    : mightBeFamily ? AccomodatedType.FamilyMember : AccomodatedType.GroupMember;
            }
        }

        private static string SerializeRecord(TrackedRecord record) =>
            $"{SerializeType(record.Type)}" +
            $"{record.Arrival:dd/MM/yyyy}" +
            $"{record.Nights:D2}" +
            $"{record.Surname.PadRight(50, ' ').Substring(0, 50)}" +
            $"{record.Name.PadRight(30, ' ').Substring(0, 30)}" +
            $"{SerializeGender(record.Sex)}" +
            $"{record.BirthDate:dd/MM/yyyy}" +
            $"{(record.PlaceOfBirth != null ? record.PlaceOfBirth.ToString() : new string(' ', 9))}" +
            $"{(record.ProvinceOfBirth != null && record.ProvinceOfBirth.Length == 2 ? record.ProvinceOfBirth : new string(' ', 2))}" +
            $"{record.StateOfBirth}" +
            $"{record.Citizenship}" +
            // Stryker disable once Conditional : the composer always maps a document type
            $"{(record.DocType != null ? record.DocType.ToString()?.ToUpper() : new string(' ', 5))}" +
            $"{(record.DocNumber != null ? record.DocNumber.PadRight(20, ' ') : new string(' ', 20))}" +
            $"{(record.DocIssuer != null ? record.DocIssuer.ToString() : new string(' ', 9))}";

        private static string SerializeType(AccomodatedType type)
        {
            switch (type)
            {
                case AccomodatedType.SingleGuest: return "16";
                case AccomodatedType.FamilyHead: return "17";
                case AccomodatedType.GroupHead: return "18";
                case AccomodatedType.FamilyMember: return "19";
                case AccomodatedType.GroupMember: return "20";
                // Stryker disable once String : every accommodated type is handled above
                default: return "20";
            }
        }

        private static string SerializeGender(Gender gender)
        {
            switch (gender)
            {
                case Gender.Male: return "1";
                case Gender.Female: return "2";
                // Stryker disable once String : every gender is handled above
                default: return "1";
            }
        }
    }
}
