using ParkSpot.Web.Exceptions;
using ParkSpot.Web.Services.Interfaces;
using System;
namespace ParkSpot.Web.Services;

public class ReservationRules : IReservationRules
{
    public void ValidatePeriod(DateTime start, DateTime end, DateTime now)
    {
        if (end <= start)
            throw new DomainException("Rezervacijos pabaiga turi būti vėlesnė už pradžią.");

        if (start < now)
            throw new DomainException("Rezervuoti praeityje negalima.");
    }

    public void ValidateMaximumDuration(DateTime start, DateTime end, int maxReservationMinutes)
    {
        if (end - start > TimeSpan.FromMinutes(maxReservationMinutes))
            throw new DomainException($"Šioje aikštelėje maksimali rezervacijos trukmė yra {maxReservationMinutes} min.", 409);
    }
}
