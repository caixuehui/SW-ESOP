using System;
using System.Threading;
using System.Threading.Tasks;
using Esop.Api.Models.Entities;

namespace Esop.Api.Services.Interfaces;

/// <summary>
/// 推送失败告警服务。
/// </summary>
public interface IPushAlertService
{
    /// <summary>
    /// 推送失败时触发告警通知。
    /// </summary>
    Task NotifyFailureAsync(PushLogEntity log, Exception exception, CancellationToken cancellationToken = default);
}
