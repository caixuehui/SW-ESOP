using System.Net;
using System.Net.Http.Json;
using Esop.Api.Models.Entities;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Configuration;
using SqlSugar;
using Xunit;

namespace Esop.Api.Tests;

public class AdminRetryAndLogsTests : IClassFixture<CustomWebApplicationFactory>
{
    private readonly WebApplicationFactory<Program> _factory;
    public AdminRetryAndLogsTests(CustomWebApplicationFactory baseFactory)
    {
        _factory = baseFactory.WithWebHostBuilder(builder =>
        {
            builder.ConfigureAppConfiguration((ctx, conf) =>
            {
                var dict = new Dictionary<string,string?>
                {
                    ["Esop:UseMockData"] = "true",
                    ["Esop:Ftp:RemoteRoots"] = "",
                    ["Esop:Ftp:IntervalSeconds"] = "60"
                };
                conf.AddInMemoryCollection(dict);
            });
        });
    }

    [Fact]
    public async Task Retry_Should_Set_Pending_And_Log()
    {
        // Arrange: 插入文档与失败作业
        long jobId;
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<SqlSugarClient>();
            var doc = new DocumentEntity { Id=Guid.NewGuid(), DocType="SOP", Code="UT", Name="UT", CurrentVersion="1", IsEnabled=true, IsDeleted=false, CreatedAt=DateTime.Now };
            await db.Insertable(doc).ExecuteCommandAsync();
            var job = new SyncJobEntity { Source="TEST", Path="/x.pdf", Action="Create", Status="Failed", Attempts=1, LastError="x", EquipmentNumber="EQ-UT", DocumentId=doc.Id, Version="1", CreatedAt=DateTime.Now };
            jobId = await db.Insertable(job).ExecuteReturnIdentityAsync();
        }

    var client = _factory.CreateAdminClient();

        // Act: 调用重试
        var resp = await client.PostAsync($"/api/admin/syncjobs/{jobId}/retry", new StringContent(""));
        resp.StatusCode.Should().Be(HttpStatusCode.OK);

        // Assert: 日志接口能看到“retry requested”
        var respObj = await client.GetFromJsonAsync<LogsWrapper>(
            $"/api/documents/queue/logs?jobId={jobId}&take=10");
        respObj.Should().NotBeNull();
        respObj!.items.Any(l => l.TryGetValue("message", out var msg) && (msg?.ToString() == "retry requested")).Should().BeTrue();
    }

    [Fact]
    public async Task Retry_Should_Return_Conflict_When_Running()
    {
        long jobId;
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<SqlSugarClient>();
            var doc = new DocumentEntity { Id=Guid.NewGuid(), DocType="SOP", Code="UT2", Name="UT2", CurrentVersion="1", IsEnabled=true, IsDeleted=false, CreatedAt=DateTime.Now };
            await db.Insertable(doc).ExecuteCommandAsync();
            var job = new SyncJobEntity { Source="TEST", Path="/y.pdf", Action="Create", Status="Running", Attempts=1, LastError="", EquipmentNumber="EQ-UT2", DocumentId=doc.Id, Version="1", CreatedAt=DateTime.Now };
            jobId = await db.Insertable(job).ExecuteReturnIdentityAsync();
        }

    var client = _factory.CreateAdminClient();
        var resp = await client.PostAsync($"/api/admin/syncjobs/{jobId}/retry", new StringContent(""));
        resp.StatusCode.Should().Be(HttpStatusCode.Conflict);
    }
}

file sealed class LogsWrapper
{
    public List<Dictionary<string, object?>> items { get; set; } = new();
    public int skip { get; set; }
    public int take { get; set; }
}
