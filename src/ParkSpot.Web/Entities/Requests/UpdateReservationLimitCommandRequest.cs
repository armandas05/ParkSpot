using MediatR;

namespace ParkSpot.Web.Entities.Requests;

public class UpdateReservationLimitCommandRequest : IRequest
{
    public int? ParkingLotId { get; set; }
    public required ReservationLimitRequest Data { get; set; }
}
