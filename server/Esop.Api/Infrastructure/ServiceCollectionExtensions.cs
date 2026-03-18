using Esop.Api.Services.Impl;
using Esop.Api.Services.Interfaces;
using Esop.Api.Infrastructure.Logging;
using Esop.Api.Services;

namespace Microsoft.Extensions.DependencyInjection
{
    /// <summary>
    /// DI 扩展：集中注册 ESOP 领域服务
    /// </summary>
    public static class ServiceCollectionExtensions
    {
        public static IServiceCollection AddEsopServices(this IServiceCollection services)
        {
            // 依赖 SqlSugarClient 的服务一律使用 Scoped 生命周期
            services.AddScoped<IProcessService, ProcessService>();
            services.AddScoped<IDeviceService, DeviceService>();
            services.AddScoped<IWorkOrderService, WorkOrderService>();
            services.AddScoped<IDocumentService, DocumentService>();
            services.AddScoped<IPushLogService, PushLogService>();
            services.AddScoped<IFileMappingService, FileMappingService>();
            services.AddScoped<IRealtimeNotifier, RealtimeNotifier>();
            services.AddScoped<Esop.Api.Services.Interfaces.Dictionary.IDictionaryService, Esop.Api.Services.Impl.Dictionary.DictionaryService>();
            services.AddScoped<IUserService, UserService>();
            services.AddScoped<IRoleService, RoleService>();
            services.AddScoped<IMenuService, MenuService>();
            services.AddScoped<IPermissionService, PermissionService>();
            services.AddScoped<IDepartmentService, DepartmentService>();
            services.AddSingleton<IPushAlertService, PushAlertService>();
            // 日志独立队列写入
            services.AddSingleton<ILogSink, DbLogBackgroundWriterHostedService>();
            services.AddHostedService(sp => (DbLogBackgroundWriterHostedService)sp.GetRequiredService<ILogSink>());
            // 健康指标采集
            services.AddHostedService<Esop.Api.Infrastructure.Monitoring.HealthMetricsCollectorHostedService>();
            // IRemoteDownloader 按协议注册
            services.AddSingleton<Esop.Api.Infrastructure.Sync.IRemoteDownloader>(sp =>
            {
                var ftp = sp.GetRequiredService<Esop.Api.Infrastructure.FtpSettings>();
                var proto = (ftp.Protocol ?? "").ToUpperInvariant();
                return proto switch
                {
                    "SFTP" => new Esop.Api.Infrastructure.Sync.SftpDownloader(ftp),
                    "FTPS" or "FTP" => new Esop.Api.Infrastructure.Sync.FluentFtpDownloader(ftp),
                    _ => new Esop.Api.Infrastructure.Sync.FluentFtpDownloader(ftp)
                };
            });
            // 初始化 /content 并发限流管理器（从配置读取初始阈值，默认 3）
            services.AddSingleton(provider =>
            {
                var cfg = provider.GetRequiredService<IConfiguration>();
                var initial = cfg.GetSection("Esop:RateLimit:Content").GetValue<int?>("ConcurrencyLimit") ?? 3;
                return new Esop.Api.Infrastructure.RateLimiting.ContentRateLimitManager(initial);
            });

            return services;
        }
    }
}
