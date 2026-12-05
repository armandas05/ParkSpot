namespace ParkSpot.Web.Models;

public class ParkingLotRow
{
    public int Id { get; set; }
    public int TotalSpots { get; set; }
    public int AvailableSpots { get; set; }
    public required string Name { get; set; }
    public required string Address { get; set; }
    public int OrganizationId { get; set; }
    public int? MaxReservationMinutes { get; set; }
    public int EffectiveMaxReservationMinutes { get; set; }
}
