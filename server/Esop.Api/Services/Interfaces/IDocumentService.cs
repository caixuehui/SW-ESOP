using Esop.Api.Models.Dtos;

namespace Esop.Api.Services.Interfaces;

/// <summary>
/// 文档队列服务接口，提供文档队列的查询功能。
/// </summary>
public interface IDocumentService
{
    /// <summary>
    /// 获取文档队列列表。
    /// - 指定 deviceCode 时，返回该设备对应的文档队列及其当前的处理状态，包括 ETA/失败原因等，方便前端展示为该设备找到的文档。
    /// - 未指定 deviceCode 时，返回所有设备的文档队列，最多返回 50 条记录。
    /// <param name="deviceCode">设备编码（可选）</param>
    /// <returns>文档队列列表及其当前的处理状态，方便前端展示为该设备找到的文档</returns>
    /// </summary>
    Task<List<DocQueueItemDto>> GetQueueAsync(string? deviceCode = null);
}
