using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Esop.Api.Models.Dtos.Dictionary;
using Esop.Api.Models.Entities;

namespace Esop.Api.Services.Interfaces.Dictionary
{
    /// <summary>
    /// 字典服务接口，提供字典分类和项的 CRUD 操作。
    /// </summary>
    public interface IDictionaryService
    {
        /// <summary>
        /// 异步获取字典分类列表，支持分页查询。
        /// <param name="keyword">分类名称或描述的关键词，用于模糊查询。</param>
        /// <param name="isEnabled">是否查询启用的分类。</param>
        /// <returns>包含字典分类信息的分页结果列表。</returns>
        /// </summary>

        Task<List<DictionaryCategoryResponseDto>> GetCategoriesAsync(string? keyword = null, bool? isEnabled = null);

        /// <summary>
        /// 异步获取字典分类详情。
        /// <param name="id">分类ID</param>
        /// <returns>包含字典分类详细信息的响应模型。</returns>
        /// </summary>

        Task<DictionaryCategoryResponseDto> GetCategoryByIdAsync(Guid id);

        /// <summary>
        /// 异步创建字典分类。
        /// <param name="request">包含分类名称、描述、是否启用等信息的请求模型。</param>
        /// <returns>新创建分类的ID。</returns>
        /// </summary>

        Task<Guid> CreateCategoryAsync(CreateDictionaryCategoryRequestDto request);

        /// <summary>
        /// 异步更新字典分类。
        /// <param name="id">分类ID</param>
        /// <param name="request">包含更新后的分类名称、描述、是否启用等信息的请求模型。</param>
        /// <returns>是否更新成功。</returns>
        /// </summary>
        Task<bool> UpdateCategoryAsync(Guid id, UpdateDictionaryCategoryRequestDto request);

        /// <summary>
        /// 异步删除字典分类。
        /// <param name="id">分类ID</param>
        /// <returns>是否删除成功。</returns>
        /// </summary>

        Task<bool> DeleteCategoryAsync(Guid id);

        /// <summary>
        /// 异步获取字典项列表。
        /// <param name="categoryId">分类ID</param>
        /// <param name="keyword">关键词</param>
        /// <param name="isEnabled">是否启用</param>
        /// <returns>字典项列表</returns>
        /// </summary>

        Task<List<DictionaryResponseDto>> GetDictionariesAsync(Guid? categoryId = null, string? keyword = null, bool? isEnabled = null);

        /// <summary>
        /// 异步获取字典项详情。
        /// <param name="id">字典项ID</param>
        /// <returns>字典项信息</returns>
        /// </summary>

        Task<DictionaryResponseDto> GetDictionaryByIdAsync(Guid id);

        /// <summary>
        /// 异步创建字典项。
        /// <param name="request">包含字典项名称、值、所属分类、是否启用等信息的请求模型。</param>
        /// <returns>新创建字典项的ID。</returns>
        /// </summary>

        Task<Guid> CreateDictionaryAsync(CreateDictionaryRequestDto request);

        /// <summary>
        /// 异步更新字典项。
        /// <param name="id">字典项ID</param>
        /// <param name="request">包含更新后的字典项名称、值、是否启用等信息的请求模型。</param>
        /// <returns>是否更新成功。</returns>
        /// </summary>

        Task<bool> UpdateDictionaryAsync(Guid id, UpdateDictionaryRequestDto request);

        /// <summary>
        /// 异步删除字典项。
        /// <param name="id">字典项ID</param>
        /// <returns>是否删除成功。</returns>
        /// </summary>

        Task<bool> DeleteDictionaryAsync(Guid id);

        /// <summary>
        /// 异步获取指定分类下的字典项列表。
       /// <param name="categoryCode">字典分类代码</param>
        /// <param name="isEnabled">是否查询启用的字典项</param>
        /// <returns>包含字典项信息的列表</returns>
        /// </summary>

        Task<List<DictionaryResponseDto>> GetDictionariesByCategoryCodeAsync(string categoryCode, bool? isEnabled = null);

        /// <summary>
        /// 异步获取字典分类树形结构。
        /// <returns>包含树形结构的字典分类列表。</returns>
        /// </summary>
        Task<List<DictionaryCategoryResponseDto>> GetCategoryTreeAsync();
    }
}
