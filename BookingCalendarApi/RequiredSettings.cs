using System.Text;

using ApiEnvironment = BookingCalendarApi.Models.Configurations.Environment;

namespace BookingCalendarApi
{
    /// <summary>
    /// Stops the startup when a setting is missing or invalid. A missing ApiSettings:Environment in particular
    /// would silently mean Development, in which nothing is sent to the police and ISTAT.
    /// </summary>
    public static class RequiredSettings
    {
        // required by HMAC-SHA256
        private const int MIN_JWT_KEY_BYTES = 32;

        public static void Validate(IConfiguration configuration)
        {
            var invalid = new List<string>();

            if (string.IsNullOrWhiteSpace(configuration["DB:ConnectionString"]))
            {
                invalid.Add("DB:ConnectionString is missing");
            }
            if (Encoding.UTF8.GetByteCount(configuration["JWT:Key"] ?? "") < MIN_JWT_KEY_BYTES)
            {
                invalid.Add($"JWT:Key is missing or shorter than {MIN_JWT_KEY_BYTES} bytes");
            }
            if (string.IsNullOrWhiteSpace(configuration["JWT:Issuer"]))
            {
                invalid.Add("JWT:Issuer is missing");
            }
            if (!Uri.TryCreate(configuration["FrontendUrl"], UriKind.Absolute, out _))
            {
                invalid.Add("FrontendUrl is missing or not a url");
            }
            if (!Enum.GetNames<ApiEnvironment>().Contains(configuration["ApiSettings:Environment"]))
            {
                invalid.Add($"ApiSettings:Environment must be one of {string.Join(", ", Enum.GetNames<ApiEnvironment>())}");
            }

            if (invalid.Count > 0)
            {
                // names only: values may be secret
                throw new InvalidOperationException($"Invalid settings: {string.Join("; ", invalid)}");
            }
        }
    }
}
