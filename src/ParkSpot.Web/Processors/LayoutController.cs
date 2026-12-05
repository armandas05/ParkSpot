using System;
using System.Threading;
using System.Threading.Tasks;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ParkSpot.Web.Entities.Requests;
namespace ParkSpot.Web.Processors;

[ApiController]
[Authorize]
[Route("api/lots/{parkingLotId:int}")]
public class LayoutController : ControllerBase
{
    private readonly IMediator _mediator;
    public LayoutController(IMediator mediator)
    {
        _mediator = mediator;
    }
    [HttpGet("layout")]
    public async Task<IActionResult> GetLayout(int parkingLotId, CancellationToken cancellationToken)
    {
        return Ok(await _mediator.Send(new GetLayoutQueryRequest { ParkingLotId = parkingLotId }, cancellationToken));
    }
    [HttpPut("layout")]
    [Authorize(Policy = "Manager")]
    public async Task<IActionResult> SaveLayout(int parkingLotId, SaveLayoutRequest request, CancellationToken cancellationToken)
    {
        await _mediator.Send(new SaveLayoutCommandRequest { ParkingLotId = parkingLotId, Data = request }, cancellationToken);
        return NoContent();
    }
    [HttpGet("spots/{parkingSpotId:int}/occupancy")]
    public async Task<IActionResult> GetOccupancy(int parkingLotId, int parkingSpotId, DateTimeOffset start, DateTimeOffset end, CancellationToken cancellationToken)
    {
        return Ok(await _mediator.Send(new GetSpotOccupancyQueryRequest { ParkingLotId = parkingLotId, ParkingSpotId = parkingSpotId, Start = start, End = end }, cancellationToken));
    }
}
