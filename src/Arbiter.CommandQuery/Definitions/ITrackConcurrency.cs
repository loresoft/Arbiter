namespace Arbiter.CommandQuery.Definitions;

/// <summary>
/// An <see langword="interface"/> indicating the implemented type supports tracking concurrency
/// </summary>
/// <remarks>
/// When an update model implements this interface, update handlers that support optimistic concurrency compare
/// <see cref="RowVersion"/> with the stored row and reject the update when the row changed after the caller loaded it.
/// A <see cref="RowVersion"/> of <c>0</c> means the caller did not supply one, and the check is skipped.
/// </remarks>
public interface ITrackConcurrency
{
    /// <summary>
    /// Gets or sets the row version concurrency value.
    /// </summary>
    /// <value>
    /// The row version concurrency value.
    /// </value>
    long RowVersion { get; set; }
}
