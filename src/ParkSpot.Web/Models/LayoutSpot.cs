namespace ParkSpot.Web.Models;

public class LayoutSpot
{
    public int Id { get; set; }
    public bool IsDeleted { get; set; }
    public string Number { get; set; } = "";
    public double X { get; set; }
    public double Y { get; set; }
    public int Rotation { get; set; }
    public bool IsReservable { get; set; }
    public bool IsAvailable { get; set; }
}
