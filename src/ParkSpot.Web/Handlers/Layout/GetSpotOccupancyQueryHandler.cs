using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using MediatR;
using ParkSpot.Web.Entities.Requests;
using ParkSpot.Web.Entities.Responses;
using ParkSpot.Web.Services.Interfaces;
namespace ParkSpot.Web.Handlers.Layout;
public class GetSpotOccupancyQueryHandler : IRequestHandler<GetSpotOccupancyQueryRequest, IReadOnlyList<SpotOccupancyResponse>>
{
    private readonly ILayoutService _layoutService;
    private readonly ICurrentActor _currentActor;
    public GetSpotOccupancyQueryHandler(ILayoutService layoutService, ICurrentActor currentActor)
    {
        _layoutService = layoutService;
        _currentActor = currentActor;
    }
    public async Task<IReadOnlyList<SpotOccupancyResponse>> Handle(GetSpotOccupancyQueryRequest request, CancellationToken cancellationToken)
    {
        return await _layoutService.GetOccupancyAsync(_currentActor.GetActor(), request, cancellationToken);
    }
}
