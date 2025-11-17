using System;
using System.Threading.Tasks;
using Esop.Api.Hubs;
using Esop.Api.Services.Impl;
using Esop.Api.Services.Interfaces;
using Microsoft.AspNetCore.SignalR;
using Moq;
using Xunit;

namespace Esop.Api.Tests;

public class MultiProtocolConnectionTests
{
    private static ConnectionManager CreateManager(
        Mock<IHubContext<EsopHub>> hubContextMock,
        Mock<IConnectionHealthMonitor> healthMonitorMock,
        Mock<IDataConsistencyService> dataConsistencyServiceMock)
    {
        // Setup hub context so SignalR protocol can push without throwing.
        var clientsMock = new Mock<IHubClients>();
        var proxyMock = new Mock<IClientProxy>();
        proxyMock
            .Setup(p => p.SendCoreAsync(It.IsAny<string>(), It.IsAny<object?[]>(), default))
            .Returns(Task.CompletedTask);
        clientsMock
            .Setup(c => c.Group(It.IsAny<string>()))
            .Returns(proxyMock.Object);
        hubContextMock
            .SetupGet(h => h.Clients)
            .Returns(clientsMock.Object);

        healthMonitorMock
            .Setup(h => h.StartMonitoringAsync(It.IsAny<string>()))
            .Returns(Task.CompletedTask);
        healthMonitorMock
            .Setup(h => h.StopMonitoringAsync())
            .Returns(Task.CompletedTask);

        dataConsistencyServiceMock
            .Setup(d => d.SetLastSyncTimestampAsync(It.IsAny<string>(), It.IsAny<DateTime>()))
            .Returns(Task.CompletedTask);

        return new ConnectionManager(
            hubContextMock.Object,
            healthMonitorMock.Object,
            dataConsistencyServiceMock.Object);
    }

    [Fact]
    public async Task ConnectAsync_UsesSignalRWhenAvailable()
    {
        var hubContextMock = new Mock<IHubContext<EsopHub>>();
        var healthMonitorMock = new Mock<IConnectionHealthMonitor>();
        var dataConsistencyServiceMock = new Mock<IDataConsistencyService>();

        var manager = CreateManager(hubContextMock, healthMonitorMock, dataConsistencyServiceMock);

        var connected = await manager.ConnectAsync("device-001");

        Assert.True(connected);
        Assert.Equal("SignalR", manager.CurrentProtocolName);
        healthMonitorMock.Verify(h => h.StartMonitoringAsync("device-001"), Times.Once);
    }

    [Fact]
    public async Task SendAsync_ReportsActivityAndUpdatesTimestamp()
    {
        var hubContextMock = new Mock<IHubContext<EsopHub>>();
        var healthMonitorMock = new Mock<IConnectionHealthMonitor>();
        var dataConsistencyServiceMock = new Mock<IDataConsistencyService>();

        var manager = CreateManager(hubContextMock, healthMonitorMock, dataConsistencyServiceMock);

        await manager.ConnectAsync("device-002");
        var sent = await manager.SendAsync("WorkOrdersSnapshot", new { ok = true });

        Assert.True(sent);
        dataConsistencyServiceMock.Verify(d => d.SetLastSyncTimestampAsync("device-002", It.IsAny<DateTime>()), Times.Once);
        healthMonitorMock.Verify(h => h.ReportActivity("SignalR"), Times.Once);
    }
}