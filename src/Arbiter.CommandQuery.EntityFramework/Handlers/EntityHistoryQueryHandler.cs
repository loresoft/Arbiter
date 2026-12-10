using System.Linq.Dynamic.Core;
using System.Text;

using Arbiter.CommandQuery.Commands;
using Arbiter.CommandQuery.Definitions;
using Arbiter.CommandQuery.EntityFramework.Pipeline;
using Arbiter.CommandQuery.Extensions;
using Arbiter.CommandQuery.Queries;
using Arbiter.Mapping;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Logging;

namespace Arbiter.CommandQuery.EntityFramework.Handlers;

/// <summary>
/// A handler that processes an <see cref="EntityHistoryQuery{TKey, TReadModel}"/> by reading every version of a single
/// <typeparamref name="TEntity"/> from a SQL Server system-versioned temporal table, applying filters, sorting, and
/// pagination, and returning the versions projected to <typeparamref name="TReadModel"/> as an
/// <see cref="EntityPagedResult{TReadModel}"/>.
/// </summary>
/// <typeparam name="TContext">The <see cref="DbContext"/> used to access the data store.</typeparam>
/// <typeparam name="TEntity">The entity type being queried. Must implement <see cref="IHaveIdentifier{TKey}"/> and <see cref="ITrackHistory"/>.</typeparam>
/// <typeparam name="TKey">The type of the entity's primary key.</typeparam>
/// <typeparam name="TReadModel">The output model type returned for each version of the entity.</typeparam>
/// <remarks>
/// <para>
/// The versions are read with a raw <c>SELECT ... FROM [schema].[table] FOR SYSTEM_TIME ALL</c> query composed with LINQ,
/// so no dependency on the <c>Microsoft.EntityFrameworkCore.SqlServer</c> package is required. The column list is built
/// from the Entity Framework model, which allows the period columns to be declared <c>HIDDEN</c> in the table.
/// The <see cref="ITrackHistory.PeriodStart"/> and <see cref="ITrackHistory.PeriodEnd"/> properties of <typeparamref name="TEntity"/>
/// must be mapped to the temporal table's period columns.
/// </para>
/// <para>
/// When no sort is specified, the most recent version is returned first. When <typeparamref name="TReadModel"/> implements
/// <see cref="ITrackHistory"/>, the period values are normalized by <see cref="NormalizeHistory"/>.
/// </para>
/// </remarks>
public class EntityHistoryQueryHandler<TContext, TEntity, TKey, TReadModel>
    : DataContextHandlerBase<TContext, EntityHistoryQuery<TKey, TReadModel>, EntityPagedResult<TReadModel>>
    where TContext : DbContext
    where TEntity : class, IHaveIdentifier<TKey>, ITrackHistory
{
    /// <summary>
    /// The provider name of the SQL Server Entity Framework Core database provider.
    /// </summary>
    protected const string SqlServerProviderName = "Microsoft.EntityFrameworkCore.SqlServer";

    /// <summary>
    /// Represents the name of the entity type associated with <typeparamref name="TEntity"/>.
    /// </summary>
    protected static readonly string EntityName = typeof(TEntity).Name;

    /// <summary>
    /// Represents the name of the read model type associated with <typeparamref name="TReadModel"/>.
    /// </summary>
    protected static readonly string ModelName = typeof(TReadModel).Name;

    /// <summary>
    /// Initializes a new instance of the <see cref="EntityHistoryQueryHandler{TContext, TEntity, TKey, TReadModel}"/> class.
    /// </summary>
    /// <param name="loggerFactory">The logger factory used to create an <see cref="ILogger"/> for this handler.</param>
    /// <param name="dataContext">The <typeparamref name="TContext"/> used to access the data store.</param>
    /// <param name="mapper">The <see cref="IMapper"/> used to project <typeparamref name="TEntity"/> to <typeparamref name="TReadModel"/>.</param>
    /// <param name="pipeline">An optional <see cref="IQueryPipeline"/> applied to queries executed by this handler.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="loggerFactory"/>, <paramref name="dataContext"/>, or <paramref name="mapper"/> is <see langword="null"/>.</exception>
    public EntityHistoryQueryHandler(ILoggerFactory loggerFactory, TContext dataContext, IMapper mapper, IQueryPipeline? pipeline = null)
        : base(loggerFactory, dataContext, mapper, pipeline)
    {
    }

    /// <inheritdoc/>
    /// <remarks>
    /// Creates the temporal query via <see cref="CreateHistoryQuery"/>, restricts it to <c>request.Id</c>, applies optional
    /// query pipeline modifiers, builds the filter query via <see cref="BuildQuery"/>, retrieves the total count via
    /// <see cref="QueryTotal"/>, and — when the total is greater than zero — fetches and projects the current page via
    /// <see cref="QueryPaged"/>.
    /// </remarks>
    /// <exception cref="NotSupportedException">Thrown when the database provider is not SQL Server.</exception>
    protected override async ValueTask<EntityPagedResult<TReadModel>?> Process(
        EntityHistoryQuery<TKey, TReadModel> request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var key = request.Id;
        var query = CreateHistoryQuery()
            .AsNoTracking()
            .TagWith($"EntityHistoryQueryHandler; Context:{ContextName}, Entity:{EntityName}, Model:{ModelName}")
            .Where(p => Equals(p.Id, key));

        // apply query pipeline modifiers
        query = await query
            .ApplyPipeline(Pipeline, DataContext, request.FilterName, request.Principal, cancellationToken)
            .ConfigureAwait(false);

        // build query from filter
        query = await BuildQuery(request, query)
            .ConfigureAwait(false);

        // get total for query
        int total = await QueryTotal(request, query, cancellationToken)
            .ConfigureAwait(false);

        // short circuit if total is zero
        if (total == 0)
            return new EntityPagedResult<TReadModel> { Data = [] };

        // page the query and convert to read model
        var result = await QueryPaged(request, query, cancellationToken)
            .ConfigureAwait(false);

        foreach (var model in result)
            NormalizeHistory(model);

        return new EntityPagedResult<TReadModel>
        {
            Total = total,
            Data = result,
        };
    }

    /// <summary>
    /// Creates the <see cref="IQueryable{T}"/> that returns every version, current and historical, of <typeparamref name="TEntity"/>.
    /// </summary>
    /// <returns>An <see cref="IQueryable{T}"/> over all versions in the temporal table.</returns>
    /// <remarks>
    /// The default implementation requires the SQL Server provider and uses <see cref="BuildHistorySql"/> with
    /// <see cref="RelationalQueryableExtensions.FromSqlRaw{TEntity}(DbSet{TEntity}, string, object[])"/>.
    /// Override to support another provider or a different temporal source.
    /// </remarks>
    /// <exception cref="NotSupportedException">Thrown when the database provider is not SQL Server.</exception>
    protected virtual IQueryable<TEntity> CreateHistoryQuery()
    {
        var providerName = DataContext.Database.ProviderName;
        if (!string.Equals(providerName, SqlServerProviderName, StringComparison.Ordinal))
        {
            throw new NotSupportedException(
                $"Entity history queries require SQL Server system-versioned temporal tables. The database provider '{providerName}' for context '{ContextName}' is not supported.");
        }

        var sql = BuildHistorySql();

        return DataContext
            .Set<TEntity>()
            .FromSqlRaw(sql);
    }

    /// <summary>
    /// Builds the SQL statement that selects all versions of <typeparamref name="TEntity"/> using <c>FOR SYSTEM_TIME ALL</c>.
    /// </summary>
    /// <returns>A composable SQL <c>SELECT</c> statement built only from Entity Framework model metadata.</returns>
    /// <remarks>
    /// Columns are listed explicitly, instead of using <c>*</c>, so that period columns declared <c>HIDDEN</c> are returned.
    /// </remarks>
    /// <exception cref="InvalidOperationException">Thrown when <typeparamref name="TEntity"/> is not mapped to a table in the model.</exception>
    protected virtual string BuildHistorySql()
    {
        var entityType = DataContext.Model.FindEntityType(typeof(TEntity))
            ?? throw new InvalidOperationException($"The entity type '{EntityName}' is not part of the model for context '{ContextName}'.");

        var tableName = entityType.GetTableName()
            ?? throw new InvalidOperationException($"The entity type '{EntityName}' is not mapped to a table.");

        var schema = entityType.GetSchema();

        var table = entityType
            .GetTableMappings()
            .Select(m => m.Table)
            .FirstOrDefault(t => string.Equals(t.Name, tableName, StringComparison.Ordinal)
                && string.Equals(t.Schema, schema, StringComparison.Ordinal))
            ?? throw new InvalidOperationException($"The table mapping for entity type '{EntityName}' could not be found.");

        var sqlHelper = DataContext.GetService<ISqlGenerationHelper>();

        var builder = new StringBuilder("SELECT ");
        bool first = true;

        foreach (var column in table.Columns)
        {
            if (!first)
                builder.Append(", ");

            builder.Append(sqlHelper.DelimitIdentifier(column.Name));
            first = false;
        }

        builder
            .Append(" FROM ")
            .Append(sqlHelper.DelimitIdentifier(tableName, schema))
            .Append(" FOR SYSTEM_TIME ALL");

        return builder.ToString();
    }

    /// <summary>
    /// Applies filter and raw query predicates from <paramref name="request"/> to <paramref name="query"/>.
    /// </summary>
    /// <param name="request">The history query request containing the <see cref="EntityQuery"/> filter and raw query predicates.</param>
    /// <param name="query">The <see cref="IQueryable{T}"/> to apply the predicates to.</param>
    /// <returns>The <see cref="IQueryable{T}"/> with all applicable predicates applied.</returns>
    protected virtual ValueTask<IQueryable<TEntity>> BuildQuery(EntityHistoryQuery<TKey, TReadModel> request, IQueryable<TEntity> query)
    {
        ArgumentNullException.ThrowIfNull(request);

        var entityQuery = request.Query;

        // build query from filter
        if (entityQuery.Filter != null)
            query = query.Filter(entityQuery.Filter);

        // add raw query
        if (!string.IsNullOrEmpty(entityQuery.Query))
            query = query.Where(entityQuery.Query);

        return ValueTask.FromResult(query);
    }

    /// <summary>
    /// Returns the total number of versions that match the filtered <paramref name="query"/> before pagination is applied.
    /// </summary>
    /// <param name="request">The history query request (reserved for override use).</param>
    /// <param name="query">The filtered <see cref="IQueryable{T}"/> to count.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The total count of matching versions.</returns>
    protected virtual async ValueTask<int> QueryTotal(
        EntityHistoryQuery<TKey, TReadModel> request,
        IQueryable<TEntity> query,
        CancellationToken cancellationToken)
    {
        return await query
            .TagWithCallSite()
            .CountAsync(cancellationToken)
            .ConfigureAwait(false);
    }

    /// <summary>
    /// Applies sorting and pagination to <paramref name="query"/>, projects the results to
    /// <typeparamref name="TReadModel"/>, and returns them as an <see cref="IReadOnlyList{T}"/>.
    /// </summary>
    /// <param name="request">The history query request containing the sort and pagination criteria.</param>
    /// <param name="query">The filtered <see cref="IQueryable{T}"/> to sort, page, and project.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A read-only list of <typeparamref name="TReadModel"/> for the current page.</returns>
    /// <remarks>
    /// When the request does not specify a sort, versions are sorted by <see cref="ITrackHistory.PeriodStart"/> and then
    /// <see cref="ITrackHistory.PeriodEnd"/> descending, so the most recent version is first.
    /// </remarks>
    protected virtual async ValueTask<IReadOnlyList<TReadModel>> QueryPaged(
        EntityHistoryQuery<TKey, TReadModel> request,
        IQueryable<TEntity> query,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var entityQuery = request.Query;

        var queryable = entityQuery.Sort?.Count > 0
            ? query.Sort(entityQuery.Sort)
            : query.OrderByDescending(p => p.PeriodStart).ThenByDescending(p => p.PeriodEnd);

        if (entityQuery.Page > 0 && entityQuery.PageSize > 0)
            queryable = queryable.Page(entityQuery.Page.Value, entityQuery.PageSize.Value);

        queryable = queryable.TagWithCallSite();

        var projected = Mapper.ProjectTo<TEntity, TReadModel>(queryable);

        return await projected
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
    }

    /// <summary>
    /// Normalizes the temporal period of a version when <paramref name="model"/> implements <see cref="ITrackHistory"/>.
    /// </summary>
    /// <param name="model">The read model for a version of the entity.</param>
    /// <remarks>
    /// SQL Server stores period columns in UTC as <c>datetime2</c>, which are read with <see cref="DateTimeKind.Unspecified"/>.
    /// Both period values are marked as <see cref="DateTimeKind.Utc"/>. The open-ended period end of the current version,
    /// <c>9999-12-31 23:59:59</c> at the column precision, is normalized to <see cref="DateTime.MaxValue"/>.
    /// </remarks>
    protected virtual void NormalizeHistory(TReadModel model)
    {
        if (model is not ITrackHistory history)
            return;

        history.PeriodStart = DateTime.SpecifyKind(history.PeriodStart, DateTimeKind.Utc);

        history.PeriodEnd = history.PeriodEnd.Year == DateTime.MaxValue.Year
            ? DateTime.SpecifyKind(DateTime.MaxValue, DateTimeKind.Utc)
            : DateTime.SpecifyKind(history.PeriodEnd, DateTimeKind.Utc);
    }
}
