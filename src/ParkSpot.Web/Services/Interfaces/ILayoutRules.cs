using System.Collections.Generic;
using ParkSpot.Web.Entities.Requests;
namespace ParkSpot.Web.Services.Interfaces;

public interface ILayoutRules
{
    void Validate(SaveLayoutRequest request);
    LayoutSpotRequest FindFreePosition(IReadOnlyList<LayoutSpotRequest> spots);
}
