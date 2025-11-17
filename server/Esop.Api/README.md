# ESOP 终端系统（后端）

本项目为 ESOP 终端系统的后端 Web API（.NET 8），提供设备注册/登录、工序设备、工单与文档队列等接口，并托管静态内容与 Demo 前端。

## 快速开始（Windows PowerShell）

```powershell
# 进入后端目录
cd d:\ESOP\SW-ESOP\server\Esop.Api

# 还原依赖并运行（开发模式，启用 Swagger）
dotnet restore; dotnet run
```

运行成功后：
- Swagger: http://localhost:5000/swagger 或 https://localhost:7000/swagger
- Demo 前端（由后端托管）: http://localhost:5000/index.html
- 静态文档目录：/content（物理路径 Content/）

## 前端目录位置（ESOPWeb）

生产/演示前端已迁移至 `server/Esop.Api/ESOPWeb` 目录，由同一个 ASP.NET Core 站点托管：

- 物理路径：`server/Esop.Api/ESOPWeb`
- 请求前缀：根路径（`RequestPath = ""`），即可直接访问 `http://<host>/index.html`
- 默认页：启用了 `EnableDefaultFiles`，若存在 `index.html` 可省略文件名（直接访问 `http://<host>/`）
- 深链示例：`http://<host>/jobs-admin`、`http://<host>/doc-manager`

与旧的根目录下 `demo/` 布局相比，新的目录更加集中（后续脚本部署时只需同步 ESOPWeb）。如需替换或构建产物，可直接覆盖该目录下文件与 `scripts/`、`styles/` 子目录。

## 双前端托管（ESOPWeb + AdminWeb）

后端支持同时托管两个前端目录：

| 目录 | 物理路径 | URL 前缀 | 缓存策略 | SPA 回退 |
|------|----------|---------|-----------|----------|
| 终端前端 ESOPWeb | `server/Esop.Api/ESOPWeb` | 根路径 `/` | `Cache-Control: public, max-age=3600` + 弱 ETag | 对非 `/api` `/content` `/hubs` `/metrics` `/healthz` `/admin` 无扩展名 404 回退到 `index.html` |
| 管理前端 AdminWeb | `server/Esop.Api/AdminWeb` | `/admin` | 同上（1 小时缓存 + 弱 ETag + Last-Modified） | 对 `/admin` 前缀无扩展名 404 回退到 `AdminWeb/index.html` |

启用条件：在 `appsettings.json` 中设置：

```jsonc
"Esop": {
  "Web": {
    "AdminEnabled": true // 控制是否托管 AdminWeb
  }
}
```

当 `AdminEnabled` 为 `false` 或目录不存在时，后端不会暴露 `/admin` 静态资源，避免生产未启用管理界面时的意外访问面。

### 发布与版本更新建议
1. 构建产物分离：前端构建脚本分别输出到 `ESOPWeb/` 与 `AdminWeb/`，后端不需要改动即可复用。
2. 强缓存策略：若采用文件名指纹（如 `app.[hash].js`），可将 `max-age` 提升到更长时长（6h~1d）并保留弱 ETag 以兼容条件请求。
3. 灰度发布：先上传新目录并验证后再切换开关（如果有独立的版本目录，可在 Program.cs 中扩展选择逻辑）。
4. 访问控制：生产环境建议在反向代理层增加基于路径的访问控制（如仅内网可访问 `/admin`），或在后端加入简单的 Header/Auth 中间件。

### 常见问题
| 问题 | 说明 | 解决 |
|------|------|------|
| 管理前端 404 | 未开启 `AdminEnabled` 或目录缺失 | 确认配置值为 `true` 且目录存在 |
| 刷新深链返回 404 | 路由带扩展名或不走回退逻辑 | 确认 URL 无扩展名且满足 SPA 回退条件 |
| 静态资源未更新 | 浏览器缓存命中 | 使用文件名 hash 或追加查询串 `?v=<timestamp>` |
| 不希望缓存 | 调低或移除 `Cache-Control` 设置 | 修改 `Program.cs` 对应静态文件中间件 |


## 静态前端缓存策略与 SPA 回退

在 `Program.cs` 中对 ESOPWeb 设置了精简的缓存与回退逻辑：

### 缓存策略（ESOPWeb）
- `Cache-Control: public, max-age=3600`（1 小时，适合前端迭代但仍具备基本复用）
- 弱 `ETag`：形如 `W/"<ticks-hex>-<length-hex>"`（文件最后写入时间 + 长度），便于浏览器条件请求与 CDN 复用
- `Last-Modified`：UTC RFC1123 格式，支持 `If-Modified-Since` 条件命中

与 `/content` 文档下载目录的区别：
- `/content` 使用更长的 TTL：`max-age=86400`（1 天）并附带 `Accept-Ranges: bytes` 支持断点续传
- `/content` 还会在显式下载端点提供 Range + 条件 304 判定；ESOPWeb 仅做轻量缓存即可

调整建议：
- 开发环境可将 `max-age` 调整为 0 或移除 ETag 以避免缓存（直接在 `Program.cs` 修改 `headers.CacheControl`）
- 生产若版本发布间隔较长，可提升到 6h/12h/1d 并结合构建 hash（文件名加 hash）

### SPA 深链回退（Single Page App Fallback）
自定义中间件会针对以下条件触发回退：
- 响应状态码为 404
- 请求方法为 GET
- 路径不以 `/api`、`/content`、`/hubs`、`/metrics`、`/healthz` 开头
- 路径无文件扩展名（`!Path.HasExtension`）

命中后返回 `index.html`，从而支持浏览器直接刷新任意前端路由（如 `/jobs-admin`）。

边界说明：
- 若请求带扩展名（如 `.js`、`.css`）且真实不存在，将保持 404，便于前端发现静态资源缺失
- 若需要关闭 SPA 回退，只需移除或注释对应 `app.Use(async (ctx, next) => { ... })` 中的逻辑块
- 多入口页面场景可改为根据路径前缀返回不同的入口文件

刷新/发布策略：
- 临时绕过缓存：追加查询串（`?v=timestamp`）或递增文件名 hash
- 发布脚本可先删除旧文件再写入新文件，ETag/Last-Modified 会自动变化触发客户端更新

### 与前端构建工具协同
若未来接入构建（Vite/Webpack），可直接将产物输出定向到 `ESOPWeb/`；推荐开启文件名指纹（`app.[hash].js`）实现长期缓存与快速失效。此时可将 `max-age` 提升至更长时间以减少重复拉取。


## 配置说明
  - 已移除内置 Mock 数据开关（UseMockData），项目默认依赖数据库运行
  - ConnectionStrings.SqlServer：SQL Server 连接串（切换到真实库时启用）
  - Esop:Upload:MaxSizeMB：上传单个 PDF 的最大大小（MB，默认 200）
  - Esop:Upload:PathTemplate：版本文件保存路径模板（必须以 AllowedPathPrefix 开头，支持 {DocType}/{Code}/{Version} 占位）
  - Esop:Upload:AllowedPathPrefix：限制所有版本文件的对外访问路径前缀（默认 /content）用于安全校验

### 上传路径模板与约束

后端对管理端文档上传（POST /api/admin/documents/{id}/upload）应用如下规则：

| 项目 | 配置键 | 默认值 | 说明 |
|------|--------|--------|------|
| 最大文件大小 | Esop:Upload:MaxSizeMB | 200 | 以 MB 为单位，超过直接 400 拒绝 |
| 路径模板 | Esop:Upload:PathTemplate | /content/docs/{DocType}/{Code}_v{Version}.pdf | 可被 query 参数 pathTemplate 覆盖 |
| 路径前缀限制 | Esop:Upload:AllowedPathPrefix | /content | 模板及最终生成路径必须以该前缀开头 |

占位符说明：
 - {DocType}：文档类型（如 SOP/TECH_CARD）
 - {Code}：文档编号
 - {Version}：自动递增版本（形如 V1.0.5）

示例配置片段：

```jsonc
"Esop": {
  "Upload": {
    "MaxSizeMB": 150,
    "PathTemplate": "/content/docs/{DocType}/{Code}/v/{Version}.pdf",
    "AllowedPathPrefix": "/content"
  }
}
```

前端可在调用上传接口时通过 query 传入自定义 `pathTemplate`，仍需满足前缀限制：

```http
POST /api/admin/documents/{id}/upload?pathTemplate=/content/custom/{DocType}/{Code}_v{Version}.pdf
X-Admin-User: alice
Content-Type: multipart/form-data
```

若模板或生成的最终路径不以 `/content`（或配置的 AllowedPathPrefix）开头，将返回 400：

```json
{"message":"无效的路径模板：必须以 '/content' 开头"}
```

重复文件（相同 SHA256）或版本冲突将返回 409，并含提示信息。

### 部署建议与反向代理/HTTP/2

本服务已支持通过 appsettings 配置 Kestrel 监听（HTTP/2 可开关）：

```json
"Esop": {
  "Http": {
    "UseKestrelBinding": true,
    "Http2Enabled": true,
    "Port": 5010,
    "AutoPortRetryEnabled": true,
    "PortRangeStart": 5000,
    "PortRangeEnd": 5015
  }
}
```

并发/速率限制可配置（见 RateLimit 节），后台服务异常行为可配置（Ignore/StopHost）。

Nginx 反代示例（HTTP/2 + 压缩 + WebSocket）：

```
server {
    listen 443 ssl http2;
    server_name esop.example.com;

    # SSL 省略...

    location / {
        proxy_pass http://127.0.0.1:5010;
        proxy_http_version 1.1;
        proxy_set_header Host $host;
        proxy_set_header X-Real-IP $remote_addr;
        proxy_set_header X-Forwarded-For $proxy_add_x_forwarded_for;
        proxy_set_header X-Forwarded-Proto $scheme;
        proxy_buffering on;
        proxy_read_timeout 120s;
    }

    # SignalR/WebSocket
    location /hubs/esop {
        proxy_pass http://127.0.0.1:5010;
        proxy_http_version 1.1;
        proxy_set_header Upgrade $http_upgrade;
        proxy_set_header Connection "Upgrade";
        proxy_set_header Host $host;
        proxy_read_timeout 120s;
    }

    # 静态内容强缓存（按需）
    location /content/ {
        proxy_pass http://127.0.0.1:5010;
        expires 1d;
        add_header Cache-Control "public, max-age=86400";
    }
}
```

IIS（web.config 提示）：开启 `windowsAuthentication=false`，确保 `webSocket` 启用；反代时保留 `Upgrade/Connection` 头；静态内容可配合 `responseCompression`。

Kestrel 推荐：

- HTTP/2: `HttpProtocols.Http1AndHttp2`
- 响应压缩：Brotli + Gzip，`EnableForHttps=true`
- 静态内容：`Cache-Control` + `ETag` + `Accept-Ranges`
- 超时：考虑 `RequestHeadersTimeout`/`KeepAliveTimeout`，按部署环境调优
- 连接限制：结合 RateLimit 配置全局 TokenBucket 与 /content 并发阈值

### 显式 Range/ETag/304 下载端点

`GET /api/files/{docType}/{fileName}` 提供：
- 强化的 Range 支持：返回 206 并携带 `Content-Range/Accept-Ranges`
- 条件请求：支持 `If-None-Match`，命中时返回 `304 Not Modified`
- 缓存头：`Cache-Control: public, max-age=86400` 与弱 `ETag`

推荐前端优先使用该端点获取大文件（支持断点续传与缓存复用）。

## RateLimit

本项目内置两类限流：
- 全局 TokenBucket（按 IP）：`Esop:RateLimit:Global.*`
- `/content` 动态并发限制（按 IP）：`Esop:RateLimit:Content.ConcurrencyLimit`

下载带宽节流（可选）：

- 针对显式下载端点 `/api/files/...` 可开启按“字节/秒”的限速，避免占满带宽；默认 0 关闭
- 配置项：`Esop:RateLimit:Downloads:BytesPerSecond`

示例（appsettings.json）：

```json
"Esop": {
  "RateLimit": {
    "Global": { "TokensPerPeriod": 50, "TokenLimit": 100 },
    "Content": { "ConcurrencyLimit": 3 },
    "Downloads": { "BytesPerSecond": 1048576 } // 1 MB/s
  }
}
```

运行时可通过 Admin 端点调整 `/content` 并发阈值：

示例（PowerShell）：

```powershell
$base = "http://localhost:5010"

# 查看当前并发阈值
Invoke-RestMethod -Uri "$base/api/admin/rate-limit/content" -Method GET

# 设置并发阈值为 5
Invoke-RestMethod -Uri "$base/api/admin/rate-limit/content" -Method PUT `
  -ContentType 'application/json' -Body '{"limit":5}'
```

注意：该端点用于演示与运维调优，生产环境请加鉴权再开放；阈值支持 1-200。

## 日志与 Seq 接入

本项目使用 Serilog 输出到控制台、滚动文件与可选的 Seq（事件日志服务器）。默认配置包含 Seq Sink：

```json
"Serilog": {
  "WriteTo": [
    { "Name": "Console" },
    { "Name": "File", "Args": { "path": "logs/esop-.log", "rollingInterval": "Day", "retainedFileCountLimit": 14 } },
    { "Name": "Seq", "Args": { "serverUrl": "http://localhost:5341", "restrictedToMinimumLevel": "Information" } }
  ]
}
```

快速启动一个本地 Seq（Docker）：

```yaml
# docker-compose.yml
version: "3.8"
services:
  seq:
    image: datalust/seq:2024.1
    container_name: seq
    restart: unless-stopped
    environment:
      - ACCEPT_EULA=Y
    ports:
      - "5341:5341"   # Ingestion
      - "8081:80"     # Web UI -> http://localhost:8081
    volumes:
      - ./seq-data:/data
```

启动后访问 http://localhost:8081，确保后端 `Serilog:WriteTo:Seq:serverUrl` 指向 `http://localhost:5341`。

### 常用查询示例（Seq）

中间件会统一注入以下属性，方便检索：

- `CorrelationId`：来自请求头 `X-Correlation-ID`，若缺失则自动生成
- `DeviceCode`：从 Header/Route/Query 自动提取（别名：X-Device-Code/deviceCode/device）
- `WorkOrderId`：同理（X-WorkOrder-Id/workOrderId/orderId）
- `JobId`：同理（X-Job-Id/jobId）

查询示例：

- 按设备编码：`DeviceCode = 'SJ-ESOP-DEVIC-0001'`
- 某次调用链：`CorrelationId = 'c1a2b3...'`
- 指定工单且包含关键字：`WorkOrderId = 'WO-24001' and @Message like '%下载完成%'`
- 后端错误：`@Level = 'Error'`

提示：可以在请求头携带 `X-Correlation-ID` 以贯穿前后端，或在路由/查询中显式传入 `deviceCode`/`workOrderId`/`jobId` 来丰富日志维度。

## 测试与常见问题（Azure.Core 依赖缓存）

如果运行 `dotnet test` 时出现“An assembly specified in the application dependencies manifest (Esop.Api.Tests.deps.json) was not found: Azure.Core …”这类错误，通常是本机或 IDE 遗留了旧的依赖缓存。可按以下步骤清理并重试：

```powershell
# 1) 清理 NuGet 缓存
dotnet nuget locals all --clear

# 2) 清理测试项目输出并重建
dotnet clean d:\ESOP\SW-ESOP\server\Esop.Api.Tests\Esop.Api.Tests.csproj -c Release
Remove-Item -Path "d:\ESOP\SW-ESOP\server\Esop.Api.Tests\bin" -Recurse -Force -ErrorAction SilentlyContinue
Remove-Item -Path "d:\ESOP\SW-ESOP\server\Esop.Api.Tests\obj" -Recurse -Force -ErrorAction SilentlyContinue
dotnet restore d:\ESOP\SW-ESOP\server\Esop.Api.Tests\Esop.Api.Tests.csproj
dotnet build d:\ESOP\SW-ESOP\server\Esop.Api.Tests\Esop.Api.Tests.csproj -c Release
dotnet test d:\ESOP\SW-ESOP\server\Esop.Api.Tests\Esop.Api.Tests.csproj -c Release --no-build

# 若仍有问题，可在干净环境（CI/容器）执行测试，或关闭 IDE 的测试宿主后重试
```
## API 速览（示例）
- GET /api/process/types
- GET /api/process/equipments?processType=SJ
- GET /api/devices/register-info?ip=192.168.1.100&mac=A1:B2&processType=SJ&equipmentId=PE001
- POST /api/devices/register
- POST /api/devices/login
- GET /api/workorders/today?deviceCode=SJ-ESOP-DEVIC-0001
- GET /api/documents/queue

## 下一步
- 接入 SqlSugar 实体与 CodeFirst 同步数据库（见根目录《数据库设计.sql》）
- 增加 Ftp/Sftp 同步后台服务与文档版本管理
- 接入 SignalR 通知前端实时刷新
- 丰富设备/工单/文档日志与性能指标
