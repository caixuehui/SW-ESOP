using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.ComponentModel.DataAnnotations;

namespace Esop.Api.Models.Dtos.Dictionary
{
    /// <summary>
    /// 创建字典类别请求 DTO
    /// </summary>
    public class CreateDictionaryCategoryRequestDto
    {
        /// <summary>
        /// 字典类别代码
        /// </summary>
        [Required(ErrorMessage = "字典类别代码不能为空")]
        [StringLength(50, ErrorMessage = "字典类别代码不能超过50个字符")]
        public string CategoryCode { get; set; } = string.Empty;

        /// <summary>
        /// 字典类别名称
        /// </summary>
        [Required(ErrorMessage = "字典类别名称不能为空")]
        [StringLength(100, ErrorMessage = "字典类别名称不能超过100个字符")]
        public string CategoryName { get; set; } = string.Empty;

        /// <summary>
        /// 字典类别描述    
        /// </summary>
        [StringLength(500, ErrorMessage = "字典类别描述不能超过500个字符")]
        public string Description { get; set; } = string.Empty;

        /// <summary>
        /// 排序顺序
        /// </summary>
        [Range(0, int.MaxValue, ErrorMessage = "排序顺序必须大于等于0")]
        public int SortOrder { get; set; } = 0;

        /// <summary>
        /// 是否启用
        /// </summary>
        public bool IsEnabled { get; set; } = true;

        /// <summary>
        /// 备注
        /// </summary>
        [StringLength(500, ErrorMessage = "备注不能超过500个字符")]
        public string Remark { get; set; } = string.Empty;

        /// <summary>
        /// 父级分类ID
        /// </summary>
        public Guid? ParentId { get; set; }
    }
}
