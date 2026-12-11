using Arbiter.CommandQuery.Commands;
using Arbiter.CommandQuery.Definitions;
using Arbiter.CommandQuery.EntityFramework.Handlers;
using Arbiter.CommandQuery.Queries;
using Arbiter.Services;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Arbiter.CommandQuery.EntityFramework;

/// <summary>
/// Extension methods for registering SQL Server specific Entity Framework handlers in an <see cref="IServiceCollection"/>.
/// </summary>
public static class SqlServerServiceExtensions
{
    /// <summary>
    /// Registers the entity history query handler, with pipeline behaviors, for an entity stored in a SQL Server
    /// system-versioned temporal table.
    /// </summary>
    /// <typeparam name="TContext">The type of <see cref="DbContext"/>.</typeparam>
    /// <typeparam name="TEntity">The type of entity being operated on by the <see cref="DbContext"/></typeparam>
    /// <typeparam name="TKey">The key type for the data context entity</typeparam>
    /// <typeparam name="TReadModel">The type of the read model.</typeparam>
    /// <param name="services">The <see cref="IServiceCollection" /> to add services to.</param>
    /// <returns>The <see cref="IServiceCollection"/> so that additional calls can be chained.</returns>
    /// <seealso cref="EntityHistoryQueryHandler{TContext, TEntity, TKey, TReadModel}"/>
    public static IServiceCollection AddEntityHistoryQuery<TContext, TEntity, TKey, TReadModel>(this IServiceCollection services)
        where TContext : DbContext
        where TEntity : class, IHaveIdentifier<TKey>, ITrackHistory
        where TReadModel : class
    {
        ArgumentNullException.ThrowIfNull(services);

        CacheTagger.SetTag<TEntity>();
        CacheTagger.SetTag<TReadModel, TEntity>();

        services.TryAddTransient<IRequestHandler<EntityHistoryQuery<TKey, TReadModel>, EntityPagedResult<TReadModel>>, EntityHistoryQueryHandler<TContext, TEntity, TKey, TReadModel>>();

        services.AddEntityHistoryQueryBehaviors<TKey, TReadModel>();

        return services;
    }

    /// <summary>
    /// Registers a custom entity history query handler in the service collection.
    /// </summary>
    /// <typeparam name="TKey">The key type for the entity identifier</typeparam>
    /// <typeparam name="TReadModel">The type of the read model.</typeparam>
    /// <typeparam name="THandler">The type of the custom query handler.</typeparam>
    /// <param name="services">The <see cref="IServiceCollection" /> to add services to.</param>
    /// <returns>The <see cref="IServiceCollection"/> so that additional calls can be chained.</returns>
    public static IServiceCollection AddEntityHistoryQuery<TKey, TReadModel, THandler>(this IServiceCollection services)
        where TReadModel : class
        where THandler : class, IRequestHandler<EntityHistoryQuery<TKey, TReadModel>, EntityPagedResult<TReadModel>>
    {
        ArgumentNullException.ThrowIfNull(services);

        services.TryAddTransient<IRequestHandler<EntityHistoryQuery<TKey, TReadModel>, EntityPagedResult<TReadModel>>, THandler>();

        return services;
    }
}
