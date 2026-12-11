---
title: History Query
description: Query to page through every version of an entity stored in a SQL Server system-versioned temporal table
---

# History Query

The `EntityHistoryQuery<TKey, TReadModel>` represents a query to retrieve every version of a single entity from a SQL Server [system-versioned temporal table](https://learn.microsoft.com/sql/relational-databases/tables/temporal-tables). The versions can be filtered, sorted, and paged with an `EntityQuery`, and are returned as an `EntityPagedResult<TReadModel>`.

## Overview

The history query inherits from `CacheableQueryBase<EntityPagedResult<TReadModel>>` which provides automatic security context, caching support, and JSON serialization.

```csharp
public record EntityHistoryQuery<TKey, TReadModel> : CacheableQueryBase<EntityPagedResult<TReadModel>>
```

## Key Features

- **All Versions**: Reads current and historical rows with the EF Core `TemporalAll()` operator (`FOR SYSTEM_TIME ALL`)
- **SQL Server Package**: The handler ships in `Arbiter.CommandQuery.EntityFramework.SqlServer`, keeping the base Entity Framework package provider neutral
- **Hidden Period Columns**: Period columns mapped with `IsTemporal` are supported, including `HIDDEN` columns
- **Filtering, Sorting, Paging**: Full `EntityQuery` support, the same as the [Paged Query](paged.md)
- **Default Ordering**: Most recent version first when no sort is specified
- **Period Normalization**: `ITrackHistory` read models get UTC periods and an open-ended `PeriodEnd` of `DateTime.MaxValue`
- **Tenant Support**: Optional multi-tenant filtering through `TenantHistoryQueryBehavior`
- **Model Checks**: Throws `NotSupportedException` when the context is not using SQL Server, and `InvalidOperationException` when the entity is not mapped to a temporal table

## Installation

```shell
dotnet add package Arbiter.CommandQuery.EntityFramework.SqlServer
```

The query and tenant behavior are part of `Arbiter.CommandQuery`; the Entity Framework handler and its registration are part of `Arbiter.CommandQuery.EntityFramework.SqlServer`.

## Type Parameters

| Parameter    | Description                                              |
| ------------ | -------------------------------------------------------- |
| `TKey`       | The type of the key used to identify the entity          |
| `TReadModel` | The type of the read model returned for each version     |

## Constructor Parameters

| Parameter    | Type               | Description                                                                              |
| ------------ | ------------------ | ---------------------------------------------------------------------------------------- |
| `principal`  | `ClaimsPrincipal?` | The user's security context. Used for audit tracking and authorization                   |
| `id`         | `TKey`             | The identifier of the entity to retrieve the versions for                                |
| `query`      | `EntityQuery?`     | The query criteria defining filters, sorting, and pagination (defaults to empty if null) |
| `filterName` | `string?`          | The optional name of the query pipeline filter to apply                                  |

## Properties

| Property     | Type          | Description                                                  |
| ------------ | ------------- | ------------------------------------------------------------ |
| `Id`         | `TKey`        | The identifier of the entity                                 |
| `Query`      | `EntityQuery` | The query criteria defining filters, sorting, and pagination |
| `FilterName` | `string?`     | The optional name of the query pipeline filter               |

## Requirements

### Temporal Table

The table must be system-versioned. The period columns can be `HIDDEN` and should be `datetime2` to map to `DateTime`.

```sql
CREATE TABLE [dbo].[Product]
(
    [Id] INT IDENTITY (1, 1) NOT NULL,
    [Name] NVARCHAR(100) NOT NULL,
    [Price] DECIMAL(18, 2) NOT NULL,
    -- ... other columns
    [PeriodStart] DATETIME2 GENERATED ALWAYS AS ROW START HIDDEN NOT NULL,
    [PeriodEnd] DATETIME2 GENERATED ALWAYS AS ROW END HIDDEN NOT NULL,
    CONSTRAINT [PK_Product] PRIMARY KEY CLUSTERED ([Id] ASC),
    PERIOD FOR SYSTEM_TIME ([PeriodStart], [PeriodEnd])
)
WITH (SYSTEM_VERSIONING = ON (HISTORY_TABLE = [dbo].[ProductHistory]));
```

### Entity

The entity must implement `IHaveIdentifier<TKey>` and `ITrackHistory`:

```csharp
public class Product : IHaveIdentifier<int>, ITrackCreated, ITrackUpdated, ITrackHistory
{
    public int Id { get; set; }
    public string Name { get; set; } = null!;
    public decimal Price { get; set; }

    // ... audit properties

    public DateTime PeriodStart { get; set; }
    public DateTime PeriodEnd { get; set; }
}
```

### Entity Mapping

The entity must be configured as a temporal table with `IsTemporal`, mapping the `ITrackHistory` properties as the period start and end:

```csharp
builder.ToTable("Product", "dbo", tableBuilder => tableBuilder.IsTemporal(temporal =>
{
    temporal.UseHistoryTable("ProductHistory", "dbo");
    temporal.HasPeriodStart(nameof(Product.PeriodStart));
    temporal.HasPeriodEnd(nameof(Product.PeriodEnd));
}));
```

### Read Model

Implement `ITrackHistory` on the read model to receive the normalized period values:

```csharp
public class ProductReadModel : EntityReadModel<int>, ITrackHistory
{
    public string Name { get; set; } = null!;
    public decimal Price { get; set; }

    public DateTime PeriodStart { get; set; }
    public DateTime PeriodEnd { get; set; }
}
```

## Period Normalization

When `TReadModel` implements `ITrackHistory`, each returned version is normalized:

- `PeriodStart` is marked as `DateTimeKind.Utc` (SQL Server records periods in UTC)
- `PeriodEnd` of the current version (`9999-12-31 23:59:59.9999999`) becomes `DateTime.MaxValue`
- Other `PeriodEnd` values are marked as `DateTimeKind.Utc`

The current version can be found with `PeriodEnd == DateTime.MaxValue`. A deleted entity has no open-ended version.

Override `NormalizeHistory` in a derived handler to customize this behavior.

## Service Registration

The history query is not registered by `AddEntityQueries`. Register it for each temporal entity:

```csharp
using Arbiter.CommandQuery.EntityFramework;

services.AddEntityHistoryQuery<TrackerContext, Product, int, ProductReadModel>();
```

To use a custom handler:

```csharp
services.AddEntityHistoryQuery<int, ProductReadModel, ProductHistoryQueryHandler>();
```

## Pipeline Behaviors

- **Tenant Security**: `TenantHistoryQueryBehavior` (if read model implements `IHaveTenant<TKey>`)
  - Automatically filters versions to the user's tenant
- **Caching**: `HybridCacheQueryBehavior` (when registered)
  - Cache key includes the identifier and the query criteria hash

Soft delete filtering is intentionally not applied, so versions where the entity was soft deleted are included. EF Core global query filters on the entity still apply.

## Usage Examples

### All Versions

```csharp
var query = new EntityHistoryQuery<int, ProductReadModel>(principal, productId);
var result = await mediator.Send(query);

foreach (var version in result?.Data ?? [])
    Console.WriteLine($"{version.PeriodStart:u} - {version.PeriodEnd:u}: {version.Name}");
```

### Paged Versions

```csharp
var entityQuery = new EntityQuery { Page = 1, PageSize = 20 };
var query = new EntityHistoryQuery<int, ProductReadModel>(principal, productId, entityQuery);
var result = await mediator.Send(query);
```

### Filtered and Sorted Versions

```csharp
var filter = new EntityFilter
{
    Name = nameof(ProductReadModel.UpdatedBy),
    Operator = FilterOperators.Equal,
    Value = "William Adama",
};

var entityQuery = new EntityQuery { Filter = filter }
    .AddSort($"{nameof(ProductReadModel.PeriodStart)}:asc");

var query = new EntityHistoryQuery<int, ProductReadModel>(principal, productId, entityQuery);
var result = await mediator.Send(query);
```

## Customizing the Handler

`EntityHistoryQueryHandler<TContext, TEntity, TKey, TReadModel>` exposes virtual methods for customization:

| Method                | Description                                                                                 |
| --------------------- | ------------------------------------------------------------------------------------------- |
| `CreateHistoryQuery`  | Creates the base `IQueryable<TEntity>`; checks the provider and model, then calls `TemporalAll()` |
| `BuildQuery`          | Applies the `EntityQuery` filter and raw query                                              |
| `QueryTotal`          | Counts the matching versions                                                                |
| `QueryPaged`          | Sorts, pages, and projects the versions                                                     |
| `NormalizeHistory`    | Normalizes the period values of each read model                                             |

For example, `CreateHistoryQuery` can be overridden to limit the versions to a time range with `TemporalBetween()`:

```csharp
public class ProductHistoryQueryHandler
    : EntityHistoryQueryHandler<TrackerContext, Product, int, ProductReadModel>
{
    public ProductHistoryQueryHandler(ILoggerFactory loggerFactory, TrackerContext dataContext, IMapper mapper)
        : base(loggerFactory, dataContext, mapper)
    {
    }

    protected override IQueryable<Product> CreateHistoryQuery()
        => DataContext.Products.TemporalBetween(DateTime.UtcNow.AddYears(-1), DateTime.UtcNow);
}
```

## Return Values

- **Success**: Returns `EntityPagedResult<TReadModel>` with `Total` and the current page of versions in `Data`
- **No Versions**: Returns a result with empty `Data` (and `Total` not set) when the identifier has no history
- **Exception**: Throws `NotSupportedException` when the database provider is not SQL Server

## Error Handling

- **`ArgumentNullException`**: When the request parameter is null
- **`NotSupportedException`**: When the `DbContext` is not using the SQL Server provider
- **`InvalidOperationException`**: When the entity is not part of the model or not configured with `IsTemporal`
- **`SqlException`**: When the database table is not system-versioned

## Best Practices

1. **Page the Results**: Frequently updated entities can have many versions
2. **Use `datetime2` Periods**: Map period columns to `DateTime`, which is what `ITrackHistory` expects
3. **Index the History Table**: Index the history table on the key and period columns for efficient lookups
4. **Retention**: Consider a `HISTORY_RETENTION_PERIOD` to limit history table growth
