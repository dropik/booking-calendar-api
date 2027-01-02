using BookingCalendarApi.Models.AlloggiatiService;
using BookingCalendarApi.Models.Iperbooking.Bookings;
using BookingCalendarApi.Models.Responses;
using BookingCalendarApi.Repository;
using BookingCalendarApi.Services;

using static BookingCalendarApi.UnitTests.Infrastructure.Fixtures;

using GuestModel = BookingCalendarApi.Models.Iperbooking.Guests.Guest;

namespace BookingCalendarApi.UnitTests.Services
{
    /// <summary>With the real composer and converters, since it must tell what they do.</summary>
    public class PoliceRecordsReaderTests
    {
        private readonly PoliceRecordsReader _reader;

        public PoliceRecordsReaderTests()
        {
            var dataContext = new DataContext();
            dataContext.Nations.Add(new Nation("IT", 100000100, "ITALIA"));
            dataContext.Nations.Add(new Nation("FR", 100000215, "FRANCIA"));
            dataContext.Places.Add(new Place { Codice = 408040008, Descrizione = "CESENATICO", Provincia = "FC" });
            dataContext.Places.Add(new Place { Codice = 408040012, Descrizione = "FORLI'", Provincia = "FC" });
            dataContext.Places.Add(new Place { Codice = 408037010, Descrizione = "CASTEL D'AIANO", Provincia = "BO" });
            _reader = new PoliceRecordsReader(new TrackedRecordsComposer(new NationConverter(dataContext), new PlaceConverter(dataContext)), dataContext);
        }

        private static GuestModel Anna(Action<GuestModel>? change = null, int stayId = 1, string firstName = "Anna")
        {
            var guest = Guest("1", stayId, firstName, "Verdi", "19700115");
            guest.Gender = GuestModel.Sex.F;
            guest.BirthCountry = "IT";
            guest.BirthCity = "Cesenatico";
            guest.BirthCounty = "FC";
            guest.Citizenship = "FR";
            guest.DocType = GuestModel.DocumentType.ID;
            guest.DocNumber = "CA00002AA";
            guest.DocCountry = "IT";
            guest.DocCity = "Forlì";
            change?.Invoke(guest);
            return guest;
        }

        private static AssignedBooking<GuestModel> With(Booking booking, params (long StayId, long? RoomId, GuestModel[] Guests)[] rooms) => new(booking)
        {
            Rooms = rooms.Select(room => new AssignedRoom<GuestModel>(room.StayId, "Doppia", "20270312", "20270315", "R1") { RoomId = room.RoomId, Guests = room.Guests.ToList() }).ToList(),
        };

        private PoliceRecordsResponse Read(params GuestModel[] guests)
            => _reader.Read(new() { With(Booking(42, Room(1, "20270312", "20270315", guests.Length)), (1, 7, guests)) });

        private static (string?, string?) Code(PoliceCodeResponse? code) => (code?.Code, code?.Name);

        [Fact]
        public void Reads_every_field_from_the_line()
        {
            var record = Read(Anna()).Records.Should().ContainSingle().Subject;

            (record.BookingId, record.BookingName).Should().Be(("42", "Mario Rossi"));
            record.Line.Should().HaveLength(168).And.StartWith("1612/03/202703VERDI");
            (record.Type, record.Arrival, record.Nights, record.Surname, record.Name, record.Sex, record.BirthDate)
                .Should().Be(("16", "12/03/2027", "03", "VERDI", "ANNA", "2", "15/01/1970"));
            Code(record.PlaceOfBirth).Should().Be(("408040008", "CESENATICO"));
            record.ProvinceOfBirth.Should().Be("FC");
            Code(record.StateOfBirth).Should().Be(("100000100", "ITALIA"));
            Code(record.Citizenship).Should().Be(("100000215", "FRANCIA"));
            (record.DocType, record.DocNumber).Should().Be(("IDENT", "CA00002AA"));
            Code(record.DocIssuer).Should().Be(("408040012", "FORLI'"));
            record.Differences.Should().BeEmpty();
        }

        [Fact]
        public void Fields_left_blank_in_the_line_are_null()
        {
            var record = Read(Anna(g => (g.BirthCountry, g.BirthCity, g.BirthCounty, g.DocNumber, g.DocCountry, g.DocCity) = ("FR", "Marsiglia", null, null, null, null))).Records.Single();

            (record.PlaceOfBirth, record.ProvinceOfBirth, record.DocNumber, record.DocIssuer).Should().Be((null, null, null, null));
            record.Differences.Should().BeEmpty();
        }

        [Fact]
        public void The_issuer_of_a_foreign_document_is_a_country()
        {
            var record = Read(Anna(g => (g.DocCountry, g.DocCity) = ("FR", "Marsiglia"))).Records.Single();

            Code(record.DocIssuer).Should().Be(("100000215", "FRANCIA"));
            record.Differences.Should().BeEmpty();
        }

        [Fact]
        public void Tells_when_a_similar_place_is_sent()
        {
            var record = Read(Anna(g => (g.BirthCity, g.DocCity) = ("Cesenatico Ponente", "Cesena"))).Records.Single();

            record.Differences.Should().Equal(new Dictionary<string, string> { ["placeOfBirth"] = "Cesenatico Ponente", ["docIssuer"] = "Cesena" });
        }

        [Fact]
        public void Tells_when_a_similar_issuer_is_sent_for_a_document_without_country()
        {
            Read(Anna(g => (g.DocCountry, g.DocCity) = (null, "Cesena"))).Records.Single().Differences.Should().ContainKey("docIssuer");
        }

        [Theory]
        [InlineData("FORLÌ")]
        [InlineData("Forli")]
        [InlineData(" forlì ")]
        public void The_same_place_written_in_another_way_is_no_difference(string city)
        {
            Read(Anna(g => g.BirthCity = city)).Records.Single().Differences.Should().BeEmpty();
        }

        [Fact]
        public void Tells_when_citizenship_and_document_type_are_assumed()
        {
            var record = Read(Anna(g => (g.Citizenship, g.DocType) = (null, GuestModel.DocumentType.XX))).Records.Single();

            (record.Citizenship.Name, record.DocType).Should().Be(("ITALIA", "IDELE"));
            record.Differences.Should().Equal(new Dictionary<string, string> { ["citizenship"] = "", ["docType"] = "" });
        }

        [Fact]
        public void An_unknown_document_without_a_number_is_no_difference()
        {
            Read(Anna(g => (g.DocType, g.DocNumber) = (GuestModel.DocumentType.XX, null))).Records.Single().Differences.Should().BeEmpty();
        }

        [Fact]
        public void Tells_when_a_field_does_not_fit()
        {
            var record = Read(Anna(g =>
            {
                g.FirstName = new string('n', 31);
                g.LastName = new string('s', 51);
                g.DocNumber = "123456789012345678901";
            })).Records.Single();

            record.Name.Should().Be(new string('N', 30));
            record.DocNumber.Should().Be("12345678901234567890");
            record.Line.Should().HaveLength(169);
            record.Differences.Should().Equal(new Dictionary<string, string>
            {
                ["surname"] = new string('s', 51),
                ["name"] = new string('n', 31),
                ["docNumber"] = "123456789012345678901",
                // pushed out of its place by the number
                ["docIssuer"] = "Forlì",
            });
        }

        [Theory]
        [InlineData("")]
        [InlineData(" CA00002AA ")]
        public void Spaces_around_a_field_and_an_empty_one_are_no_difference(string number)
        {
            Read(Anna(g => g.DocNumber = number)).Records.Single().Differences.Should().NotContainKey("docNumber");
        }

        [Fact]
        public void A_code_in_no_list_has_no_name()
        {
            var guest = Anna(g => g.DocNumber = "123456789012345678901");

            Read(guest).Records.Single().DocIssuer.Name.Should().BeNull();
        }

        private static (string, string, string, int, string, bool) Summary(PoliceLeftOutResponse leftOut)
            => (leftOut.BookingId, leftOut.BookingName, leftOut.Reason, leftOut.Count, string.Join(", ", leftOut.Guests), leftOut.Blocking);

        [Fact]
        public void Tells_the_guests_of_rooms_that_are_not_assigned()
        {
            var booking = Booking(42, Room(1, "20270312", "20270315"), Room(2, "20270312", "20270315", 3), Room(3, "20270312", "20270315", 2));

            var response = _reader.Read(new() { With(booking, (1, 7, new[] { Anna() }), (2, null, new[] { Anna(stayId: 2, firstName: "Ida"), Anna(stayId: 2, firstName: "") }), (3, null, Array.Empty<GuestModel>())) });

            response.Records.Should().ContainSingle();
            response.LeftOut.Select(Summary).Should().Equal(("42", "Mario Rossi", LeftOutReason.RoomNotAssigned, 5, "Ida Verdi", false));
        }

        [Fact]
        public void Counts_the_guests_without_a_name_also_when_iperbooking_has_no_entry_for_them()
        {
            var booking = Booking(42, Room(1, "20270312", "20270315", 4), Room(2, "20270312", "20270315", 1));

            var response = _reader.Read(new() { With(booking, (1, 7, new[] { Anna(), Anna(firstName: "") }), (2, 8, Array.Empty<GuestModel>())) });

            response.Records.Should().ContainSingle();
            response.LeftOut.Select(Summary).Should().Equal(("42", "Mario Rossi", LeftOutReason.MissingName, 4, "", false));
        }

        [Fact]
        public void More_guests_than_persons_are_not_missing()
        {
            var response = _reader.Read(new() { With(Booking(42, Room(1, "20270312", "20270315", 1)), (1, 7, new[] { Anna(), Anna(firstName: "Ida") })) });

            response.Records.Should().HaveCount(2);
            response.LeftOut.Should().BeEmpty();
        }

        [Fact]
        public void Groups_the_guests_that_the_composer_leaves_out()
        {
            var response = Read(
                Anna(),
                Anna(g => g.BirthCounty = null, firstName: "Ida"),
                Anna(g => g.BirthCounty = "", firstName: "Eva"),
                Anna(g => g.BirthDate = "", firstName: "Ugo"));

            response.Records.Should().ContainSingle();
            response.LeftOut.Select(Summary).Should().Equal(
                ("42", "Mario Rossi", LeftOutReason.MissingBirthProvince, 2, "Ida Verdi, Eva Verdi", false),
                ("42", "Mario Rossi", LeftOutReason.InvalidBirthDate, 1, "Ugo Verdi", true));
        }
    }
}
