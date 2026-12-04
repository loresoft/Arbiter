
using Arbiter.CommandQuery;
using Arbiter.CommandQuery.Endpoints;
using Arbiter.OpenTelemetry.Server;
using Arbiter.Server;

using AspNetCore.SecurityKey;

using Microsoft.AspNetCore.Http.Json;
using Microsoft.AspNetCore.ResponseCompression;
using Microsoft.Extensions.Options;

using Scalar.AspNetCore;

using Tracker.WebService.Services;

namespace Tracker.WebService;

public static class Program
{
    private const string OutputTemplate = "{Timestamp:HH:mm:ss.fff} [{Level:u1}] {Message:lj}{NewLine}{Exception}";

    public static int Main(string[] args)
    {
        try
        {
            WebApplicationBuilder builder = WebApplication.CreateBuilder(args);

            ConfigureLogging(builder);
            ConfigureServices(builder);

            var app = builder.Build();
            ConfigureMiddleware(app);

            app.Run();

            return 0;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"Host terminated unexpectedly: {ex.Message}");
            Console.Error.WriteLine(ex.ToString());
            return 1;
        }
    }

    private static void ConfigureLogging(WebApplicationBuilder builder)
    {
        builder.AddOpenTelemetry(options => options.BuildVersion = ThisAssembly.FileVersion);
    }

    private static void ConfigureServices(WebApplicationBuilder builder)
    {
        var services = builder.Services;
        var configuration = builder.Configuration;

        builder.Services
            .AddAuthentication()
            .AddSecurityKey();

        builder.Services
            .AddAuthorization();

        builder.Services
            .AddSecurityKey();

        services
            .AddProblemDetails(ProblemDetailsExtensions.Configure)
            .AddHttpContextAccessor();

        services
            .AddTrackerWebService();

        services
            .AddMemoryCache();

        services
            .AddOpenApi();

        services
            .AddEndpointRoutes()
            .AddDiagnosticRoutes(options =>
            {
                // sample application opts in to the sensitive diagnostics routes
                options.ConfigurationEnabled = true;
                options.ConfigurationReloadEnabled = true;
                options.CacheClearEnabled = true;
                options.AuthorizationPolicy = SecurityKeyAuthenticationDefaults.AuthenticationScheme;

                // don't echo the security key header from the claims-check route
                options.Redaction.RedactHeader("X-API-KEY");
            });

        services
            .ConfigureHttpJsonOptions(options => options.SerializerOptions.AddDomainOptions())
            .AddSingleton(sp => sp.GetRequiredService<IOptions<JsonOptions>>().Value.SerializerOptions);

        services
            .AddResponseCompression(options => options.EnableForHttps = true);

        services
            .AddEnvironmentOptions();

    }

    private static void ConfigureMiddleware(WebApplication app)
    {
        app.UseExceptionHandler();
        app.UseStatusCodePages();

        if (!app.Environment.IsDevelopment())
        {
            app.UseHsts();
            app.UseResponseCompression();
        }

        app.UseRequestLogging(config => config.IncludeRequestBody = RequestBodyLogging.Always);


        app.UseHttpsRedirection();

        app.UseAuthentication();
        app.UseAuthorization();

        app.UseClaimLogging();

        app.MapOpenApi();
        app.MapScalarApiReference();

        app.MapEndpointRoutes().RequireAuthorization();
    }
}
