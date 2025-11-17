using System.Linq;
using System.Net;
using System.Net.Http.Json;
using Esop.Api.Models.Dtos.Common;
using Esop.Api.Models.Dtos;
using Esop.Api.Models.Dtos.Admin;
using Esop.Api.Models.Entities;
using FluentAssertions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using SqlSugar;
using Xunit;
using Xunit.Abstractions;

namespace Esop.Api.Tests;

public class AdminAndMigrationTests : IClassFixture<CustomWebApplicationFactory>
{
    private readonly CustomWebApplicationFactory _baseFactory;
    private readonly ITestOutputHelper _output;

    public AdminAndMigrationTests(CustomWebApplicationFactory baseFactory, ITestOutputHelper output)
    {
        _baseFactory = baseFactory;
        _output = output;
    }

    [Fact]
    public async Task Create_Document_With_Initial_File_Should_Insert_Version()
    {
    var client = _baseFactory.CreateAdminClient();
        var dto = new DocumentCreateDto
        {
            DocType = "SOP",
            Code = "UT-DOC-INIT-1",
            Name = "InitDoc",
            CurrentVersion = "1",
            InitialFile = new DocumentInitialVersionFileDto
            {
                FilePath = "/content/docs/SOP/UT-DOC-INIT-1_v1.pdf",
                Sha256 = new string('b',64),
                FileSize = 1024,
                ETag = "etag-b"
            }
        };
        var resp = await client.PostAsJsonAsync("/api/admin/documents", dto);
        resp.StatusCode.Should().Be(HttpStatusCode.Created);
        var id = await resp.Content.ReadFromJsonAsync<Guid>();

        using var scope = _baseFactory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<SqlSugarClient>();
        var ver = db.Queryable<DocumentVersionEntity>().First(v => v.DocumentId == id && v.Version == "1" && !v.IsDeleted);
        ver.Should().NotBeNull();
        ver.FilePath.Should().Be(dto.InitialFile!.FilePath);
        ver.FileSize.Should().Be(1024);
    }

    [Fact]
    public async Task Create_WorkOrder_With_Documents_Should_Link_And_Default_Version()
    {
        // 准备一个文档 + 版本
        using (var scope = _baseFactory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<SqlSugarClient>();
            var doc = db.Queryable<DocumentEntity>().First(x => x.Code == "UT-DOC-WO-1" && !x.IsDeleted);
            if (doc == null)
            {
                doc = new DocumentEntity { Id = Guid.NewGuid(), DocType = "SOP", Code = "UT-DOC-WO-1", Name = "DocWO", CurrentVersion = "2", IsEnabled = true, IsDeleted = false, CreatedAt = DateTime.Now };
                db.Insertable(doc).ExecuteCommand();
                db.Insertable(new DocumentVersionEntity { Id = Guid.NewGuid(), DocumentId = doc.Id, Version = "2", Sha256 = new string('c',64), FilePath = "/content/docs/SOP/UT-DOC-WO-1_v2.pdf", FileSize = 2048, ETag = "etag-c", IsDeleted = false, CreatedAt = DateTime.Now }).ExecuteCommand();
            }
            var equip = db.Queryable<ProcessEquipmentEntity>().First(x => x.Number == "SJ-002" && !x.IsDeleted);
            if (equip == null)
            {
                equip = new ProcessEquipmentEntity { Id = Guid.NewGuid(), ProcessType = "SJ", Number = "SJ-002", Name = "注塑SJ-002", IsBound = true, IsEnabled = true, IsDeleted = false };
                db.Insertable(equip).ExecuteCommand();
            }
            var dev = db.Queryable<DeviceEntity>().First(x => x.DeviceCode == "DEV-SJ-UT3" && !x.IsDeleted);
            if (dev == null)
            {
                dev = new DeviceEntity { Id = Guid.NewGuid(), DeviceCode = "DEV-SJ-UT3", DeviceName = "设备3", ProcessType = "SJ", ProcessEquipId = equip.Id, TerminalIp = "127.0.0.3", MacAddress = "00-00-00-00-00-03", RegisteredAt = DateTime.Now, LastSeenAt = DateTime.Now, Status = "Online", IsEnabled = true, IsDeleted = false };
                db.Insertable(dev).ExecuteCommand();
            }
        }

        var createDto = new WorkOrderCreateDto
        {
            Code = "WO-UT-1",
            ScheduleTime = DateTime.Now.Date,
            ProductCode = "P1",
            ProductName = "Prod1",
            ProductModel = "MODEL-UT-1",
            MoldModel = "MOLD-UT-1",
            PlanQty = 10,
            Status = "Planned",
            DeviceCode = "DEV-SJ-UT3",
            Documents = new List<WorkOrderDocLinkDto>
            {
                new WorkOrderDocLinkDto{ DocumentId = GetDocumentId("UT-DOC-WO-1"), DocType = "SOP", VersionRequired = null }
            }
        };
    var client = _baseFactory.CreateAdminClient();
        var resp = await client.PostAsJsonAsync("/api/admin/workorders", createDto);
        resp.StatusCode.Should().Be(HttpStatusCode.Created);
        var woId = await resp.Content.ReadFromJsonAsync<Guid>();

        using var scope2 = _baseFactory.Services.CreateScope();
        var db2 = scope2.ServiceProvider.GetRequiredService<SqlSugarClient>();
        var links = db2.Queryable<WorkOrderDocumentEntity>().Where(x => x.WorkOrderId == woId && !x.IsDeleted).ToList();
        links.Count.Should().Be(1);
        links[0].VersionRequired.Should().Be("2"); // 默认填充文档 CurrentVersion

        Guid GetDocumentId(string code)
        {
            using var s = _baseFactory.Services.CreateScope();
            var db = s.ServiceProvider.GetRequiredService<SqlSugarClient>();
            return db.Queryable<DocumentEntity>().Where(d => d.Code == code && !d.IsDeleted).Select(d => d.Id).First();
        }
    }

    [Fact]
    public async Task Admin_WorkOrder_Create_Update_Delete_Should_Persist_For_SJ001()
    {
        var schedule = DateTime.Now.Date.AddDays(1);
        var code = $"WO-SJ001-{Guid.NewGuid():N}"[..18];

        var spy = _baseFactory.SpyNotifier;
        spy.Reset();

        using (var scope = _baseFactory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<SqlSugarClient>();
            var existing = db.Queryable<ProcessEquipmentEntity>().Where(x => x.Number == "SJ-001" && !x.IsDeleted).First();
            if (existing == null)
            {
                db.Insertable(new ProcessEquipmentEntity
                {
                    Id = Guid.NewGuid(),
                    ProcessType = "SJ",
                    Number = "SJ-001",
                    Name = "单元测试工序设备",
                    IsBound = true,
                    IsEnabled = true,
                    IsDeleted = false
                }).ExecuteCommand();
            }
        }

        var client = _baseFactory.CreateAdminClient();
        var createDto = new WorkOrderCreateDto
        {
            Code = code,
            ScheduleTime = schedule,
            ProductCode = "PC-SJ001",
            ProductName = "SJ001产品",
            ProductModel = "MODEL-SJ001",
            MoldModel = "MOLD-SJ001",
            PlanQty = 20,
            Status = "Planned",
            EquipmentNumber = "SJ-001",
            Remark = "unit-test create"
        };

        var createResp = await client.PostAsJsonAsync("/api/admin/workorders", createDto);
        createResp.StatusCode.Should().Be(HttpStatusCode.Created);
        var workOrderId = await createResp.Content.ReadFromJsonAsync<Guid>();
        workOrderId.Should().NotBe(Guid.Empty);

        var created = QueryWorkOrder(workOrderId);
        created.Should().NotBeNull();
        created!.Code.Should().Be(code);
        created.EquipmentNumber.Should().Be("SJ-001");
        created.PlanQty.Should().Be(20);
        created.ProducedQty.Should().Be(0);
        created.Status.Should().Be("Planned");
        created.CreatedBy.Should().Be("unit-test");
        created.IsDeleted.Should().BeFalse();
        spy.WorkOrdersByEquipment.Should().ContainSingle(e => e == "SJ-001");
        spy.DocsQueueByEquipment.Should().ContainSingle(e => e == "SJ-001");

        var updateDto = new WorkOrderUpdateDto
        {
            ScheduleTime = schedule.AddHours(8),
            PlanQty = 25,
            ProducedQty = 5,
            Status = "Producing",
            Remark = "unit-test update"
        };

        var updateResp = await client.PutAsJsonAsync($"/api/admin/workorders/{workOrderId}", updateDto);
        updateResp.StatusCode.Should().Be(HttpStatusCode.NoContent);

        var updated = QueryWorkOrder(workOrderId);
        updated.Should().NotBeNull();
        updated!.PlanQty.Should().Be(25);
        updated.ProducedQty.Should().Be(5);
        updated.Status.Should().Be("Producing");
        updated.Remark.Should().Be("unit-test update");
        updated.ScheduleTime.Should().BeCloseTo(updateDto.ScheduleTime!.Value, TimeSpan.FromSeconds(1));
        updated.UpdatedBy.Should().Be("unit-test");
        updated.IsDeleted.Should().BeFalse();
        spy.WorkOrdersByEquipment.Count(e => e == "SJ-001").Should().Be(2);
        spy.DocsQueueByEquipment.Count(e => e == "SJ-001").Should().Be(2);

        var deleteResp = await client.DeleteAsync($"/api/admin/workorders/{workOrderId}");
        deleteResp.StatusCode.Should().Be(HttpStatusCode.NoContent);

        var deleted = QueryWorkOrder(workOrderId);
        deleted.Should().NotBeNull();
        deleted!.IsDeleted.Should().BeTrue();
        deleted.UpdatedBy.Should().Be("unit-test");
        spy.WorkOrdersByEquipment.Count(e => e == "SJ-001").Should().Be(3);
        spy.DocsQueueByEquipment.Count(e => e == "SJ-001").Should().Be(2);

        foreach (var entry in spy.Events)
        {
            _output.WriteLine(entry);
        }

        WorkOrderEntity? QueryWorkOrder(Guid id)
        {
            using var scope = _baseFactory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<SqlSugarClient>();
            return db.Queryable<WorkOrderEntity>().Where(x => x.Id == id).First();
        }
    }

    [Fact]
    public async Task Admin_WorkOrder_PushData_Should_Trigger_Realtime_For_Equipment_And_Device()
    {
        var spy = _baseFactory.SpyNotifier;
        spy.Reset();

        var client = _baseFactory.CreateAdminClient();
        var response = await client.PostAsync("/api/admin/workorders/push-data/SJ-001/SJ-ESOP-DEVIC-0001", content: null);
        response.StatusCode.Should().Be(HttpStatusCode.NoContent);

        spy.WorkOrdersByEquipment.Should().ContainSingle(e => e == "SJ-001");
        spy.DocsQueueByEquipment.Should().ContainSingle(e => e == "SJ-001");
        spy.WorkOrdersByDevice.Should().ContainSingle(e => e == "SJ-ESOP-DEVIC-0001");
        spy.DocsQueueByDevice.Should().ContainSingle(e => e == "SJ-ESOP-DEVIC-0001");
        spy.Events.Should().BeEquivalentTo(new[]
        {
            "WorkOrdersByEquipment:SJ-001",
            "DocsQueueByEquipment:SJ-001",
            "WorkOrdersByDevice:SJ-ESOP-DEVIC-0001",
            "DocsQueueByDevice:SJ-ESOP-DEVIC-0001"
        });

        foreach (var evt in spy.Events)
        {
            _output.WriteLine(evt);
        }
    }

    [Fact]
    public async Task Promote_Document_DryRun_Should_Not_Change_Data()
    {
        using (var scope = _baseFactory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<SqlSugarClient>();
            // 基础文档 + 版本
            var doc = db.Queryable<DocumentEntity>().First(x => x.Code == "UT-PROMOTE-1" && !x.IsDeleted);
            if (doc == null)
            {
                doc = new DocumentEntity { Id = Guid.NewGuid(), DocType = "SOP", Code = "UT-PROMOTE-1", Name = "PromoteDoc", CurrentVersion = "1", IsEnabled = true, IsDeleted = false, CreatedAt = DateTime.Now };
                db.Insertable(doc).ExecuteCommand();
                db.Insertable(new DocumentVersionEntity { Id = Guid.NewGuid(), DocumentId = doc.Id, Version = "1", Sha256 = new string('d',64), FilePath = "/content/docs/SOP/UT-PROMOTE-1_v1.pdf", FileSize = 100, ETag = "etag-d", CreatedAt=DateTime.Now, IsDeleted=false }).ExecuteCommand();
                db.Insertable(new DocumentVersionEntity { Id = Guid.NewGuid(), DocumentId = doc.Id, Version = "2", Sha256 = new string('e',64), FilePath = "/content/docs/SOP/UT-PROMOTE-1_v2.pdf", FileSize = 120, ETag = "etag-e", CreatedAt=DateTime.Now, IsDeleted=false }).ExecuteCommand();
            }
            // 设备 & 工单（Planned）
            var equip = db.Queryable<ProcessEquipmentEntity>().First(x => x.Number == "SJ-003" && !x.IsDeleted) ?? new ProcessEquipmentEntity { Id = Guid.NewGuid(), ProcessType = "SJ", Number = "SJ-003", Name = "注塑SJ-003", IsBound = true, IsEnabled = true, IsDeleted = false };
            if (equip.Id != Guid.Empty && db.Queryable<ProcessEquipmentEntity>().InSingle(equip.Id) == null) db.Insertable(equip).ExecuteCommand();
            var dev = db.Queryable<DeviceEntity>().First(x => x.DeviceCode == "DEV-SJ-UT4" && !x.IsDeleted) ?? new DeviceEntity { Id = Guid.NewGuid(), DeviceCode = "DEV-SJ-UT4", DeviceName = "设备4", ProcessType = "SJ", ProcessEquipId = equip.Id, TerminalIp = "127.0.0.4", MacAddress = "00-00-00-00-00-04", RegisteredAt = DateTime.Now, LastSeenAt = DateTime.Now, Status = "Online", IsEnabled = true, IsDeleted = false };
            if (dev.Id != Guid.Empty && db.Queryable<DeviceEntity>().InSingle(dev.Id) == null) db.Insertable(dev).ExecuteCommand();
            var woId = Guid.NewGuid();
            db.Insertable(new WorkOrderEntity { Id = woId, Code = "WO-PROMOTE-1", ScheduleTime = DateTime.Today, ProductCode = "P2", ProductName = "Prod2", ProductModel = "MODEL-PROMOTE-1", MoldModel = "MOLD-PROMOTE-1", PlanQty = 5, ProducedQty = 0, Status = "Planned", EquipmentNumber = equip.Number, IsEnabled = true, IsDeleted = false, CreatedAt = DateTime.Now }).ExecuteCommand();
            db.Insertable(new WorkOrderDocumentEntity { WorkOrderId = woId, DocumentId = doc.Id, DocType = doc.DocType, VersionRequired = null, IsDeleted = false, CreatedAt = DateTime.Now }).ExecuteCommand();
        }

    var client = _baseFactory.CreateAdminClient();
        var docId = await GetDocId("UT-PROMOTE-1");
        var resp = await client.PostAsJsonAsync($"/api/admin/documents/{docId}/promote", new DocumentPromoteRequest { NewVersion = "2", DryRun = true, UpdateUnstartedOnly = true });
        resp.StatusCode.Should().Be(HttpStatusCode.OK);
        var result = await resp.Content.ReadFromJsonAsync<DocumentPromoteResponse>();
        result!.UpdatedWorkOrderDocuments.Should().BeGreaterThan(0);
        result.NewCurrentVersion.Should().Be("1"); // dry-run 不改当前版本

        // 验证数据库未变
        using (var scope = _baseFactory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<SqlSugarClient>();
            var doc = db.Queryable<DocumentEntity>().First(x => x.Code == "UT-PROMOTE-1" && !x.IsDeleted);
            doc.CurrentVersion.Should().Be("1");
            var rel = db.Queryable<WorkOrderDocumentEntity>().Where(r => r.DocumentId == doc.Id).First();
            rel.VersionRequired.Should().BeNull(); // 未被填充
            db.Queryable<WorkOrderVersionEntity>().Where(v => v.DocumentId == doc.Id).Count().Should().Be(0);
        }
    }

    [Fact]
    public async Task Promote_Document_Should_Update_Planned_WorkOrders_And_Write_History()
    {
        Guid docId;
        using (var scope = _baseFactory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<SqlSugarClient>();
            var doc = db.Queryable<DocumentEntity>().First(x => x.Code == "UT-PROMOTE-2" && !x.IsDeleted);
            if (doc == null)
            {
                doc = new DocumentEntity { Id = Guid.NewGuid(), DocType = "SOP", Code = "UT-PROMOTE-2", Name = "PromoteDoc2", CurrentVersion = "1", IsEnabled = true, IsDeleted = false, CreatedAt = DateTime.Now };
                db.Insertable(doc).ExecuteCommand();
                db.Insertable(new DocumentVersionEntity { Id = Guid.NewGuid(), DocumentId = doc.Id, Version = "1", Sha256 = new string('f',64), FilePath = "/content/docs/SOP/UT-PROMOTE-2_v1.pdf", FileSize = 111, ETag = "etag-f", CreatedAt=DateTime.Now, IsDeleted=false }).ExecuteCommand();
                db.Insertable(new DocumentVersionEntity { Id = Guid.NewGuid(), DocumentId = doc.Id, Version = "2", Sha256 = new string('g',64), FilePath = "/content/docs/SOP/UT-PROMOTE-2_v2.pdf", FileSize = 222, ETag = "etag-g", CreatedAt=DateTime.Now, IsDeleted=false }).ExecuteCommand();
            }
            docId = doc.Id;
            var equip = db.Queryable<ProcessEquipmentEntity>().First(x => x.Number == "SJ-004" && !x.IsDeleted) ?? new ProcessEquipmentEntity { Id = Guid.NewGuid(), ProcessType = "SJ", Number = "SJ-004", Name = "注塑SJ-004", IsBound = true, IsEnabled = true, IsDeleted = false };
            if (db.Queryable<ProcessEquipmentEntity>().InSingle(equip.Id) == null) db.Insertable(equip).ExecuteCommand();
            var woPlanned = Guid.NewGuid();
            var woRunning = Guid.NewGuid();
            db.Insertable(new WorkOrderEntity { Id = woPlanned, Code = "WO-PROMOTE-P", ScheduleTime = DateTime.Today, ProductCode = "P3", ProductName = "Prod3", ProductModel = "MODEL-PROMOTE-P", MoldModel = "MOLD-PROMOTE-P", PlanQty = 1, ProducedQty = 0, Status = "Planned", EquipmentNumber = equip.Number, IsEnabled = true, IsDeleted = false, CreatedAt = DateTime.Now }).ExecuteCommand();
            db.Insertable(new WorkOrderEntity { Id = woRunning, Code = "WO-PROMOTE-R", ScheduleTime = DateTime.Today, ProductCode = "P4", ProductName = "Prod4", ProductModel = "MODEL-PROMOTE-R", MoldModel = "MOLD-PROMOTE-R", PlanQty = 1, ProducedQty = 0, Status = "Producing", EquipmentNumber = equip.Number, IsEnabled = true, IsDeleted = false, CreatedAt = DateTime.Now }).ExecuteCommand();
            db.Insertable(new WorkOrderDocumentEntity { WorkOrderId = woPlanned, DocumentId = docId, DocType = "SOP", VersionRequired = null, IsDeleted = false, CreatedAt = DateTime.Now }).ExecuteCommand();
            db.Insertable(new WorkOrderDocumentEntity { WorkOrderId = woRunning, DocumentId = docId, DocType = "SOP", VersionRequired = null, IsDeleted = false, CreatedAt = DateTime.Now }).ExecuteCommand();
        }

    var client = _baseFactory.CreateAdminClient();
        var resp = await client.PostAsJsonAsync($"/api/admin/documents/{docId}/promote", new DocumentPromoteRequest { NewVersion = "2", DryRun = false, UpdateUnstartedOnly = true, Reason = "Upgrade" });
        resp.StatusCode.Should().Be(HttpStatusCode.OK);
        var result = await resp.Content.ReadFromJsonAsync<DocumentPromoteResponse>();
        result!.UpdatedWorkOrderDocuments.Should().Be(1);
        result.OldCurrentVersion.Should().Be("1");
        result.NewCurrentVersion.Should().Be("2");

        using (var scope2 = _baseFactory.Services.CreateScope())
        {
            var db = scope2.ServiceProvider.GetRequiredService<SqlSugarClient>();
            var doc = db.Queryable<DocumentEntity>().InSingle(docId);
            doc.CurrentVersion.Should().Be("2");
            var rels = db.Queryable<WorkOrderDocumentEntity>().Where(r => r.DocumentId == docId).ToList();
            rels.Single(r => r.VersionRequired == "2").Should().NotBeNull();
            rels.Single(r => r.VersionRequired == null && r.WorkOrderId != Guid.Empty && r.WorkOrderId != rels.First(x=>x.VersionRequired=="2").WorkOrderId).Should().NotBeNull();
            var history = db.Queryable<WorkOrderVersionEntity>().Where(v => v.DocumentId == docId).ToList();
            history.Count.Should().Be(1);
            history[0].OldVersion.Should().BeNull();
            history[0].NewVersion.Should().Be("2");
        }
    }

    private void SeedJobsForSj001(IServiceProvider sp)
    {
        var db = sp.GetRequiredService<SqlSugarClient>();
        // 基础主数据
        if (db.Queryable<ProcessTypeEntity>().Where(x => x.Code == "SJ").Count() == 0)
            db.Insertable(new ProcessTypeEntity { Code = "SJ", Name = "塑胶", IsEnabled = true, IsDeleted = false }).ExecuteCommand();

        var equip = db.Queryable<ProcessEquipmentEntity>().First(x => x.Number == "SJ-001" && !x.IsDeleted);
        if (equip == null)
        {
            equip = new ProcessEquipmentEntity { Id = Guid.NewGuid(), ProcessType = "SJ", Number = "SJ-001", Name = "注塑SJ-001", IsBound = true, IsEnabled = true, IsDeleted = false };
            db.Insertable(equip).ExecuteCommand();
        }

        var dev = db.Queryable<DeviceEntity>().First(x => x.DeviceCode == "DEV-SJ-UT2" && !x.IsDeleted);
        if (dev == null)
        {
            dev = new DeviceEntity
            {
                Id = Guid.NewGuid(), DeviceCode = "DEV-SJ-UT2", DeviceName = "Admin测试设备",
                ProcessType = "SJ", ProcessEquipId = equip.Id,
                TerminalIp = "127.0.0.2", MacAddress = "00-00-00-00-00-02",
                RegisteredAt = DateTime.Now, LastSeenAt = DateTime.Now, Status = "Online", IsEnabled = true, IsDeleted = false
            };
            db.Insertable(dev).ExecuteCommand();
        }

        var doc = db.Queryable<DocumentEntity>().First(x => x.Code == "UT-SJ001-ADMIN" && !x.IsDeleted);
        if (doc == null)
        {
            doc = new DocumentEntity { Id = Guid.NewGuid(), DocType = "SOP", Code = "UT-SJ001-ADMIN", Name = "AdminSOP", CurrentVersion = "1", IsEnabled = true, IsDeleted = false };
            db.Insertable(doc).ExecuteCommand();
        }
        if (db.Queryable<DocumentVersionEntity>().First(x => x.DocumentId == doc.Id && x.Version == "1" && !x.IsDeleted) == null)
            db.Insertable(new DocumentVersionEntity
            {
                Id = Guid.NewGuid(), DocumentId = doc.Id, Version = "1", Sha256 = new string('a', 64),
                FilePath = "/content/docs/SOP/admin-ut-v1.pdf", FileSize = 2048, ETag = "etag-admin", IsDeleted = false
            }).ExecuteCommand();

        // 两个 Job：1 Failed + 1 Pending
        if (db.Queryable<SyncJobEntity>().Where(j => j.EquipmentNumber == "SJ-001" && !j.IsDeleted).Count() == 0)
        {
            var j1 = new SyncJobEntity
            {
                Source = "FTP", Path = "/content/docs/SOP/admin-ut-v1.pdf", Action = "Create", Status = "Failed", Attempts = 1,
                EquipmentNumber = "SJ-001", DocumentId = doc.Id, Version = "1", LastError = "network", CreatedAt = DateTime.Now.AddMinutes(-20)
            };
            var j2 = new SyncJobEntity
            {
                Source = "FTP", Path = "/content/docs/SOP/admin-ut-v1.pdf", Action = "Update", Status = "Pending", Attempts = 0,
                EquipmentNumber = "SJ-001", DocumentId = doc.Id, Version = "1", LastError = "", CreatedAt = DateTime.Now.AddMinutes(-10)
            };
            db.Insertable(new[] { j1, j2 }).ExecuteCommand();
            db.Insertable(new SyncLogEntity { JobId = j1.Id, Level = "Error", Message = "failed 0%", Data = "0", CreatedAt = DateTime.Now.AddMinutes(-19) }).ExecuteCommand();
        }
    }

    [Fact]
    public async Task Admin_List_Filter_By_EquipmentNumber_SJ001()
    {
        using var scope = _baseFactory.Services.CreateScope();
        SeedJobsForSj001(scope.ServiceProvider);

    var client = _baseFactory.CreateAdminClient();
        var resp = await client.GetAsync("/api/admin/syncjobs/list?equipmentNumber=SJ-001&pageIndex=1&pageSize=5");
        resp.StatusCode.Should().Be(HttpStatusCode.OK);
    var page = await resp.Content.ReadFromJsonAsync<PagedResult<SyncJobListItemDto>>();
    page.Should().NotBeNull();
    page!.Total.Should().BeGreaterThan(0);
    page.Items.Count.Should().BeGreaterThan(0);
    page.Items.All(it => it.EquipmentNumber == "SJ-001").Should().BeTrue();
    }

    [Fact]
    public async Task Admin_Retry_Batch_By_EquipmentNumber_Should_Set_Pending_And_Log()
    {
        using var scope = _baseFactory.Services.CreateScope();
        var sp = scope.ServiceProvider;
        SeedJobsForSj001(sp);
        var db = sp.GetRequiredService<SqlSugarClient>();

        var beforeFailed = db.Queryable<SyncJobEntity>().Where(j => j.EquipmentNumber == "SJ-001" && j.Status == "Failed" && !j.IsDeleted).ToList();
        beforeFailed.Count.Should().BeGreaterThan(0);

    var client = _baseFactory.CreateAdminClient();
    var resp = await client.PostAsync("/api/admin/syncjobs/retry/batch?equipmentNumber=SJ-001&statuses=Failed", content: null);
    resp.StatusCode.Should().Be(HttpStatusCode.OK);
    var body = await resp.Content.ReadFromJsonAsync<System.Text.Json.JsonElement>();
    body.TryGetProperty("affected", out var affectedEl).Should().BeTrue();
    affectedEl.GetInt32().Should().BeGreaterThan(0);

        var ids = beforeFailed.Select(x => x.Id).ToList();
        var after = db.Queryable<SyncJobEntity>().Where(j => ids.Contains(j.Id)).ToList();
        after.All(j => j.Status == "Pending").Should().BeTrue();
        var logs = db.Queryable<SyncLogEntity>().Where(l => ids.Contains(l.JobId)).ToList();
        logs.Any(l => l.Message.Contains("retry requested")).Should().BeTrue();
    }

    [Fact]
    public async Task Migrations_Should_Log_Validation_Report_Applied()
    {
        // 单独启用迁移的工厂实例
        var factory = _baseFactory.WithWebHostBuilder(b =>
        {
            b.ConfigureAppConfiguration((ctx, conf) =>
            {
                var uniqueDb = $"EsopMigrTest_{Guid.NewGuid():N}";
                var dict = new Dictionary<string, string?>
                {
                    ["Esop:Migrations:Enabled"] = "true",
                    ["Esop:Migrations:ContinueOnError"] = "true",
                    ["Esop:UseMockData"] = "true",
                    ["Esop:Ftp:Enabled"] = "false",
                    ["ConnectionStrings:SqlServer"] = $"Server=(localdb)\\mssqllocaldb;Database={uniqueDb};Trusted_Connection=True;"
                };
                conf.AddInMemoryCollection(dict);
            });
            b.ConfigureServices(services =>
            {
                // 在迁移测试中彻底移除所有后台 HostedService，避免噪音与对真实 SWESOP 的访问
                var hosted = services.Where(d => d.ServiceType == typeof(IHostedService)).ToList();
                foreach (var d in hosted) services.Remove(d);
            });
        });

        var client = factory.CreateClient();
        // 触发应用启动（迁移在 Program.cs 启动时执行），这里随便请求一个端点确保完成
        var ping = await client.GetAsync("/api/health"); // 触发应用启动
        // 容忍 200 或 404；关键是应用已启动

        // 直接到数据库校验 __SchemaVersions 中是否记录了目标脚本，避免读取历史日志带来的干扰
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<SqlSugar.SqlSugarClient>();
        var target = "20251106_0013_validate_equipment_backfill.sql";
        var found = false;
        for (int i = 0; i < 20; i++) // 最长轮询约 5 秒（20 x 250ms）
        {
            var cnt = db.Ado.GetInt("SELECT COUNT(1) FROM dbo.__SchemaVersions WHERE FileName=@name", new { name = target });
            if (cnt > 0) { found = true; break; }
            await Task.Delay(250);
        }
        found.Should().BeTrue("迁移脚本应已标记为已应用：{0}", target);
    }

    private async Task<Guid> GetDocId(string code)
    {
        using var scope = _baseFactory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<SqlSugarClient>();
        var id = await db.Queryable<DocumentEntity>()
            .Where(d => d.Code == code && !d.IsDeleted)
            .Select(d => d.Id)
            .FirstAsync();
        return id;
    }
}
