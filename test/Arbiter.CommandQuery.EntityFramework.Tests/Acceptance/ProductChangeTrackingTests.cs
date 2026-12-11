using Arbiter.CommandQuery.EntityFramework.Tests.Data;
using Arbiter.CommandQuery.Models;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Event = Arbiter.CommandQuery.EntityFramework.Tests.Data.Entities.Event;
using Product = Arbiter.CommandQuery.EntityFramework.Tests.Data.Entities.Product;
using Task = System.Threading.Tasks.Task;

namespace Arbiter.CommandQuery.EntityFramework.Tests.Acceptance;

public class ProductChangeTrackingTests : DatabaseTestBase
{
    [Test]
    public async Task GetChangeTrackingVersionReturnsVersion()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<TrackerContext>();

        var version = await context.GetChangeTrackingVersionAsync();

        version.Should().NotBeNull();
    }

    [Test]
    public async Task GetChangeTrackingMinValidVersionReturnsVersion()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<TrackerContext>();

        var minimum = await context.GetChangeTrackingMinValidVersionAsync<Product>();
        var current = await context.GetChangeTrackingVersionAsync();

        minimum.Should().NotBeNull();
        minimum.Should().BeLessThanOrEqualTo(current!.Value);
    }

    [Test]
    public async Task GetChangeTrackingMinValidVersionNotTrackedTable()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<TrackerContext>();

        var minimum = await context.GetChangeTrackingMinValidVersionAsync<Event>();

        minimum.Should().BeNull();
    }

    [Test]
    public async Task GetChangedIdentifiersReturnsChangesSinceVersion()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<TrackerContext>();

        var before = new Product { Name = "Change Before", Price = 1 };
        context.Products.Add(before);
        await context.SaveChangesAsync();

        var version = await context.GetChangeTrackingVersionAsync();
        version.Should().NotBeNull();

        var inserted = new Product { Name = "Change Inserted", Price = 2 };
        context.Products.Add(inserted);
        await context.SaveChangesAsync();

        var updated = new Product { Name = "Change Updated", Price = 3 };
        context.Products.Add(updated);
        await context.SaveChangesAsync();

        // capture version after insert so only the update is a change for this row
        var updateVersion = await context.GetChangeTrackingVersionAsync();

        updated.Price = 4;
        await context.SaveChangesAsync();

        var changed = await context
            .GetChangedIdentifiers<Product, int>(version.Value)
            .Select(p => p.Id)
            .ToListAsync();

        changed.Should().Contain(inserted.Id);
        changed.Should().Contain(updated.Id);
        changed.Should().NotContain(before.Id);

        var updatedOnly = await context
            .GetChangedIdentifiers<Product, int>(updateVersion!.Value)
            .Select(p => p.Id)
            .ToListAsync();

        updatedOnly.Should().Contain(updated.Id);
        updatedOnly.Should().NotContain(inserted.Id);
    }

    [Test]
    public async Task GetChangedIdentifiersJoinedToTable()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<TrackerContext>();

        var version = await context.GetChangeTrackingVersionAsync();
        version.Should().NotBeNull();

        var updated = new Product { Name = "Join Updated", Price = 1 };
        context.Products.Add(updated);

        var deleted = new Product { Name = "Join Deleted", Price = 2 };
        context.Products.Add(deleted);

        await context.SaveChangesAsync();

        updated.Price = 3;
        context.Products.Remove(deleted);
        await context.SaveChangesAsync();

        // inner join, changed rows that still exist
        var changedProducts = await (
                from c in context.GetChangedIdentifiers<Product, int>(version.Value)
                join p in context.Products on c.Id equals p.Id
                select p)
            .ToListAsync();

        changedProducts.Should().ContainSingle(p => p.Id == updated.Id)
            .Which.Price.Should().Be(3);
        changedProducts.Should().NotContain(p => p.Id == deleted.Id);

        // left join, deleted rows have no matching product
        var changes = await (
                from c in context.GetChangedIdentifiers<Product, int>(version.Value)
                join p in context.Products on c.Id equals p.Id into products
                from p in products.DefaultIfEmpty()
                select new { c.Id, Product = p })
            .ToListAsync();

        changes.Should().ContainSingle(c => c.Id == updated.Id)
            .Which.Product.Should().NotBeNull();
        changes.Should().ContainSingle(c => c.Id == deleted.Id)
            .Which.Product.Should().BeNull();
    }

    [Test]
    public async Task GetChangedIdentifiersDiscoversTable()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<TrackerContext>();

        var sql = context
            .GetChangedIdentifiers<Product, int>(0)
            .ToQueryString();

        sql.Should().Contain("SELECT c.[Id] AS [Id] FROM CHANGETABLE(CHANGES [dbo].[Product], @p0) AS c");
    }

    [Test]
    public async Task GetChangedIdentifiersUnknownEntityThrows()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<TrackerContext>();

        var action = () => context.GetChangedIdentifiers<EntityIdentifierModel<int>, int>(0);

        action.Should().Throw<InvalidOperationException>();
    }
}
