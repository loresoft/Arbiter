using System.Reflection;

using Arbiter.Communication.Email;
using Arbiter.Communication.Sms;
using Arbiter.Communication.Template;

using Fluid;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Arbiter.Communication;

/// <summary>
/// Provides extension methods for registering communication, email, and SMS services with the dependency injection container.
/// </summary>
public static class DependencyInjectionExtensions
{
    /// <summary>
    /// Registers template services, including <see cref="FluidParser"/> and <see cref="ITemplateService"/>, as singletons.
    /// </summary>
    /// <param name="services">The <see cref="IServiceCollection"/> to add the services to.</param>
    /// <returns>The <see cref="IServiceCollection"/> for chaining.</returns>
    /// <exception cref="ArgumentNullException">Thrown if <paramref name="services"/> is <see langword="null"/>.</exception>
    public static IServiceCollection AddTemplateServices(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.TryAddSingleton<FluidParser>();

        // template options are immutable and should be reused across templates
        services.TryAddSingleton(_ => new TemplateOptionsBuilder()
            .WithCultureInfo(System.Globalization.CultureInfo.CurrentUICulture)
            .Build());

        services.TryAddSingleton<ITemplateService, TemplateService>();

        return services;
    }

    /// <summary>
    /// Registers a custom template resolver implementation as a singleton.
    /// </summary>
    /// <typeparam name="TService">The type of the template resolver to register. Must implement <see cref="ITemplateResolver"/>.</typeparam>
    /// <param name="services">The <see cref="IServiceCollection"/> to add the services to.</param>
    /// <returns>The <see cref="IServiceCollection"/> for chaining.</returns>
    public static IServiceCollection AddTemplateResolver<TService>(this IServiceCollection services)
        where TService : class, ITemplateResolver
        => services.AddSingleton<ITemplateResolver, TService>();

    /// <summary>
    /// Registers a template resource resolver for the assembly of the specified type, using the provided resource name format and priority.
    /// </summary>
    /// <typeparam name="T">A type from the assembly containing the embedded resources.</typeparam>
    /// <param name="services">The <see cref="IServiceCollection"/> to add the services to.</param>
    /// <param name="resourceNameFormat">The format string for resource names, e.g., <c>"Namespace.Templates.{0}.yaml"</c>.</param>
    /// <param name="priority">The resolver priority. Lower values are processed first. Defaults to 9999.</param>
    /// <returns>The <see cref="IServiceCollection"/> for chaining.</returns>
    public static IServiceCollection AddTemplateResourceResolver<T>(
        this IServiceCollection services,
        string resourceNameFormat,
        int priority = 9999)
        => services.AddTemplateResourceResolver(typeof(T).Assembly, resourceNameFormat, priority);

    /// <summary>
    /// Registers a template resource resolver for the specified assembly, using the provided resource name format and priority.
    /// </summary>
    /// <param name="services">The <see cref="IServiceCollection"/> to add the services to.</param>
    /// <param name="assembly">The assembly containing the embedded resource templates.</param>
    /// <param name="resourceNameFormat">The format string for resource names, e.g., <c>"Namespace.Templates.{0}.yaml"</c>.</param>
    /// <param name="priority">The resolver priority. Lower values are processed first. Defaults to 9999.</param>
    /// <returns>The <see cref="IServiceCollection"/> for chaining.</returns>
    public static IServiceCollection AddTemplateResourceResolver(
        this IServiceCollection services,
        Assembly assembly,
        string resourceNameFormat,
        int priority = 9999)
        => services.AddSingleton<ITemplateResolver>(_ => new TemplateResourceResolver(assembly, resourceNameFormat, priority));


    /// <summary>
    /// Registers core email services, including template and email template services, with the dependency injection container.
    /// </summary>
    /// <param name="services">The <see cref="IServiceCollection"/> to add the services to.</param>
    /// <param name="configureOptions">
    /// An optional delegate to configure <see cref="EmailConfiguration"/> options, such as sender information, SMTP server, and template resources.
    /// </param>
    /// <returns>The <see cref="IServiceCollection"/> for chaining.</returns>
    /// <remarks>
    /// Registers <see cref="FluidParser"/>, <see cref="ITemplateService"/>, and <see cref="IEmailTemplateService"/> as singletons.
    /// </remarks>
    /// <exception cref="ArgumentNullException">Thrown if <paramref name="services"/> is <see langword="null"/>.</exception>
    public static IServiceCollection AddEmailServices(
        this IServiceCollection services,
        Action<EmailConfiguration>? configureOptions = null)
    {
        ArgumentNullException.ThrowIfNull(services);

        services
            .AddOptions<EmailConfiguration>()
            .BindConfiguration(EmailConfiguration.ConfigurationName);

        if (configureOptions != null)
            services.PostConfigure(configureOptions);

        services.AddTemplateServices();
        services.TryAddSingleton<IEmailTemplateService, EmailTemplateService>();

        return services;
    }


    /// <summary>
    /// Registers a custom email delivery service implementation with the dependency injection container.
    /// </summary>
    /// <typeparam name="TService">The type of the email delivery service to register. Must implement <see cref="IEmailDeliveryService"/>.</typeparam>
    /// <param name="services">The <see cref="IServiceCollection"/> to add the services to.</param>
    /// <param name="configureOptions">
    /// An optional delegate to configure <see cref="EmailConfiguration"/> options, such as sender information, SMTP server, and template resources.
    /// </param>
    /// <returns>The <see cref="IServiceCollection"/> for chaining.</returns>
    /// <remarks>
    /// Registers the specified <typeparamref name="TService"/> as a singleton implementation of <see cref="IEmailDeliveryService"/>.
    /// </remarks>
    /// <exception cref="ArgumentNullException">Thrown if <paramref name="services"/> is <see langword="null"/>.</exception>
    public static IServiceCollection AddEmailDelivery<TService>(
        this IServiceCollection services,
        Action<EmailConfiguration>? configureOptions = null)
        where TService : class, IEmailDeliveryService
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddEmailServices(configureOptions);

        // register the delivery service as itself and as the interface for resolution
        services.TryAddSingleton<TService>();
        services.TryAddSingleton<IEmailDeliveryService>(sp => sp.GetRequiredService<TService>());

        return services;
    }

    /// <summary>
    /// Registers a custom email delivery service implementation using a factory with the dependency injection container.
    /// </summary>
    /// <param name="services">The <see cref="IServiceCollection"/> to add the services to.</param>
    /// <param name="factory">A factory function to create the <see cref="IEmailDeliveryService"/> instance.</param>
    /// <param name="configureOptions">
    /// An optional delegate to configure <see cref="EmailConfiguration"/> options, such as sender information, SMTP server, and template resources.
    /// </param>
    /// <returns>The <see cref="IServiceCollection"/> for chaining.</returns>
    /// <exception cref="ArgumentNullException">Thrown if <paramref name="services"/> or <paramref name="factory"/> is <see langword="null"/>.</exception>
    public static IServiceCollection AddEmailDelivery(
        this IServiceCollection services,
        Func<IServiceProvider, IEmailDeliveryService> factory,
        Action<EmailConfiguration>? configureOptions = null)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(factory);

        services.AddEmailServices(configureOptions);
        services.TryAddSingleton(factory);

        return services;
    }

    /// <summary>
    /// Registers a keyed <see cref="IEmailTemplateService"/> that uses its own <see cref="EmailConfiguration"/> and the
    /// <see cref="IEmailDeliveryService"/> registered with the same <paramref name="serviceKey"/>.
    /// </summary>
    /// <param name="services">The <see cref="IServiceCollection"/> to add the services to.</param>
    /// <param name="serviceKey">
    /// The key of the email services. The <see cref="EmailConfiguration"/> is a named option with this name,
    /// bound from the <c>Email:{serviceKey}</c> configuration section.
    /// </param>
    /// <param name="configureOptions">
    /// An optional delegate to configure the <see cref="EmailConfiguration"/> options for this <paramref name="serviceKey"/>.
    /// </param>
    /// <returns>The <see cref="IServiceCollection"/> for chaining.</returns>
    /// <remarks>
    /// Use keyed email services to send from more than one account or sender.
    /// Resolve with <c>[FromKeyedServices("key")] IEmailTemplateService</c> or
    /// <see cref="ServiceProviderKeyedServiceExtensions.GetRequiredKeyedService{T}(IServiceProvider, object?)"/>.
    /// A keyed <see cref="IEmailDeliveryService"/> must also be registered, see
    /// <see cref="AddKeyedEmailDelivery(IServiceCollection, string, Func{IServiceProvider, IOptionsMonitor{EmailConfiguration}, string, IEmailDeliveryService}, Action{EmailConfiguration}?)"/>.
    /// </remarks>
    /// <exception cref="ArgumentNullException">Thrown if <paramref name="services"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">Thrown if <paramref name="serviceKey"/> is <see langword="null"/> or empty.</exception>
    public static IServiceCollection AddKeyedEmailServices(
        this IServiceCollection services,
        string serviceKey,
        Action<EmailConfiguration>? configureOptions = null)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentException.ThrowIfNullOrEmpty(serviceKey);

        services
            .AddOptions<EmailConfiguration>(serviceKey)
            .BindConfiguration($"{EmailConfiguration.ConfigurationName}:{serviceKey}");

        if (configureOptions != null)
            services.PostConfigure(serviceKey, configureOptions);

        services.AddTemplateServices();

        services
            .TryAddKeyedSingleton<IEmailTemplateService>(serviceKey, (sp, _) =>
                new EmailTemplateService(
                    logger: sp.GetRequiredService<ILogger<EmailTemplateService>>(),
                    options: sp.GetRequiredService<IOptionsMonitor<EmailConfiguration>>(),
                    templateService: sp.GetRequiredService<ITemplateService>(),
                    deliveryService: sp.GetRequiredKeyedService<IEmailDeliveryService>(serviceKey),
                    optionsName: serviceKey
                )
            );

        return services;
    }

    /// <summary>
    /// Registers a keyed email delivery service created by a factory, along with a keyed <see cref="IEmailTemplateService"/>
    /// that uses it.
    /// </summary>
    /// <param name="services">The <see cref="IServiceCollection"/> to add the services to.</param>
    /// <param name="serviceKey">
    /// The key of the email services. The <see cref="EmailConfiguration"/> is a named option with this name,
    /// bound from the <c>Email:{serviceKey}</c> configuration section.
    /// </param>
    /// <param name="factory">
    /// A factory function to create the <see cref="IEmailDeliveryService"/> instance. It receives the service provider,
    /// the <see cref="EmailConfiguration"/> options monitor and the options name, which is <paramref name="serviceKey"/>.
    /// Read the options with <see cref="IOptionsMonitor{TOptions}.Get(string)"/> on each send so a configuration reload is applied.
    /// </param>
    /// <param name="configureOptions">
    /// An optional delegate to configure the <see cref="EmailConfiguration"/> options for this <paramref name="serviceKey"/>.
    /// </param>
    /// <returns>The <see cref="IServiceCollection"/> for chaining.</returns>
    /// <example>
    /// <code>
    /// services.AddKeyedEmailDelivery("Sales", (sp, options, optionsName) => new SmtpEmailDeliveryService(
    ///     sp.GetRequiredService&lt;ILogger&lt;SmtpEmailDeliveryService&gt;&gt;(),
    ///     options,
    ///     optionsName));
    /// </code>
    /// </example>
    /// <exception cref="ArgumentNullException">Thrown if <paramref name="services"/> or <paramref name="factory"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">Thrown if <paramref name="serviceKey"/> is <see langword="null"/> or empty.</exception>
    public static IServiceCollection AddKeyedEmailDelivery(
        this IServiceCollection services,
        string serviceKey,
        Func<IServiceProvider, IOptionsMonitor<EmailConfiguration>, string, IEmailDeliveryService> factory,
        Action<EmailConfiguration>? configureOptions = null)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentException.ThrowIfNullOrEmpty(serviceKey);
        ArgumentNullException.ThrowIfNull(factory);

        services.AddKeyedEmailServices(serviceKey, configureOptions);

        services.TryAddKeyedSingleton(serviceKey, (sp, _) =>
            factory(sp, sp.GetRequiredService<IOptionsMonitor<EmailConfiguration>>(), serviceKey));

        return services;
    }


    /// <summary>
    /// Registers the default SMTP email delivery service with the dependency injection container.
    /// </summary>
    /// <param name="services">The <see cref="IServiceCollection"/> to add the services to.</param>
    /// <param name="configureOptions">
    /// An optional delegate to configure <see cref="EmailConfiguration"/> options, such as sender information, SMTP server, and template resources.
    /// </param>
    /// <returns>The <see cref="IServiceCollection"/> for chaining.</returns>
    /// <remarks>
    /// Registers <see cref="SmtpEmailDeliveryService"/> as a singleton implementation of <see cref="IEmailDeliveryService"/>.
    /// </remarks>
    /// <exception cref="ArgumentNullException">Thrown if <paramref name="services"/> is <see langword="null"/>.</exception>
    public static IServiceCollection AddSmtpEmailDeliver(
        this IServiceCollection services,
        Action<EmailConfiguration>? configureOptions = null)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddEmailServices(configureOptions);
        services.TryAddSingleton<IEmailDeliveryService, SmtpEmailDeliveryService>();

        return services;
    }

    /// <summary>
    /// Registers a keyed SMTP email delivery service and keyed <see cref="IEmailTemplateService"/> in the dependency injection container.
    /// Each <paramref name="serviceKey"/> sends with its own SMTP configuration and sender.
    /// </summary>
    /// <param name="services">The <see cref="IServiceCollection"/> to add the services to.</param>
    /// <param name="serviceKey">
    /// The key of the email services. The <see cref="EmailConfiguration"/> is a named option with this name,
    /// bound from the <c>Email:{serviceKey}</c> configuration section.
    /// </param>
    /// <param name="configureOptions">
    /// An optional delegate to configure the <see cref="EmailConfiguration"/> options for this <paramref name="serviceKey"/>,
    /// such as sender information and SMTP server credentials.
    /// </param>
    /// <returns>The <see cref="IServiceCollection"/> for chaining.</returns>
    /// <example>
    /// <code>
    /// services.AddKeyedSmtpEmailDeliver("Sales");
    /// services.AddKeyedSmtpEmailDeliver("Support");
    ///
    /// public class InvoiceService([FromKeyedServices("Sales")] IEmailTemplateService emailService) { }
    /// </code>
    /// </example>
    /// <exception cref="ArgumentNullException">Thrown if <paramref name="services"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">Thrown if <paramref name="serviceKey"/> is <see langword="null"/> or empty.</exception>
    public static IServiceCollection AddKeyedSmtpEmailDeliver(
        this IServiceCollection services,
        string serviceKey,
        Action<EmailConfiguration>? configureOptions = null)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentException.ThrowIfNullOrEmpty(serviceKey);

        return services.AddKeyedEmailDelivery(
            serviceKey: serviceKey,
            factory: (sp, options, optionsName) => new SmtpEmailDeliveryService(
                logger: sp.GetRequiredService<ILogger<SmtpEmailDeliveryService>>(),
                emailOptions: options,
                optionsName: optionsName
            ),
            configureOptions: configureOptions);
    }


    /// <summary>
    /// Registers core SMS services, including template services, with the dependency injection container.
    /// </summary>
    /// <param name="services">The <see cref="IServiceCollection"/> to add the services to.</param>
    /// <param name="configureOptions">
    /// An optional delegate to configure <see cref="SmsConfiguration"/> options, such as sender information and template resources.
    /// </param>
    /// <returns>The <see cref="IServiceCollection"/> for chaining.</returns>
    /// <exception cref="ArgumentNullException">Thrown if <paramref name="services"/> is <see langword="null"/>.</exception>
    public static IServiceCollection AddSmsServices(
        this IServiceCollection services,
        Action<SmsConfiguration>? configureOptions = null)
    {
        ArgumentNullException.ThrowIfNull(services);

        services
            .AddOptions<SmsConfiguration>()
            .BindConfiguration(SmsConfiguration.ConfigurationName);

        if (configureOptions != null)
            services.PostConfigure(configureOptions);

        services.AddTemplateServices();
        services.TryAddSingleton<ISmsTemplateService, SmsTemplateService>();

        return services;
    }


    /// <summary>
    /// Registers a custom SMS delivery service implementation with the dependency injection container.
    /// </summary>
    /// <typeparam name="TService">The type of the SMS delivery service to register. Must implement <see cref="ISmsDeliveryService"/>.</typeparam>
    /// <param name="services">The <see cref="IServiceCollection"/> to add the services to.</param>
    /// <param name="configureOptions">
    /// An optional delegate to configure <see cref="SmsConfiguration"/> options, such as sender information and template resources.
    /// </param>
    /// <returns>The <see cref="IServiceCollection"/> for chaining.</returns>
    /// <remarks>
    /// Registers the specified <typeparamref name="TService"/> as a singleton implementation of <see cref="ISmsDeliveryService"/>.
    /// </remarks>
    /// <exception cref="ArgumentNullException">Thrown if <paramref name="services"/> is <see langword="null"/>.</exception>
    public static IServiceCollection AddSmsDelivery<TService>(
        this IServiceCollection services,
        Action<SmsConfiguration>? configureOptions = null)
        where TService : class, ISmsDeliveryService
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddSmsServices(configureOptions);

        // register the delivery service as itself and as the interface for resolution
        services.TryAddSingleton<TService>();
        services.TryAddSingleton<ISmsDeliveryService>(sp => sp.GetRequiredService<TService>());

        return services;
    }

    /// <summary>
    /// Registers a custom SMS delivery service implementation using a factory with the dependency injection container.
    /// </summary>
    /// <param name="services">The <see cref="IServiceCollection"/> to add the services to.</param>
    /// <param name="factory">A factory function to create the <see cref="ISmsDeliveryService"/> instance.</param>
    /// <param name="configureOptions">
    /// An optional delegate to configure <see cref="SmsConfiguration"/> options, such as sender information and template resources.
    /// </param>
    /// <returns>The <see cref="IServiceCollection"/> for chaining.</returns>
    /// <exception cref="ArgumentNullException">Thrown if <paramref name="services"/> is <see langword="null"/>.</exception>
    public static IServiceCollection AddSmsDeliver(
        this IServiceCollection services,
        Func<IServiceProvider, ISmsDeliveryService> factory,
        Action<SmsConfiguration>? configureOptions = null)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddSmsServices(configureOptions);
        services.TryAddSingleton(factory);

        return services;
    }

    /// <summary>
    /// Registers a keyed <see cref="ISmsTemplateService"/> that uses its own <see cref="SmsConfiguration"/> and the
    /// <see cref="ISmsDeliveryService"/> registered with the same <paramref name="serviceKey"/>.
    /// </summary>
    /// <param name="services">The <see cref="IServiceCollection"/> to add the services to.</param>
    /// <param name="serviceKey">
    /// The key of the SMS services. The <see cref="SmsConfiguration"/> is a named option with this name,
    /// bound from the <c>Sms:{serviceKey}</c> configuration section.
    /// </param>
    /// <param name="configureOptions">
    /// An optional delegate to configure the <see cref="SmsConfiguration"/> options for this <paramref name="serviceKey"/>.
    /// </param>
    /// <returns>The <see cref="IServiceCollection"/> for chaining.</returns>
    /// <remarks>
    /// Use keyed SMS services to send from more than one account, for example one per region.
    /// Resolve with <c>[FromKeyedServices("key")] ISmsTemplateService</c> or
    /// <see cref="ServiceProviderKeyedServiceExtensions.GetRequiredKeyedService{T}(IServiceProvider, object?)"/>.
    /// A keyed <see cref="ISmsDeliveryService"/> must also be registered, see
    /// <see cref="AddKeyedSmsDeliver(IServiceCollection, string, Func{IServiceProvider, IOptionsMonitor{SmsConfiguration}, string, ISmsDeliveryService}, Action{SmsConfiguration}?)"/>.
    /// </remarks>
    /// <exception cref="ArgumentNullException">Thrown if <paramref name="services"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">Thrown if <paramref name="serviceKey"/> is <see langword="null"/> or empty.</exception>
    public static IServiceCollection AddKeyedSmsServices(
        this IServiceCollection services,
        string serviceKey,
        Action<SmsConfiguration>? configureOptions = null)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentException.ThrowIfNullOrEmpty(serviceKey);

        services
            .AddOptions<SmsConfiguration>(serviceKey)
            .BindConfiguration($"{SmsConfiguration.ConfigurationName}:{serviceKey}");

        if (configureOptions != null)
            services.PostConfigure(serviceKey, configureOptions);

        services.AddTemplateServices();

        services
            .TryAddKeyedSingleton<ISmsTemplateService>(serviceKey, (sp, _) =>
                new SmsTemplateService(
                    logger: sp.GetRequiredService<ILogger<SmsTemplateService>>(),
                    options: sp.GetRequiredService<IOptionsMonitor<SmsConfiguration>>(),
                    templateService: sp.GetRequiredService<ITemplateService>(),
                    deliveryService: sp.GetRequiredKeyedService<ISmsDeliveryService>(serviceKey),
                    optionsName: serviceKey
                )
            );

        return services;
    }

    /// <summary>
    /// Registers a keyed SMS delivery service created by a factory, along with a keyed <see cref="ISmsTemplateService"/>
    /// that uses it.
    /// </summary>
    /// <param name="services">The <see cref="IServiceCollection"/> to add the services to.</param>
    /// <param name="serviceKey">
    /// The key of the SMS services. The <see cref="SmsConfiguration"/> is a named option with this name,
    /// bound from the <c>Sms:{serviceKey}</c> configuration section.
    /// </param>
    /// <param name="factory">
    /// A factory function to create the <see cref="ISmsDeliveryService"/> instance. It receives the service provider,
    /// the <see cref="SmsConfiguration"/> options monitor and the options name, which is <paramref name="serviceKey"/>.
    /// Read the options with <see cref="IOptionsMonitor{TOptions}.Get(string)"/> on each send so a configuration reload is applied.
    /// </param>
    /// <param name="configureOptions">
    /// An optional delegate to configure the <see cref="SmsConfiguration"/> options for this <paramref name="serviceKey"/>.
    /// </param>
    /// <returns>The <see cref="IServiceCollection"/> for chaining.</returns>
    /// <exception cref="ArgumentNullException">Thrown if <paramref name="services"/> or <paramref name="factory"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">Thrown if <paramref name="serviceKey"/> is <see langword="null"/> or empty.</exception>
    public static IServiceCollection AddKeyedSmsDeliver(
        this IServiceCollection services,
        string serviceKey,
        Func<IServiceProvider, IOptionsMonitor<SmsConfiguration>, string, ISmsDeliveryService> factory,
        Action<SmsConfiguration>? configureOptions = null)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentException.ThrowIfNullOrEmpty(serviceKey);
        ArgumentNullException.ThrowIfNull(factory);

        services.AddKeyedSmsServices(serviceKey, configureOptions);

        services.TryAddKeyedSingleton(serviceKey, (sp, _) =>
            factory(sp, sp.GetRequiredService<IOptionsMonitor<SmsConfiguration>>(), serviceKey));

        return services;
    }
}
