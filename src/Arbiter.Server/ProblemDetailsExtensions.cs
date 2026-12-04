using System.ComponentModel.DataAnnotations;
using System.Net;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace Arbiter.Server;

/// <summary>
/// Converts exceptions to <see cref="ProblemDetails"/>, either directly with
/// <see cref="ToProblemDetails(Exception, HttpContext?)"/> or for the ASP.NET Core problem details service with
/// <see cref="Configure"/>.
/// </summary>
/// <remarks>
/// <para>
/// Both conversions map an exception the same way. A <see cref="ValidationException"/> is mapped to a 400 Bad Request
/// with its validation errors. Any other exception is mapped by the values stored in its <see cref="Exception.Data"/>:
/// the status code under <see cref="StatusCodeDataKey"/> and the validation errors under <see cref="ErrorsDataKey"/>.
/// Arbiter's <c>DomainException</c> stores both, so it is mapped without this package referencing it, and any other
/// exception can set them directly. An exception without a status code is a 500 Internal Server Error, and an
/// <see cref="AggregateException"/> with a single inner exception is mapped by that inner exception.
/// </para>
/// <para>
/// Problem details with validation errors are returned as <see cref="HttpValidationProblemDetails"/>.
/// </para>
/// <para>
/// The exception details, such as the stack trace, are added in the <c>exception</c> extension only when
/// <see cref="ProblemDetailsExceptionOptions.IncludeExceptionDetails"/> allows it, which by default is when the host
/// environment is Development.
/// </para>
/// <example>
/// The following example throws an exception that is returned as a 404 Not Found:
/// <code>
/// throw new KeyNotFoundException("Item not found")
/// {
///     Data = { [ProblemDetailsExtensions.StatusCodeDataKey] = StatusCodes.Status404NotFound },
/// };
/// </code>
/// </example>
/// </remarks>
public static class ProblemDetailsExtensions
{
    /// <summary>
    /// The <see cref="Exception.Data"/> key that holds the response status code for an exception.
    /// </summary>
    /// <remarks>
    /// The value is an <see cref="int"/> or <see cref="HttpStatusCode"/>, and is used only when it is a valid HTTP
    /// status code (100-599). The key matches <c>DomainException.StatusCodeDataKey</c>, and is prefixed so the value
    /// another library stores under a common name, such as <c>StatusCode</c>, is not returned to the client.
    /// </remarks>
    public const string StatusCodeDataKey = "Arbiter.StatusCode";

    /// <summary>
    /// The <see cref="Exception.Data"/> key that holds the validation errors for an exception.
    /// </summary>
    /// <remarks>
    /// The value is an <see cref="IDictionary{TKey, TValue}"/> of <see cref="string"/> to <see cref="string"/> array,
    /// where the key is the property name and the value is its error messages. The key matches
    /// <c>DomainException.ErrorsDataKey</c>.
    /// </remarks>
    public const string ErrorsDataKey = "Arbiter.Errors";


    /// <summary>
    /// Configures the <see cref="ProblemDetailsOptions"/> for customizing the ProblemDetails response.
    /// </summary>
    /// <param name="options">The problem details options</param>
    /// <example>
    /// <code>
    /// builder.Services.AddProblemDetails(ProblemDetailsExtensions.Configure);
    ///
    /// var app = builder.Build();
    /// app.UseExceptionHandler();
    /// </code>
    /// </example>
    public static void Configure(ProblemDetailsOptions options)
    {
        options.CustomizeProblemDetails = CustomizeProblemDetails;
    }

    /// <summary>
    /// Customizes the ProblemDetails response written by the ASP.NET Core problem details service.
    /// </summary>
    /// <param name="context">The problem details context</param>
    /// <remarks>
    /// <para>
    /// When the problem details are written for an exception, such as by the exception handler middleware, the
    /// response status code, problem details and detail are set from the exception. Exception details are included
    /// as <see cref="ProblemDetailsExceptionOptions.IncludeExceptionDetails"/> allows, by default in the Development
    /// environment only.
    /// </para>
    /// <para>
    /// Problem details written without an exception, such as a <see cref="ToProblemDetails(Exception, HttpContext?)"/>
    /// result returned with <see cref="TypedResults.Problem(ProblemDetails)"/>, keep their values. Every response gets
    /// a <c>trace-id</c>.
    /// </para>
    /// </remarks>
    public static void CustomizeProblemDetails(ProblemDetailsContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        if (context.Exception is { } exception)
            ApplyException(context, exception);

        context.ProblemDetails.Extensions.TryAdd("trace-id", context.HttpContext.TraceIdentifier);
    }


    /// <summary>
    /// Converts an exception to a <see cref="ProblemDetails"/> object.
    /// </summary>
    /// <param name="exception">The exception to convert</param>
    /// <param name="httpContext">
    /// The current request, used to decide whether to include the exception details; without it they are not included.
    /// </param>
    /// <returns>
    /// A <see cref="ProblemDetails"/> instance based on the exception, or an <see cref="HttpValidationProblemDetails"/>
    /// when the exception has validation errors.
    /// </returns>
    /// <remarks>
    /// The status code and validation errors are mapped as described for <see cref="ProblemDetailsExtensions"/>. The
    /// exception details are added in the <c>exception</c> extension when
    /// <see cref="ProblemDetailsExceptionOptions.IncludeExceptionDetails"/>, read from the request services of
    /// <paramref name="httpContext"/>, allows it; by default in the Development environment only.
    /// </remarks>
    /// <example>
    /// <code>
    /// catch (Exception ex)
    /// {
    ///     return TypedResults.Problem(ex.ToProblemDetails(httpContext));
    /// }
    /// </code>
    /// </example>
    public static ProblemDetails ToProblemDetails(this Exception exception, HttpContext? httpContext = null)
        => ToProblemDetails(exception, IncludeExceptionDetails(httpContext));

    /// <summary>
    /// Converts an exception to a <see cref="ProblemDetails"/> object.
    /// </summary>
    /// <param name="exception">The exception to convert</param>
    /// <param name="includeExceptionDetails">
    /// <see langword="true"/> to add the exception details, such as the stack trace, in the <c>exception</c> extension;
    /// otherwise, <see langword="false"/>.
    /// </param>
    /// <returns>
    /// A <see cref="ProblemDetails"/> instance based on the exception, or an <see cref="HttpValidationProblemDetails"/>
    /// when the exception has validation errors.
    /// </returns>
    /// <remarks>
    /// The status code and validation errors are mapped as described for <see cref="ProblemDetailsExtensions"/>.
    /// </remarks>
    public static ProblemDetails ToProblemDetails(this Exception exception, bool includeExceptionDetails)
    {
        ArgumentNullException.ThrowIfNull(exception);

        var (statusCode, errors) = Resolve(exception);
        var status = statusCode ?? StatusCodes.Status500InternalServerError;

        var problemDetails = errors is null
            ? new ProblemDetails { Title = GetTitle(status) }
            : new HttpValidationProblemDetails(errors);

        problemDetails.Status = status;
        problemDetails.Detail = exception.Message;

        if (includeExceptionDetails)
            problemDetails.Extensions["exception"] = exception.ToString();

        return problemDetails;
    }


    /// <summary>
    /// Gets the response status code for an exception from its <see cref="Exception.Data"/> key <see cref="StatusCodeDataKey"/>.
    /// </summary>
    /// <param name="exception">The exception to resolve.</param>
    /// <returns>The status code, or <see langword="null"/> when the exception does not set one.</returns>
    public static int? GetStatusCode(this Exception exception)
        => Resolve(exception).StatusCode;


    private static void ApplyException(ProblemDetailsContext context, Exception exception)
    {
        var response = context.HttpContext.Response;
        var (statusCode, errors) = Resolve(exception);

        if (errors is not null)
        {
            // validation problem details replace the instance, with the validation title
            context.ProblemDetails = new HttpValidationProblemDetails(errors);
        }
        else if (statusCode is not null && statusCode != response.StatusCode)
        {
            // the default type and title describe the original status code; without a type ("about:blank")
            // the title is the reason phrase of the new status code, as returned by ToProblemDetails
            context.ProblemDetails.Type = null;
            context.ProblemDetails.Title = GetTitle(statusCode.Value);
        }

        if (statusCode is not null)
            response.StatusCode = statusCode.Value;

        var problemDetails = context.ProblemDetails;
        problemDetails.Status = response.StatusCode;
        problemDetails.Detail = exception.Message;

        // keep exception details out of responses unless allowed; the developer exception page may already add them
        if (IncludeExceptionDetails(context.HttpContext))
            problemDetails.Extensions.TryAdd("exception", exception.ToString());
    }

    /// <summary>
    /// Resolves the status code and validation errors for an exception, shared by both conversions.
    /// </summary>
    /// <param name="exception">The exception to resolve.</param>
    /// <returns>
    /// The status code, or <see langword="null"/> when the exception does not set one, and the validation errors,
    /// or <see langword="null"/> when it has none.
    /// </returns>
    private static (int? StatusCode, IDictionary<string, string[]>? Errors) Resolve(Exception exception)
    {
        var workingException = Flatten(exception);

        if (workingException is ValidationException validationException)
            return (StatusCodes.Status400BadRequest, GetValidationErrors(validationException));

        return (GetHttpStatusCode(workingException), GetErrors(workingException));
    }

    private static Dictionary<string, string[]> GetValidationErrors(ValidationException exception)
    {
        var errors = new Dictionary<string, string[]>(StringComparer.Ordinal);

        var errorMessage = exception.ValidationResult.ErrorMessage;
        if (errorMessage is null)
            return errors;

        foreach (var memberName in exception.ValidationResult.MemberNames)
            errors[memberName] = [errorMessage];

        return errors;
    }

    private static int? GetHttpStatusCode(Exception exception)
    {
        var statusCode = exception.Data[StatusCodeDataKey] switch
        {
            int value => value,
            HttpStatusCode value => (int)value,
            _ => 0,
        };

        // ignore values that are not valid HTTP status codes
        return statusCode is >= 100 and <= 599 ? statusCode : null;
    }

    private static IDictionary<string, string[]>? GetErrors(Exception exception)
        => exception.Data[ErrorsDataKey] as IDictionary<string, string[]>;

    private static string? GetTitle(int statusCode)
    {
        var reasonPhrase = ReasonPhrases.GetReasonPhrase(statusCode);
        return string.IsNullOrEmpty(reasonPhrase) ? null : reasonPhrase;
    }

    private static bool IncludeExceptionDetails(HttpContext? httpContext)
    {
        // without the request services neither the options nor the environment are known, so leave the details out
        var services = httpContext?.RequestServices;
        if (services is null)
            return false;

        var mode = services.GetService<IOptions<ProblemDetailsExceptionOptions>>()?.Value.IncludeExceptionDetails
            ?? ExceptionDetailsMode.Development;

        return mode switch
        {
            ExceptionDetailsMode.Always => true,
            ExceptionDetailsMode.Never => false,
            _ => services.GetService<IHostEnvironment>()?.IsDevelopment() == true,
        };
    }

    private static Exception Flatten(Exception exception)
    {
        if (exception is not AggregateException aggregateException)
            return exception;

        // flatten aggregate exceptions with a single inner exception
        aggregateException = aggregateException.Flatten();

        return aggregateException.InnerExceptions.Count == 1
            ? aggregateException.InnerExceptions[0]
            : aggregateException;
    }
}
