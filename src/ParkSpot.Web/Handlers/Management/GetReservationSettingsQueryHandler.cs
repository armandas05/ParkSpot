using MediatR;
using ParkSpot.Web.Entities.Requests;
using ParkSpot.Web.Entities.Responses;
using ParkSpot.Web.Services.Interfaces;
using System.Threading;
using System.Threading.Tasks;

namespace ParkSpot.Web.Handlers.Management;

public class GetReservationSettingsQueryHandler : IRequestHandler<GetReservationSettingsQueryRequest, GetReservationSettingsQueryResponse>
{
    private readonly IManagementService _managementService;
    private readonly ICurrentActor _currentActor;

    public GetReservationSettingsQueryHandler(IManagementService managementService, ICurrentActor currentActor)
    {
        _managementService = managementService;
        _currentActor = currentActor;
    }

    public async Task<GetReservationSettingsQueryResponse> Handle(GetReservationSettingsQueryRequest request, CancellationToken cancellationToken)
    {
        return await _managementService.GetReservationSettingsAsync(_currentActor.GetActor().OrganizationId!.Value, cancellationToken);
    }
}
