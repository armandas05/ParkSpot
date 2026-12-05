using System;
using System.Text.Json;
using System.Linq;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using ParkSpot.Web.Database;
using ParkSpot.Web.Entities.Requests;
using ParkSpot.Web.Entities.Responses;
using ParkSpot.Web.Exceptions;
using ParkSpot.Web.Models;
using ParkSpot.Web.Repositories.Interfaces;

namespace ParkSpot.Web.Repositories;

public class LayoutRepository : ILayoutRepository
{
    private readonly IDbRepository _repository;
    private readonly TimeProvider _timeProvider;

    public LayoutRepository(IDbRepository repository, TimeProvider timeProvider)
    {
        _repository = repository;
        _timeProvider = timeProvider;
    }

    public async Task<GetLayoutQueryResponse> GetAsync(Actor actor, int parkingLotId, CancellationToken cancellationToken)
    {
        await using var transaction = await _repository.BeginTransactionAsync(cancellationToken);

        var lotCommand = new RawSqlCommand("""
            SELECT l.Id, l.Name, l.LayoutVersion AS Version, l.MaxReservationMinutes,
                   COALESCE(l.MaxReservationMinutes, o.MaxReservationMinutes) AS EffectiveMaxReservationMinutes
            FROM ParkingLots l JOIN Organizations o ON o.Id = l.OrganizationId
            WHERE l.Id = @LotId AND (@OrganizationId IS NULL OR l.OrganizationId = @OrganizationId)
            FOR SHARE;
            """);

        lotCommand.AddParameter("@LotId", parkingLotId);
        lotCommand.AddParameter("@OrganizationId", actor.OrganizationId);

        var layout = await _repository.RawSqlFetchSingleAsync<GetLayoutQueryResponse>(lotCommand, cancellationToken, transaction)
            ?? throw new DomainException("Aikštelė nerasta.", 404);

        var spotsCommand = new RawSqlCommand("""
            SELECT s.Id, s.Number, s.X, s.Y, s.Rotation, s.IsReservable,
                (s.IsReservable = 1 AND NOT EXISTS (
                    SELECT 1 FROM Reservations r WHERE r.ParkingSpotId = s.Id AND r.Status = 'Created'
                    AND r.StartTime <= @Now AND r.EndTime > @Now
                    AND NOT EXISTS (SELECT 1 FROM Reservations c WHERE c.ReservationId = r.ReservationId AND c.Status = 'Cancelled')
                )) AS IsAvailable
            FROM ParkingSpots s WHERE s.ParkingLotId = @LotId AND s.IsDeleted = 0 ORDER BY s.Id;
            """);

        spotsCommand.AddParameter("@LotId", parkingLotId);
        spotsCommand.AddParameter("@Now", _timeProvider.GetUtcNow().UtcDateTime);

        layout.Spots = await _repository.RawSqlFetchListAsync<LayoutSpot>(spotsCommand, cancellationToken, transaction);

        var arrowsCommand = new RawSqlCommand("SELECT LayoutArrows FROM ParkingLots WHERE Id = @LotId;");

        arrowsCommand.AddParameter("@LotId", parkingLotId);

        var arrowsJson = await _repository.RawSqlFetchSingleAsync<string>(arrowsCommand, cancellationToken, transaction);

        layout.Arrows = arrowsJson is null ? new List<LayoutArrow>() : JsonSerializer.Deserialize<List<LayoutArrow>>(arrowsJson) ?? new List<LayoutArrow>();
        
        for (var index = 0; index < layout.Spots.Count; index++)
        {
            var spot = layout.Spots[index];
            if (spot.X == 0 && spot.Y == 0)
            {
                spot.X = 30 + index % 40 * 59;
                spot.Y = 50 + index / 40 * 96;
            }
        }
        await transaction.CommitAsync(cancellationToken);

        return layout;
    }

    public async Task SaveAsync(int organizationId, SaveLayoutCommandRequest request, CancellationToken cancellationToken)
    {
        await using var transaction = await _repository.BeginTransactionAsync(cancellationToken);
        var lockLot = new RawSqlCommand("SELECT LayoutVersion FROM ParkingLots WHERE Id = @LotId AND OrganizationId = @OrganizationId FOR UPDATE;");


        lockLot.AddParameter("@LotId", request.ParkingLotId);
        lockLot.AddParameter("@OrganizationId", organizationId);

        var version = await _repository.RawSqlFetchSingleAsync<int?>(lockLot, cancellationToken, transaction)
            ?? throw new DomainException("Aikštelė nerasta.", 404);

        if (version != request.Data.Version)
            throw new DomainException("Planas jau pakeistas kitame lange. Atmeskite pakeitimus ir atnaujinkite planą.", 409);

        
        var lockSpots = new RawSqlCommand("SELECT Id, Number, IsDeleted FROM ParkingSpots WHERE ParkingLotId = @LotId ORDER BY Id FOR UPDATE;");

        lockSpots.AddParameter("@LotId", request.ParkingLotId);

        var existing = await _repository.RawSqlFetchListAsync<LayoutSpot>(lockSpots, cancellationToken, transaction);

        var activeIds = existing.Where(s => !s.IsDeleted).Select(s => s.Id).ToHashSet();

        if (request.Data.Spots.Any(s => s.Id.HasValue && !activeIds.Contains(s.Id.Value)))
            throw new DomainException("Plane yra šiai aikštelei nepriklausanti arba pašalinta vieta.", 400);

        var keptIds = request.Data.Spots.Where(s => s.Id.HasValue).Select(s => s.Id!.Value).ToHashSet();

        var removedIds = activeIds.Except(keptIds).ToArray();
        if (removedIds.Length > 0)
        {
            var booked = new RawSqlCommand("""
                SELECT EXISTS(SELECT 1 FROM Reservations r
                    WHERE r.ParkingSpotId IN @Ids AND r.Status = 'Created' AND r.EndTime > @Now
                    AND NOT EXISTS(SELECT 1 FROM Reservations c WHERE c.ReservationId = r.ReservationId AND c.Status = 'Cancelled'));
                """);

            booked.AddParameter("@Ids", removedIds);
            booked.AddParameter("@Now", _timeProvider.GetUtcNow().UtcDateTime);

            if (await _repository.RawSqlExecuteScalarAsync<bool>(booked, cancellationToken, transaction))
                throw new DomainException("Negalima pašalinti vietos su aktyviomis arba būsimomis rezervacijomis.", 409);

            var remove = new RawSqlCommand("UPDATE ParkingSpots SET IsDeleted = 1, IsReservable = 0 WHERE Id IN @Ids;");
            remove.AddParameter("@Ids", removedIds);

            await _repository.RawSqlExecuteAsync(remove, cancellationToken, transaction);
        }

        var lastNumber = existing.Select(s => int.TryParse(s.Number.AsSpan(2), out var number) ? number : 0).DefaultIfEmpty().Max();

        foreach (var spot in request.Data.Spots)
        {
            var sql = spot.Id.HasValue
                ? new RawSqlCommand("UPDATE ParkingSpots SET X = @X, Y = @Y, Rotation = @Rotation, IsReservable = @IsReservable WHERE Id = @Id AND ParkingLotId = @LotId AND OrganizationId = @OrganizationId AND IsDeleted = 0;")
                : new RawSqlCommand("INSERT INTO ParkingSpots (ParkingLotId, OrganizationId, Number, X, Y, Rotation, IsReservable) VALUES (@LotId, @OrganizationId, @Number, @X, @Y, @Rotation, @IsReservable);");

            sql.AddParameter("@Id", spot.Id);
            sql.AddParameter("@LotId", request.ParkingLotId);
            sql.AddParameter("@OrganizationId", organizationId);
            sql.AddParameter("@Number", spot.Id.HasValue ? "" : $"A0{++lastNumber:D2}");
            sql.AddParameter("@X", spot.X);
            sql.AddParameter("@Y", spot.Y);
            sql.AddParameter("@Rotation", spot.Rotation);
            sql.AddParameter("@IsReservable", spot.IsReservable);

            await _repository.RawSqlExecuteAsync(sql, cancellationToken, transaction);
        }

        var updateVersion = new RawSqlCommand("UPDATE ParkingLots SET LayoutVersion = LayoutVersion + 1, LayoutArrows = @Arrows WHERE Id = @Id;");

        updateVersion.AddParameter("@Arrows", JsonSerializer.Serialize(request.Data.Arrows));
        updateVersion.AddParameter("@Id", request.ParkingLotId);

        await _repository.RawSqlExecuteAsync(updateVersion, cancellationToken, transaction);
        await transaction.CommitAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<SpotOccupancyResponse>> GetOccupancyAsync(Actor actor, GetSpotOccupancyQueryRequest request, CancellationToken cancellationToken)
    {
        var spot = new RawSqlCommand("SELECT Id FROM ParkingSpots WHERE Id = @SpotId AND ParkingLotId = @LotId AND IsDeleted = 0 AND (@OrganizationId IS NULL OR OrganizationId = @OrganizationId);");

        spot.AddParameter("@SpotId", request.ParkingSpotId);
        spot.AddParameter("@LotId", request.ParkingLotId);
        spot.AddParameter("@OrganizationId", actor.OrganizationId);

        if (await _repository.RawSqlFetchSingleAsync<int?>(spot, cancellationToken) is null)
            throw new DomainException("Vieta nerasta.", 404);

        var sql = new RawSqlCommand("""
            SELECT GREATEST(r.StartTime, @Start) AS StartTime, LEAST(r.EndTime, @End) AS EndTime
            FROM Reservations r WHERE r.ParkingSpotId = @SpotId AND r.Status = 'Created'
            AND r.StartTime < @End AND r.EndTime > @Start
            AND NOT EXISTS(SELECT 1 FROM Reservations c WHERE c.ReservationId = r.ReservationId AND c.Status = 'Cancelled')
            ORDER BY r.StartTime;
            """);

        sql.AddParameter("@SpotId", request.ParkingSpotId);
        sql.AddParameter("@Start", request.Start.UtcDateTime);
        sql.AddParameter("@End", request.End.UtcDateTime);

        return await _repository.RawSqlFetchListAsync<SpotOccupancyResponse>(sql, cancellationToken);
    }
}
