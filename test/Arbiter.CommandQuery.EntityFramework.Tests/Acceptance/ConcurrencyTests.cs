using System.Net;

using Arbiter.CommandQuery.Commands;
using Arbiter.CommandQuery.EntityFramework.Tests.Constants;
using Arbiter.CommandQuery.EntityFramework.Tests.Domain.Models;
using Arbiter.CommandQuery.Queries;
using Arbiter.Mapping;
using Arbiter.Mediation;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Task = System.Threading.Tasks.Task;

namespace Arbiter.CommandQuery.EntityFramework.Tests.Acceptance;

public class ConcurrencyTests : DatabaseTestBase
{
    [Test]
    public async Task UpdateWithStaleRowVersionThrowsConflict()
    {
        var mediator = ServiceProvider.GetRequiredService<IMediator>();
        var mapper = ServiceProvider.GetRequiredService<IMapper>();

        var loaded = await CreateAndRead(mediator);

        // first caller saves, changing the row version
        var firstModel = mapper.Map<TaskReadModel, TaskUpdateModel>(loaded);
        firstModel.Title = "First Update";

        var firstCommand = new EntityUpdateCommand<int, TaskUpdateModel, TaskReadModel>(MockPrincipal.Default, loaded.Id, firstModel);
        var firstResult = await mediator.Send(firstCommand);
        firstResult.Should().NotBeNull();
        firstResult.RowVersion.Should().NotBe(loaded.RowVersion);

        // second caller saves with the row version it loaded before the first update
        var secondModel = mapper.Map<TaskReadModel, TaskUpdateModel>(loaded);
        secondModel.Title = "Second Update";

        var secondCommand = new EntityUpdateCommand<int, TaskUpdateModel, TaskReadModel>(MockPrincipal.Default, loaded.Id, secondModel);
        var action = () => mediator.Send(secondCommand).AsTask();

        var exception = await action.Should().ThrowAsync<DomainException>();
        exception.Which.StatusCode.Should().Be((int)HttpStatusCode.Conflict);
        exception.Which.Message.Should().Contain("changed or deleted by someone else");
        exception.Which.InnerException.Should().BeAssignableTo<DbUpdateConcurrencyException>();

        // the first update is kept
        var current = await Read(mediator, loaded.Id);
        current.Title.Should().Be("First Update");
        current.RowVersion.Should().Be(firstResult.RowVersion);
    }

    [Test]
    public async Task UpdateWithCurrentRowVersionSucceeds()
    {
        var mediator = ServiceProvider.GetRequiredService<IMediator>();
        var mapper = ServiceProvider.GetRequiredService<IMapper>();

        var loaded = await CreateAndRead(mediator);

        var updateModel = mapper.Map<TaskReadModel, TaskUpdateModel>(loaded);
        updateModel.Title = "Current Update";

        var updateCommand = new EntityUpdateCommand<int, TaskUpdateModel, TaskReadModel>(MockPrincipal.Default, loaded.Id, updateModel);
        var updateResult = await mediator.Send(updateCommand);

        updateResult.Should().NotBeNull();
        updateResult.Title.Should().Be("Current Update");
        updateResult.RowVersion.Should().NotBe(loaded.RowVersion);
    }

    [Test]
    public async Task UpdateWithoutRowVersionSkipsCheck()
    {
        var mediator = ServiceProvider.GetRequiredService<IMediator>();
        var mapper = ServiceProvider.GetRequiredService<IMapper>();

        var loaded = await CreateAndRead(mediator);

        // change the row so any row version the caller could have loaded is stale
        var firstModel = mapper.Map<TaskReadModel, TaskUpdateModel>(loaded);
        firstModel.Title = "First Update";

        var firstCommand = new EntityUpdateCommand<int, TaskUpdateModel, TaskReadModel>(MockPrincipal.Default, loaded.Id, firstModel);
        await mediator.Send(firstCommand);

        // a caller that supplies no row version is not checked
        var secondModel = mapper.Map<TaskReadModel, TaskUpdateModel>(loaded);
        secondModel.Title = "Unchecked Update";
        secondModel.RowVersion = 0;

        var secondCommand = new EntityUpdateCommand<int, TaskUpdateModel, TaskReadModel>(MockPrincipal.Default, loaded.Id, secondModel);
        var secondResult = await mediator.Send(secondCommand);

        secondResult.Should().NotBeNull();
        secondResult.Title.Should().Be("Unchecked Update");
    }

    private static async Task<TaskReadModel> CreateAndRead(IMediator mediator)
    {
        var createModel = new Faker<TaskCreateModel>()
            .RuleFor(t => t.TenantId, f => TenantConstants.Test)
            .RuleFor(t => t.StatusId, f => StatusConstants.NotStarted)
            .RuleFor(t => t.PriorityId, f => PriorityConstants.Normal)
            .RuleFor(t => t.Title, f => f.Lorem.Word())
            .RuleFor(t => t.Description, f => f.Lorem.Sentence())
            .Generate();

        var createCommand = new EntityCreateCommand<TaskCreateModel, TaskReadModel>(MockPrincipal.Default, createModel);
        var createResult = await mediator.Send(createCommand);
        createResult.Should().NotBeNull();

        return await Read(mediator, createResult.Id);
    }

    private static async Task<TaskReadModel> Read(IMediator mediator, int id)
    {
        var query = new EntityIdentifierQuery<int, TaskReadModel>(MockPrincipal.Default, id);
        var result = await mediator.Send(query);
        result.Should().NotBeNull();

        return result!;
    }
}
