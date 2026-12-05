namespace ParkSpot.Web.Entities.Requests;

public class LayoutSpotRequest
{
    public int? Id { get; set; }
    public double X { get; set; }
    public double Y { get; set; }
    public int Rotation { get; set; }
    public bool IsReservable { get; set; } = true;
}
