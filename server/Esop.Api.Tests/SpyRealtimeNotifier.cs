using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Esop.Api.Models.Dtos;
using Esop.Api.Models.Dtos.Common;
using Esop.Api.Services.Interfaces;

namespace Esop.Api.Tests;

internal class SpyRealtimeNotifier : IRealtimeNotifier
{
    private readonly List<string> _workOrdersByEquipment = new();
    private readonly List<string> _docsQueueByEquipment = new();
    private readonly List<string> _workOrdersByDevice = new();
    private readonly List<string> _docsQueueByDevice = new();
    private readonly List<string> _events = new();
    private readonly object _lock = new();

    public IReadOnlyList<string> WorkOrdersByEquipment => _workOrdersByEquipment;
    public IReadOnlyList<string> DocsQueueByEquipment => _docsQueueByEquipment;
    public IReadOnlyList<string> WorkOrdersByDevice => _workOrdersByDevice;
    public IReadOnlyList<string> DocsQueueByDevice => _docsQueueByDevice;
    public IReadOnlyList<string> Events => _events;

    public void Reset()
    {
        lock (_lock)
        {
            _workOrdersByEquipment.Clear();
            _docsQueueByEquipment.Clear();
            _workOrdersByDevice.Clear();
            _docsQueueByDevice.Clear();
            _events.Clear();
        }
    }

    public Task PushWorkOrdersSnapshotAsync(string deviceCode, PushLogContext? context = null, IReadOnlyList<WorkOrderDto>? payloadOverride = null)
    {
        if (!string.IsNullOrWhiteSpace(deviceCode))
        {
            lock (_lock)
            {
                _workOrdersByDevice.Add(deviceCode);
                _events.Add($"WorkOrdersByDevice:{deviceCode}");
            }
        }
        return Task.CompletedTask;
    }

    public Task PushDocsQueueSnapshotAsync(string deviceCode, PushLogContext? context = null, IReadOnlyList<DocQueueItemDto>? payloadOverride = null)
    {
        if (!string.IsNullOrWhiteSpace(deviceCode))
        {
            lock (_lock)
            {
                _docsQueueByDevice.Add(deviceCode);
                _events.Add($"DocsQueueByDevice:{deviceCode}");
            }
        }
        return Task.CompletedTask;
    }

    public Task PushWorkOrdersSnapshotByEquipmentAsync(string equipmentNumber, PushLogContext? context = null, IReadOnlyList<WorkOrderDto>? payloadOverride = null)
    {
        if (!string.IsNullOrWhiteSpace(equipmentNumber))
        {
            lock (_lock)
            {
                _workOrdersByEquipment.Add(equipmentNumber);
                _events.Add($"WorkOrdersByEquipment:{equipmentNumber}");
            }
        }
        return Task.CompletedTask;
    }

    public Task PushDocsQueueByEquipmentAsync(string equipmentNumber, PushLogContext? context = null, IReadOnlyList<DocQueueItemDto>? payloadOverride = null)
    {
        if (!string.IsNullOrWhiteSpace(equipmentNumber))
        {
            lock (_lock)
            {
                _docsQueueByEquipment.Add(equipmentNumber);
                _events.Add($"DocsQueueByEquipment:{equipmentNumber}");
            }
        }
        return Task.CompletedTask;
    }

    public Task ReplayAsync(PushReplayRequest request, CancellationToken cancellationToken = default)
    {
        lock (_lock)
        {
            _events.Add($"Replay:{request}");
        }
        return Task.CompletedTask;
    }
}
