namespace Esop.Api.Models.Dtos.Admin;

/// <summary>
/// ESOP同步规则 Admin 管理 DTO
/// 用于 SyncRules 接口的增删改查操作
/// </summary>
public class RuleDto
{
    /// <summary>规则 Id，新增时可为空，修改时必填</summary>
    public long? Id { get; set; }
    /// <summary>同步规则名称，用于标识和描述同步规则</summary>
    public string Name { get; set; } = string.Empty;
    /// <summary>同步规则优先级，数值越大优先级越高，默认值为 100</summary>
    public int Priority { get; set; } = 100;
    /// <summary>
    /// 同步规则 Pattern，支持通配符和正则表达式，用于匹配同步路径
    /// - DeviceGroup / DocTypeGroup / CodeGroup / VersionGroup 分别对应设备组、文档类型组、代码组、版本组
    /// - 也可以使用 DocType / StaticCode / StaticVersion 作为静态筛选条件
    /// </summary>
    public string Pattern { get; set; } = string.Empty;
    /// <summary>设备组 Pattern，用于筛选设备</summary>
    public string? DeviceGroup { get; set; }
    /// <summary>文档类型组 Pattern，用于筛选文档类型</summary>
    public string? DocTypeGroup { get; set; }
    /// <summary>代码组 Pattern，用于筛选代码</summary>
    public string? CodeGroup { get; set; }
    /// <summary>版本组 Pattern，用于筛选版本</summary>
    public string? VersionGroup { get; set; }
    /// <summary>动态文档类型，用于动态筛选文档类型</summary>
    public string? DocType { get; set; }
    /// <summary>静态代码，用于静态筛选代码</summary>
    public string? StaticCode { get; set; }
    /// <summary>静态版本，用于静态筛选版本</summary>
    public string? StaticVersion { get; set; }
    /// <summary>生效开始时间，UTC 时间，用于指定规则生效的开始时间</summary>
    public DateTime? EffectiveStart { get; set; }
    /// <summary>生效结束时间，UTC 时间，用于指定规则生效的结束时间</summary>
    public DateTime? EffectiveEnd { get; set; }
    /// <summary>是否启用，默认值为 true</summary>
    public bool IsEnabled { get; set; } = true;
}

/// <summary>
/// 同步规则启用/禁用请求，用于批量修改同步规则的启用状态
/// </summary>
public class ToggleRequest
{
    /// <summary>要修改的规则 Id 列表</summary>
    public List<long> Ids { get; set; } = new();
    /// <summary>目标启用状态，true 表示启用，false 表示禁用</summary>
    public bool IsEnabled { get; set; }
}

/// <summary>
/// 同步规则预览请求，输入同步路径以获取对应的设备/文档类型/代码/版本信息
/// </summary>
/// <param name="Path">自定义路径，用于指定要预览的同步路径</param>
public record PreviewRequest(string Path);

/// <summary>
/// 同步规则预览响应，包含设备/文档类型/代码/版本信息
/// </summary>
/// <param name="DeviceCode">设备代码</param>
/// <param name="DocType">文档类型</param>
/// <param name="Code">代码</param>
/// <param name="Version">版本</param>
public record PreviewResponse(string? DeviceCode, string? DocType, string? Code, string? Version);

/// <summary>
/// 同步规则列表项 DTO，用于 Admin 管理界面展示同步规则信息
/// </summary>
public class RuleListItemDto
{
    public long Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public int Priority { get; set; } = 100;
    public string Pattern { get; set; } = string.Empty;
    public string? DeviceGroup { get; set; }
    public string? DocTypeGroup { get; set; }
    public string? CodeGroup { get; set; }
    public string? VersionGroup { get; set; }
    public string? DocType { get; set; }
    public string? StaticCode { get; set; }
    public string? StaticVersion { get; set; }
    public DateTime? EffectiveStart { get; set; }
    public DateTime? EffectiveEnd { get; set; }
    public bool IsEnabled { get; set; }
}
