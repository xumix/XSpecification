using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using System.Threading;
using System.Threading.Tasks;

using FluentAssertions;

using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

using NUnit.Framework;

using XSpecification.Core;
using XSpecification.Linq.Pipeline;

namespace XSpecification.Linq.Tests;

[TestFixture]
public class LinqBehaviorTests
{
    private static readonly int[] AllIds = [1, 2, 3, 4, 5, 6, 7, 8];

    private static readonly BehaviorModel[] SeedRows =
    [
        new()
        {
            Id = 1,
            Name = "abc",
            SecondaryName = "sec-1",
            IsActive = true,
            NullableBool = true,
            NullableInt = 1,
            ScoreA = 10,
            ScoreB = 12,
            Date = new DateTime(2024, 1, 1),
            NullableDate = new DateTime(2024, 1, 1),
        },
        new()
        {
            Id = 2,
            Name = "abcd",
            SecondaryName = "alpha",
            IsActive = false,
            NullableBool = false,
            NullableInt = 2,
            ScoreA = 15,
            ScoreB = 18,
            Date = new DateTime(2024, 1, 5),
            NullableDate = new DateTime(2024, 1, 5),
        },
        new()
        {
            Id = 3,
            Name = "xabcy",
            SecondaryName = "abc",
            IsActive = true,
            NullableBool = null,
            NullableInt = null,
            ScoreA = 10,
            ScoreB = 25,
            Date = new DateTime(2024, 1, 10),
            NullableDate = null,
        },
        new()
        {
            Id = 4,
            Name = "xyzabc",
            SecondaryName = "beta",
            IsActive = false,
            NullableBool = true,
            NullableInt = 3,
            ScoreA = 5,
            ScoreB = 15,
            Date = new DateTime(2024, 1, 15),
            NullableDate = new DateTime(2024, 1, 15),
        },
        new()
        {
            Id = 5,
            Name = "ab_prefix",
            SecondaryName = "abc_sec",
            IsActive = true,
            NullableBool = false,
            NullableInt = 5,
            ScoreA = 20,
            ScoreB = 20,
            Date = new DateTime(2024, 1, 20),
            NullableDate = new DateTime(2024, 1, 20),
        },
        new()
        {
            Id = 6,
            Name = "other",
            SecondaryName = "other_sec",
            IsActive = false,
            NullableBool = null,
            NullableInt = 10,
            ScoreA = 12,
            ScoreB = 14,
            Date = new DateTime(2024, 1, 25),
            NullableDate = null,
        },
        new()
        {
            Id = 7,
            Name = null,
            SecondaryName = "abc",
            IsActive = true,
            NullableBool = true,
            NullableInt = null,
            ScoreA = 11,
            ScoreB = 19,
            Date = new DateTime(2024, 2, 1),
            NullableDate = new DateTime(2024, 2, 1),
        },
        new()
        {
            Id = 8,
            Name = string.Empty,
            SecondaryName = null,
            IsActive = false,
            NullableBool = false,
            NullableInt = 20,
            ScoreA = 30,
            ScoreB = 30,
            Date = new DateTime(2024, 2, 10),
            NullableDate = new DateTime(2024, 2, 10),
        },
    ];

    private ServiceProvider _provider = null!;
    private SqliteConnection _connection = null!;
    private BehaviorDbContext _dbContext = null!;
    private BehaviorSpec _spec = null!;

    [OneTimeSetUp]
    public void OneTimeSetUp()
    {
        _connection = new SqliteConnection("DataSource=:memory:");
        _connection.Open();

        var services = new ServiceCollection();
        services.AddLogging(c => c.AddDebug());
        services.AddDbContext<BehaviorDbContext>(options => options.UseSqlite(_connection));
        services.AddLinqSpecification(cfg =>
        {
            cfg.AddSpecification<BehaviorSpec>();
            cfg.AddSpecification<BoolConstantSpec>();
            cfg.AddSpecification<LeftActiveSpec>();
            cfg.AddSpecification<RightScoreSpec>();
            cfg.AddSpecification<NullSafeCombineProbeSpec>();
        });

        _provider = services.BuildServiceProvider();
        _dbContext = _provider.GetRequiredService<BehaviorDbContext>();
        _dbContext.Database.EnsureCreated();
        _dbContext.Models.AddRange(SeedRows);
        _dbContext.SaveChanges();
        _dbContext.ChangeTracker.Clear();

        _spec = _provider.GetRequiredService<BehaviorSpec>();
    }

    [OneTimeTearDown]
    public void OneTimeTearDown()
    {
        _dbContext.Dispose();
        _provider.Dispose();
        _connection.Dispose();
    }

    [Test]
    public void ConstantFilter_Matches_Int_String_Bool_DateTime_And_NoOp_NullOrEmpty()
    {
        AssertMatches(new BehaviorFilter(), AllIds);
        AssertMatches(new BehaviorFilter { Id = 3 }, [3]);
        AssertMatches(new BehaviorFilter { ExactName = "abc" }, [1]);
        AssertMatches(new BehaviorFilter { ExactName = null }, AllIds);
        AssertMatches(new BehaviorFilter { ExactName = string.Empty }, AllIds);
        AssertMatches(new BehaviorFilter { ActiveFlag = true }, [1, 3, 5, 7]);
        AssertMatches(new BehaviorFilter { ActiveFlag = false }, [2, 4, 6, 8]);
        AssertMatches(new BehaviorFilter { NullableDate = new DateTime(2024, 1, 5) }, [2]);

        var boolSpec = _provider.GetRequiredService<BoolConstantSpec>();
        AssertExpressionMatches(boolSpec.CreateFilterExpression(new BoolConstantFilter { IsActive = true }), [1, 3, 5, 7]);
        AssertExpressionMatches(boolSpec.CreateFilterExpression(new BoolConstantFilter { IsActive = false }), [2, 4, 6, 8]);
    }

    [Test]
    public void EnumerableFilter_Matches_PlainArray_And_List_Without_ConstantCollision_And_Supports_NullableModelProp()
    {
        AssertMatches(new BehaviorFilter { IdArray = [2, 5, 99] }, [2, 5]);
        AssertMatches(new BehaviorFilter { IdArray = [] }, []);
        AssertMatches(new BehaviorFilter { NullableIntArray = [1, 3, 20] }, [1, 4, 8]);
        AssertMatches(new BehaviorFilter { NameList = ["abc", "other"] }, [1, 6]);
        AssertMatches(new BehaviorFilter { NameList = [] }, []);
    }

    [Test]
    public void BoolFilter_Handles_Unset_True_False_IsNull_IsNotNull_And_Combined_On_Nullable_And_NonNullable()
    {
        AssertMatches(new BehaviorFilter { BoolCheck = new BoolFilter() }, AllIds);
        AssertMatches(new BehaviorFilter { BoolCheck = true }, [1, 4, 7]);
        AssertMatches(new BehaviorFilter { BoolCheck = false }, [2, 5, 8]);
        AssertMatches(new BehaviorFilter { BoolCheck = new BoolFilter { IsNull = true } }, [3, 6]);
        AssertMatches(new BehaviorFilter { NonNullableBoolCheck = new BoolFilter { IsNull = true } }, []);
        AssertMatches(new BehaviorFilter { NonNullableBoolCheck = new BoolFilter { IsNotNull = true } }, AllIds);
        AssertMatches(new BehaviorFilter { BoolCheck = new BoolFilter { IsNotNull = true } }, [1, 2, 4, 5, 7, 8]);
        AssertMatches(new BehaviorFilter { BoolCheck = new BoolFilter { Value = true, IsNotNull = true } }, [1, 4, 7]);
        AssertMatches(new BehaviorFilter { BoolCheck = new BoolFilter { Value = true, IsNull = true } }, [3, 6]);
    }

    [Test]
    public void ListFilter_Handles_Values_Inverted_Null_Empty_IsNull_IsNotNull_And_NullableModelProp()
    {
        AssertMatches(new BehaviorFilter { IntList = new ListFilter<int>(1, 4, 7) }, [1, 4, 7]);
        AssertMatches(new BehaviorFilter { IntList = new ListFilter<int>(1, 4, 7) { IsInverted = true } }, [2, 3, 5, 6, 8]);
        AssertMatches(new BehaviorFilter { IntList = new ListFilter<int>() }, AllIds);
        AssertMatches(new BehaviorFilter { IntList = new ListFilter<int>(Array.Empty<int>()) }, []);
        AssertMatches(new BehaviorFilter { IntList = new ListFilter<int>(Array.Empty<int>()) { IsInverted = true } }, AllIds);
        var invertedEmptyCombined = _spec.CreateFilterExpression(new BehaviorFilter
        {
            Id = 3,
            IntList = new ListFilter<int>(Array.Empty<int>()) { IsInverted = true },
        });
        invertedEmptyCombined.Body.NodeType.Should().Be(ExpressionType.Equal, "empty inverted ListFilter should emit no redundant 'true &&' node");
        AssertExpressionMatches(invertedEmptyCombined, [3]);
        AssertMatches(new BehaviorFilter { IntList = new ListFilter<int> { IsNotNull = true } }, AllIds);
        AssertMatches(new BehaviorFilter { NullableIntList = new ListFilter<int> { IsNull = true } }, [3, 7]);
        AssertMatches(new BehaviorFilter { NullableIntList = new ListFilter<int> { IsNotNull = true } }, [1, 2, 4, 5, 6, 8]);
        AssertMatches(new BehaviorFilter { NullableIntList = new ListFilter<int>(1, 2, 10) { IsNotNull = true } }, [1, 2, 6]);
        AssertMatches(new BehaviorFilter { NullableIntList = new ListFilter<int>(1, 2, 10) }, [1, 2, 6]);
        AssertMatches(new BehaviorFilter { NullableIntList = new ListFilter<int>(1, 2) { IsInverted = true } }, [3, 4, 5, 6, 7, 8]);
        AssertMatches(new BehaviorFilter { StringList = new ListFilter<string>("abc", "other") }, [1, 6]);
    }

    [Test]
    public void RangeFilter_Handles_Inclusive_Exclusive_Bounds_UseStartAsEquals_IsNotNull_And_NullableModelProp()
    {
        AssertMatches(new BehaviorFilter { IdRange = new RangeFilter<int> { Start = 2, End = 5 } }, [2, 3, 4, 5]);
        AssertMatches(new BehaviorFilter { IdRange = new RangeFilter<int> { Start = 2, End = 5, IsExclusive = true } }, [3, 4]);
        AssertMatches(new BehaviorFilter { IdRange = new RangeFilter<int> { Start = 6 } }, [6, 7, 8]);
        AssertMatches(new BehaviorFilter { IdRange = new RangeFilter<int> { End = 3 } }, [1, 2, 3]);
        AssertMatches(new BehaviorFilter { IdRange = new RangeFilter<int> { Start = 4, End = 6, UseStartAsEquals = true } }, [4]);
        AssertMatches(new BehaviorFilter { IdRange = new RangeFilter<int> { Start = null, End = 5, UseStartAsEquals = true } }, []);
        AssertMatches(new BehaviorFilter { NullableIntRange = new RangeFilter<int> { Start = null, End = 5, UseStartAsEquals = true } }, [3, 7]);
        AssertMatches(
            new BehaviorFilter { NullableDateRange = new RangeFilter<DateTime> { Start = new DateTime(2024, 1, 15), IsNotNull = true } },
            [4, 5, 7, 8]);
        AssertMatches(new BehaviorFilter { NullableIntRange = new RangeFilter<int> { Start = 2, End = 10 } }, [2, 4, 5, 6]);
    }

    [Test]
    public void StringFilter_Handles_All_Modes_Inversion_NullChecks_And_Combined()
    {
        AssertMatches(new BehaviorFilter { Name = new StringFilter("abc") }, [1]);
        AssertMatches(new BehaviorFilter { Name = new StringFilter("abc") { IsInverted = true } }, [2, 3, 4, 5, 6, 7, 8]);
        AssertMatches(new BehaviorFilter { Name = new StringFilter("abc") { Contains = true } }, [1, 2, 3, 4]);
        AssertMatches(new BehaviorFilter { Name = new StringFilter("abc") { Contains = true, IsInverted = true } }, [5, 6, 8]);
        AssertMatches(new BehaviorFilter { Name = new StringFilter("abc") { StartsWith = true } }, [1, 2]);
        AssertMatches(new BehaviorFilter { Name = new StringFilter("abc") { StartsWith = true, IsInverted = true } }, [3, 4, 5, 6, 8]);
        AssertMatches(new BehaviorFilter { Name = new StringFilter("abc") { EndsWith = true } }, [1, 4]);
        AssertMatches(new BehaviorFilter { Name = new StringFilter("abc") { EndsWith = true, IsInverted = true } }, [2, 3, 5, 6, 8]);
        AssertMatches(new BehaviorFilter { Name = new StringFilter { IsNull = true } }, [7]);
        AssertMatches(new BehaviorFilter { Name = new StringFilter { IsNotNull = true } }, [1, 2, 3, 4, 5, 6, 8]);
        AssertMatches(new BehaviorFilter { Name = new StringFilter("abc") { IsNotNull = true } }, [1]);
        AssertMatches(new BehaviorFilter { Name = new StringFilter("abc") { IsNull = true } }, [7]);
        AssertMatches(
            new BehaviorFilter { Name = new StringFilter("abc") { Contains = true, IsNotNull = true, IsInverted = true } },
            [5, 6, 8]);
    }

    [Test]
    public void OrGroup_And_AndGroup_Execute_On_EfCore_Sqlite_And_InMemory()
    {
        AssertMatches(new BehaviorFilter { NameOrSecondary = new StringFilter("abc") }, [1, 3, 7]);
        AssertMatches(new BehaviorFilter { NameOrSecondary = new StringFilter() }, AllIds);
        AssertMatches(new BehaviorFilter { ScoreBand = new RangeFilter<int> { Start = 10, End = 20 } }, [1, 2, 5, 6, 7]);
        AssertMatches(new BehaviorFilter { ScoreBand = new RangeFilter<int>() }, AllIds);
    }

    [Test]
    public void SpecificationComposition_And_Or_Across_Distinct_Specs_Works_Directly_On_EfCore_Sqlite()
    {
        var leftSpec = _provider.GetRequiredService<LeftActiveSpec>();
        var rightSpec = _provider.GetRequiredService<RightScoreSpec>();

        var filter = new BehaviorFilter
        {
            ActiveFlag = true,
            IdRange = new RangeFilter<int> { Start = 4, End = 8 },
        };

        var andExpr = leftSpec.And(rightSpec, filter);
        AssertNoInvocationNodes(andExpr);
        AssertExpressionMatches(andExpr, [5, 7]);

        var orExpr = leftSpec.Or(rightSpec, filter);
        AssertNoInvocationNodes(orExpr);
        AssertExpressionMatches(orExpr, [1, 3, 4, 5, 6, 7, 8]);
    }

    [Test]
    public void CombineResults_And_CombineOr_Safely_Filter_Null_Elements()
    {
        var probe = _provider.GetRequiredService<NullSafeCombineProbeSpec>();
        Expression<Func<BehaviorModel, bool>> onlyId1 = m => m.Id == 1;
        Expression<Func<BehaviorModel, bool>> onlyId2 = m => m.Id == 2;

        AssertExpressionMatches(probe.InvokeCombineResults([null!, onlyId1, null!]), [1]);
        AssertExpressionMatches(probe.InvokeCombineResults([null!, null!]), AllIds);
        AssertExpressionMatches(probe.InvokeCombineResults([]), AllIds);

        AssertExpressionMatches(probe.InvokeCombineOr([null!, onlyId1, null!, onlyId2]), [1, 2]);
        AssertExpressionMatches(probe.InvokeCombineOr([null!]), AllIds);
        AssertExpressionMatches(probe.InvokeCombineOr([]), AllIds);
    }

    [Test]
    public void Obsolete_IOptions_Constructor_Resolves_Through_AddLinqSpecification_And_Propagates_DisablePropertyAutoHandling()
    {
        var strictServices = new ServiceCollection();
        strictServices.AddLogging(c => c.AddDebug());
        strictServices.AddLinqSpecification(
            cfg => cfg.AddSpecification<LegacyOptionsStrictSpec>(),
            cfg => cfg.DisablePropertyAutoHandling = true);

        using var strictProvider = strictServices.BuildServiceProvider();
        var strictSpec = strictProvider.GetRequiredService<LegacyOptionsStrictSpec>();

        var throwAct = () => strictSpec.CreateFilterExpression(new LegacyOptionsFilter { Id = 1 });
        throwAct.Should().Throw<InvalidOperationException>()
            .Which.Message.Should().Contain(nameof(LegacyOptionsFilter.Id));

        var handledServices = new ServiceCollection();
        handledServices.AddLogging(c => c.AddDebug());
        handledServices.AddLinqSpecification(
            cfg => cfg.AddSpecification<LegacyOptionsHandledSpec>(),
            cfg => cfg.DisablePropertyAutoHandling = true);

        using var handledProvider = handledServices.BuildServiceProvider();
        var handledSpec = handledProvider.GetRequiredService<LegacyOptionsHandledSpec>();
        var expr = handledSpec.CreateFilterExpression(new LegacyOptionsFilter { Id = 4 });
        AssertExpressionMatches(expr, [4]);
    }

    [Test]
    public void Concurrent_FirstTime_CreateFilterExpression_Across_32_Threads_Succeeds_With_Identical_Results()
    {
        var services = new ServiceCollection();
        services.AddLogging(c => c.AddDebug());
        services.AddLinqSpecification(cfg => cfg.AddSpecification<BehaviorSpec>());

        using var provider = services.BuildServiceProvider();
        var spec = provider.GetRequiredService<BehaviorSpec>();

        var filter = new BehaviorFilter
        {
            ActiveFlag = true,
            NullableIntRange = new RangeFilter<int> { Start = 1, End = 10 },
            Name = new StringFilter("ab") { Contains = true },
        };

        const int threadCount = 32;
        using var barrier = new Barrier(threadCount);
        var exceptions = new ConcurrentBag<Exception>();
        var results = new int[threadCount][];

        Parallel.For(0, threadCount, index =>
        {
            try
            {
                barrier.SignalAndWait();
                var expr = spec.CreateFilterExpression(filter);
                results[index] = SeedRows.AsQueryable().Where(expr).Select(m => m.Id).OrderBy(id => id).ToArray();
            }
            catch (Exception ex)
            {
                exceptions.Add(ex);
            }
        });

        exceptions.Should().BeEmpty();
        foreach (var result in results)
        {
            result.Should().Equal(1, 5);
        }
    }

    [Test]
    public void Custom_Handler_Before_ConstantFilterHandler_Handles_NonIFilter_Type_Mismatch_And_Enum_Collections_Work()
    {
        var services = new ServiceCollection();
        services.AddLogging(c => c.AddDebug());
        services.AddLinqSpecification(cfg =>
        {
            cfg.AddSpecification<CustomDateOnlyAndEnumSpec>();
            cfg.FilterHandlers.AddBefore<XSpecification.Linq.Handlers.ConstantFilterHandler>(typeof(DateOnlyToDateTimeLinqHandler));
        });

        using var provider = services.BuildServiceProvider();
        var spec = provider.GetRequiredService<CustomDateOnlyAndEnumSpec>();

        var rows = new[]
        {
            new EnumAndDateModel { Id = 1, CreatedAt = new DateTime(2024, 5, 1, 10, 0, 0), Status = SampleStatus.Active },
            new EnumAndDateModel { Id = 2, CreatedAt = new DateTime(2024, 5, 2, 14, 0, 0), Status = SampleStatus.Pending },
            new EnumAndDateModel { Id = 3, CreatedAt = new DateTime(2024, 5, 1, 23, 0, 0), Status = SampleStatus.Inactive },
        };

        var dateExpr = spec.CreateFilterExpression(new EnumAndDateFilter { CreatedDate = new DateOnly(2024, 5, 1) });
        rows.AsQueryable().Where(dateExpr).Select(r => r.Id).Should().Equal(1, 3);

        var intEnumExpr = spec.CreateFilterExpression(new EnumAndDateFilter { StatusInts = [1, 2] });
        rows.AsQueryable().Where(intEnumExpr).Select(r => r.Id).Should().Equal(1, 2);

        var strEnumExpr = spec.CreateFilterExpression(new EnumAndDateFilter { StatusNames = new ListFilter<string>("Active") });
        rows.AsQueryable().Where(strEnumExpr).Select(r => r.Id).Should().Equal(1);
    }

    private void AssertMatches(BehaviorFilter filter, int[] expectedIds)
    {
        var expression = _spec.CreateFilterExpression(filter);
        AssertNoInvocationNodes(expression);
        AssertExpressionMatches(expression, expectedIds);
    }

    private static void AssertNoInvocationNodes(Expression expression)
    {
        var finder = new InvocationDetector();
        finder.Visit(expression);
        finder.HasInvocation.Should().BeFalse("generated expressions must not contain Expression.Invoke");
    }

    private void AssertExpressionMatches(Expression<Func<BehaviorModel, bool>> expression, int[] expectedIds)
    {
        var inMemoryIds = SeedRows.AsQueryable()
            .Where(expression)
            .Select(m => m.Id)
            .OrderBy(id => id)
            .ToArray();

        var sqliteIds = _dbContext.Models
            .AsNoTracking()
            .Where(expression)
            .Select(m => m.Id)
            .OrderBy(id => id)
            .ToArray();

        inMemoryIds.Should().Equal(expectedIds);
        sqliteIds.Should().Equal(expectedIds);
    }

    public sealed class BehaviorDbContext : DbContext
    {
        public BehaviorDbContext(DbContextOptions<BehaviorDbContext> options)
            : base(options)
        {
        }

        public DbSet<BehaviorModel> Models => Set<BehaviorModel>();
    }

    public sealed class BehaviorModel
    {
        public int Id { get; set; }

        public string? Name { get; set; }

        public string? SecondaryName { get; set; }

        public bool IsActive { get; set; }

        public bool? NullableBool { get; set; }

        public int? NullableInt { get; set; }

        public int ScoreA { get; set; }

        public int ScoreB { get; set; }

        public DateTime Date { get; set; }

        public DateTime? NullableDate { get; set; }
    }

    public sealed class BehaviorFilter
    {
        public int? Id { get; set; }

        public string? ExactName { get; set; }

        public bool? ActiveFlag { get; set; }

        public DateTime? NullableDate { get; set; }

        public int[]? IdArray { get; set; }

        public int[]? NullableIntArray { get; set; }

        public List<string>? NameList { get; set; }

        public BoolFilter? BoolCheck { get; set; }

        public BoolFilter? NonNullableBoolCheck { get; set; }

        public ListFilter<int>? IntList { get; set; }

        public ListFilter<int>? NullableIntList { get; set; }

        public ListFilter<string>? StringList { get; set; }

        public RangeFilter<int>? IdRange { get; set; }

        public RangeFilter<int>? NullableIntRange { get; set; }

        public RangeFilter<DateTime>? NullableDateRange { get; set; }

        public StringFilter? Name { get; set; }

        public StringFilter? NameOrSecondary { get; set; }

        public RangeFilter<int>? ScoreBand { get; set; }
    }

    public sealed class BehaviorSpec : SpecificationBase<BehaviorModel, BehaviorFilter>
    {
        public BehaviorSpec(
            ILogger<BehaviorSpec> logger,
            LinqSpecificationConfiguration configuration,
            IFilterHandlerPipeline<BehaviorModel> handlerPipeline)
            : base(logger, configuration, handlerPipeline)
        {
            HandleField(f => f.ExactName, m => m.Name);
            HandleField(f => f.ActiveFlag, m => m.IsActive);
            HandleField(f => f.IdArray, m => m.Id);
            HandleField(f => f.NullableIntArray, m => m.NullableInt);
            HandleField(f => f.NameList, m => m.Name);
            HandleField(f => f.BoolCheck, m => m.NullableBool);
            HandleField(f => f.NonNullableBoolCheck, m => m.IsActive);
            HandleField(f => f.IntList, m => m.Id);
            HandleField(f => f.NullableIntList, m => m.NullableInt);
            HandleField(f => f.StringList, m => m.Name);
            HandleField(f => f.IdRange, m => m.Id);
            HandleField(f => f.NullableIntRange, m => m.NullableInt);
            HandleField(f => f.NullableDateRange, m => m.NullableDate);
            OrGroup(f => f.NameOrSecondary, m => m.Name, m => m.SecondaryName);
            AndGroup(f => f.ScoreBand, m => m.ScoreA, m => m.ScoreB);
        }
    }

    public sealed class BoolConstantFilter
    {
        public bool IsActive { get; set; }
    }

    public sealed class BoolConstantSpec : SpecificationBase<BehaviorModel, BoolConstantFilter>
    {
        public BoolConstantSpec(
            ILogger<BoolConstantSpec> logger,
            LinqSpecificationConfiguration configuration,
            IFilterHandlerPipeline<BehaviorModel> handlerPipeline)
            : base(logger, configuration, handlerPipeline)
        {
        }
    }

    public sealed class LeftActiveSpec : SpecificationBase<BehaviorModel, BehaviorFilter>
    {
        public LeftActiveSpec(
            ILogger<LeftActiveSpec> logger,
            LinqSpecificationConfiguration configuration,
            IFilterHandlerPipeline<BehaviorModel> handlerPipeline)
            : base(logger, configuration, handlerPipeline)
        {
            IgnoreAllExceptActive();
        }

        private void IgnoreAllExceptActive()
        {
            IgnoreField(f => f.Id);
            IgnoreField(f => f.ExactName);
            HandleField(f => f.ActiveFlag, m => m.IsActive);
            IgnoreField(f => f.NullableDate);
            IgnoreField(f => f.IdArray);
            IgnoreField(f => f.NullableIntArray);
            IgnoreField(f => f.NameList);
            IgnoreField(f => f.BoolCheck);
            IgnoreField(f => f.NonNullableBoolCheck);
            IgnoreField(f => f.IntList);
            IgnoreField(f => f.NullableIntList);
            IgnoreField(f => f.StringList);
            IgnoreField(f => f.IdRange);
            IgnoreField(f => f.NullableIntRange);
            IgnoreField(f => f.NullableDateRange);
            IgnoreField(f => f.Name);
            IgnoreField(f => f.NameOrSecondary);
            IgnoreField(f => f.ScoreBand);
        }
    }

    public sealed class RightScoreSpec : SpecificationBase<BehaviorModel, BehaviorFilter>
    {
        public RightScoreSpec(
            ILogger<RightScoreSpec> logger,
            LinqSpecificationConfiguration configuration,
            IFilterHandlerPipeline<BehaviorModel> handlerPipeline)
            : base(logger, configuration, handlerPipeline)
        {
            IgnoreField(f => f.Id);
            IgnoreField(f => f.ExactName);
            IgnoreField(f => f.ActiveFlag);
            IgnoreField(f => f.NullableDate);
            IgnoreField(f => f.IdArray);
            IgnoreField(f => f.NullableIntArray);
            IgnoreField(f => f.NameList);
            IgnoreField(f => f.BoolCheck);
            IgnoreField(f => f.NonNullableBoolCheck);
            IgnoreField(f => f.IntList);
            IgnoreField(f => f.NullableIntList);
            IgnoreField(f => f.StringList);
            HandleField(f => f.IdRange, m => m.Id);
            IgnoreField(f => f.NullableIntRange);
            IgnoreField(f => f.NullableDateRange);
            IgnoreField(f => f.Name);
            IgnoreField(f => f.NameOrSecondary);
            IgnoreField(f => f.ScoreBand);
        }
    }

    public sealed class LegacyOptionsFilter
    {
        public int? Id { get; set; }
    }

#pragma warning disable CS0618
    public sealed class LegacyOptionsStrictSpec : SpecificationBase<BehaviorModel, LegacyOptionsFilter>
    {
        public LegacyOptionsStrictSpec(
            ILogger<LegacyOptionsStrictSpec> logger,
            IOptions<XSpecification.Core.Options> options,
            IFilterHandlerPipeline<BehaviorModel> handlerPipeline)
            : base(logger, options, handlerPipeline)
        {
        }
    }

    public sealed class LegacyOptionsHandledSpec : SpecificationBase<BehaviorModel, LegacyOptionsFilter>
    {
        public LegacyOptionsHandledSpec(
            ILogger<LegacyOptionsHandledSpec> logger,
            IOptions<XSpecification.Core.Options> options,
            IFilterHandlerPipeline<BehaviorModel> handlerPipeline)
            : base(logger, options, handlerPipeline)
        {
            HandleField(f => f.Id, m => m.Id);
        }
    }
#pragma warning restore CS0618

    public sealed class NullSafeCombineProbeSpec : SpecificationBase<BehaviorModel, BehaviorFilter>
    {
        public NullSafeCombineProbeSpec(
            ILogger<NullSafeCombineProbeSpec> logger,
            LinqSpecificationConfiguration configuration,
            IFilterHandlerPipeline<BehaviorModel> handlerPipeline)
            : base(logger, configuration, handlerPipeline)
        {
            IgnoreField(f => f.ExactName);
            IgnoreField(f => f.ActiveFlag);
            IgnoreField(f => f.IdArray);
            IgnoreField(f => f.NullableIntArray);
            IgnoreField(f => f.NameList);
            IgnoreField(f => f.BoolCheck);
            IgnoreField(f => f.NonNullableBoolCheck);
            IgnoreField(f => f.IntList);
            IgnoreField(f => f.NullableIntList);
            IgnoreField(f => f.StringList);
            IgnoreField(f => f.IdRange);
            IgnoreField(f => f.NullableIntRange);
            IgnoreField(f => f.NullableDateRange);
            IgnoreField(f => f.NameOrSecondary);
            IgnoreField(f => f.ScoreBand);
        }

        public Expression<Func<BehaviorModel, bool>> InvokeCombineResults(
            IReadOnlyCollection<Expression<Func<BehaviorModel, bool>>> results) =>
            CombineResults(results);

        public Expression<Func<BehaviorModel, bool>> InvokeCombineOr(
            IReadOnlyCollection<Expression<Func<BehaviorModel, bool>>> results) =>
            CombineOr(results);
    }

    private sealed class InvocationDetector : ExpressionVisitor
    {
        public bool HasInvocation { get; private set; }

        protected override Expression VisitInvocation(InvocationExpression node)
        {
            HasInvocation = true;
            return base.VisitInvocation(node);
        }
    }

    public enum SampleStatus
    {
        Inactive = 0,
        Pending = 1,
        Active = 2,
    }

    public sealed class EnumAndDateModel
    {
        public int Id { get; set; }

        public DateTime CreatedAt { get; set; }

        public SampleStatus Status { get; set; }
    }

    public sealed class EnumAndDateFilter
    {
        public DateOnly? CreatedDate { get; set; }

        public int[]? StatusInts { get; set; }

        public ListFilter<string>? StatusNames { get; set; }
    }

    public sealed class CustomDateOnlyAndEnumSpec : SpecificationBase<EnumAndDateModel, EnumAndDateFilter>
    {
        public CustomDateOnlyAndEnumSpec(
            ILogger<CustomDateOnlyAndEnumSpec> logger,
            LinqSpecificationConfiguration configuration,
            IFilterHandlerPipeline<EnumAndDateModel> handlerPipeline)
            : base(logger, configuration, handlerPipeline)
        {
            HandleField(f => f.CreatedDate, m => m.CreatedAt);
            HandleField(f => f.StatusInts, m => m.Status);
            HandleField(f => f.StatusNames, m => m.Status);
        }
    }

    public sealed class DateOnlyToDateTimeLinqHandler : XSpecification.Linq.Handlers.IFilterHandler
    {
        public bool CanHandle<TModel>(LinqFilterContext<TModel> context) =>
            context.FilterPropertyValue is DateOnly && context.ModelProperty?.PropertyType == typeof(DateTime);

        public void Handle<TModel>(LinqFilterContext<TModel> context, Action<LinqFilterContext<TModel>> next)
        {
            var date = (DateOnly)context.FilterPropertyValue!;
            var start = date.ToDateTime(TimeOnly.MinValue);
            var end = start.AddDays(1);
            var prop = context.ModelPropertyExpression!;
            var gte = Expression.GreaterThanOrEqual(prop.Body, Expression.Constant(start));
            var lt = Expression.LessThan(prop.Body, Expression.Constant(end));
            context.And((Expression<Func<TModel, bool>>)Expression.Lambda(Expression.AndAlso(gte, lt), prop.Parameters));
        }
    }
}
