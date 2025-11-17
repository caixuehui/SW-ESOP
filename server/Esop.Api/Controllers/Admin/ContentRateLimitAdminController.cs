using Microsoft.AspNetCore.Mvc;

namespace Esop.Api.Controllers.Admin
{
    /// <summary>
    /// 内容速率限制管理接口，支持Admin权限访问
    /// </summary>
    [ApiController]
    [ApiExplorerSettings(GroupName = "Admin")]
    [Route("api/admin/rate-limit/content")]
    public class ContentRateLimitAdminController : ControllerBase
    {
        private readonly Esop.Api.Infrastructure.RateLimiting.ContentRateLimitManager _manager;
        public ContentRateLimitAdminController(Esop.Api.Infrastructure.RateLimiting.ContentRateLimitManager manager)
        {
            _manager = manager;
        }

        public record UpdateContentLimitRequest(int Limit);
        public record ContentLimitResponse(int Limit);

        /// <summary>获取当前 /content 速率限制值</summary>
        [HttpGet]
        [ProducesResponseType(typeof(ContentLimitResponse), StatusCodes.Status200OK)]
        public IActionResult Get() => Ok(new ContentLimitResponse(_manager.CurrentLimit));

        /// <summary>更新 /content 速率限制值，范围1-50</summary>
        [HttpPut]
        [ProducesResponseType(typeof(ContentLimitResponse), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        public IActionResult Put([FromBody] UpdateContentLimitRequest body)
        {
            var limit = body?.Limit ?? 0;
            if (limit < 1 || limit > 200) 
                return BadRequest("limit must be between 1 and 200");
            _manager.UpdateLimit(limit);
            return Ok(new ContentLimitResponse(_manager.CurrentLimit));
        }
    }
}
