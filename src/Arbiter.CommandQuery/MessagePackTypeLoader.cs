using System.Collections.Concurrent;
using System.Collections.Immutable;
using System.Collections.ObjectModel;
using System.Reflection;

using MessagePack;

namespace Arbiter.CommandQuery;

/// <summary>
/// Resolves the type names embedded in typeless MessagePack values, such as <see cref="Queries.EntityFilter.Value"/>
/// and interface or abstract members, allowing only types that are safe to create from untrusted input.
/// </summary>
/// <remarks>
/// <para>
/// A type is allowed when it is a primitive, <see cref="string"/>, <see cref="decimal"/>, <see cref="Guid"/>, a date or time
/// type or an enum; an array, <see cref="Nullable{T}"/> or framework collection whose type arguments are allowed; annotated
/// with <see cref="MessagePackObjectAttribute"/>; declared in an assembly that references Arbiter.CommandQuery, which covers
/// the application's own models; or accepted by the optional <c>allowType</c> predicate.
/// </para>
/// <para>
/// Any other name is refused and the read fails with a <see cref="MessagePackSerializationException"/>. MessagePack also
/// refuses known deserialization gadgets on its own. The typeless formatter caches resolved names, so the rules run once per
/// type name.
/// </para>
/// </remarks>
internal static class MessagePackTypeLoader
{
    // the same limit MessagePack applies in TypelessTypeLoader.LoadAnyType
    private const int MaxTypeNameLength = 1024;

    private static readonly Assembly CommandQueryAssembly = typeof(MessagePackTypeLoader).Assembly;
    private static readonly string CommandQueryAssemblyName = CommandQueryAssembly.GetName().Name!;

    private static readonly ConcurrentDictionary<Assembly, bool> ApplicationAssemblies = new();

    private static readonly HashSet<Type> KnownTypes =
    [
        typeof(object),
        typeof(string),
        typeof(decimal),
        typeof(Guid),
        typeof(DateTime),
        typeof(DateTimeOffset),
        typeof(DateOnly),
        typeof(TimeOnly),
        typeof(TimeSpan),
        typeof(Half),
        typeof(Int128),
        typeof(UInt128),
    ];

    private static readonly HashSet<Type> KnownGenericTypes =
    [
        typeof(Nullable<>),
        typeof(KeyValuePair<,>),

        typeof(List<>),
        typeof(HashSet<>),
        typeof(SortedSet<>),
        typeof(LinkedList<>),
        typeof(Queue<>),
        typeof(Stack<>),
        typeof(Dictionary<,>),
        typeof(SortedDictionary<,>),
        typeof(SortedList<,>),

        typeof(Collection<>),
        typeof(ReadOnlyCollection<>),
        typeof(ObservableCollection<>),
        typeof(ReadOnlyDictionary<,>),

        typeof(ConcurrentDictionary<,>),
        typeof(ConcurrentBag<>),
        typeof(ConcurrentQueue<>),
        typeof(ConcurrentStack<>),

        typeof(ImmutableArray<>),
        typeof(ImmutableList<>),
        typeof(ImmutableHashSet<>),
        typeof(ImmutableSortedSet<>),
        typeof(ImmutableDictionary<,>),
        typeof(ImmutableSortedDictionary<,>),
        typeof(ImmutableQueue<>),
        typeof(ImmutableStack<>),
    ];

    /// <summary>
    /// Creates a <see cref="TypelessTypeLoader"/> that applies the type rules.
    /// </summary>
    /// <param name="allowType">An optional predicate that allows types the rules refuse.</param>
    /// <returns>The type loader.</returns>
    public static TypelessTypeLoader Create(Func<Type, bool>? allowType = null)
        => TypelessTypeLoader.Create(typeName => LoadType(typeName, allowType));

    /// <summary>
    /// Resolves a payload type name.
    /// </summary>
    /// <param name="typeName">The type name read from the payload.</param>
    /// <param name="allowType">An optional predicate that allows types the rules refuse.</param>
    /// <returns>The resolved type, or <see langword="null"/> when the name does not resolve.</returns>
    /// <exception cref="MessagePackSerializationException">The type resolves but is not allowed.</exception>
    public static Type? LoadType(string typeName, Func<Type, bool>? allowType = null)
    {
        if (string.IsNullOrEmpty(typeName) || typeName.Length > MaxTypeNameLength)
            return null;

        Type? type;
        try
        {
            // loading a type does not run its code, the rules are applied before anything is created
            type = Type.GetType(typeName, throwOnError: false);
        }
        catch (Exception ex) when (ex is ArgumentException or IOException or BadImageFormatException or TypeLoadException)
        {
            return null;
        }

        if (type is null)
            return null;

        if (!IsAllowed(type, allowType))
            throw NotAllowed(type);

        return type;
    }

    // a refused type gets its own message, MessagePack reports a null as a type that cannot be loaded.
    // The payload is at fault, so problem details report a 400 Bad Request instead of a 500
    private static MessagePackSerializationException NotAllowed(Type type)
    {
        var exception = new MessagePackSerializationException(
            $"Deserialization of type '{type}' is not allowed. Allow it with MessagePackDefaults.CreateFormatterFactory.");

        exception.Data[DomainException.StatusCodeDataKey] = 400;

        return exception;
    }

    /// <summary>
    /// Determines whether the type can be created from a typeless MessagePack value.
    /// </summary>
    /// <param name="type">The resolved type.</param>
    /// <param name="allowType">An optional predicate that allows types the rules refuse.</param>
    /// <returns><see langword="true"/> if the type is allowed; otherwise, <see langword="false"/>.</returns>
    public static bool IsAllowed(Type type, Func<Type, bool>? allowType = null)
    {
        if (type.IsPointer || type.IsByRef || type.IsByRefLike || type.ContainsGenericParameters)
            return false;

        if (allowType?.Invoke(type) == true)
            return true;

        if (type.IsArray)
            return IsAllowed(type.GetElementType()!, allowType);

        if (type.IsPrimitive || type.IsEnum || KnownTypes.Contains(type))
            return true;

        if (type.IsGenericType)
        {
            var definition = type.GetGenericTypeDefinition();
            if (!KnownGenericTypes.Contains(definition) && !IsApplicationType(definition))
                return false;

            return Array.TrueForAll(type.GetGenericArguments(), argument => IsAllowed(argument, allowType));
        }

        return IsApplicationType(type);
    }

    private static bool IsApplicationType(Type type)
        => type.IsDefined(typeof(MessagePackObjectAttribute), inherit: true)
        || ApplicationAssemblies.GetOrAdd(type.Assembly, IsApplicationAssembly);

    private static bool IsApplicationAssembly(Assembly assembly)
    {
        if (assembly == CommandQueryAssembly)
            return true;

        // runtime generated assemblies, such as proxies, are not application models
        if (assembly.IsDynamic)
            return false;

        return Array.Exists(
            assembly.GetReferencedAssemblies(),
            reference => string.Equals(reference.Name, CommandQueryAssemblyName, StringComparison.Ordinal));
    }
}
