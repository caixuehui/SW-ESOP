using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using SqlSugar;
using Esop.Api.Models.Dtos.Dictionary;
using Esop.Api.Services.Interfaces.Dictionary;

namespace Esop.Api.Controllers.Admin
{
    /// <summary>
    /// 字典管理控制器
    /// </summary>
    [Route("api/admin/dictionaries")]
    [ApiController]
    public class DictionariesAdminController : ControllerBase
    {
        private readonly IDictionaryService _dictionaryService;
        private readonly ISqlSugarClient _db;

        public DictionariesAdminController(IDictionaryService dictionaryService, ISqlSugarClient db)
        {
            _dictionaryService = dictionaryService;
            _db = db;
        }

        /// <summary>
        /// 检查管理员权限
        /// </summary>
        private string? TryAdmin() => Request.Headers.TryGetValue("X-Admin-User", out var v) ? v.ToString() : null;

        /// <summary>
        /// 要求管理员权限
        /// </summary>dictionaries
        private ActionResult? RequireAdmin()
        {
            var u = TryAdmin();
            return string.IsNullOrWhiteSpace(u) ? BadRequest(new { message = "X-Admin-User header required" }) : null;
        }

        /// <summary>
        /// 获取字典列表
        /// </summary>
        /// <param name="categoryId">分类ID</param>
        /// <param name="keyword">关键词</param>
        /// <param name="isEnabled">启用状态</param>
        /// <returns>字典列表</returns>
        [HttpGet]
        public async Task<ActionResult<List<DictionaryResponseDto>>> List(
            [FromQuery] Guid? categoryId = null,
            [FromQuery] string? keyword = null,
            [FromQuery] bool? isEnabled = null)
        {
            var adminResult = RequireAdmin();
            if (adminResult != null) return adminResult;
            
            var dictionaries = await _dictionaryService.GetDictionariesAsync(categoryId, keyword, isEnabled);
            return Ok(dictionaries);
        }

        /// <summary>
        /// 根据类别代码获取字典列表
        /// </summary>
        /// <param name="categoryCode">类别代码</param>
        /// <param name="isEnabled">启用状态</param>
        /// <returns>字典列表</returns>
        [HttpGet("by-category-code/{categoryCode}")]
        public async Task<ActionResult<List<DictionaryResponseDto>>> GetByCategoryCode(
            string categoryCode,
            [FromQuery] bool? isEnabled = null)
        {
            var adminResult = RequireAdmin();
            if (adminResult != null) return adminResult;
            
            var dictionaries = await _dictionaryService.GetDictionariesByCategoryCodeAsync(categoryCode, isEnabled);
            return Ok(dictionaries);
        }

        /// <summary>
        /// 根据ID获取字典详情
        /// </summary>
        /// <param name="id">字典ID</param>
        /// <returns>字典详情</returns>
        [HttpGet("{id:guid}")]
        public async Task<ActionResult<DictionaryResponseDto>> GetById(Guid id)
        {
            var adminResult = RequireAdmin();
            if (adminResult != null) return adminResult;
            
            var dictionary = await _dictionaryService.GetDictionaryByIdAsync(id);
            return Ok(dictionary);
        }

        /// <summary>
        /// 创建字典
        /// </summary>
        /// <param name="request">创建请求</param>
        /// <returns>创建结果</returns>
        [HttpPost]
        public async Task<IActionResult> Create([FromBody] CreateDictionaryRequestDto request)
        {
            var adminResult = RequireAdmin();
            if (adminResult != null) return adminResult;
            
            var dictionaryId = await _dictionaryService.CreateDictionaryAsync(request);
            var dictionary = await _dictionaryService.GetDictionaryByIdAsync(dictionaryId);
            return CreatedAtAction(nameof(GetById), new { id = dictionaryId }, dictionary);
        }

        /// <summary>
        /// 更新字典
        /// </summary>
        /// <param name="id">字典ID</param>
        /// <param name="request">更新请求</param>
        /// <returns>更新结果</returns>
        [HttpPut("{id:guid}")]
        public async Task<ActionResult<DictionaryResponseDto>> Update(Guid id, [FromBody] UpdateDictionaryRequestDto request)
        {
            var adminResult = RequireAdmin();
            if (adminResult != null) return adminResult;
            
            var dictionary = await _dictionaryService.UpdateDictionaryAsync(id, request);
            return Ok(dictionary);
        }

        /// <summary>
        /// 删除字典
        /// </summary>
        /// <param name="id">字典ID</param>
        /// <returns>删除结果</returns>
        [HttpDelete("{id:guid}")]
        public async Task<ActionResult> Delete(Guid id)
        {
            var adminResult = RequireAdmin();
            if (adminResult != null) return adminResult;
            
            var dictionary = await _dictionaryService.GetDictionaryByIdAsync(id);
            if (dictionary == null)
            {
                return NotFound();
            }

            await _dictionaryService.DeleteDictionaryAsync(id);
            return NoContent();
        }
    }
}