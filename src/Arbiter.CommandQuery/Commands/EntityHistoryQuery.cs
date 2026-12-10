using System.Diagnostics.CodeAnalysis;
using System.Security.Claims;
using System.Text.Json.Serialization;

using Arbiter.CommandQuery.Queries;
using Arbiter.Services;

using MessagePack;

namespace Arbiter.CommandQuery.Commands;

/// <summary>
/// Represents a query for retrieving the paged version history of a single entity identified by a specific key.
/// The result of the query will be of type <see cref="EntityPagedResult{TReadModel}"/>.
/// </summary>
/// <typeparam name="TKey">The type of the key used to identify the entity.</typeparam>
/// <typeparam name="TReadModel">The type of the read model returned for each version of the entity.</typeparam>
/// <remarks>
/// <para>
/// This query is intended for entities that implement <see cref="Definitions.ITrackHistory"/> and are stored in a
/// system-versioned temporal table. Each item in the result represents one version of the entity, including the
/// current version, with the version's validity period in <see cref="Definitions.ITrackHistory.PeriodStart"/> and
/// <see cref="Definitions.ITrackHistory.PeriodEnd"/>.
/// </para>
/// <para>
/// The optional <see cref="Query"/> can be used to filter, sort, and page the versions. When no sort is specified,
/// handlers return the most recent version first.
/// </para>
/// </remarks>
/// <example>
/// <code>
/// var entityQuery = new EntityQuery { Page = 1, PageSize = 20 };
/// var query = new EntityHistoryQuery&lt;int, ProductReadModel&gt;(principal, 123, entityQuery);
///
/// var result = await mediator.Send(query);
/// foreach (var version in result?.Data ?? [])
///     Console.WriteLine($"{version.Name} valid from {version.PeriodStart} to {version.PeriodEnd}");
/// </code>
/// </example>
/// <seealso cref="EntityIdentifierQuery{TKey, TReadModel}"/>
/// <seealso cref="EntityPagedQuery{TReadModel}"/>
/// <seealso cref="EntityPagedResult{TReadModel}"/>
[MessagePackObject(true)]
public record EntityHistoryQuery<TKey, TReadModel> : CacheableQueryBase<EntityPagedResult<TReadModel>>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="EntityHistoryQuery{TKey, TReadModel}"/> class.
    /// </summary>
    /// <param name="principal">The <see cref="ClaimsPrincipal"/> representing the user executing the query.</param>
    /// <param name="id">The identifier of the entity to retrieve the history for. This value cannot be <see langword="null"/>.</param>
    /// <param name="query">The optional <see cref="EntityQuery"/> defining the filter, sort, and pagination criteria for the versions. If <see langword="null"/>, a new empty <see cref="EntityQuery"/> will be created.</param>
    /// <param name="filterName">Optional name of a specific filter pipeline to apply during query execution.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="id"/> is <see langword="null"/>.</exception>
    public EntityHistoryQuery(ClaimsPrincipal? principal, [NotNull] TKey id, EntityQuery? query = null, string? filterName = null)
        : base(principal)
    {
        ArgumentNullException.ThrowIfNull(id);

        Id = id;
        Query = query ?? new EntityQuery();
        FilterName = filterName;
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="EntityHistoryQuery{TKey, TReadModel}"/> class.
    /// </summary>
    /// <param name="id">The identifier of the entity to retrieve the history for. This value cannot be <see langword="null"/>.</param>
    /// <param name="query">The optional <see cref="EntityQuery"/> defining the filter, sort, and pagination criteria for the versions. If <see langword="null"/>, a new empty <see cref="EntityQuery"/> will be created.</param>
    /// <param name="filterName">Optional name of a specific filter pipeline to apply during query execution.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="id"/> is <see langword="null"/>.</exception>
    [JsonConstructor]
    [SerializationConstructor]
    public EntityHistoryQuery([NotNull] TKey id, EntityQuery? query = null, string? filterName = null)
        : this(principal: null, id, query, filterName)
    {
    }

    /// <summary>
    /// Gets the identifier of the entity to retrieve the history for.
    /// </summary>
    [NotNull]
    [JsonPropertyName("id")]
    public TKey Id { get; }

    /// <summary>
    /// Gets the <see cref="EntityQuery"/> defining the filter, sort, and pagination criteria for the versions.
    /// </summary>
    /// <value>
    /// An <see cref="EntityQuery"/> object. This property is never <see langword="null"/> as it is initialized in the constructor.
    /// </value>
    [JsonPropertyName("query")]
    public EntityQuery Query { get; }

    /// <summary>
    /// Gets the optional name of a specific filter pipeline to apply during query execution.
    /// </summary>
    /// <value>
    /// A string representing the name of the filter pipeline, or <see langword="null"/> if the default query pipeline should be used.
    /// </value>
    [JsonPropertyName("filterName")]
    public string? FilterName { get; }

    /// <summary>
    /// Generates a cache key for the query based on the entity identifier and the <see cref="EntityQuery"/> hash code.
    /// </summary>
    /// <returns>A string representing the cache key for the query.</returns>
    public override string GetCacheKey()
        => CacheTagger.GetKey<TReadModel, string>(CacheTagger.Buckets.History, $"{Id}.{Query.GetHashCode()}");

    /// <summary>
    /// Gets the cache tag associated with the <typeparamref name="TReadModel"/> entity type.
    /// </summary>
    /// <returns>The cache tag for the <typeparamref name="TReadModel"/>.</returns>
    public override string? GetCacheTag()
        => CacheTagger.GetTag<TReadModel>();
}
