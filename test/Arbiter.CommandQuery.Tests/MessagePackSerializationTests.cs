using Arbiter.CommandQuery.Models;
using Arbiter.CommandQuery.Queries;

using MessagePack;

namespace Arbiter.CommandQuery.Tests;

public partial class MessagePackSerializationTests
{
    [Test]
    public void EntityFilterRoundTripSerialization()
    {
        // Arrange - create a simple filter
        var filter = new EntityFilter
        {
            Name = "Status",
            Operator = FilterOperators.Equal,
            Value = "Active"
        };

        // Act - serialize and deserialize
        var bytes = MessagePackSerializer.Serialize(filter, MessagePackDefaults.DefaultSerializerOptions);
        var deserialized = MessagePackSerializer.Deserialize<EntityFilter>(bytes, MessagePackDefaults.DefaultSerializerOptions);

        // Assert
        deserialized.Should().NotBeNull();
        deserialized.Name.Should().Be(filter.Name);
        deserialized.Operator.Should().Be(filter.Operator);
        deserialized.Value.Should().Be(filter.Value);
    }

    [Test]
    public void EntityFilterWithKeyRoundTripSerialization()
    {
        // Arrange - create a filter for a keyed value
        var filter = new EntityFilter
        {
            Name = "Attributes",
            Key = "Status",
            Operator = FilterOperators.Equal,
            Value = "Active"
        };

        // Act - serialize and deserialize
        var bytes = MessagePackSerializer.Serialize(filter, MessagePackDefaults.DefaultSerializerOptions);
        var deserialized = MessagePackSerializer.Deserialize<EntityFilter>(bytes, MessagePackDefaults.DefaultSerializerOptions);

        // Assert
        deserialized.Should().NotBeNull();
        deserialized.Name.Should().Be(filter.Name);
        deserialized.Key.Should().Be(filter.Key);
        deserialized.Operator.Should().Be(filter.Operator);
        deserialized.Value.Should().Be(filter.Value);
    }

    [Test]
    public void EntityFilterGroupRoundTripSerialization()
    {
        // Arrange - create a group filter with nested filters
        var filter = new EntityFilter
        {
            Logic = FilterLogic.And,
            Filters = new List<EntityFilter>
            {
                new EntityFilter { Name = "Priority", Operator = FilterOperators.GreaterThan, Value = 1 },
                new EntityFilter { Name = "Status", Operator = FilterOperators.Equal, Value = "Active" },
                new EntityFilter
                {
                    Logic = FilterLogic.Or,
                    Filters = new List<EntityFilter>
                    {
                        new EntityFilter { Name = "Category", Operator = FilterOperators.Equal, Value = "Urgent" },
                        new EntityFilter { Name = "Category", Operator = FilterOperators.Equal, Value = "High" }
                    }
                }
            }
        };

        // Act - serialize and deserialize
        var bytes = MessagePackSerializer.Serialize(filter, MessagePackDefaults.DefaultSerializerOptions);
        var deserialized = MessagePackSerializer.Deserialize<EntityFilter>(bytes, MessagePackDefaults.DefaultSerializerOptions);

        // Assert
        deserialized.Should().NotBeNull();
        deserialized.Logic.Should().Be(filter.Logic);
        deserialized.Filters.Should().NotBeNull();
        deserialized.Filters.Should().HaveCount(3);
        deserialized.Filters![0].Name.Should().Be("Priority");
        deserialized.Filters[0].Operator.Should().Be(FilterOperators.GreaterThan);
        deserialized.Filters[0].Value.Should().Be(1);
        deserialized.Filters[1].Name.Should().Be("Status");
        deserialized.Filters[2].Logic.Should().Be(FilterLogic.Or);
        deserialized.Filters[2].Filters.Should().HaveCount(2);
    }

    [Test]
    public void EntityFilterWithNullOperatorRoundTripSerialization()
    {
        // Arrange - create a filter with IsNull operator
        var filter = new EntityFilter
        {
            Name = "DeletedDate",
            Operator = FilterOperators.IsNull
        };

        // Act - serialize and deserialize
        var bytes = MessagePackSerializer.Serialize(filter, MessagePackDefaults.DefaultSerializerOptions);
        var deserialized = MessagePackSerializer.Deserialize<EntityFilter>(bytes, MessagePackDefaults.DefaultSerializerOptions);

        // Assert
        deserialized.Should().NotBeNull();
        deserialized.Name.Should().Be(filter.Name);
        deserialized.Operator.Should().Be(filter.Operator);
    }

    [Test]
    public void EntityFilterWithArrayValueRoundTripSerialization()
    {
        // Arrange - create a filter with an array value for In operator
        var values = new[] { 1, 2, 3, 4, 5 };
        var filter = new EntityFilter
        {
            Name = "CategoryId",
            Operator = FilterOperators.In,
            Value = values
        };

        // Act - serialize and deserialize
        var bytes = MessagePackSerializer.Serialize(filter, MessagePackDefaults.DefaultSerializerOptions);
        var deserialized = MessagePackSerializer.Deserialize<EntityFilter>(bytes, MessagePackDefaults.DefaultSerializerOptions);

        // Assert
        deserialized.Should().NotBeNull();
        deserialized.Name.Should().Be(filter.Name);
        deserialized.Operator.Should().Be(filter.Operator);
        deserialized.Value.Should().NotBeNull();
        deserialized.Value.Should().BeOfType<int[]>();

        var deserializedArray = (int[])deserialized.Value!;
        deserializedArray.Should().HaveCount(5);
        deserializedArray[0].Should().Be(1);
        deserializedArray[1].Should().Be(2);
        deserializedArray[2].Should().Be(3);
        deserializedArray[3].Should().Be(4);
        deserializedArray[4].Should().Be(5);
    }

    [Test]
    public void EntityFilterWithStringArrayValueRoundTripSerialization()
    {
        // Arrange - create a filter with a string array value
        var values = new[] { "Active", "Pending", "InProgress" };
        var filter = new EntityFilter
        {
            Name = "Status",
            Operator = FilterOperators.In,
            Value = values
        };

        // Act - serialize and deserialize
        var bytes = MessagePackSerializer.Serialize(filter, MessagePackDefaults.DefaultSerializerOptions);
        var deserialized = MessagePackSerializer.Deserialize<EntityFilter>(bytes, MessagePackDefaults.DefaultSerializerOptions);

        // Assert
        deserialized.Should().NotBeNull();
        deserialized.Name.Should().Be(filter.Name);
        deserialized.Operator.Should().Be(filter.Operator);
        deserialized.Value.Should().NotBeNull();
        deserialized.Value.Should().BeOfType<string[]>();

        var deserializedArray = (string[])deserialized.Value!;
        deserializedArray.Should().HaveCount(3);
        deserializedArray[0].Should().Be("Active");
        deserializedArray[1].Should().Be("Pending");
        deserializedArray[2].Should().Be("InProgress");
    }

    [Test]
    public void EntityFilterWithListValueRoundTripSerialization()
    {
        // Arrange - create a filter with a List value
        var values = new List<int> { 10, 20, 30 };
        var filter = new EntityFilter
        {
            Name = "Price",
            Operator = FilterOperators.NotIn,
            Value = values
        };

        // Act - serialize and deserialize
        var bytes = MessagePackSerializer.Serialize(filter, MessagePackDefaults.DefaultSerializerOptions);
        var deserialized = MessagePackSerializer.Deserialize<EntityFilter>(bytes, MessagePackDefaults.DefaultSerializerOptions);

        // Assert
        deserialized.Should().NotBeNull();
        deserialized.Name.Should().Be(filter.Name);
        deserialized.Operator.Should().Be(filter.Operator);
        deserialized.Value.Should().NotBeNull();
        deserialized.Value.Should().BeOfType<List<int>>();

        var deserializedList = (List<int>)deserialized.Value!;
        deserializedList.Should().HaveCount(3);
        deserializedList[0].Should().Be(10);
        deserializedList[1].Should().Be(20);
        deserializedList[2].Should().Be(30);
    }

    [Test]
    public void EntityFilterWithNullableListValueRoundTripSerialization()
    {
        // Arrange - create a filter with a List value
        var values = new List<int?> { 10, 20, 30 };
        var filter = new EntityFilter
        {
            Name = "Price",
            Operator = FilterOperators.NotIn,
            Value = values
        };

        // Act - serialize and deserialize
        var bytes = MessagePackSerializer.Serialize(filter, MessagePackDefaults.DefaultSerializerOptions);
        var deserialized = MessagePackSerializer.Deserialize<EntityFilter>(bytes, MessagePackDefaults.DefaultSerializerOptions);

        // Assert
        deserialized.Should().NotBeNull();
        deserialized.Name.Should().Be(filter.Name);
        deserialized.Operator.Should().Be(filter.Operator);
        deserialized.Value.Should().NotBeNull();
        deserialized.Value.Should().BeOfType<List<int?>>();

        var deserializedList = (List<int?>)deserialized.Value!;
        deserializedList.Should().HaveCount(3);
        deserializedList[0].Should().Be(10);
        deserializedList[1].Should().Be(20);
        deserializedList[2].Should().Be(30);
    }

    [Test]
    public void EntityFilterWithMixedTypeCollectionRoundTripSerialization()
    {
        // Arrange - create a filter with mixed type collection
        var values = new object[] { 1, "two", 3.0, true };
        var filter = new EntityFilter
        {
            Name = "MixedField",
            Operator = FilterOperators.In,
            Value = values
        };

        // Act - serialize and deserialize
        var bytes = MessagePackSerializer.Serialize(filter, MessagePackDefaults.DefaultSerializerOptions);
        var deserialized = MessagePackSerializer.Deserialize<EntityFilter>(bytes, MessagePackDefaults.DefaultSerializerOptions);

        // Assert
        deserialized.Should().NotBeNull();
        deserialized.Name.Should().Be(filter.Name);
        deserialized.Operator.Should().Be(filter.Operator);
        deserialized.Value.Should().NotBeNull();
        deserialized.Value.Should().BeOfType<object[]>();

        var deserializedArray = (object[])deserialized.Value!;
        deserializedArray.Should().HaveCount(4);
        deserializedArray[0].Should().Be(1);
        deserializedArray[1].Should().Be("two");
        deserializedArray[2].Should().Be(3.0);
        deserializedArray[3].Should().Be(true);
    }

    [Test]
    public void EntityFilterWithEmptyCollectionRoundTripSerialization()
    {
        // Arrange - create a filter with an empty collection
        var values = new int[] { };
        var filter = new EntityFilter
        {
            Name = "Tags",
            Operator = FilterOperators.In,
            Value = values
        };

        // Act - serialize and deserialize
        var bytes = MessagePackSerializer.Serialize(filter, MessagePackDefaults.DefaultSerializerOptions);
        var deserialized = MessagePackSerializer.Deserialize<EntityFilter>(bytes, MessagePackDefaults.DefaultSerializerOptions);

        // Assert
        deserialized.Should().NotBeNull();
        deserialized.Name.Should().Be(filter.Name);
        deserialized.Operator.Should().Be(filter.Operator);
        deserialized.Value.Should().NotBeNull();
        deserialized.Value.Should().BeOfType<int[]>();

        var deserializedArray = (int[])deserialized.Value!;
        deserializedArray.Should().BeEmpty();
    }

    [Test]
    public void EntityFilterWithNestedCollectionInGroupRoundTripSerialization()
    {
        // Arrange - create a group filter with nested filters containing collections
        var filter = new EntityFilter
        {
            Logic = FilterLogic.Or,
            Filters = new List<EntityFilter>
            {
                new EntityFilter
                {
                    Name = "CategoryId",
                    Operator = FilterOperators.In,
                    Value = new[] { 1, 2, 3 }
                },
                new EntityFilter
                {
                    Name = "Status",
                    Operator = FilterOperators.NotIn,
                    Value = new[] { "Deleted", "Archived" }
                }
            }
        };

        // Act - serialize and deserialize
        var bytes = MessagePackSerializer.Serialize(filter, MessagePackDefaults.DefaultSerializerOptions);
        var deserialized = MessagePackSerializer.Deserialize<EntityFilter>(bytes, MessagePackDefaults.DefaultSerializerOptions);

        // Assert
        deserialized.Should().NotBeNull();
        deserialized.Logic.Should().Be(FilterLogic.Or);
        deserialized.Filters.Should().NotBeNull();
        deserialized.Filters.Should().HaveCount(2);

        // Check first filter with integer array - type is preserved
        deserialized.Filters![0].Name.Should().Be("CategoryId");
        deserialized.Filters[0].Operator.Should().Be(FilterOperators.In);
        deserialized.Filters[0].Value.Should().BeOfType<int[]>();
        var firstArray = (int[])deserialized.Filters[0].Value!;
        firstArray.Should().HaveCount(3);
        firstArray[0].Should().Be(1);
        firstArray[1].Should().Be(2);
        firstArray[2].Should().Be(3);

        // Check second filter with string array - type is preserved
        deserialized.Filters[1].Name.Should().Be("Status");
        deserialized.Filters[1].Operator.Should().Be(FilterOperators.NotIn);
        deserialized.Filters[1].Value.Should().BeOfType<string[]>();
        var secondArray = (string[])deserialized.Filters[1].Value!;
        secondArray.Should().HaveCount(2);
        secondArray[0].Should().Be("Deleted");
        secondArray[1].Should().Be("Archived");
    }

    [Test]
    public void EntityFilterWithDateTimeArrayValueRoundTripSerialization()
    {
        // Arrange - create a filter with DateTime array (type not explicitly handled in old version)
        var dates = new[] { new DateTime(2024, 1, 1), new DateTime(2024, 12, 31) };
        var filter = new EntityFilter
        {
            Name = "EventDate",
            Operator = FilterOperators.In,
            Value = dates
        };

        // Act - serialize and deserialize
        var bytes = MessagePackSerializer.Serialize(filter, MessagePackDefaults.DefaultSerializerOptions);
        var deserialized = MessagePackSerializer.Deserialize<EntityFilter>(bytes, MessagePackDefaults.DefaultSerializerOptions);

        // Assert
        deserialized.Should().NotBeNull();
        deserialized.Name.Should().Be(filter.Name);
        deserialized.Operator.Should().Be(filter.Operator);
        deserialized.Value.Should().NotBeNull();
        deserialized.Value.Should().BeOfType<DateTime[]>();

        var deserializedArray = (DateTime[])deserialized.Value!;
        deserializedArray.Should().HaveCount(2);
        deserializedArray[0].Should().Be(new DateTime(2024, 1, 1));
        deserializedArray[1].Should().Be(new DateTime(2024, 12, 31));
    }

    [Test]
    public void EntityFilterWithGuidArrayValueRoundTripSerialization()
    {
        // Arrange - create a filter with Guid array (type not explicitly handled in old version)
        var guids = new[] { Guid.Parse("12345678-1234-1234-1234-123456789012"), Guid.Parse("87654321-4321-4321-4321-210987654321") };
        var filter = new EntityFilter
        {
            Name = "EntityId",
            Operator = FilterOperators.In,
            Value = guids
        };

        // Act - serialize and deserialize
        var bytes = MessagePackSerializer.Serialize(filter, MessagePackDefaults.DefaultSerializerOptions);
        var deserialized = MessagePackSerializer.Deserialize<EntityFilter>(bytes, MessagePackDefaults.DefaultSerializerOptions);

        // Assert
        deserialized.Should().NotBeNull();
        deserialized.Name.Should().Be(filter.Name);
        deserialized.Operator.Should().Be(filter.Operator);
        deserialized.Value.Should().NotBeNull();
        deserialized.Value.Should().BeOfType<Guid[]>();

        var deserializedArray = (Guid[])deserialized.Value!;
        deserializedArray.Should().HaveCount(2);
        deserializedArray[0].Should().Be(Guid.Parse("12345678-1234-1234-1234-123456789012"));
        deserializedArray[1].Should().Be(Guid.Parse("87654321-4321-4321-4321-210987654321"));
    }

    [Test]
    public void EntityFilterWithDecimalArrayValueRoundTripSerialization()
    {
        // Arrange - create a filter with decimal array (type not explicitly handled in old version)
        var prices = new[] { 99.99m, 149.50m, 299.00m };
        var filter = new EntityFilter
        {
            Name = "Price",
            Operator = FilterOperators.In,
            Value = prices
        };

        // Act - serialize and deserialize
        var bytes = MessagePackSerializer.Serialize(filter, MessagePackDefaults.DefaultSerializerOptions);
        var deserialized = MessagePackSerializer.Deserialize<EntityFilter>(bytes, MessagePackDefaults.DefaultSerializerOptions);

        // Assert
        deserialized.Should().NotBeNull();
        deserialized.Name.Should().Be(filter.Name);
        deserialized.Operator.Should().Be(filter.Operator);
        deserialized.Value.Should().NotBeNull();
        deserialized.Value.Should().BeOfType<decimal[]>();

        var deserializedArray = (decimal[])deserialized.Value!;
        deserializedArray.Should().HaveCount(3);
        deserializedArray[0].Should().Be(99.99m);
        deserializedArray[1].Should().Be(149.50m);
        deserializedArray[2].Should().Be(299.00m);
    }

    [Test]
    public void EntityQueryRoundTripSerialization()
    {
        // Arrange - create a basic query
        var query = new EntityQuery
        {
            Query = "search text",
            Page = 2,
            PageSize = 50
        };

        // Act - serialize and deserialize
        var bytes = MessagePackSerializer.Serialize(query, MessagePackDefaults.DefaultSerializerOptions);
        var deserialized = MessagePackSerializer.Deserialize<EntityQuery>(bytes, MessagePackDefaults.DefaultSerializerOptions);

        // Assert
        deserialized.Should().NotBeNull();
        deserialized.Query.Should().Be(query.Query);
        deserialized.Page.Should().Be(query.Page);
        deserialized.PageSize.Should().Be(query.PageSize);
    }

    [Test]
    public void EntityQueryWithFilterAndSortRoundTripSerialization()
    {
        // Arrange - create a complex query with filter and sort
        var query = new EntityQuery
        {
            Query = "search text",
            Filter = new EntityFilter
            {
                Logic = FilterLogic.And,
                Filters = new List<EntityFilter>
                {
                    new EntityFilter { Name = "Status", Operator = FilterOperators.Equal, Value = "Active" },
                    new EntityFilter { Name = "Priority", Operator = FilterOperators.GreaterThanOrEqual, Value = 3 }
                }
            },
            Sort = new List<EntitySort>
            {
                new EntitySort { Name = "CreatedDate", Direction = SortDirections.Descending },
                new EntitySort { Name = "Name", Direction = SortDirections.Ascending }
            },
            Page = 1,
            PageSize = 20
        };

        // Act - serialize and deserialize
        var bytes = MessagePackSerializer.Serialize(query, MessagePackDefaults.DefaultSerializerOptions);
        var deserialized = MessagePackSerializer.Deserialize<EntityQuery>(bytes, MessagePackDefaults.DefaultSerializerOptions);

        // Assert
        deserialized.Should().NotBeNull();
        deserialized.Query.Should().Be(query.Query);
        deserialized.Filter.Should().NotBeNull();
        deserialized.Filter!.Logic.Should().Be(FilterLogic.And);
        deserialized.Filter.Filters.Should().HaveCount(2);
        deserialized.Sort.Should().NotBeNull();
        deserialized.Sort.Should().HaveCount(2);
        deserialized.Sort![0].Name.Should().Be("CreatedDate");
        deserialized.Sort[0].Direction.Should().Be(SortDirections.Descending);
        deserialized.Sort[1].Name.Should().Be("Name");
        deserialized.Sort[1].Direction.Should().Be(SortDirections.Ascending);
        deserialized.Page.Should().Be(query.Page);
        deserialized.PageSize.Should().Be(query.PageSize);
    }

    [Test]
    public void EntityQueryWithContinuationTokenRoundTripSerialization()
    {
        // Arrange - create a query with continuation token
        var query = new EntityQuery
        {
            ContinuationToken = "eyJwYWdlIjoyLCJpZCI6MTIzfQ==",
            PageSize = 25
        };

        // Act - serialize and deserialize
        var bytes = MessagePackSerializer.Serialize(query, MessagePackDefaults.DefaultSerializerOptions);
        var deserialized = MessagePackSerializer.Deserialize<EntityQuery>(bytes, MessagePackDefaults.DefaultSerializerOptions);

        // Assert
        deserialized.Should().NotBeNull();
        deserialized.ContinuationToken.Should().Be(query.ContinuationToken);
        deserialized.PageSize.Should().Be(query.PageSize);
    }

    [Test]
    public void EntityPagedResultRoundTripSerialization()
    {
        // Arrange - create a paged result with simple data
        var result = new EntityPagedResult<string>
        {
            Total = 100,
            Data = new List<string> { "Item1", "Item2", "Item3" }
        };

        // Act - serialize and deserialize
        var bytes = MessagePackSerializer.Serialize(result, MessagePackDefaults.DefaultSerializerOptions);
        var deserialized = MessagePackSerializer.Deserialize<EntityPagedResult<string>>(bytes, MessagePackDefaults.DefaultSerializerOptions);

        // Assert
        deserialized.Should().NotBeNull();
        deserialized.Total.Should().Be(result.Total);
        deserialized.Data.Should().NotBeNull();
        deserialized.Data.Should().HaveCount(3);
        deserialized.Data.Should().ContainInOrder("Item1", "Item2", "Item3");
    }

    [Test]
    public void EntityPagedResultWithComplexTypeRoundTripSerialization()
    {
        // Arrange - create a paged result with complex objects
        var result = new EntityPagedResult<TestModel>
        {
            Total = 50,
            Data = new List<TestModel>
            {
                new TestModel { Id = 1, Name = "Test1", Status = "Active" },
                new TestModel { Id = 2, Name = "Test2", Status = "Inactive" }
            },
            ContinuationToken = "nextPageToken123"
        };

        // Act - serialize and deserialize
        var bytes = MessagePackSerializer.Serialize(result, MessagePackDefaults.DefaultSerializerOptions);
        var deserialized = MessagePackSerializer.Deserialize<EntityPagedResult<TestModel>>(bytes, MessagePackDefaults.DefaultSerializerOptions);

        // Assert
        deserialized.Should().NotBeNull();
        deserialized.Total.Should().Be(result.Total);
        deserialized.ContinuationToken.Should().Be(result.ContinuationToken);
        deserialized.Data.Should().NotBeNull();
        deserialized.Data.Should().HaveCount(2);
        deserialized.Data![0].Id.Should().Be(1);
        deserialized.Data[0].Name.Should().Be("Test1");
        deserialized.Data[0].Status.Should().Be("Active");
        deserialized.Data[1].Id.Should().Be(2);
    }

    [Test]
    public void ContractlessModelRoundTripSerialization()
    {
        // Arrange - a model without MessagePack attributes
        var model = new ContractlessModel
        {
            Id = 42,
            Name = "Contractless",
            Tags = ["one", "two"],
        };

        // Act
        var bytes = MessagePackSerializer.Serialize(model, MessagePackDefaults.DefaultSerializerOptions);
        var deserialized = MessagePackSerializer.Deserialize<ContractlessModel>(bytes, MessagePackDefaults.DefaultSerializerOptions);

        // Assert
        deserialized.Should().NotBeNull();
        deserialized.Id.Should().Be(42);
        deserialized.Name.Should().Be("Contractless");
        deserialized.Tags.Should().BeEquivalentTo(["one", "two"]);
    }

    [Test]
    public void AbstractMemberPreservesRuntimeTypeRoundTripSerialization()
    {
        // Arrange - an abstract typed member holding a derived instance
        var circle = new CircleShape { Name = "circle", Radius = 2.5 };
        var model = new ShapeContainer { Shape = circle };

        // Act
        var bytes = MessagePackSerializer.Serialize(model, MessagePackDefaults.DefaultSerializerOptions);
        var deserialized = MessagePackSerializer.Deserialize<ShapeContainer>(bytes, MessagePackDefaults.DefaultSerializerOptions);

        // Assert
        deserialized.Should().NotBeNull();
        var shape = deserialized.Shape.Should().BeOfType<CircleShape>().Subject;
        shape.Name.Should().Be("circle");
        shape.Radius.Should().Be(2.5);
    }

    [Test]
    public void EntityFilterWithComplexObjectValueRoundTripSerialization()
    {
        // Arrange - an object value whose runtime type is a POCO
        var value = new ContractlessModel { Id = 7, Name = "Nested" };
        var filter = new EntityFilter
        {
            Name = "Model",
            Operator = FilterOperators.Equal,
            Value = value,
        };

        // Act
        var bytes = MessagePackSerializer.Serialize(filter, MessagePackDefaults.DefaultSerializerOptions);
        var deserialized = MessagePackSerializer.Deserialize<EntityFilter>(bytes, MessagePackDefaults.DefaultSerializerOptions);

        // Assert
        deserialized.Should().NotBeNull();
        var model = deserialized.Value.Should().BeOfType<ContractlessModel>().Subject;
        model.Id.Should().Be(7);
        model.Name.Should().Be("Nested");
    }

    [Test]
    public void EntityPagedResultEmptyRoundTripSerialization()
    {
        // Arrange - create an empty paged result
        var result = new EntityPagedResult<int>
        {
            Total = 0,
            Data = new List<int>()
        };

        // Act - serialize and deserialize
        var bytes = MessagePackSerializer.Serialize(result, MessagePackDefaults.DefaultSerializerOptions);
        var deserialized = MessagePackSerializer.Deserialize<EntityPagedResult<int>>(bytes, MessagePackDefaults.DefaultSerializerOptions);

        // Assert
        deserialized.Should().NotBeNull();
        deserialized.Total.Should().Be(0);
        deserialized.Data.Should().NotBeNull();
        deserialized.Data.Should().BeEmpty();
    }

    [Test]
    public void EntityPagedResultWithNullDataRoundTripSerialization()
    {
        // Arrange - create a paged result with null data
        var result = new EntityPagedResult<string>
        {
            Total = null,
            Data = null,
            ContinuationToken = null
        };

        // Act - serialize and deserialize
        var bytes = MessagePackSerializer.Serialize(result, MessagePackDefaults.DefaultSerializerOptions);
        var deserialized = MessagePackSerializer.Deserialize<EntityPagedResult<string>>(bytes, MessagePackDefaults.DefaultSerializerOptions);

        // Assert
        deserialized.Should().NotBeNull();
        deserialized.Total.Should().BeNull();
        deserialized.Data.Should().BeNull();
        deserialized.ContinuationToken.Should().BeNull();
    }

    [Test]
    public void ProblemDetailsBasicRoundTripSerialization()
    {
        // Arrange - create a basic problem details
        var problemDetails = new ProblemDetails
        {
            Type = "https://example.com/problems/validation-error",
            Title = "Validation Error",
            Status = 400,
            Detail = "One or more validation errors occurred.",
            Instance = "/api/entities/123"
        };

        // Act - serialize and deserialize
        var bytes = MessagePackSerializer.Serialize(problemDetails, MessagePackDefaults.DefaultSerializerOptions);
        var deserialized = MessagePackSerializer.Deserialize<ProblemDetails>(bytes, MessagePackDefaults.DefaultSerializerOptions);

        // Assert
        deserialized.Should().NotBeNull();
        deserialized.Type.Should().Be(problemDetails.Type);
        deserialized.Title.Should().Be(problemDetails.Title);
        deserialized.Status.Should().Be(problemDetails.Status);
        deserialized.Detail.Should().Be(problemDetails.Detail);
        deserialized.Instance.Should().Be(problemDetails.Instance);
    }

    [Test]
    public void ProblemDetailsWithErrorsRoundTripSerialization()
    {
        // Arrange - create problem details with validation errors
        var problemDetails = new ProblemDetails
        {
            Type = "https://example.com/problems/validation-error",
            Title = "Validation Error",
            Status = 400,
            Detail = "One or more validation errors occurred.",
            Errors = new Dictionary<string, string[]>
            {
                ["Name"] = ["The Name field is required.", "The Name field must be at least 3 characters."],
                ["Email"] = ["The Email field is not a valid e-mail address."],
                ["Age"] = ["The Age field must be between 0 and 120."]
            }
        };

        // Act - serialize and deserialize
        var bytes = MessagePackSerializer.Serialize(problemDetails, MessagePackDefaults.DefaultSerializerOptions);
        var deserialized = MessagePackSerializer.Deserialize<ProblemDetails>(bytes, MessagePackDefaults.DefaultSerializerOptions);

        // Assert
        deserialized.Should().NotBeNull();
        deserialized.Type.Should().Be(problemDetails.Type);
        deserialized.Title.Should().Be(problemDetails.Title);
        deserialized.Status.Should().Be(problemDetails.Status);
        deserialized.Detail.Should().Be(problemDetails.Detail);
        deserialized.Errors.Should().NotBeNull();
        deserialized.Errors.Should().HaveCount(3);
        deserialized.Errors["Name"].Should().HaveCount(2);
        deserialized.Errors["Name"][0].Should().Be("The Name field is required.");
        deserialized.Errors["Name"][1].Should().Be("The Name field must be at least 3 characters.");
        deserialized.Errors["Email"].Should().HaveCount(1);
        deserialized.Errors["Email"][0].Should().Be("The Email field is not a valid e-mail address.");
        deserialized.Errors["Age"].Should().HaveCount(1);
        deserialized.Errors["Age"][0].Should().Be("The Age field must be between 0 and 120.");
    }

    [Test]
    public void ProblemDetailsWithNullPropertiesRoundTripSerialization()
    {
        // Arrange - create problem details with null optional properties
        var problemDetails = new ProblemDetails
        {
            Type = null,
            Title = "Error",
            Status = null,
            Detail = null,
            Instance = null
        };

        // Act - serialize and deserialize
        var bytes = MessagePackSerializer.Serialize(problemDetails, MessagePackDefaults.DefaultSerializerOptions);
        var deserialized = MessagePackSerializer.Deserialize<ProblemDetails>(bytes, MessagePackDefaults.DefaultSerializerOptions);

        // Assert
        deserialized.Should().NotBeNull();
        deserialized.Type.Should().BeNull();
        deserialized.Title.Should().Be("Error");
        deserialized.Status.Should().BeNull();
        deserialized.Detail.Should().BeNull();
        deserialized.Instance.Should().BeNull();
    }

    [Test]
    public void ProblemDetailsCompleteRoundTripSerialization()
    {
        // Arrange - create a complete problem details with all properties
        var problemDetails = new ProblemDetails
        {
            Type = "https://example.com/problems/complex-error",
            Title = "Complex Error",
            Status = 422,
            Detail = "The request could not be processed due to multiple issues.",
            Instance = "/api/orders/456",
            Errors = new Dictionary<string, string[]>
            {
                ["Items"] = ["At least one item is required."],
                ["ShippingAddress"] = ["Invalid postal code.", "State is required."]
            }
        };

        // Act - serialize and deserialize
        var bytes = MessagePackSerializer.Serialize(problemDetails, MessagePackDefaults.DefaultSerializerOptions);
        var deserialized = MessagePackSerializer.Deserialize<ProblemDetails>(bytes, MessagePackDefaults.DefaultSerializerOptions);

        // Assert
        deserialized.Should().NotBeNull();
        deserialized.Type.Should().Be(problemDetails.Type);
        deserialized.Title.Should().Be(problemDetails.Title);
        deserialized.Status.Should().Be(problemDetails.Status);
        deserialized.Detail.Should().Be(problemDetails.Detail);
        deserialized.Instance.Should().Be(problemDetails.Instance);
        deserialized.Errors.Should().HaveCount(2);
        deserialized.Errors["Items"].Should().HaveCount(1);
        deserialized.Errors["ShippingAddress"].Should().HaveCount(2);
    }

    [Test]
    public void ProblemDetailsEmptyRoundTripSerialization()
    {
        // Arrange - create an empty problem details
        var problemDetails = new ProblemDetails();

        // Act - serialize and deserialize
        var bytes = MessagePackSerializer.Serialize(problemDetails, MessagePackDefaults.DefaultSerializerOptions);
        var deserialized = MessagePackSerializer.Deserialize<ProblemDetails>(bytes, MessagePackDefaults.DefaultSerializerOptions);

        // Assert
        deserialized.Should().NotBeNull();
        deserialized.Type.Should().BeNull();
        deserialized.Title.Should().BeNull();
        deserialized.Status.Should().BeNull();
        deserialized.Detail.Should().BeNull();
        deserialized.Instance.Should().BeNull();
        deserialized.Errors.Should().BeNull();
    }

    [Test]
    public void EntityFilterLegacyValueFormatIsNotCompatible()
    {
        // EntityFilter { Name = "Status", Operator = Equal, Value = "Active" } as written by Arbiter v6.15.1
        // (MessagePack v3) with LZ4 compression disabled. v6 wrote object values as a [typeName, value] pair,
        // v7 writes them in the MessagePack typeless format and does not recognize the v6 pair. The pair is
        // read as a plain object array instead of failing, v7 is not wire compatible with v6.
        byte[] v6Payload =
        [
            0x86, 0xa4, 0x4e, 0x61, 0x6d, 0x65, 0xa6, 0x53, 0x74, 0x61, 0x74, 0x75, 0x73, 0xa3, 0x4b, 0x65,
            0x79, 0xc0, 0xa5, 0x56, 0x61, 0x6c, 0x75, 0x65, 0x92, 0xd9, 0x25, 0x53, 0x79, 0x73, 0x74, 0x65,
            0x6d, 0x2e, 0x53, 0x74, 0x72, 0x69, 0x6e, 0x67, 0x2c, 0x20, 0x53, 0x79, 0x73, 0x74, 0x65, 0x6d,
            0x2e, 0x50, 0x72, 0x69, 0x76, 0x61, 0x74, 0x65, 0x2e, 0x43, 0x6f, 0x72, 0x65, 0x4c, 0x69, 0x62,
            0xa6, 0x41, 0x63, 0x74, 0x69, 0x76, 0x65, 0xa8, 0x4f, 0x70, 0x65, 0x72, 0x61, 0x74, 0x6f, 0x72,
            0x00, 0xa5, 0x4c, 0x6f, 0x67, 0x69, 0x63, 0xc0, 0xa7, 0x46, 0x69, 0x6c, 0x74, 0x65, 0x72, 0x73,
            0xc0,
        ];

        var deserialized = MessagePackSerializer.Deserialize<EntityFilter>(v6Payload, MessagePackDefaults.DefaultSerializerOptions);

        // members with a declared type still read
        deserialized.Should().NotBeNull();
        deserialized.Name.Should().Be("Status");
        deserialized.Operator.Should().Be(FilterOperators.Equal);

        // the object value does not, it comes back as the raw v6 [typeName, value] pair
        deserialized.Value.Should().NotBe("Active");
        var pair = deserialized.Value.Should().BeOfType<object[]>().Subject;
        pair.Should().Equal("System.String, System.Private.CoreLib", "Active");

        // and the v7 format for the same filter differs from the v6 payload
        var v7Payload = MessagePackSerializer.Serialize(
            new EntityFilter { Name = "Status", Operator = FilterOperators.Equal, Value = "Active" },
            MessagePackDefaults.DefaultSerializerOptions);

        v7Payload.Should().NotEqual(v6Payload);
    }

    [Test]
    public void EntityFilterLocalDateTimeValueKeepsKindAndClockTime()
    {
        // A DateTime in an object slot, such as EntityFilter.Value, keeps its Kind and clock time.
        // v6 converted a Local value to UTC. A reader in another time zone now sees the same clock time,
        // which is a different instant than the writer meant.
        var local = new DateTime(2026, 1, 1, 8, 0, 0, DateTimeKind.Local);
        var filter = new EntityFilter { Name = "Created", Operator = FilterOperators.GreaterThanOrEqual, Value = local };

        var bytes = MessagePackSerializer.Serialize(filter, MessagePackDefaults.DefaultSerializerOptions);
        var deserialized = MessagePackSerializer.Deserialize<EntityFilter>(bytes, MessagePackDefaults.DefaultSerializerOptions);

        var value = deserialized.Value.Should().BeOfType<DateTime>().Subject;
        value.Kind.Should().Be(DateTimeKind.Local);
        value.Ticks.Should().Be(local.Ticks);
    }

    [Test]
    public void EntityFilterUnspecifiedDateTimeValueKeepsKindAndClockTime()
    {
        var unspecified = new DateTime(2026, 1, 1, 8, 0, 0, DateTimeKind.Unspecified);
        var filter = new EntityFilter { Name = "Created", Operator = FilterOperators.GreaterThanOrEqual, Value = unspecified };

        var bytes = MessagePackSerializer.Serialize(filter, MessagePackDefaults.DefaultSerializerOptions);
        var deserialized = MessagePackSerializer.Deserialize<EntityFilter>(bytes, MessagePackDefaults.DefaultSerializerOptions);

        var value = deserialized.Value.Should().BeOfType<DateTime>().Subject;
        value.Kind.Should().Be(DateTimeKind.Unspecified);
        value.Ticks.Should().Be(unspecified.Ticks);
    }

    [Test]
    public void EntityFilterUtcDateTimeValueRoundTrips()
    {
        var utc = new DateTime(2026, 1, 1, 8, 0, 0, DateTimeKind.Utc);
        var filter = new EntityFilter { Name = "Created", Operator = FilterOperators.GreaterThanOrEqual, Value = utc };

        var bytes = MessagePackSerializer.Serialize(filter, MessagePackDefaults.DefaultSerializerOptions);
        var deserialized = MessagePackSerializer.Deserialize<EntityFilter>(bytes, MessagePackDefaults.DefaultSerializerOptions);

        var value = deserialized.Value.Should().BeOfType<DateTime>().Subject;
        value.Kind.Should().Be(DateTimeKind.Utc);
        value.Ticks.Should().Be(utc.Ticks);
    }

    [Test]
    public void TypedLocalDateTimeMemberKeepsKindAndInstant()
    {
        // A DateTime member with a declared type uses the .NET optimized format (DateTime.ToBinary), a Local value keeps its
        // Kind and instant: a reader in another time zone gets the same instant in its own local time. This differs from a
        // DateTime in an object slot, which keeps the clock time, see EntityFilterLocalDateTimeValueKeepsKindAndClockTime.
        var local = new DateTime(2026, 1, 1, 8, 0, 0, DateTimeKind.Local);
        var model = new DateTimeModel { Date = local };

        var bytes = MessagePackSerializer.Serialize(model, MessagePackDefaults.DefaultSerializerOptions);
        var deserialized = MessagePackSerializer.Deserialize<DateTimeModel>(bytes, MessagePackDefaults.DefaultSerializerOptions);

        deserialized.Date.Kind.Should().Be(DateTimeKind.Local);
        deserialized.Date.ToUniversalTime().Should().Be(local.ToUniversalTime());
    }

    [Test]
    public void TypedUnspecifiedDateTimeMemberKeepsKindAndClockTime()
    {
        var unspecified = new DateTime(2026, 1, 1, 8, 0, 0, DateTimeKind.Unspecified);
        var model = new DateTimeModel { Date = unspecified };

        var bytes = MessagePackSerializer.Serialize(model, MessagePackDefaults.DefaultSerializerOptions);
        var deserialized = MessagePackSerializer.Deserialize<DateTimeModel>(bytes, MessagePackDefaults.DefaultSerializerOptions);

        deserialized.Date.Kind.Should().Be(DateTimeKind.Unspecified);
        deserialized.Date.Ticks.Should().Be(unspecified.Ticks);
    }

    [MessagePackObject(true)]
    public partial class DateTimeModel
    {
        public DateTime Date { get; set; }
    }

    // Helper class for testing complex type serialization
    [MessagePackObject(keyAsPropertyName: true, AllowPrivate = true)]
    internal partial class TestModel
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public string Status { get; set; } = string.Empty;
    }

    // Helper classes without MessagePack attributes for testing contractless serialization
    public class ContractlessModel
    {
        public int Id { get; set; }
        public string? Name { get; set; }
        public List<string>? Tags { get; set; }
    }

    public abstract class ShapeBase
    {
        public string? Name { get; set; }
    }

    public class CircleShape : ShapeBase
    {
        public double Radius { get; set; }
    }

    public class ShapeContainer
    {
        public ShapeBase? Shape { get; set; }
    }
}
