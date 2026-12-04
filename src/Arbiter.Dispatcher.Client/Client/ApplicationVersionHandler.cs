namespace Arbiter.Dispatcher.Client;

/// <summary>
/// A message handler that exchanges application versions with the server, so the client can detect a new deployment.
/// </summary>
/// <remarks>
/// <para>
/// The handler adds <see cref="ApplicationVersionMonitor.ClientVersion"/> to each request in the
/// <see cref="DispatcherConstants.ClientVersionHeader"/> header, and reports the
/// <see cref="DispatcherConstants.ServerVersionHeader"/> header of each response to the <see cref="ApplicationVersionMonitor"/>.
/// The response header is read before the response is checked or deserialized, so a mismatch is detected even when the
/// request fails because the client and server versions differ.
/// </para>
/// <para>
/// The handler is opt in. Add it to the dispatcher <see cref="HttpClient"/>, or to other clients, by chaining
/// <c>AddApplicationVersionHandler</c> on the <see cref="Microsoft.Extensions.DependencyInjection.IHttpClientBuilder"/>
/// that <c>AddMessagePackDispatcher</c> and <c>AddJsonDispatcher</c> return.
/// </para>
/// <para>
/// When the client and server are on different origins, the server must list
/// <see cref="DispatcherConstants.ServerVersionHeader"/> in <c>Access-Control-Expose-Headers</c> for the browser to let the
/// client read it, and allow <see cref="DispatcherConstants.ClientVersionHeader"/> in <c>Access-Control-Allow-Headers</c>.
/// </para>
/// </remarks>
public class ApplicationVersionHandler : DelegatingHandler
{
    private readonly ApplicationVersionMonitor _monitor;

    /// <summary>
    /// Initializes a new instance of the <see cref="ApplicationVersionHandler"/> class.
    /// </summary>
    /// <param name="monitor">The monitor that tracks the client and server versions.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="monitor"/> is <see langword="null"/>.</exception>
    public ApplicationVersionHandler(ApplicationVersionMonitor monitor)
    {
        ArgumentNullException.ThrowIfNull(monitor);

        _monitor = monitor;
    }

    /// <inheritdoc />
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        AddClientVersion(request);

        var response = await base.SendAsync(request, cancellationToken).ConfigureAwait(false);

        ReportServerVersion(response);

        return response;
    }

    /// <inheritdoc />
    protected override HttpResponseMessage Send(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        AddClientVersion(request);

        var response = base.Send(request, cancellationToken);

        ReportServerVersion(response);

        return response;
    }

    private void AddClientVersion(HttpRequestMessage request)
    {
        // a version that is not a valid header value would fail the request, so it is not sent
        var clientVersion = _monitor.ClientVersion;

        if (!DispatcherConstants.IsValidVersion(clientVersion))
            return;

        if (!request.Headers.Contains(DispatcherConstants.ClientVersionHeader))
            request.Headers.TryAddWithoutValidation(DispatcherConstants.ClientVersionHeader, clientVersion);
    }

    private void ReportServerVersion(HttpResponseMessage response)
    {
        if (!response.Headers.TryGetValues(DispatcherConstants.ServerVersionHeader, out var values))
            return;

        var serverVersion = values.FirstOrDefault();
        _monitor.ReportServerVersion(serverVersion);
    }
}
