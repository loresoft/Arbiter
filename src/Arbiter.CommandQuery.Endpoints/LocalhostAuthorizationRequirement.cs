using Microsoft.AspNetCore.Authorization;

namespace Arbiter.CommandQuery.Endpoints;

/// <summary>
/// An <see cref="IAuthorizationRequirement"/> that is satisfied only when the current request originates
/// from a loopback address (127.0.0.1, ::1).
/// </summary>
/// <remarks>
/// Use <see cref="LocalhostAuthorizationDefaults.PolicyName"/> to apply the prebuilt policy that registers
/// this requirement with <see cref="LocalhostAuthorizationHandler"/>.
/// </remarks>
public class LocalhostAuthorizationRequirement : IAuthorizationRequirement;
