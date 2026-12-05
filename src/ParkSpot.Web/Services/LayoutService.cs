using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using System.Linq;
using ParkSpot.Web.Models;
using ParkSpot.Web.Entities.Requests;
using ParkSpot.Web.Entities.Responses;
using ParkSpot.Web.Exceptions;
using ParkSpot.Web.Repositories.Interfaces;
using ParkSpot.Web.Services.Interfaces;
namespace ParkSpot.Web.Services;

public class LayoutService : ILayoutService
{
    private readonly ILayoutRepository _layoutRepository;
    private readonly ILayoutRules _layoutRules;
    public LayoutService(ILayoutRepository layoutRepository, ILayoutRules layoutRules)
    {
        _layoutRepository = layoutRepository;
        _layoutRules = layoutRules;
    }
    public async Task<GetLayoutQueryResponse> GetAsync(Actor actor, GetLayoutQueryRequest request, CancellationToken cancellationToken)
    {
        return await _layoutRepository.GetAsync(actor, request.ParkingLotId, cancellationToken);
    }
    public async Task SaveAsync(Actor actor, SaveLayoutCommandRequest request, CancellationToken cancellationToken)
    {
        if (!actor.IsManager) throw new DomainException("Veiksmas skirtas administratoriui.", 403);
        _layoutRules.Validate(request.Data);

        await _layoutRepository.SaveAsync(actor.OrganizationId!.Value, request, cancellationToken);
    }
    public async Task AddSpotsAsync(int organizationId, int parkingLotId, int count, CancellationToken cancellationToken)
    {
        var actor = new Actor { OrganizationId = organizationId };
        var layout = await _layoutRepository.GetAsync(actor, parkingLotId, cancellationToken);
        var spots = layout.Spots.Select(s => new LayoutSpotRequest { Id = s.Id, X = s.X, Y = s.Y, Rotation = s.Rotation, IsReservable = s.IsReservable }).ToList();

        for (var i = 0; i < count; i++)
            spots.Add(_layoutRules.FindFreePosition(spots));

        await SaveAsync(actor,
            new SaveLayoutCommandRequest
            {
                ParkingLotId = parkingLotId,
                Data = new SaveLayoutRequest
                {
                    Version = layout.Version,
                    Spots = spots,
                    Arrows = layout.Arrows.ToList()
                }
            }, cancellationToken);
    }
    public async Task<IReadOnlyList<SpotOccupancyResponse>> GetOccupancyAsync(Actor actor, GetSpotOccupancyQueryRequest request, CancellationToken cancellationToken)
    {
        if (request.End <= request.Start || request.End - request.Start > TimeSpan.FromDays(7))
            throw new DomainException("Pasirinkite ne ilgesnį nei 7 dienų kalendoriaus laikotarpį.");

        return await _layoutRepository.GetOccupancyAsync(actor, request, cancellationToken);
    }
}
