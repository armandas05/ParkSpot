using MediatR;
using ParkSpot.Web.Entities.Responses;
namespace ParkSpot.Web.Entities.Requests;

public class GetLayoutQueryRequest : IRequest<GetLayoutQueryResponse>
{
    public int ParkingLotId { get; set; }
}
