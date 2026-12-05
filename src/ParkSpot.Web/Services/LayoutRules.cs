using System;
using System.Linq;
using System.Collections.Generic;
using ParkSpot.Web.Entities.Requests;
using ParkSpot.Web.Exceptions;
using ParkSpot.Web.Services.Interfaces;
namespace ParkSpot.Web.Services;

public class LayoutRules : ILayoutRules
{
    public void Validate(SaveLayoutRequest request)
    {
        if (request.Arrows is null || request.Arrows.Count > 100)
            throw new DomainException("Plane gali būti iki 100 rodyklių.");

        foreach (var arrow in request.Arrows)
        {
            if (arrow is null || (arrow.Kind != "Entry" && arrow.Kind != "Exit") || !double.IsFinite(arrow.X) || !double.IsFinite(arrow.Y) || !double.IsFinite(arrow.Rotation) || arrow.Rotation < 0 || arrow.Rotation >= 360)
                throw new DomainException("Netinkama rodyklės rūšis, padėtis arba kampas.");

            var angle = arrow.Rotation * Math.PI / 180;
            var hx = Math.Abs(Math.Cos(angle)) * 24 + Math.Abs(Math.Sin(angle)) * 40;
            var hy = Math.Abs(Math.Sin(angle)) * 24 + Math.Abs(Math.Cos(angle)) * 40;

            if (arrow.X < hx || arrow.X > 2400 - hx || arrow.Y < hy || arrow.Y > 1600 - hy)
                throw new DomainException("Visa rodyklė turi tilpti plano ribose.");
        }

        if (request.Version < 0 || request.Spots is null || request.Spots.Count > 640)
            throw new DomainException("Plane gali būti iki 640 vietų.");

        if (request.Spots.Any(s => s is null || s.Id <= 0 || !double.IsFinite(s.X) || !double.IsFinite(s.Y) || s.Rotation < 0 || s.Rotation >= 360 || s.Rotation % 15 != 0))
            throw new DomainException("Netinkamos vietos koordinatės arba kampas. Naudokite 15° žingsnius.");

        if (request.Spots.Where(s => s.Id.HasValue).Select(s => s.Id).Distinct().Count() != request.Spots.Count(s => s.Id.HasValue))
            throw new DomainException("Vieta plane negali kartotis.");

        foreach (var spot in request.Spots)
        {
            var radians = spot.Rotation * Math.PI / 180;
            var halfWidth = Math.Abs(Math.Cos(radians)) * 24 + Math.Abs(Math.Sin(radians)) * 40;
            var halfHeight = Math.Abs(Math.Sin(radians)) * 24 + Math.Abs(Math.Cos(radians)) * 40;

            if (spot.X - halfWidth < 0 || spot.X + halfWidth > 2400 || spot.Y - halfHeight < 0 || spot.Y + halfHeight > 1600)
                throw new DomainException("Visa vieta turi tilpti plano ribose.");
        }
        for (var i = 0; i < request.Spots.Count; i++)
            for (var j = i + 1; j < request.Spots.Count; j++)
                if (Overlaps(request.Spots[i], request.Spots[j]))
                    throw new DomainException("Parkavimo vietos negali persidengti.");
    }

    public LayoutSpotRequest FindFreePosition(IReadOnlyList<LayoutSpotRequest> spots)
    {
        for (var row = 0; row < 16; row++)
            for (var col = 0; col < 40; col++)
            {
                var candidate = new LayoutSpotRequest { X = 30 + col * 59, Y = 50 + row * 96 };
                if (spots.All(s => !Overlaps(candidate, s))) return candidate;
            }

        throw new DomainException("Plane nebeliko laisvos vietos. Perstumdykite esamas vietas.", 409);
    }

    private static bool Overlaps(LayoutSpotRequest a, LayoutSpotRequest b)
    {
        var ar = a.Rotation * Math.PI / 180;
        var br = b.Rotation * Math.PI / 180;

        foreach (var axis in new[] { ar, ar + Math.PI / 2, br, br + Math.PI / 2 })
        {
            var distance = Math.Abs((a.X - b.X) * Math.Cos(axis) + (a.Y - b.Y) * Math.Sin(axis));
            var radiusA = 24 * Math.Abs(Math.Cos(ar - axis)) + 40 * Math.Abs(Math.Sin(ar - axis));
            var radiusB = 24 * Math.Abs(Math.Cos(br - axis)) + 40 * Math.Abs(Math.Sin(br - axis));

            if (distance >= radiusA + radiusB - 0.001)
                return false;
        }
        return true;
    }
}
