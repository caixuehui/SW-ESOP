namespace Esop.Api.Infrastructure;

/// <summary>
/// FTP/FTPS/SFTP 同步设置
/// </summary>
public class FtpSettings
{
    // 是否启用远程 FTP 同步功能，默认启用，关闭后不会尝试连接关闭。
    public bool Enabled { get; set; } = true;
    public string Host { get; set; } = "";
    public int Port { get; set; } = 21;
    public string Username { get; set; } = "";
    public string Password { get; set; } = "";
    public string Protocol { get; set; } = "FTP"; // FTP/FTPS/SFTP
    public int IntervalSeconds { get; set; } = 60;

    // 本地扫描路径，仅当 Protocol=LOCAL 时使用，例如 D:\\esop_sync_inbox
    public string? LocalScanPath { get; set; }
    // 下载根目录，作为目标目录，默认使用 Content 目录，例如 D:\\ESOP\\SW-ESOP\\server\\Esop.Api\\Content
    public string? DownloadRoot { get; set; }

    // 被动模式，默认启用，FTP 被动模式下，服务器主动连接客户端，而不是客户端主动连接服务器。
    public bool Passive { get; set; } = true; // FTP 被动模式
    public bool UseSsl { get; set; } = false; // FTPS
    public string? SslMode { get; set; } // Implicit/Explicit 模式，仅当 UseSsl=true 时有效
    public bool ValidateCertificate { get; set; } = false; // 默认为不验证证书，建议在生产环境中启用验证

    // 连接超时时间，默认 10 秒
    public int ConnectTimeoutSeconds { get; set; } = 10;
    // 读写超时时间，默认 30 秒
    public int ReadWriteTimeoutSeconds { get; set; } = 30;

    // 远程根目录，逗号分隔，仅当 Protocol=FTP/FTPS/SFTP 时使用，例如 /inbox,/outbox
    public string? RemoteRoots { get; set; }
}
