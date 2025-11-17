using System.Net;
using System.Net.Http.Json;
using Esop.Api.Models.Dtos;
using FluentAssertions;
using Xunit;

namespace Esop.Api.Tests;

public class ProcessEndpointsTests : IClassFixture<CustomWebApplicationFactory>
{
    private readonly HttpClient _client;

    public ProcessEndpointsTests(CustomWebApplicationFactory factory)
    {
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task Get_Process_Types_Should_Return_List()
    {
        var resp = await _client.GetAsync("/api/process/types");
        resp.StatusCode.Should().Be(HttpStatusCode.OK);
        var list = await resp.Content.ReadFromJsonAsync<List<ProcessTypeDto>>();
        list.Should().NotBeNull();
        list!.Count.Should().BeGreaterOrEqualTo(1);
    }

    [Fact]
    public async Task Get_Equipments_Should_Return_List()
    {
        var resp = await _client.GetAsync("/api/process/equipments?processType=SJ");
        resp.StatusCode.Should().Be(HttpStatusCode.OK);
        var list = await resp.Content.ReadFromJsonAsync<List<ProcessEquipmentDto>>();
        list.Should().NotBeNull();
        list!.Count.Should().BeGreaterOrEqualTo(0);
    }
}
