using System.Diagnostics.CodeAnalysis;
using System.Net;

using Arbiter.CommandQuery.Models;
using Arbiter.Services.Extensions;

namespace Arbiter.CommandQuery.Extensions;

/// <summary>
/// Extension methods for <see cref="Exception"/>.
/// </summary>
public static class ExceptionExtensions
{
    /// <summary>
    /// Flattens an <see cref="AggregateException"/> into a single <see cref="Exception"/> instance.
    /// </summary>
    [return: NotNullIfNotNull(nameof(exception))]
    public static Exception? Flatten(this Exception? exception)
    {
        if (exception == null)
            return null;

        if (exception is not AggregateException aggregateException)
            return exception;

        // flatten aggregate exceptions with a single inner exception
        aggregateException = aggregateException.Flatten();

        return aggregateException.InnerExceptions?.Count == 1
            ? aggregateException.InnerExceptions[0]
            : aggregateException;
    }

    /// <summary>
    /// Converts an exception to a <see cref="ProblemDetails"/> object.
    /// </summary>
    /// <param name="exception">The exception to convert</param>
    /// <returns>A <see cref="ProblemDetails"/> instance based on the exception</returns>
    /// <remarks>
    /// <para>
    /// <see cref="System.ComponentModel.DataAnnotations.ValidationException"/> is converted to a 400 Bad Request with its
    /// validation errors.
    /// </para>
    /// <para>
    /// Any other exception uses the status code stored in <see cref="Exception.Data"/> under
    /// <see cref="DomainException.StatusCodeDataKey"/>, as an <see cref="int"/> or <see cref="HttpStatusCode"/> in the
    /// 100-599 range, and the errors stored under <see cref="DomainException.ErrorsDataKey"/>. <see cref="DomainException"/>
    /// stores both, and other exceptions can set them directly. Without a status code the result is a 500 Internal Server Error.
    /// </para>
    /// <para>
    /// The detail is the message of an exception that sets a status code, since that message is written for the caller
    /// even when it wraps an inner exception. For any other exception the detail is the message of its innermost exception.
    /// </para>
    /// </remarks>
    public static ProblemDetails ToProblemDetails(this Exception exception)
    {
        var problemDetails = new ProblemDetails();
        var hasStatusCode = false;

        var workingException = Flatten(exception);

        switch (workingException)
        {
            case System.ComponentModel.DataAnnotations.ValidationException validationException:
                var errors = new Dictionary<string, string[]>(StringComparer.Ordinal);

                if (validationException.ValidationResult.ErrorMessage != null)
                {
                    foreach (var memberName in validationException.ValidationResult.MemberNames)
                        errors[memberName] = [validationException.ValidationResult.ErrorMessage];
                }

                problemDetails.Title = "One or more validation errors occurred.";
                problemDetails.Status = (int)HttpStatusCode.BadRequest;
                problemDetails.Errors = errors;
                break;

            case not null when TryGetStatusCode(workingException, out var statusCode):
                var reasonPhrase = GetReasonPhrase(statusCode);
                if (reasonPhrase.IsNullOrWhiteSpace())
                    reasonPhrase = "Internal Server Error";

                problemDetails.Title = reasonPhrase;
                problemDetails.Status = statusCode;
                problemDetails.Errors = GetErrors(workingException);
                hasStatusCode = true;
                break;

            default:
                problemDetails.Title = "Internal Server Error.";
                problemDetails.Status = 500;
                problemDetails.Errors = GetErrors(workingException);
                break;
        }

        if (workingException == null)
            return problemDetails;

        problemDetails.Detail = hasStatusCode
            ? workingException.Message
            : workingException.GetBaseException().Message;
        problemDetails.Exception = workingException.ToString();

        return problemDetails;
    }

    /// <summary>
    /// Gets the status code stored in <see cref="Exception.Data"/> under <see cref="DomainException.StatusCodeDataKey"/>.
    /// </summary>
    /// <param name="exception">The exception to read.</param>
    /// <param name="statusCode">The status code, when the method returns <see langword="true"/>.</param>
    /// <returns><see langword="true"/> when the key holds a valid HTTP status code (100-599); otherwise <see langword="false"/>.</returns>
    private static bool TryGetStatusCode(Exception exception, out int statusCode)
    {
        statusCode = exception.Data[DomainException.StatusCodeDataKey] switch
        {
            int value => value,
            HttpStatusCode value => (int)value,
            _ => 0,
        };

        return statusCode is >= 100 and <= 599;
    }

    /// <summary>
    /// Gets the errors stored in <see cref="Exception.Data"/> under <see cref="DomainException.ErrorsDataKey"/>.
    /// </summary>
    /// <param name="exception">The exception to read.</param>
    /// <returns>The errors, or <see langword="null"/> when the key holds no errors.</returns>
    private static IDictionary<string, string[]>? GetErrors(Exception? exception)
        => exception?.Data[DomainException.ErrorsDataKey] as IDictionary<string, string[]>;

    /// <summary>
    /// Gets the HTTP reason phrase for the specified status code.
    /// </summary>
    /// <param name="statusCode">The HTTP status code.</param>
    /// <returns>The reason phrase for common status codes, or a generic "Status {code}" for others.</returns>
    private static string GetReasonPhrase(int statusCode)
    {
        return statusCode switch
        {
            (int)HttpStatusCode.BadRequest => "Bad Request",
            (int)HttpStatusCode.Unauthorized => "Unauthorized",
            (int)HttpStatusCode.Forbidden => "Forbidden",
            (int)HttpStatusCode.NotFound => "Not Found",
            (int)HttpStatusCode.Conflict => "Conflict",
            (int)HttpStatusCode.InternalServerError => "Internal Server Error",
            _ => $"Status {statusCode}",
        };
    }
}
