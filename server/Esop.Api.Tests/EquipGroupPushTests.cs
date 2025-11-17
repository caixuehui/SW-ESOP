using System.Net.Http;
using System.Net.Http.Json;
using System.Threading.Channels;
using Esop.Api.Services.Interfaces;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Esop.Api.Services.Impl;
using Xunit;

namespace Esop.Api.Tests;

public class EquipGroupPushTests : IClassFixture<CustomWebApplicationFactory>
{
    private readonly WebApplicationFactory<Program> _factory;
    public EquipGroupPushTests(CustomWebApplicationFactory baseFactory)
    {
        _factory = baseFactory.WithWebHostBuilder(builder =>
        {
            builder.ConfigureServices(services =>
            {
                services.RemoveAll<IRealtimeNotifier>();
                services.AddScoped<IRealtimeNotifier, RealtimeNotifier>();
            });
        });
    }

    [Fact]
    public async Task Push_WorkOrders_By_Equipment_Should_Reach_Group()
    {
        var client = _factory.CreateDefaultClient();
        var baseAddr = client.BaseAddress!; // http://localhost:xxxx/

        // 1) 建立 SignalR 连接并加入设备编号分组
        var conn = new HubConnectionBuilder()
            .WithUrl(new Uri(baseAddr, "/hubs/esop"), opt =>
            {
                // 复用测试服务器的 HttpMessageHandler
                opt.HttpMessageHandlerFactory = _ => _factory.Server.CreateHandler();
            })
            .WithAutomaticReconnect()
            .Build();

        var received = Channel.CreateUnbounded<IReadOnlyList<object>>();
        conn.On<object[]>("WorkOrdersSnapshot", list => received.Writer.TryWrite(list));

        await conn.StartAsync();
        await conn.InvokeAsync("JoinEquipment", "EQ-UT");

        try
        {
            // 2) 触发服务端向设备编号分组推送（空列表作为刷新信号）
            using var scope = _factory.Services.CreateScope();
            var realtime = scope.ServiceProvider.GetRequiredService<IRealtimeNotifier>();
            await realtime.PushWorkOrdersSnapshotByEquipmentAsync("EQ-UT");

            // 3) 断言客户端收到消息
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(5));
            var ok = await received.Reader.WaitToReadAsync(cts.Token);
            ok.Should().BeTrue();
            var payload = await received.Reader.ReadAsync(cts.Token);
            payload.Should().NotBeNull();
        }
        finally
        {
            await conn.StopAsync();
            await conn.DisposeAsync();
        }
    }
}
