using System;
using System.Net.Http;
using System.Threading.Tasks;
using Xunit;
using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using MySql.Data.MySqlClient;
using Dapper;

namespace ParkSpot.Tests.Support;

public class MySqlWebFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    private readonly string? _server = Environment.GetEnvironmentVariable("PARKSPOT_TEST_MYSQL");
    private readonly string _databaseName = "parkspot_test_" + Guid.NewGuid().ToString("N");
    private bool _databaseCreated;

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.ConfigureServices(services =>
        {
            services.RemoveAll<MySqlConnection>();
            var settings = new MySqlConnectionStringBuilder(_server!) { Database = _databaseName, Pooling = false };
            services.AddScoped<MySqlConnection>(_ => new MySqlConnection(settings.ConnectionString));
        });
    }

    public async Task InitializeAsync()
    {
        if (_server is null)
            return;

        using var connection = new MySqlConnection(_server);
        await connection.ExecuteAsync("CREATE DATABASE " + _databaseName + " CHARACTER SET utf8mb4 COLLATE utf8mb4_0900_ai_ci;");
        _databaseCreated = true;

        using var scope = Services.CreateScope();
        await TestDatabaseData.CreateAsync(scope.ServiceProvider.GetRequiredService<MySqlConnection>());
    }

    async Task IAsyncLifetime.DisposeAsync()
    {
        await DisposeAsync();
        if (_databaseCreated)
        {
            using var connection = new MySqlConnection(_server);
            await connection.ExecuteAsync("DROP DATABASE " + _databaseName + ";");
        }
    }

    public async Task<HttpClient> Login(string kind, int id)
    {
        var client = CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false
        });
        var result = await client.PostAsJsonAsync($"/api/auth/login/{kind}", new
        {
            email = $"{kind}{id}@parkspot.test",
            password = "ParkSpot-Test-2026!"
        });

        Assert.Equal(HttpStatusCode.NoContent, result.StatusCode);

        return client;
    }
}
