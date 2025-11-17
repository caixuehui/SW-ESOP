using System;
using System.Threading;
using System.Threading.Tasks;
using Esop.Api.Models.Entities;
using Esop.Api.Services.Interfaces;
using Microsoft.Extensions.Logging;

namespace Esop.Api.Services.Impl;

/// <summary>
/// 基于日志的推送失败告警实现。
/// 目前简单记录告警日志，后续可扩展为企业微信/邮件通知。
/// </summary>
public class PushAlertService : IPushAlertService
{
    private readonly ILogger<PushAlertService> _logger;

    public PushAlertService(ILogger<PushAlertService> logger)
    {
        _logger = logger;
    }

    public Task NotifyFailureAsync(PushLogEntity log, Exception exception, CancellationToken cancellationToken = default)
    {
        _logger.LogWarning(exception,
            "推送失败告警：Event={EventName}, Channel={Channel}, Device={DeviceCode}, Equipment={EquipmentNumber}, LogId={LogId}",
            log.EventName,
            log.Channel,
            log.DeviceCode,
            log.EquipmentNumber,
            log.Id);
        return Task.CompletedTask;
    }
}
