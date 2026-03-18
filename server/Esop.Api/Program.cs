using System.Text.Json.Serialization;
using Microsoft.AspNetCore.ResponseCompression;
using Microsoft.Extensions.FileProviders;
using Serilog;
using SqlSugar;
using Esop.Api.Infrastructure;
using Esop.Api.Infrastructure.Migrations;
using Prometheus;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.OpenApi.Models;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.Server.Kestrel.Core;
using System.Net.Sockets;
using Microsoft.IdentityModel.Tokens;
using Microsoft.AspNetCore.Authentication;

// 选择一个可用的端口。如果指定的端口不可用，会尝试范围内的其他端口。
// 如果都不可用，返回0表示失败。注意：ListenAnyIP不能使用0端口，否则Kestrel启动会失败
static int ChooseAvailablePort(int prefer, int rangeStart, int rangeEnd)
{
    bool IsFree(int p)
    {
        try
        {
            var l = new TcpListener(System.Net.IPAddress.Loopback, p);
            l.Start();
            l.Stop();
            return true;
        }
        catch { return false; }
    }

    if (prefer > 0 && IsFree(prefer)) return prefer;
    for (int p = Math.Max(1, rangeStart); p <= Math.Max(rangeStart, rangeEnd); p++)
    {
        if (IsFree(p)) return p;
    }
    // 如果都没有可用端口，返回0表示失败。注意：ListenAnyIP不能使用0端口，否则Kestrel启动会失败
    return prefer > 0 ? prefer : rangeStart;
}

var builder = WebApplication.CreateBuilder(args);
// 配置 HostOptions，指定是否忽略后台服务异常。默认值为 false，即如果后台服务异常，会停止主机。
// 可以通过 appsettings.json 配置 Esop:Host:IgnoreBackgroundServiceExceptions 来覆盖默认值
var hostIgnoreBg = builder.Configuration.GetValue<bool>("Esop:Host:IgnoreBackgroundServiceExceptions");
builder.Services.Configure<HostOptions>(o =>
{
    o.BackgroundServiceExceptionBehavior = hostIgnoreBg ? BackgroundServiceExceptionBehavior.Ignore : BackgroundServiceExceptionBehavior.StopHost;
});

// Kestrel/HTTP2 端口自动选择，支持 appsettings 配置
var httpCfg = builder.Configuration.GetSection("Esop:Http");
var useKestrelBinding = httpCfg.GetValue<bool>("UseKestrelBinding");
var http2Enabled = httpCfg.GetValue<bool>("Http2Enabled");
var preferPort = httpCfg.GetValue<int?>("Port") ?? 0;
var autoRetry = httpCfg.GetValue<bool>("AutoPortRetryEnabled");
var portStart = httpCfg.GetValue<int?>("PortRangeStart") ?? 5000;
var portEnd = httpCfg.GetValue<int?>("PortRangeEnd") ?? 5015;

if (useKestrelBinding)
{
    var chosenPort = ChooseAvailablePort(preferPort, autoRetry ? portStart : preferPort, autoRetry ? portEnd : preferPort);
    builder.WebHost.ConfigureKestrel(options =>
    {
        options.ListenAnyIP(chosenPort, listen =>
        {
            listen.Protocols = http2Enabled ? HttpProtocols.Http1AndHttp2 : HttpProtocols.Http1;
        });
    });
    Console.WriteLine($"Kestrel listening on port {chosenPort} (HTTP/2={http2Enabled}, AutoRetry={autoRetry})");
}

// Serilog 日志配置，支持控制台输出和文件输出。
// 日志文件会按天滚动，保留14天的日志文件。
// 可以通过 appsettings.json 配置 Serilog 相关参数
var config = builder.Configuration;

// Serilog 日志配置，支持控制台输出和文件输出。
// 日志文件会按天滚动，保留14天的日志文件。
// 可以通过 appsettings.json 配置 Serilog 相关参数
Log.Logger = new LoggerConfiguration()
    .ReadFrom.Configuration(config)
    .Enrich.FromLogContext()
    .WriteTo.Console()
    .WriteTo.File("logs/esop-.log", rollingInterval: RollingInterval.Day, retainedFileCountLimit: 14)
    .CreateLogger();

builder.Host.UseSerilog();

// CORS 配置，允许所有来源、所有头、所有方法。
// 可以通过 appsettings.json 配置 CORS 相关参数
builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowAll", policy =>
        policy.AllowAnyOrigin().AllowAnyHeader().AllowAnyMethod());
});

builder.Services.AddResponseCaching();
// 速率限制配置，使用全局和内容级别的 TokenBucket 限流器
var rlSection = builder.Configuration.GetSection("Esop:RateLimit");
var globalTokens = rlSection.GetValue<int?>("Global:TokensPerPeriod") ?? 50;
var globalTokenLimit = rlSection.GetValue<int?>("Global:TokenLimit") ?? 100;
var contentConcurrency = rlSection.GetValue<int?>("Content:ConcurrencyLimit") ?? 3;
builder.Services.AddRateLimiter(options =>
{
    options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(httpContext =>
    {
        var ip = httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";
        return RateLimitPartition.GetTokenBucketLimiter(ip, _ => new TokenBucketRateLimiterOptions
        {
            TokenLimit = globalTokenLimit,
            QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
            QueueLimit = 0,
            ReplenishmentPeriod = TimeSpan.FromSeconds(1),
            TokensPerPeriod = globalTokens,
            AutoReplenishment = true
        });
    });
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
});

 //
builder.Services.AddResponseCompression(options =>
{
    options.Providers.Add<BrotliCompressionProvider>();
    options.Providers.Add<GzipCompressionProvider>();
    options.EnableForHttps = true;
});

// 可靠性+ JSON 选项
// Resilience 选项用于全局和内容级别的重试策略配置
builder.Services.Configure<Esop.Api.Infrastructure.Resilience.ResilienceOptions>(config.GetSection("Esop:Resilience"));
builder.Services.AddSingleton<Esop.Api.Infrastructure.Resilience.ResilienceState>();

builder.Services.AddControllers(options =>
{
    options.Filters.Add<Esop.Api.Infrastructure.Resilience.ResilienceActionFilter>();
}).AddJsonOptions(o =>
{
    o.JsonSerializerOptions.DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull;
});

// Swagger接口文档配置
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    // 读取 XML 注释文件，生成接口文档注释
    var asm = System.Reflection.Assembly.GetExecutingAssembly();
    var xml = System.IO.Path.ChangeExtension(asm.Location, ".xml");
    if (System.IO.File.Exists(xml))
    {
        c.IncludeXmlComments(xml, includeControllerXmlComments: true);
    }

    // 统一接口分组，避免不同模块的接口混淆。将以 Admin 结尾的控制器归为 Admin 组，其他归为默认组。
    c.TagActionsBy(api =>
    {
        var controller = api.ActionDescriptor.RouteValues.ContainsKey("controller") ? api.ActionDescriptor.RouteValues["controller"] : "default";
        if (!string.IsNullOrEmpty(controller) && controller.EndsWith("Admin", StringComparison.OrdinalIgnoreCase))
        {
            controller = controller.Substring(0, controller.Length - "Admin".Length);
        }
        return new[] { controller! };
    });
    c.OrderActionsBy(api => string.Join('/', api.RelativePath, api.HttpMethod));

    // 示例过滤器
    c.SchemaFilter<Esop.Api.Infrastructure.Swagger.ExampleSchemaFilter>();
    c.DocumentFilter<Esop.Api.Infrastructure.Swagger.TagDescriptionsDocumentFilter>();
    c.DocumentFilter<Esop.Api.Infrastructure.Swagger.AdminTagOrderDocumentFilter>();

    // 配置 Swagger 文档，分别对应 v1 和 admin 两个版本的 API 文档。
    // v1 文档包含业务节点的接口（如 Devices/Documents/Process/WorkOrders/Logs/Health）
    // admin 文档包含管理员节点的接口（如 SyncJobs/SyncRules/Devices/WorkOrders）
    c.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "ESOP API",
        Version = "v1",
        Description = "业务节点：Devices/Documents/Process/WorkOrders/Logs/Health"
    });
    c.SwaggerDoc("admin", new OpenApiInfo
    {
        Title = "Admin API",
        Version = "v1",
        Description = "管理员节点：SyncJobs/SyncRules/Devices/WorkOrders"
    });

    // 根据 GroupName=Admin 的接口归属 admin 文档，其余归属 v1 文档
    c.DocInclusionPredicate((docName, apiDesc) =>
    {
        var isAdmin = string.Equals(apiDesc.GroupName, "Admin", StringComparison.OrdinalIgnoreCase);
        return docName == "admin" ? isAdmin : !isAdmin; // v1: 不包含Admin
    });
});

// SignalR连接配置及Redis支持
var redisEnabled = config.GetValue<bool>("Esop:Redis:Enabled");
var redisConn = config.GetValue<string>("Esop:Redis:ConnectionString");
if (redisEnabled && !string.IsNullOrWhiteSpace(redisConn))
{
    builder.Services.AddSignalR().AddStackExchangeRedis(redisConn!);
    builder.Services.AddStackExchangeRedisCache(opt =>
    {
        opt.Configuration = redisConn!;
        opt.InstanceName = config.GetValue<string>("Esop:Redis:InstanceName") ?? "esop:";
    });
}
else
{
    builder.Services.AddSignalR();
}

// 内存缓存
builder.Services.AddMemoryCache();

// 认证和授权服务注册
builder.Services.AddAuthentication(options =>
{
    options.DefaultAuthenticateScheme = "Admin";
    options.DefaultChallengeScheme = "Admin";
})
.AddJwtBearer("Bearer", options =>
{
    options.TokenValidationParameters = new TokenValidationParameters
    {
        ValidateIssuerSigningKey = false,
        ValidateIssuer = false,
        ValidateAudience = false,
        ValidateLifetime = true,
        ClockSkew = TimeSpan.Zero
    };
})
.AddScheme<AuthenticationSchemeOptions, Esop.Api.Infrastructure.Authentication.AdminAuthenticationHandler>("Admin", options => { });
builder.Services.AddAuthorization();

// 配置 EsopSettings 从配置文件中读取，默认值为空对象
var esopSettings = config.GetSection("Esop").Get<EsopSettings>() ?? new EsopSettings();
builder.Services.AddSingleton(esopSettings);
// 配置 FtpSettings 从配置文件中读取，默认值为空对象
var ftpSettings = config.GetSection("Esop:Ftp").Get<Esop.Api.Infrastructure.FtpSettings>() ?? new Esop.Api.Infrastructure.FtpSettings();
builder.Services.AddSingleton(ftpSettings);

// SqlSugarClient 每次请求/每个作用域创建一个实例，避免多线程并发导致的 MARS/DataReader 冲突
builder.Services.AddScoped(provider =>
{
    var config = provider.GetRequiredService<IConfiguration>();
    var logger = provider.GetRequiredService<ILogger<SqlSugarClient>>();
    
    var connStr = config.GetConnectionString("SqlServer");
    // 确认数据库存在，不存在则创建。
    // 注意：在生产环境中，应避免自动创建数据库，应通过其他方式确保数据库存在。
    // 这里仅用于开发环境快速启动。??SWESOP 数据库默认使用 master 数据库，启动时会自动创建数据库。
    // 生产环境中，应避免自动创建数据库，应通过其他方式确保数据库存在。
    Esop.Api.Infrastructure.DatabaseInitializer.EnsureDatabase(connStr);
    var client= new SqlSugarClient(new ConnectionConfig
    {
        ConnectionString = connStr,
        DbType = DbType.SqlServer,
        IsAutoCloseConnection = true,
        InitKeyType = InitKeyType.Attribute,
         // 业务配置
        MoreSettings = new ConnMoreSettings()
        {
            IsAutoRemoveDataCache = true,    // 自动移除数据缓存
            IsWithNoLockQuery = true,        // 查询时使用NOLOCK
            SqlServerCodeFirstNvarchar = true // 字符串默认NVARCHAR
        }
    });
      // 测试数据库连接是否成功
    try
    {
        client.Ado.ExecuteCommand("SELECT 1");
        logger.LogInformation("数据库连接成功");

            // 配置 SqlSugar 日志记录
    client.Aop.OnLogExecuting = (sql, pars) =>
    {
        // 记录执行时间超过3秒的查询
        if (client.Ado.SqlExecutionTime.TotalSeconds > 3)
        {
            logger.LogWarning("慢速查询 - 执行时间: {Time}s, SQL: {Sql}", 
                client.Ado.SqlExecutionTime.TotalSeconds, sql);
        }
    };

  // 连接统计，SqlSugar 直接提供连接统计，方便日志记录和性能分析
    client.Aop.OnLogExecuted = (sql, pars) =>
    {
        logger.LogInformation("SQL执行完成 - 执行时间: {Time}ms, SQL: {Sql}", 
            client.Ado.SqlExecutionTime.TotalMilliseconds, sql);
    };

    // 异常处理，记录异常信息和SQL语句
    client.Aop.OnError = (exp) =>
    {
        logger.LogError(exp, "数据库执行异常 - SQL: {Sql}", exp.Sql);
    };


    }
    catch (Exception ex)
    {
        logger.LogError(ex, "数据库连接失败 - 连接字符串: {ConnectionString}", connStr);
        // 实现重试逻辑
    }
    
    return client;
});
builder.Services.AddScoped<ISqlSugarClient>(sp => sp.GetRequiredService<SqlSugarClient>());

// 注册应用服务，按模块划分，位于 Services/* 目录
builder.Services.AddEsopServices();

// 后台同步服务通过托管服务启动，避免管理员登录后才同步外部数据
if (ftpSettings.Enabled)
{
    builder.Services.AddHostedService<Esop.Api.Infrastructure.Sync.FtpSyncHostedService>();
}

// 健康检查服务注册
builder.Services.AddHealthChecks()
    .AddCheck<Esop.Api.Infrastructure.Monitoring.DbHealthCheck>("db")
    .AddCheck<Esop.Api.Infrastructure.Monitoring.DiskHealthCheck>("disk")
    .AddCheck<Esop.Api.Infrastructure.Monitoring.FtpPortHealthCheck>("ftp_port");

var app = builder.Build();

// 生成 ID 中间件，获取/生成 X-Correlation-ID 以注入日志上下文
app.UseHealthChecks("/healthz");

// Swagger UI ??Swagger
app.UseSwagger();
app.UseSwaggerUI(options =>
{
    options.SwaggerEndpoint("/swagger/v1/swagger.json", "ESOP API v1");
    options.SwaggerEndpoint("/swagger/admin/swagger.json", "Admin API v1");
    // OperationsSorter  指定Swagger UI 显示接口，按接口名排序，包含/healthz接口
    options.ConfigObject.AdditionalItems["operationsSorter"] = "alpha";
    // 默认展开所有模型
    options.DefaultModelsExpandDepth(-1);
});

app.UseSerilogRequestLogging();

// 生成 ID 中间件，获取/生成 X-Correlation-ID 以注入日志上下文
app.UseMiddleware<Esop.Api.Infrastructure.Logging.CorrelationIdMiddleware>();
// 统一日志字段注入中间件，注入请求/业务相关字段
app.UseMiddleware<Esop.Api.Infrastructure.Logging.LogEnrichmentMiddleware>();

// 自定义请求监控中间件，统计 QPS/Latency 等指标
app.UseMiddleware<Esop.Api.Infrastructure.Monitoring.RequestMetricsMiddleware>();

app.UseResponseCompression();
app.UseResponseCaching();
app.UseRateLimiter();
app.UseCors("AllowAll");

// 认证和授权中间件
app.UseAuthentication();
app.UseAuthorization();

// Prometheus 监控：HTTP 请求监控 + /metrics 端点
app.UseHttpMetrics();
app.UseMetricServer("/metrics");

// 内容下载限流中间件   
var contentRoot = Path.Combine(app.Environment.ContentRootPath, "Content");
if (!Directory.Exists(contentRoot)) Directory.CreateDirectory(contentRoot);
app.UseStaticFiles(new StaticFileOptions
{
    FileProvider = new PhysicalFileProvider(contentRoot),
    RequestPath = "/content",
    ServeUnknownFileTypes = true,
    OnPrepareResponse = ctx =>
    {
        // 通过设置缓存相关的响应头，启用浏览器和CDN的缓存机制，提高静态文件的加载性能
        var headers = ctx.Context.Response.Headers;
        headers.CacheControl = "public, max-age=86400"; // 1 天
        try
        {
            var physical = ctx.File.PhysicalPath;
            if (!string.IsNullOrEmpty(physical))
            {
                var fi = new FileInfo(physical);
                var etag = $"W/\"{fi.LastWriteTimeUtc.Ticks:x}-{fi.Length:x}\"";
                headers.ETag = etag;
                headers["Accept-Ranges"] = "bytes";
            }
        }
        catch { /* ignore */ }
    }
});


 //静态网站托管候选路径，按优先级排序。
var webCandidates = new[]
{
    Path.Combine(app.Environment.ContentRootPath, "ESOPWeb"),
   // Path.GetFullPath(Path.Combine(app.Environment.ContentRootPath, "..", "..", "demo"))
};
var webRoot = webCandidates.FirstOrDefault(Directory.Exists);
if (!string.IsNullOrEmpty(webRoot))
{
    var webProvider = new PhysicalFileProvider(webRoot);
    var fileServerOptions = new FileServerOptions
    {
        FileProvider = webProvider,
        RequestPath = "",// 根路径
        EnableDefaultFiles = true
    };
    fileServerOptions.StaticFileOptions.FileProvider = webProvider;
    fileServerOptions.StaticFileOptions.OnPrepareResponse = ctx =>
    {
        var headers = ctx.Context.Response.Headers;
        headers.CacheControl = "public, max-age=3600";
        try
        {
            var physical = ctx.File.PhysicalPath;
            if (!string.IsNullOrEmpty(physical))
            {
                var fi = new FileInfo(physical);
                var etag = $"W/\"{fi.LastWriteTimeUtc.Ticks:x}-{fi.Length:x}\"";
                headers.ETag = etag;
                headers["Last-Modified"] = fi.LastWriteTimeUtc.ToString("R");
            }
        }
        catch { }
    };
    app.UseFileServer(fileServerOptions);

    // SPA 入口，除 /api /content /hubs /metrics /healthz /admin 开头的请求外扩展为 404 返回 index.html
    app.Use(async (ctx, next) =>
    {
        await next();
        if (ctx.Response.StatusCode == StatusCodes.Status404NotFound
            && string.Equals(ctx.Request.Method, "GET", StringComparison.OrdinalIgnoreCase)
            && !ctx.Request.Path.StartsWithSegments("/api")
            && !ctx.Request.Path.StartsWithSegments("/content")
            && !ctx.Request.Path.StartsWithSegments("/hubs")
            && !ctx.Request.Path.StartsWithSegments("/metrics")
            && !ctx.Request.Path.StartsWithSegments("/healthz")
            && !ctx.Request.Path.StartsWithSegments("/admin")
            && !Path.HasExtension(ctx.Request.Path.Value))
        {
            var indexPath = Path.Combine(webRoot, "index.html");
            if (File.Exists(indexPath))
            {
                ctx.Response.StatusCode = StatusCodes.Status200OK;
                ctx.Response.ContentType = "text/html; charset=utf-8";
                await ctx.Response.SendFileAsync(indexPath);
            }
        }
    });
}

// AdminWeb 静态网站托管 + SPA 入口
var adminEnabled = config.GetSection("Esop:Web").GetValue<bool?>("AdminEnabled") ?? false;
var adminRoot = Path.Combine(app.Environment.ContentRootPath, "AdminWeb");
if (adminEnabled && Directory.Exists(adminRoot))
{
    var adminProvider = new PhysicalFileProvider(adminRoot);
    var adminServerOptions = new FileServerOptions
    {
        FileProvider = adminProvider,
        RequestPath = "/admin",
        EnableDefaultFiles = true
    };
    adminServerOptions.StaticFileOptions.FileProvider = adminProvider;
    adminServerOptions.StaticFileOptions.OnPrepareResponse = ctx =>
    {
        var headers = ctx.Context.Response.Headers;
        headers.CacheControl = app.Environment.IsDevelopment()
       ? "no-cache, no-store, must-revalidate"
       : "public, max-age=3600";
      

        try
        {
            var physical = ctx.File.PhysicalPath;
            if (!string.IsNullOrEmpty(physical))
            {
                var fi = new FileInfo(physical);
                var etag = $"W/\"{fi.LastWriteTimeUtc.Ticks:x}-{fi.Length:x}\"";
                headers.ETag = etag;
                headers["Last-Modified"] = fi.LastWriteTimeUtc.ToString("R");
            }
        }
        catch { }
    };

    app.UseFileServer(adminServerOptions);
   
    // /admin SPA 入口，除 /admin 开头的请求外扩展为 404 返回 AdminWeb/index.html
    app.Use(async (ctx, next) =>
    {
        await next();
        if (ctx.Response.StatusCode == StatusCodes.Status404NotFound
            && string.Equals(ctx.Request.Method, "GET", StringComparison.OrdinalIgnoreCase)
            && ctx.Request.Path.StartsWithSegments("/admin")
            && !Path.HasExtension(ctx.Request.Path.Value))
        {
            var indexPath = Path.Combine(adminRoot, "index.html");
            if (File.Exists(indexPath))
            {
                ctx.Response.StatusCode = StatusCodes.Status200OK;
                ctx.Response.ContentType = "text/html; charset=utf-8";
                await ctx.Response.SendFileAsync(indexPath);
            }
        }
    });
}

// 内容下载限流中间件   
var contentLimitManager = app.Services.GetRequiredService<Esop.Api.Infrastructure.RateLimiting.ContentRateLimitManager>();

app.Use(async (ctx, next) =>
{
    if (ctx.Request.Path.StartsWithSegments("/content"))
    {
        var ok = await contentLimitManager.AcquireAsync(ctx, ctx.RequestAborted);
        if (!ok)
        {
            ctx.Response.StatusCode = StatusCodes.Status429TooManyRequests;
            await ctx.Response.WriteAsync("Too many concurrent downloads. Please retry.");
            return;
        }
    }
    await next();
});

app.MapControllers();
app.MapHub<Esop.Api.Hubs.EsopHub>("/hubs/esop");

// K8s probes 健康检查端点
app.MapHealthChecks("/healthz/live", new HealthCheckOptions { Predicate = _ => false });
app.MapHealthChecks("/healthz", new HealthCheckOptions
{
    ResponseWriter = async (context, report) =>
    {
        context.Response.ContentType = "application/json; charset=utf-8";
        var json = System.Text.Json.JsonSerializer.Serialize(new
        {
            status = report.Status.ToString(),
            details = report.Entries.ToDictionary(
                e => e.Key,
                e => new { status = e.Value.Status.ToString(), description = e.Value.Description })
        });
        await context.Response.WriteAsync(json);
    }
});

// CodeFirst 初始化数据库，根据配置判断是否启用初始化
void InitializeDatabase(IServiceProvider rootProvider)
{
    using var scope = rootProvider.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<SqlSugarClient>();
    try
    {
        db.CodeFirst.InitTables(
            typeof(Esop.Api.Models.Entities.ProcessTypeEntity),
            typeof(Esop.Api.Models.Entities.ProcessEquipmentEntity),
            typeof(Esop.Api.Models.Entities.DeviceEntity),
            typeof(Esop.Api.Models.Entities.DocumentEntity),
            typeof(Esop.Api.Models.Entities.DocumentVersionEntity),
            typeof(Esop.Api.Models.Entities.WorkOrderEntity),
            typeof(Esop.Api.Models.Entities.WorkOrderDocumentEntity),
            typeof(Esop.Api.Models.Entities.WorkOrderVersionEntity),
            typeof(Esop.Api.Models.Entities.SyncJobEntity),
            typeof(Esop.Api.Models.Entities.SyncLogEntity),
            typeof(Esop.Api.Models.Entities.DeviceLogEntity),
            typeof(Esop.Api.Models.Entities.HealthMetricEntity)
        );

        var cnt = db.Queryable<Esop.Api.Models.Entities.ProcessTypeEntity>().Count();
        if (cnt == 0)
        {
            db.Insertable(new[]
            {
                new Esop.Api.Models.Entities.ProcessTypeEntity{ Code="SJ", Name="塑胶", IsEnabled=true, IsDeleted=false,
                    CreatedBy="system",CreatedAt=DateTime.Now, UpdatedBy="system",UpdatedAt=DateTime.Now},
                new Esop.Api.Models.Entities.ProcessTypeEntity{ Code="HJ", Name="焊接", IsEnabled=true, IsDeleted=false,
                    CreatedBy="system",CreatedAt=DateTime.Now, UpdatedBy="system",UpdatedAt=DateTime.Now},
                new Esop.Api.Models.Entities.ProcessTypeEntity{ Code="DPH", Name="动平衡", IsEnabled=true, IsDeleted=false,
                    CreatedBy="system",CreatedAt=DateTime.Now, UpdatedBy="system",UpdatedAt=DateTime.Now}
            }).ExecuteCommand();
        }
    }
    catch (Exception ex)
    {
        Log.Error(ex, "数据库初始化失败(CodeFirst)");
    }
}

InitializeDatabase(app.Services);

// 数据库迁移，根据配置判断是否启用迁移
var migrationsEnabled = config.GetValue<bool?>("Esop:Migrations:Enabled") ?? true;
if (migrationsEnabled)
{
    try
    {
        using var scope = app.Services.CreateScope();
        var logger = scope.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger("MigrationRunner");
        var db = scope.ServiceProvider.GetRequiredService<SqlSugarClient>();
        var migrRoot = app.Environment.ContentRootPath;
        var continueOnError = config.GetValue<bool>("Esop:Migrations:ContinueOnError");
        MigrationRunner.Apply(db, migrRoot, logger, continueOnError);
    }
    catch (Exception ex)
    {
        Log.Error(ex, "数据库迁移失败(根据配置判断是否启用迁移)");
    }
}

app.Run();

// for WebApplicationFactory in integration tests
public partial class Program { }
