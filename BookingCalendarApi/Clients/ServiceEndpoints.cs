using System.ServiceModel;
using System.ServiceModel.Description;

// Completes the clients generated in Connected Services, which must not be edited: the addresses in the WSDLs
// are not reliable, the one of ISTAT is even reachable only from inside their network.

namespace AlloggiatiService
{
    public partial class ServiceSoapClient
    {
        public ServiceSoapClient() : this(EndpointConfiguration.ServiceSoap12) { }

        static partial void ConfigureEndpoint(ServiceEndpoint serviceEndpoint, ClientCredentials clientCredentials)
        {
            serviceEndpoint.Address = new EndpointAddress("https://alloggiatiweb.poliziadistato.it/service/service.asmx");
        }
    }
}

namespace C59Service
{
    public partial class EC59ServiceEndpointClient
    {
        static partial void ConfigureEndpoint(ServiceEndpoint serviceEndpoint, ClientCredentials clientCredentials)
        {
            serviceEndpoint.Address = new EndpointAddress("https://dtu.provincia.tn.it/c59service");
            ((BasicHttpBinding)serviceEndpoint.Binding).Security.Mode = BasicHttpSecurityMode.Transport;
        }
    }
}
