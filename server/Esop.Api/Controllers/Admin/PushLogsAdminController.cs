using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Esop.Api.Models.Dtos.Admin;
using Esop.Api.Models.Dtos.Common;
using Esop.Api.Models.Entities;
using Esop.Api.Services.Interfaces;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;

namespace Esop.Api.Controllers.Admin;

[ApiController]
[Route("api/admin/pushlogs")]
public class PushLogsAdminController : ControllerBase
{
    private readonly IPushLogService _pushLogService;
    private readonly IRealtimeNotifier _realtimeNotifier;
    private readonly ILogger<PushLogsAdminController> _logger;

    public PushLogsAdminController(IPushLogService pushLogService, IRealtimeNotifier realtimeNotifier, ILogger<PushLogsAdminController> logger)
    {
        _pushLogService = pushLogService;
        _realtimeNotifier = realtimeNotifier;
        _logger = logger;
    }
      /// <summary>
      /// 查询推送日志（分页）
      /// </summary>
      /// <param name="queryDto">查询参数</param>
      /// <param name="cancellationToken">取消令牌</param>
      /// <returns></returns>
    [HttpGet]
    public async Task<ActionResult<PagedResult<PushLogAdminItem>>> Get([FromQuery] PushLogsQueryDto queryDto, CancellationToken cancellationToken)
    {
        var query = queryDto?.ToQuery() ?? new PushLogQuery();
        var result = await _pushLogService.QueryAsync(query, cancellationToken);
        var dto = PagedResult<PushLogAdminItem>.From(
            result.Total,
            result.PageIndex,
            result.PageSize,
            result.Items.Select(Map).ToList());
        return Ok(dto);
    }
    /// <summary>
    /// 确认推送日志为已读
    /// </summary>
    /// <param name="id">推送日志ID</param>
    /// <param name="cancellationToken">取消令牌</param>
    /// <returns></returns>
    [HttpPost("{id:guid}/ack")]
    public async Task<ActionResult<PushLogAdminItem>> Acknowledge(Guid id, CancellationToken cancellationToken)
    {
        await _pushLogService.AcknowledgeAsync(id, User?.Identity?.Name, cancellationToken);
        var entity = await _pushLogService.GetAsync(id, cancellationToken);
        if (entity == null) return NotFound();
        return Ok(Map(entity));
    }
   /// <summary>
   /// 重放推送日志
   /// </summary>
   /// <param name="id">推送日志ID</param>
   /// <param name="cancellationToken">取消令牌</param>
   /// <returns></returns>
    [HttpPost("{id:guid}/replay")]
    public async Task<ActionResult<PushReplaySummaryDto>> Replay(Guid id, CancellationToken cancellationToken)
    {
        try
        {
            var request = await _pushLogService.ReplayAsync(id, User?.Identity?.Name, cancellationToken);
            await _realtimeNotifier.ReplayAsync(request, cancellationToken);

            var summary = new PushReplaySummaryDto
            {
                SourceLogId = request.OriginalLog.Id,
                CorrelationId = request.Context.CorrelationId,
                DeviceCode = request.OriginalLog.DeviceCode,
                EquipmentNumber = request.OriginalLog.EquipmentNumber,
                TriggerType = request.Context.TriggerType,
                TriggeredBy = request.Context.TriggeredBy
            };

            return Accepted(summary);
        }
        catch (InvalidOperationException ex)
        {
            _logger.LogWarning(ex, "重放推送失败: {LogId}", id);
            return BadRequest(new { message = ex.Message });
        }
    }

    private static PushLogAdminItem Map(PushLogEntity entity) => new()
    {
        Id = entity.Id,
        DeviceCode = entity.DeviceCode,
        EquipmentNumber = entity.EquipmentNumber,
        EventName = entity.EventName,
        Channel = entity.Channel,
        Status = entity.Status,
        ErrorReason = entity.ErrorReason,
        AttemptCount = entity.AttemptCount,
        TriggerType = entity.TriggerType,
        TriggeredBy = entity.TriggeredBy,
        TriggeredAt = entity.TriggeredAt,
        CompletedAt = entity.CompletedAt,
        CorrelationId = entity.CorrelationId,
        ParentId = entity.ParentId,
        PayloadSize = entity.PayloadSize
    };
}
