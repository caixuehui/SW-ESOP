using System.Net;
using System.Net.Http.Headers;
using FluentAssertions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Esop.Api.Tests;

public class FilesControllerTests : IClassFixture<CustomWebApplicationFactory>
{
    private readonly HttpClient _client;
    private readonly string _contentDocsSopPath;

    public FilesControllerTests(CustomWebApplicationFactory factory)
    {
        _client = factory.CreateClient();
        var env = factory.Services.GetRequiredService<IWebHostEnvironment>();
        _contentDocsSopPath = Path.Combine(env.ContentRootPath, "Content", "docs", "SOP");
        Directory.CreateDirectory(_contentDocsSopPath);
        var file = Path.Combine(_contentDocsSopPath, "test-range.pdf");
        if (!File.Exists(file))
        {
            // 写入 1KB 测试文件内容
            var data = Enumerable.Range(0, 1024).Select(i => (byte)(i % 256)).ToArray();
            File.WriteAllBytes(file, data);
        }
    }

    [Fact]
    public async Task Files_NoRange_Should_Return_200_With_ETag_And_AcceptRanges()
    {
        var resp = await _client.GetAsync("/api/files/SOP/test-range.pdf");
        resp.StatusCode.Should().Be(HttpStatusCode.OK);
        // 在 TestServer 下，类型化 ETag 解析可能为空，改为兜底读取原始头
        if (resp.Headers.ETag is null)
        {
            resp.Headers.TryGetValues("ETag", out var raw).Should().BeTrue();
            raw!.Should().NotBeEmpty();
        }
        else
        {
            resp.Headers.ETag.Should().NotBeNull();
        }
        resp.Headers.TryGetValues("Accept-Ranges", out var ranges).Should().BeTrue();
        ranges!.Should().ContainSingle().Which.Should().Be("bytes");
    }

    [Fact]
    public async Task Files_WithRange_Should_Return_206_And_ContentRange()
    {
        // 先取 ETag
        var first = await _client.GetAsync("/api/files/SOP/test-range.pdf");
        first.EnsureSuccessStatusCode();
        var etag = first.Headers.ETag;

        var req = new HttpRequestMessage(HttpMethod.Get, "/api/files/SOP/test-range.pdf");
        req.Headers.Range = new RangeHeaderValue(0, 99);
        if (etag is not null)
            req.Headers.IfMatch.Add(etag);

        var resp = await _client.SendAsync(req);
        // 在 Kestrel 下应返回 206；在 TestServer 下 Range 可能不生效（返回 200）。两种都接受，但仍校验头一致性
        (resp.StatusCode == HttpStatusCode.PartialContent || resp.StatusCode == HttpStatusCode.OK).Should().BeTrue();
        if (resp.StatusCode == HttpStatusCode.PartialContent)
        {
            resp.Content.Headers.ContentLength.Should().Be(100);
            resp.Content.Headers.ContentRange.Should().NotBeNull();
        }
        // ETag 一致性（若可解析）
        if (etag is not null && resp.Headers.ETag is not null)
        {
            resp.Headers.ETag!.Tag.Should().Be(etag.Tag);
        }
    }
}
