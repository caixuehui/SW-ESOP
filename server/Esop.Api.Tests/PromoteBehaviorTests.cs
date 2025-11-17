using System.Net;
using System.Net.Http.Json;
using Esop.Api.Infrastructure;
using Esop.Api.Models.Dtos;
using Esop.Api.Models.Entities;
using FluentAssertions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using SqlSugar;
using Xunit;

namespace Esop.Api.Tests;

public class PromoteBehaviorTests : IClassFixture<CustomWebApplicationFactory>
{
    private readonly CustomWebApplicationFactory _factory;
    public PromoteBehaviorTests(CustomWebApplicationFactory f) { _factory = f; }

    [Fact]
    public async Task AllowMissingVersion_Should_Pass_And_Not_Fail_When_Version_Not_In_DB()
    {
        // Arrange: 配置 AllowMissingVersion=true
        var factory = _factory.WithWebHostBuilder(b =>
        {
            b.ConfigureAppConfiguration((ctx, conf) =>
            {
                conf.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["Esop:Promote:AllowMissingVersion"] = "true",
                    ["Esop:Promote:EnsureJob"] = "false"
                });
            });
        });
        using var scope = factory.Services.CreateScope();
        var settings = scope.ServiceProvider.GetRequiredService<EsopSettings>();
        settings.Promote.AllowMissingVersion = true;
        settings.Promote.EnsureJob = false;
        var db = scope.ServiceProvider.GetRequiredService<SqlSugarClient>();
        // 准备文档，仅有 v1，缺 v2
        var doc = new DocumentEntity { Id = Guid.NewGuid(), DocType = "SOP", Code = "UT-ALLOW-MISS", Name = "Doc", CurrentVersion = "1", IsEnabled = true, IsDeleted = false, CreatedAt = DateTime.Now };
        db.Insertable(doc).ExecuteCommand();
        db.Insertable(new DocumentVersionEntity { Id = Guid.NewGuid(), DocumentId = doc.Id, Version = "1", Sha256 = new string('a',64), FilePath = "/content/docs/SOP/UT-ALLOW-MISS_v1.pdf", FileSize = 100, ETag = "etag-a", CreatedAt = DateTime.Now, IsDeleted = false}).ExecuteCommand();
        // 一个 Planned 工单
    var wo = new WorkOrderEntity { Id = Guid.NewGuid(), Code = "WO-ALLOW-MISS", ScheduleTime = DateTime.Today, ProductCode = "P", ProductName = "PN", ProductModel = "MODEL-ALLOW", MoldModel = "MOLD-ALLOW", PlanQty = 1, ProducedQty = 0, Status = "Planned", EquipmentNumber = "SJ-010", IsEnabled = true, IsDeleted = false, CreatedAt = DateTime.Now };
        db.Insertable(wo).ExecuteCommand();
        db.Insertable(new WorkOrderDocumentEntity { WorkOrderId = wo.Id, DocumentId = doc.Id, DocType = "SOP", VersionRequired = null, IsDeleted = false, CreatedAt = DateTime.Now }).ExecuteCommand();

        // Act: Promote 到 v2（缺版本），但 AllowMissingVersion=true
        var client = factory.CreateAdminClient();
        var resp = await client.PostAsJsonAsync($"/api/admin/documents/{doc.Id}/promote", new DocumentPromoteRequest { NewVersion = "2", UpdateUnstartedOnly = true, DryRun = false, Reason = "Upgrade" });

        // Assert: 200 且切换成功，关联工单被更新
        resp.StatusCode.Should().Be(HttpStatusCode.OK);
        using var scope2 = factory.Services.CreateScope();
        var db2 = scope2.ServiceProvider.GetRequiredService<SqlSugarClient>();
        db2.Queryable<DocumentEntity>().InSingle(doc.Id).CurrentVersion.Should().Be("2");
        db2.Queryable<WorkOrderDocumentEntity>().First(x => x.WorkOrderId == wo.Id && x.DocumentId == doc.Id).VersionRequired.Should().Be("2");
    }

    [Fact]
    public async Task EnsureJob_Should_Create_SyncJob_When_Version_Missing()
    {
        // Arrange: AllowMissingVersion=true + EnsureJob=true
        var factory = _factory.WithWebHostBuilder(b =>
        {
            b.ConfigureAppConfiguration((ctx, conf) =>
            {
                conf.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["Esop:Promote:AllowMissingVersion"] = "true",
                    ["Esop:Promote:EnsureJob"] = "true"
                });
            });
        });
        using var scope = factory.Services.CreateScope();
        var settings = scope.ServiceProvider.GetRequiredService<EsopSettings>();
        settings.Promote.AllowMissingVersion = true;
        settings.Promote.EnsureJob = true;
        var db = scope.ServiceProvider.GetRequiredService<SqlSugarClient>();
        var doc = new DocumentEntity { Id = Guid.NewGuid(), DocType = "SOP", Code = "UT-ENSURE-JOB", Name = "Doc", CurrentVersion = "1", IsEnabled = true, IsDeleted = false, CreatedAt = DateTime.Now };
        db.Insertable(doc).ExecuteCommand();
        db.Insertable(new DocumentVersionEntity { Id = Guid.NewGuid(), DocumentId = doc.Id, Version = "1", Sha256 = new string('a',64), FilePath = "/content/docs/SOP/UT-ENSURE-JOB_v1.pdf", FileSize = 100, ETag = "etag-a", CreatedAt = DateTime.Now, IsDeleted = false}).ExecuteCommand();
        // 两个设备（同设备编号），两个工单
    var wo1 = new WorkOrderEntity { Id = Guid.NewGuid(), Code = "WO-JOB-1", ScheduleTime = DateTime.Today, ProductCode = "P1", ProductName = "N1", ProductModel = "MODEL-JOB-1", MoldModel = "MOLD-JOB-1", PlanQty = 1, ProducedQty = 0, Status = "Planned", EquipmentNumber = "SJ-011", IsEnabled = true, IsDeleted = false, CreatedAt = DateTime.Now };
    var wo2 = new WorkOrderEntity { Id = Guid.NewGuid(), Code = "WO-JOB-2", ScheduleTime = DateTime.Today, ProductCode = "P2", ProductName = "N2", ProductModel = "MODEL-JOB-2", MoldModel = "MOLD-JOB-2", PlanQty = 1, ProducedQty = 0, Status = "Planned", EquipmentNumber = "SJ-011", IsEnabled = true, IsDeleted = false, CreatedAt = DateTime.Now };
        db.Insertable(new[] { wo1, wo2 }).ExecuteCommand();
        db.Insertable(new WorkOrderDocumentEntity { WorkOrderId = wo1.Id, DocumentId = doc.Id, DocType = "SOP", VersionRequired = null, IsDeleted = false, CreatedAt = DateTime.Now }).ExecuteCommand();
        db.Insertable(new WorkOrderDocumentEntity { WorkOrderId = wo2.Id, DocumentId = doc.Id, DocType = "SOP", VersionRequired = null, IsDeleted = false, CreatedAt = DateTime.Now }).ExecuteCommand();

        var client = factory.CreateAdminClient();
        var resp = await client.PostAsJsonAsync($"/api/admin/documents/{doc.Id}/promote", new DocumentPromoteRequest { NewVersion = "2", UpdateUnstartedOnly = true, DryRun = false, Reason = "Upgrade" });
        resp.StatusCode.Should().Be(HttpStatusCode.OK);

        using var s2 = factory.Services.CreateScope();
        var db2 = s2.ServiceProvider.GetRequiredService<SqlSugarClient>();
        var jobs = db2.Queryable<SyncJobEntity>().Where(j => !j.IsDeleted && j.DocumentId == doc.Id && j.Version == "2").ToList();
        jobs.Count.Should().Be(1); // 按设备编号去重（相同编号只创建一个）
        jobs[0].EquipmentNumber.Should().Be("SJ-011");
        jobs[0].Status.Should().Be("Pending");
    }

    [Fact]
    public async Task Promote_Same_Version_Should_Not_Write_Duplicate_History()
    {
        var factory = _factory.WithWebHostBuilder(b =>
        {
            b.ConfigureAppConfiguration((ctx, conf) =>
            {
                conf.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["Esop:Promote:AllowMissingVersion"] = "true"
                });
            });
        });
        using var scope = factory.Services.CreateScope();
        var settings = scope.ServiceProvider.GetRequiredService<EsopSettings>();
        settings.Promote.AllowMissingVersion = true;
        var db = scope.ServiceProvider.GetRequiredService<SqlSugarClient>();
        var doc = new DocumentEntity { Id = Guid.NewGuid(), DocType = "SOP", Code = "UT-NO-DUP-HIS", Name = "Doc", CurrentVersion = "1", IsEnabled = true, IsDeleted = false, CreatedAt = DateTime.Now };
        db.Insertable(doc).ExecuteCommand();
        db.Insertable(new DocumentVersionEntity { Id = Guid.NewGuid(), DocumentId = doc.Id, Version = "1", Sha256 = new string('a',64), FilePath = "/content/docs/SOP/UT-NO-DUP-HIS_v1.pdf", FileSize = 100, ETag = "etag-a", CreatedAt = DateTime.Now, IsDeleted = false}).ExecuteCommand();
    var wo = new WorkOrderEntity { Id = Guid.NewGuid(), Code = "WO-NO-DUP-1", ScheduleTime = DateTime.Today, ProductCode = "P", ProductName = "PN", ProductModel = "MODEL-NO-DUP", MoldModel = "MOLD-NO-DUP", PlanQty = 1, ProducedQty = 0, Status = "Planned", EquipmentNumber = "SJ-012", IsEnabled = true, IsDeleted = false, CreatedAt = DateTime.Now };
        db.Insertable(wo).ExecuteCommand();
        db.Insertable(new WorkOrderDocumentEntity { WorkOrderId = wo.Id, DocumentId = doc.Id, DocType = "SOP", VersionRequired = null, IsDeleted = false, CreatedAt = DateTime.Now }).ExecuteCommand();

        // 第一次 Promote 到 v2（缺版本允许放行）
        var client = factory.CreateAdminClient();
        await client.PostAsJsonAsync($"/api/admin/documents/{doc.Id}/promote", new DocumentPromoteRequest { NewVersion = "2", UpdateUnstartedOnly = true });
        await client.PostAsJsonAsync($"/api/admin/documents/{doc.Id}/promote", new DocumentPromoteRequest { NewVersion = "2", UpdateUnstartedOnly = true });

        using var scope2 = factory.Services.CreateScope();
        var db2 = scope2.ServiceProvider.GetRequiredService<SqlSugarClient>();
        var history = db2.Queryable<WorkOrderVersionEntity>().Where(v => v.DocumentId == doc.Id).ToList();
        history.Count.Should().Be(1); // 不重复追加
        history[0].NewVersion.Should().Be("2");
    }

    [Fact]
    public async Task WorkOrder_Create_Invalid_Status_Should_Return_400()
    {
        var client = _factory.CreateAdminClient();
        var bad = new WorkOrderCreateDto
        {
            Code = "WO-BAD-STATUS",
            ScheduleTime = DateTime.Now.Date,
            ProductCode = "P",
            ProductName = "N",
            ProductModel = "MODEL-BAD",
            MoldModel = "MOLD-BAD",
            PlanQty = 1,
            Status = "Unknown",
            DeviceCode = "DEV-NA"
        };
        var resp = await client.PostAsJsonAsync("/api/admin/workorders", bad);
        resp.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Promote_Batch_DateWindow_Should_Filter_Correctly()
    {
        var client = _factory.CreateAdminClient();
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<SqlSugarClient>();
        var doc = new DocumentEntity { Id = Guid.NewGuid(), DocType = "SOP", Code = "UT-BATCH-FLTR", Name = "Doc", CurrentVersion = "1", IsEnabled = true, IsDeleted = false, CreatedAt = DateTime.Now };
        db.Insertable(doc).ExecuteCommand();
        db.Insertable(new DocumentVersionEntity { Id = Guid.NewGuid(), DocumentId = doc.Id, Version = "1", Sha256 = new string('a',64), FilePath = "/content/docs/SOP/UT-BATCH-FLTR_v1.pdf", FileSize = 100, ETag = "etag-a", CreatedAt = DateTime.Now, IsDeleted = false}).ExecuteCommand();
        var t0 = DateTime.Today.AddDays(-2);
        var t1 = DateTime.Today.AddDays(-1);
        var t2 = DateTime.Today;
    var woA = new WorkOrderEntity { Id = Guid.NewGuid(), Code = "WO-F-1", ScheduleTime = t1, ProductCode = "P", ProductName = "N", ProductModel = "MODEL-F-1", MoldModel = "MOLD-F-1", PlanQty = 1, ProducedQty = 0, Status = "Planned", EquipmentNumber = "SJ-013", IsEnabled = true, IsDeleted = false, CreatedAt = DateTime.Now };
    var woB = new WorkOrderEntity { Id = Guid.NewGuid(), Code = "WO-F-2", ScheduleTime = t2, ProductCode = "P", ProductName = "N", ProductModel = "MODEL-F-2", MoldModel = "MOLD-F-2", PlanQty = 1, ProducedQty = 0, Status = "Planned", EquipmentNumber = "SJ-013", IsEnabled = true, IsDeleted = false, CreatedAt = DateTime.Now };
        db.Insertable(new[] { woA, woB }).ExecuteCommand();
        db.Insertable(new WorkOrderDocumentEntity { WorkOrderId = woA.Id, DocumentId = doc.Id, DocType = "SOP", VersionRequired = null, IsDeleted = false, CreatedAt = DateTime.Now }).ExecuteCommand();
        db.Insertable(new WorkOrderDocumentEntity { WorkOrderId = woB.Id, DocumentId = doc.Id, DocType = "SOP", VersionRequired = null, IsDeleted = false, CreatedAt = DateTime.Now }).ExecuteCommand();

        // dry-run + 仅窗口 t0~t1，应该只影响 woA
        var batchReq = new DocumentPromoteBatchRequest
        {
            DocumentIds = new() { doc.Id },
            NewVersion = "2",
            UpdateUnstartedOnly = true,
            DryRun = true,
            ScheduleFrom = t0,
            ScheduleTo = t1,
            IncludeAll = false
        };
        var resp = await client.PostAsJsonAsync("/api/admin/documents/promote/batch", batchReq);
        resp.StatusCode.Should().Be(HttpStatusCode.OK);
        var result = await resp.Content.ReadFromJsonAsync<DocumentPromoteBatchResponse>();
        result.Should().NotBeNull();
        var item = result!.Items[0];
        item.AffectedWorkOrders.Should().Be(1);
        item.UpdatedWorkOrderDocuments.Should().Be(1);
    }
}
