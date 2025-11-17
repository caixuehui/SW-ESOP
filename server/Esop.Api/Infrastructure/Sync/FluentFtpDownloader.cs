using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using FluentFTP;
using System.Net;
using System.Net.Security;
using System.Security.Cryptography.X509Certificates;

namespace Esop.Api.Infrastructure.Sync;

/// <summary>
/// 使用 FluentFTP 实现 FTP/FTPS 下载，支持断点续传和进度回调。
/// </summary>
public class FluentFtpDownloader : IRemoteDownloader
{
    private readonly FtpSettings _settings;
    public FluentFtpDownloader(FtpSettings settings) => _settings = settings;

    /// <summary>
    /// 使用 FluentFTP 下载远程文件到本地，支持断点续传和进度回调。
    /// </summary>
    /// <param name="remotePath">远程文件路径（支持目录）</param>
    /// <param name="tempFilePath">临时文件路径（包含文件名）</param>
    /// <param name="ct">取消令牌</param>
    /// <param name="progress">下载进度回调（可选）</param>
    public async Task DownloadAsync(string remotePath, string tempFilePath, CancellationToken ct, IProgress<DownloadProgress>? progress = null)
    {
        await Task.Run(() =>
        {
            Directory.CreateDirectory(Path.GetDirectoryName(tempFilePath)!);

            using var client = new FtpClient(_settings.Host, new NetworkCredential(_settings.Username, _settings.Password));
            client.Port = _settings.Port;
            client.Config.EncryptionMode = _settings.UseSsl ? (_settings.SslMode?.Equals("Implicit", StringComparison.OrdinalIgnoreCase) == true ? FtpEncryptionMode.Implicit : FtpEncryptionMode.Explicit) : FtpEncryptionMode.None;
            client.Config.ValidateAnyCertificate = !_settings.ValidateCertificate;
            client.ValidateCertificate += (control, e) =>
            {
                if (_settings.UseSsl && _settings.ValidateCertificate)
                {
                    // 显式 SSL 模式下，验证服务器证书
                    e.Accept = e.PolicyErrors == SslPolicyErrors.None;
                }
                else
                {
                    // 非显式 SSL 模式下，直接接受所有证书
                    e.Accept = true;
                }
            };
            client.Config.DataConnectionType = _settings.Passive ? FtpDataConnectionType.PASV : FtpDataConnectionType.PORT;
            client.Config.ConnectTimeout = (int)TimeSpan.FromSeconds(Math.Max(5, _settings.ConnectTimeoutSeconds)).TotalMilliseconds;
            client.Config.ReadTimeout = (int)TimeSpan.FromSeconds(Math.Max(10, _settings.ReadWriteTimeoutSeconds)).TotalMilliseconds;
            client.Config.SocketPollInterval = 1000;

            client.Connect();

            // 规范 remotePath
            var rp = remotePath.Replace('\\', '/');
            if (!rp.StartsWith('/')) rp = "/" + rp;

            long? totalSize = null;
            try
            {
                var info = client.GetObjectInfo(rp);
                if (info != null && info.Type == FtpObjectType.File) totalSize = info.Size;
            }
            catch { }

            var sw = System.Diagnostics.Stopwatch.StartNew();
            long lastBytes = 0;
            Action<FtpProgress> onProgress = p =>
            {
                if (ct.IsCancellationRequested) throw new TaskCanceledException();
                var bytes = (long)p.TransferredBytes;
                int? percent = p.Progress >= 0 ? (int?)Math.Clamp((int)Math.Round(p.Progress), 0, 100) : null;
                double? speed = null;
                if (sw.Elapsed.TotalSeconds > 0)
                {
                    var delta = bytes - lastBytes;
                    lastBytes = bytes;
                    speed = delta / Math.Max(0.001, sw.Elapsed.TotalSeconds) / 1024.0;
                    sw.Restart();
                }
                progress?.Report(new DownloadProgress(bytes, totalSize, percent, speed));
            };

            // Resume: 使用 Resume 选项，支持断点续传
            var opt = FtpLocalExists.Resume;
            var verify = FtpVerify.None; // 不验证校验和如 SHA-256
            var res = client.DownloadFile(tempFilePath, rp, opt, verify, onProgress);
            if (res is not FtpStatus.Success and not FtpStatus.Skipped)
            {
                throw new IOException($"FTP download failed: {res}");
            }
        }, ct);
    }

    /// <summary>
    /// 尝试获取远程文件的 HASH 值，支持 FEAT HASH/MD5 命令，若不支持则返回 null
    /// <param name="remotePath">远程文件路径（支持目录）</param>
    /// <param name="ct">取消令牌</param>
    /// <returns>算法名称和哈希值，若不支持则返回 null</returns>
    /// </summary>

    public async Task<RemoteHashInfo?> TryGetRemoteHashAsync(string remotePath, CancellationToken ct)
    {
        return await Task.Run(() =>
        {
            using var client = new FtpClient(_settings.Host, new NetworkCredential(_settings.Username, _settings.Password));
            client.Port = _settings.Port;
            client.Config.EncryptionMode = _settings.UseSsl ? (_settings.SslMode?.Equals("Implicit", StringComparison.OrdinalIgnoreCase) == true ? FtpEncryptionMode.Implicit : FtpEncryptionMode.Explicit) : FtpEncryptionMode.None;
            client.Config.ValidateAnyCertificate = !_settings.ValidateCertificate;
            client.Config.DataConnectionType = _settings.Passive ? FtpDataConnectionType.PASV : FtpDataConnectionType.PORT;
            client.Connect();

            var rp = remotePath.Replace('\\', '/');
            if (!rp.StartsWith('/')) rp = "/" + rp;

            try
            {
                // 尝试通过 FluentFTP 的 GetHash API 获取哈希值，不同版本可能存在差异，使用反射避免编译时依赖
                var mi = typeof(FtpClient).GetMethod("GetHash", new[] { typeof(string) });
                if (mi != null)
                {
                    var hashObj = mi.Invoke(client, new object[] { rp });
                    if (hashObj != null)
                    {
                        var algProp = hashObj.GetType().GetProperty("Algorithm");
                        var valProp = hashObj.GetType().GetProperty("Value") ?? hashObj.GetType().GetProperty("Hash");
                        var alg = algProp?.GetValue(hashObj)?.ToString() ?? "";
                        var val = valProp?.GetValue(hashObj)?.ToString();
                        if (!string.IsNullOrWhiteSpace(val))
                        {
                            return new RemoteHashInfo(string.IsNullOrWhiteSpace(alg) ? "HASH" : alg, val!);
                        }
                    }
                }
            }
            catch { }

            try
            {
                // 尝试通过 XMD5/MD5 命令获取哈希值，若不支持则返回 null
                // 注意：XMD5 命令在某些 FTP 服务器上可能不被支持，需根据实际情况调整
                var reply = client.Execute("XMD5 " + rp);
                if (reply.Success)
                {
                    var parts = reply.Message?.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries);
                    var md5 = parts?.LastOrDefault();
                    if (!string.IsNullOrWhiteSpace(md5)) return new RemoteHashInfo("MD5", md5!);
                }
            }
            catch { }

            return null;
        }, ct);
    }
}
