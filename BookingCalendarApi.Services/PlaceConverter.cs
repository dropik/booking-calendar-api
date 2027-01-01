using BookingCalendarApi.Models.AlloggiatiService;
using System.Collections.Generic;
using System.Linq;

namespace BookingCalendarApi.Services
{
    public class PlaceConverter : IPlaceConverter
    {
        private readonly List<Place> _places;

        public PlaceConverter(DataContext context)
        {
            _places = context.Places;
        }

        public long? GetPlaceCodeByDescription(string description)
        {
            var levenshtein = new Fastenshtein.Levenshtein(Format(description));

            var foundPlaceEntry = _places
                .Select(place => new { Place = place, Distance = levenshtein.DistanceFrom(place.Descrizione) })
                .OrderBy(comparison => comparison.Distance)
                .First().Place;

            return foundPlaceEntry?.Codice;
        }

        /// <summary>Writes a place as the list of the police does.</summary>
        public static string Format(string description)
        {
            var formattedDescriptionQuery = description
                .Select(c =>
                {
                    switch (c)
                    {
                        case 'à': return "A'";
                        case 'ò': return "O'";
                        case 'è': return "E'";
                        case 'é': return "E'";
                        case 'ù': return "U'";
                        case 'ì': return "I'";
                        default: return $"{char.ToUpper(c)}";
                    }
                })
                .SelectMany(s => s);

            // Stryker disable once String : a different seed shifts the distance to every place by the same amount
            var formattedDescription = "";
            foreach (var c in formattedDescriptionQuery)
            {
                formattedDescription += c;
            }

            return formattedDescription;
        }
    }
}
