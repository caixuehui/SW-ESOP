using System.Net;
using System.Net.Http.Json;
using Esop.Api.Models.Dtos;
using FluentAssertions;
using Xunit;

namespace Esop.Api.Tests;

public class DeviceAndOtherEndpointsTests : IClassFixture<CustomWebApplicationFactory>
{
    private readonly HttpClient _client;

    public DeviceAndOtherEndpointsTests(CustomWebApplicationFactory factory)
    {
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task Get_Register_Info_Should_Return_Suggestion()
    {
        var url = "/api/devices/register-info?ip=10.0.0.1&processType=SJ";
        var resp = await _client.GetAsync(url);
        resp.StatusCode.Should().Be(HttpStatusCode.OK);
        var dto = await resp.Content.ReadFromJsonAsync<DeviceSuggestDto>();
        dto.Should().NotBeNull();
        dto!.SuggestedCode.Should().NotBeNullOrWhiteSpace();
    }

    [Fact]
    public async Task Get_Documents_Queue_Should_Return_Ok()
    {
        var resp = await _client.GetAsync("/api/documents/queue");
        resp.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Get_Today_WorkOrders_Should_Return_Ok()
    {
        var resp = await _client.GetAsync("/api/workorders/today?deviceCode=ANY");
        resp.StatusCode.Should().Be(HttpStatusCode.OK);
    }
}
