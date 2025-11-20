using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace Esop.Api.Models.Dtos.Dictionary
{
    /// <summary>
    /// 字典分类响应DTO
    /// </summary>
    public class DictionaryCategoryResponseDto
    {
        /// <summary>
        /// 分类ID
        /// </summary>
        public Guid Id { get; set; }

        /// <summary>
        /// 分类编码
        /// </summary>
        public string? CategoryCode { get; set; }

        /// <summary>
        /// 分类名称
        /// </summary>
        public string? CategoryName { get; set; }

        /// <summary>
        /// 描述
        /// </summary>
        public string? Description { get; set; }

        
        public int SortOrder { get; set; }=0;


        /// <summary>
        /// 备注
        /// </summary>
        public string? Remark { get; set; }

        /// <summary>
        /// 是否启用
        /// </summary>
        public bool IsEnabled { get; set; }

        /// <summary>
        /// 父级分类ID
        /// </summary>
        public Guid? ParentId { get; set; }

        /// <summary>
        /// 创建时间
        /// </summary>
        public DateTime CreatedAt { get; set; }

        /// <summary>
        /// 子分类列表
        /// </summary>
        public List<DictionaryCategoryResponseDto>? Children { get; set; }

        /// <summary>
        /// 更新时间
        /// </summary>
        public DateTime UpdatedAt { get; set; }

        /// <summary>
        /// 字典项数量
        /// </summary>
        public int DictionaryCount { get; set; }
    }
}
