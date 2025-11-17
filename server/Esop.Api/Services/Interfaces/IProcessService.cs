using Esop.Api.Models.Dtos;

namespace Esop.Api.Services.Interfaces;

/// <summary>
/// 工序类型服务接口，提供工序类型查询与设备查询功能。
/// 支持 Mock 模式与数据库模式。
/// </summary>
public interface IProcessService
{
    /// <summary>
    /// 异步获取所有工序类型（SJ/HJ/DPH）。
    /// <returns>流程类型 DTO 列表</returns>
    /// </summary>

    Task<List<ProcessTypeDto>> GetProcessTypesAsync();

    /// <summary>
    /// 异步获取指定工序类型的设备列表（未关联的工序设备）。
     /// <param name="processType">工序类型（SJ/HJ/DPH）</param>
    /// <returns>工序设备 DTO 列表</returns>
    /// </summary>
   
    Task<List<ProcessEquipmentDto>> GetEquipmentsAsync(string processType);
}
