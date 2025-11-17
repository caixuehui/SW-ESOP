using System;
using System.Threading;
using System.Threading.Tasks;

namespace Esop.Api.Infrastructure.Sync;

public record DownloadProgress(long BytesTransferred, long? TotalBytes, int? Percent, double? SpeedKBps);
public record RemoteHashInfo(string Algorithm, string Hash);

/// <summary>
/// 远程文件下载接口，支持FTP/FTPS/SFTP协议。
/// 线程安全实现，确保多线程环境下的正确性和性能。
/// </summary>
public interface IRemoteDownloader
{
    /// <summary>
    /// 从远程路径下载文件到本地临时文件，支持断点续传和进度回调。
    /// 线程安全实现，确保多线程环境下的正确性和性能。
    /// </summary>
    /// <param name="remotePath">远程路径，使用 '/' 分隔，例如 /SOP/SJ/ABC-001_v1.pdf</param>
    /// <param name="tempFilePath">本地临时文件路径，所在目录必须存在</param>
    /// <param name="ct">取消令牌，支持取消操作</param>
    /// <param name="progress">下载进度回调，可选参数，用于报告下载进度</param>
    Task DownloadAsync(string remotePath, string tempFilePath, CancellationToken ct, IProgress<DownloadProgress>? progress = null);

    /// <summary>
    /// 尝试获取远程文件的哈希值，支持多种哈希算法。
    /// 线程安全实现，确保多线程环境下的正确性和性能。  
    /// </summary>
    /// <param name="remotePath">远程路径，使用 '/' 分隔，例如 /SOP/SJ/ABC-001_v1.pdf</param>
    /// <param name="ct">取消令牌，支持取消操作</param>
    /// <returns>哈希算法+哈希值，支持多种哈希算法，例如 MD5, SHA1, SHA256 等。如果获取失败，返回 null</returns>
    Task<RemoteHashInfo?> TryGetRemoteHashAsync(string remotePath, CancellationToken ct);
}
