using ParkSpot.Web.Entities.Responses;
using ParkSpot.Web.Entities.Requests;
using ParkSpot.Web.Entities.Data;
using ParkSpot.Web.Exceptions;
using ParkSpot.Web.Repositories.Interfaces;
using ParkSpot.Web.Services.Interfaces;
using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
namespace ParkSpot.Web.Services;

public class ManagementService : IManagementService
{
    private readonly IParkingRepository _parkingRepository;
    private readonly ILayoutService _layoutService;
    private readonly TimeProvider _timeProvider;
    private readonly IInputValidator _inputValidator;

    public ManagementService(
        IParkingRepository parkingRepository,
        ILayoutService layoutService,
        TimeProvider timeProvider,
        IInputValidator inputValidator)
    {
        _parkingRepository = parkingRepository;
        _layoutService = layoutService;
        _timeProvider = timeProvider;
        _inputValidator = inputValidator;
    }

    public async Task<ParkingLot> CreateLotAsync(int organizationId, CreateLotCommandRequest request, CancellationToken cancellationToken)
    {
        var parkingLot = new ParkingLot
        {
            OrganizationId = organizationId,
            Name = _inputValidator.ValidateRequiredText(request.Data.Name, "Pavadinimas", 120),
            Address = _inputValidator.ValidateRequiredText(request.Data.Address, "Adresas", 240),
            CreatedAt = _timeProvider.GetUtcNow().UtcDateTime
        };

        await _parkingRepository.AddLotAsync(parkingLot, cancellationToken);

        return parkingLot;
    }

    public async Task AddSpotsAsync(int organizationId, AddSpotsCommandRequest request, CancellationToken cancellationToken)
    {
        if (request.Data.Count < 1 || request.Data.Count > 500)
            throw new DomainException("Nurodykite 1–500 vietų kiekį.");

        await _layoutService.AddSpotsAsync(organizationId, request.ParkingLotId, request.Data.Count, cancellationToken);
    }

    public async Task SetAvailabilityAsync(int organizationId, SetAvailabilityCommandRequest request, CancellationToken cancellationToken)
    {
        var parkingSpot = await _parkingRepository.FindSpotForOrganizationAsync(request.ParkingSpotId, organizationId, cancellationToken)
                    ?? throw new DomainException("Vieta nerasta.", 404);

        parkingSpot.IsReservable = request.Data.IsReservable;

        await _parkingRepository.UpdateAvailabilityAsync(parkingSpot, cancellationToken);
    }

    public async Task<GetReservationSettingsQueryResponse> GetReservationSettingsAsync(int organizationId, CancellationToken cancellationToken)
    {
        return await _parkingRepository.GetReservationSettingsAsync(organizationId, cancellationToken)
            ?? throw new DomainException("Organizacija nerasta.", 404);
    }

    public async Task UpdateReservationLimitAsync(int organizationId, UpdateReservationLimitCommandRequest request, CancellationToken cancellationToken)
    {
        var minutes = request.Data.MaxReservationMinutes;
        if ((!request.ParkingLotId.HasValue && !minutes.HasValue) || minutes < 1 || minutes > 10080)
            throw new DomainException("Maksimali rezervacijos trukmė turi būti nuo 1 iki 10080 minučių.");

        if (!await _parkingRepository.UpdateReservationLimitAsync(organizationId, request, cancellationToken))
            throw new DomainException("Organizacija arba aikštelė nerasta.", 404);
    }
}
