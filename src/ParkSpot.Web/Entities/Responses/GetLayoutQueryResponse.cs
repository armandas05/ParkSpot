using System.Collections.Generic;
using ParkSpot.Web.Models;
namespace ParkSpot.Web.Entities.Responses;

public class GetLayoutQueryResponse
{
    public IReadOnlyList<LayoutArrow> Arrows { get; set; } = new List<LayoutArrow>();
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public int Version { get; set; }
    public int Width { get; set; } = 2400;
    public int Height { get; set; } = 1600;
    public int SpotWidth { get; set; } = 48;
    public int SpotHeight { get; set; } = 80;
    public int EffectiveMaxReservationMinutes { get; set; }
    public int? MaxReservationMinutes { get; set; }
    public IReadOnlyList<LayoutSpot> Spots { get; set; } = new List<LayoutSpot>();
}
