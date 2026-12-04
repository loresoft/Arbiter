using System.Net;

using Arbiter.CommandQuery.Extensions;

namespace Arbiter.CommandQuery.Tests.Extensions;

public class ExceptionExtensionsTests
{
    [Test]
    public void DomainExceptionStoresStatusCodeInData()
    {
        var exception = new DomainException(HttpStatusCode.NotFound, "Item not found");

        exception.StatusCode.Should().Be(404);
        exception.Data[DomainException.StatusCodeDataKey].Should().Be(404);
    }

    [Test]
    public void DomainExceptionDefaultsToInternalServerError()
    {
        var exception = new DomainException("Failure");

        exception.StatusCode.Should().Be(500);
        exception.Errors.Should().BeNull();
        exception.Data.Contains(DomainException.ErrorsDataKey).Should().BeFalse();
    }

    [Test]
    public void DomainExceptionStoresErrorsInData()
    {
        var errors = new Dictionary<string, string[]>(StringComparer.Ordinal) { ["Name"] = ["Name is required"] };

        var exception = new DomainException(HttpStatusCode.BadRequest, "Invalid") { Errors = errors };

        exception.Errors.Should().BeSameAs(errors);
        exception.Data[DomainException.ErrorsDataKey].Should().BeSameAs(errors);

        exception.Errors = null;

        exception.Data.Contains(DomainException.ErrorsDataKey).Should().BeFalse();
    }

    [Test]
    public void ToProblemDetailsWithDomainExceptionUsesStatusCodeAndErrors()
    {
        var exception = new DomainException(HttpStatusCode.NotFound, "Item not found")
        {
            Errors = new Dictionary<string, string[]>(StringComparer.Ordinal) { ["id"] = ["Unknown id"] },
        };

        var problemDetails = exception.ToProblemDetails();

        problemDetails.Status.Should().Be(404);
        problemDetails.Title.Should().Be("Not Found");
        problemDetails.Errors.Should().ContainKey("id");
    }

    [Test]
    public void ToProblemDetailsWithStatusCodeUsesOuterMessageAsDetail()
    {
        var inner = new InvalidOperationException("Expected to affect 1 row(s), but actually affected 0 row(s).");
        var exception = new DomainException(HttpStatusCode.Conflict, "Someone else changed this record.", inner);

        var problemDetails = exception.ToProblemDetails();

        problemDetails.Status.Should().Be(409);
        problemDetails.Title.Should().Be("Conflict");
        problemDetails.Detail.Should().Be("Someone else changed this record.");
    }

    [Test]
    public void ToProblemDetailsWithoutStatusCodeUsesInnermostMessageAsDetail()
    {
        var inner = new InvalidOperationException("Root cause");
        var exception = new InvalidOperationException("Wrapper", inner);

        var problemDetails = exception.ToProblemDetails();

        problemDetails.Status.Should().Be(500);
        problemDetails.Detail.Should().Be("Root cause");
    }

    [Test]
    public void ToProblemDetailsWithDataStatusCodeUsesStatusCode()
    {
        var exception = new KeyNotFoundException("Item not found")
        {
            Data = { [DomainException.StatusCodeDataKey] = HttpStatusCode.NotFound },
        };

        var problemDetails = exception.ToProblemDetails();

        problemDetails.Status.Should().Be(404);
        problemDetails.Errors.Should().BeNull();
    }

    [Test]
    public void ToProblemDetailsWithInvalidDataStatusCodeReturnsInternalServerError()
    {
        var exception = new DomainException(42, "Custom code");

        var problemDetails = exception.ToProblemDetails();

        problemDetails.Status.Should().Be(500);
    }

    [Test]
    public void ToProblemDetailsWithoutDataReturnsInternalServerError()
    {
        var exception = new InvalidOperationException("Failure");

        var problemDetails = exception.ToProblemDetails();

        problemDetails.Status.Should().Be(500);
        problemDetails.Errors.Should().BeNull();
    }
}
