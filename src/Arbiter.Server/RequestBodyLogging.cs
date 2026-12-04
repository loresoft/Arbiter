namespace Arbiter.Server;

/// <summary>
/// Identifies when the request body is included in the request log.
/// </summary>
public enum RequestBodyLogging
{
    /// <summary>
    /// The request body is never included.
    /// </summary>
    Never,

    /// <summary>
    /// The request body is included for every request.
    /// </summary>
    Always,

    /// <summary>
    /// The request body is included only for a failed request: a response status code of 400 or greater, or an
    /// unhandled exception that escapes the pipeline. The body of a successful request is buffered but never read.
    /// </summary>
    OnError,
}
