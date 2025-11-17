using Esop.Api.Services.Impl;

namespace Esop.Api.Services.Interfaces;

/// <summary>
/// 自定义路径映射结果，包含设备编码、文档类型、文档编码、版本号。
/// <param name="DeviceCode">设备编码，可能为空，表示未提供设备映射时间</param>
/// <param name="DocType">文档类型，SOP/TECH_CARD/MOULD_CARD/INSPECT 等</param>
/// <param name="Code">文档编码，唯一标识</param>
/// <param name="Version">版本号，字符串格式</param>
/// </summary>
public record FileMapResult(string? DeviceCode, string DocType, string Code, string Version);

/// <summary>
/// 自定义路径映射接口，支持版本/设备映射等。
/// </summary>
public interface IFileMappingService
{
    /// <summary>
    /// 自定义路径映射，匹配 DeviceCode/DocType/Code/Version。
    /// 匹配顺序优先使用数据库 SyncRules 规则匹配，否则使用默认规则 /{device}/{docType}/{code}_v{version}.pdf。
    /// <param name="remotePath">自定义文件路径，使用 '/' 分隔。</param>
    /// <returns>匹配结果，匹配失败返回 null</returns>
    /// </summary>
    FileMapResult? Map(string remotePath);
}
