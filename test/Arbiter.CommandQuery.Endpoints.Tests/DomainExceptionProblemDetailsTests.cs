using System.Net;

using Arbiter.Server;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace Arbiter.CommandQuery.Endpoints.Tests;

public class DomainExceptionProblemDetailsTests
{
    [Test]
    public void DataKeysMatchProblemDetailsExtensions()
    {
        // Arbiter.Server does not reference DomainException, so the keys are the contract between the two packages
        DomainException.StatusCodeDataKey.Should().Be(ProblemDetailsExtensions.StatusCodeDataKey);
        DomainException.ErrorsDataKey.Should().Be(ProblemDetailsExtensions.ErrorsDataKey);
    }

    [Test]
    public void ToProblemDetailsWithDomainExceptionUsesStatusCodeAndErrors()
    {
        // Arrange
        var exception = new DomainException(HttpStatusCode.NotFound, "Item not found")
        {
            Errors = new Dictionary<string, string[]>(StringComparer.Ordinal) { ["id"] = ["Unknown id"] },
        };

        // Act
        var problemDetails = exception.ToProblemDetails();

        // Assert
        problemDetails.Status.Should().Be(StatusCodes.Status404NotFound);
        problemDetails.Title.Should().Be("One or more validation errors occurred.");
        problemDetails.Detail.Should().Be("Item not found");
        problemDetails.Should().BeOfType<HttpValidationProblemDetails>()
            .Which.Errors.Should().ContainKey("id");
    }

    [Test]
    public void ToProblemDetailsWithDefaultDomainExceptionReturnsInternalServerError()
    {
        // Arrange
        var exception = new DomainException("Failure");

        // Act
        var problemDetails = exception.ToProblemDetails();

        // Assert
        problemDetails.Status.Should().Be(StatusCodes.Status500InternalServerError);
        problemDetails.Should().NotBeOfType<HttpValidationProblemDetails>();
    }

    [Test]
    public void ToProblemDetailsWithOtherExceptionReturnsInternalServerError()
    {
        // Arrange
        var exception = new InvalidOperationException("Failure");

        // Act
        var problemDetails = exception.ToProblemDetails();

        // Assert
        problemDetails.Status.Should().Be(StatusCodes.Status500InternalServerError);
    }

    [Test]
    public void CustomizeProblemDetailsWithDomainExceptionUsesStatusCodeAndErrors()
    {
        // Arrange
        var exception = new DomainException(StatusCodes.Status409Conflict, "Duplicate name")
        {
            Errors = new Dictionary<string, string[]>(StringComparer.Ordinal) { ["Name"] = ["Name is taken"] },
        };

        var httpContext = new DefaultHttpContext();
        httpContext.Response.StatusCode = StatusCodes.Status500InternalServerError;

        var context = new ProblemDetailsContext
        {
            HttpContext = httpContext,
            Exception = exception,
        };

        // Act
        ProblemDetailsExtensions.CustomizeProblemDetails(context);

        // Assert
        httpContext.Response.StatusCode.Should().Be(StatusCodes.Status409Conflict);
        context.ProblemDetails.Status.Should().Be(StatusCodes.Status409Conflict);
        context.ProblemDetails.Should().BeOfType<HttpValidationProblemDetails>()
            .Which.Errors.Should().ContainKey("Name");
    }
}
