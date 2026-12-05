using EduHub.Tests.Integration.Auth;
using System.Net;
using Xunit;

namespace EduHub.Tests.Integration;

// Uses the throwaway-database factory so the test never depends on the developer database.
public class HealthTests : IClassFixture<EduHubWebFactory>
{
    private readonly EduHubWebFactory _factory;

    public HealthTests(EduHubWebFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task Health_ReturnsOk()
    {
        // Arrange
        var client = _factory.CreateClient();

        // Act
        var response = await client.GetAsync("/health");

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var content = await response.Content.ReadAsStringAsync();
        Assert.Contains("Healthy", content);
    }

    [Fact]
    public async Task Readiness_reports_connected_database()
    {
        using var client = _factory.CreateClient();
        using var response = await client.GetAsync("/health/ready");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(response.Headers.CacheControl?.NoStore);
        Assert.Contains("Ready", await response.Content.ReadAsStringAsync());
    }
}
