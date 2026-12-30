using System.Net;
using System.ServiceModel;

using AlloggiatiService;

using BookingCalendarApi.Clients;
using BookingCalendarApi.IntegrationTests.Infrastructure;
using BookingCalendarApi.Models.Clients.C59;

using C59Service;

using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

using Police = BookingCalendarApi.Models.Clients.Police;

namespace BookingCalendarApi.IntegrationTests
{
    /// <summary>
    /// What is really sent to the police and ISTAT web services and how their answers are read. The recorded requests
    /// in SoapMessages are the format these services are known to accept in production.
    /// </summary>
    public class SoapMessagesTests
    {
        private const string Ok = "<esito>true</esito>";

        private readonly SoapRecorder _soap = new();
        private readonly LogRecorder _logs = new();
        private readonly PoliceClient _police;
        private readonly C59Client _c59;

        public SoapMessagesTests()
        {
            // created by the container, like in the application
            var services = new ServiceCollection().AddLogging(logging => logging.AddProvider(_logs)).AddServiceClients(new ConfigurationBuilder().Build()).BuildServiceProvider();

            var police = (ServiceSoapClient)services.GetRequiredService<ServiceSoap>();
            police.Endpoint.EndpointBehaviors.Add(_soap);
            _police = new PoliceClient(police);

            var c59 = (EC59ServiceEndpointClient)services.GetRequiredService<EC59ServiceEndpoint>();
            c59.Endpoint.EndpointBehaviors.Add(_soap);
            _c59 = new C59Client(c59);
        }

        private void ShouldBeSentToPolice(string operation)
        {
            _soap.Url.Should().Be(new Uri("https://alloggiatiweb.poliziadistato.it/service/service.asmx"));
            _soap.ContentType.Should().StartWith("application/soap+xml").And.Contain($"action=\"AlloggiatiService/{operation}\"");
            _soap.ShouldMatch($"police-{operation}");
        }

        private void ShouldBeSentToIstat(string operation)
        {
            _soap.Url.Should().Be(new Uri("https://dtu.provincia.tn.it/c59service"));
            _soap.ContentType.Should().StartWith("text/xml");
            _soap.ShouldMatch($"istat-{operation}");
        }

        [Fact]
        public async Task Police_token_is_requested_with_the_credentials()
        {
            _soap.ResponseBody = $@"<GenerateTokenResponse xmlns=""AlloggiatiService"">
                <GenerateTokenResult><issued>2023-06-10T10:00:00</issued><expires>2023-06-10T11:00:00</expires><token>the-token</token></GenerateTokenResult>
                <result>{Ok}</result></GenerateTokenResponse>";

            var response = await _police.GenerateTokenAsync(new Police.GenerateTokenRequest
            {
                Body = new Police.GenerateTokenRequestBody { Utente = "user", Password = "p&ssword", WsKey = "key==" },
            });

            ShouldBeSentToPolice("GenerateToken");
            response.Body.Result.Esito.Should().BeTrue();
            response.Body.GenerateTokenResult.Token.Should().Be("the-token");
        }

        [Fact]
        public async Task Police_places_table_is_requested()
        {
            _soap.ResponseBody = $@"<TabellaResponse xmlns=""AlloggiatiService""><TabellaResult>{Ok}</TabellaResult><CSV>a;b&#10;1;2</CSV></TabellaResponse>";

            var response = await _police.TabellaAsync(new Police.TabellaRequest
            {
                Body = new Police.TabellaRequestBody { Utente = "user", Token = "the-token", Tipo = Police.TipoTabella.Luoghi },
            });

            ShouldBeSentToPolice("Tabella");
            response.Body.TabellaResult.Esito.Should().BeTrue();
            response.Body.CSV.Should().Be("a;b\n1;2");
        }

        [Fact]
        public async Task Police_records_are_tested()
        {
            _soap.ResponseBody = $@"<TestResponse xmlns=""AlloggiatiService""><TestResult>{Ok}</TestResult>
                <result><SchedineValide>1</SchedineValide><Dettaglio>
                    <EsitoOperazioneServizio>{Ok}</EsitoOperazioneServizio>
                    <EsitoOperazioneServizio><esito>false</esito><ErroreDettaglio>Data errata</ErroreDettaglio></EsitoOperazioneServizio>
                </Dettaglio></result></TestResponse>";

            var response = await _police.TestAsync(new Police.TestRequest
            {
                Body = new Police.TestRequestBody { Utente = "user", Token = "the-token", ElencoSchedine = { "16ROSSI   MARIO  ", "17VERDI   LUIGI  " } },
            });

            ShouldBeSentToPolice("Test");
            response.Body.TestResult.Esito.Should().BeTrue();
            response.Body.Result.Dettaglio.Select(d => (d.Esito, d.ErroreDettaglio)).Should().Equal((true, null!), (false, "Data errata"));
        }

        [Fact]
        public async Task Police_records_are_sent()
        {
            _soap.ResponseBody = $@"<SendResponse xmlns=""AlloggiatiService""><SendResult>{Ok}</SendResult>
                <result><SchedineValide>1</SchedineValide><Dettaglio><EsitoOperazioneServizio>{Ok}</EsitoOperazioneServizio></Dettaglio></result></SendResponse>";

            var response = await _police.SendAsync(new Police.SendRequest
            {
                Body = new Police.SendRequestBody { Utente = "user", Token = "the-token", ElencoSchedine = { "16ROSSI   MARIO  " } },
            });

            ShouldBeSentToPolice("Send");
            response.Body.SendResult.Esito.Should().BeTrue();
            response.Body.Result.Dettaglio.Should().ContainSingle().Which.Esito.Should().BeTrue();
        }

        [Fact]
        public async Task Police_receipt_is_requested_by_date()
        {
            var pdf = new byte[] { 0x25, 0x50, 0x44, 0x46, 0x00, 0xff };
            _soap.ResponseBody = $@"<RicevutaResponse xmlns=""AlloggiatiService""><RicevutaResult>{Ok}</RicevutaResult><PDF>{Convert.ToBase64String(pdf)}</PDF></RicevutaResponse>";

            var response = await _police.RicevutaAsync(new Police.RicevutaRequest
            {
                Body = new Police.RicevutaRequestBody { Utente = "user", Token = "the-token", Data = new DateTime(2023, 6, 10) },
            });

            ShouldBeSentToPolice("Ricevuta");
            response.Body.RicevutaResult.Esito.Should().BeTrue();
            response.Body.PDF.Should().Equal(pdf);
        }

        [Fact]
        public async Task Istat_last_uploads_are_requested()
        {
            _soap.ResponseBody = @"<n:ultimoC59Response xmlns:n=""http://movimentazione.manager.web.module.dtu.infotn.it/""><return>
                <elencoC59><dataMovimentazione>2023-06-09T00:00:00+02:00</dataMovimentazione><totalePresenti>12</totalePresenti></elencoC59>
                </return></n:ultimoC59Response>";

            var response = await _c59.UltimoC59Async(new UltimoC59Request { Username = "user", Password = "p&ssword", Struttura = 555 });

            ShouldBeSentToIstat("ultimoC59");
            var last = response.Return.ElencoC59.Should().ContainSingle().Subject;
            last.TotalePresenti.Should().Be(12);
            last.DataMovimentazione.ToUniversalTime().Should().Be(new DateTime(2023, 6, 8, 22, 0, 0));
        }

        [Fact]
        public async Task Calls_are_logged_without_what_was_sent()
        {
            _soap.ResponseBody = $@"<TestResponse xmlns=""AlloggiatiService""><TestResult>{Ok}</TestResult><result><SchedineValide>0</SchedineValide><Dettaglio>
                <EsitoOperazioneServizio><esito>false</esito><ErroreDettaglio>Data errata per ROSSI</ErroreDettaglio></EsitoOperazioneServizio>
                </Dettaglio></result></TestResponse>";
            await _police.TestAsync(new Police.TestRequest
            {
                Body = new Police.TestRequestBody { Utente = "the-user", Token = "the-token", ElencoSchedine = { "16ROSSI   MARIO  " } },
            });
            _soap.ResponseStatus = HttpStatusCode.InternalServerError;
            _soap.ResponseBody = @"<s:Fault xmlns:s=""http://schemas.xmlsoap.org/soap/envelope/""><faultcode>s:Server</faultcode><faultstring>Unparseable date</faultstring></s:Fault>";
            await FluentActions.Awaiting(SendMovementsAsync).Should().ThrowAsync<FaultException>();

            _logs.Lines.Should().HaveCount(2);
            _logs.Lines[0].Should().Contain(@"""Service"":""Police"",""Operation"":""Test""").And.Contain(@"""Status"":200").And.Contain("Data errata per *");
            _logs.Lines[0].Should().NotContain("ROSSI").And.NotContain("the-user").And.NotContain("the-token").And.NotContain("https:");
            _logs.Lines[1].Should().Contain(@"""Service"":""Istat"",""Operation"":""inviaC59Full""").And.Contain(@"""Status"":500").And.Contain("Unparseable date");
        }

        private Task SendMovementsAsync() => _c59.InviaC59FullAsync(new InviaC59FullRequest
        {
            Username = "user",
            Password = "p&ssword",
            Struttura = 555,
            C59 = new Models.Clients.C59.C59WSPO
            {
                DataMovimentazione = new DateTime(2023, 6, 10),
                EsercizioAperto = true,
                TotaleArrivi = 3,
                TotalePartenze = 1,
                TotalePresenti = 14,
                UnitaAbitativeDisponibili = 11,
                UnitaAbitativeOccupate = 0,
                Movimenti = new[]
                {
                    new MovimentoWSPO { Targa = "RM", Italia = true, Arrivi = 2, Partenze = 1 },
                    new MovimentoWSPO { Targa = "GERMANIA", Italia = false, Arrivi = 1, Partenze = 0 },
                },
            },
        });

        [Fact]
        public async Task Istat_movements_are_sent()
        {
            _soap.ResponseBody = @"<n:inviaC59FullResponse xmlns:n=""http://movimentazione.manager.web.module.dtu.infotn.it/"" />";

            await SendMovementsAsync();

            ShouldBeSentToIstat("inviaC59Full");
        }

        [Fact]
        public async Task Istat_refusals_are_faults()
        {
            _soap.ResponseStatus = HttpStatusCode.InternalServerError;
            _soap.ResponseBody = @"<s:Fault xmlns:s=""http://schemas.xmlsoap.org/soap/envelope/""><faultcode>s:Server</faultcode><faultstring>Unparseable date</faultstring></s:Fault>";

            (await FluentActions.Awaiting(SendMovementsAsync).Should().ThrowAsync<FaultException>()).WithMessage("Unparseable date");
        }

        [Fact]
        public async Task Istat_dates_it_can_not_parse_are_faults()
        {
            _soap.ResponseStatus = HttpStatusCode.InternalServerError;
            _soap.ResponseBody = @"<s:Fault xmlns:s=""http://schemas.xmlsoap.org/soap/envelope/""><faultcode>s:Server</faultcode><faultstring>Unparseable date</faultstring>
                <detail><n:ParseException xmlns:n=""http://movimentazione.manager.web.module.dtu.infotn.it/""><errorOffset>3</errorOffset><message>bad</message></n:ParseException></detail></s:Fault>";

            var fault = (await FluentActions.Awaiting(SendMovementsAsync).Should().ThrowAsync<FaultException<ParseException>>()).Which;

            fault.Message.Should().Be("Unparseable date");
            fault.Detail.errorOffset.Should().Be(3);
        }
    }
}
