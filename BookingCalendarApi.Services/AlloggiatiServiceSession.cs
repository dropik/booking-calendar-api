using BookingCalendarApi.Models.AlloggiatiService;
using BookingCalendarApi.Models.Exceptions;

using Sylvan.Data;
using Sylvan.Data.Csv;

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.ServiceModel;
using System.Threading.Tasks;

namespace BookingCalendarApi.Services
{
    public class AlloggiatiServiceSession : IAlloggiatiServiceSession
    {
        private readonly IStructureService _structureService;
        private readonly IPoliceClient _policeClient;

        private string Token { get; set; } = "";

        public AlloggiatiServiceSession(IStructureService structureService, IPoliceClient policeClient)
        {
            _structureService = structureService;
            _policeClient = policeClient;
        }

        public async Task Open()
        {
            try
            {
                var credentials = await _structureService.GetAlloggiatiServiceCredentials();
                var response = await _policeClient.GenerateTokenAsync(new Models.Clients.Police.GenerateTokenRequest()
                {
                    Body = new Models.Clients.Police.GenerateTokenRequestBody()
                    {
                        Utente = credentials.Utente,
                        Password = credentials.Password,
                        WsKey = credentials.WsKey,
                    }
                });
                if (!response.Body.Result.Esito)
                {
                    throw new BookingCalendarException(BCError.POLICE_SERVICE_ERROR, response.Body.Result.ErroreDettaglio);
                }

                Token = response.Body.GenerateTokenResult.Token;
            }
            catch (CommunicationException exception)
            {
                throw new BookingCalendarException(BCError.CONNECTION_ERROR, $"Failed establish connection to police service: {exception.Message}");
            }
        }

        public async Task SendData(IList<string> data, bool test)
        {
            var array = new List<string>();
            array.AddRange(data);

            try
            {
                var credentials = await _structureService.GetAlloggiatiServiceCredentials();
                if (test)
                {
                    var response = await _policeClient.TestAsync(new Models.Clients.Police.TestRequest()
                    {
                        Body = new Models.Clients.Police.TestRequestBody()
                        {
                            Utente = credentials.Utente,
                            Token = Token,
                            ElencoSchedine = array,
                        }
                    });
                    if (!response.Body.TestResult.Esito)
                    {
                        throw new BookingCalendarException(BCError.POLICE_SERVICE_ERROR, response.Body.TestResult.ErroreDettaglio);
                    }
                    ThrowIfRefused(data, response.Body.Result, sent: false);
                }
                else
                {
                    var response = await _policeClient.SendAsync(new Models.Clients.Police.SendRequest()
                    {
                        Body = new Models.Clients.Police.SendRequestBody()
                        {
                            Utente = credentials.Utente,
                            Token = Token,
                            ElencoSchedine = array,
                        }
                    });
                    if (!response.Body.SendResult.Esito)
                    {
                        throw new BookingCalendarException(BCError.POLICE_SERVICE_ERROR, response.Body.SendResult.ErroreDettaglio);
                    }
                    ThrowIfRefused(data, response.Body.Result, sent: true);
                }
            }
            catch (CommunicationException exception)
            {
                throw new BookingCalendarException(BCError.CONNECTION_ERROR, $"Failed establish connection to police service: {exception.Message}");
            }
        }

        // the service answers for each record, in the order in which they were sent
        private static void ThrowIfRefused(IList<string> data, Models.Clients.Police.ElencoSchedineEsito result, bool sent)
        {
            var refused = result.Dettaglio
                .Select((detail, index) => new { detail.Esito, detail.ErroreDettaglio, Line = data.ElementAtOrDefault(index) })
                .Where(detail => !detail.Esito)
                .Select(detail => new RefusedRecord { Line = detail.Line, Message = detail.ErroreDettaglio })
                .ToList();

            if (refused.Any())
            {
                throw new PoliceRecordsException(refused, sent);
            }
        }

        public async Task<byte[]> GetRicevuta(DateTime date)
        {
            try
            {
                var credentials = await _structureService.GetAlloggiatiServiceCredentials();
                var response = await _policeClient.RicevutaAsync(new Models.Clients.Police.RicevutaRequest()
                {
                    Body = new Models.Clients.Police.RicevutaRequestBody()
                    {
                        Utente = credentials.Utente,
                        Token = Token,
                        Data = date,
                    }
                });
                if (!response.Body.RicevutaResult.Esito)
                {
                    throw new BookingCalendarException(BCError.POLICE_SERVICE_ERROR, response.Body.RicevutaResult.ErroreDettaglio);
                }
                return response.Body.PDF;
            }
            catch (CommunicationException exception)
            {
                throw new BookingCalendarException(BCError.CONNECTION_ERROR, $"Failed establish connection to police service: {exception.Message}");
            }
        }

        public async Task<List<Place>> GetPlaces()
        {
            var tableDataStr = await GetTable(Models.Clients.Police.TipoTabella.Luoghi);
            var result = new List<Place>();
            using (var textReader = new StringReader(tableDataStr))
            {
                using (var csvReader = CsvDataReader.Create(textReader))
                {
                    result = csvReader.GetRecords<Place>().ToList();
                }

            }
            return result;
        }

        private async Task<string> GetTable(Models.Clients.Police.TipoTabella tipoTabella)
        {
            try
            {
                var credentials = await _structureService.GetAlloggiatiServiceCredentials();
                var response = await _policeClient.TabellaAsync(new Models.Clients.Police.TabellaRequest()
                {
                    Body = new Models.Clients.Police.TabellaRequestBody()
                    {
                        Utente = credentials.Utente,
                        Token = Token,
                        Tipo = tipoTabella
                    }
                });
                if (!response.Body.TabellaResult.Esito)
                {
                    throw new BookingCalendarException(BCError.POLICE_SERVICE_ERROR, response.Body.TabellaResult.ErroreDettaglio);
                }
                return response.Body.CSV;
            }
            catch (CommunicationException exception)
            {
                throw new BookingCalendarException(BCError.CONNECTION_ERROR, $"Failed establish connection to police service: {exception.Message}");
            }
        }
    }
}
