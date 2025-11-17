namespace Esop.Api.Models.Dtos.Admin;

/// <summary>
/// 工序设备管理端列表项
/// </summary>
public class ProcessEquipmentAdminBrief
{
    public Guid Id { get; set; }
    public string ProcessType { get; set; } = string.Empty;
    public string Number { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public bool IsEnabled { get; set; }
    public bool IsBound { get; set; }
    public string? Remark { get; set; }
    public string? CreatedBy { get; set; }
    public DateTime? CreatedAt { get; set; }
    public string? UpdatedBy { get; set; }
    public DateTime? UpdatedAt { get; set; }
}

/// <summary>
/// 新建工序设备 DTO
/// </summary>
public class ProcessEquipmentCreateDto
{
    /// <summary>
    /// 工序类型（如 SJ/HJ/DPH）
    /// </summary>
    public string ProcessType { get; set; } = string.Empty;
    /// <summary>
    /// 唯一编号 Number
    /// </summary>
    public string Number { get; set; } = string.Empty;
    /// <summary>
    /// 名称
    /// </summary>
    public string Name { get; set; } = string.Empty;
    /// <summary>
    /// 是否启用
    /// </summary>
    public bool IsEnabled { get; set; } = true;
    /// <summary>
    /// 备注（可选，最大200）
    /// </summary>
    public string? Remark { get; set; }
}

/// <summary>
/// 更新设备 DTO（部分字段可选）
/// </summary>
public class ProcessEquipmentUpdateDto
{
    public string? ProcessType { get; set; }
    public string? Number { get; set; }
    public string? Name { get; set; }
    public bool? IsEnabled { get; set; }
    public string? Remark { get; set; }
}

/// <summary>
/// 批量删除请求
/// </summary>
public class IdsRequest
{
    public List<Guid> Ids { get; set; } = new();
}

/// <summary>
/// 绑定状态变更请求
/// </summary>
public class BindStateDto
{
    public bool IsBound { get; set; }
}
