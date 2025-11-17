using Microsoft.OpenApi.Models;
using Swashbuckle.AspNetCore.SwaggerGen;

namespace Esop.Api.Infrastructure.Swagger;

/// <summary>
/// Admin 文档的标签顺序过滤器，确保标签顺序为 SyncJobs、SyncRules、Devices、WorkOrders、Documents，其他标签按字母顺序排列。
/// 仅在文档标题包含 "Admin" 时生效。
/// </summary>
public class AdminTagOrderDocumentFilter : IDocumentFilter
{
    public void Apply(OpenApiDocument swaggerDoc, DocumentFilterContext context)
    {
        if (swaggerDoc.Tags == null || swaggerDoc.Tags.Count == 0) return;
        var title = swaggerDoc.Info?.Title ?? string.Empty;
        if (!title.Contains("Admin", StringComparison.OrdinalIgnoreCase)) return;

        var desired = new[] { "SyncJobs", "SyncRules", "Devices", "WorkOrders", "Documents" };
        var map = swaggerDoc.Tags.ToDictionary(t => t.Name, t => t, StringComparer.OrdinalIgnoreCase);
        var ordered = new List<OpenApiTag>();
        foreach (var name in desired)
        {
            if (map.TryGetValue(name, out var tag))
            {
                ordered.Add(tag);
                map.Remove(name);
            }
        }
        foreach (var rest in map.Values.OrderBy(t => t.Name, StringComparer.OrdinalIgnoreCase))
        {
            ordered.Add(rest);
        }
        swaggerDoc.Tags = ordered;
    }
}
