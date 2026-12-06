using System.Net;
using FluentAssertions;

namespace CustomerService.IntegrationTests.Api;

public class HealthCheckTests(CustomerApiFactory factory) : IClassFixture<CustomerApiFactory>
{
    [Theory]
    [InlineData("/health")]
    [InlineData("/health/ready")] // also checks the database connection
    public async Task Health_endpoints_return_ok(string path)
    {
        var response = await factory.CreateClient().GetAsync(path);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }
}
