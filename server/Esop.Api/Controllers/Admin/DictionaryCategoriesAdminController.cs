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
    /// 字典分类管理控制器
    /// </summary>
    [Route("api/admin/dictionary-categories")]
    [ApiController]
    public class DictionaryCategoriesAdminController : ControllerBase
    {
        private readonly IDictionaryService _dictionaryService;
        private readonly ISqlSugarClient _db;

        public DictionaryCategoriesAdminController(IDictionaryService dictionaryService, ISqlSugarClient db)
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
        /// </summary>
        private ActionResult RequireAdmin()
        {
            var u = TryAdmin();
            return string.IsNullOrWhiteSpace(u) ? BadRequest(new { message = "X-Admin-User header required" }) : null!;
        }

        /// <summary>
        /// 获取字典分类树形结构
        /// </summary>
        /// <returns>字典分类树形结构</returns>
        [HttpGet("tree")]
        public async Task<ActionResult<List<DictionaryCategoryResponseDto>>> GetTree()
        {
            var adminCheck = RequireAdmin(); if (adminCheck != null) return adminCheck;
            
            var categoryTree = await _dictionaryService.GetCategoryTreeAsync();
            return Ok(new { data = categoryTree });
        }

        /// <summary>
        /// 获取字典分类列表
        /// </summary>
        /// <param name="keyword">关键词</param>
        /// <param name="isEnabled">启用状态</param>
        /// <returns>字典分类列表</returns>
        [HttpGet]
        public async Task<ActionResult<List<DictionaryCategoryResponseDto>>> List(
            [FromQuery] string? keyword = null,
            [FromQuery] bool? isEnabled = null)
        {
            var adminCheck = RequireAdmin(); if (adminCheck != null) return adminCheck;
            
            var categories = await _dictionaryService.GetCategoriesAsync(keyword, isEnabled);
            return Ok(new { data = categories });
        }

        /// <summary>
        /// 根据ID获取字典分类详情
        /// </summary>
        /// <param name="id">分类ID</param>
        /// <returns>字典分类详情</returns>
        [HttpGet("{id:guid}")]
        public async Task<ActionResult<DictionaryCategoryResponseDto>> GetById(Guid id)
        {
            RequireAdmin();
            
            var category = await _dictionaryService.GetCategoryByIdAsync(id);
            return Ok(category);
        }

        /// <summary>
        /// 创建字典分类
        /// </summary>
        /// <param name="request">创建请求</param>
        /// <returns>创建结果</returns>
        [HttpPost]
        public async Task<IActionResult> Create([FromBody] CreateDictionaryCategoryRequestDto request)
        {
            var adminResult = RequireAdmin();
            if (adminResult != null) return adminResult;
            
            var categoryId = await _dictionaryService.CreateCategoryAsync(request);
            var category = await _dictionaryService.GetCategoryByIdAsync(categoryId);
            return CreatedAtAction(nameof(GetById), new { id = categoryId }, category);
        }

        /// <summary>
        /// 更新字典分类
        /// </summary>
        /// <param name="id">分类ID</param>
        /// <param name="request">更新请求</param>
        /// <returns>更新结果</returns>
        [HttpPut("{id:guid}")]
        public async Task<ActionResult<DictionaryCategoryResponseDto>> Update(Guid id, [FromBody] UpdateDictionaryCategoryRequestDto request)
        {
            RequireAdmin();
            
            var category = await _dictionaryService.UpdateCategoryAsync(id, request);
            return Ok(category);
        }

        /// <summary>
        /// 删除字典分类
        /// </summary>
        /// <param name="id">分类ID</param>
        /// <returns>删除结果</returns>
        [HttpDelete("{id:guid}")]
        public async Task<ActionResult> Delete(Guid id)
        {
            var adminResult = RequireAdmin();
            if (adminResult != null) return adminResult;
            
            try
            {
                await _dictionaryService.GetCategoryByIdAsync(id);
            }
            catch (InvalidOperationException)
            {
                return NotFound();
            }

            try
            {
                await _dictionaryService.DeleteCategoryAsync(id);
                return NoContent();
            }
            catch (InvalidOperationException ex)
            {
                return Conflict(new { message = ex.Message });
            }
        }
    }
}