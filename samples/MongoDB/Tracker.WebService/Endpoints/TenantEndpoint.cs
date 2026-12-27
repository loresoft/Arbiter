using Arbiter.CommandQuery.Endpoints;
using Arbiter.Server;

using Tracker.WebService.Domain.Models;

namespace Tracker.WebService.Endpoints;

[RegisterSingleton<IEndpointRoute>(Duplicate = DuplicateStrategy.Append)]
public class TenantEndpoint : EntityCommandEndpointBase<string, TenantReadModel, TenantReadModel, TenantCreateModel, TenantUpdateModel>
{
    public TenantEndpoint(ILoggerFactory loggerFactory)
        : base(loggerFactory, "Tenant")
    { }
}
