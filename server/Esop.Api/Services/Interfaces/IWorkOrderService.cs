using Esop.Api.Models.Dtos;

namespace Esop.Api.Services.Interfaces;

/// <summary>
/// 工单服务接口，提供工单查询功能。
/// 支持 Mock 模式与数据库模式。
/// </summary>
public interface IWorkOrderService
{
    /// <summary>
    /// 异步获取指定设备的待处理工单列表（包括工单状态、处理进度等）。
    /// <param name="deviceCode">设备编码</param>
    /// <returns>工单列表及其当前的处理状态集合</returns>
    /// </summary>

    Task<List<WorkOrderDto>> GetTodayWorkOrdersAsync(string deviceCode);
}
