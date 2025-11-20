using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using SqlSugar;
using Esop.Api.Models.Dtos.Dictionary;
using Esop.Api.Models.Entities;
using Esop.Api.Services.Interfaces.Dictionary;
using Microsoft.Extensions.Logging;

namespace Esop.Api.Services.Impl.Dictionary
{
    
    /// <summary>
    /// 字典类别服务实现类
    /// </summary>
    public class DictionaryService : IDictionaryService
    {
        private readonly ISqlSugarClient _db;
        private readonly ILogger<DictionaryService> _logger;

        public DictionaryService(ISqlSugarClient db, ILogger<DictionaryService> logger)
        {
            _db = db;
            _logger = logger;
        }

        /// <summary>
        /// 获取字典类别树形结构
        /// </summary>
        public async Task<List<DictionaryCategoryResponseDto>> GetCategoryTreeAsync()
        {
            var categories = await _db.Queryable<Esop.Api.Models.Entities.DictionaryCategory>()
                .Where(x => !x.IsDelete)
                .OrderBy(x => x.SortOrder)
                .ToListAsync();

            var categoryDtos = categories.Select(c => new DictionaryCategoryResponseDto
            {
                Id = c.Id,
                CategoryCode = c.CategoryCode,
                CategoryName = c.CategoryName,
                Description = c.Description ?? string.Empty,
                SortOrder = c.SortOrder,
                IsEnabled = c.IsEnabled,
                ParentId = c.ParentId,
                Remark = c.Remark ?? string.Empty,
                CreatedAt = c.CreatedAt ?? DateTime.Now,
                UpdatedAt = c.UpdatedAt ?? DateTime.Now
            }).ToList();

            // 构建树形结构
            return BuildCategoryTree(categoryDtos);
        }

        /// <summary>
        /// 构建分类树形结构
        /// </summary>
        private List<DictionaryCategoryResponseDto> BuildCategoryTree(List<DictionaryCategoryResponseDto> categories)
        {
            var rootCategories = categories.Where(c => c.ParentId == null).ToList();
            foreach (var root in rootCategories)
            {
                BuildTreeRecursive(root, categories);
            }
            return rootCategories;
        }

        /// <summary>
        /// 递归构建树形结构
        /// </summary>
        private void BuildTreeRecursive(DictionaryCategoryResponseDto parent, List<DictionaryCategoryResponseDto> categories)
        {
            var children = categories.Where(c => c.ParentId == parent.Id).ToList();
            parent.Children = children;
            foreach (var child in children)
            {
                BuildTreeRecursive(child, categories);
            }
        }

        /// <summary>
        /// 获取字典类别列表
        /// </summary>
        public async Task<List<DictionaryCategoryResponseDto>> GetCategoriesAsync(string? keyword = null, bool? isEnabled = null)
        {
            var query = _db.Queryable<Esop.Api.Models.Entities.DictionaryCategory>()
                .WhereIF(!string.IsNullOrEmpty(keyword), x => 
                    x.CategoryCode.Contains(keyword!) || x.CategoryName.Contains(keyword!))
                .WhereIF(isEnabled.HasValue, x => x.IsEnabled == isEnabled!.Value)
                .Where(x => !x.IsDelete);

            var categories = await query.ToListAsync();
            
            return categories.Select(c => new DictionaryCategoryResponseDto
            {
                Id = c.Id,
                CategoryCode = c.CategoryCode,
                CategoryName = c.CategoryName,
                Description = c.Description ?? string.Empty,
                SortOrder = c.SortOrder,
                IsEnabled = c.IsEnabled,
                Remark = c.Remark ?? string.Empty,
                CreatedAt = c.CreatedAt ?? DateTime.Now,
                UpdatedAt = c.UpdatedAt ?? DateTime.Now
            }).ToList();
        }

        /// <summary>
        /// 根据ID获取字典类别
        /// </summary>
        public async Task<DictionaryCategoryResponseDto> GetCategoryByIdAsync(Guid id)
        {
            var category = await _db.Queryable<Esop.Api.Models.Entities.DictionaryCategory>()
                .Where(x => x.Id == id && !x.IsDelete)
                .FirstAsync();

            if (category == null)
            {
                throw new InvalidOperationException($"未找到ID为{id}的字典类别");
            }

            return new DictionaryCategoryResponseDto
            {
                Id = category.Id,
                CategoryCode = category.CategoryCode,
                CategoryName = category.CategoryName,
                Description = category.Description,
                SortOrder = category.SortOrder,
                IsEnabled = category.IsEnabled,
                Remark = category.Remark,
                CreatedAt = category.CreatedAt ?? DateTime.Now,
                UpdatedAt = category.UpdatedAt ?? DateTime.Now
            };
        }



        /// <summary>
        /// 创建字典类别
        /// </summary>
        public async Task<Guid> CreateCategoryAsync(CreateDictionaryCategoryRequestDto request)
        {
            // 判断类别编码是否存在
            var exists = await _db.Queryable<Esop.Api.Models.Entities.DictionaryCategory>()
                .Where(x => x.CategoryCode == request.CategoryCode && !x.IsDelete)
                .AnyAsync();

            if (exists)
            {
                throw new InvalidOperationException($"类别编码 '{request.CategoryCode}' 已存在，请使用其他编码");
            }

            var category = new Esop.Api.Models.Entities.DictionaryCategory
            {
                Id = Guid.NewGuid(),
                CategoryCode = request.CategoryCode,
                CategoryName = request.CategoryName,
                Description = request.Description,
                SortOrder = request.SortOrder,
                IsEnabled = request.IsEnabled,
                Remark = request.Remark,
                ParentId = request.ParentId,
                CreatedBy = "System", // 实际项目中应获取当前用户信息
                CreatedAt = DateTime.UtcNow,
                UpdatedBy = "System",
                UpdatedAt = DateTime.UtcNow
            };

            var result = await _db.Insertable(category).ExecuteReturnIdentityAsync();
            
            _logger.LogInformation("创建字典类别成功，ID为{Id}，类别编码为{Code}", category.Id, category.CategoryCode);
            return category.Id;
        }

        /// <summary>
        /// 更新字典类别
        /// </summary>
        public async Task<bool> UpdateCategoryAsync(Guid id, UpdateDictionaryCategoryRequestDto request)
        {
            var category = await _db.Queryable<Esop.Api.Models.Entities.DictionaryCategory>()
                .Where(x => x.Id == id && !x.IsDelete)
                .FirstAsync();

            if (category == null)
            {
                _logger.LogWarning("未找到ID为{Id}的字典类别", id);
                return false;
            }

            category.CategoryName = request.CategoryName;
            category.Description = request.Description;
            category.SortOrder = request.SortOrder;
            category.IsEnabled = request.IsEnabled;
            category.Remark = request.Remark;
            category.ParentId = request.ParentId;
            category.UpdatedAt = DateTime.Now;
            category.UpdatedBy = "System"; // 实际项目中应获取当前用户信息

            var result = await _db.Updateable(category).ExecuteCommandAsync() > 0;
            
            if (result)
            {
                _logger.LogInformation("更新字典成功，ID为{Id}", id);
            }
            else
            {
                _logger.LogWarning("更新字典失败，ID为{Id}", id);
            }

            return result;
        }

        /// <summary>
        /// 删除字典类别
        /// </summary>
        public async Task<bool> DeleteCategoryAsync(Guid id)
        {
            var hasChildren = await _db.Queryable<DictionaryCategory>()
                .Where(x => x.ParentId == id && !x.IsDelete)
                .AnyAsync();

            if (hasChildren)
            {
                throw new InvalidOperationException("该类别存在下级分类，无法删除");
            }

            var hasDictionaries = await _db.Queryable<Esop.Api.Models.Entities.Dictionary>()
                .Where(x => x.CategoryId == id && !x.IsDelete)
                .AnyAsync();

            if (hasDictionaries)
            {
                throw new InvalidOperationException("该类别下存在字典数据，无法删除");
            }

            var result = await _db.Updateable<DictionaryCategory>()
                .SetColumns(x => new DictionaryCategory
                {
                    IsDelete = true,
                    UpdatedAt = DateTime.Now,
                    UpdatedBy = "System"
                })
                .Where(x => x.Id == id && !x.IsDelete)
                .ExecuteCommandAsync() > 0;

            if (result)
            {
                _logger.LogInformation("删除字典成功，ID为{Id}", id);
            }
            else
            {
                _logger.LogWarning("删除字典失败，ID为{Id}", id);
            }

            return result;
        }

        /// <summary>
        /// 获取字典列表
        /// </summary>
        public async Task<List<DictionaryResponseDto>> GetDictionariesAsync(Guid? categoryId = null, string? keyword = null, bool? isEnabled = null)
        {
            var query = _db.Queryable<Esop.Api.Models.Entities.Dictionary, DictionaryCategory>((dict, category) => 
                    new JoinQueryInfos(JoinType.Left, dict.CategoryId == category.Id))
                .WhereIF(categoryId.HasValue, (dict, category) => dict.CategoryId == categoryId!.Value)
                .WhereIF(!string.IsNullOrEmpty(keyword), (dict, category) => 
                    dict.DictCode.Contains(keyword!) || dict.DictName.Contains(keyword!) || dict.DictValue.Contains(keyword!))
                .WhereIF(isEnabled.HasValue, (dict, category) => dict.IsEnabled == isEnabled!.Value)
                .Where((dict, category) => !dict.IsDelete && !category.IsDelete);

            var dictionaries = await query.Select((dict, category) => new DictionaryResponseDto
            {
                Id = dict.Id,
                CategoryId = dict.CategoryId,
                CategoryName = category.CategoryName ?? string.Empty,
                DictCode = dict.DictCode,
                DictName = dict.DictName,
                DictValue = dict.DictValue,
                Description = dict.Description ?? string.Empty,
                SortOrder = dict.SortOrder,
                IsEnabled = dict.IsEnabled,
                CreatedAt = dict.CreatedAt ?? DateTime.Now,
                UpdatedAt = dict.UpdatedAt ?? DateTime.Now
            }).ToListAsync();

            return dictionaries;
        }

        /// <summary>
        /// 根据ID获取字典详情
        /// </summary>
        public async Task<DictionaryResponseDto> GetDictionaryByIdAsync(Guid id)
        {
            var dictionary = await _db.Queryable<Esop.Api.Models.Entities.Dictionary, Esop.Api.Models.Entities.DictionaryCategory>((dict, category) => 
                    new JoinQueryInfos(JoinType.Left, dict.CategoryId == category.Id))
                .Where((dict, category) => dict.Id == id && !dict.IsDelete && !category.IsDelete)
                .Select((dict, category) => new DictionaryResponseDto
                {
                    Id = dict.Id,
                    CategoryId = dict.CategoryId,
                    CategoryName = category.CategoryName,
                    DictCode = dict.DictCode,
                    DictName = dict.DictName,
                    DictValue = dict.DictValue,
                    Description = dict.Description,
                    SortOrder = dict.SortOrder,
                    IsEnabled = dict.IsEnabled,
                    CreatedAt = dict.CreatedAt ?? DateTime.Now,
                    UpdatedAt = dict.UpdatedAt ?? DateTime.Now
                })
                .FirstAsync();

            return dictionary;
        }

        /// <summary>
        /// 创建字典
        /// </summary>
        public async Task<Guid> CreateDictionaryAsync(CreateDictionaryRequestDto request)
        {
            // 字典类别是否存在
            var categoryExists = await _db.Queryable<Esop.Api.Models.Entities.DictionaryCategory>()
                .Where(x => x.Id == request.CategoryId && !x.IsDelete)
                .AnyAsync();

            if (!categoryExists)
            {
                throw new InvalidOperationException($"指定类别ID为{request.CategoryId}的字典类别不存在");
            }

            // 字典编码是否存在
            var codeExists = await _db.Queryable<Esop.Api.Models.Entities.Dictionary>()
                .Where(x => x.CategoryId == request.CategoryId && x.DictCode == request.DictCode && !x.IsDelete)
                .AnyAsync();

            if (codeExists)
            {
                throw new InvalidOperationException($"指定类别下字典编码'{request.DictCode}'已存在");
            }

            var dictionary = new Esop.Api.Models.Entities.Dictionary
            {
                Id = Guid.NewGuid(),
                CategoryId = request.CategoryId,
                DictCode = request.DictCode ?? string.Empty,
                DictName = request.DictName ?? string.Empty,
                DictValue = request.DictValue ?? string.Empty,
                Description = request.Description ?? string.Empty,
                SortOrder = request.SortOrder,
                IsEnabled = request.IsEnabled,
                Remark = request.Remark ?? string.Empty,
                CreatedBy = "System", // 实际项目中应从对应用户信息中获取
                CreatedAt = DateTime.UtcNow,
                UpdatedBy = "System",
                UpdatedAt = DateTime.UtcNow
            };

            var result = await _db.Insertable(dictionary).ExecuteReturnIdentityAsync();

            _logger.LogInformation("创建字典成功，ID为{Id}，字典编码为{Code}", dictionary.Id, dictionary.DictCode);
            return dictionary.Id;
        }

        /// <summary>
        /// 更新字典   
        /// <param name="id">字典ID</param>
        /// <param name="request">更新字典请求DTO</param>
        /// <returns>是否更新成功</returns>
        /// </summary>

        public async Task<bool> UpdateDictionaryAsync(Guid id, UpdateDictionaryRequestDto request)
        {
            var dictionary = await _db.Queryable<Esop.Api.Models.Entities.Dictionary>()
                .Where(x => x.Id == id && !x.IsDelete)
                .FirstAsync();

            if (dictionary == null)
            {
                _logger.LogWarning("未找到ID为{Id}的字典", id);
                return false;
            }

            var categoryExists = await _db.Queryable<DictionaryCategory>()
                .Where(x => x.Id == request.CategoryId && !x.IsDelete)
                .AnyAsync();

            if (!categoryExists)
            {
                throw new InvalidOperationException($"指定类别ID为{request.CategoryId}的字典类别不存在");
            }

            var duplicateCode = await _db.Queryable<Esop.Api.Models.Entities.Dictionary>()
                .Where(x => x.CategoryId == request.CategoryId && x.DictCode == dictionary.DictCode && x.Id != id && !x.IsDelete)
                .AnyAsync();

            if (duplicateCode)
            {
                throw new InvalidOperationException($"指定类别下字典编码'{dictionary.DictCode}'已存在");
            }

            dictionary.CategoryId = request.CategoryId;
            dictionary.DictName = request.DictName ?? string.Empty;
            dictionary.DictValue = request.DictValue ?? string.Empty;
            dictionary.Description = request.Description ?? string.Empty;
            dictionary.SortOrder = request.SortOrder;
            dictionary.IsEnabled = request.IsEnabled;
            dictionary.Remark = request.Remark ?? string.Empty;
            dictionary.UpdatedBy = "System"; // 实际项目中应从对应用户信息中获取
            dictionary.UpdatedAt = DateTime.Now;

            var result = await _db.Updateable(dictionary).ExecuteCommandAsync();

            _logger.LogInformation("更新字典成功，ID为{Id}", id);
            return result > 0;
        }


        /// <summary>
        /// 删除字典
        /// <param name="id">字典ID</param>
        /// <returns>是否删除成功</returns>
        /// </summary>
        public async Task<bool> DeleteDictionaryAsync(Guid id)
        {
            var dictionary = await _db.Queryable<Esop.Api.Models.Entities.Dictionary>()
                .Where(x => x.Id == id && !x.IsDelete)
                .FirstAsync();

            if (dictionary == null)
            {
                _logger.LogWarning("未找到ID为{Id}的字典", id);
                return false;
            }

            dictionary.IsDelete = true;
            dictionary.UpdatedBy = "System"; // 实际项目中应从对应用户信息中获取
            dictionary.UpdatedAt = DateTime.Now;

            var result = await _db.Updateable(dictionary).ExecuteCommandAsync();

            _logger.LogInformation("删除字典成功，ID为{Id}", id);
            return result > 0;
        }

        /// <summary>
        /// 根据类别代码获取字典列表
        /// <param name="categoryCode">类别代码</param>
        /// <param name="isEnabled">是否启用</param>
        /// <returns>字典列表</returns>
        /// </summary>
  
        public async Task<List<DictionaryResponseDto>> GetDictionariesByCategoryCodeAsync(string categoryCode, bool? isEnabled = null)
        {
            var dictionaries = await _db.Queryable<Esop.Api.Models.Entities.Dictionary, Esop.Api.Models.Entities.DictionaryCategory>((dict, category) => 
                    new JoinQueryInfos(JoinType.Left, dict.CategoryId == category.Id))
                .Where((dict, category) => category.CategoryCode == categoryCode && !dict.IsDelete && !category.IsDelete)
                .Select(x => new DictionaryResponseDto
                {
                    Id = x.Id,
                    DictCode = x.DictCode,
                    DictName = x.DictName,
                    DictValue = x.DictValue,
                    Description = x.Description,
                    SortOrder = x.SortOrder,
                    IsEnabled = x.IsEnabled,
                    Remark = x.Remark
                })
                .ToListAsync();

            _logger.LogInformation("根据类别代码{CategoryCode}获取字典成功，数量：{Count}", categoryCode, dictionaries.Count);
            return dictionaries;
        }
    }
}
