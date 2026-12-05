using System;
using System.Data;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using MySql.Data.MySqlClient;

namespace ParkSpot.Web.Database;

public class DatabaseInitializer : IDatabaseInitializer
{
    private readonly MySqlConnection _connection;

    public DatabaseInitializer(MySqlConnection connection)
    {
        _connection = connection;
    }

    public async Task InitializeAsync(CancellationToken cancellationToken = default)
    {
        if (_connection.State != ConnectionState.Open)
            await _connection.OpenAsync(cancellationToken);

        using var acquire = _connection.CreateCommand();
        acquire.CommandText = "SELECT GET_LOCK(CONCAT(DATABASE(), ':schema'), 30);";
        if (Convert.ToInt32(await acquire.ExecuteScalarAsync(cancellationToken)) != 1)
            throw new InvalidOperationException("Could not acquire the schema initialization lock.");

        try
        {
            using var stream = typeof(DatabaseInitializer).Assembly.GetManifestResourceStream("ParkSpot.Database.schema.sql")
                ?? throw new InvalidOperationException("Database schema resource is missing.");
            using var reader = new StreamReader(stream);
            using var command = _connection.CreateCommand();
            command.CommandText = await reader.ReadToEndAsync(cancellationToken);

            await command.ExecuteNonQueryAsync(cancellationToken);

            await EnsureColumnAsync("Organizations", "MaxReservationMinutes", "int NOT NULL DEFAULT 10080", cancellationToken);
            await EnsureColumnAsync("ParkingLots", "MaxReservationMinutes", "int NULL", cancellationToken);
            await EnsureColumnAsync("ParkingLots", "LayoutArrows", "json NULL", cancellationToken);
            await EnsureColumnAsync("ParkingLots", "LayoutVersion", "int NOT NULL DEFAULT 0", cancellationToken);
            await EnsureColumnAsync("ParkingSpots", "IsDeleted", "int NOT NULL DEFAULT 0", cancellationToken);
            await EnsureColumnAsync("ParkingSpots", "X", "double NULL", cancellationToken);
            await EnsureColumnAsync("ParkingSpots", "Y", "double NULL", cancellationToken);
            await EnsureColumnAsync("ParkingSpots", "Rotation", "int NOT NULL DEFAULT 0", cancellationToken);
            using var positions = _connection.CreateCommand();
            positions.CommandText = """
                UPDATE ParkingSpots s JOIN (
                    SELECT Id, ROW_NUMBER() OVER (PARTITION BY ParkingLotId ORDER BY Id) - 1 AS PositionIndex
                    FROM ParkingSpots WHERE IsDeleted = 0
                ) p ON p.Id = s.Id
                SET s.X = 30 + MOD(p.PositionIndex, 40) * 59, s.Y = 50 + FLOOR(p.PositionIndex / 40) * 96
                WHERE s.X IS NULL OR s.Y IS NULL;
                """;
            await positions.ExecuteNonQueryAsync(cancellationToken);
        }
        finally
        {
            using var release = _connection.CreateCommand();
            release.CommandText = "SELECT RELEASE_LOCK(CONCAT(DATABASE(), ':schema'));";
            await release.ExecuteScalarAsync(CancellationToken.None);
        }
    }

    private async Task EnsureColumnAsync(string table, string column, string definition, CancellationToken cancellationToken)
    {
        using var check = _connection.CreateCommand();
        check.CommandText = "SELECT COUNT(*) FROM information_schema.COLUMNS WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = @Table AND COLUMN_NAME = @Column;";
        check.Parameters.AddWithValue("@Table", table);
        check.Parameters.AddWithValue("@Column", column);
        if (Convert.ToInt32(await check.ExecuteScalarAsync(cancellationToken)) > 0)
            return;

        using var update = _connection.CreateCommand();
        update.CommandText = $"ALTER TABLE {table} ADD COLUMN {column} {definition};";
        await update.ExecuteNonQueryAsync(cancellationToken);
    }
}
