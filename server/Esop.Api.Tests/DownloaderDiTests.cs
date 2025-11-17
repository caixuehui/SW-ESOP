using Esop.Api.Infrastructure;
using Esop.Api.Infrastructure.Sync;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Esop.Api.Tests;

public class DownloaderDiTests
{
    public DownloaderDiTests() { }

    [Fact]
    public void Should_Register_Downloader_By_Protocol()
    {
        var services = new ServiceCollection();
        // 手动注册测试所需的依赖（模拟生产注册顺序）
        var ftpSettings = new FtpSettings
        {
            Protocol = "SFTP",
            Host = "127.0.0.1",
            Username = "u",
            Password = "p"
        };
        services.AddSingleton(ftpSettings);
        services.AddEsopServices();
        using var provider = services.BuildServiceProvider();
        var ftp = provider.GetRequiredService<FtpSettings>();
        ftp.Protocol.Should().Be("SFTP");
        var impl = provider.GetRequiredService<IRemoteDownloader>();
        impl.Should().BeOfType<SftpDownloader>();
    }
}
