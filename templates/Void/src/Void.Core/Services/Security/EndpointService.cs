using Microsoft.EntityFrameworkCore;
using Void.Core.DependencyInjection;
using Void.Core.Persistence.Db;
using Void.Core.Persistence.Entities.Security;
using Void.Core.Persistence.Repositories;
using Void.Message.Dto.Security;

namespace Void.Core.Services.Security;

public interface IEndpointService
{
    Task<IReadOnlyList<EndpointDto>> GetEndpointListAsync(
        string? serviceName = null, CancellationToken cancellationToken = default);

    Task ReplaceServiceEndpointsAsync(
        string serviceName,
        IReadOnlyList<ServiceEndpointItem> endpoints,
        CancellationToken cancellationToken = default);
}

public sealed class EndpointService(
    IDbSqlExecutor dbSqlExecutor,
    IRepository<ServiceEndpoint> serviceEndpointRepository)
    : IEndpointService, IScopedDependency
{
    public async Task<IReadOnlyList<EndpointDto>> GetEndpointListAsync(
        string? serviceName = null, CancellationToken cancellationToken = default)
    {
        var query = serviceEndpointRepository.QueryNoTracking();
        if (!string.IsNullOrWhiteSpace(serviceName))
        {
            var normalized = SecurityEndpointNormalizer.NormalizeServiceName(serviceName);
            query = query.Where(item => item.ServiceName.ToLower() == normalized);
        }

        var items = await query
            .OrderBy(item => item.ServiceName)
            .ThenBy(item => item.Controller)
            .ThenBy(item => item.Endpoint)
            .ThenBy(item => item.Method)
            .ToListAsync(cancellationToken);

        return items
            .Select(item => new EndpointDto(
                item.ServiceName,
                item.Controller,
                item.Endpoint,
                item.Method,
                item.Description))
            .ToArray();
    }

    public async Task ReplaceServiceEndpointsAsync(
        string serviceName,
        IReadOnlyList<ServiceEndpointItem> endpoints,
        CancellationToken cancellationToken = default)
    {
        var normalizedService = SecurityEndpointNormalizer.NormalizeServiceName(serviceName);

        // Serialize concurrent startup reports from multiple replicas of the same service.
        var lockKey = $"service_endpoint:{normalizedService}";
        await dbSqlExecutor.ExecuteSqlAsync(
            $"SELECT pg_advisory_xact_lock(hashtext({lockKey}))",
            cancellationToken);

        var normalizedTargets = endpoints
            .Where(item => !string.IsNullOrWhiteSpace(item.Endpoint) && !string.IsNullOrWhiteSpace(item.Method))
            .Select(item => (
                Controller: item.Controller.Trim(),
                Endpoint: SecurityEndpointNormalizer.NormalizeEndpoint(item.Endpoint),
                Method: SecurityEndpointNormalizer.NormalizeMethod(item.Method),
                Description: string.IsNullOrWhiteSpace(item.Description) ? null : item.Description.Trim()))
            .DistinctBy(item => (item.Endpoint, item.Method))
            .ToArray();

        var existing = await serviceEndpointRepository
            .Query()
            .Where(item => item.ServiceName.ToLower() == normalizedService)
            .ToListAsync(cancellationToken);

        var targetMap = normalizedTargets.ToDictionary(item => (item.Endpoint, item.Method));

        var toRemove = existing
            .Where(item => !targetMap.ContainsKey((
                SecurityEndpointNormalizer.NormalizeEndpoint(item.Endpoint),
                SecurityEndpointNormalizer.NormalizeMethod(item.Method))))
            .ToList();

        if (toRemove.Count > 0)
            await serviceEndpointRepository.DeleteManyAsync(toRemove, cancellationToken);

        var existingMap = existing.ToDictionary(item => (
            SecurityEndpointNormalizer.NormalizeEndpoint(item.Endpoint),
            SecurityEndpointNormalizer.NormalizeMethod(item.Method)));

        var toAdd = new List<ServiceEndpoint>();
        foreach (var target in normalizedTargets)
        {
            var key = (target.Endpoint, target.Method);
            if (existingMap.TryGetValue(key, out var current))
            {
                current.ServiceName = normalizedService;
                current.Controller = target.Controller;
                current.Endpoint = target.Endpoint;
                current.Method = target.Method;
                current.Description = target.Description;
            }
            else
            {
                toAdd.Add(new ServiceEndpoint
                {
                    Id = Guid.NewGuid(),
                    ServiceName = normalizedService,
                    Controller = target.Controller,
                    Endpoint = target.Endpoint,
                    Method = target.Method,
                    Description = target.Description
                });
            }
        }

        if (toAdd.Count > 0)
            await serviceEndpointRepository.InsertManyAsync(toAdd, cancellationToken);
    }
}
