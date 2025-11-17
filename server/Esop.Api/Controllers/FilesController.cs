using Microsoft.AspNetCore.Mvc;
using Microsoft.Net.Http.Headers;
using Microsoft.Extensions.Configuration;

namespace Esop.Api.Controllers
{
    /// <summary>
    /// 格式支持 Range/ETag 的文件控制器
    /// 确保 206 状态码正确返回，解决部分浏览器缓存文件中间部分的某些问题
    /// </summary>
    [ApiController]
    [Route("api/files")] 
    public class FilesController : ControllerBase
    {
        private readonly IWebHostEnvironment _env;
        private readonly IConfiguration _config;
        public FilesController(IWebHostEnvironment env, IConfiguration config)
        {
            _env = env; _config = config;
        }

        /// <summary>
        /// 获取文件，支持 Range/ETag 格式，docType 示例：SOP/INSPECT/TECH_CARD 等
        /// </summary>
        /// <param name="docType">文件类型目录</param>
        /// <param name="fileName">文件名称，允许字母数字下划线点横线等字符</param>
        [HttpGet("{docType}/{fileName}")]
        [ProducesResponseType(typeof(FileStreamResult), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status206PartialContent)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public IActionResult Get(string docType, string fileName)
        {
            if (string.IsNullOrWhiteSpace(docType) || string.IsNullOrWhiteSpace(fileName))
                return NotFound();
            if (!System.Text.RegularExpressions.Regex.IsMatch(fileName, "^[A-Za-z0-9_.-]+$"))
                return NotFound();

            var contentRoot = Path.Combine(_env.ContentRootPath, "Content", "docs", docType);
            var physical = Path.Combine(contentRoot, fileName);
            if (!System.IO.File.Exists(physical)) return NotFound();

            var fi = new FileInfo(physical);
            var weakTag = $"\"{fi.LastWriteTimeUtc.Ticks:x}-{fi.Length:x}\""; // 注意：Tag 需要加上 W/ 表示弱验证
            var etag = EntityTagHeaderValue.Parse($"W/{weakTag}");

            // If-None-Match 304 支持，进行比较，如果有一项匹配则返回 未修改
            var reqHeaders = Request.GetTypedHeaders();
            if (reqHeaders.IfNoneMatch != null && reqHeaders.IfNoneMatch.Any(tag => tag.Tag.Equals(etag.Tag, StringComparison.Ordinal)))
            {
                var respH = Response.GetTypedHeaders();
                respH.ETag = etag;
                Response.Headers["Accept-Ranges"] = "bytes";
                Response.Headers[HeaderNames.CacheControl] = "public, max-age=86400";
                return StatusCode(StatusCodes.Status304NotModified);
            }

            // 可选：按字节限速，默认 0 时表示不限制，支持 Range
            var bps = _config.GetValue<long?>("Esop:RateLimit:Downloads:BytesPerSecond") ?? 0;
            if (bps > 0)
            {
                return StreamWithThrottle(fi, etag, bps);
            }

            // 默认情况下直接返回文件，支持 206 Range
            var typed = Response.GetTypedHeaders();
            typed.ETag = etag;
            Response.Headers["Accept-Ranges"] = "bytes";
            Response.Headers[HeaderNames.CacheControl] = "public, max-age=86400";
            var contentType = "application/pdf"; // 目前只支持PDF
            return PhysicalFile(physical, contentType, enableRangeProcessing: true);
        }

        private IActionResult StreamWithThrottle(FileInfo fi, EntityTagHeaderValue etag, long bytesPerSecond)
        {
            var path = fi.FullName;
            long total = fi.Length;
            long start = 0, end = total - 1;
            var hasRange = false;

            var rangeHeader = Request.Headers[HeaderNames.Range].ToString();
            if (!string.IsNullOrEmpty(rangeHeader) && rangeHeader.StartsWith("bytes="))
            {
                // 支持格式 bytes=START-END / bytes=START-
                hasRange = true;
                var part = rangeHeader.Substring("bytes=".Length);
                var arr = part.Split('-', 2);
                if (long.TryParse(arr[0], out var s)) start = Math.Clamp(s, 0, total - 1);
                if (arr.Length > 1 && long.TryParse(arr[1], out var e)) end = Math.Clamp(e, start, total - 1);
                else end = total - 1;
            }

            var length = end - start + 1;
            var respH = Response.GetTypedHeaders();
            respH.ETag = etag;
            Response.Headers[HeaderNames.AcceptRanges] = "bytes";
            Response.Headers[HeaderNames.CacheControl] = "public, max-age=86400";
            Response.ContentType = "application/pdf";
            if (hasRange)
            {
                Response.StatusCode = StatusCodes.Status206PartialContent;
                Response.Headers[HeaderNames.ContentRange] = $"bytes {start}-{end}/{total}";
            }
            else
            {
                Response.StatusCode = StatusCodes.Status200OK;
            }
            Response.Headers[HeaderNames.ContentLength] = length.ToString();

            const int chunkSize = 64 * 1024; // 64KB
            var sw = System.Diagnostics.Stopwatch.StartNew();
            long sent = 0;

            using (var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                fs.Seek(start, SeekOrigin.Begin);
                var buffer = new byte[chunkSize];
                while (sent < length)
                {
                    var toRead = (int)Math.Min(chunkSize, length - sent);
                    var read = fs.Read(buffer, 0, toRead);
                    if (read <= 0) break;
                    Response.Body.Write(buffer, 0, read);
                    sent += read;

                    // 按字节限速，计算应该等待的时间，单位毫秒，基于 bytesPerSecond
                    var expectedMs = (sent * 1000.0) / bytesPerSecond;
                    var elapsedMs = sw.Elapsed.TotalMilliseconds;
                    if (expectedMs > elapsedMs)
                    {
                        var delay = expectedMs - elapsedMs;
                        if (delay > 1) System.Threading.Thread.Sleep((int)Math.Min(delay, 200));
                    }
                }
            }
            return new EmptyResult();
        }
    }
}
