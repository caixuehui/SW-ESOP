using System.Linq;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Esop.Api.Services.Interfaces;

namespace Esop.Api.Tests;

public class CustomWebApplicationFactory : WebApplicationFactory<Program>
{
    private SpyRealtimeNotifier? _spy;
    internal SpyRealtimeNotifier SpyNotifier => _spy ?? throw new InvalidOperationException("SpyRealtimeNotifier has not been initialized yet.");

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.ConfigureAppConfiguration((ctx, conf) =>
        {
            var uniqueDb = $"EsopTest_{Guid.NewGuid():N}";
            var inMemory = new Dictionary<string,string?>
            {
                ["Esop:UseMockData"] = "true",
                ["Esop:Migrations:Enabled"] = "false",
                ["Esop:Ftp:Enabled"] = "false",
                ["ConnectionStrings:SqlServer"] = $"Server=(localdb)\\mssqllocaldb;Database={uniqueDb};Trusted_Connection=True;"
            };
            conf.AddInMemoryCollection(inMemory);
        });

        builder.ConfigureServices(services =>
        {
            // 为了彻底避免测试期间的后台噪音与外部依赖，移除所有 IHostedService（目前仅有 FtpSyncHostedService）。
            // 注意：AddHostedService<T>() 通常以 ImplementationFactory 形式注册，ImplementationType 可能为 null，
            // 因此不能仅通过类型名匹配，这里直接按 ServiceType 统一移除。
            var hosted = services.Where(d => d.ServiceType == typeof(IHostedService)).ToList();
            foreach (var d in hosted) services.Remove(d);

            services.RemoveAll<IRealtimeNotifier>();
            services.AddSingleton<IRealtimeNotifier>(sp =>
            {
                if (_spy == null)
                {
                    _spy = new SpyRealtimeNotifier();
                }
                return _spy;
            });
            services.AddSingleton(sp => SpyNotifier);
        });
    }
}
