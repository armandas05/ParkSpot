using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;
using System.Threading.Tasks;
using Dapper;
using Microsoft.Extensions.DependencyInjection;
using MySql.Data.MySqlClient;
using Xunit;

namespace ParkSpot.Tests.Support;

internal static class ReservationMeasurements
{
    public static async Task RunAsync(MySqlWebFactory factory)
    {
        using var first = await factory.Login("driver", 1);
        using var second = await factory.Login("driver", 2);
        using var scope = factory.Services.CreateScope();
        var connection = scope.ServiceProvider.GetRequiredService<MySqlConnection>();
        var samples = new List<object>();
        var timings = new Dictionary<string, List<double>>();
        var day = 100;
        async Task<(int Status, double Ms)> SendAsync(HttpClient client, int spot, int offset)
        {
            var start = DateTime.UtcNow.Date.AddDays(offset).AddHours(12);
            var timer = Stopwatch.StartNew();
            using var response = await client.PostAsJsonAsync("/api/reservations", new { parkingSpotId = spot, start, end = start.AddMinutes(30) });
            await response.Content.ReadAsByteArrayAsync();
            timer.Stop();
            return ((int)response.StatusCode, timer.Elapsed.TotalMilliseconds);
        }
        void Record(string scenario, int round, (int Status, double Ms) result)
        {
            if (!timings.ContainsKey(scenario)) timings[scenario] = new List<double>();
            timings[scenario].Add(result.Ms);
            samples.Add(new { scenario, round, status = result.Status, ms = result.Ms });
        }
        for (var i = 0; i < 5; i++) Assert.Equal(201, (await SendAsync(first, 2, day++)).Status);
        for (var i = 0; i < 30; i++)
        {
            var result = await SendAsync(first, 2, day++);
            Assert.Equal(201, result.Status);
            Record("sequential", i + 1, result);
        }
        foreach (var scenario in new[] { "same_spot", "different_spots", "same_driver" })
        {
            for (var i = 0; i < 30; i++)
            {
                var offset = day++;
                var gate = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
                async Task<(int Status, double Ms)> Attempt(HttpClient client, int spot)
                {
                    await gate.Task;
                    return await SendAsync(client, spot, offset);
                }
                var a = Attempt(first, 2);
                var b = Attempt(scenario == "same_driver" ? first : second, scenario == "same_spot" ? 2 : 3);
                gate.SetResult(true);
                var results = await Task.WhenAll(a, b);
                var expected = scenario == "different_spots" ? 2 : 1;
                Assert.Equal(expected, results.Count(r => r.Status == 201));
                Assert.Equal(2 - expected, results.Count(r => r.Status == 409));
                var start = DateTime.UtcNow.Date.AddDays(offset).AddHours(12);
                var count = await connection.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM Reservations WHERE ParkingSpotId IN (2,3) AND StartTime = @Start AND Status = 'Created';", new { Start = start });
                Assert.Equal(expected, count);
                foreach (var result in results) Record(scenario, i + 1, result);
            }
        }
        var summary = timings.Select(pair => {
            var sorted = pair.Value.OrderBy(x => x).ToArray();
            return new { scenario = pair.Key, requests = sorted.Length, meanMs = sorted.Average(), medianMs = (sorted[(sorted.Length - 1) / 2] + sorted[sorted.Length / 2]) / 2, p95Ms = sorted[(int)Math.Ceiling(sorted.Length * 0.95) - 1], minMs = sorted.First(), maxMs = sorted.Last() };
        }).ToArray();
        Console.WriteLine("PARKSPOT_MEASUREMENTS=" + JsonSerializer.Serialize(new { utc = DateTime.UtcNow, runtime = System.Runtime.InteropServices.RuntimeInformation.FrameworkDescription, os = System.Runtime.InteropServices.RuntimeInformation.OSDescription, processors = Environment.ProcessorCount, mysql = await connection.ExecuteScalarAsync<string>("SELECT VERSION();"), warmupRequests = 5, roundsPerScenario = 30, transport = "WebApplicationFactory TestServer (in-process HTTP), real MySQL in Docker; no browser/network latency", summary, samples }));
    }
}
