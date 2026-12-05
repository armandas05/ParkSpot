using MediatR;
using ParkSpot.Web.Entities.Requests;
using ParkSpot.Web.Entities.Responses;
using ParkSpot.Web.Services.Interfaces;
using System.Threading;
using System.Threading.Tasks;

namespace ParkSpot.Web.Handlers.Management;

public class UpdateReservationLimitCommandHandler : IRequestHandler<UpdateReservationLimitCommandRequest>
{
    private readonly IManagementService _managementService;
    private readonly ICurrentActor _currentActor;

    public UpdateReservationLimitCommandHandler(IManagementService managementService, ICurrentActor currentActor)
    {
        _managementService = managementService;
        _currentActor = currentActor;
    }

    public async Task Handle(UpdateReservationLimitCommandRequest request, CancellationToken cancellationToken)
    {
        await _managementService.UpdateReservationLimitAsync(_currentActor.GetActor().OrganizationId!.Value, request, cancellationToken);
    }
}
