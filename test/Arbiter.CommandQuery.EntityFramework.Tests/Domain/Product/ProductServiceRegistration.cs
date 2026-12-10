using Microsoft.Extensions.DependencyInjection;

using Context = Arbiter.CommandQuery.EntityFramework.Tests.Data;
using Entities = Arbiter.CommandQuery.EntityFramework.Tests.Data.Entities;

#pragma warning disable IDE0130 // Namespace does not match folder structure
namespace Arbiter.CommandQuery.EntityFramework.Tests.Domain;

public static class ProductServiceRegistration
{
    [RegisterServices]
    public static void Register(IServiceCollection services)
    {
        services.AddEntityQueries<Context.TrackerContext, Entities.Product, int, Models.ProductReadModel>();
        services.AddEntityCommands<Context.TrackerContext, Entities.Product, int, Models.ProductReadModel, Models.ProductCreateModel, Models.ProductUpdateModel>();
        services.AddEntityHistoryQuery<Context.TrackerContext, Entities.Product, int, Models.ProductReadModel>();
    }
}
