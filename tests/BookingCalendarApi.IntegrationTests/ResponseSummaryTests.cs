using BookingCalendarApi.Clients;

namespace BookingCalendarApi.IntegrationTests
{
    public class ResponseSummaryTests
    {
        private static IDictionary<string, int> Field(string body, string path, params string[] sent) => ResponseSummary.Of(body, sent)[path];

        [Fact]
        public void Json_fields_are_reduced_to_their_formats()
        {
            const string guests = @"{""reservations"":[{""id"":4512,""guests"":[
                {""firstName"":""Mario"",""birthDate"":""19800115"",""gender"":""M"",""docNumber"":""AB12345"",""child"":false},
                {""firstName"":""Niccolò Maria"",""birthDate"":"""",""gender"":""F"",""docNumber"":null}]},{""id"":7,""guests"":[]}]}";

            var fields = ResponseSummary.Of(guests, Array.Empty<string>());

            fields.Should().BeEquivalentTo(new Dictionary<string, Dictionary<string, int>>
            {
                [""] = new() { ["object"] = 1 },
                ["reservations[]"] = new() { ["object"] = 2 },
                ["reservations[].id"] = new() { ["number 9999"] = 1, ["number 9"] = 1 },
                ["reservations[].guests"] = new() { ["empty array"] = 1 },
                ["reservations[].guests[]"] = new() { ["object"] = 2 },
                ["reservations[].guests[].firstName"] = new() { ["'a'"] = 1, ["'aà a'"] = 1 },
                ["reservations[].guests[].birthDate"] = new() { ["'99999999'"] = 1, ["''"] = 1 },
                ["reservations[].guests[].gender"] = new() { ["M"] = 1, ["F"] = 1 },
                ["reservations[].guests[].docNumber"] = new() { ["'a99999'"] = 1, ["null"] = 1 },
                ["reservations[].guests[].child"] = new() { ["false"] = 1 },
            });
        }

        [Fact]
        public void Xml_fields_are_reduced_to_their_formats()
        {
            const string answer = @"<s:Envelope xmlns:s=""s"" xmlns:i=""i""><s:Header/><s:Body><answer xmlns=""n""><date>2023-06-09T00:00:00+02:00</date><none i:nil=""true""/><empty/></answer></s:Body></s:Envelope>";

            ResponseSummary.Of(answer, Array.Empty<string>()).Should().BeEquivalentTo(new Dictionary<string, Dictionary<string, int>>
            {
                ["answer"] = new() { ["object"] = 1 },
                ["answer/date"] = new() { ["'9999-99-99a99:99:99+99:99'"] = 1 },
                ["answer/none"] = new() { ["null"] = 1 },
                ["answer/empty"] = new() { ["''"] = 1 },
            });
        }

        [Fact]
        public void Long_texts_are_reduced_to_their_size()
        {
            Field($"<csv>{string.Concat(Enumerable.Repeat("1;2;ROMA;RM\n", 100))}</csv>", "csv").Should().ContainKey("text of 1200 characters, 101 lines");
        }

        [Fact]
        public void Messages_are_kept_without_the_values_that_were_sent()
        {
            const string answer = "<r><esito>false</esito><ErroreDettaglio>Riga 12: cognome Rossi o Li di MARIO non valido, documento AB123</ErroreDettaglio></r>";

            var message = Field(answer, "r/ErroreDettaglio", "16ROSSI   MARIO   1", "LI   ANNA", "xAB123x").Keys.Should().ContainSingle().Subject;

            message.Should().Be("Riga 99: cognome * o * di * non valido, documento *");
            Field(answer, "r/esito").Should().ContainKey("false");
        }

        [Fact]
        public void Summaries_stay_small()
        {
            var formats = string.Join(",", Enumerable.Range(1, 15).Select(length => $"\"{new string('1', length)}\""));
            Field($"[{formats}]", "[]").Should().HaveCount(11).And.Contain("other", 5);

            var fields = string.Join(",", Enumerable.Range(1, 300).Select(number => $"\"f{number}\":1"));
            ResponseSummary.Of($"{{{fields}}}", Array.Empty<string>()).Should().HaveCount(200);
        }
    }
}
