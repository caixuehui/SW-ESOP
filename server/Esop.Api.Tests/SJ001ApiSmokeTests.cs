using System.Net;
using System.Net.Http.Json;
using Esop.Api.Models.Dtos;
using Esop.Api.Models.Entities;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using SqlSugar;
using Xunit;

namespace Esop.Api.Tests;

/// <summary>
/// 以工序设备 SJ-001 为例的 API 冒烟测试：
/// - 映射设备码 -> 工序设备编号
/// - /api/workorders/today 返回今日工单
/// - /api/documents/queue 返回文档队列
/// </summary>
public class SJ001ApiSmokeTests : IClassFixture<CustomWebApplicationFactory>
{
    private readonly CustomWebApplicationFactory _factory;

    public SJ001ApiSmokeTests(CustomWebApplicationFactory factory)
    {
        _factory = factory;
        SeedOnce();
    }

    private static bool _seeded;
    private void SeedOnce()
    {
        if (_seeded) return;
        lock (typeof(SJ001ApiSmokeTests))
        {
            if (_seeded) return;
            using var scope = _factory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<SqlSugarClient>();

            // 确保基础表存在（测试环境 CodeFirst 已在 Program 启动时执行）
            // 种子：工序类型 SJ
            if (db.Queryable<ProcessTypeEntity>().Where(x => x.Code == "SJ").Count() == 0)
            {
                db.Insertable(new ProcessTypeEntity { Code = "SJ", Name = "塑胶", IsEnabled = true, IsDeleted = false }).ExecuteCommand();
            }

            // 种子：工序设备 SJ-001
            var equip = db.Queryable<ProcessEquipmentEntity>().First(x => x.Number == "SJ-001" && !x.IsDeleted);
            if (equip == null)
            {
                equip = new ProcessEquipmentEntity
                {
                    Id = Guid.NewGuid(), ProcessType = "SJ", Number = "SJ-001", Name = "塑胶注塑机SJ-001",
                    IsBound = false, IsEnabled = true, IsDeleted = false, CreatedAt = DateTime.Now
                };
                db.Insertable(equip).ExecuteCommand();
            }

            // 种子：设备 DEV-SJ-UT 绑定到 SJ-001
            var dev = db.Queryable<DeviceEntity>().First(x => x.DeviceCode == "DEV-SJ-UT" && !x.IsDeleted);
            if (dev == null)
            {
                dev = new DeviceEntity
                {
                    Id = Guid.NewGuid(), DeviceCode = "DEV-SJ-UT", DeviceName = "单元测试设备",
                    ProcessType = "SJ", ProcessEquipId = equip.Id,
                    TerminalIp = "127.0.0.1", RegisteredAt = DateTime.Now, LastSeenAt = DateTime.Now,
                    MacAddress = "00-00-00-00-00-01",
                    Status = "Online", IsEnabled = true, IsDeleted = false
                };
                db.Insertable(dev).ExecuteCommand();
            }

            // 种子：文档 + 版本
            var doc = db.Queryable<DocumentEntity>().First(x => x.Code == "UT-SJ001" && !x.IsDeleted);
            if (doc == null)
            {
                doc = new DocumentEntity
                {
                    Id = Guid.NewGuid(), DocType = "SOP", Code = "UT-SJ001", Name = "单测SOP",
                    CurrentVersion = "1", IsEnabled = true, IsDeleted = false, CreatedAt = DateTime.Now
                };
                db.Insertable(doc).ExecuteCommand();
                var ver = new DocumentVersionEntity
                {
                    Id = Guid.NewGuid(), DocumentId = doc.Id, Version = "1",
                    Sha256 = new string('0', 64), FilePath = "/content/docs/SOP/ut-sj001-v1.pdf", FileSize = 1024,
                    ETag = "ut-etag", RemoteHash = null, IsDeleted = false, CreatedAt = DateTime.Now
                };
                db.Insertable(ver).ExecuteCommand();
            }

            // 种子：今日工单，挂载文档
            var today = DateTime.Today.AddHours(8);
            var existedWo = db.Queryable<WorkOrderEntity>()
                .First(x => x.EquipmentNumber == "SJ-001" && SqlFunc.DateIsSame(x.ScheduleTime, DateTime.Today) && !x.IsDeleted);
            if (existedWo == null)
            {
                var wo = new WorkOrderEntity
                {
                    Id = Guid.NewGuid(), Code = $"MO-{DateTime.Now:yyyy}-UT-00001", ScheduleTime = today,
                    ProductCode = "P-UT-001", ProductName = "单测产品", ProductModel = "M-UT",
                    MoldModel = "MD-UT", PlanQty = 100, ProducedQty = 0, Status = "Planned",
                    EquipmentNumber = "SJ-001", IsEnabled = true, IsDeleted = false, CreatedAt = DateTime.Now
                };
                db.Insertable(wo).ExecuteCommand();
                var docId = db.Queryable<DocumentEntity>().Where(d => d.Code == "UT-SJ001" && !d.IsDeleted).Select(d => d.Id).First();
                db.Insertable(new WorkOrderDocumentEntity
                {
                    WorkOrderId = wo.Id, DocumentId = docId, DocType = "SOP",
                    VersionRequired = null, IsDeleted = false, CreatedAt = DateTime.Now
                }).ExecuteCommand();
            }

            _seeded = true;
        }
    }

    [Fact]
    public async Task WorkOrders_Today_By_DeviceCode_Should_Return_For_SJ001()
    {
        var client = _factory.CreateClient();
        var resp = await client.GetAsync("/api/workorders/today?deviceCode=DEV-SJ-UT");
        resp.StatusCode.Should().Be(HttpStatusCode.OK);
        var list = await resp.Content.ReadFromJsonAsync<List<WorkOrderDto>>();
        list.Should().NotBeNull();
        list!.Count.Should().BeGreaterThan(0);
        list!.Any(x => x.Product.Code == "P-UT-001").Should().BeTrue();
        list!.SelectMany(x => x.Documents).Any(d => d.Code == "UT-SJ001").Should().BeTrue();
    }

    [Fact]
    public async Task Documents_Queue_By_DeviceCode_Should_Return_For_SJ001()
    {
        var client = _factory.CreateClient();
        var resp = await client.GetAsync("/api/documents/queue?deviceCode=DEV-SJ-UT");
        resp.StatusCode.Should().Be(HttpStatusCode.OK);
        var list = await resp.Content.ReadFromJsonAsync<List<DocQueueItemDto>>();
    list.Should().NotBeNull();
    list!.Count.Should().BeGreaterThan(0);
    // 队列中应包含我们插入的版本文件路径（名称在不同视图下可能被解析为文件名或文档名，故以 URL 作为更稳定的断言）
    list!.Any(x => x.Url.Contains("ut-sj001-v1.pdf", StringComparison.OrdinalIgnoreCase)).Should().BeTrue();
    }
}
