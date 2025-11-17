using System;
using System.Net.Http.Json;
using System.Linq;
using System.Net;
using Esop.Api.Models.Dtos;
using Esop.Api.Models.Entities;
using Esop.Api.Services.Interfaces;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using SqlSugar;
using Xunit;

namespace Esop.Api.Tests;

public class PromoteRealtimeTests : IClassFixture<CustomWebApplicationFactory>
{
    private readonly CustomWebApplicationFactory _factory;

    public PromoteRealtimeTests(CustomWebApplicationFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task Promote_Should_Push_Realtime_For_Affected_Equipment()
    {
        var spy = new SpyRealtimeNotifier();
        var factory = _factory.WithWebHostBuilder(b =>
        {
            b.ConfigureServices(services =>
            {
                var descriptor = services.FirstOrDefault(d => d.ServiceType == typeof(IRealtimeNotifier));
                if (descriptor != null)
                {
                    services.Remove(descriptor);
                }
                services.AddSingleton<IRealtimeNotifier>(_ => spy);
            });
        });

        const string docType = "SOP";
        const string code = "UT-REALTIME";
        const string equipNo = "SJ-900";
        var docId = Guid.NewGuid();

        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<SqlSugarClient>();
            var doc = new DocumentEntity
            {
                Id = docId,
                DocType = docType,
                Code = code,
                Name = "Realtime Doc",
                CurrentVersion = "V1.0.0",
                IsEnabled = true,
                IsDeleted = false,
                CreatedAt = DateTime.Now,
                CreatedBy = "tester",
                UpdatedAt = DateTime.Now,
                UpdatedBy = "tester"
            };
            db.Insertable(doc).ExecuteCommand();
            db.Insertable(new DocumentVersionEntity
            {
                Id = Guid.NewGuid(),
                DocumentId = doc.Id,
                Version = "V1.0.0",
                Sha256 = new string('a', 64),
                FilePath = "/content/docs/SOP/UT-REALTIME_V1.0.0.pdf",
                FileSize = 100,
                ETag = Guid.NewGuid().ToString("N"),
                CreatedAt = DateTime.Now,
                CreatedBy = "tester",
                IsDeleted = false
            }).ExecuteCommand();
            db.Insertable(new DocumentVersionEntity
            {
                Id = Guid.NewGuid(),
                DocumentId = doc.Id,
                Version = "V2.0.0",
                Sha256 = new string('b', 64),
                FilePath = "/content/docs/SOP/UT-REALTIME_V2.0.0.pdf",
                FileSize = 120,
                ETag = Guid.NewGuid().ToString("N"),
                CreatedAt = DateTime.Now,
                CreatedBy = "tester",
                IsDeleted = false
            }).ExecuteCommand();

            var wo = new WorkOrderEntity
            {
                Id = Guid.NewGuid(),
                Code = "WO-REALTIME",
                ScheduleTime = DateTime.Today,
                ProductCode = "PRD",
                ProductName = "Realtime Product",
                ProductModel = "RT-MODEL",
                MoldModel = "MOLD-RT",
                PlanQty = 1,
                ProducedQty = 0,
                Status = "Planned",
                EquipmentNumber = equipNo,
                IsEnabled = true,
                IsDeleted = false,
                CreatedAt = DateTime.Now,
                CreatedBy = "tester"
            };
            db.Insertable(wo).ExecuteCommand();
            db.Insertable(new WorkOrderDocumentEntity
            {
                WorkOrderId = wo.Id,
                DocumentId = doc.Id,
                DocType = docType,
                VersionRequired = "V1.0.0",
                IsDeleted = false,
                CreatedAt = DateTime.Now,
                CreatedBy = "tester"
            }).ExecuteCommand();
        }

        var client = factory.CreateAdminClient();
        var resp = await client.PostAsJsonAsync($"/api/admin/documents/{docId}/promote", new DocumentPromoteRequest
        {
            NewVersion = "V2.0.0",
            UpdateUnstartedOnly = true,
            DryRun = false,
            Reason = "Realtime push"
        });

        resp.StatusCode.Should().Be(HttpStatusCode.OK);

        spy.WorkOrdersByEquipment.Should().Contain(equipNo);
        spy.DocsQueueByEquipment.Should().Contain(equipNo);
    }

    [Fact]
    public async Task Promote_DryRun_Should_Not_Push_Realtime()
    {
        var spy = new SpyRealtimeNotifier();
        var factory = _factory.WithWebHostBuilder(b =>
        {
            b.ConfigureServices(services =>
            {
                var descriptor = services.FirstOrDefault(d => d.ServiceType == typeof(IRealtimeNotifier));
                if (descriptor != null)
                {
                    services.Remove(descriptor);
                }
                services.AddSingleton<IRealtimeNotifier>(_ => spy);
            });
        });

        const string docType = "SOP";
        const string code = "UT-REALTIME-DRY";
        const string equipNo = "SJ-901";
        var docId = Guid.NewGuid();

        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<SqlSugarClient>();
            var doc = new DocumentEntity
            {
                Id = docId,
                DocType = docType,
                Code = code,
                Name = "Realtime Dry",
                CurrentVersion = "V1.0.0",
                IsEnabled = true,
                IsDeleted = false,
                CreatedAt = DateTime.Now,
                CreatedBy = "tester",
                UpdatedAt = DateTime.Now,
                UpdatedBy = "tester"
            };
            db.Insertable(doc).ExecuteCommand();
            db.Insertable(new DocumentVersionEntity
            {
                Id = Guid.NewGuid(),
                DocumentId = doc.Id,
                Version = "V1.0.0",
                Sha256 = new string('a', 64),
                FilePath = "/content/docs/SOP/UT-REALTIME-DRY_V1.0.0.pdf",
                FileSize = 100,
                ETag = Guid.NewGuid().ToString("N"),
                CreatedAt = DateTime.Now,
                CreatedBy = "tester",
                IsDeleted = false
            }).ExecuteCommand();
            db.Insertable(new DocumentVersionEntity
            {
                Id = Guid.NewGuid(),
                DocumentId = doc.Id,
                Version = "V2.0.0",
                Sha256 = new string('b', 64),
                FilePath = "/content/docs/SOP/UT-REALTIME-DRY_V2.0.0.pdf",
                FileSize = 120,
                ETag = Guid.NewGuid().ToString("N"),
                CreatedAt = DateTime.Now,
                CreatedBy = "tester",
                IsDeleted = false
            }).ExecuteCommand();

            var wo = new WorkOrderEntity
            {
                Id = Guid.NewGuid(),
                Code = "WO-REALTIME-DRY",
                ScheduleTime = DateTime.Today,
                ProductCode = "PRD",
                ProductName = "Realtime Product",
                ProductModel = "RT-MODEL-DRY",
                MoldModel = "MOLD-DRY",
                PlanQty = 1,
                ProducedQty = 0,
                Status = "Planned",
                EquipmentNumber = equipNo,
                IsEnabled = true,
                IsDeleted = false,
                CreatedAt = DateTime.Now,
                CreatedBy = "tester"
            };
            db.Insertable(wo).ExecuteCommand();
            db.Insertable(new WorkOrderDocumentEntity
            {
                WorkOrderId = wo.Id,
                DocumentId = doc.Id,
                DocType = docType,
                VersionRequired = "V1.0.0",
                IsDeleted = false,
                CreatedAt = DateTime.Now,
                CreatedBy = "tester"
            }).ExecuteCommand();
        }

        var client = factory.CreateAdminClient();
        var resp = await client.PostAsJsonAsync($"/api/admin/documents/{docId}/promote", new DocumentPromoteRequest
        {
            NewVersion = "V2.0.0",
            UpdateUnstartedOnly = true,
            DryRun = true,
            Reason = "Realtime dry"
        });

        resp.StatusCode.Should().Be(HttpStatusCode.OK);

        spy.WorkOrdersByEquipment.Should().BeEmpty();
        spy.DocsQueueByEquipment.Should().BeEmpty();
    }
}
