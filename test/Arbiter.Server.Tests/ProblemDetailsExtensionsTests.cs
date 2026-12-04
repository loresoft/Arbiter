using System.ComponentModel.DataAnnotations;
using System.Net;
using System.Text.Json;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;

namespace Arbiter.Server.Tests;

public class ProblemDetailsExtensionsTests
{
    [Test]
    public void ToProblemDetailsWithValidationExceptionReturnsBadRequest()
    {
        // Arrange
        var exception = new ValidationException(new ValidationResult("Name is required", ["Name"]), null, null);

        // Act
        var problemDetails = exception.ToProblemDetails();

        // Assert
        problemDetails.Status.Should().Be(StatusCodes.Status400BadRequest);
        problemDetails.Title.Should().Be("One or more validation errors occurred.");
        problemDetails.Should().BeOfType<HttpValidationProblemDetails>()
            .Which.Errors.Should().ContainKey("Name");
    }

    [Test]
    public void ToProblemDetailsWithDataStatusCodeUsesStatusCode()
    {
        // Arrange
        var exception = new KeyNotFoundException("Item not found")
        {
            Data = { [ProblemDetailsExtensions.StatusCodeDataKey] = StatusCodes.Status404NotFound },
        };

        // Act
        var problemDetails = exception.ToProblemDetails();

        // Assert
        problemDetails.Status.Should().Be(StatusCodes.Status404NotFound);
        problemDetails.Title.Should().Be("Not Found");
        problemDetails.Detail.Should().Be("Item not found");
        problemDetails.Should().NotBeOfType<HttpValidationProblemDetails>();
    }

    [Test]
    public void ToProblemDetailsWithDataHttpStatusCodeUsesStatusCode()
    {
        // Arrange
        var exception = new InvalidOperationException("Conflict")
        {
            Data = { [ProblemDetailsExtensions.StatusCodeDataKey] = HttpStatusCode.Conflict },
        };

        // Act
        var problemDetails = exception.ToProblemDetails();

        // Assert
        problemDetails.Status.Should().Be(StatusCodes.Status409Conflict);
        problemDetails.Title.Should().Be("Conflict");
    }

    [Test]
    public void ToProblemDetailsWithDataErrorsReturnsErrors()
    {
        // Arrange
        var errors = new Dictionary<string, string[]>(StringComparer.Ordinal) { ["id"] = ["Unknown id"] };
        var exception = new KeyNotFoundException("Item not found")
        {
            Data =
            {
                [ProblemDetailsExtensions.StatusCodeDataKey] = StatusCodes.Status404NotFound,
                [ProblemDetailsExtensions.ErrorsDataKey] = errors,
            },
        };

        // Act
        var problemDetails = exception.ToProblemDetails();

        // Assert
        problemDetails.Status.Should().Be(StatusCodes.Status404NotFound);
        problemDetails.Should().BeOfType<HttpValidationProblemDetails>()
            .Which.Errors.Should().ContainKey("id");
    }

    [Test]
    public void ToProblemDetailsWithDataErrorsAndNoStatusCodeReturnsErrorsWithInternalServerError()
    {
        // Arrange
        var errors = new Dictionary<string, string[]>(StringComparer.Ordinal) { ["id"] = ["Unknown id"] };
        var exception = new InvalidOperationException("Failure")
        {
            Data = { [ProblemDetailsExtensions.ErrorsDataKey] = errors },
        };

        // Act
        var problemDetails = exception.ToProblemDetails();

        // Assert
        problemDetails.Status.Should().Be(StatusCodes.Status500InternalServerError);
        problemDetails.Should().BeOfType<HttpValidationProblemDetails>()
            .Which.Errors.Should().ContainKey("id");
    }

    [Test]
    public void ToProblemDetailsWithoutDataReturnsInternalServerError()
    {
        // Arrange
        var exception = new InvalidOperationException("Failure");

        // Act
        var problemDetails = exception.ToProblemDetails();

        // Assert
        problemDetails.Status.Should().Be(StatusCodes.Status500InternalServerError);
        problemDetails.Title.Should().Be("Internal Server Error");
    }

    [Test]
    public void ToProblemDetailsWithoutHttpContextExcludesExceptionDetails()
    {
        // Arrange
        var exception = new InvalidOperationException("Failure");

        // Act
        var problemDetails = exception.ToProblemDetails();

        // Assert
        problemDetails.Extensions.Should().NotContainKey("exception");
    }

    [Test]
    [Arguments(true)]
    [Arguments(false)]
    public void ToProblemDetailsWithFlagIncludesExceptionDetailsWhenRequested(bool includeExceptionDetails)
    {
        // Arrange
        var exception = new InvalidOperationException("Failure");

        // Act
        var problemDetails = exception.ToProblemDetails(includeExceptionDetails);

        // Assert
        problemDetails.Extensions.ContainsKey("exception").Should().Be(includeExceptionDetails);
    }

    [Test]
    [Arguments(ExceptionDetailsMode.Development, "Development", true)]
    [Arguments(ExceptionDetailsMode.Development, "Production", false)]
    [Arguments(ExceptionDetailsMode.Always, "Production", true)]
    [Arguments(ExceptionDetailsMode.Never, "Development", false)]
    public void ToProblemDetailsWithHttpContextIncludesExceptionDetailsByMode(
        ExceptionDetailsMode mode,
        string environmentName,
        bool expected)
    {
        // Arrange
        var httpContext = CreateHttpContext(environmentName, mode);
        var exception = new InvalidOperationException("Failure");

        // Act
        var problemDetails = exception.ToProblemDetails(httpContext);

        // Assert
        problemDetails.Extensions.ContainsKey("exception").Should().Be(expected);
    }

    [Test]
    public void ToProblemDetailsWithHttpContextAndUnconfiguredOptionsIncludesExceptionDetailsInDevelopment()
    {
        // Arrange
        var services = new ServiceCollection();
        services.AddSingleton<IHostEnvironment>(new TestHostEnvironment("Development"));

        var httpContext = new DefaultHttpContext { RequestServices = services.BuildServiceProvider() };
        var exception = new InvalidOperationException("Failure");

        // Act
        var problemDetails = exception.ToProblemDetails(httpContext);

        // Assert
        problemDetails.Extensions.Should().ContainKey("exception")
            .WhoseValue.Should().BeOfType<string>().Which.Should().Contain("Failure");
    }

    [Test]
    [Arguments(0)]
    [Arguments(42)]
    [Arguments(600)]
    [Arguments("404")]
    public void ToProblemDetailsWithInvalidDataStatusCodeReturnsInternalServerError(object statusCode)
    {
        // Arrange
        var exception = new InvalidOperationException("Failure")
        {
            Data = { [ProblemDetailsExtensions.StatusCodeDataKey] = statusCode },
        };

        // Act
        var problemDetails = exception.ToProblemDetails();

        // Assert
        problemDetails.Status.Should().Be(StatusCodes.Status500InternalServerError);
    }

    [Test]
    public void ToProblemDetailsMapsSingleInnerExceptionOfAggregateException()
    {
        // Arrange
        var inner = new KeyNotFoundException("Item not found")
        {
            Data = { [ProblemDetailsExtensions.StatusCodeDataKey] = StatusCodes.Status404NotFound },
        };
        var exception = new AggregateException(inner);

        // Act
        var problemDetails = exception.ToProblemDetails();

        // Assert
        problemDetails.Status.Should().Be(StatusCodes.Status404NotFound);
    }


    [Test]
    public void CustomizeProblemDetailsWithDataStatusCodeSetsStatus()
    {
        // Arrange
        var exception = new KeyNotFoundException("Item not found")
        {
            Data = { [ProblemDetailsExtensions.StatusCodeDataKey] = StatusCodes.Status404NotFound },
        };

        var (context, httpContext) = CreateContext(exception);

        // Act
        ProblemDetailsExtensions.CustomizeProblemDetails(context);

        // Assert
        httpContext.Response.StatusCode.Should().Be(StatusCodes.Status404NotFound);
        context.ProblemDetails.Status.Should().Be(StatusCodes.Status404NotFound);
        context.ProblemDetails.Title.Should().Be("Not Found");
        context.ProblemDetails.Type.Should().BeNull();
        context.ProblemDetails.Detail.Should().Be("Item not found");
        context.ProblemDetails.Extensions.Should().ContainKey("trace-id");
        context.ProblemDetails.Extensions.Should().NotContainKey("exception");
    }

    [Test]
    [Arguments(ExceptionDetailsMode.Development, "Development", true)]
    [Arguments(ExceptionDetailsMode.Development, "Production", false)]
    [Arguments(ExceptionDetailsMode.Always, "Production", true)]
    [Arguments(ExceptionDetailsMode.Never, "Development", false)]
    public void CustomizeProblemDetailsIncludesExceptionDetailsByMode(
        ExceptionDetailsMode mode,
        string environmentName,
        bool expected)
    {
        // Arrange
        var httpContext = CreateHttpContext(environmentName, mode);
        httpContext.Response.StatusCode = StatusCodes.Status500InternalServerError;

        var context = new ProblemDetailsContext
        {
            HttpContext = httpContext,
            Exception = new InvalidOperationException("Failure"),
        };

        // Act
        ProblemDetailsExtensions.CustomizeProblemDetails(context);

        // Assert
        context.ProblemDetails.Extensions.ContainsKey("exception").Should().Be(expected);
    }

    [Test]
    public void CustomizeProblemDetailsMapsSingleInnerExceptionOfAggregateException()
    {
        // Arrange
        var inner = new KeyNotFoundException("Item not found")
        {
            Data = { [ProblemDetailsExtensions.StatusCodeDataKey] = StatusCodes.Status404NotFound },
        };

        var (context, httpContext) = CreateContext(new AggregateException(inner));

        // Act
        ProblemDetailsExtensions.CustomizeProblemDetails(context);

        // Assert
        httpContext.Response.StatusCode.Should().Be(StatusCodes.Status404NotFound);
    }

    [Test]
    public void CustomizeProblemDetailsWithoutExceptionKeepsValues()
    {
        // Arrange
        var httpContext = new DefaultHttpContext();
        httpContext.Response.StatusCode = StatusCodes.Status404NotFound;

        var context = new ProblemDetailsContext
        {
            HttpContext = httpContext,
            ProblemDetails = new ProblemDetails
            {
                Status = StatusCodes.Status404NotFound,
                Title = "Not Found",
                Detail = "Item not found",
            },
        };

        // Act
        ProblemDetailsExtensions.CustomizeProblemDetails(context);

        // Assert
        httpContext.Response.StatusCode.Should().Be(StatusCodes.Status404NotFound);
        context.ProblemDetails.Status.Should().Be(StatusCodes.Status404NotFound);
        context.ProblemDetails.Title.Should().Be("Not Found");
        context.ProblemDetails.Detail.Should().Be("Item not found");
        context.ProblemDetails.Extensions.Should().ContainKey("trace-id");
    }

    [Test]
    public void CustomizeProblemDetailsWithDataErrorsReturnsValidationProblemDetails()
    {
        // Arrange
        var errors = new Dictionary<string, string[]>(StringComparer.Ordinal) { ["Name"] = ["Name is taken"] };
        var exception = new InvalidOperationException("Duplicate name")
        {
            Data =
            {
                [ProblemDetailsExtensions.StatusCodeDataKey] = StatusCodes.Status409Conflict,
                [ProblemDetailsExtensions.ErrorsDataKey] = errors,
            },
        };

        var (context, httpContext) = CreateContext(exception);

        // Act
        ProblemDetailsExtensions.CustomizeProblemDetails(context);

        // Assert
        httpContext.Response.StatusCode.Should().Be(StatusCodes.Status409Conflict);
        context.ProblemDetails.Status.Should().Be(StatusCodes.Status409Conflict);
        context.ProblemDetails.Should().BeOfType<HttpValidationProblemDetails>()
            .Which.Errors.Should().ContainKey("Name");
    }

    [Test]
    public void CustomizeProblemDetailsWithoutDataLeavesStatusUnchanged()
    {
        // Arrange
        var (context, httpContext) = CreateContext(new KeyNotFoundException("Item not found"));

        // Act
        ProblemDetailsExtensions.CustomizeProblemDetails(context);

        // Assert
        httpContext.Response.StatusCode.Should().Be(StatusCodes.Status500InternalServerError);
        context.ProblemDetails.Detail.Should().Be("Item not found");
        context.ProblemDetails.Extensions.Should().ContainKey("trace-id");
    }

    [Test]
    public async Task ProblemResultWithConfigureKeepsConvertedProblemDetails()
    {
        // Arrange
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddProblemDetails(ProblemDetailsExtensions.Configure);

        await using var provider = services.BuildServiceProvider();

        var httpContext = new DefaultHttpContext { RequestServices = provider };
        httpContext.Response.Body = new MemoryStream();

        var errors = new Dictionary<string, string[]>(StringComparer.Ordinal) { ["id"] = ["Unknown id"] };
        var exception = new KeyNotFoundException("Item not found")
        {
            Data =
            {
                [ProblemDetailsExtensions.StatusCodeDataKey] = StatusCodes.Status404NotFound,
                [ProblemDetailsExtensions.ErrorsDataKey] = errors,
            },
        };

        // Act: endpoints return the converted exception, which the problem details service writes and customizes
        await TypedResults.Problem(exception.ToProblemDetails()).ExecuteAsync(httpContext);

        // Assert
        httpContext.Response.StatusCode.Should().Be(StatusCodes.Status404NotFound);

        httpContext.Response.Body.Position = 0;
        using var document = await JsonDocument.ParseAsync(httpContext.Response.Body);
        var root = document.RootElement;

        root.GetProperty("status").GetInt32().Should().Be(StatusCodes.Status404NotFound);
        root.GetProperty("detail").GetString().Should().Be("Item not found");
        root.GetProperty("errors").GetProperty("id")[0].GetString().Should().Be("Unknown id");
        root.TryGetProperty("trace-id", out _).Should().BeTrue();
    }

    private static (ProblemDetailsContext Context, DefaultHttpContext HttpContext) CreateContext(Exception exception)
    {
        var httpContext = new DefaultHttpContext();
        httpContext.Response.StatusCode = StatusCodes.Status500InternalServerError;

        var context = new ProblemDetailsContext
        {
            HttpContext = httpContext,
            Exception = exception,
        };

        return (context, httpContext);
    }

    private static DefaultHttpContext CreateHttpContext(string environmentName, ExceptionDetailsMode mode)
    {
        var services = new ServiceCollection();
        services.AddSingleton<IHostEnvironment>(new TestHostEnvironment(environmentName));
        services.Configure<ProblemDetailsExceptionOptions>(options => options.IncludeExceptionDetails = mode);

        return new DefaultHttpContext { RequestServices = services.BuildServiceProvider() };
    }

    private sealed class TestHostEnvironment(string environmentName) : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = environmentName;

        public string ApplicationName { get; set; } = "Arbiter.Server.Tests";

        public string ContentRootPath { get; set; } = AppContext.BaseDirectory;

        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }
}
