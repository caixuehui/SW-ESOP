namespace Esop.Api.Models.Dtos;

/// <summary>
/// 工序类型 DTO。
/// </summary>
public class ProcessTypeDto
{
    /// <summary>
    /// 工序类型代码，例如 SJ/HJ/DPH 等
    /// </summary>
    public string Code { get; set; } = string.Empty;
    /// <summary>
    /// 工序类型名称，例如 塑胶/焊接/动平衡 等
    /// </summary>
    public string Name { get; set; } = string.Empty;
}

/// <summary>
/// 工序设备 DTO。
/// </summary>
public class ProcessEquipmentDto
{
    /// <summary>
    /// 工序设备 ID，主键。
    /// </summary>  
    public string Id { get; set; } = default!;
    /// <summary>
    /// 设备编号，例如 SJ001 等
    /// </summary>
    public string Code { get; set; } = default!;
    /// <summary>
    /// 设备名称，例如 生产设备 等
    /// </summary>
    public string Name { get; set; } = default!;
    /// <summary>
    /// 是否绑定，例如 是否已绑定到该工序 等
    /// </summary>
    public bool IsBound { get; set; }
}
