using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using MediatR;
using ParkSpot.Web.Entities.Requests;
using ParkSpot.Web.Entities.Responses;
using ParkSpot.Web.Services.Interfaces;
namespace ParkSpot.Web.Handlers.Layout;
public class SaveLayoutCommandHandler : IRequestHandler<SaveLayoutCommandRequest>
{
    private readonly ILayoutService _layoutService;
    private readonly ICurrentActor _currentActor;
    public SaveLayoutCommandHandler(ILayoutService layoutService, ICurrentActor currentActor)
    {
        _layoutService = layoutService;
        _currentActor = currentActor;
    }
    public async Task Handle(SaveLayoutCommandRequest request, CancellationToken cancellationToken)
    {
        await _layoutService.SaveAsync(_currentActor.GetActor(), request, cancellationToken);
    }
}
