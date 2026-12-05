using System.Collections.Generic;
using ParkSpot.Web.Models;
namespace ParkSpot.Web.Entities.Requests;

public class SaveLayoutRequest
{
    public List<LayoutArrow> Arrows { get; set; } = new List<LayoutArrow>();
    public int Version { get; set; }
    public required List<LayoutSpotRequest> Spots { get; set; }
}
