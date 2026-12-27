// Ignore Spelling: Twilio

using Arbiter.Communication.Email;
using Arbiter.Communication.Sms;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Arbiter.Communication.Twilio;

/// <summary>
/// Provides extension methods for registering SendGrid email and Twilio SMS delivery services with dependency injection.
/// </summary>
public static class DependencyInjectionExtensions
{
    /// <summary>
    /// Registers SendGrid email delivery and related services in the dependency injection container.
    /// </summary>
    /// <param name="services">The <see cref="IServiceCollection"/> to add the services to.</param>
    /// <param name="configureOptions">
    /// An optional delegate to configure <see cref="EmailConfiguration"/> options, such as sender information and API key.
    /// </param>
    /// <returns>The <see cref="IServiceCollection"/> for chaining.</returns>
    /// <remarks>
    /// The SendGrid API key is <see cref="EmailConfiguration.ServiceKey"/>, or <see cref="EmailConfiguration.Password"/> when not set.
    /// The <see cref="ISendGridClient"/> uses the named <see cref="HttpClient"/> <see cref="SendGridClient.HttpClientName"/>,
    /// which can be customized with <c>services.AddHttpClient("SendGrid")</c>.
    /// </remarks>
    public static IServiceCollection AddSendGridEmailDeliver(
        this IServiceCollection services,
        Action<EmailConfiguration>? configureOptions = null)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddEmailServices(configureOptions);
        services.TryAddSingleton<IEmailDeliveryService, SendGridEmailDeliveryService>();

        services.AddHttpClient(SendGridClient.HttpClientName, ConfigureSendGridClient);
        services.TryAddTransient<ISendGridClient>(sp => CreateSendGridClient(sp, SendGridClient.HttpClientName, Options.DefaultName));

        return services;
    }

    /// <summary>
    /// Registers SendGrid email delivery and related services in the dependency injection container using a direct API key.
    /// </summary>
    /// <param name="services">The <see cref="IServiceCollection"/> to add the services to.</param>
    /// <param name="serviceKey">The SendGrid API key to use for authentication.</param>
    /// <returns>The <see cref="IServiceCollection"/> for chaining.</returns>
    public static IServiceCollection AddSendGridEmailDeliver(
        this IServiceCollection services,
        string serviceKey)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentException.ThrowIfNullOrEmpty(serviceKey);

        return services.AddSendGridEmailDeliver(options => options.ServiceKey = serviceKey);
    }

    /// <summary>
    /// Registers a keyed SendGrid email delivery service, keyed <see cref="ISendGridClient"/> and keyed
    /// <see cref="IEmailTemplateService"/> in the dependency injection container.
    /// Each <paramref name="serviceKey"/> sends with its own SendGrid API key and sender.
    /// </summary>
    /// <param name="services">The <see cref="IServiceCollection"/> to add the services to.</param>
    /// <param name="serviceKey">
    /// The key of the email services, not the SendGrid API key. The <see cref="EmailConfiguration"/> is a named option
    /// with this name, bound from the <c>Email:{serviceKey}</c> configuration section.
    /// </param>
    /// <param name="configureOptions">
    /// An optional delegate to configure the <see cref="EmailConfiguration"/> options for this <paramref name="serviceKey"/>,
    /// such as sender information and API key.
    /// </param>
    /// <returns>The <see cref="IServiceCollection"/> for chaining.</returns>
    /// <remarks>
    /// The SendGrid API key is <see cref="EmailConfiguration.ServiceKey"/>, or <see cref="EmailConfiguration.Password"/> when not set.
    /// The <see cref="ISendGridClient"/> uses the named <see cref="HttpClient"/> <c>SendGrid:{serviceKey}</c>, which can be
    /// customized with <c>services.AddHttpClient("SendGrid:{serviceKey}")</c>.
    /// </remarks>
    /// <example>
    /// <code>
    /// services.AddKeyedSendGridEmailDeliver("Sales");
    /// services.AddKeyedSendGridEmailDeliver("Support");
    ///
    /// public class InvoiceService([FromKeyedServices("Sales")] IEmailTemplateService emailService) { }
    /// </code>
    /// </example>
    /// <exception cref="ArgumentNullException">Thrown if <paramref name="services"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">Thrown if <paramref name="serviceKey"/> is <see langword="null"/> or empty.</exception>
    public static IServiceCollection AddKeyedSendGridEmailDeliver(
        this IServiceCollection services,
        string serviceKey,
        Action<EmailConfiguration>? configureOptions = null)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentException.ThrowIfNullOrEmpty(serviceKey);

        var httpClientName = $"{SendGridClient.HttpClientName}:{serviceKey}";
        services.AddHttpClient(httpClientName, ConfigureSendGridClient);

        // transient so the HttpClient is created by the factory for each resolve
        services.TryAddKeyedTransient<ISendGridClient>(serviceKey, (sp, _) => CreateSendGridClient(sp, httpClientName, serviceKey));

        return services.AddKeyedEmailDelivery(
            serviceKey: serviceKey,
            factory: (sp, options, optionsName) => new SendGridEmailDeliveryService(
                logger: sp.GetRequiredService<ILogger<SendGridEmailDeliveryService>>(),
                sendGridClient: sp.GetRequiredKeyedService<ISendGridClient>(serviceKey),
                options: options,
                optionsName: optionsName
            ),
            configureOptions: configureOptions);
    }

    /// <summary>
    /// Registers Twilio SMS delivery and related services in the dependency injection container.
    /// </summary>
    /// <param name="services">The <see cref="IServiceCollection"/> to add the services to.</param>
    /// <param name="configureOptions">
    /// An optional delegate to configure <see cref="SmsConfiguration"/> options, such as sender number and credentials.
    /// </param>
    /// <returns>The <see cref="IServiceCollection"/> for chaining.</returns>
    /// <remarks>
    /// The Twilio credentials are <see cref="SmsConfiguration.UserName"/> and <see cref="SmsConfiguration.Password"/>, with
    /// <see cref="SmsConfiguration.ServiceKey"/> as the Account SID when authenticating with an API key.
    /// The <see cref="ITwilioClient"/> uses the named <see cref="HttpClient"/> <see cref="TwilioClient.HttpClientName"/>,
    /// which can be customized with <c>services.AddHttpClient("Twilio")</c>.
    /// </remarks>
    public static IServiceCollection AddTwilioSmsDeliver(
        this IServiceCollection services,
        Action<SmsConfiguration>? configureOptions = null)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddSmsServices(configureOptions);
        services.TryAddSingleton<ISmsDeliveryService, TwilioSmsDeliveryService>();

        services.AddHttpClient(TwilioClient.HttpClientName, ConfigureTwilioHttpClient);
        services.TryAddTransient<ITwilioClient>(sp => CreateTwilioClient(sp, TwilioClient.HttpClientName, Options.DefaultName));

        return services;
    }

    /// <summary>
    /// Registers a keyed Twilio SMS delivery service, keyed <see cref="ITwilioClient"/> and keyed <see cref="ISmsTemplateService"/>
    /// in the dependency injection container.
    /// Each <paramref name="serviceKey"/> sends with its own Twilio account and sender number.
    /// </summary>
    /// <param name="services">The <see cref="IServiceCollection"/> to add the services to.</param>
    /// <param name="serviceKey">
    /// The key of the SMS services. The <see cref="SmsConfiguration"/> is a named option with this name,
    /// bound from the <c>Sms:{serviceKey}</c> configuration section.
    /// </param>
    /// <param name="configureOptions">
    /// An optional delegate to configure the <see cref="SmsConfiguration"/> options for this <paramref name="serviceKey"/>,
    /// such as sender number and credentials.
    /// </param>
    /// <returns>The <see cref="IServiceCollection"/> for chaining.</returns>
    /// <remarks>
    /// The <see cref="ITwilioClient"/> uses the named <see cref="HttpClient"/> <c>Twilio:{serviceKey}</c>, which can be
    /// customized with <c>services.AddHttpClient("Twilio:{serviceKey}")</c>.
    /// </remarks>
    /// <example>
    /// <code>
    /// services.AddKeyedTwilioSmsDeliver("US");
    /// services.AddKeyedTwilioSmsDeliver("MX");
    ///
    /// public class ReceiptService([FromKeyedServices("MX")] ISmsTemplateService smsService) { }
    /// </code>
    /// </example>
    /// <exception cref="ArgumentNullException">Thrown if <paramref name="services"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">Thrown if <paramref name="serviceKey"/> is <see langword="null"/> or empty.</exception>
    public static IServiceCollection AddKeyedTwilioSmsDeliver(
        this IServiceCollection services,
        string serviceKey,
        Action<SmsConfiguration>? configureOptions = null)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentException.ThrowIfNullOrEmpty(serviceKey);

        var httpClientName = $"{TwilioClient.HttpClientName}:{serviceKey}";
        services.AddHttpClient(httpClientName, ConfigureTwilioHttpClient);

        // transient so the HttpClient is created by the factory for each resolve
        services.TryAddKeyedTransient<ITwilioClient>(serviceKey, (sp, _) => CreateTwilioClient(sp, httpClientName, serviceKey));

        return services.AddKeyedSmsDeliver(
            serviceKey: serviceKey,
            factory: (sp, options, optionsName) => new TwilioSmsDeliveryService(
                logger: sp.GetRequiredService<ILogger<TwilioSmsDeliveryService>>(),
                twilioClient: sp.GetRequiredKeyedService<ITwilioClient>(serviceKey),
                options: options,
                optionsName: optionsName
            ),
            configureOptions: configureOptions);
    }

    /// <summary>
    /// Registers Twilio SMS delivery and related services in the dependency injection container using direct credentials.
    /// </summary>
    /// <param name="services">The <see cref="IServiceCollection"/> to add the services to.</param>
    /// <param name="accountSID">The Twilio Account SID used for authentication.</param>
    /// <param name="authenticationToken">The Twilio Auth Token used for authentication.</param>
    /// <returns>The <see cref="IServiceCollection"/> for chaining.</returns>
    public static IServiceCollection AddTwilioSmsDeliver(
        this IServiceCollection services,
        string accountSID,
        string authenticationToken)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentException.ThrowIfNullOrEmpty(accountSID);
        ArgumentException.ThrowIfNullOrEmpty(authenticationToken);

        return services.AddTwilioSmsDeliver(options =>
        {
            options.UserName = accountSID;
            options.Password = authenticationToken;
        });
    }

    private static void ConfigureSendGridClient(HttpClient httpClient)
        => httpClient.BaseAddress ??= SendGridClient.DefaultBaseAddress;

    private static void ConfigureTwilioHttpClient(HttpClient httpClient)
        => httpClient.BaseAddress ??= TwilioClient.DefaultBaseAddress;

    private static TwilioClient CreateTwilioClient(IServiceProvider serviceProvider, string httpClientName, string optionsName)
    {
        var configuration = serviceProvider
            .GetRequiredService<IOptionsMonitor<SmsConfiguration>>()
            .Get(optionsName);

        var httpClient = serviceProvider
            .GetRequiredService<IHttpClientFactory>()
            .CreateClient(httpClientName);

        return TwilioSmsDeliveryService.CreateClient(httpClient, configuration, optionsName);
    }

    private static SendGridClient CreateSendGridClient(IServiceProvider serviceProvider, string httpClientName, string optionsName)
    {
        var configuration = serviceProvider
            .GetRequiredService<IOptionsMonitor<EmailConfiguration>>()
            .Get(optionsName);

        var apiKey = string.IsNullOrWhiteSpace(configuration.ServiceKey)
            ? configuration.Password
            : configuration.ServiceKey;

        if (string.IsNullOrWhiteSpace(apiKey))
        {
            var name = string.IsNullOrEmpty(optionsName) ? "default" : $"'{optionsName}'";
            throw new InvalidOperationException($"SendGrid API key is not configured for {name} email services. Set EmailConfiguration ServiceKey.");
        }

        var httpClient = serviceProvider
            .GetRequiredService<IHttpClientFactory>()
            .CreateClient(httpClientName);

        return new SendGridClient(httpClient, apiKey);
    }
}
