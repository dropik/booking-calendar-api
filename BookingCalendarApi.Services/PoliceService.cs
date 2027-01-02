using BookingCalendarApi.Models.Configurations;
using BookingCalendarApi.Models.Exceptions;
using BookingCalendarApi.Models.Requests;
using BookingCalendarApi.Models.Responses;
using BookingCalendarApi.Repository;
using BookingCalendarApi.Repository.Extensions;

using Microsoft.Extensions.Options;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace BookingCalendarApi.Services
{
    public class PoliceService : IPoliceService
    {
        private readonly IAlloggiatiServiceSession _session;
        private readonly IAssignedBookingWithGuestsProvider _bookingWithGuestsProvider;
        private readonly DataContext _dataContext;
        private readonly ITrackedRecordsComposer _trackedRecordsComposer;
        private readonly IPoliceRecordsReader _recordsReader;
        private readonly IRepository _repository;
        private readonly ApiSettings _apiSettings;

        public PoliceService(
            IAlloggiatiServiceSession session,
            IAssignedBookingWithGuestsProvider bookingWithGuestsProvider,
            DataContext dataContext,
            ITrackedRecordsComposer trackedRecordsComposer,
            IPoliceRecordsReader recordsReader,
            IRepository repository,
            IOptions<ApiSettings> apiSettings)
        {
            _session = session;
            _bookingWithGuestsProvider = bookingWithGuestsProvider;
            _dataContext = dataContext;
            _trackedRecordsComposer = trackedRecordsComposer;
            _recordsReader = recordsReader;
            _repository = repository;
            _apiSettings = apiSettings.Value;
        }

        public async Task<PoliceRicevutaResponse> GetRicevuta(string date)
        {
            await _session.Open();
            var pdf = await _session.GetRicevuta(DateTime.ParseExact(date, "yyyy-MM-dd", null));
            return new PoliceRicevutaResponse()
            {
                Pdf = pdf,
                FileName = $"polizia-ricevuta-{date}.pdf",
            };
        }

        public async Task<PoliceRecordsResponse> GetRecords(string date)
        {
            await _session.Open();
            await LoadCodes();
            var bookings = await _bookingWithGuestsProvider.GetComplete(date);

            return _recordsReader.Read(bookings
                .SelectByArrival(DateTime.ParseExact(date, "yyyy-MM-dd", null))
                .ToList());
        }

        public async Task Test(PoliceSendRequest request)
        {
            await _session.Open();
            var records = await ComposeRecords(request);
            await _session.SendData(records, true);
        }

        public async Task Send(PoliceSendRequest request)
        {
            await _session.Open();
            var records = await ComposeRecords(request);
            await _session.SendData(records, true);        // test it first

            if (_apiSettings.Environment == Models.Configurations.Environment.Production)
            {
                await _session.SendData(records, false);       // if no exception occured - send
            }
        }

        public async Task<List<string>> GetProvinces()
        {
            await _session.Open();
            var places = await _session.GetPlaces();
            return places
                .Select(p => p.Provincia)
                .Distinct()
                .Except(new List<string>() { "ES" })
                .OrderBy(p => p)
                .ToList();
        }

        private async Task LoadCodes()
        {
            _dataContext.Nations.AddRange(await _repository.Nations.ToListAsync());
            _dataContext.Places.AddRange(await _session.GetPlaces());
        }

        private async Task<List<string>> ComposeRecords(PoliceSendRequest request)
        {
            await LoadCodes();
            var assignedBookingsWithGuests = await _bookingWithGuestsProvider.Get(request.Date);

            var records = assignedBookingsWithGuests
                .SelectByArrival(DateTime.ParseExact(request.Date, "yyyy-MM-dd", null))
                .UseComposer(_trackedRecordsComposer)
                .ToList();

            if (request.Lines != null && !request.Lines.SequenceEqual(records))
            {
                throw new BookingCalendarException(BCError.POLICE_RECORDS_CHANGED, "The records are no longer those that were shown");
            }

            return records;
        }
    }
}
