using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using System.Reflection;

using FluentAssertions;

using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

using NUnit.Framework;

using XSpecification.Core;
using XSpecification.Linq.Pipeline;
using XSpecification.Linq.Tests.Specs;

using Options = XSpecification.Core.Options;

namespace XSpecification.Linq.Tests;

[TestFixture]
public class LinqSpecificationBehaviorTests
{
    private static readonly DateTime BaseDate = new(2026, 3, 1, 0, 0, 0, DateTimeKind.Utc);

    private SqliteConnection _connection = null!;
    private TestContext _dbContext = null!;
    private ServiceProvider _serviceProvider = null!;
    private LinqTestModel[] _seedData = null!;

    [OneTimeSetUp]
    public void OneTimeSetUp()
    {
        _connection = new SqliteConnection("DataSource=:memory:");
        _connection.Open();

        var dbOptions = new DbContextOptionsBuilder<TestContext>()
            .UseSqlite(_connection)
            .Options;

        _dbContext = new TestContext(dbOptions);
        _dbContext.Database.EnsureCreated();

        _seedData = new[]
        {
            new LinqTestModel
            {
                Id = 1,
                RangeId = 10,
                ListId = 100,
                Name = "alpha",
                ListName = "red",
                ComplexName = "alpha-one",
                Date = BaseDate,
                NullableDate = BaseDate,
                ListDate = BaseDate,
                RangeDate = BaseDate,
                UnmatchingProperty = 1,
            },
            new LinqTestModel
            {
                Id = 2,
                RangeId = 20,
                ListId = 200,
                Name = "beta",
                ListName = "green",
                ComplexName = "beta-alpha",
                Date = BaseDate.AddDays(1),
                NullableDate = null,
                ListDate = BaseDate.AddDays(1),
                RangeDate = null,
                UnmatchingProperty = 2,
            },
            new LinqTestModel
            {
                Id = 3,
                RangeId = 30,
                ListId = 300,
                Name = "gamma",
                ListName = "blue",
                ComplexName = null,
                Date = BaseDate.AddDays(2),
                NullableDate = BaseDate.AddDays(2),
                ListDate = BaseDate.AddDays(2),
                RangeDate = BaseDate.AddDays(2),
                UnmatchingProperty = 3,
            },
            new LinqTestModel
            {
                Id = 4,
                RangeId = 40,
                ListId = 200,
                Name = null,
                ListName = "red",
                ComplexName = "delta",
                Date = BaseDate.AddDays(3),
                NullableDate = BaseDate.AddDays(3),
                ListDate = BaseDate.AddDays(3),
                RangeDate = BaseDate.AddDays(3),
                UnmatchingProperty = 4,
            },
        };

        _dbContext.TestModels.AddRange(_seedData);
        _dbContext.SaveChanges();

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddLinqSpecification(cfg =>
        {
            cfg.AddSpecification<LinqTestSpec>();
            cfg.AddSpecification<RawArraySpec>();
            cfg.AddSpecification<ExposedProtectedSpec>();
        });

        _serviceProvider = services.BuildServiceProvider();
    }

    [OneTimeTearDown]
    public void OneTimeTearDown()
    {
        _serviceProvider.Dispose();
        _dbContext.Dispose();
        _connection.Dispose();
    }

    private void AssertFilterMatchesBothInMemoryAndSqlite(LinqTestFilter filter, params int[] expectedIds)
    {
        var spec = _serviceProvider.GetRequiredService<LinqTestSpec>();
        var expr = spec.CreateFilterExpression(filter);

        var inMemoryIds = _seedData.AsQueryable().Where(expr).Select(x => x.Id).OrderBy(x => x).ToArray();
        var sqliteIds = _dbContext.TestModels.Where(expr).Select(x => x.Id).OrderBy(x => x).ToArray();

        inMemoryIds.Should().Equal(expectedIds);
        sqliteIds.Should().Equal(expectedIds);
    }

    [Test]
    public void EmptyFilter_AndEmptyString_ReturnAllRecords()
    {
        AssertFilterMatchesBothInMemoryAndSqlite(new LinqTestFilter(), 1, 2, 3, 4);
        AssertFilterMatchesBothInMemoryAndSqlite(new LinqTestFilter { Name = string.Empty }, 1, 2, 3, 4);
    }

    [Test]
    public void ConstantFilters_MatchExactRecordsInMemoryAndSqlite()
    {
        AssertFilterMatchesBothInMemoryAndSqlite(new LinqTestFilter { Id = 2 }, 2);
        AssertFilterMatchesBothInMemoryAndSqlite(new LinqTestFilter { Name = "gamma" }, 3);
        AssertFilterMatchesBothInMemoryAndSqlite(new LinqTestFilter { Date = BaseDate.AddDays(1) }, 2);
        AssertFilterMatchesBothInMemoryAndSqlite(new LinqTestFilter { NullableDate = BaseDate.AddDays(2) }, 3);
    }

    [Test]
    public void ListFilters_MatchPositiveInvertedEmptyAndNullFlagsInMemoryAndSqlite()
    {
        AssertFilterMatchesBothInMemoryAndSqlite(new LinqTestFilter { ListId = new ListFilter<int>(100, 300) }, 1, 3);
        AssertFilterMatchesBothInMemoryAndSqlite(new LinqTestFilter { ListId = new ListFilter<int>(200) { IsInverted = true } }, 1, 3);
        AssertFilterMatchesBothInMemoryAndSqlite(new LinqTestFilter { ListId = new ListFilter<int>(Array.Empty<int>()) });
        AssertFilterMatchesBothInMemoryAndSqlite(new LinqTestFilter { ListId = new ListFilter<int> { IsNull = true } });
        AssertFilterMatchesBothInMemoryAndSqlite(new LinqTestFilter { ListName = new ListFilter<string>("red") }, 1, 4);
        AssertFilterMatchesBothInMemoryAndSqlite(new LinqTestFilter { ListDate = new ListFilter<DateTime>(BaseDate, BaseDate.AddDays(3)) }, 1, 4);
    }

    [Test]
    public void StringFilters_MatchExactContainsStartsWithEndsWithInvertedAndNullFlagsInMemoryAndSqlite()
    {
        AssertFilterMatchesBothInMemoryAndSqlite(new LinqTestFilter { ComplexName = new StringFilter("delta") }, 4);
        AssertFilterMatchesBothInMemoryAndSqlite(new LinqTestFilter { ComplexName = new StringFilter("alpha") { Contains = true } }, 1, 2);
        AssertFilterMatchesBothInMemoryAndSqlite(new LinqTestFilter { ComplexName = new StringFilter("alpha") { StartsWith = true } }, 1);
        AssertFilterMatchesBothInMemoryAndSqlite(new LinqTestFilter { ComplexName = new StringFilter("alpha") { EndsWith = true } }, 2);
        AssertFilterMatchesBothInMemoryAndSqlite(new LinqTestFilter { ComplexName = new StringFilter { IsNull = true } }, 3);
        AssertFilterMatchesBothInMemoryAndSqlite(new LinqTestFilter { ComplexName = new StringFilter { IsNotNull = true } }, 1, 2, 4);

        // Characterization: Inverted Contains negates (x.ComplexName != null && x.ComplexName.Contains("alpha")),
        // so both in-memory and EF Core SQLite match non-matching strings AND null rows (Id 3 and 4).
        AssertFilterMatchesBothInMemoryAndSqlite(new LinqTestFilter { ComplexName = new StringFilter("alpha") { Contains = true, IsInverted = true } }, 3, 4);
    }

    [Test]
    public void RangeFilters_MatchInclusiveExclusiveUseStartAsEqualsAndDatesInMemoryAndSqlite()
    {
        AssertFilterMatchesBothInMemoryAndSqlite(new LinqTestFilter { RangeId = new RangeFilter<int> { Start = 20, End = 30 } }, 2, 3);
        AssertFilterMatchesBothInMemoryAndSqlite(new LinqTestFilter { RangeId = new RangeFilter<int> { Start = 10, End = 40, IsExclusive = true } }, 2, 3);
        AssertFilterMatchesBothInMemoryAndSqlite(new LinqTestFilter { RangeId = new RangeFilter<int> { Start = 30 } }, 3, 4);
        AssertFilterMatchesBothInMemoryAndSqlite(new LinqTestFilter { RangeId = new RangeFilter<int> { End = 20 } }, 1, 2);
        AssertFilterMatchesBothInMemoryAndSqlite(new LinqTestFilter { RangeId = new RangeFilter<int> { Start = 20, End = 40, UseStartAsEquals = true } }, 2);
        AssertFilterMatchesBothInMemoryAndSqlite(new LinqTestFilter { RangeDate = new RangeFilter<DateTime> { Start = BaseDate, End = BaseDate.AddDays(2) } }, 1, 3);
        AssertFilterMatchesBothInMemoryAndSqlite(new LinqTestFilter { RangeDate = new RangeFilter<DateTime> { IsNull = true } }, 2);
        AssertFilterMatchesBothInMemoryAndSqlite(new LinqTestFilter { RangeDate = new RangeFilter<DateTime> { IsNotNull = true } }, 1, 3, 4);
    }

    [Test]
    public void CombinedMultiFieldFilter_AppliesAndSemantics()
    {
        var filter = new LinqTestFilter
        {
            ListName = new ListFilter<string>("red"),
            RangeId = new RangeFilter<int> { Start = 20 },
            Explicit = 4,
        };

        AssertFilterMatchesBothInMemoryAndSqlite(filter, 4);
    }

    [Test]
    public void ExplicitISpecificationInterface_CreatesEquivalentExpression()
    {
        ISpecification spec = _serviceProvider.GetRequiredService<LinqTestSpec>();
        var expr = (Expression<Func<LinqTestModel, bool>>)spec.CreateFilterExpression(new LinqTestFilter { Id = 3 });

        _seedData.AsQueryable().Where(expr).Select(x => x.Id).Should().Equal(3);
    }

    [Test]
    public void DisablePropertyAutoHandling_SkipsAutoMatchedProperties_ButRunsExplicitHandlers()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddLinqSpecification(cfg => cfg.AddSpecification<LinqTestSpec>())
            .Configure(o => o.DisablePropertyAutoHandling = true);

        using var provider = services.BuildServiceProvider();
        var spec = provider.GetRequiredService<LinqTestSpec>();

        // Id is auto-handled (skipped), Explicit is mapped via HandleField(f => f.Explicit, m => m.UnmatchingProperty)
        var expr = spec.CreateFilterExpression(new LinqTestFilter { Id = 1, Explicit = 3 });

        _seedData.AsQueryable().Where(expr).Select(x => x.Id).Should().Equal(3);
    }

    [Test]
    public void ProtectedCreateExpressionFromFilterProperty_HandlesNullGuardsAndWrapsHandlerExceptions()
    {
        var spec = _serviceProvider.GetRequiredService<ExposedProtectedSpec>();
        var idProp = typeof(LinqTestFilter).GetProperty(nameof(LinqTestFilter.Id))!;

        spec.ExposeCreate<int>(idProp, null, 1).Should().BeNull();
        spec.ExposeCreate<int>(idProp, m => m.Id, null).Should().BeNull();
        spec.ExposeCreate<string>(typeof(LinqTestFilter).GetProperty(nameof(LinqTestFilter.Name))!, m => m.Name, string.Empty).Should().BeNull();

        // Trigger inner exception (mismatched source value type) -> wrapped in AggregateException
        var act = () => spec.ExposeCreate<int>(idProp, m => m.Id, DateTime.UtcNow);
        act.Should().Throw<AggregateException>()
            .WithMessage("*Unable to create filter*Id*");
    }

    [Test]
    public void RawArrayPropertyInDefaultPipeline_RunsConstantAndEnumerableHandlers_AndThrowsInvalidCastOnEvaluation()
    {
        // Characterization: ConstantFilterHandler is registered before EnumerableFilterHandler and matches `is not IFilter`.
        // It wraps the int[] closure in Expression.Convert(..., typeof(int)) (valid at tree-build time) and then calls next(context),
        // so EnumerableFilterHandler also runs. Evaluating the combined predicate then throws InvalidCastException when unboxing int[] to int.
        var spec = _serviceProvider.GetRequiredService<RawArraySpec>();

        var expr = spec.CreateFilterExpression(new RawArrayFilter { Id = new[] { 1, 2 } });

        var act = () => _seedData.AsQueryable().Where(expr).ToArray();
        act.Should().Throw<InvalidCastException>();
    }

    private sealed class RawArrayFilter
    {
        public int[]? Id { get; set; }
    }

    private sealed class RawArraySpec : SpecificationBase<LinqTestModel, RawArrayFilter>
    {
        public RawArraySpec(
            ILogger<RawArraySpec> logger,
            IOptions<Options> options,
            IFilterHandlerPipeline<LinqTestModel> handlerPipeline)
            : base(logger, options, handlerPipeline)
        {
        }
    }

    private sealed class ExposedProtectedSpec : SpecificationBase<LinqTestModel, LinqTestFilter>
    {
        public ExposedProtectedSpec(
            ILogger<ExposedProtectedSpec> logger,
            IOptions<Options> options,
            IFilterHandlerPipeline<LinqTestModel> handlerPipeline)
            : base(logger, options, handlerPipeline)
        {
            HandleField(f => f.Explicit, m => m.UnmatchingProperty);
            IgnoreField(f => f.Ignored);
        }

        public Expression<Func<LinqTestModel, bool>>? ExposeCreate<TProp>(
            PropertyInfo filterProp,
            Expression<Func<LinqTestModel, TProp>>? modelProp,
            object? sourceValue)
        {
            return CreateExpressionFromFilterProperty(filterProp, modelProp, sourceValue);
        }
    }
}
