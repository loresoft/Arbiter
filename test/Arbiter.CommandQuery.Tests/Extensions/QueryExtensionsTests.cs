using System.Linq.Dynamic.Core;
using System.Linq.Dynamic.Core.Exceptions;

using Arbiter.CommandQuery.Extensions;
using Arbiter.CommandQuery.Queries;
using Arbiter.CommandQuery.Tests.Models;

namespace Arbiter.CommandQuery.Tests.Extensions;

public class QueryExtensionsTests
{
    [Test]
    public void PageNormal()
    {
        var generator = new Faker<Fruit>()
            .RuleFor(p => p.Id, (faker, model) => Guid.NewGuid())
            .RuleFor(p => p.Name, (faker, model) => faker.Name.FirstName())
            .RuleFor(p => p.Rank, (faker, model) => faker.Random.Int(1, 10));

        var fruits = generator.Generate(20);
        fruits.Should().NotBeEmpty();

        var list = fruits
            .AsQueryable()
            .Page(1, 10)
            .ToList();

        list.Should().NotBeEmpty();
        list.Count.Should().Be(10);
    }

    [Test]
    public void PageNextPage()
    {
        var generator = new Faker<Fruit>()
            .RuleFor(p => p.Id, (faker, model) => Guid.NewGuid())
            .RuleFor(p => p.Name, (faker, model) => faker.Name.FirstName())
            .RuleFor(p => p.Rank, (faker, model) => faker.Random.Int(1, 10));

        var fruits = generator.Generate(20);
        fruits.Should().NotBeEmpty();

        var list = fruits
            .AsQueryable()
            .Page(2, 10)
            .ToList();

        list.Should().NotBeEmpty();
        list.Count.Should().Be(10);

        list[0].Id.Should().Be(fruits[10].Id);
    }

    [Test]
    public void PageNextPageOutOfRange()
    {
        var generator = new Faker<Fruit>()
            .RuleFor(p => p.Id, (faker, model) => Guid.NewGuid())
            .RuleFor(p => p.Name, (faker, model) => faker.Name.FirstName())
            .RuleFor(p => p.Rank, (faker, model) => faker.Random.Int(1, 10));

        var fruits = generator.Generate(20);
        fruits.Should().NotBeEmpty();

        var list = fruits
            .AsQueryable()
            .Page(3, 10)
            .ToList();

        list.Should().BeEmpty();
    }

    [Test]
    public void PageIndexOutOfRange()
    {
        var generator = new Faker<Fruit>()
            .RuleFor(p => p.Id, (faker, model) => Guid.NewGuid())
            .RuleFor(p => p.Name, (faker, model) => faker.Name.FirstName())
            .RuleFor(p => p.Rank, (faker, model) => faker.Random.Int(1, 10));

        var fruits = generator.Generate(20);
        fruits.Should().NotBeEmpty();

        Action act = () => fruits
            .AsQueryable()
            .Page(0, 0)
            .ToList();

        act.Should().Throw<ArgumentOutOfRangeException>();
    }


    [Test]
    public void SortNormal()
    {
        var fruits = Fruit.Data();
        fruits.Should().NotBeEmpty();

        var list = fruits
            .AsQueryable()
            .Sort(new[] { new EntitySort { Name = "Name" } })
            .ToList();

        list.Should().NotBeEmpty();
        list[0].Name.Should().Be("Apple");
        list[9].Name.Should().Be("Strawberry");
    }

    [Test]
    public void SortMixedCase()
    {
        var fruits = Fruit.Data();
        fruits.Should().NotBeEmpty();

        var list = fruits
            .AsQueryable()
            .Sort(new[] { new EntitySort { Name = "name" } })
            .ToList();

        list.Should().NotBeEmpty();
        list[0].Name.Should().Be("Apple");
        list[9].Name.Should().Be("Strawberry");
    }

    [Test]
    public void SortDescending()
    {
        var fruits = Fruit.Data();
        fruits.Should().NotBeEmpty();

        var list = fruits
            .AsQueryable()
            .Sort(new[] { new EntitySort { Name = "Name", Direction = SortDirections.Descending } })
            .ToList();

        list.Should().NotBeEmpty();
        list[0].Name.Should().Be("Strawberry");
        list[9].Name.Should().Be("Apple");
    }

    [Test]
    public void SortMultiple()
    {
        var fruits = Fruit.Data();
        fruits.Should().NotBeEmpty();

        var list = fruits
            .AsQueryable()
            .Sort(new[]
            {
                new EntitySort { Name = "Rank" },
                new EntitySort { Name = "Name" }
            })
            .ToList();

        list.Should().NotBeEmpty();

        list[0].Name.Should().Be("Pear");

        list[6].Name.Should().Be("Blueberry");
        list[7].Name.Should().Be("Raspberry");
        list[8].Name.Should().Be("Strawberry");

        list[9].Name.Should().Be("Banana");
    }

    [Test]
    public void SortNull()
    {
        var fruits = Fruit.Data();
        fruits.Should().NotBeEmpty();

        EntitySort? sort = null;

        var list = fruits
            .AsQueryable()
            .Sort(sort)
            .ToList();

        list.Should().NotBeEmpty();
        list[0].Name.Should().Be("Pear");
        list[9].Name.Should().Be("Raspberry");
    }

    [Test]
    public void SortEmpty()
    {
        var fruits = Fruit.Data();
        fruits.Should().NotBeEmpty();

        var list = fruits
            .AsQueryable()
            .Sort(Enumerable.Empty<EntitySort>())
            .ToList();

        list.Should().NotBeEmpty();
        list[0].Name.Should().Be("Pear");
        list[9].Name.Should().Be("Raspberry");
    }

    [Test]
    public void SortInvalidName()
    {
        var fruits = Fruit.Data();
        fruits.Should().NotBeEmpty();

        Action act = () => fruits
            .AsQueryable()
            .Sort(new[] { new EntitySort { Name = "Blah" } })
            .ToList();

        act.Should().Throw<ParseException>();
    }



    [Test]
    public void FilterNormal()
    {
        var fruits = Fruit.Data();
        fruits.Should().NotBeEmpty();

        var list = fruits
            .AsQueryable()
            .Filter(new EntityFilter { Name = "Rank", Value = 7 })
            .ToList();

        list.Should().NotBeEmpty();
        list.Count.Should().Be(3);
    }

    [Test]
    public void FilterLogicalOr()
    {
        var fruits = Fruit.Data();
        fruits.Should().NotBeEmpty();

        var list = fruits
            .AsQueryable()
            .Filter(new EntityFilter
            {
                Logic = FilterLogic.Or,
                Filters = new List<EntityFilter>
                {
                    new EntityFilter{ Name = "Rank", Value = 7 },
                    new EntityFilter{ Name = "Name", Value = "Apple" }
                }
            })
            .ToList();

        list.Should().NotBeEmpty();
        list.Count.Should().Be(4);
    }

    [Test]
    public void FilterLogicalAnd()
    {
        var fruits = Fruit.Data();
        fruits.Should().NotBeEmpty();

        var list = fruits
            .AsQueryable()
            .Filter(new EntityFilter
            {
                Filters = new List<EntityFilter>
                {
                    new EntityFilter{ Name = "Rank", Value = 7 },
                    new EntityFilter{ Name = "Name", Value = "Blueberry" }
                }

            })
            .ToList();

        list.Should().NotBeEmpty();
        list.Count.Should().Be(1);
    }

    [Test]
    public void FilterComplex()
    {
        var fruits = Fruit.Data();
        fruits.Should().NotBeEmpty();

        var list = fruits
            .AsQueryable()
            .Filter(new EntityFilter
            {
                Filters = new List<EntityFilter>
                {
                    new EntityFilter{ Name = "Rank", Operator = FilterOperators.GreaterThan, Value = 5 },
                    new EntityFilter
                    {
                        Logic = FilterLogic.Or,
                        Filters = new List<EntityFilter>
                        {
                            new EntityFilter{ Name = "Name", Value = "Strawberry" },
                            new EntityFilter{ Name = "Name", Value = "Blueberry" }
                        }
                    }
                }
            })
            .ToList();

        list.Should().NotBeEmpty();
        list.Count.Should().Be(2);
    }

    [Test]
    public void FilterContains()
    {
        var fruits = Fruit.Data();
        fruits.Should().NotBeEmpty();

        var list = fruits
            .AsQueryable()
            .Filter(new EntityFilter { Name = "Name", Operator = FilterOperators.Contains, Value = "berry" })
            .ToList();

        list.Should().NotBeEmpty();
        list.Count.Should().Be(3);
    }

    [Test]
    public void FilterNotContains()
    {
        var fruits = Fruit.Data();
        fruits.Should().NotBeEmpty();

        var list = fruits
            .AsQueryable()
            .Filter(new EntityFilter { Name = "Name", Operator = FilterOperators.NotContains, Value = "berry" })
            .ToList();

        list.Should().NotBeEmpty();
        list.Count.Should().Be(7);
    }

    [Test]
    public void FilterStartsWith()
    {
        var fruits = Fruit.Data();
        fruits.Should().NotBeEmpty();

        var list = fruits
            .AsQueryable()
            .Filter(new EntityFilter { Name = "Name", Operator = FilterOperators.StartsWith, Value = "P" })
            .ToList();

        list.Should().NotBeEmpty();
        list.Count.Should().Be(3);
    }

    [Test]
    public void FilterNotStartsWith()
    {
        var fruits = Fruit.Data();
        fruits.Should().NotBeEmpty();

        var list = fruits
            .AsQueryable()
            .Filter(new EntityFilter { Name = "Name", Operator = FilterOperators.NotStartsWith, Value = "P" })
            .ToList();

        list.Should().NotBeEmpty();
        list.Count.Should().Be(7);
    }

    [Test]
    public void FilterEndsWith()
    {
        var fruits = Fruit.Data();
        fruits.Should().NotBeEmpty();

        var list = fruits
            .AsQueryable()
            .Filter(new EntityFilter { Name = "Name", Operator = FilterOperators.EndsWith, Value = "berry" })
            .ToList();

        list.Should().NotBeEmpty();
        list.Count.Should().Be(3);
    }

    [Test]
    public void FilterNotEndsWith()
    {
        var fruits = Fruit.Data();
        fruits.Should().NotBeEmpty();

        var list = fruits
            .AsQueryable()
            .Filter(new EntityFilter { Name = "Name", Operator = FilterOperators.NotEndsWith, Value = "berry" })
            .ToList();

        list.Should().NotBeEmpty();
        list.Count.Should().Be(7);
    }

    [Test]
    public void FilterNull()
    {
        var fruits = Fruit.Data();
        fruits.Should().NotBeEmpty();

        var list = fruits
            .AsQueryable()
            .Filter(null)
            .ToList();

        list.Should().NotBeEmpty();
        list.Count.Should().Be(10);
    }

    [Test]
    public void FilterEmpty()
    {
        var fruits = Fruit.Data();
        fruits.Should().NotBeEmpty();

        var list = fruits
            .AsQueryable()
            .Filter(new EntityFilter())
            .ToList();

        list.Should().NotBeEmpty();
        list.Count.Should().Be(10);
    }

    [Test]
    public void FilterInvalidName()
    {
        var fruits = Fruit.Data();
        fruits.Should().NotBeEmpty();

        Action act = () => fruits
            .AsQueryable()
            .Filter(new EntityFilter { Name = "Blah", Value = 7 })
            .ToList();

        act.Should().Throw<ParseException>();
    }

    [Test]
    public void FilterKeyNormal()
    {
        var fruits = Fruit.Data();
        fruits.Should().NotBeEmpty();

        var list = fruits
            .AsQueryable()
            .Filter(new EntityFilter { Name = "Tags", Key = "color", Value = "red" })
            .ToList();

        list.Should().NotBeEmpty();
        list.Count.Should().Be(3);
        list.Should().AllSatisfy(f => f.Tags!["color"].Should().Be("red"));
    }

    [Test]
    public void FilterKeyContains()
    {
        var fruits = Fruit.Data();
        fruits.Should().NotBeEmpty();

        var list = fruits
            .AsQueryable()
            .Filter(new EntityFilter { Name = "Tags", Key = "season", Operator = FilterOperators.Contains, Value = "sum" })
            .ToList();

        list.Should().NotBeEmpty();
        list.Count.Should().Be(4);
    }

    [Test]
    public void FilterKeyLogicalOr()
    {
        var fruits = Fruit.Data();
        fruits.Should().NotBeEmpty();

        var list = fruits
            .AsQueryable()
            .Filter(new EntityFilter
            {
                Logic = FilterLogic.Or,
                Filters = new List<EntityFilter>
                {
                    new EntityFilter { Name = "Tags", Key = "color", Value = "blue" },
                    new EntityFilter { Name = "Tags", Key = "color", Value = "purple" }
                }
            })
            .ToList();

        list.Should().NotBeEmpty();
        list.Count.Should().Be(2);
    }

    [Test]
    public void FilterIn()
    {
        var fruits = Fruit.Data();
        fruits.Should().NotBeEmpty();

        var list = fruits
            .AsQueryable()
            .Filter(new EntityFilter { Name = "Rank", Operator = FilterOperators.In, Value = new[] { 1, 7 } })
            .ToList();

        list.Should().HaveCount(4);
        list.Should().OnlyContain(f => f.Rank == 1 || f.Rank == 7);
    }

    [Test]
    public void FilterNotIn()
    {
        var fruits = Fruit.Data();
        fruits.Should().NotBeEmpty();

        var list = fruits
            .AsQueryable()
            .Filter(new EntityFilter { Name = "Rank", Operator = FilterOperators.NotIn, Value = new[] { 1, 7 } })
            .ToList();

        list.Should().HaveCount(6);
        list.Should().OnlyContain(f => f.Rank != 1 && f.Rank != 7);
    }

    [Test]
    public void FilterNotInWithStrings()
    {
        var fruits = Fruit.Data();
        fruits.Should().NotBeEmpty();

        var list = fruits
            .AsQueryable()
            .Filter(new EntityFilter { Name = "Name", Operator = FilterOperators.NotIn, Value = new[] { "Apple", "Pear" } })
            .ToList();

        list.Should().HaveCount(8);
        list.Should().NotContain(f => f.Name == "Apple" || f.Name == "Pear");
    }

    [Test]
    public void FilterNotInCombinedWithAnd()
    {
        var fruits = Fruit.Data();
        fruits.Should().NotBeEmpty();

        // negation must not leak into the sibling filter
        var list = fruits
            .AsQueryable()
            .Filter(new EntityFilter
            {
                Logic = FilterLogic.And,
                Filters =
                [
                    new EntityFilter { Name = "Rank", Operator = FilterOperators.NotIn, Value = new[] { 7 } },
                    new EntityFilter { Name = "Rank", Operator = FilterOperators.GreaterThan, Value = 4 },
                ]
            })
            .ToList();

        list.Should().HaveCount(3);
        list.Select(f => f.Rank).Should().BeEquivalentTo([5, 6, 8]);
    }

}
