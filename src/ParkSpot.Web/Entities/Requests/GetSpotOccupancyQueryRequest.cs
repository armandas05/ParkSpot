using System;
using System.Collections.Generic;
using MediatR;
using ParkSpot.Web.Entities.Responses;
namespace ParkSpot.Web.Entities.Requests;

public class GetSpotOccupancyQueryRequest : IRequest<IReadOnlyList<SpotOccupancyResponse>>
{
    public int ParkingLotId { get; set; }
    public int ParkingSpotId { get; set; }
    public DateTimeOffset Start { get; set; }
    public DateTimeOffset End { get; set; }
}
