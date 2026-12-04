using System.Net;

namespace Arbiter.CommandQuery;

/// <summary>
/// Represents an exception that occurs within the domain layer of the application.
/// </summary>
/// <remarks>
/// <para>
/// This exception is typically used to represent errors that occur in the domain logic of the application.
/// It includes an HTTP status code and optional error details.
/// </para>
/// <para>
/// The status code and errors are stored in <see cref="Exception.Data"/> under the <see cref="StatusCodeDataKey"/>
/// and <see cref="ErrorsDataKey"/> keys. Problem details converters, such as <c>ProblemDetailsExtensions</c> in
/// Arbiter.Server, read these keys from any exception, so they do not need a reference to this type.
/// </para>
/// </remarks>
public class DomainException : Exception
{
    /// <summary>
    /// The <see cref="Exception.Data"/> key that holds the status code of the exception.
    /// </summary>
    /// <remarks>
    /// Problem details converters read an <see cref="int"/> or <see cref="HttpStatusCode"/> value stored under this key
    /// on any exception and use it as the response status code when it is a valid HTTP status code (100-599). The key
    /// is prefixed so the value another library stores under a common name, such as <c>StatusCode</c>, is not
    /// returned to the client.
    /// </remarks>
    public const string StatusCodeDataKey = "Arbiter.StatusCode";

    /// <summary>
    /// The <see cref="Exception.Data"/> key that holds the errors of the exception.
    /// </summary>
    /// <remarks>
    /// Problem details converters read an <see cref="IDictionary{TKey, TValue}"/> of <see cref="string"/> to
    /// <see cref="string"/> array value stored under this key on any exception and return it as the validation errors.
    /// </remarks>
    public const string ErrorsDataKey = "Arbiter.Errors";

    /// <summary>
    /// Initializes a new instance of the <see cref="DomainException"/> class with a default message and status code 500 (Internal Server Error).
    /// </summary>
    public DomainException()
        : this(HttpStatusCode.InternalServerError, "Unknown server error")
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="DomainException"/> class with a specified message and status code 500 (Internal Server Error).
    /// </summary>
    /// <param name="message">The message that describes the error.</param>
    public DomainException(string? message)
        : this(HttpStatusCode.InternalServerError, message)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="DomainException"/> class with a specified message, inner exception, and status code 500 (Internal Server Error).
    /// </summary>
    /// <param name="message">The message that describes the error.</param>
    /// <param name="innerException">The exception that is the cause of the current exception.</param>
    public DomainException(string? message, Exception? innerException)
        : this(HttpStatusCode.InternalServerError, message, innerException)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="DomainException"/> class with a specified HTTP status code and message.
    /// </summary>
    /// <param name="statusCode">The HTTP status code for the error.</param>
    /// <param name="message">The message that describes the error.</param>
    public DomainException(HttpStatusCode statusCode, string? message)
        : this((int)statusCode, message)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="DomainException"/> class with a specified HTTP status code, message, and inner exception.
    /// </summary>
    /// <param name="statusCode">The HTTP status code for the error.</param>
    /// <param name="message">The message that describes the error.</param>
    /// <param name="innerException">The exception that is the cause of the current exception.</param>
    public DomainException(HttpStatusCode statusCode, string? message, Exception? innerException)
        : this((int)statusCode, message, innerException)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="DomainException"/> class with a specified status code and message.
    /// </summary>
    /// <param name="statusCode">The status code for the error.</param>
    /// <param name="message">The message that describes the error.</param>
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "MA0056:Do not call overridable members in constructor", Justification = "Exception.Data is the storage for the status code that problem details converters read")]
    public DomainException(int statusCode, string? message)
        : base(message)
    {
        Data[StatusCodeDataKey] = statusCode;
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="DomainException"/> class with a specified status code, message, and inner exception.
    /// </summary>
    /// <param name="statusCode">The status code for the error.</param>
    /// <param name="message">The message that describes the error.</param>
    /// <param name="innerException">The exception that is the cause of the current exception.</param>
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "MA0056:Do not call overridable members in constructor", Justification = "Exception.Data is the storage for the status code that problem details converters read")]
    public DomainException(int statusCode, string? message, Exception? innerException)
        : base(message, innerException)
    {
        Data[StatusCodeDataKey] = statusCode;
    }

    /// <summary>
    /// Gets the status code associated with the exception.
    /// </summary>
    /// <value>
    /// The HTTP or custom status code representing the error, stored in <see cref="Exception.Data"/> under
    /// <see cref="StatusCodeDataKey"/>; 500 (Internal Server Error) when the key holds no status code.
    /// </value>
    public int StatusCode => Data[StatusCodeDataKey] switch
    {
        int statusCode => statusCode,
        HttpStatusCode statusCode => (int)statusCode,
        _ => (int)HttpStatusCode.InternalServerError,
    };

    /// <summary>
    /// Gets or sets the errors associated with the domain exception.
    /// </summary>
    /// <value>
    /// A dictionary where the key is the property name, and the value is an array of error messages, stored in
    /// <see cref="Exception.Data"/> under <see cref="ErrorsDataKey"/>. Setting <see langword="null"/> removes the key.
    /// </value>
    public IDictionary<string, string[]>? Errors
    {
        get => Data[ErrorsDataKey] as IDictionary<string, string[]>;
        set
        {
            if (value is null)
                Data.Remove(ErrorsDataKey);
            else
                Data[ErrorsDataKey] = value;
        }
    }
}
