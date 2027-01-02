namespace BookingCalendarApi.Models.Responses
{
    public class ClientResponse
    {
        public string Id { get; set; }
        public string BookingId { get; set; }
        public string Name { get; set; }
        public string Surname { get; set; }
        public string DateOfBirth { get; set; }
        public string PlaceOfBirth { get; set; } = null;
        public string ProvinceOfBirth { get; set; } = null;
        public string StateOfBirth { get; set; } = null;

        // given only for the guests of a single stay, never in the results of a search
        public string Sex { get; set; } = null;
        public string Citizenship { get; set; } = null;
        public string DocType { get; set; } = null;
        public string DocNumber { get; set; } = null;
        public string DocCountry { get; set; } = null;
        public string DocCity { get; set; } = null;

        public ClientResponse(string id, string bookingId, string name, string surname, string dateOfBirth)
        {
            Id = id;
            BookingId = bookingId;
            Name = name;
            Surname = surname;
            DateOfBirth = dateOfBirth;
        }
    }
}
