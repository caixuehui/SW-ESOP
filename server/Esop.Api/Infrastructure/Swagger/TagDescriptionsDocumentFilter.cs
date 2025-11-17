using Microsoft.OpenApi.Models;
using Swashbuckle.AspNetCore.SwaggerGen;

namespace Esop.Api.Infrastructure.Swagger;

public class TagDescriptionsDocumentFilter : IDocumentFilter
{
    public void Apply(OpenApiDocument swaggerDoc, DocumentFilterContext context)
    {
        swaggerDoc.Tags ??= new List<OpenApiTag>();
        var tags = new Dictionary<string, string>
        {
            ["Admin"] = "管理/后台接口，包含 SyncJobs/SyncRules/Devices/WorkOrders 等相关接口",
            ["Documents"] = "文档相关的接口",
            ["Devices"] = "设备注册和查询接口",
            ["Process"] = "流程相关设备信息接口",
            ["WorkOrders"] = "工单接口",
            ["Logs"] = "日志查询接口",
            ["Health"] = "健康检查接口"
        };
        // 仅为当前文档实际使用到的标签添加描述
        var usedTagNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var path in swaggerDoc.Paths.Values)
        {
            foreach (var op in path.Operations.Values)
            {
                foreach (var tg in op.Tags) usedTagNames.Add(tg.Name);
            }
        }
        foreach (var kv in tags)
        {
            if (usedTagNames.Contains(kv.Key) && !swaggerDoc.Tags.Any(t => t.Name.Equals(kv.Key, StringComparison.OrdinalIgnoreCase)))
            {
                swaggerDoc.Tags.Add(new OpenApiTag { Name = kv.Key, Description = kv.Value });
            }
        }
    }
}
