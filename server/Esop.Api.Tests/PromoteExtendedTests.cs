using System.Net;
using System.Net.Http.Json;
using Esop.Api.Models.Dtos;
using Esop.Api.Models.Entities;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using SqlSugar;
using Xunit;

namespace Esop.Api.Tests;

public class PromoteExtendedTests : IClassFixture<CustomWebApplicationFactory>
{
    private readonly CustomWebApplicationFactory _baseFactory;

    public PromoteExtendedTests(CustomWebApplicationFactory baseFactory)
    {
        _baseFactory = baseFactory;
    }

    [Fact]
    public async Task Promote_Batch_DryRun_Should_Return_Correct_Aggregates_Without_Data_Change()
    {
        Guid docId;
        using (var scope = _baseFactory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<SqlSugarClient>();
            // 文档与版本 v1
            var doc = db.Queryable<DocumentEntity>().First(x => x.Code == "UT-BATCH-DRY-1" && !x.IsDeleted);
            if (doc == null)
            {
                doc = new DocumentEntity { Id = Guid.NewGuid(), DocType = "SOP", Code = "UT-BATCH-DRY-1", Name = "BatchDryDoc", CurrentVersion = "1", IsEnabled = true, IsDeleted = false, CreatedAt = DateTime.Now };
                db.Insertable(doc).ExecuteCommand();
                db.Insertable(new DocumentVersionEntity { Id = Guid.NewGuid(), DocumentId = doc.Id, Version = "1", Sha256 = new string('h',64), FilePath = "/content/docs/SOP/UT-BATCH-DRY-1_v1.pdf", FileSize = 123, ETag = "etag-h", CreatedAt = DateTime.Now, IsDeleted = false }).ExecuteCommand();
            }
            docId = doc.Id;
            // 两个工单：1 Planned(null) + 1 Producing(null)
            var woPlanned = Guid.NewGuid();
            var woProducing = Guid.NewGuid();
            db.Insertable(new WorkOrderEntity { Id = woPlanned, Code = "WO-BATCH-P", ScheduleTime = DateTime.Today, ProductCode = "PX", ProductName = "ProdX", ProductModel = "MODEL-BATCH-P", MoldModel = "MOLD-BATCH-P", PlanQty = 1, ProducedQty = 0, Status = "Planned", EquipmentNumber = "SJ-005", IsEnabled = true, IsDeleted = false, CreatedAt = DateTime.Now }).ExecuteCommand();
            db.Insertable(new WorkOrderEntity { Id = woProducing, Code = "WO-BATCH-R", ScheduleTime = DateTime.Today, ProductCode = "PY", ProductName = "ProdY", ProductModel = "MODEL-BATCH-R", MoldModel = "MOLD-BATCH-R", PlanQty = 1, ProducedQty = 0, Status = "Producing", EquipmentNumber = "SJ-005", IsEnabled = true, IsDeleted = false, CreatedAt = DateTime.Now }).ExecuteCommand();
            db.Insertable(new WorkOrderDocumentEntity { WorkOrderId = woPlanned, DocumentId = docId, DocType = "SOP", VersionRequired = null, IsDeleted = false, CreatedAt = DateTime.Now }).ExecuteCommand();
            db.Insertable(new WorkOrderDocumentEntity { WorkOrderId = woProducing, DocumentId = docId, DocType = "SOP", VersionRequired = null, IsDeleted = false, CreatedAt = DateTime.Now }).ExecuteCommand();
        }

    var client = _baseFactory.CreateAdminClient();
        var batchReq = new DocumentPromoteBatchRequest
        {
            DocumentIds = new() { docId },
            NewVersion = "2",
            UpdateUnstartedOnly = true,
            DryRun = true,
            Reason = "UT-DryRun",
            IncludeAll = false
        };
        var resp = await client.PostAsJsonAsync("/api/admin/documents/promote/batch", batchReq);
        resp.StatusCode.Should().Be(HttpStatusCode.OK);
        var res = await resp.Content.ReadFromJsonAsync<DocumentPromoteBatchResponse>();
        res.Should().NotBeNull();
        res!.Items.Count.Should().Be(1);
        var item = res.Items[0];
        item.DocumentId.Should().Be(docId.ToString());
        item.OldCurrentVersion.Should().Be("1");
        item.NewCurrentVersion.Should().Be("1"); // dry-run 不改变当前版本
        item.AffectedWorkOrders.Should().Be(1); // 仅 Planned
        item.UpdatedWorkOrderDocuments.Should().Be(1); // Planned 且 VersionRequired 为空
        item.SkippedByStatus.Should().Be(1); // Producing 被跳过
        item.SkippedByPinnedVersion.Should().Be(0);

        // 验证数据库未变
        using (var scope2 = _baseFactory.Services.CreateScope())
        {
            var db = scope2.ServiceProvider.GetRequiredService<SqlSugarClient>();
            var doc = db.Queryable<DocumentEntity>().InSingle(docId);
            doc.CurrentVersion.Should().Be("1");
            var rels = db.Queryable<WorkOrderDocumentEntity>().Where(r => r.DocumentId == docId).ToList();
            rels.Count.Should().Be(2);
            rels.Count(r => r.VersionRequired == null).Should().Be(2);
            db.Queryable<WorkOrderVersionEntity>().Where(v => v.DocumentId == docId).Count().Should().Be(0);
        }
    }
}
