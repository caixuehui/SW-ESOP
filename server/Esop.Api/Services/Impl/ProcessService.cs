using Esop.Api.Models.Dtos;
using Esop.Api.Services.Interfaces;
using Microsoft.Extensions.Caching.Memory;
using SqlSugar;

namespace Esop.Api.Services.Impl;

/// <summary>
/// 工序类型服务实现。
/// </summary>
public class ProcessService : IProcessService
{
    private readonly IMemoryCache _cache;
    private readonly SqlSugarClient _db;

    public ProcessService(IMemoryCache cache, SqlSugarClient db)
    {
        _cache = cache;
        _db = db;
    }
    /// <summary>
    /// 获取所有工序类型。
    /// </summary>
    /// <returns></returns>
    public Task<List<ProcessTypeDto>> GetProcessTypesAsync()
    {
        return _cache.GetOrCreateAsync("proc_types_db", async entry =>
        {
            entry.AbsoluteExpirationRelativeToNow = TimeSpan.FromSeconds(30);

            var entities = await _db.Queryable<Esop.Api.Models.Entities.ProcessTypeEntity>()
                .Where(t => !t.IsDeleted && t.IsEnabled)
                .ToListAsync();

            var list = entities
                .Select(t => new ProcessTypeDto { Code = t.Code, Name = t.Name })
                .ToList();
            return list;
        })!;
    }
    /// <summary>
    /// 获取指定工序类型的所有设备。
    /// </summary>
    /// <param name="processType"></param>
    /// <returns></returns>
    public async Task<List<ProcessEquipmentDto>> GetEquipmentsAsync(string processType)
    {
           
            var equipments = await _db.Queryable<Esop.Api.Models.Entities.ProcessEquipmentEntity>()
                .Where(e => e.ProcessType == processType && !e.IsDeleted && e.IsEnabled)
                .ToListAsync();

            var list = equipments.Select(e => new ProcessEquipmentDto
            {
                Id = e.Id.ToString(),
                Code = e.Number,
                Name = e.Name,
                IsBound = e.IsBound
            }).ToList();

            var unbound = list.Where(x => !x.IsBound).OrderBy(x => x.Code);
            var bound = list.Where(x => x.IsBound).OrderByDescending(x => x.Code);
            return unbound.Concat(bound).ToList();
    }

    
}
