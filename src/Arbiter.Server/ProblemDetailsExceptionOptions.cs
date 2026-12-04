namespace Arbiter.Server;

/// <summary>
/// Options used by <see cref="ProblemDetailsExtensions"/> to convert exceptions to problem details.
/// </summary>
/// <example>
/// The following example includes exception details in every environment:
/// <code>
/// builder.Services.AddProblemDetails(ProblemDetailsExtensions.Configure);
/// builder.Services.Configure&lt;ProblemDetailsExceptionOptions&gt;(options =>
///     options.IncludeExceptionDetails = ExceptionDetailsMode.Always);
/// </code>
/// </example>
public class ProblemDetailsExceptionOptions
{
    /// <summary>
    /// Gets or sets when the exception details are included in the <c>exception</c> extension of the problem details.
    /// </summary>
    /// <value>
    /// When to include the exception details. The default is <see cref="ExceptionDetailsMode.Development"/>, which
    /// includes them only when the host environment is Development.
    /// </value>
    /// <remarks>
    /// The exception details are the result of <see cref="Exception.ToString"/>, including the stack trace and inner
    /// exceptions. The setting applies to both <see cref="ProblemDetailsExtensions.CustomizeProblemDetails"/> and
    /// <see cref="ProblemDetailsExtensions.ToProblemDetails(Exception, Microsoft.AspNetCore.Http.HttpContext?)"/>; the latter never includes the
    /// details when it is called without an <see cref="Microsoft.AspNetCore.Http.HttpContext"/>.
    /// </remarks>
    public ExceptionDetailsMode IncludeExceptionDetails { get; set; } = ExceptionDetailsMode.Development;
}
