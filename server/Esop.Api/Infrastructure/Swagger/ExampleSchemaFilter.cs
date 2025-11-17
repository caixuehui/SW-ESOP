using Microsoft.OpenApi.Any;
using Microsoft.OpenApi.Models;
using Swashbuckle.AspNetCore.SwaggerGen;
using Esop.Api.Models.Dtos.Admin;
using Esop.Api.Models.Dtos.Common;
using Esop.Api.Models.Dtos;

namespace Esop.Api.Infrastructure.Swagger;

/// <summary>
/// 为特定 DTO 提供示例数据，用于 Swagger 文档展示
/// </summary>
public class ExampleSchemaFilter : ISchemaFilter
{
    public void Apply(OpenApiSchema schema, SchemaFilterContext context)
    {
        var t = context.Type;
    if (t == typeof(SyncJobListItemDto))
        {
            schema.Example = new OpenApiObject
            {
                ["id"] = new OpenApiLong(123),
                ["source"] = new OpenApiString("LOCAL"),
                ["path"] = new OpenApiString("/SOP/SJ/ABC-001_v1.pdf"),
                ["action"] = new OpenApiString("Create"),
                ["status"] = new OpenApiString("Done"),
                ["attempts"] = new OpenApiInteger(1),
                ["lastError"] = new OpenApiString(string.Empty),
                ["deviceCode"] = new OpenApiString("SJ-ESOP-DEVIC-0003"),
                ["documentId"] = new OpenApiString("00000000-0000-0000-0000-000000000000"),
                ["docType"] = new OpenApiString("SOP"),
                ["docCode"] = new OpenApiString("ABC-001"),
                ["version"] = new OpenApiInteger(1),
                ["createdAt"] = new OpenApiString("2025-11-03T07:40:10Z"),
                ["updatedAt"] = new OpenApiString("2025-11-03T07:42:50Z"),
                ["eTag"] = new OpenApiString("5addd247...c08b"),
                ["sha256"] = new OpenApiString("5addd247...c08b"),
                ["remoteHash"] = new OpenApiString("MD5:d41d8cd98f00b204e9800998ecf8427e")
            };
        }
    else if (t == typeof(SyncJobDetailDto))
        {
            schema.Example = new OpenApiObject
            {
                ["id"] = new OpenApiLong(123),
                ["source"] = new OpenApiString("FTP"),
                ["path"] = new OpenApiString("/SOP/SJ/ABC-001_v1.pdf"),
                ["action"] = new OpenApiString("Create"),
                ["status"] = new OpenApiString("Done"),
                ["attempts"] = new OpenApiInteger(1),
                ["lastError"] = new OpenApiString(string.Empty),
                ["deviceCode"] = new OpenApiString("SJ-ESOP-DEVIC-0003"),
                ["documentId"] = new OpenApiString("00000000-0000-0000-0000-000000000000"),
                ["docType"] = new OpenApiString("SOP"),
                ["docCode"] = new OpenApiString("ABC-001"),
                ["version"] = new OpenApiInteger(1),
                ["createdAt"] = new OpenApiString("2025-11-03T07:40:10Z"),
                ["updatedAt"] = new OpenApiString("2025-11-03T07:42:50Z"),
                ["eTag"] = new OpenApiString("5addd247...c08b"),
                ["sha256"] = new OpenApiString("5addd247...c08b"),
                ["remoteHash"] = new OpenApiString("MD5:d41d8cd98f00b204e9800998ecf8427e"),
                ["fileSize"] = new OpenApiLong(1234567)
            };
        }
        else if (t.IsGenericType && t.GetGenericTypeDefinition() == typeof(PagedResult<>))
        {
            var arg = t.GetGenericArguments()[0];
            if (arg == typeof(SyncJobListItemDto))
            {
                schema.Example = new OpenApiObject
                {
                    ["total"] = new OpenApiInteger(42),
                    ["pageIndex"] = new OpenApiInteger(1),
                    ["pageSize"] = new OpenApiInteger(20),
                    ["items"] = new OpenApiArray
                    {
                        new OpenApiObject
                        {
                            ["id"] = new OpenApiLong(34),
                            ["source"] = new OpenApiString("LOCAL"),
                            ["path"] = new OpenApiString("/SOP/SJ/ABC-001_v1.pdf"),
                            ["action"] = new OpenApiString("Create"),
                            ["status"] = new OpenApiString("Done"),
                            ["attempts"] = new OpenApiInteger(1),
                            ["lastError"] = new OpenApiString(string.Empty),
                            ["deviceCode"] = new OpenApiString("SJ-ESOP-DEVIC-0003"),
                            ["documentId"] = new OpenApiString("00000000-0000-0000-0000-000000000000"),
                            ["docType"] = new OpenApiString("SOP"),
                            ["docCode"] = new OpenApiString("ABC-001"),
                            ["version"] = new OpenApiInteger(1),
                            ["createdAt"] = new OpenApiString("2025-11-03T07:40:10Z"),
                            ["updatedAt"] = new OpenApiString("2025-11-03T07:42:50Z"),
                            ["eTag"] = new OpenApiString("5addd247...c08b"),
                            ["sha256"] = new OpenApiString("5addd247...c08b"),
                            ["remoteHash"] = new OpenApiString("MD5:d41d8cd98f00b204e9800998ecf8427e")
                        }
                    }
                };
            }
        }
        else if (t == typeof(DocQueueItemDto))
        {
            schema.Example = new OpenApiObject
            {
                ["id"] = new OpenApiString("ver-abc001-v1"),
                ["jobId"] = new OpenApiString("123"),
                ["name"] = new OpenApiString("ABC-001_v1.pdf"),
                ["url"] = new OpenApiString("/content/docs/SOP/SJ/ABC-001_v1.pdf"),
                ["type"] = new OpenApiString("SOP"),
                ["status"] = new OpenApiString("downloading"),
                ["progress"] = new OpenApiInteger(65),
                ["sizeKb"] = new OpenApiLong(20480),
                ["cached"] = new OpenApiBoolean(false),
                ["createdAt"] = new OpenApiString("2025-11-03T07:40:10Z"),
                ["downloadedAt"] = new OpenApiNull(),
                ["failureReason"] = new OpenApiNull(),
                ["speedKBps"] = new OpenApiDouble(512.3),
                ["etaSeconds"] = new OpenApiInteger(40)
            };
        }
        else if (t == typeof(DeviceInfoDto))
        {
            schema.Example = new OpenApiObject
            {
                ["deviceCode"] = new OpenApiString("SJ-ESOP-DEVIC-0003"),
                ["deviceName"] = new OpenApiString("测试ESOP设备0003"),
                ["ip"] = new OpenApiString("192.168.1.23"),
                ["mac"] = new OpenApiString("00-1A-2B-3C-4D-5E"),
                ["processType"] = new OpenApiString("SJ"),
                ["processName"] = new OpenApiString("测试"),
                ["equipmentId"] = new OpenApiString("SJ-001"),
                ["equipmentCode"] = new OpenApiString("SJ-001"),
                ["equipmentName"] = new OpenApiString("测试设备0001"),
                ["registeredAt"] = new OpenApiString("2025-11-03T07:10:00Z")
            };
        }
        else if (t == typeof(DeviceSuggestDto))
        {
            schema.Example = new OpenApiObject
            {
                ["suggestedCode"] = new OpenApiString("SJ-ESOP-DEVIC-0004"),
                ["suggestedName"] = new OpenApiString("测试ESOP设备0004"),
                ["alreadyRegistered"] = new OpenApiBoolean(false)
            };
        }
        else if (t == typeof(RuleDto))
        {
            schema.Example = new OpenApiObject
            {
                ["id"] = new OpenApiNull(),
                ["name"] = new OpenApiString("SJ-SOP-测试规则"),
                ["priority"] = new OpenApiInteger(100),
                ["pattern"] = new OpenApiString(@"^/SOP/(?<device>[^/]+)/(?<code>[^_]+)_v(?<version>\d+)\.pdf$"),
                ["deviceGroup"] = new OpenApiString("device"),
                ["docTypeGroup"] = new OpenApiNull(),
                ["codeGroup"] = new OpenApiString("code"),
                ["versionGroup"] = new OpenApiString("version"),
                ["docType"] = new OpenApiString("SOP"),
                ["staticCode"] = new OpenApiNull(),
                ["staticVersion"] = new OpenApiNull(),
                ["effectiveStart"] = new OpenApiString("2025-11-01T00:00:00Z"),
                ["effectiveEnd"] = new OpenApiNull(),
                ["isEnabled"] = new OpenApiBoolean(true)
            };
        }
        else if (t == typeof(ToggleRequest))
        {
            schema.Example = new OpenApiObject
            {
                ["ids"] = new OpenApiArray { new OpenApiInteger(1), new OpenApiInteger(2) },
                ["isEnabled"] = new OpenApiBoolean(true)
            };
        }
        else if (t == typeof(PreviewRequest))
        {
            schema.Example = new OpenApiObject
            {
                ["path"] = new OpenApiString("/SOP/SJ/SJ-ESOP-DEVIC-0003/ABC-001_v1.pdf")
            };
        }
        else if (t == typeof(PreviewResponse))
        {
            schema.Example = new OpenApiObject
            {
                ["deviceCode"] = new OpenApiString("SJ-ESOP-DEVIC-0003"),
                ["docType"] = new OpenApiString("SOP"),
                ["code"] = new OpenApiString("ABC-001"),
                ["version"] = new OpenApiInteger(1)
            };
        }
        else if (t == typeof(DeviceBrief))
        {
            schema.Example = new OpenApiObject
            {
                ["id"] = new OpenApiString("00000000-0000-0000-0000-000000000000"),
                ["deviceCode"] = new OpenApiString("SJ-ESOP-DEVIC-0003"),
                ["deviceName"] = new OpenApiString("测试ESOP设备0003"),
                ["processType"] = new OpenApiString("SJ")
            };
        }
    }
}
