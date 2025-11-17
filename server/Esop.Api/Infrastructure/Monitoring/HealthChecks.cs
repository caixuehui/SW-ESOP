using Microsoft.Extensions.Diagnostics.HealthChecks;
using SqlSugar;
using System.Net.Sockets;

namespace Esop.Api.Infrastructure.Monitoring;

/// <summary>
/// 数据库健康检查，用于验证数据库连接是否正常，执行简单查询以确保数据库响应。
/// </summary>
public class DbHealthCheck : IHealthCheck
{
    private readonly SqlSugarClient _db;
    /// <summary>
    /// 构造数据库健康检查实例。
    /// </summary>
    /// <param name="db">数据库上下文实例，用于执行查询。</param>
    public DbHealthCheck(SqlSugarClient db) { _db = db; }
    /// <summary>
    /// 执行健康检查，验证数据库连接是否正常，执行简单查询以确保数据库响应。
    /// Healthy 表示数据库连接正常，Unhealthy 表示数据库连接失败或查询失败。
    /// </summary>
    /// <param name="context">健康检查上下文，包含注册时指定的标签和其他元数据。</param>
    /// <param name="cancellationToken">用于取消操作的令牌，默认值为默认取消令牌。</param>
    /// <returns>包含健康状态和可选描述的任务。</returns>
    public Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        try { _ = _db.Ado.GetInt("select 1"); return Task.FromResult(HealthCheckResult.Healthy("db ok")); }
        catch (Exception ex) { return Task.FromResult(HealthCheckResult.Unhealthy("db failed", ex)); }
    }
}

/// <summary>
/// 磁盘健康检查，用于验证应用程序目录下的 Content 文件夹是否存在，以及磁盘空间是否充足。
/// Healthy 表示磁盘正常，Unhealthy 表示磁盘不存在或空间不足，Degraded 表示磁盘空间不足（5% 以下）。
/// </summary>
public class DiskHealthCheck : IHealthCheck
{
    private readonly IWebHostEnvironment _env;
    /// <summary>
    /// 构造磁盘健康检查实例。
    /// </summary>
    /// <param name="env">Web 主机环境，用于获取应用程序根目录路径。</param>
    public DiskHealthCheck(IWebHostEnvironment env) { _env = env; }
    /// <summary>
    /// 执行健康检查，验证应用程序目录下的 Content 文件夹是否存在，以及磁盘空间是否充足。
    /// Healthy 表示磁盘正常，Unhealthy 表示磁盘不存在或空间不足，Degraded 表示磁盘空间不足（5% 以下）。
    /// </summary>
    /// <param name="context">健康检查上下文，包含注册时指定的标签和其他元数据。</param>
    /// <param name="cancellationToken">用于取消操作的令牌，默认值为默认取消令牌。</param>
    /// <returns>包含健康状态和可选描述的任务。</returns>
    public Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        try
        {
            var contentRoot = Path.Combine(_env.ContentRootPath, "Content");
            if (!Directory.Exists(contentRoot)) return Task.FromResult(HealthCheckResult.Unhealthy("content missing"));
            var drive = new DriveInfo(Path.GetPathRoot(contentRoot)!);
            var pct = drive.TotalSize > 0 ? (drive.AvailableFreeSpace * 100.0 / drive.TotalSize) : 0;
            return pct < 5 ? Task.FromResult(HealthCheckResult.Degraded($"disk free low: {pct:F2}%")) : Task.FromResult(HealthCheckResult.Healthy("disk ok"));
        }
        catch (Exception ex) { return Task.FromResult(HealthCheckResult.Unhealthy("disk failed", ex)); }
    }
}

/// <summary>
/// FTP 端口健康检查，用于验证 FTP 服务器是否可通过指定端口访问。
/// Healthy 表示端口可访问，Unhealthy 表示端口不可访问或超时。
/// </summary>
public class FtpPortHealthCheck : IHealthCheck
{
    private readonly FtpSettings _settings;
    /// <summary>
    /// 构造 FTP 端口健康检查实例。
    /// </summary>
    /// <param name="settings">FTP 配置项，包含 Host、Port 和 Protocol 等属性。</param>
    public FtpPortHealthCheck(FtpSettings settings) { _settings = settings; }
    /// <summary>
    /// 执行健康检查，验证 FTP 服务器是否可通过指定端口访问。
    /// Healthy 表示端口可访问，Unhealthy 表示端口不可访问或超时。
    /// <param name="context">健康检查上下文，包含注册时指定的标签和其他元数据。</param>
    /// <param name="cancellationToken">用于取消操作的令牌，默认值为默认取消令牌。</param>
    /// <returns>包含健康状态和可选描述的任务。</returns>
    /// </summary>
    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        try
        {
            var proto = (_settings.Protocol ?? "").ToUpperInvariant();
            if (proto == "LOCAL") return HealthCheckResult.Healthy("local mode");
            var host = _settings.Host; var port = _settings.Port;
            using var client = new TcpClient();
            var task = client.ConnectAsync(host, port);
            var completed = await Task.WhenAny(task, Task.Delay(TimeSpan.FromSeconds(2), cancellationToken));
            if (completed == task && client.Connected) return HealthCheckResult.Healthy("ftp port reachable");
            return HealthCheckResult.Unhealthy("ftp port unreachable");
        }
        catch (Exception ex) { return HealthCheckResult.Unhealthy("ftp port failed", ex); }
    }
}
