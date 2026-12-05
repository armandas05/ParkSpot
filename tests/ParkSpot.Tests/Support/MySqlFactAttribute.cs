using System;
using Xunit;

namespace ParkSpot.Tests.Support;

public sealed class MySqlFactAttribute : FactAttribute
{
    public MySqlFactAttribute()
    {
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("PARKSPOT_TEST_MYSQL")))
            Skip = "Run docker compose --profile tests run --build --rm tests (see README).";
    }
}
