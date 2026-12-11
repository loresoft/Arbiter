using Arbiter.CommandQuery.Definitions;
using Arbiter.CommandQuery.Models;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Storage;

namespace Arbiter.CommandQuery.EntityFramework;

/// <summary>
/// Extension methods for querying SQL Server <see href="https://learn.microsoft.com/sql/relational-databases/track-changes/about-change-tracking-sql-server">change tracking</see>
/// using a <see cref="DbContext"/>.
/// </summary>
/// <remarks>
/// Change tracking must be enabled on the database and on each table queried. The table, schema, and primary key column
/// are discovered from the Entity Framework model for the entity type.
/// </remarks>
/// <example>
/// <code>
/// // a full sync is required when the stored version is older than the minimum valid version
/// var minimum = await dataContext.GetChangeTrackingMinValidVersionAsync&lt;Product&gt;();
/// bool fullSync = lastVersion &lt; minimum;
///
/// // read the current version before the changes so nothing is missed on the next sync
/// var currentVersion = await dataContext.GetChangeTrackingVersionAsync();
///
/// var changed = await dataContext
///     .GetChangedIdentifiers&lt;Product, int&gt;(lastVersion)
///     .Select(p =&gt; p.Id)
///     .ToListAsync();
/// </code>
/// </example>
public static class ChangeTrackingExtensions
{
    /// <summary>
    /// Gets the version of the last committed transaction in the database using <c>CHANGE_TRACKING_CURRENT_VERSION()</c>.
    /// </summary>
    /// <param name="context">The <see cref="DbContext"/> to query.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>
    /// The current change tracking version, or <see langword="null"/> when change tracking is not enabled for the database.
    /// </returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="context"/> is <see langword="null"/>.</exception>
    /// <exception cref="NotSupportedException">Thrown when the database provider is not SQL Server.</exception>
    public static Task<long?> GetChangeTrackingVersionAsync(
        this DbContext context,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(context);
        EnsureSqlServer(context);

        const string sql = "SELECT CHANGE_TRACKING_CURRENT_VERSION() AS [Value]";

        return context
            .Database
            .SqlQueryRaw<long?>(sql)
            .SingleAsync(cancellationToken);
    }

    /// <summary>
    /// Gets the minimum version that is valid for obtaining change tracking information for the table of
    /// <typeparamref name="TEntity"/> using <c>CHANGE_TRACKING_MIN_VALID_VERSION()</c>.
    /// </summary>
    /// <typeparam name="TEntity">The entity type mapped to the change tracked table.</typeparam>
    /// <param name="context">The <see cref="DbContext"/> to query.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>
    /// The minimum valid change tracking version, or <see langword="null"/> when change tracking is not enabled for the table.
    /// When a previously stored version is less than this value, changes have been cleaned up and a full sync is required.
    /// </returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="context"/> is <see langword="null"/>.</exception>
    /// <exception cref="NotSupportedException">Thrown when the database provider is not SQL Server.</exception>
    /// <exception cref="InvalidOperationException">Thrown when <typeparamref name="TEntity"/> is not mapped to a table.</exception>
    public static Task<long?> GetChangeTrackingMinValidVersionAsync<TEntity>(
        this DbContext context,
        CancellationToken cancellationToken = default)
        where TEntity : class
    {
        ArgumentNullException.ThrowIfNull(context);
        EnsureSqlServer(context);

        var tableMapping = GetTableMapping<TEntity>(context);

        const string sql = "SELECT CHANGE_TRACKING_MIN_VALID_VERSION(OBJECT_ID({0})) AS [Value]";

        return context
            .Database
            .SqlQueryRaw<long?>(sql, tableMapping.Table)
            .SingleAsync(cancellationToken);
    }

    /// <summary>
    /// Gets the identifiers of the <typeparamref name="TEntity"/> rows that have been inserted, updated, or deleted since
    /// <paramref name="version"/> using <c>CHANGETABLE(CHANGES ...)</c>.
    /// </summary>
    /// <typeparam name="TEntity">The entity type mapped to the change tracked table.</typeparam>
    /// <typeparam name="TKey">The type of the entity primary key.</typeparam>
    /// <param name="context">The <see cref="DbContext"/> to query.</param>
    /// <param name="version">The change tracking version from the last synchronization.</param>
    /// <returns>
    /// A composable <see cref="IQueryable{T}"/> of <see cref="EntityIdentifierModel{TKey}"/> with one item for each changed row.
    /// </returns>
    /// <remarks>
    /// The table, schema, and primary key column are discovered from the Entity Framework model for <typeparamref name="TEntity"/>.
    /// The primary key must be a single column.
    /// </remarks>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="context"/> is <see langword="null"/>.</exception>
    /// <exception cref="NotSupportedException">Thrown when the database provider is not SQL Server, or the primary key is composite.</exception>
    /// <exception cref="InvalidOperationException">Thrown when <typeparamref name="TEntity"/> is not mapped to a table with a primary key.</exception>
    public static IQueryable<EntityIdentifierModel<TKey>> GetChangedIdentifiers<TEntity, TKey>(
        this DbContext context,
        long version)
        where TEntity : class, IHaveIdentifier<TKey>
    {
        ArgumentNullException.ThrowIfNull(context);
        EnsureSqlServer(context);

        var tableMapping = GetTableMapping<TEntity>(context);

        // escape braces in identifiers so they are not treated as parameter placeholders
        var keyColumn = EscapeFormat(tableMapping.KeyColumn);
        var table = EscapeFormat(tableMapping.Table);

        var sql = $"SELECT c.{keyColumn} AS [Id] FROM CHANGETABLE(CHANGES {table}, {{0}}) AS c";

        return context
            .Database
            .SqlQueryRaw<EntityIdentifierModel<TKey>>(sql, version);
    }

    private static void EnsureSqlServer(DbContext context)
    {
        if (context.Database.IsSqlServer())
            return;

        throw new NotSupportedException(
            $"Change tracking queries require SQL Server. The database provider '{context.Database.ProviderName}' for context '{context.GetType().Name}' is not supported.");
    }

    private static string EscapeFormat(string value)
        => value.Replace("{", "{{", StringComparison.Ordinal).Replace("}", "}}", StringComparison.Ordinal);

    private static (string Table, string KeyColumn) GetTableMapping<TEntity>(DbContext context)
    {
        var entityName = typeof(TEntity).Name;
        var contextName = context.GetType().Name;

        var entityType = context.Model.FindEntityType(typeof(TEntity))
            ?? throw new InvalidOperationException($"The entity type '{entityName}' is not part of the model for context '{contextName}'.");

        var tableName = entityType.GetTableName()
            ?? throw new InvalidOperationException($"The entity type '{entityName}' is not mapped to a table.");

        var schema = entityType.GetSchema();

        var primaryKey = entityType.FindPrimaryKey()
            ?? throw new InvalidOperationException($"The entity type '{entityName}' does not have a primary key.");

        if (primaryKey.Properties.Count != 1)
            throw new NotSupportedException($"The entity type '{entityName}' has a composite primary key, which is not supported.");

        var storeObject = StoreObjectIdentifier.Table(tableName, schema);

        var keyColumn = primaryKey.Properties[0].GetColumnName(storeObject)
            ?? throw new InvalidOperationException($"The primary key of entity type '{entityName}' is not mapped to a column.");

        var sqlHelper = context.GetService<ISqlGenerationHelper>();

        return (sqlHelper.DelimitIdentifier(tableName, schema), sqlHelper.DelimitIdentifier(keyColumn));
    }
}
