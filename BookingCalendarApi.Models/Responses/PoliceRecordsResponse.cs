using System.Collections.Generic;

namespace BookingCalendarApi.Models.Responses
{
    public class PoliceRecordsResponse
    {
        public List<PoliceRecordResponse> Records { get; set; } = new List<PoliceRecordResponse>();
        public List<PoliceLeftOutResponse> LeftOut { get; set; } = new List<PoliceLeftOutResponse>();
    }

    /// <summary>One record as it is sent, and what its fields say.</summary>
    public class PoliceRecordResponse
    {
        public string BookingId { get; set; }
        public string BookingName { get; set; }
        public string Line { get; set; }

        public string Type { get; set; }
        public string Arrival { get; set; }
        public string Nights { get; set; }
        public string Surname { get; set; }
        public string Name { get; set; }
        public string Sex { get; set; }
        public string BirthDate { get; set; }
        public PoliceCodeResponse PlaceOfBirth { get; set; }
        public string ProvinceOfBirth { get; set; }
        public PoliceCodeResponse StateOfBirth { get; set; }
        public PoliceCodeResponse Citizenship { get; set; }
        public string DocType { get; set; }
        public string DocNumber { get; set; }
        public PoliceCodeResponse DocIssuer { get; set; }

        /// <summary>Fields for which Iperbooking has something else, with its value, empty when it has none.</summary>
        public Dictionary<string, string> Differences { get; set; } = new Dictionary<string, string>();
    }

    public class PoliceCodeResponse
    {
        public string Code { get; set; }
        /// <summary>Null when the code is in none of the lists.</summary>
        public string Name { get; set; }
    }

    /// <summary>Guests of a booking that are not sent for the same reason.</summary>
    public class PoliceLeftOutResponse
    {
        public string BookingId { get; set; }
        public string BookingName { get; set; }
        public string Reason { get; set; }
        /// <summary>How many they are, including those without a name.</summary>
        public int Count { get; set; }
        public List<string> Guests { get; set; } = new List<string>();
        /// <summary>Nothing can be sent for that day until this is corrected.</summary>
        public bool Blocking { get; set; }
    }
}
