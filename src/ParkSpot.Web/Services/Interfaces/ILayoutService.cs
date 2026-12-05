using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using ParkSpot.Web.Models;
using ParkSpot.Web.Entities.Requests;
using ParkSpot.Web.Entities.Responses;
namespace ParkSpot.Web.Services.Interfaces;

public interface ILayoutService
{
    Task<GetLayoutQueryResponse> GetAsync(Actor actor, GetLayoutQueryRequest request, CancellationToken cancellationToken);
    Task SaveAsync(Actor actor, SaveLayoutCommandRequest request, CancellationToken cancellationToken);
    Task AddSpotsAsync(int organizationId, int parkingLotId, int count, CancellationToken cancellationToken);
    Task<IReadOnlyList<SpotOccupancyResponse>> GetOccupancyAsync(Actor actor, GetSpotOccupancyQueryRequest request, CancellationToken cancellationToken);
}
