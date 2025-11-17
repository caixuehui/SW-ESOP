using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Renci.SshNet;

namespace Esop.Api.Infrastructure.Sync;

/// <summary>
/// 使用 SSH.NET 实现 SFTP 下载，支持多线程环境下的正确性和性能。
/// </summary>
public class SftpDownloader : IRemoteDownloader
{
    private readonly FtpSettings _settings;
    public SftpDownloader(FtpSettings settings) => _settings = settings;

    /// <summary>
    /// 使用 SFTP 协议下载远程文件到本地临时文件，支持进度回调和取消操作。
    /// </summary>
    /// <param name="remotePath">远程路径，使用 '/' 分隔，例如 /SOP/SJ/ABC-001_v1.pdf</param>
    /// <param name="tempFilePath">临时文件路径，用于存储下载的文件内容。如果文件已存在，将追加内容。</param>
    /// <param name="ct">取消令牌，支持取消操作</param>
    /// <param name="progress">下载进度回调，可选参数，用于报告下载进度。</param>
    public async Task DownloadAsync(string remotePath, string tempFilePath, CancellationToken ct, IProgress<DownloadProgress>? progress = null)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(tempFilePath)!);

        // SSH.NET 原生读取不支持断点续传，使用查询文件大小实现断点续传
        await Task.Run(() =>
        {
            var port = _settings.Port > 0 ? _settings.Port : 22;
            using var client = new SftpClient(_settings.Host, port, _settings.Username, _settings.Password);
            client.ConnectionInfo.Timeout = TimeSpan.FromSeconds(Math.Max(5, _settings.ConnectTimeoutSeconds));
            client.Connect();

            var rp = remotePath.Replace('\\', '/');
            if (!rp.StartsWith('/')) rp = "/" + rp;

            long? total = null;
            try { total = client.GetAttributes(rp).Size; } catch { }

            using var remote = client.OpenRead(rp);
            var mode = File.Exists(tempFilePath) ? FileMode.Append : FileMode.Create;
            using var local = new FileStream(tempFilePath, mode, FileAccess.Write, FileShare.None, 64 * 1024, FileOptions.Asynchronous);
            var buffer = new byte[256 * 1024];
            long transferred = local.Length;
            remote.Seek(transferred, SeekOrigin.Begin);

            var sw = System.Diagnostics.Stopwatch.StartNew();
            long lastBytes = transferred;
            while (true)
            {
                if (ct.IsCancellationRequested) throw new TaskCanceledException();
                var read = remote.Read(buffer, 0, buffer.Length);
                if (read <= 0) break;
                local.Write(buffer, 0, read);
                transferred += read;

                int? percent = null;
                if (total.HasValue && total.Value > 0)
                {
                    percent = (int)Math.Clamp((int)Math.Round(transferred * 100.0 / total.Value), 0, 100);
                }
                double? speed = null;
                if (sw.Elapsed.TotalSeconds > 0)
                {
                    speed = (transferred - lastBytes) / Math.Max(0.001, sw.Elapsed.TotalSeconds) / 1024.0;
                    lastBytes = transferred; sw.Restart();
                }
                progress?.Report(new DownloadProgress(transferred, total, percent, speed));
            }
        }, ct);
    }

    /// <summary>
    /// SFTP 不提供标准哈希算法，查询实现始终返回 null。
    /// </summary>
    public Task<RemoteHashInfo?> TryGetRemoteHashAsync(string remotePath, CancellationToken ct)
        => Task.FromResult<RemoteHashInfo?>(null);
}
