using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace BookingCalendarApi.Clients
{
    /// <summary>
    /// Describes an answer of an external service without repeating its data: which fields it has, how many times, and in
    /// which format ("20230610" becomes '99999999', "Rossi" becomes 'a'). The answers contain personal data of the guests,
    /// so everything is reduced to its format unless it is listed here.
    /// </summary>
    public static class ResponseSummary
    {
        private const int MAX_FIELDS = 200;
        private const int MAX_FORMATS = 10;
        private const int MAX_FORMAT_LENGTH = 40;
        private const int MAX_MESSAGE_LENGTH = 300;
        private const string OTHER = "other";

        // codes with a few possible values, which say nothing about a person
        private static readonly HashSet<string> _codes = new(StringComparer.OrdinalIgnoreCase)
        {
            "esito", "status", "paymentMethod", "gender", "docType",
        };

        // texts written by the police and ISTAT services themselves
        private static readonly HashSet<string> _messages = new(StringComparer.OrdinalIgnoreCase)
        {
            "erroreCod", "erroreDes", "erroreDettaglio", "faultcode", "faultstring", "Fault/Code/Value", "Fault/Reason/Text", "ParseException/message",
        };

        /// <param name="body">Answer of the service, XML or JSON.</param>
        /// <param name="sent">Values sent in the request: a message that repeats them gets them replaced with an asterisk.</param>
        public static SortedDictionary<string, SortedDictionary<string, int>> Of(string body, IEnumerable<string> sent)
        {
            var fields = new SortedDictionary<string, SortedDictionary<string, int>>(StringComparer.Ordinal);
            var sentText = string.Join('\n', sent);
            var sentWords = Regex.Matches(sentText, @"[\p{L}\p{N}]{2,}").Select(word => word.Value).ToHashSet(StringComparer.OrdinalIgnoreCase);

            foreach (var (path, value, isText) in Values(body))
            {
                if (!fields.TryGetValue(path, out var formats))
                {
                    if (fields.Count == MAX_FIELDS)
                    {
                        continue;
                    }
                    fields[path] = formats = new SortedDictionary<string, int>(StringComparer.Ordinal);
                }
                var format = isText ? Describe(path, value) : value;
                if (!formats.ContainsKey(format) && formats.Count >= MAX_FORMATS)
                {
                    format = OTHER;
                }
                formats[format] = formats.GetValueOrDefault(format) + 1;
            }
            return fields;

            string Describe(string path, string value)
            {
                if (_messages.Any(message => path.Equals(message, StringComparison.OrdinalIgnoreCase) || path.EndsWith("/" + message, StringComparison.OrdinalIgnoreCase)))
                {
                    return Message(value, sentText, sentWords);
                }
                return _codes.Contains(path.Split('/', '.').Last()) && Regex.IsMatch(value, "^[A-Za-z]{1,12}$") ? value : Format(value);
            }
        }

        /// <summary>Values of the fields of an XML or JSON text.</summary>
        public static IEnumerable<string> ValuesOf(string text) => Values(text).Where(field => field.IsText).Select(field => field.Value);

        private static IEnumerable<(string Path, string Value, bool IsText)> Values(string text)
        {
            if (text.TrimStart().StartsWith('<'))
            {
                var root = XDocument.Parse(text).Root!;
                var body = root.Elements().FirstOrDefault(element => element.Name.LocalName == "Body");
                return (body?.Elements() ?? new[] { root }).SelectMany(element => Values(element, element.Name.LocalName));
            }
            using var json = JsonDocument.Parse(text);
            return Values(json.RootElement, "").ToList();
        }

        private static IEnumerable<(string, string, bool)> Values(XElement element, string path)
        {
            if (element.HasElements)
            {
                return element.Elements()
                    .SelectMany(child => Values(child, $"{path}/{child.Name.LocalName}"))
                    .Prepend((path, "object", false));
            }
            var isNull = element.Attributes().Any(attribute => attribute.Name.LocalName == "nil" && attribute.Value == "true");
            return new[] { isNull ? (path, "null", false) : (path, element.Value, true) };
        }

        private static IEnumerable<(string, string, bool)> Values(JsonElement element, string path) => element.ValueKind switch
        {
            JsonValueKind.Object => element.EnumerateObject()
                .SelectMany(property => Values(property.Value, path.Length == 0 ? property.Name : $"{path}.{property.Name}"))
                .Prepend((path, "object", false)),
            JsonValueKind.Array when element.GetArrayLength() == 0 => new[] { (path, "empty array", false) },
            JsonValueKind.Array => element.EnumerateArray().SelectMany(item => Values(item, path + "[]")),
            JsonValueKind.String => new[] { (path, element.GetString()!, true) },
            JsonValueKind.Number => new[] { (path, "number " + Format(element.GetRawText()).Trim('\''), false) },
            _ => new[] { (path, element.GetRawText(), false) },
        };

        private static string Format(string value)
        {
            var format = new StringBuilder();
            foreach (var character in value)
            {
                var symbol = char.IsDigit(character) ? '9' : char.IsAsciiLetter(character) ? 'a' : char.IsLetter(character) ? 'à' : char.IsControl(character) ? ' ' : character;
                // the length of a number is part of its format, the one of a word is not
                if (symbol is not ('a' or 'à') || format.Length == 0 || format[^1] != symbol)
                {
                    format.Append(symbol);
                }
                if (format.Length > MAX_FORMAT_LENGTH)
                {
                    return $"text of {value.Length} characters, {value.Count(c => c == '\n') + 1} lines";
                }
            }
            return $"'{format}'";
        }

        private static string Message(string value, string sentText, HashSet<string> sentWords)
        {
            var message = Regex.Replace(value, @"[\p{L}\p{N}]+", word =>
                sentWords.Contains(word.Value) || (word.Length >= 4 && sentText.Contains(word.Value, StringComparison.OrdinalIgnoreCase))
                    ? "*"
                    : Regex.Replace(word.Value, @"\p{N}", "9"));
            return message.Length > MAX_MESSAGE_LENGTH ? message[..MAX_MESSAGE_LENGTH] + "..." : message;
        }
    }
}
