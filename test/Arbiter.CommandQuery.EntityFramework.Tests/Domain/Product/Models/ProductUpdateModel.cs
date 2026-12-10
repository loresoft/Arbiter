namespace Arbiter.CommandQuery.EntityFramework.Tests.Domain.Models;

public class ProductUpdateModel
    : ITrackUpdated, ITrackConcurrency
{
    public string Name { get; set; } = null!;

    public string? Description { get; set; }

    public decimal Price { get; set; }

    public DateTimeOffset Updated { get; set; }

    public string? UpdatedBy { get; set; }

    public long RowVersion { get; set; }
}
