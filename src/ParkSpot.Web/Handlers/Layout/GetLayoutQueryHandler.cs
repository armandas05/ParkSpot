using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using MediatR;
using ParkSpot.Web.Entities.Requests;
using ParkSpot.Web.Entities.Responses;
using ParkSpot.Web.Services.Interfaces;
namespace ParkSpot.Web.Handlers.Layout;
public class GetLayoutQueryHandler : IRequestHandler<GetLayoutQueryRequest, GetLayoutQueryResponse>
{
    private readonly ILayoutService _layoutService;
    private readonly ICurrentActor _currentActor;
    public GetLayoutQueryHandler(ILayoutService layoutService, ICurrentActor currentActor)
    {
        _layoutService = layoutService;
        _currentActor = currentActor;
    }
    public async Task<GetLayoutQueryResponse> Handle(GetLayoutQueryRequest request, CancellationToken cancellationToken)
    {
        return await _layoutService.GetAsync(_currentActor.GetActor(), request, cancellationToken);
    }
}
