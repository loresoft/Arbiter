using Arbiter.CommandQuery;

using Microsoft.AspNetCore.ResponseCompression;
using Microsoft.Extensions.Options;

namespace Arbiter.Dispatcher.Server;

/// <summary>
/// Adds the MessagePack content type to <see cref="ResponseCompressionOptions.MimeTypes"/>, so the response compression
/// middleware compresses dispatcher responses.
/// </summary>
/// <remarks>
/// Runs after the application's own configuration. An empty <see cref="ResponseCompressionOptions.MimeTypes"/> means the
/// middleware uses <see cref="ResponseCompressionDefaults.MimeTypes"/>, those defaults are kept. The options have no effect
/// unless the application registers and uses the response compression middleware. To opt out, add the MessagePack content
/// type to <see cref="ResponseCompressionOptions.ExcludedMimeTypes"/>, which takes precedence.
/// </remarks>
internal sealed class DispatcherResponseCompressionSetup : IPostConfigureOptions<ResponseCompressionOptions>
{
    public void PostConfigure(string? name, ResponseCompressionOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        var mimeTypes = options.MimeTypes?.Any() == true
            ? options.MimeTypes
            : ResponseCompressionDefaults.MimeTypes;

        if (mimeTypes.Contains(MessagePackDefaults.MessagePackContentType, StringComparer.OrdinalIgnoreCase))
            return;

        options.MimeTypes = [.. mimeTypes, MessagePackDefaults.MessagePackContentType];
    }
}
