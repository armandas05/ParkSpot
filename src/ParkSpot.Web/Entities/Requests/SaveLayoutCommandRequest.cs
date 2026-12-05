using MediatR;
namespace ParkSpot.Web.Entities.Requests;

public class SaveLayoutCommandRequest : IRequest
{
    public int ParkingLotId { get; set; }
    public required SaveLayoutRequest Data { get; set; }
}
