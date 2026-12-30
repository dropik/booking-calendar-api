using AlloggiatiService;

using BookingCalendarApi.Services;

using C59Service;

namespace BookingCalendarApi.Clients
{
    public static class ServiceClientsExtensions
    {
        /// <summary>Clients of the external services: Iperbooking, police and ISTAT.</summary>
        public static IServiceCollection AddServiceClients(this IServiceCollection services, IConfiguration configuration)
        {
            services.AddHttpClient<IIperbooking, Iperbooking>(client =>
            {
                client.BaseAddress = new Uri(configuration["Iperbooking:BaseUrl"] ?? Iperbooking.DEFAULT_BASE_URL);
            })
                .RemoveAllLoggers() // its urls contain the credentials
                .AddHttpMessageHandler(provider => new ServiceCallLog("Iperbooking", Logger(provider)));

            services.AddTransient<ServiceSoap>(provider =>
            {
                var client = new ServiceSoapClient();
                client.Endpoint.EndpointBehaviors.Add(new ServiceCallLog.Behavior("Police", Logger(provider)));
                return client;
            });
            services.AddTransient<IPoliceClient, PoliceClient>();

            services.AddTransient<EC59ServiceEndpoint>(provider =>
            {
                var client = new EC59ServiceEndpointClient();
                client.Endpoint.EndpointBehaviors.Add(new ServiceCallLog.Behavior("Istat", Logger(provider)));
                return client;
            });
            services.AddTransient<IC59Client, C59Client>();
            return services;
        }

        private static ILogger<ServiceCallLog> Logger(IServiceProvider provider) => provider.GetRequiredService<ILogger<ServiceCallLog>>();
    }
}
