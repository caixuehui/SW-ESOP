using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace Esop.Api.Models.Dtos.Dictionary
{
     /// <summary>
    /// 字典项响应 DTO
    /// </summary>
    public class DictionaryResponseDto
    {
        /// <summary>
        /// 字典ID
        /// </summary>
        public Guid Id { get; set; }

        /// <summary>
        /// 字典类别ID
        /// </summary>
        public Guid CategoryId { get; set; }

        /// <summary>
        /// 字典类别名称
        /// </summary>
        public string? CategoryName { get; set; }

        /// <summary>
        /// 字典编码
        /// </summary>
        public string? DictCode { get; set; }

        /// <summary>
        /// 字典名称
        /// </summary>
        public string? DictName { get; set; }

        /// <summary>
        /// 字典值
        /// </summary>
        public string? DictValue { get; set; }

        /// <summary>
        /// 字典描述
        /// </summary>
        public string? Description { get; set; }

        /// <summary>
        ///  备注
        /// </summary>
        public string? Remark { get; set; }

        /// <summary>
        /// 排序顺序
        /// </summary>
        public int SortOrder { get; set; }

        /// <summary>
        /// 是否启用
        /// </summary>
        public bool IsEnabled { get; set; }

        

        /// <summary>
        /// 创建时间
        /// </summary>
        public DateTime CreatedAt { get; set; }

        /// <summary>
        /// 更新时间
        /// </summary>
        public DateTime UpdatedAt { get; set; }
    }
}
