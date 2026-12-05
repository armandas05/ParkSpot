using ParkSpot.Web.Entities.Responses;
using ParkSpot.Web.Entities.Requests;
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using ParkSpot.Web.Database;
using ParkSpot.Web.Entities.Data;
using ParkSpot.Web.Models;
using ParkSpot.Web.Repositories.Interfaces;

namespace ParkSpot.Web.Repositories;

public class ParkingRepository : IParkingRepository
{
    private readonly IDbRepository _repository;

    public ParkingRepository(IDbRepository repository)
    {
        _repository = repository;
    }

    public Task<IReadOnlyList<ParkingLotRow>> GetLotsAsync(Actor actor, CancellationToken cancellationToken)
    {
        var sql = new RawSqlCommand("""
            SELECT l.Id, l.Name, l.Address, l.OrganizationId, l.MaxReservationMinutes,
                   COALESCE(l.MaxReservationMinutes, o.MaxReservationMinutes) AS EffectiveMaxReservationMinutes,
                   (SELECT COUNT(*) FROM ParkingSpots s WHERE s.ParkingLotId = l.Id AND s.IsDeleted = 0) AS TotalSpots,
                   (SELECT COUNT(*) FROM ParkingSpots s WHERE s.ParkingLotId = l.Id AND s.IsDeleted = 0 AND s.IsReservable = 1
                    AND NOT EXISTS (SELECT 1 FROM Reservations r WHERE r.ParkingSpotId = s.Id AND r.Status = 'Created'
                        AND r.StartTime <= UTC_TIMESTAMP(6) AND r.EndTime > UTC_TIMESTAMP(6)
                        AND NOT EXISTS(SELECT 1 FROM Reservations c WHERE c.ReservationId = r.ReservationId AND c.Status = 'Cancelled'))) AS AvailableSpots
            FROM ParkingLots l JOIN Organizations o ON o.Id = l.OrganizationId
            WHERE @IsManager = 0 OR l.OrganizationId = @OrganizationId
            ORDER BY l.Name, l.Id;
            """);

        sql.AddParameter("@IsManager", actor.IsManager);
        sql.AddParameter("@OrganizationId", actor.OrganizationId);

        return _repository.RawSqlFetchListAsync<ParkingLotRow>(sql, cancellationToken);
    }

    public Task<bool> ParkingLotExistsAsync(int parkingLotId, int? organizationId, CancellationToken cancellationToken)
    {
        var sql = new RawSqlCommand("""
            SELECT EXISTS(SELECT 1 FROM ParkingLots
                WHERE Id = @ParkingLotId AND (@OrganizationId IS NULL OR OrganizationId = @OrganizationId));
            """);

        sql.AddParameter("@ParkingLotId", parkingLotId);
        sql.AddParameter("@OrganizationId", organizationId);

        return _repository.RawSqlExecuteScalarAsync<bool>(sql, cancellationToken);
    }

    public async Task<PageResult<ParkingSpotRow>> GetSpotsAsync(ParkingSpotFilter filter, CancellationToken cancellationToken)
    {
        const string availabilitySql = """
            SELECT s.Id, s.Number, s.IsReservable,
                   (s.IsReservable = 1 AND NOT EXISTS(
                       SELECT 1 FROM Reservations r
                       WHERE r.ParkingSpotId = s.Id AND r.Status = 'Created'
                         AND ((@Start = @End AND r.StartTime <= @Start)
                           OR (@Start <> @End AND r.StartTime < @End))
                         AND @Start < r.EndTime
                         AND NOT EXISTS(SELECT 1 FROM Reservations c
                             WHERE c.ReservationId = r.ReservationId AND c.Status = 'Cancelled')
                   )) AS IsAvailable
            FROM ParkingSpots s
            WHERE s.ParkingLotId = @ParkingLotId AND s.IsDeleted = 0
              AND (@Search = '' OR LOCATE(@Search, s.Number) > 0)
            """;

        var filteredSql = " FROM (" + availabilitySql + ") available WHERE @OnlyAvailable = 0 OR IsAvailable = 1";
        var countCommand = GenerateSpotsCommand("SELECT COUNT(*)" + filteredSql, filter);
        var listCommand = GenerateSpotsCommand("SELECT Id, Number, IsReservable, IsAvailable" + filteredSql + " ORDER BY Number, Id LIMIT 30 OFFSET @Offset;", filter);
        var total = await _repository.RawSqlExecuteScalarAsync<int>(countCommand, cancellationToken);
        var items = await _repository.RawSqlFetchListAsync<ParkingSpotRow>(listCommand, cancellationToken);

        return new PageResult<ParkingSpotRow>
        {
            Items = items,
            Total = total,
            Page = filter.Page
        };
    }

    private static RawSqlCommand GenerateSpotsCommand(string statement, ParkingSpotFilter filter)
    {
        var sql = new RawSqlCommand(statement);

        sql.AddParameter("@ParkingLotId", filter.ParkingLotId);
        sql.AddParameter("@Start", filter.Start);
        sql.AddParameter("@End", filter.End);
        sql.AddParameter("@Search", filter.Search);
        sql.AddParameter("@OnlyAvailable", filter.OnlyAvailable);
        sql.AddParameter("@Offset", (filter.Page - 1) * 30);

        return sql;
    }

    public async Task AddLotAsync(ParkingLot parkingLot, CancellationToken cancellationToken)
    {
        var sql = new RawSqlCommand("""
            INSERT INTO ParkingLots (OrganizationId, Name, Address, CreatedAt)
            VALUES (@OrganizationId, @Name, @Address, @CreatedAt);
            SELECT LAST_INSERT_ID();
            """);

        sql.AddParameter("@OrganizationId", parkingLot.OrganizationId);
        sql.AddParameter("@Name", parkingLot.Name);
        sql.AddParameter("@Address", parkingLot.Address);
        sql.AddParameter("@CreatedAt", parkingLot.CreatedAt);

        parkingLot.Id = await _repository.RawSqlFetchRequiredSingleAsync<int>(sql, cancellationToken);
    }

    public Task<ParkingSpot?> FindSpotForOrganizationAsync(int parkingSpotId, int organizationId, CancellationToken cancellationToken)
    {
        var sql = new RawSqlCommand("""
            SELECT Id, OrganizationId, ParkingLotId, Number, IsReservable FROM ParkingSpots
            WHERE Id = @ParkingSpotId AND OrganizationId = @OrganizationId AND IsDeleted = 0;
            """);

        sql.AddParameter("@ParkingSpotId", parkingSpotId);
        sql.AddParameter("@OrganizationId", organizationId);

        return _repository.RawSqlFetchSingleAsync<ParkingSpot>(sql, cancellationToken);
    }

    public async Task UpdateAvailabilityAsync(ParkingSpot parkingSpot, CancellationToken cancellationToken)
    {
        await using var transaction = await _repository.BeginTransactionAsync(cancellationToken);

        var lockLot = new RawSqlCommand("SELECT Id FROM ParkingLots WHERE Id = @Id AND OrganizationId = @OrganizationId FOR UPDATE;");

        lockLot.AddParameter("@Id", parkingSpot.ParkingLotId);
        lockLot.AddParameter("@OrganizationId", parkingSpot.OrganizationId);

        await _repository.RawSqlFetchRequiredSingleAsync<int>(lockLot, cancellationToken, transaction);

        var sql = new RawSqlCommand("UPDATE ParkingSpots SET IsReservable = @IsReservable WHERE Id = @Id AND OrganizationId = @OrganizationId AND IsDeleted = 0;");

        sql.AddParameter("@Id", parkingSpot.Id);
        sql.AddParameter("@OrganizationId", parkingSpot.OrganizationId);
        sql.AddParameter("@IsReservable", parkingSpot.IsReservable);

        await _repository.RawSqlExecuteAsync(sql, cancellationToken, transaction);

        var version = new RawSqlCommand("UPDATE ParkingLots SET LayoutVersion = LayoutVersion + 1 WHERE Id = @Id;");
        version.AddParameter("@Id", parkingSpot.ParkingLotId);

        await _repository.RawSqlExecuteAsync(version, cancellationToken, transaction);
        await transaction.CommitAsync(cancellationToken);
    }

    public async Task<GetReservationSettingsQueryResponse?> GetReservationSettingsAsync(int organizationId, CancellationToken cancellationToken)
    {
        var sql = new RawSqlCommand("SELECT MaxReservationMinutes FROM Organizations WHERE Id = @OrganizationId;");
        sql.AddParameter("@OrganizationId", organizationId);
        return await _repository.RawSqlFetchSingleAsync<GetReservationSettingsQueryResponse>(sql, cancellationToken);
    }

    public async Task<bool> UpdateReservationLimitAsync(int organizationId, UpdateReservationLimitCommandRequest request, CancellationToken cancellationToken)
    {
        var sql = request.ParkingLotId.HasValue
            ? new RawSqlCommand("UPDATE ParkingLots SET MaxReservationMinutes = @Minutes WHERE Id = @ParkingLotId AND OrganizationId = @OrganizationId;")
            : new RawSqlCommand("UPDATE Organizations SET MaxReservationMinutes = @Minutes WHERE Id = @OrganizationId;");

        sql.AddParameter("@Minutes", request.Data.MaxReservationMinutes);
        sql.AddParameter("@OrganizationId", organizationId);
        sql.AddParameter("@ParkingLotId", request.ParkingLotId);

        return await _repository.RawSqlExecuteAsync(sql, cancellationToken) > 0;
    }
}
