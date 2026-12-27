using System.Collections.Immutable;
using System.Text;

using Arbiter.CommandQuery.Queries;

using MessagePack;

namespace Arbiter.CommandQuery.Tests;

public class MessagePackTypeLoaderTests
{
    private static MessagePackSerializerOptions CreateOptions(Func<Type, bool> allowType)
        => new(new MessagePackFormatterResolver(MessagePackDefaults.CreateFormatterFactory(allowType))
        {
            ValidateNullableAnnotations = false,
            ValidateRequiredMembers = false,
        });

    private static T RoundTrip<T>(T value, MessagePackSerializerOptions? options = null)
    {
        options ??= MessagePackDefaults.DefaultSerializerOptions;

        var bytes = MessagePackSerializer.Serialize(value, options);
        return MessagePackSerializer.Deserialize<T>(bytes, options)!;
    }

    private static EntityFilter Filter(object value)
        => new() { Name = "Value", Operator = FilterOperators.Equal, Value = value };

    [Test]
    public void ObjectValueOfFrameworkClassIsRefused()
    {
        // writing is not restricted, the type name is checked when the value is read
        var bytes = MessagePackSerializer.Serialize(Filter(new StringBuilder("value")), MessagePackDefaults.DefaultSerializerOptions);

        var act = () => MessagePackSerializer.Deserialize<EntityFilter>(bytes, MessagePackDefaults.DefaultSerializerOptions);

        var exception = act.Should().Throw<MessagePackSerializationException>().WithMessage("*System.Text.StringBuilder*is not allowed*").Which;

        // reported as a client error by problem details
        exception.Data[DomainException.StatusCodeDataKey].Should().Be(400);
    }

    [Test]
    public void ObjectValueOfCollectionOfFrameworkClassIsRefused()
    {
        var bytes = MessagePackSerializer.Serialize(Filter(new List<StringBuilder> { new("value") }), MessagePackDefaults.DefaultSerializerOptions);

        var act = () => MessagePackSerializer.Deserialize<EntityFilter>(bytes, MessagePackDefaults.DefaultSerializerOptions);

        act.Should().Throw<MessagePackSerializationException>().WithMessage("*System.Text.StringBuilder*is not allowed*");
    }

    [Test]
    public void InterfaceMemberOfFrameworkClassIsRefused()
    {
        // interface and abstract members embed the runtime type name too, and use the same type rules
        var bytes = MessagePackSerializer.Serialize(new ComparableContainer { Value = new Version(1, 2) }, MessagePackDefaults.DefaultSerializerOptions);

        var act = () => MessagePackSerializer.Deserialize<ComparableContainer>(bytes, MessagePackDefaults.DefaultSerializerOptions);

        act.Should().Throw<MessagePackSerializationException>().WithMessage("*System.Version*is not allowed*");
    }

    [Test]
    public void AllowTypePermitsRefusedTypes()
    {
        // the same payloads the defaults refuse, so the refusals above come from the type rules
        var options = CreateOptions(type => type == typeof(StringBuilder) || type == typeof(Version));

        var filter = RoundTrip(Filter(new StringBuilder("value")), options);
        filter.Value.Should().BeOfType<StringBuilder>().Which.ToString().Should().Be("value");

        var list = RoundTrip(Filter(new List<StringBuilder> { new("value") }), options);
        list.Value.Should().BeOfType<List<StringBuilder>>().Which.Should().ContainSingle().Which.ToString().Should().Be("value");

        var container = RoundTrip(new ComparableContainer { Value = new Version(1, 2) }, options);
        container.Value.Should().Be(new Version(1, 2));
    }

    [Test]
    public void AllowTypeDoesNotPermitOtherTypes()
    {
        var options = CreateOptions(type => type == typeof(StringBuilder));
        var bytes = MessagePackSerializer.Serialize(new ComparableContainer { Value = new Version(1, 2) }, options);

        var act = () => MessagePackSerializer.Deserialize<ComparableContainer>(bytes, options);

        act.Should().Throw<MessagePackSerializationException>().WithMessage("*System.Version*is not allowed*");
    }

    [Test]
    public void ObjectValuesOfAllowedTypesRoundTrip()
    {
        object[] values =
        [
            DayOfWeek.Friday,
            FilterStatus.Archived,
            new DateOnly(2026, 12, 3),
            TimeSpan.FromMinutes(90),
            new Dictionary<string, int> { ["one"] = 1, ["two"] = 2 },
            new HashSet<Guid> { Guid.Parse("12345678-1234-1234-1234-123456789012") },
            new List<DayOfWeek> { DayOfWeek.Monday, DayOfWeek.Sunday },
            new SortedSet<string> { "b", "a" },
            new int?[] { 1, null, 3 },
            ImmutableList.Create(1, 2, 3),
            new ApplicationModel { Id = 7, Name = "seven" },
        ];

        foreach (var value in values)
        {
            var deserialized = RoundTrip(Filter(value));

            deserialized.Value.Should().BeOfType(value.GetType());
            deserialized.Value.Should().BeEquivalentTo(value);
        }
    }

    public enum FilterStatus
    {
        Active,
        Archived,
    }

    // no MessagePack attributes, allowed because this assembly references Arbiter.CommandQuery
    public class ApplicationModel
    {
        public int Id { get; set; }
        public string? Name { get; set; }
    }

    public class ComparableContainer
    {
        public IComparable? Value { get; set; }
    }
}
