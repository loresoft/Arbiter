using Arbiter.CommandQuery.Endpoints;
using Arbiter.Server;

using Tracker.WebService.Domain.Models;

namespace Tracker.WebService.Endpoints;

[RegisterSingleton<IEndpointRoute>(Duplicate = DuplicateStrategy.Append)]
public class StatusEndpoint : EntityCommandEndpointBase<string, StatusReadModel, StatusReadModel, StatusCreateModel, StatusUpdateModel>
{
    public StatusEndpoint(ILoggerFactory loggerFactory)
        : base(loggerFactory, "Status")
    { }
}
