# 开发者指南（Esop.Api）

本指南帮助新同事快速理解后端的架构、运行方式与常见扩展点，聚焦同步管线、观测性（Metrics/Health）与文档（Swagger）。

## 架构概览

- ASP.NET Core 8 Web API（Swagger 多文档：ESOP API v1 / Admin API v1）
- 数据访问：SqlSugar（Scoped 生命周期，启用 MARS）
- 实时：SignalR Hub（`/hubs/esop`），用于按设备组推送队列快照
- 同步后台：`FtpSyncHostedService`
  - 枚举远端或本地（LOCAL）源 → `IFileMappingService` 规则映射（`SyncRules`）
  - 生成/补全 `SyncJobs` → 推进作业（下载/本地复制）→ 写入版本与日志
  - 完成/失败时记录 Prometheus 指标、发送设备组通知
- 下载协议：`IRemoteDownloader` 抽象（FluentFTP、SSH.NET 实现），支持进度回调与远端 Hash 尝试
- 日志落库：`DbLogBackgroundWriterHostedService`（独立 SqlSugarClient + 有界 Channel + 批量 Insert）
- 观测性：
  - Prometheus 指标（`/metrics`）：业务指标 `esop_*` + HTTP 指标
  - 健康检查（`/api/health*` 合并到 `/healthz`）：数据库、磁盘、FTP 端口连通性
  - 定时写库健康度（CPU/MemoryMB/DiskFreePct/Qps/LatencyMs → `HealthMetrics` 表）

## 关键约定与注意事项

- SqlSugarClient 生命周期为 Scoped；后台服务通过 `IServiceScopeFactory` 创建作用域，避免跨线程/长连接共享导致 “已有 DataReader 未关闭”。
- 连接字符串已启用 `MultipleActiveResultSets=True`（MARS），但仍尽量避免在回调/并发线程中频繁访问 DB：
  - 下载进度通过内存缓冲，批量交由 `ILogSink` 落库。
- 同步指标：
  - 开始/结束：`JobsStarted/Running/Completed/Failed`，时长 Histogram（成功/失败分桶）
  - 重试计数、下载字节数（按 `source/doctype` 打标签）
  - 日志落库：入队、缓冲大小、批次刷新、写入行数、刷新耗时
- Swagger 文档：
  - `v1`（公开 API）与 `admin`（后台管理）分离，控制器用 `ApiExplorerSettings(GroupName="Admin")`
  - Tag 基于控制器名（去掉 Admin 后缀），Admin 文档中通过自定义 DocumentFilter 重排 Tag：SyncJobs, SyncRules, Devices, WorkOrders, Documents
  - XML 注释已启用（见 `Esop.Api.csproj` 的 `<GenerateDocumentationFile>true</GenerateDocumentationFile>`）
- 静态内容：默认落盘至 `Content/docs/{DocType}/`，对外相对路径 `/content/docs/...`

## 本地运行

- 还原并运行：在 `server/Esop.Api` 目录执行 `dotnet restore; dotnet run`
- 主要端点：
  - Swagger: `/swagger/v1/swagger.json` 与 `/swagger/admin/swagger.json`
  - 指标: `/metrics`
  - 健康: `/healthz`、`/api/health`（聚合/详细）
  - SignalR: `/hubs/esop`

## 扩展点

- 新的文档类型：
  - 扩充 `DocType` 取值（枚举由业务约定），前端模板可在 `demo/` 下扩展
- 新的文件匹配规则：
  - 向 `SyncRules` 表插入更高优先级规则（支持具名组：device/docType/code/version），或补充静态值
- 新的协议/下载方式：
  - 扩展 `IRemoteDownloader` 实现，根据 `_settings.Protocol` 选择；注意进度回调与远端 Hash 兼容
- 新的健康检查：
  - 在 `Infrastructure/Monitoring/HealthChecks.cs` 中新增 `IHealthCheck` 实现，并在 Startup 中注册

## 测试与验证

- 单元/端到端测试位于 `Esop.Api.Tests`（包含 Admin 作业接口、下载器 DI、端到端等）
- 关键用例：
  - Admin 作业列表/详情/日志分页
  - 下载完成后版本入库，`ETag` 与 `Sha256` 更新
  - 指标和健康端点是否可访问

## 常见问题排查

- “已有 DataReader 未关闭” 或 “MultipleActiveResultSets not supported”：
  - 确认连接字符串开启 MARS；检查是否跨线程共用 `SqlSugarClient`；后台/回调场景使用作用域内新实例
- 日志刷库延迟：
  - 后台刷库默认 2 秒或 100 条触发；可根据吞吐调整阈值与 Channel 容量
- 下载失败/重试：
  - 默认重试 3 次，指数退避；失败会写入 `SyncLogs` 与 `SyncJobs.LastError`

## 目录索引（部分）

- `Controllers/`：API 控制器（含 Admin 分组）
- `Infrastructure/Sync/`：同步后台与下载器抽象
- `Infrastructure/Logging/`：后台日志写库与 ILogSink
- `Infrastructure/Monitoring/`：指标、中间件、健康检查、定时采集
- `Models/Entities/`：SqlSugar 实体（已补充 XML 注释）
- `Models/Dtos/`：DTO（分页统一 `PagedResult<T>`）

## 变更指南

- 修改实体时：优先追加字段为可空，并编写迁移脚本（见 `Migrations/`）。
- 对外行为变化（API/响应）应补充 Swagger 示例与说明，并考虑增加测试覆盖。

