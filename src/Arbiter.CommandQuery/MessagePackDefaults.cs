using MessagePack;

namespace Arbiter.CommandQuery;

/// <summary>
/// Provides default values and settings for MessagePack serialization.
/// </summary>
public static class MessagePackDefaults
{
    /// <summary>
    /// The content type for MessagePack serialized data.
    /// </summary>
    public const string MessagePackContentType = "application/x-msgpack";

    /// <summary>
    /// The default formatter factory chain for MessagePack.
    /// </summary>
    /// <remarks>
    /// Values in <see cref="object"/> slots, such as <see cref="Queries.EntityFilter.Value"/>, are serialized with their runtime
    /// type name so collections, primitives and complex objects round trip as their original type. Only safe types are created
    /// from those names, see <see cref="CreateFormatterFactory"/>.
    /// </remarks>
    public static readonly MessagePackFormatterFactory DefaultFormatterFactory = CreateFormatterFactory();

    /// <summary>
    /// The default formatter resolver for MessagePack.
    /// </summary>
    /// <remarks>
    /// Nullable annotation and required member validation are disabled to match the behavior of MessagePack v3.
    /// </remarks>
    public static readonly MessagePackFormatterResolver DefaultFormatterResolver = new(DefaultFormatterFactory)
    {
        ValidateNullableAnnotations = false,
        ValidateRequiredMembers = false,
    };

    /// <summary>
    /// The default serializer options for MessagePack.
    /// </summary>
    public static readonly MessagePackSerializerOptions DefaultSerializerOptions = new(DefaultFormatterResolver);

    /// <summary>
    /// Creates the default formatter factory chain, optionally allowing more types in <see cref="object"/>, interface and abstract members.
    /// </summary>
    /// <param name="allowType">
    /// An optional predicate that allows types the default rules refuse, such as a third party type used in <see cref="Queries.EntityFilter.Value"/>.
    /// </param>
    /// <returns>The formatter factory chain.</returns>
    /// <remarks>
    /// <para>
    /// Values in <see cref="object"/>, interface and abstract members carry their runtime type name, and the receiver creates that type.
    /// The dispatcher server reads those names from client requests, so only these types are created:
    /// </para>
    /// <list type="bullet">
    /// <item><description>primitives, <see cref="string"/>, <see cref="decimal"/>, <see cref="Guid"/>, date and time types, and enums</description></item>
    /// <item><description>arrays, <see cref="Nullable{T}"/> and framework collections, such as <see cref="List{T}"/> and <see cref="Dictionary{TKey, TValue}"/>, of allowed types</description></item>
    /// <item><description>types annotated with <see cref="MessagePackObjectAttribute"/></description></item>
    /// <item><description>types declared in an assembly that references Arbiter.CommandQuery, the application's own models</description></item>
    /// <item><description>types accepted by <paramref name="allowType"/></description></item>
    /// </list>
    /// <para>
    /// Reading any other type name fails with a <see cref="MessagePackSerializationException"/>.
    /// </para>
    /// <para>
    /// <see cref="Guid"/>, <see cref="decimal"/>, <see cref="DateTime"/> and <see cref="DateTimeOffset"/> use the .NET optimized formats
    /// of <see cref="DotNetOptimizedFormatterFactory"/>, the dispatcher client and server are both .NET.
    /// </para>
    /// </remarks>
    /// <example>
    /// <code>
    /// // allow a third party type in filter values
    /// services.AddMessagePackOptions(options => options with
    /// {
    ///     Resolver = new MessagePackFormatterResolver(MessagePackDefaults.CreateFormatterFactory(type => type == typeof(Instant)))
    ///     {
    ///         ValidateNullableAnnotations = false,
    ///         ValidateRequiredMembers = false,
    ///     },
    /// });
    /// </code>
    /// </example>
    public static MessagePackFormatterFactory CreateFormatterFactory(Func<Type, bool>? allowType = null)
    {
        return MessagePackFormatterFactory.Combine(
            // 1) Source generated formatters take priority
            SourceGeneratedFormatterFactory.Instance,

            // 2) Typeless object slots, preserves the runtime type of the value. Must precede BuiltIn, which also claims object.
            //    Assembly versions are omitted so client and server versions can differ
            new TypelessFormatterFactory(MessagePackTypeLoader.Create(allowType), omitAssemblyVersion: true),

            // 3) .NET to .NET formats for Guid, decimal, DateTime and DateTimeOffset. Must precede BuiltIn
            DotNetOptimizedFormatterFactory.Instance,

            // 4) Built-in types (primitives, enums, collections, etc.)
            BuiltInFormatterFactory.Instance,

            // 5) Generic collections, Nullable and enums closed over runtime types
            GenericFormatterFactory.Instance,

            // 6) Reflection for types the source generator did not cover, annotated and contractless (POCOs without attributes)
            new ReflectionFormatterFactory(annotatedOnly: false),

            // 7) Interface and abstract types not otherwise served, embeds the runtime type
            new ForceTypelessFormatterFactory()
        );
    }
}
