using Microsoft.AspNetCore.Mvc;
using SqlSugar;

namespace Esop.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class HealthController : ControllerBase
{
    private readonly SqlSugarClient _db;
    private readonly IWebHostEnvironment _env;

    public HealthController(SqlSugarClient db, IWebHostEnvironment env)
    {
        _db = db; _env = env;
    }

    /// <summary>
    /// 存活探针Liveness，用于检测服务是否存活/是否可用
    /// </summary>
    [HttpGet("live")]
    public IActionResult Live() => Ok(new { status = "OK", time = DateTime.Now });

    /// <summary>
    /// 就绪探针Readiness，用于检测数据库连接是否正常及内容目录是否存在
    /// </summary>
    [HttpGet("ready")]
    public IActionResult Ready()
    {
        var contentRoot = Path.Combine(_env.ContentRootPath, "Content");
        bool dbOk = false;
        try { _ = _db.Ado.GetInt("select 1"); dbOk = true; } catch { dbOk = false; }
        var contentOk = Directory.Exists(contentRoot);
        if (dbOk && contentOk) return Ok(new { status = "OK", db = dbOk, content = contentOk });
        return StatusCode(503, new { status = "UNAVAILABLE", db = dbOk, content = contentOk });
    }

    /// <summary>
    /// 健康检查Health，返回服务名称、版本、环境、时间戳、数据库连接状态、内容目录状态等信息
    /// </summary>
    [HttpGet]
    public IActionResult Index()
    {
        var asm = typeof(Program).Assembly.GetName();
        var contentRoot = Path.Combine(_env.ContentRootPath, "Content");
        bool dbOk = false;
        try { _ = _db.Ado.GetInt("select 1"); dbOk = true; } catch { dbOk = false; }
        return Ok(new
        {
            service = asm.Name,
            version = asm.Version?.ToString(),
            env = _env.EnvironmentName,
            time = DateTime.Now,
            db = dbOk,
            contentDir = contentRoot,
            contentExists = Directory.Exists(contentRoot)
        });
    }
}
