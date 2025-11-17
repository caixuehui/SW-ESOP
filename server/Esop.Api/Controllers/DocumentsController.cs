using Esop.Api.Models.Dtos;
using Esop.Api.Models.Dtos.Common;
using Esop.Api.Services.Interfaces;
using Microsoft.AspNetCore.Mvc;
using SqlSugar;
using Esop.Api.Infrastructure.Resilience;

namespace Esop.Api.Controllers;

/// <summary>
/// 文档管理控制器。
/// </summary>
[ApiController]
[Route("api/[controller]")]
public class DocumentsController : ControllerBase
{
    private readonly IDocumentService _service;
    private readonly SqlSugarClient _db;

    public DocumentsController(IDocumentService service, SqlSugarClient db)
    {
        _service = service;
        _db = db;
    }

    /// <summary>
    /// 获取文档队列。
    /// 文档队列包含待处理的文档，根据设备类型分类，包括：
    /// - 视频文件：.mp4, .avi, .mov 等
    /// - 图片文件：.jpg, .jpeg, .png, .gif 等
    /// - 其他文件：.pdf, .docx, .xlsx, .pptx 等
    /// 文档队列按照设备类型分类，每个设备类型下的文档按照上传时间排序。
    /// <param name="deviceCode">可选的设备代码，用于筛选特定设备的文档队列。</param>
    /// <response code="200">DocsQueue 列表</response>
    /// <response code="400">校验失败：设备代码格式错误</response>
    /// <response code="404">设备不存在</response>
    /// </summary>
    [Resilience]
    [HttpGet("queue")]
    [ProducesResponseType(typeof(List<DocQueueItemDto>), StatusCodes.Status200OK)]
    [ResponseCache(Duration = 1)]
    public async Task<ActionResult<List<DocQueueItemDto>>> GetQueue([FromQuery] string? deviceCode = null)
        => await _service.GetQueueAsync(deviceCode);

    /// <summary>
    /// 分页获取文档队列。
    /// 文档队列包含待处理的文档，根据设备类型分类，包括：
    /// - 视频文件：.mp4, .avi, .mov 等
    /// - 图片文件：.jpg, .jpeg, .png, .gif 等
    /// - 其他文件：.pdf, .docx, .xlsx, .pptx 等
    /// 文档队列按照设备类型分类，每个设备类型下的文档按照上传时间排序。
    /// <param name="deviceCode">可选的设备代码，用于筛选特定设备的文档队列。</param>
    /// <param name="pageIndex">页码，从 1 开始，默认值为 1。</param>
    /// <param name="pageSize">每页数量，范围 1-200，默认值为 20。</param>
    /// <response code="200">PagedResult&lt;DocQueueItemDto&gt;</response>
    /// <response code="400">校验失败：设备代码格式错误</response>
    /// <response code="404">设备不存在</response>
    /// </summary>
    [Resilience]
    [HttpGet("queue/paged")]
    [ProducesResponseType(typeof(PagedResult<DocQueueItemDto>), StatusCodes.Status200OK)]
    [ResponseCache(Duration = 1)]
    public async Task<ActionResult<PagedResult<DocQueueItemDto>>> GetQueuePaged([FromQuery] string? deviceCode = null, [FromQuery] int pageIndex = 1, [FromQuery] int pageSize = 20)
    {
        pageIndex = Math.Max(1, pageIndex); pageSize = Math.Clamp(pageSize, 1, 200);
        var all = await _service.GetQueueAsync(deviceCode);
        var total = all.Count;
        var items = all.Skip((pageIndex - 1) * pageSize).Take(pageSize).ToList();
        return Ok(PagedResult<DocQueueItemDto>.From(total, pageIndex, pageSize, items));
    }

    /// <summary>
    /// 获取指定作业的文档队列日志。
    /// 文档队列日志包含文档处理过程中的事件记录，包括上传、处理、失败等状态。
    /// 日志按照时间倒序排序，每页最多返回 500 条记录。
    /// 支持分页查询，通过 skip/take 参数控制返回的日志范围。
    /// <param name="jobId">作业 Id</param>
    /// <param name="take">每页数量，范围 1-500，默认值为 100。</param>
    /// <param name="skip">跳过数量，默认值为 0。</param>
    /// </summary>
    [Resilience]
    [HttpGet("queue/logs")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> GetQueueLogs([FromQuery] long jobId, [FromQuery] int take = 100, [FromQuery] int skip = 0)
    {
        take = Math.Clamp(take, 1, 500); skip = Math.Max(0, skip);
        var logs = await _db.Queryable<Esop.Api.Models.Entities.SyncLogEntity>()
            .Where(l => !l.IsDeleted && l.JobId == jobId)
            .OrderBy(l => l.Id, OrderByType.Desc)
            .Skip(skip).Take(take)
            .Select(l => new { time = l.CreatedAt, level = l.Level, message = l.Message, data = l.Data })
            .ToListAsync();
        return Ok(new { items = logs, skip, take });
    }
}
