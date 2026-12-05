using Dapper;
using ParkSpot.Web.Repositories.Interfaces;
using System.Threading;
using ParkSpot.Web.Database;
using MySql.Data.MySqlClient;
using ParkSpot.Tests.Support;
using System;
using System.Threading.Tasks;
using Xunit;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;

namespace ParkSpot.Tests;

public class ApiTests : IClassFixture<MySqlWebFactory>
{
    private readonly MySqlWebFactory _mySqlWebFactory;

    public ApiTests(MySqlWebFactory mySqlWebFactory)
    {
        _mySqlWebFactory = mySqlWebFactory;
    }

    private static object Request(int spot, int day)
    {
        return new
        {
            parkingSpotId = spot,
            start = DateTimeOffset.UtcNow.Date.AddDays(day).AddHours(12).ToString("O") + "Z",
            end = DateTimeOffset.UtcNow.Date.AddDays(day).AddHours(14).ToString("O") + "Z"
        };
    }

    [MySqlFact]
    public async Task Organization_isolation_blocks_read_cancel_and_spot_changes()
    {
        using var registrationClient = _mySqlWebFactory.CreateClient();
        var registration = new
        {
            organizationName = "Nauja organizacija",
            firstName = "Naujas",
            lastName = "Administratorius",
            email = "manager3@parkspot.test",
            password = "ParkSpot-Test-2026!"
        };

        Assert.Equal(HttpStatusCode.Created, (await registrationClient.PostAsJsonAsync("/api/auth/register/manager", registration)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await registrationClient.PostAsJsonAsync("/api/auth/register/manager", registration)).StatusCode);

        using var owner = await _mySqlWebFactory.Login("manager", 3);
        var identity = await owner.GetFromJsonAsync<JsonElement>("/api/auth/me");

        Assert.Equal("Manager", identity.GetProperty("role").GetString());
        Assert.NotEqual(1, identity.GetProperty("organizationId").GetInt32());
        Assert.Empty((await owner.GetFromJsonAsync<JsonElement>("/api/lots")).EnumerateArray());

        var lotCreation = await owner.PostAsJsonAsync("/api/manager/lots", new
        {
            name = "Nauja aikštelė",
            address = "Vilnius"
        });

        Assert.Equal(HttpStatusCode.OK, lotCreation.StatusCode);

        var lotId = (await lotCreation.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32();

        Assert.Equal(HttpStatusCode.NoContent, (await owner.PostAsJsonAsync($"/api/manager/lots/{lotId}/spots", new
        {
            count = 2
        })).StatusCode);

        var spots = await owner.GetFromJsonAsync<JsonElement>($"/api/lots/{lotId}/spots");
        var spotId = spots.GetProperty("items")[0].GetProperty("id").GetInt32();
        var secondSpotId = spots.GetProperty("items")[1].GetProperty("id").GetInt32();

        using var driver = await _mySqlWebFactory.Login("driver", 1);
        var creation = await driver.PostAsJsonAsync("/api/reservations", Request(spotId, 10));

        Assert.Equal(HttpStatusCode.Created, creation.StatusCode);

        var id = (await creation.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("reservationId").GetString();
        using var manager = await _mySqlWebFactory.Login("manager", 1);

        Assert.Equal(HttpStatusCode.NotFound, (await manager.GetAsync($"/api/reservations/{id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await manager.PostAsync($"/api/reservations/{id}/cancel", null)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await manager.PatchAsJsonAsync($"/api/manager/spots/{spotId}", new
        {
            isReservable = false
        })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await manager.PostAsJsonAsync($"/api/manager/lots/{lotId}/spots", new
        {
            count = 2
        })).StatusCode);

        var lots = await manager.GetFromJsonAsync<JsonElement>("/api/lots");

        Assert.NotEmpty(lots.EnumerateArray());

        Assert.All(lots.EnumerateArray(), lot => Assert.Equal(1, lot.GetProperty("organizationId").GetInt32()));

        var visible = await owner.GetFromJsonAsync<JsonElement>($"/api/reservations/{id}");

        Assert.False(visible.GetProperty("cancelled").GetBoolean());

        using var secondDriver = await _mySqlWebFactory.Login("driver", 2);
        var start = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var firstAttempt = Task.Run(async () =>
        {
            await start.Task;
            return await driver.PostAsJsonAsync("/api/reservations", Request(spotId, 12));
        });
        var secondAttempt = Task.Run(async () =>
        {
            await start.Task;
            return await secondDriver.PostAsJsonAsync("/api/reservations", Request(spotId, 12));
        });

        start.SetResult(true);
        var attempts = await Task.WhenAll(firstAttempt, secondAttempt);

        Assert.Single(attempts, response => response.StatusCode == HttpStatusCode.Created);
        Assert.Single(attempts, response => response.StatusCode == HttpStatusCode.Conflict);

        Assert.Equal(HttpStatusCode.NoContent, (await owner.PostAsync($"/api/reservations/{id}/cancel", null)).StatusCode);
        var cancelled = await owner.GetFromJsonAsync<JsonElement>($"/api/reservations/{id}");

        Assert.True(cancelled.GetProperty("cancelled").GetBoolean());

        using var scope = _mySqlWebFactory.Services.CreateScope();

        await scope.ServiceProvider.GetRequiredService<IDatabaseInitializer>().InitializeAsync();
        var connection = scope.ServiceProvider.GetRequiredService<MySqlConnection>();

        Assert.Equal(1, await connection.ExecuteScalarAsync<int>("SELECT @@foreign_key_checks;"));
        Assert.Equal(2, await connection.ExecuteScalarAsync<int>(
            "SELECT COUNT(*) FROM Reservations WHERE ReservationId = @Id;", new { Id = id }));
        Assert.Equal(2, await connection.ExecuteScalarAsync<int>(
            "SELECT COUNT(*) FROM Reservations WHERE ParkingSpotId = @Id AND Status = 'Created';", new { Id = spotId }));


        // A held row lock must not block a reservation for another spot and driver.
        using (var lockingScope = _mySqlWebFactory.Services.CreateScope())
        {
            var reservationRepository = lockingScope.ServiceProvider.GetRequiredService<IReservationRepository>();
            await using var heldTransaction = await reservationRepository.BeginReservationTransactionAsync(spotId, CancellationToken.None);
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            var independentReservation = await secondDriver.PostAsJsonAsync("/api/reservations", Request(secondSpotId, 14), timeout.Token);

            Assert.Equal(HttpStatusCode.Created, independentReservation.StatusCode);
        }

        // The driver row lock also protects reservations for different spots in the same lot.
        var driverAttempts = await Task.WhenAll(
            driver.PostAsJsonAsync("/api/reservations", Request(spotId, 16)),
            driver.PostAsJsonAsync("/api/reservations", Request(secondSpotId, 16)));

        Assert.Single(driverAttempts, response => response.StatusCode == HttpStatusCode.Created);
        Assert.Single(driverAttempts, response => response.StatusCode == HttpStatusCode.Conflict);

        Assert.True(await scope.ServiceProvider.GetRequiredService<MySqlConnection>()
            .ExecuteScalarAsync<bool>("SELECT IsReservable FROM ParkingSpots WHERE Id = @Id;", new
            {
                Id = spotId
            }));
        await VerifyReservationLimitsAsync(owner, manager, driver, lotId, spotId);
        await VerifyLayoutsAsync(owner, manager, driver);
        if (Environment.GetEnvironmentVariable("PARKSPOT_MEASURE") == "1")
            await ReservationMeasurements.RunAsync(_mySqlWebFactory);
    }

    private async Task VerifyReservationLimitsAsync(
        System.Net.Http.HttpClient owner,
        System.Net.Http.HttpClient otherManager,
        System.Net.Http.HttpClient driver,
        int lotId,
        int spotId)
    {
        Assert.Equal(HttpStatusCode.Forbidden, (await driver.PutAsJsonAsync("/api/manager/settings", new { maxReservationMinutes = 60 })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await driver.GetAsync("/api/manager/settings")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await driver.PutAsJsonAsync($"/api/manager/lots/{lotId}/reservation-limit", new { maxReservationMinutes = 60 })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await otherManager.PutAsJsonAsync($"/api/manager/lots/{lotId}/reservation-limit", new { maxReservationMinutes = 60 })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await owner.PutAsJsonAsync("/api/manager/settings", new { maxReservationMinutes = (int?)null })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await owner.PutAsJsonAsync("/api/manager/settings", new { maxReservationMinutes = 0 })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await owner.PutAsJsonAsync($"/api/manager/lots/{lotId}/reservation-limit", new { maxReservationMinutes = 10081 })).StatusCode);

        Assert.Equal(HttpStatusCode.NoContent, (await owner.PutAsJsonAsync("/api/manager/settings", new { maxReservationMinutes = 60 })).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await owner.PutAsJsonAsync("/api/manager/settings", new { maxReservationMinutes = 60 })).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await otherManager.PutAsJsonAsync("/api/manager/settings", new { maxReservationMinutes = 120 })).StatusCode);
        var ownSettings = await owner.GetFromJsonAsync<JsonElement>("/api/manager/settings");
        var otherSettings = await otherManager.GetFromJsonAsync<JsonElement>("/api/manager/settings");
        Assert.Equal(60, ownSettings.GetProperty("maxReservationMinutes").GetInt32());
        Assert.Equal(120, otherSettings.GetProperty("maxReservationMinutes").GetInt32());

        var rejected = await driver.PostAsJsonAsync("/api/reservations", Request(spotId, 20));
        Assert.Equal(HttpStatusCode.Conflict, rejected.StatusCode);
        Assert.Contains("60 min.", await rejected.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.Created, (await driver.PostAsJsonAsync("/api/reservations", Request(1, 20))).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await driver.PostAsJsonAsync("/api/reservations/now", new { parkingSpotId = spotId, durationMinutes = 61 })).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await driver.PostAsJsonAsync("/api/reservations/now", new { parkingSpotId = spotId, durationMinutes = 60 })).StatusCode);

        Assert.Equal(HttpStatusCode.NoContent, (await owner.PutAsJsonAsync($"/api/manager/lots/{lotId}/reservation-limit", new { maxReservationMinutes = 120 })).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await driver.PostAsJsonAsync("/api/reservations", Request(spotId, 20))).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await owner.PutAsJsonAsync("/api/manager/settings", new { maxReservationMinutes = 30 })).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await driver.PostAsJsonAsync("/api/reservations", Request(spotId, 21))).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await owner.PutAsJsonAsync($"/api/manager/lots/{lotId}/reservation-limit", new { maxReservationMinutes = (int?)null })).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await driver.PostAsJsonAsync("/api/reservations", Request(spotId, 22))).StatusCode);
        var lots = await owner.GetFromJsonAsync<JsonElement>("/api/lots");
        Assert.Equal(JsonValueKind.Null, lots[0].GetProperty("maxReservationMinutes").ValueKind);
        Assert.Equal(30, lots[0].GetProperty("effectiveMaxReservationMinutes").GetInt32());

        using var scope = _mySqlWebFactory.Services.CreateScope();
        var connection = scope.ServiceProvider.GetRequiredService<MySqlConnection>();
        Assert.Equal(2, await connection.ExecuteScalarAsync<int>(
            "SELECT COUNT(*) FROM Reservations WHERE ParkingSpotId = @Id AND StartTime >= @Start AND Status = 'Created';",
            new { Id = spotId, Start = DateTime.UtcNow.Date.AddDays(20) }));
        await scope.ServiceProvider.GetRequiredService<IDatabaseInitializer>().InitializeAsync();
        Assert.Equal(30, (await owner.GetFromJsonAsync<JsonElement>("/api/manager/settings")).GetProperty("maxReservationMinutes").GetInt32());
    }

    private async Task VerifyLayoutsAsync(System.Net.Http.HttpClient owner, System.Net.Http.HttpClient otherManager, System.Net.Http.HttpClient driver)
    {
        var created = await owner.PostAsJsonAsync("/api/manager/lots", new { name = "Vizualus planas", address = "Testas" });
        var lotId = (await created.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32();
        var url = $"/api/lots/{lotId}/layout";
        var initial = new { version = 0, arrows = new[] { new { kind = "Entry", x = 120, y = 100, rotation = 27.5 }, new { kind = "Exit", x = 500, y = 100, rotation = 181.25 } }, spots = new[] {
            new { id = (int?)null, x = 200, y = 200, rotation = 45, isReservable = true },
            new { id = (int?)null, x = 400, y = 200, rotation = 0, isReservable = true }
        } };
        Assert.Equal(HttpStatusCode.Forbidden, (await driver.PutAsJsonAsync(url, initial)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await otherManager.GetAsync(url)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await otherManager.PutAsJsonAsync(url, initial)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await owner.PutAsJsonAsync(url, initial)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await owner.PutAsJsonAsync(url, initial)).StatusCode);
        var plan = await owner.GetFromJsonAsync<JsonElement>(url);
        Assert.Equal(1, plan.GetProperty("version").GetInt32());
        Assert.Equal(2400, plan.GetProperty("width").GetInt32());
        Assert.Equal(45, plan.GetProperty("spots")[0].GetProperty("rotation").GetInt32());
        Assert.Equal(200, plan.GetProperty("spots")[0].GetProperty("x").GetDouble());
        var driverPlan = await driver.GetFromJsonAsync<JsonElement>(url);
        Assert.Equal(2, driverPlan.GetProperty("arrows").GetArrayLength());
        Assert.Equal(27.5, driverPlan.GetProperty("arrows")[0].GetProperty("rotation").GetDouble());
        Assert.Equal("Exit", driverPlan.GetProperty("arrows")[1].GetProperty("kind").GetString());
        Assert.Equal(HttpStatusCode.BadRequest, (await owner.PutAsJsonAsync(url, new { version = 1, spots = plan.GetProperty("spots"), arrows = new[] { new { kind = "Entry", x = 100, y = 100, rotation = 360 } } })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await owner.PutAsJsonAsync(url, new { version = 1, spots = plan.GetProperty("spots"), arrows = new[] { new { kind = "Exit", x = 0, y = 0, rotation = 12.5 } } })).StatusCode);
        var spotId = plan.GetProperty("spots")[0].GetProperty("id").GetInt32();
        var secondSpot = plan.GetProperty("spots")[1];
        Assert.Equal(HttpStatusCode.BadRequest, (await owner.PutAsJsonAsync(url, new { version = 1, spots = new[] { new { id = spotId, x = 0, y = 0, rotation = 0 } } })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await owner.PutAsJsonAsync(url, new { version = 1, spots = new[] { new { id = spotId, x = 200, y = 200, rotation = 10 } } })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await owner.PutAsJsonAsync(url, new { version = 1, spots = new[] { new { id = 1, x = 200, y = 200, rotation = 0 } } })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await owner.PutAsJsonAsync(url, new { version = 1, spots = new[] { new { x = 200, y = 200, rotation = 0 }, new { x = 200, y = 200, rotation = 15 } } })).StatusCode);

        var reservation = await driver.PostAsJsonAsync("/api/reservations", new { parkingSpotId = spotId, start = DateTimeOffset.UtcNow.Date.AddDays(30).AddHours(12).ToString("O") + "Z", end = DateTimeOffset.UtcNow.Date.AddDays(30).AddHours(12).AddMinutes(30).ToString("O") + "Z" });
        Assert.Equal(HttpStatusCode.Created, reservation.StatusCode);
        var reservationId = (await reservation.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("reservationId").GetString();
        var from = Uri.EscapeDataString(new DateTimeOffset(DateTime.UtcNow.Date.AddDays(30), TimeSpan.Zero).ToString("O"));
        var to = Uri.EscapeDataString(new DateTimeOffset(DateTime.UtcNow.Date.AddDays(31), TimeSpan.Zero).ToString("O"));
        var calendarUrl = $"/api/lots/{lotId}/spots/{spotId}/occupancy?start={from}&end={to}";
        var calendar = await driver.GetFromJsonAsync<JsonElement>(calendarUrl);
        Assert.Equal(1, calendar.GetArrayLength());
        Assert.Equal(2, System.Linq.Enumerable.Count(calendar[0].EnumerateObject()));
        Assert.True(calendar[0].TryGetProperty("startTime", out _));
        Assert.True(calendar[0].TryGetProperty("endTime", out _));
        Assert.Equal(HttpStatusCode.NotFound, (await otherManager.GetAsync(calendarUrl)).StatusCode);
        var removal = new { version = 1, spots = new[] { secondSpot } };
        Assert.Equal(HttpStatusCode.Conflict, (await owner.PutAsJsonAsync(url, removal)).StatusCode);
        Assert.Equal(1, (await owner.GetFromJsonAsync<JsonElement>(url)).GetProperty("version").GetInt32());
        Assert.Equal(HttpStatusCode.NoContent, (await driver.PostAsync($"/api/reservations/{reservationId}/cancel", null)).StatusCode);
        Assert.Empty((await driver.GetFromJsonAsync<JsonElement>(calendarUrl)).EnumerateArray());
        Assert.Equal(HttpStatusCode.NoContent, (await owner.PutAsJsonAsync(url, removal)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await driver.GetAsync($"/api/reservations/{reservationId}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await driver.GetAsync(calendarUrl)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await driver.PostAsJsonAsync("/api/reservations/now", new { parkingSpotId = spotId, durationMinutes = 15 })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await owner.PatchAsJsonAsync($"/api/manager/spots/{spotId}", new { isReservable = true })).StatusCode);

        var latest = await owner.GetFromJsonAsync<JsonElement>(url);
        Assert.Equal(0, latest.GetProperty("arrows").GetArrayLength());
        var sameVersion = new { version = 2, spots = latest.GetProperty("spots") };
        var writes = await Task.WhenAll(owner.PutAsJsonAsync(url, sameVersion), owner.PutAsJsonAsync(url, sameVersion));
        Assert.Single(writes, r => r.StatusCode == HttpStatusCode.NoContent);
        Assert.Single(writes, r => r.StatusCode == HttpStatusCode.Conflict);
        Assert.Equal(3, (await owner.GetFromJsonAsync<JsonElement>(url)).GetProperty("version").GetInt32());
        var secondId = secondSpot.GetProperty("id").GetInt32();
        var race = await Task.WhenAll(
            driver.PostAsJsonAsync("/api/reservations/now", new { parkingSpotId = secondId, durationMinutes = 15 }),
            owner.PutAsJsonAsync(url, new { version = 3, spots = Array.Empty<object>() }));
        Assert.True(
            (race[0].StatusCode == HttpStatusCode.Created && race[1].StatusCode == HttpStatusCode.Conflict) ||
            (race[0].StatusCode == HttpStatusCode.NotFound && race[1].StatusCode == HttpStatusCode.NoContent),
            $"Reservation/delete race: {race[0].StatusCode}, {race[1].StatusCode}");

    }
}
