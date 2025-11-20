using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.ComponentModel.DataAnnotations;

namespace Esop.Api.Models.Dtos.Dictionary
{
   /// <summary>
    /// 更新字典请求 DTO
    /// </summary>
    public class UpdateDictionaryRequestDto
    {
        /// <summary>
        /// 所属分类
        /// </summary>
        [Required(ErrorMessage = "所属分类不能为空")]
        public Guid CategoryId { get; set; }

        /// <summary>
        /// 字典名称
        /// </summary>
        [Required(ErrorMessage = "字典名称不能为空")]
        [StringLength(100, ErrorMessage = "字典名称不能超过100个字符")]
        public required string DictName { get; set; }

        /// <summary>
        /// 字典值
        /// </summary>
        [Required(ErrorMessage = "字典值不能为空")]
        [StringLength(200, ErrorMessage = "字典值不能超过200个字符")]
        public required string DictValue { get; set; }

        /// <summary>
        /// 字典描述        
        /// </summary>
        [StringLength(500, ErrorMessage = "字典描述不能超过500个字符")]
        public string? Description { get; set; }

        /// <summary>
        /// 备  注
        /// </summary>
        [StringLength(500, ErrorMessage = "备注不能超过500个字符")]
        public string? Remark { get; set; }

        /// <summary>
        /// 排序顺序
        /// </summary>
        [Range(0, int.MaxValue, ErrorMessage = "排序顺序必须大于等于0")]
        public int SortOrder { get; set; }

        /// <summary>
        /// 是否启用
        /// </summary>
        public bool IsEnabled { get; set; }
    }
}
