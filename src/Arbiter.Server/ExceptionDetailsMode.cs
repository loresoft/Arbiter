namespace Arbiter.Server;

/// <summary>
/// Identifies when exception details, such as the stack trace, are included in problem details.
/// </summary>
public enum ExceptionDetailsMode
{
    /// <summary>
    /// Exception details are included only when the host environment is Development.
    /// </summary>
    Development,

    /// <summary>
    /// Exception details are always included.
    /// </summary>
    /// <remarks>
    /// Exception details can expose implementation details, such as file paths, SQL and type names, to any client.
    /// </remarks>
    Always,

    /// <summary>
    /// Exception details are never included.
    /// </summary>
    Never,
}
