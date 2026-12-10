using Arbiter.CommandQuery.Commands;
using Arbiter.CommandQuery.EntityFramework.Tests.Domain.Models;
using Arbiter.CommandQuery.Queries;
using Arbiter.Mapping;
using Arbiter.Mediation;

using Microsoft.Extensions.DependencyInjection;

using Task = System.Threading.Tasks.Task;

namespace Arbiter.CommandQuery.EntityFramework.Tests.Acceptance;

public class ProductHistoryTests : DatabaseTestBase
{
    [Test]
    public async Task EntityHistoryQueryReturnsAllVersions()
    {
        var mediator = ServiceProvider.GetRequiredService<IMediator>();
        var productId = await CreateProductWithVersions(mediator, "History");

        var historyQuery = new EntityHistoryQuery<int, ProductReadModel>(MockPrincipal.Default, productId);
        var historyResult = await mediator.Send(historyQuery);

        historyResult.Should().NotBeNull();
        historyResult.Total.Should().Be(3);
        historyResult.Data.Should().NotBeNull();
        historyResult.Data.Should().HaveCount(3);
        historyResult.Data.Should().OnlyContain(p => p.Id == productId);

        // most recent version first
        var names = historyResult.Data.Select(p => p.Name).ToList();
        names.Should().Equal("History v3", "History v2", "History v1");

        // current version is open-ended
        var current = historyResult.Data[0];
        current.PeriodEnd.Should().Be(DateTime.MaxValue);
        current.PeriodEnd.Kind.Should().Be(DateTimeKind.Utc);
        current.PeriodStart.Kind.Should().Be(DateTimeKind.Utc);

        // periods are contiguous
        historyResult.Data[1].PeriodEnd.Should().Be(historyResult.Data[0].PeriodStart);
        historyResult.Data[2].PeriodEnd.Should().Be(historyResult.Data[1].PeriodStart);
        historyResult.Data[2].PeriodEnd.Kind.Should().Be(DateTimeKind.Utc);
    }

    [Test]
    public async Task EntityHistoryQueryPaged()
    {
        var mediator = ServiceProvider.GetRequiredService<IMediator>();
        var productId = await CreateProductWithVersions(mediator, "Paged");

        var entityQuery = new EntityQuery { Page = 2, PageSize = 2 };
        var historyQuery = new EntityHistoryQuery<int, ProductReadModel>(MockPrincipal.Default, productId, entityQuery);
        var historyResult = await mediator.Send(historyQuery);

        historyResult.Should().NotBeNull();
        historyResult.Total.Should().Be(3);
        historyResult.Data.Should().ContainSingle()
            .Which.Name.Should().Be("Paged v1");
    }

    [Test]
    public async Task EntityHistoryQuerySortAndFilter()
    {
        var mediator = ServiceProvider.GetRequiredService<IMediator>();
        var productId = await CreateProductWithVersions(mediator, "Filter");

        var filter = new EntityFilter
        {
            Name = nameof(ProductReadModel.Name),
            Operator = FilterOperators.NotEqual,
            Value = "Filter v2",
        };

        var entityQuery = new EntityQuery { Filter = filter }
            .AddSort($"{nameof(ProductReadModel.PeriodStart)}:asc");

        var historyQuery = new EntityHistoryQuery<int, ProductReadModel>(MockPrincipal.Default, productId, entityQuery);
        var historyResult = await mediator.Send(historyQuery);

        historyResult.Should().NotBeNull();
        historyResult.Total.Should().Be(2);
        historyResult.Data.Should().NotBeNull();
        historyResult.Data.Select(p => p.Name).Should().Equal("Filter v1", "Filter v3");
    }

    [Test]
    public async Task EntityHistoryQueryIncludesDeletedEntity()
    {
        var mediator = ServiceProvider.GetRequiredService<IMediator>();
        var productId = await CreateProductWithVersions(mediator, "Deleted");

        var deleteCommand = new EntityDeleteCommand<int, ProductReadModel>(MockPrincipal.Default, productId);
        await mediator.Send(deleteCommand);

        var historyQuery = new EntityHistoryQuery<int, ProductReadModel>(MockPrincipal.Default, productId);
        var historyResult = await mediator.Send(historyQuery);

        historyResult.Should().NotBeNull();
        historyResult.Data.Should().NotBeNull();

        // delete handler saves update metadata before deleting, adding a version
        historyResult.Total.Should().Be(4);
        historyResult.Data.Should().OnlyContain(p => p.PeriodEnd != DateTime.MaxValue);
        historyResult.Data[0].UpdatedBy.Should().Be(MockPrincipal.Default.Identity?.Name);
    }

    [Test]
    public async Task EntityHistoryQueryUnknownIdentifier()
    {
        var mediator = ServiceProvider.GetRequiredService<IMediator>();

        var historyQuery = new EntityHistoryQuery<int, ProductReadModel>(MockPrincipal.Default, -1);
        var historyResult = await mediator.Send(historyQuery);

        historyResult.Should().NotBeNull();
        historyResult.Total.GetValueOrDefault().Should().Be(0);
        historyResult.Data.Should().BeEmpty();
    }

    private async Task<int> CreateProductWithVersions(IMediator mediator, string name)
    {
        var mapper = ServiceProvider.GetRequiredService<IMapper>();

        var createModel = new ProductCreateModel
        {
            Name = $"{name} v1",
            Price = 10,
        };

        var createCommand = new EntityCreateCommand<ProductCreateModel, ProductReadModel>(MockPrincipal.Default, createModel);
        var current = await mediator.Send(createCommand);
        current.Should().NotBeNull();

        for (int version = 2; version <= 3; version++)
        {
            var updateModel = mapper.Map<ProductReadModel, ProductUpdateModel>(current);
            updateModel.Name = $"{name} v{version}";

            var updateCommand = new EntityUpdateCommand<int, ProductUpdateModel, ProductReadModel>(MockPrincipal.Default, current.Id, updateModel);
            current = await mediator.Send(updateCommand);
            current.Should().NotBeNull();
        }

        return current.Id;
    }
}
