using System.Collections.Generic;

namespace BookingCalendarApi.Models.Exceptions
{
    /// <summary>The police refused some of the records.</summary>
    public class PoliceRecordsException : BookingCalendarException
    {
        public PoliceRecordsException(List<RefusedRecord> refused, bool sent) : base(BCError.POLICE_SERVICE_ERROR, refused[0].Message)
        {
            Refused = refused;
            Sent = sent;
        }

        public List<RefusedRecord> Refused { get; private set; }

        /// <summary>The other records have been sent: it was not only a test.</summary>
        public bool Sent { get; private set; }
    }

    public class RefusedRecord
    {
        public string Line { get; set; } = "";
        public string Message { get; set; } = "";
    }
}
