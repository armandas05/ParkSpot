using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using ParkSpot.Web.Models;
using ParkSpot.Web.Entities.Requests;
using ParkSpot.Web.Entities.Responses;
namespace ParkSpot.Web.Repositories.Interfaces;

public interface ILayoutRepository
{
    Task<GetLayoutQueryResponse> GetAsync(Actor actor, int parkingLotId, CancellationToken cancellationToken);
    Task SaveAsync(int organizationId, SaveLayoutCommandRequest request, CancellationToken cancellationToken);
    Task<IReadOnlyList<SpotOccupancyResponse>> GetOccupancyAsync(Actor actor, GetSpotOccupancyQueryRequest request, CancellationToken cancellationToken);
}
