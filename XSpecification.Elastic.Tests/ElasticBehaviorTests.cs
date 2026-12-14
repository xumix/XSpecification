using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using System.Threading;
using System.Threading.Tasks;

using Elastic.Clients.Elasticsearch;
using Elastic.Clients.Elasticsearch.QueryDsl;

using FluentAssertions;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

using NUnit.Framework;

using XSpecification.Core;
using XSpecification.Elasticsearch;
using XSpecification.Elasticsearch.Pipeline;

namespace XSpecification.Elastic.Tests;

[TestFixture]
public class ElasticBehaviorTests
{
    [Test]
    public void Empty_Filter_Produces_MatchAll()
    {
        using var provider = BuildProvider(cfg => cfg.AddSpecification<BehaviorSpec>());
        var spec = provider.GetRequiredService<BehaviorSpec>();

        var query = spec.CreateFilterQuery(new BehaviorFilter());
        var json = ParseQuery(query);

        json.ContainsKey("match_all").Should().BeTrue();
        json["match_all"]!.AsObject().Count.Should().Be(0);
        json.ContainsKey("bool").Should().BeFalse();
    }

    [Test]
    public void ConstantFilterHandler_Default_DisableScoring_True_Produces_Flat_BoolFilter()
    {
        using var provider = BuildProvider(cfg => cfg.AddSpecification<BehaviorSpec>());
        var spec = provider.GetRequiredService<BehaviorSpec>();

        var singleQuery = spec.CreateFilterQuery(new BehaviorFilter { Id = 42 });
        var singleJson = ParseQuery(singleQuery);

        var singleBool = singleJson["bool"]!.AsObject();
        singleBool.ContainsKey("must").Should().BeFalse();
        singleBool.ContainsKey("must_not").Should().BeFalse();
        singleBool.ContainsKey("should").Should().BeFalse();

        var singleFilters = AsClauses(singleBool["filter"]);
        singleFilters.Should().ContainSingle();
        singleFilters[0]["term"]!["id"]!["value"]!.GetValue<int>().Should().Be(42);

        var multiQuery = spec.CreateFilterQuery(new BehaviorFilter
        {
            Id = 42,
            FirstName = "Alice",
            IsActive = true,
        });
        var multiJson = ParseQuery(multiQuery);

        var multiBool = multiJson["bool"]!.AsObject();
        multiBool.ContainsKey("must").Should().BeFalse();
        var multiFilters = AsClauses(multiBool["filter"]);
        multiFilters.Should().HaveCount(3);
        multiFilters.Should().OnlyContain(clause => clause.AsObject().ContainsKey("term"));
        multiFilters[0]["term"]!["id"]!["value"]!.GetValue<int>().Should().Be(42);
        multiFilters[1]["term"]!["firstName"]!["value"]!.GetValue<string>().Should().Be("Alice");
        multiFilters[2]["term"]!["isActive"]!["value"]!.GetValue<bool>().Should().BeTrue();

        var emptyStringQuery = spec.CreateFilterQuery(new BehaviorFilter { FirstName = string.Empty });
        ParseQuery(emptyStringQuery).ContainsKey("match_all").Should().BeTrue();
    }

    [Test]
    public void DisableScoring_False_Config_And_PerField_ConfigureField_Respect_Must_Filter_And_Boost()
    {
        using var scoredConfigProvider = BuildProvider(
            cfg => cfg.AddSpecification<BehaviorSpec>(),
            cfg => cfg.DisableScoring = false);
        var scoredSpec = scoredConfigProvider.GetRequiredService<BehaviorSpec>();

        var singleScored = ParseQuery(scoredSpec.CreateFilterQuery(new BehaviorFilter { Id = 7 }));
        singleScored["term"]!["id"]!["value"]!.GetValue<int>().Should().Be(7);

        var multiScored = ParseQuery(scoredSpec.CreateFilterQuery(new BehaviorFilter
        {
            Id = 7,
            FirstName = "Bob",
        }));
        var multiScoredBool = multiScored["bool"]!.AsObject();
        multiScoredBool.ContainsKey("filter").Should().BeFalse();
        var mustClauses = AsClauses(multiScoredBool["must"]);
        mustClauses.Should().HaveCount(2);
        mustClauses[0]["term"]!["id"]!["value"]!.GetValue<int>().Should().Be(7);
        mustClauses[1]["term"]!["firstName"]!["value"]!.GetValue<string>().Should().Be("Bob");

        // Under default DisableScoring = true, ConfigureField can opt specific fields into scoring + boost,
        // while boost on a disableScoring: true field must NOT emit "boost".
        using var defaultConfigProvider = BuildProvider(cfg => cfg.AddSpecification<FieldOptionsSpec>());
        var fieldSpec = defaultConfigProvider.GetRequiredService<FieldOptionsSpec>();

        var mixedQuery = fieldSpec.CreateFilterQuery(new FieldOptionsFilter
        {
            Id = 5,
            BoostedScored = "alpha",
            BoostedUnscored = "beta",
            FullTextTitle = "search",
        });
        var mixedBool = ParseQuery(mixedQuery)["bool"]!.AsObject();

        var mixedMust = AsClauses(mixedBool["must"]);
        mixedMust.Should().HaveCount(2);
        mixedMust[0]["term"]!["boostedScored"]!["value"]!.GetValue<string>().Should().Be("alpha");
        mixedMust[0]["term"]!["boostedScored"]!["boost"]!.GetValue<double>().Should().BeApproximately(2.5d, 1e-6);
        mixedMust[1]["term"]!["fullTextTitle"]!["value"]!.GetValue<string>().Should().Be("search");

        var mixedFilter = AsClauses(mixedBool["filter"]);
        mixedFilter.Should().HaveCount(2);
        mixedFilter[0]["term"]!["id"]!["value"]!.GetValue<int>().Should().Be(5);
        mixedFilter[1]["term"]!["boostedUnscored"]!["value"]!.GetValue<string>().Should().Be("beta");
        mixedFilter[1]["term"]!["boostedUnscored"]!.AsObject().ContainsKey("boost").Should().BeFalse();

        // Even when config-level DisableScoring = false, per-field disableScoring: true keeps it in filter without boost.
        using var overrideProvider = BuildProvider(
            cfg => cfg.AddSpecification<FieldOptionsSpec>(),
            cfg => cfg.DisableScoring = false);
        var overrideSpec = overrideProvider.GetRequiredService<FieldOptionsSpec>();

        var overrideQuery = overrideSpec.CreateFilterQuery(new FieldOptionsFilter
        {
            Id = 5,
            BoostedUnscored = "gamma",
        });
        var overrideBool = ParseQuery(overrideQuery)["bool"]!.AsObject();
        AsClauses(overrideBool["must"]).Should().ContainSingle()
            .Which["term"]!["id"]!["value"]!.GetValue<int>().Should().Be(5);

        var overrideFilter = AsClauses(overrideBool["filter"]).Should().ContainSingle().Subject;
        overrideFilter["term"]!["boostedUnscored"]!["value"]!.GetValue<string>().Should().Be("gamma");
        overrideFilter["term"]!["boostedUnscored"]!.AsObject().ContainsKey("boost").Should().BeFalse();
    }

    [Test]
    public void FieldNamingPolicy_Resolves_CamelCase_JsonPropertyName_NestedPath_And_SnakeCaseOverride()
    {
        using var provider = BuildProvider(cfg =>
        {
            cfg.AddSpecification<CamelNamingSpec>();
            cfg.AddSpecification<SnakeNamingSpec>();
        });

        var camelSpec = provider.GetRequiredService<CamelNamingSpec>();
        var camelQuery = camelSpec.CreateFilterQuery(new NamingFilter
        {
            FirstName = "Alice",
            CustomColumn = "custom",
            ChildName = "leaf",
            NestedCustom = "leaf-custom",
        });

        var camelFilters = AsClauses(ParseQuery(camelQuery)["bool"]!["filter"]);
        camelFilters.Should().HaveCount(4);
        GetSingleTermFieldName(camelFilters[0]).Should().Be("firstName");
        GetSingleTermFieldName(camelFilters[1]).Should().Be("custom_col");
        GetSingleTermFieldName(camelFilters[2]).Should().Be("nested.childName");
        GetSingleTermFieldName(camelFilters[3]).Should().Be("nested.child_col");

        var snakeSpec = provider.GetRequiredService<SnakeNamingSpec>();
        var snakeQuery = snakeSpec.CreateFilterQuery(new NamingFilter
        {
            FirstName = "Alice",
            CustomColumn = "custom",
            ChildName = "leaf",
            NestedCustom = "leaf-custom",
        });

        var snakeFilters = AsClauses(ParseQuery(snakeQuery)["bool"]!["filter"]);
        snakeFilters.Should().HaveCount(4);
        GetSingleTermFieldName(snakeFilters[0]).Should().Be("first_name");
        GetSingleTermFieldName(snakeFilters[1]).Should().Be("custom_col");
        GetSingleTermFieldName(snakeFilters[2]).Should().Be("nested.child_name");
        GetSingleTermFieldName(snakeFilters[3]).Should().Be("nested.child_col");
    }

    [Test]
    public void BoolFilter_Handles_Unset_True_False_IsNull_ShortCircuit_And_IsNotNull_Combined()
    {
        using var provider = BuildProvider(cfg => cfg.AddSpecification<BehaviorSpec>());
        var spec = provider.GetRequiredService<BehaviorSpec>();

        // Unset BoolFilter -> match_all
        var unsetJson = ParseQuery(spec.CreateFilterQuery(new BehaviorFilter { BoolCheck = new BoolFilter() }));
        unsetJson.ContainsKey("match_all").Should().BeTrue();

        // true -> term in bool.filter
        var trueJson = ParseQuery(spec.CreateFilterQuery(new BehaviorFilter { BoolCheck = true }));
        var trueFilters = AsClauses(trueJson["bool"]!["filter"]);
        trueFilters.Should().ContainSingle();
        trueFilters[0]["term"]!["nullableBool"]!["value"]!.GetValue<bool>().Should().BeTrue();
        trueJson["bool"]!.AsObject().ContainsKey("must").Should().BeFalse();

        // false -> term in bool.filter
        var falseJson = ParseQuery(spec.CreateFilterQuery(new BehaviorFilter { BoolCheck = false }));
        var falseFilters = AsClauses(falseJson["bool"]!["filter"]);
        falseFilters.Should().ContainSingle();
        falseFilters[0]["term"]!["nullableBool"]!["value"]!.GetValue<bool>().Should().BeFalse();

        // IsNull = true short-circuits even when Value = true
        var isNullJson = ParseQuery(spec.CreateFilterQuery(new BehaviorFilter
        {
            BoolCheck = new BoolFilter { Value = true, IsNull = true },
        }));
        var isNullBool = isNullJson["bool"]!.AsObject();
        isNullBool.ContainsKey("filter").Should().BeFalse();
        isNullBool.ContainsKey("must").Should().BeFalse();
        var mustNot = AsClauses(isNullBool["must_not"]);
        mustNot.Should().ContainSingle();
        mustNot[0]["exists"]!["field"]!.GetValue<string>().Should().Be("nullableBool");

        // IsNotNull = true alone -> exists in bool.filter
        var isNotNullOnlyJson = ParseQuery(spec.CreateFilterQuery(new BehaviorFilter
        {
            BoolCheck = new BoolFilter { IsNotNull = true },
        }));
        var isNotNullOnlyFilters = AsClauses(isNotNullOnlyJson["bool"]!["filter"]);
        isNotNullOnlyFilters.Should().ContainSingle();
        isNotNullOnlyFilters[0]["exists"]!["field"]!.GetValue<string>().Should().Be("nullableBool");

        // IsNotNull = true + Value = true -> BOTH exists and term in bool.filter
        var combinedJson = ParseQuery(spec.CreateFilterQuery(new BehaviorFilter
        {
            BoolCheck = new BoolFilter { Value = true, IsNotNull = true },
        }));
        var combinedBool = combinedJson["bool"]!.AsObject();
        combinedBool.ContainsKey("must").Should().BeFalse();
        combinedBool.ContainsKey("must_not").Should().BeFalse();
        var combinedFilters = AsClauses(combinedBool["filter"]);
        combinedFilters.Should().HaveCount(2);
        combinedFilters[0]["exists"]!["field"]!.GetValue<string>().Should().Be("nullableBool");
        combinedFilters[1]["term"]!["nullableBool"]!["value"]!.GetValue<bool>().Should().BeTrue();

        // When config DisableScoring = false, ExistsQuery still stays in bool.filter while TermQuery moves to bool.must.
        using var scoredProvider = BuildProvider(
            cfg => cfg.AddSpecification<BehaviorSpec>(),
            cfg => cfg.DisableScoring = false);
        var scoredSpec = scoredProvider.GetRequiredService<BehaviorSpec>();
        var scoredCombined = ParseQuery(scoredSpec.CreateFilterQuery(new BehaviorFilter
        {
            BoolCheck = new BoolFilter { Value = true, IsNotNull = true },
        }))["bool"]!.AsObject();
        AsClauses(scoredCombined["filter"]).Should().ContainSingle()
            .Which["exists"]!["field"]!.GetValue<string>().Should().Be("nullableBool");
        AsClauses(scoredCombined["must"]).Should().ContainSingle()
            .Which["term"]!["nullableBool"]!["value"]!.GetValue<bool>().Should().BeTrue();
    }

    [Test]
    public void EnumerableFilterHandler_Handles_Zero_One_And_Many_Items_Without_Constant_Collision()
    {
        using var provider = BuildProvider(cfg => cfg.AddSpecification<BehaviorSpec>());
        var spec = provider.GetRequiredService<BehaviorSpec>();

        // 0 items -> match_none
        var emptyArrayJson = ParseQuery(spec.CreateFilterQuery(new BehaviorFilter { IdArray = [] }));
        var emptyFilters = AsClauses(emptyArrayJson["bool"]!["filter"]);
        emptyFilters.Should().ContainSingle();
        emptyFilters[0].AsObject().ContainsKey("match_none").Should().BeTrue();

        // 1 item -> term
        var singleArrayJson = ParseQuery(spec.CreateFilterQuery(new BehaviorFilter { IdArray = [99] }));
        var singleFilters = AsClauses(singleArrayJson["bool"]!["filter"]);
        singleFilters.Should().ContainSingle();
        singleFilters[0]["term"]!["id"]!["value"]!.GetValue<int>().Should().Be(99);

        // Multiple items -> terms
        var multiArrayJson = ParseQuery(spec.CreateFilterQuery(new BehaviorFilter { IdArray = [1, 2, 3] }));
        var multiFilters = AsClauses(multiArrayJson["bool"]!["filter"]);
        multiFilters.Should().ContainSingle();
        var termsArray = multiFilters[0]["terms"]!["id"]!.AsArray();
        termsArray.Select(n => n!.GetValue<int>()).Should().Equal(1, 2, 3);

        // Nullable model property with plain int[]
        var nullableArrayJson = ParseQuery(spec.CreateFilterQuery(new BehaviorFilter { NullableIntArray = [4, 5] }));
        var nullableFilters = AsClauses(nullableArrayJson["bool"]!["filter"]);
        nullableFilters.Should().ContainSingle();
        nullableFilters[0]["terms"]!["nullableInt"]!.AsArray()
            .Select(n => n!.GetValue<int>()).Should().Equal(4, 5);
    }

    [Test]
    public void FieldValueConverter_Formats_Values_Invariantly_Under_CommaDecimal_Culture()
    {
        var previousCulture = CultureInfo.CurrentCulture;
        var previousUiCulture = CultureInfo.CurrentUICulture;

        try
        {
            var ruCulture = new CultureInfo("ru-RU");
            CultureInfo.CurrentCulture = ruCulture;
            CultureInfo.CurrentUICulture = ruCulture;

            using var provider = BuildProvider(cfg => cfg.AddSpecification<InvariantValuesSpec>());
            var spec = provider.GetRequiredService<InvariantValuesSpec>();

            var guid = Guid.Parse("11223344-5566-7788-99aa-bbccddeeff00");
            var utcDateTime = new DateTime(2024, 5, 6, 7, 8, 9, DateTimeKind.Utc);
            var offsetDateTime = new DateTimeOffset(2024, 5, 6, 7, 8, 9, TimeSpan.FromHours(3));
            var dateOnly = new DateOnly(2024, 5, 6);

            var query = spec.CreateFilterQuery(new InvariantValuesFilter
            {
                DecimalValue = 12.34m,
                DoubleValue = 56.78d,
                FloatValue = 1.5f,
                DateTimeValue = utcDateTime,
                DateTimeOffsetValue = offsetDateTime,
                DateOnlyValue = dateOnly,
                GuidValue = guid,
                Status = SampleStatus.Active,
                BigFlags = BigEnum.HighBit,
            });

            var filters = AsClauses(ParseQuery(query)["bool"]!["filter"]);
            filters.Should().HaveCount(9);

            filters[0]["term"]!["decimalValue"]!["value"]!.GetValue<double>().Should().BeApproximately(12.34d, 1e-6);
            filters[1]["term"]!["doubleValue"]!["value"]!.GetValue<double>().Should().BeApproximately(56.78d, 1e-6);
            filters[2]["term"]!["floatValue"]!["value"]!.GetValue<double>().Should().BeApproximately(1.5d, 1e-6);
            filters[3]["term"]!["dateTimeValue"]!["value"]!.GetValue<string>().Should().Be("2024-05-06T07:08:09.0000000Z");
            filters[4]["term"]!["dateTimeOffsetValue"]!["value"]!.GetValue<string>().Should().Be("2024-05-06T07:08:09.0000000+03:00");
            filters[5]["term"]!["dateOnlyValue"]!["value"]!.GetValue<string>().Should().Be("2024-05-06");
            filters[6]["term"]!["guidValue"]!["value"]!.GetValue<string>().Should().Be("11223344-5566-7788-99aa-bbccddeeff00");
            filters[7]["term"]!["status"]!["value"]!.GetValue<long>().Should().Be(2L);
            filters[8]["term"]!["bigFlags"]!["value"]!.GetValue<double>().Should().Be((double)(ulong)BigEnum.HighBit);
        }
        finally
        {
            CultureInfo.CurrentCulture = previousCulture;
            CultureInfo.CurrentUICulture = previousUiCulture;
        }
    }

    [Test]
    public void Groups_Composition_And_Custom_HandleField_Produce_Flat_BoolQuery()
    {
        using var provider = BuildProvider(cfg =>
        {
            cfg.AddSpecification<BehaviorSpec>();
            cfg.AddSpecification<MixedGroupSpec>();
            cfg.AddSpecification<LeftCompositionSpec>();
            cfg.AddSpecification<RightCompositionSpec>();
            cfg.AddSpecification<CustomRawTermSpec>();
        });

        var spec = provider.GetRequiredService<BehaviorSpec>();

        // Empty OrGroup -> match_all
        ParseQuery(spec.CreateFilterQuery(new BehaviorFilter())).ContainsKey("match_all").Should().BeTrue();

        // All non-scored OrGroup -> wrapped in bool.filter -> bool.should + minimum_should_match: 1
        var orUnscoredJson = ParseQuery(spec.CreateFilterQuery(new BehaviorFilter
        {
            NameOrSecondary = "abc",
        }));
        var orUnscoredBool = orUnscoredJson["bool"]!.AsObject();
        orUnscoredBool.ContainsKey("must").Should().BeFalse();
        var orFilterClause = AsClauses(orUnscoredBool["filter"]).Should().ContainSingle().Subject;
        var innerOr = orFilterClause["bool"]!.AsObject();
        innerOr["minimum_should_match"]!.GetValue<int>().Should().Be(1);
        var shouldBranches = AsClauses(innerOr["should"]);
        shouldBranches.Should().HaveCount(2);
        shouldBranches[0]["term"]!["firstName"]!["value"]!.GetValue<string>().Should().Be("abc");
        shouldBranches[1]["term"]!["secondaryName"]!["value"]!.GetValue<string>().Should().Be("abc");

        // Mixed scored/non-scored OrGroup combined with non-scored filter -> OrGroup in bool.must
        var mixedSpec = provider.GetRequiredService<MixedGroupSpec>();
        var mixedOrJson = ParseQuery(mixedSpec.CreateFilterQuery(new MixedGroupFilter
        {
            Id = 10,
            Search = "xyz",
        }));
        var mixedBool = mixedOrJson["bool"]!.AsObject();
        var mixedMust = AsClauses(mixedBool["must"]).Should().ContainSingle().Subject;
        var mixedShouldBool = mixedMust["bool"]!.AsObject();
        mixedShouldBool["minimum_should_match"]!.GetValue<int>().Should().Be(1);
        var mixedBranches = AsClauses(mixedShouldBool["should"]);
        mixedBranches.Should().HaveCount(2);
        mixedBranches[0]["term"]!["scoredName"]!["value"]!.GetValue<string>().Should().Be("xyz");
        mixedBranches[1]["term"]!["unscoredName"]!["value"]!.GetValue<string>().Should().Be("xyz");

        var mixedFilter = AsClauses(mixedBool["filter"]).Should().ContainSingle().Subject;
        mixedFilter["term"]!["id"]!["value"]!.GetValue<int>().Should().Be(10);

        // AndGroup -> flattened into bool.filter
        var andGroupJson = ParseQuery(spec.CreateFilterQuery(new BehaviorFilter
        {
            ScoreBand = 50,
        }));
        var andGroupBool = andGroupJson["bool"]!.AsObject();
        andGroupBool.ContainsKey("must").Should().BeFalse();
        var andGroupFilters = AsClauses(andGroupBool["filter"]);
        andGroupFilters.Should().HaveCount(2);
        andGroupFilters[0]["term"]!["scoreA"]!["value"]!.GetValue<int>().Should().Be(50);
        andGroupFilters[1]["term"]!["scoreB"]!["value"]!.GetValue<int>().Should().Be(50);

        // SpecificationCompositionExtensions.And / .Or
        var leftSpec = provider.GetRequiredService<LeftCompositionSpec>();
        var rightSpec = provider.GetRequiredService<RightCompositionSpec>();
        var compFilter = new BehaviorFilter { Id = 1, FirstName = "Alice" };

        var composedAndJson = ParseQuery(leftSpec.And(rightSpec, compFilter));
        var composedAndBool = composedAndJson["bool"]!.AsObject();
        composedAndBool.ContainsKey("must").Should().BeFalse();
        var composedAndFilters = AsClauses(composedAndBool["filter"]);
        composedAndFilters.Should().HaveCount(2);
        composedAndFilters[0]["term"]!["id"]!["value"]!.GetValue<int>().Should().Be(1);
        composedAndFilters[1]["term"]!["firstName"]!["value"]!.GetValue<string>().Should().Be("Alice");

        var composedOrJson = ParseQuery(leftSpec.Or(rightSpec, compFilter));
        var composedOrBool = composedOrJson["bool"]!.AsObject();
        composedOrBool.ContainsKey("must").Should().BeFalse();
        var composedOrInner = AsClauses(composedOrBool["filter"]).Should().ContainSingle().Subject["bool"]!.AsObject();
        composedOrInner["minimum_should_match"]!.GetValue<int>().Should().Be(1);
        var composedOrBranches = AsClauses(composedOrInner["should"]);
        composedOrBranches.Should().HaveCount(2);
        composedOrBranches[0]["term"]!["id"]!["value"]!.GetValue<int>().Should().Be(1);
        composedOrBranches[1]["term"]!["firstName"]!["value"]!.GetValue<string>().Should().Be("Alice");

        // Custom HandleField returning raw TermQuery mixed with auto-handled filter fields -> single flat BoolQuery
        var customSpec = provider.GetRequiredService<CustomRawTermSpec>();
        var customJson = ParseQuery(customSpec.CreateFilterQuery(new CustomRawFilter
        {
            Id = 7,
            RawCode = "RAW-1",
        }));
        var customBool = customJson["bool"]!.AsObject();
        var customMust = AsClauses(customBool["must"]).Should().ContainSingle().Subject;
        customMust["term"]!["rawCode"]!["value"]!.GetValue<string>().Should().Be("RAW-1");
        var customFilter = AsClauses(customBool["filter"]).Should().ContainSingle().Subject;
        customFilter["term"]!["id"]!["value"]!.GetValue<int>().Should().Be(7);
    }

    [Test]
    public void Obsolete_IOptions_Constructor_Resolves_Through_AddElasticSpecification_And_Propagates_Flags()
    {
        var strictServices = new ServiceCollection();
        strictServices.AddLogging(c => c.AddDebug());
        strictServices.AddElasticSpecification(
            cfg => cfg.AddSpecification<LegacyOptionsStrictSpec>(),
            cfg => cfg.DisablePropertyAutoHandling = true);

        using var strictProvider = strictServices.BuildServiceProvider();
        var strictSpec = strictProvider.GetRequiredService<LegacyOptionsStrictSpec>();
        var viaInterface = strictProvider.GetRequiredService<ISpecification>();
        ReferenceEquals(viaInterface, strictSpec).Should().BeTrue();

        var throwAct = () => strictSpec.CreateFilterQuery(new LegacyOptionsFilter { Id = 1 });
        throwAct.Should().Throw<InvalidOperationException>()
            .Which.Message.Should().Contain(nameof(LegacyOptionsFilter.Id));

        var handledServices = new ServiceCollection();
        handledServices.AddLogging(c => c.AddDebug());
        handledServices.AddElasticSpecification(
            cfg => cfg.AddSpecification<LegacyOptionsHandledSpec>(),
            cfg => cfg.DisablePropertyAutoHandling = true);

        using var handledProvider = handledServices.BuildServiceProvider();
        var handledSpec = handledProvider.GetRequiredService<LegacyOptionsHandledSpec>();

        var query = handledSpec.CreateFilterQuery(new LegacyOptionsFilter { Id = 4 });
        var filters = AsClauses(ParseQuery(query)["bool"]!["filter"]).Should().ContainSingle().Subject;
        filters["term"]!["id"]!["value"]!.GetValue<int>().Should().Be(4);

        var invalidServices = new ServiceCollection();
        invalidServices.AddLogging();
        var invalidAct = () => invalidServices.AddElasticSpecification(cfg => cfg.AddSpecification<string>());
        invalidAct.Should().Throw<ArgumentException>();
    }

    [Test]
    public void DebugLog_Guard_Skips_Serialization_And_Log_When_Debug_Disabled()
    {
        var spyDisabled = new SpyLoggerFactory(debugEnabled: false);
        var disabledServices = new ServiceCollection();
        disabledServices.AddSingleton<ILoggerFactory>(spyDisabled);
        disabledServices.AddLogging();
        disabledServices.AddElasticSpecification(cfg => cfg.AddSpecification<BehaviorSpec>());

        using var disabledProvider = disabledServices.BuildServiceProvider();
        var disabledSpec = disabledProvider.GetRequiredService<BehaviorSpec>();

        _ = disabledSpec.CreateFilterQuery(new BehaviorFilter
        {
            Id = 1,
            IdArray = [2, 3],
            BoolCheck = new BoolFilter { IsNull = true },
            SecondaryBoolCheck = new BoolFilter { IsNotNull = true, Value = true },
        });

        spyDisabled.LogCalls.Should().BeEmpty("LogLevel.Debug is disabled so no handler may invoke Log");
        spyDisabled.DebugChecks.Should().BeGreaterThanOrEqualTo(4);

        var spyEnabled = new SpyLoggerFactory(debugEnabled: true);
        var enabledServices = new ServiceCollection();
        enabledServices.AddSingleton<ILoggerFactory>(spyEnabled);
        enabledServices.AddLogging(b => b.SetMinimumLevel(LogLevel.Debug));
        enabledServices.AddElasticSpecification(cfg => cfg.AddSpecification<BehaviorSpec>());

        using var enabledProvider = enabledServices.BuildServiceProvider();
        var enabledSpec = enabledProvider.GetRequiredService<BehaviorSpec>();

        _ = enabledSpec.CreateFilterQuery(new BehaviorFilter
        {
            Id = 1,
            IdArray = [2, 3],
            BoolCheck = new BoolFilter { IsNull = true },
            SecondaryBoolCheck = new BoolFilter { IsNotNull = true, Value = true },
        });

        spyEnabled.LogCalls.Should().HaveCountGreaterThanOrEqualTo(4);
    }

    [Test]
    public void Concurrent_FirstTime_CreateFilterQuery_Across_32_Threads_Produces_Identical_Json()
    {
        using var provider = BuildProvider(cfg => cfg.AddSpecification<BehaviorSpec>());
        var spec = provider.GetRequiredService<BehaviorSpec>();

        var filter = new BehaviorFilter
        {
            Id = 7,
            FirstName = "Alice",
            IdArray = [10, 20],
            BoolCheck = new BoolFilter { Value = true, IsNotNull = true },
            NameOrSecondary = "match",
        };

        const int threadCount = 32;
        using var barrier = new Barrier(threadCount);
        var exceptions = new ConcurrentBag<Exception>();
        var results = new string[threadCount];

        Parallel.For(0, threadCount, index =>
        {
            try
            {
                barrier.SignalAndWait();
                results[index] = spec.CreateFilterQuery(filter).ToPrettyString();
            }
            catch (Exception ex)
            {
                exceptions.Add(ex);
            }
        });

        exceptions.Should().BeEmpty();
        results.Distinct(StringComparer.Ordinal).Should().ContainSingle();
    }

    [Test]
    public void NullableFilterHandler_Combined_With_Range_List_And_String_ShortCircuits_IsNull_And_Preserves_IsNotNull()
    {
        using var provider = BuildProvider(cfg => cfg.AddSpecification<RichBehaviorSpec>());
        var spec = provider.GetRequiredService<RichBehaviorSpec>();

        // IsNull = true short-circuits RangeFilter even when Start/End are populated
        var rangeNullBool = ParseQuery(spec.CreateFilterQuery(new RichBehaviorFilter
        {
            NullableIntRange = new RangeFilter<int> { Start = 1, End = 5, IsNull = true },
        }))["bool"]!.AsObject();
        rangeNullBool.ContainsKey("filter").Should().BeFalse();
        rangeNullBool.ContainsKey("must").Should().BeFalse();
        AsClauses(rangeNullBool["must_not"]).Should().ContainSingle()
            .Which["exists"]!["field"]!.GetValue<string>().Should().Be("nullableInt");

        // IsNull = true short-circuits ListFilter even when Values are populated
        var listNullBool = ParseQuery(spec.CreateFilterQuery(new RichBehaviorFilter
        {
            NullableIntList = new ListFilter<int>(1, 2) { IsNull = true },
        }))["bool"]!.AsObject();
        listNullBool.ContainsKey("filter").Should().BeFalse();
        listNullBool.ContainsKey("must").Should().BeFalse();
        AsClauses(listNullBool["must_not"]).Should().ContainSingle()
            .Which["exists"]!["field"]!.GetValue<string>().Should().Be("nullableInt");

        // IsNull = true short-circuits StringFilter even when Value is populated
        var stringNullBool = ParseQuery(spec.CreateFilterQuery(new RichBehaviorFilter
        {
            KeywordText = new StringFilter("abc") { Contains = true, IsNull = true },
        }))["bool"]!.AsObject();
        stringNullBool.ContainsKey("filter").Should().BeFalse();
        stringNullBool.ContainsKey("must").Should().BeFalse();
        AsClauses(stringNullBool["must_not"]).Should().ContainSingle()
            .Which["exists"]!["field"]!.GetValue<string>().Should().Be("keywordText");

        // IsNotNull = true + RangeFilter { Start = 1, End = 5 } -> BOTH exists AND range in flat bool.filter
        var rangeNotNullBool = ParseQuery(spec.CreateFilterQuery(new RichBehaviorFilter
        {
            NullableIntRange = new RangeFilter<int> { Start = 1, End = 5, IsNotNull = true },
        }))["bool"]!.AsObject();
        rangeNotNullBool.ContainsKey("must").Should().BeFalse();
        rangeNotNullBool.ContainsKey("must_not").Should().BeFalse();
        var rangeFilters = AsClauses(rangeNotNullBool["filter"]);
        rangeFilters.Should().HaveCount(2);
        rangeFilters[0]["exists"]!["field"]!.GetValue<string>().Should().Be("nullableInt");
        rangeFilters[1]["range"]!["nullableInt"]!["gte"]!.GetValue<int>().Should().Be(1);
        rangeFilters[1]["range"]!["nullableInt"]!["lte"]!.GetValue<int>().Should().Be(5);

        // IsNotNull = true + ListFilter { Values = null } -> ONLY exists in bool.filter (no match_none / empty terms)
        var listNotNullEmptyBool = ParseQuery(spec.CreateFilterQuery(new RichBehaviorFilter
        {
            NullableIntList = new ListFilter<int> { Values = null, IsNotNull = true },
        }))["bool"]!.AsObject();
        listNotNullEmptyBool.ContainsKey("must").Should().BeFalse();
        listNotNullEmptyBool.ContainsKey("must_not").Should().BeFalse();
        AsClauses(listNotNullEmptyBool["filter"]).Should().ContainSingle()
            .Which["exists"]!["field"]!.GetValue<string>().Should().Be("nullableInt");

        // IsNotNull = true + StringFilter("abc") { Contains = true } -> BOTH exists AND wildcard in flat bool.filter
        var stringNotNullBool = ParseQuery(spec.CreateFilterQuery(new RichBehaviorFilter
        {
            KeywordText = new StringFilter("abc") { Contains = true, IsNotNull = true },
        }))["bool"]!.AsObject();
        var stringFilters = AsClauses(stringNotNullBool["filter"]);
        stringFilters.Should().HaveCount(2);
        stringFilters[0]["exists"]!["field"]!.GetValue<string>().Should().Be("keywordText");
        stringFilters[1]["wildcard"]!["keywordText"]!["value"]!.GetValue<string>().Should().Be("*abc*");
    }

    [Test]
    public void ListFilterHandler_Handles_Values_Single_Inverted_Null_Empty_And_NullableModelProp()
    {
        using var provider = BuildProvider(cfg => cfg.AddSpecification<RichBehaviorSpec>());
        var spec = provider.GetRequiredService<RichBehaviorSpec>();

        // Values = [1, 2, 3] -> terms in bool.filter
        var multiBool = ParseQuery(spec.CreateFilterQuery(new RichBehaviorFilter
        {
            IntList = new ListFilter<int>(1, 2, 3),
        }))["bool"]!.AsObject();
        multiBool.ContainsKey("must").Should().BeFalse();
        var multiClause = AsClauses(multiBool["filter"]).Should().ContainSingle().Subject;
        multiClause["terms"]!["intList"]!.AsArray().Select(n => n!.GetValue<int>()).Should().Equal(1, 2, 3);

        // Values = [1] -> term in bool.filter
        var singleBool = ParseQuery(spec.CreateFilterQuery(new RichBehaviorFilter
        {
            IntList = new ListFilter<int>(1),
        }))["bool"]!.AsObject();
        var singleClause = AsClauses(singleBool["filter"]).Should().ContainSingle().Subject;
        singleClause["term"]!["intList"]!["value"]!.GetValue<int>().Should().Be(1);

        // IsInverted = true on multi-item -> terms in bool.must_not (no boost)
        var invertedBool = ParseQuery(spec.CreateFilterQuery(new RichBehaviorFilter
        {
            ScoredBoostedList = new ListFilter<int>(10, 20) { IsInverted = true },
        }))["bool"]!.AsObject();
        invertedBool.ContainsKey("filter").Should().BeFalse();
        invertedBool.ContainsKey("must").Should().BeFalse();
        var invertedClause = AsClauses(invertedBool["must_not"]).Should().ContainSingle().Subject;
        invertedClause["terms"]!["scoredBoostedList"]!.AsArray().Select(n => n!.GetValue<int>()).Should().Equal(10, 20);
        invertedClause["terms"]!.AsObject().ContainsKey("boost").Should().BeFalse();

        // IsInverted = true on single-item boosted/scored field -> term in bool.must_not without boost
        var invertedSingleBool = ParseQuery(spec.CreateFilterQuery(new RichBehaviorFilter
        {
            ScoredBoostedList = new ListFilter<int>(10) { IsInverted = true },
        }))["bool"]!.AsObject();
        var invertedSingleClause = AsClauses(invertedSingleBool["must_not"]).Should().ContainSingle().Subject;
        invertedSingleClause["term"]!["scoredBoostedList"]!["value"]!.GetValue<int>().Should().Be(10);
        invertedSingleClause["term"]!["scoredBoostedList"]!.AsObject().ContainsKey("boost").Should().BeFalse();

        // Values == null -> match_all
        var nullListJson = ParseQuery(spec.CreateFilterQuery(new RichBehaviorFilter
        {
            IntList = new ListFilter<int>(),
        }));
        nullListJson.ContainsKey("match_all").Should().BeTrue();

        // Values = [] -> match_none in bool.filter
        var emptyListBool = ParseQuery(spec.CreateFilterQuery(new RichBehaviorFilter
        {
            IntList = new ListFilter<int>(Array.Empty<int>()),
        }))["bool"]!.AsObject();
        AsClauses(emptyListBool["filter"]).Should().ContainSingle()
            .Which.AsObject().ContainsKey("match_none").Should().BeTrue();

        // Values = [] + IsInverted = true -> match_all alone, and no-op when combined
        var emptyInvertedJson = ParseQuery(spec.CreateFilterQuery(new RichBehaviorFilter
        {
            IntList = new ListFilter<int>(Array.Empty<int>()) { IsInverted = true },
        }));
        emptyInvertedJson.ContainsKey("match_all").Should().BeTrue();

        var emptyInvertedCombinedBool = ParseQuery(spec.CreateFilterQuery(new RichBehaviorFilter
        {
            Id = 5,
            IntList = new ListFilter<int>(Array.Empty<int>()) { IsInverted = true },
        }))["bool"]!.AsObject();
        AsClauses(emptyInvertedCombinedBool["filter"]).Should().ContainSingle()
            .Which["term"]!["id"]!["value"]!.GetValue<int>().Should().Be(5);

        // ListFilter<int> on int? model property works cleanly
        var nullablePropBool = ParseQuery(spec.CreateFilterQuery(new RichBehaviorFilter
        {
            NullableIntList = new ListFilter<int>(4, 5),
        }))["bool"]!.AsObject();
        AsClauses(nullablePropBool["filter"]).Should().ContainSingle()
            .Which["terms"]!["nullableInt"]!.AsArray().Select(n => n!.GetValue<int>()).Should().Equal(4, 5);
    }

    [Test]
    public void StringFilterHandler_Handles_Keyword_FullText_WildcardEscaping_Inverted_Empty_And_OrGroup()
    {
        using var provider = BuildProvider(cfg => cfg.AddSpecification<RichBehaviorSpec>());
        var spec = provider.GetRequiredService<RichBehaviorSpec>();

        // Keyword field: Equal -> term, Contains -> wildcard *val*, StartsWith -> val*, EndsWith -> *val
        var kwEqual = AsClauses(ParseQuery(spec.CreateFilterQuery(new RichBehaviorFilter
        {
            KeywordText = new StringFilter("alpha"),
        }))["bool"]!["filter"]).Should().ContainSingle().Subject;
        kwEqual["term"]!["keywordText"]!["value"]!.GetValue<string>().Should().Be("alpha");

        var kwContains = AsClauses(ParseQuery(spec.CreateFilterQuery(new RichBehaviorFilter
        {
            KeywordText = new StringFilter("alpha") { Contains = true },
        }))["bool"]!["filter"]).Should().ContainSingle().Subject;
        kwContains["wildcard"]!["keywordText"]!["value"]!.GetValue<string>().Should().Be("*alpha*");

        var kwStarts = AsClauses(ParseQuery(spec.CreateFilterQuery(new RichBehaviorFilter
        {
            KeywordText = new StringFilter("alpha") { StartsWith = true },
        }))["bool"]!["filter"]).Should().ContainSingle().Subject;
        kwStarts["wildcard"]!["keywordText"]!["value"]!.GetValue<string>().Should().Be("alpha*");

        var kwEnds = AsClauses(ParseQuery(spec.CreateFilterQuery(new RichBehaviorFilter
        {
            KeywordText = new StringFilter("alpha") { EndsWith = true },
        }))["bool"]!["filter"]).Should().ContainSingle().Subject;
        kwEnds["wildcard"]!["keywordText"]!["value"]!.GetValue<string>().Should().Be("*alpha");

        // Wildcard escaping: \, *, ?
        var escapedContains = AsClauses(ParseQuery(spec.CreateFilterQuery(new RichBehaviorFilter
        {
            KeywordText = new StringFilter(@"a*b?c\d") { Contains = true },
        }))["bool"]!["filter"]).Should().ContainSingle().Subject;
        escapedContains["wildcard"]!["keywordText"]!["value"]!.GetValue<string>().Should().Be(@"*a\*b\?c\\d*");

        var escapedStarts = AsClauses(ParseQuery(spec.CreateFilterQuery(new RichBehaviorFilter
        {
            KeywordText = new StringFilter(@"a*b?c\d") { StartsWith = true },
        }))["bool"]!["filter"]).Should().ContainSingle().Subject;
        escapedStarts["wildcard"]!["keywordText"]!["value"]!.GetValue<string>().Should().Be(@"a\*b\?c\\d*");

        var escapedEnds = AsClauses(ParseQuery(spec.CreateFilterQuery(new RichBehaviorFilter
        {
            KeywordText = new StringFilter(@"a*b?c\d") { EndsWith = true },
        }))["bool"]!["filter"]).Should().ContainSingle().Subject;
        escapedEnds["wildcard"]!["keywordText"]!["value"]!.GetValue<string>().Should().Be(@"*a\*b\?c\\d");

        // Full-text field (isFullText: true, boost: 3f) combined with Id = 1 -> bool.must with boost: 3
        var ftEqualBool = ParseQuery(spec.CreateFilterQuery(new RichBehaviorFilter
        {
            Id = 1,
            Title = new StringFilter("quick fox"),
        }))["bool"]!.AsObject();
        AsClauses(ftEqualBool["filter"]).Should().ContainSingle();
        var ftEqualMust = AsClauses(ftEqualBool["must"]).Should().ContainSingle().Subject;
        ftEqualMust["match_phrase"]!["title"]!["query"]!.GetValue<string>().Should().Be("quick fox");
        ftEqualMust["match_phrase"]!["title"]!["boost"]!.GetValue<double>().Should().BeApproximately(3.0d, 1e-6);

        var ftContainsBool = ParseQuery(spec.CreateFilterQuery(new RichBehaviorFilter
        {
            Id = 1,
            Title = new StringFilter("quick") { Contains = true },
        }))["bool"]!.AsObject();
        var ftContainsMust = AsClauses(ftContainsBool["must"]).Should().ContainSingle().Subject;
        ftContainsMust["match"]!["title"]!["query"]!.GetValue<string>().Should().Be("quick");
        ftContainsMust["match"]!["title"]!["boost"]!.GetValue<double>().Should().BeApproximately(3.0d, 1e-6);

        var ftStartsBool = ParseQuery(spec.CreateFilterQuery(new RichBehaviorFilter
        {
            Id = 1,
            Title = new StringFilter("qui") { StartsWith = true },
        }))["bool"]!.AsObject();
        var ftStartsMust = AsClauses(ftStartsBool["must"]).Should().ContainSingle().Subject;
        ftStartsMust["wildcard"]!["title"]!["value"]!.GetValue<string>().Should().Be("qui*");
        ftStartsMust["wildcard"]!["title"]!["boost"]!.GetValue<double>().Should().BeApproximately(3.0d, 1e-6);

        var ftEndsBool = ParseQuery(spec.CreateFilterQuery(new RichBehaviorFilter
        {
            Id = 1,
            Title = new StringFilter("ick") { EndsWith = true },
        }))["bool"]!.AsObject();
        var ftEndsMust = AsClauses(ftEndsBool["must"]).Should().ContainSingle().Subject;
        ftEndsMust["wildcard"]!["title"]!["value"]!.GetValue<string>().Should().Be("*ick");
        ftEndsMust["wildcard"]!["title"]!["boost"]!.GetValue<double>().Should().BeApproximately(3.0d, 1e-6);

        // IsInverted = true -> bool.must_not (no boost even on boosted full-text field)
        var kwInvertedBool = ParseQuery(spec.CreateFilterQuery(new RichBehaviorFilter
        {
            KeywordText = new StringFilter("alpha") { Contains = true, IsInverted = true },
        }))["bool"]!.AsObject();
        kwInvertedBool.ContainsKey("filter").Should().BeFalse();
        kwInvertedBool.ContainsKey("must").Should().BeFalse();
        AsClauses(kwInvertedBool["must_not"]).Should().ContainSingle()
            .Which["wildcard"]!["keywordText"]!["value"]!.GetValue<string>().Should().Be("*alpha*");

        var ftInvertedBool = ParseQuery(spec.CreateFilterQuery(new RichBehaviorFilter
        {
            Title = new StringFilter("quick") { Contains = true, IsInverted = true },
        }))["bool"]!.AsObject();
        ftInvertedBool.ContainsKey("must").Should().BeFalse();
        var ftInvertedMustNot = AsClauses(ftInvertedBool["must_not"]).Should().ContainSingle().Subject;
        ftInvertedMustNot["match"]!["title"]!["query"]!.GetValue<string>().Should().Be("quick");
        ftInvertedMustNot["match"]!["title"]!.AsObject().ContainsKey("boost").Should().BeFalse();

        // Empty / null StringFilter -> match_all
        ParseQuery(spec.CreateFilterQuery(new RichBehaviorFilter
        {
            KeywordText = new StringFilter(string.Empty),
        })).ContainsKey("match_all").Should().BeTrue();
        ParseQuery(spec.CreateFilterQuery(new RichBehaviorFilter
        {
            KeywordText = new StringFilter(),
        })).ContainsKey("match_all").Should().BeTrue();

        // OrGroup<StringFilter, string> with Title (isFullText: true, boost: 3f) + Code (keyword)
        var orGroupBool = ParseQuery(spec.CreateFilterQuery(new RichBehaviorFilter
        {
            Id = 1,
            TitleOrCode = new StringFilter("search"),
        }))["bool"]!.AsObject();
        AsClauses(orGroupBool["filter"]).Should().ContainSingle()
            .Which["term"]!["id"]!["value"]!.GetValue<int>().Should().Be(1);
        var orMust = AsClauses(orGroupBool["must"]).Should().ContainSingle().Subject;
        var orShouldBool = orMust["bool"]!.AsObject();
        orShouldBool["minimum_should_match"]!.GetValue<int>().Should().Be(1);
        var orBranches = AsClauses(orShouldBool["should"]);
        orBranches.Should().HaveCount(2);
        orBranches[0]["match_phrase"]!["title"]!["query"]!.GetValue<string>().Should().Be("search");
        orBranches[0]["match_phrase"]!["title"]!["boost"]!.GetValue<double>().Should().BeApproximately(3.0d, 1e-6);
        orBranches[1]["term"]!["code"]!["value"]!.GetValue<string>().Should().Be("search");
        orBranches[1]["term"]!["code"]!.AsObject().ContainsKey("boost").Should().BeFalse();
    }

    [Test]
    public void RangeFilterHandler_Handles_Numeric_InvariantCulture_Dates_Exclusive_UseStartAsEquals_And_Nullable()
    {
        var previousCulture = CultureInfo.CurrentCulture;
        var previousUiCulture = CultureInfo.CurrentUICulture;

        try
        {
            var ruCulture = new CultureInfo("ru-RU");
            CultureInfo.CurrentCulture = ruCulture;
            CultureInfo.CurrentUICulture = ruCulture;

            using var provider = BuildProvider(cfg => cfg.AddSpecification<RichBehaviorSpec>());
            var spec = provider.GetRequiredService<RichBehaviorSpec>();

            // int inclusive
            var intInc = AsClauses(ParseQuery(spec.CreateFilterQuery(new RichBehaviorFilter
            {
                IntRange = new RangeFilter<int> { Start = 1, End = 10 },
            }))["bool"]!["filter"]).Should().ContainSingle().Subject["range"]!["intRange"]!.AsObject();
            intInc["gte"]!.GetValue<int>().Should().Be(1);
            intInc["lte"]!.GetValue<int>().Should().Be(10);

            // int exclusive
            var intExc = AsClauses(ParseQuery(spec.CreateFilterQuery(new RichBehaviorFilter
            {
                IntRange = new RangeFilter<int> { Start = 1, End = 10, IsExclusive = true },
            }))["bool"]!["filter"]).Should().ContainSingle().Subject["range"]!["intRange"]!.AsObject();
            intExc["gt"]!.GetValue<int>().Should().Be(1);
            intExc["lt"]!.GetValue<int>().Should().Be(10);
            intExc.ContainsKey("gte").Should().BeFalse();
            intExc.ContainsKey("lte").Should().BeFalse();

            // decimal inclusive & exclusive under ru-RU
            var decInc = AsClauses(ParseQuery(spec.CreateFilterQuery(new RichBehaviorFilter
            {
                DecimalRange = new RangeFilter<decimal> { Start = 12.34m, End = 56.78m },
            }))["bool"]!["filter"]).Should().ContainSingle().Subject["range"]!["decimalRange"]!.AsObject();
            decInc["gte"]!.GetValue<double>().Should().BeApproximately(12.34d, 1e-6);
            decInc["lte"]!.GetValue<double>().Should().BeApproximately(56.78d, 1e-6);

            var decExc = AsClauses(ParseQuery(spec.CreateFilterQuery(new RichBehaviorFilter
            {
                DecimalRange = new RangeFilter<decimal> { Start = 12.34m, End = 56.78m, IsExclusive = true },
            }))["bool"]!["filter"]).Should().ContainSingle().Subject["range"]!["decimalRange"]!.AsObject();
            decExc["gt"]!.GetValue<double>().Should().BeApproximately(12.34d, 1e-6);
            decExc["lt"]!.GetValue<double>().Should().BeApproximately(56.78d, 1e-6);

            // Start-only and End-only
            var startOnly = AsClauses(ParseQuery(spec.CreateFilterQuery(new RichBehaviorFilter
            {
                IntRange = new RangeFilter<int> { Start = 5 },
            }))["bool"]!["filter"]).Should().ContainSingle().Subject["range"]!["intRange"]!.AsObject();
            startOnly["gte"]!.GetValue<int>().Should().Be(5);
            startOnly.ContainsKey("lte").Should().BeFalse();

            var endOnly = AsClauses(ParseQuery(spec.CreateFilterQuery(new RichBehaviorFilter
            {
                IntRange = new RangeFilter<int> { End = 25 },
            }))["bool"]!["filter"]).Should().ContainSingle().Subject["range"]!["intRange"]!.AsObject();
            endOnly["lte"]!.GetValue<int>().Should().Be(25);
            endOnly.ContainsKey("gte").Should().BeFalse();

            // UseStartAsEquals = true -> term
            var startAsEquals = AsClauses(ParseQuery(spec.CreateFilterQuery(new RichBehaviorFilter
            {
                IntRange = new RangeFilter<int> { Start = 4, End = 6, UseStartAsEquals = true },
            }))["bool"]!["filter"]).Should().ContainSingle().Subject;
            startAsEquals["term"]!["intRange"]!["value"]!.GetValue<int>().Should().Be(4);

            // UseStartAsEquals = true with Start = null, End = 5 -> lte: 5 (no crash)
            var startAsEqualsNullStart = AsClauses(ParseQuery(spec.CreateFilterQuery(new RichBehaviorFilter
            {
                IntRange = new RangeFilter<int> { Start = null, End = 5, UseStartAsEquals = true },
            }))["bool"]!["filter"]).Should().ContainSingle().Subject["range"]!["intRange"]!.AsObject();
            startAsEqualsNullStart["lte"]!.GetValue<int>().Should().Be(5);
            startAsEqualsNullStart.ContainsKey("gte").Should().BeFalse();

            // Empty range -> match_all
            ParseQuery(spec.CreateFilterQuery(new RichBehaviorFilter
            {
                IntRange = new RangeFilter<int>(),
            })).ContainsKey("match_all").Should().BeTrue();
            ParseQuery(spec.CreateFilterQuery(new RichBehaviorFilter
            {
                IntRange = new RangeFilter<int> { UseStartAsEquals = true },
            })).ContainsKey("match_all").Should().BeTrue();

            // Dates: DateTime (inclusive & exclusive)
            var dtStart = new DateTime(2024, 5, 1, 8, 30, 0, DateTimeKind.Utc);
            var dtEnd = new DateTime(2024, 5, 31, 23, 59, 59, DateTimeKind.Utc);
            var dtRange = AsClauses(ParseQuery(spec.CreateFilterQuery(new RichBehaviorFilter
            {
                DateTimeRange = new RangeFilter<DateTime> { Start = dtStart, End = dtEnd },
            }))["bool"]!["filter"]).Should().ContainSingle().Subject["range"]!["dateTimeRange"]!.AsObject();
            DateTime.Parse(dtRange["gte"]!.GetValue<string>(), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind)
                .Should().Be(dtStart);
            DateTime.Parse(dtRange["lte"]!.GetValue<string>(), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind)
                .Should().Be(dtEnd);

            var dtRangeExc = AsClauses(ParseQuery(spec.CreateFilterQuery(new RichBehaviorFilter
            {
                DateTimeRange = new RangeFilter<DateTime> { Start = dtStart, End = dtEnd, IsExclusive = true },
            }))["bool"]!["filter"]).Should().ContainSingle().Subject["range"]!["dateTimeRange"]!.AsObject();
            DateTime.Parse(dtRangeExc["gt"]!.GetValue<string>(), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind)
                .Should().Be(dtStart);
            DateTime.Parse(dtRangeExc["lt"]!.GetValue<string>(), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind)
                .Should().Be(dtEnd);

            // Dates: DateTimeOffset preserves offset, IsExclusive -> gt/lt
            var dtoStart = new DateTimeOffset(2024, 5, 6, 7, 8, 9, TimeSpan.FromHours(3));
            var dtoEnd = new DateTimeOffset(2024, 5, 10, 11, 12, 13, TimeSpan.FromHours(3));
            var dtoRangeExc = AsClauses(ParseQuery(spec.CreateFilterQuery(new RichBehaviorFilter
            {
                DateTimeOffsetRange = new RangeFilter<DateTimeOffset>
                {
                    Start = dtoStart,
                    End = dtoEnd,
                    IsExclusive = true,
                },
            }))["bool"]!["filter"]).Should().ContainSingle().Subject["range"]!["dateTimeOffsetRange"]!.AsObject();
            dtoRangeExc["gt"]!.GetValue<string>().Should().Be("2024-05-06T07:08:09.0000000+03:00");
            dtoRangeExc["lt"]!.GetValue<string>().Should().Be("2024-05-10T11:12:13.0000000+03:00");

            // Dates: DateOnly ("yyyy-MM-dd")
            var dateOnlyRange = AsClauses(ParseQuery(spec.CreateFilterQuery(new RichBehaviorFilter
            {
                DateOnlyRange = new RangeFilter<DateOnly>
                {
                    Start = new DateOnly(2024, 5, 1),
                    End = new DateOnly(2024, 5, 31),
                },
            }))["bool"]!["filter"]).Should().ContainSingle().Subject["range"]!["dateOnlyRange"]!.AsObject();
            dateOnlyRange["gte"]!.GetValue<string>().Should().Be("2024-05-01");
            dateOnlyRange["lte"]!.GetValue<string>().Should().Be("2024-05-31");

            // RangeFilter<int> on int? model property
            var nullableRange = AsClauses(ParseQuery(spec.CreateFilterQuery(new RichBehaviorFilter
            {
                NullableIntRange = new RangeFilter<int> { Start = 2, End = 10 },
            }))["bool"]!["filter"]).Should().ContainSingle().Subject["range"]!["nullableInt"]!.AsObject();
            nullableRange["gte"]!.GetValue<int>().Should().Be(2);
            nullableRange["lte"]!.GetValue<int>().Should().Be(10);

            // Scored/boosted range -> bool.must with boost
            var scoredRangeBool = ParseQuery(spec.CreateFilterQuery(new RichBehaviorFilter
            {
                Id = 1,
                ScoredRange = new RangeFilter<int> { Start = 10, End = 20 },
            }))["bool"]!.AsObject();
            var scoredMust = AsClauses(scoredRangeBool["must"]).Should().ContainSingle().Subject;
            scoredMust["range"]!["scoredRange"]!["gte"]!.GetValue<int>().Should().Be(10);
            scoredMust["range"]!["scoredRange"]!["lte"]!.GetValue<int>().Should().Be(20);
            scoredMust["range"]!["scoredRange"]!["boost"]!.GetValue<double>().Should().BeApproximately(2.5d, 1e-6);
        }
        finally
        {
            CultureInfo.CurrentCulture = previousCulture;
            CultureInfo.CurrentUICulture = previousUiCulture;
        }
    }

    [Test]
    public void DebugLog_Guard_Skips_Serialization_And_Log_When_Debug_Disabled_For_All_Seven_Handlers()
    {
        var spyDisabled = new SpyLoggerFactory(debugEnabled: false);
        var disabledServices = new ServiceCollection();
        disabledServices.AddSingleton<ILoggerFactory>(spyDisabled);
        disabledServices.AddLogging();
        disabledServices.AddElasticSpecification(cfg => cfg.AddSpecification<RichBehaviorSpec>());

        using var disabledProvider = disabledServices.BuildServiceProvider();
        var disabledSpec = disabledProvider.GetRequiredService<RichBehaviorSpec>();

        var richFilter = new RichBehaviorFilter
        {
            Id = 1,
            IdArray = [2, 3],
            BoolCheck = new BoolFilter { IsNull = true },
            SecondaryBoolCheck = new BoolFilter { Value = true },
            IntList = new ListFilter<int>(4, 5),
            KeywordText = new StringFilter("alpha") { Contains = true },
            IntRange = new RangeFilter<int> { Start = 10, End = 20 },
        };

        _ = disabledSpec.CreateFilterQuery(richFilter);

        spyDisabled.LogCalls.Should().BeEmpty("LogLevel.Debug is disabled so no handler may invoke Log");
        spyDisabled.DebugChecks.Should().BeGreaterThanOrEqualTo(7);

        var spyEnabled = new SpyLoggerFactory(debugEnabled: true);
        var enabledServices = new ServiceCollection();
        enabledServices.AddSingleton<ILoggerFactory>(spyEnabled);
        enabledServices.AddLogging(b => b.SetMinimumLevel(LogLevel.Debug));
        enabledServices.AddElasticSpecification(cfg => cfg.AddSpecification<RichBehaviorSpec>());

        using var enabledProvider = enabledServices.BuildServiceProvider();
        var enabledSpec = enabledProvider.GetRequiredService<RichBehaviorSpec>();

        _ = enabledSpec.CreateFilterQuery(richFilter);

        spyEnabled.LogCalls.Should().HaveCountGreaterThanOrEqualTo(7);
    }

    [Test]
    public void Concurrent_FirstTime_CreateFilterQuery_AllSevenHandlers_Across_32_Threads_Produces_Identical_Json()
    {
        using var provider = BuildProvider(cfg => cfg.AddSpecification<RichBehaviorSpec>());
        var spec = provider.GetRequiredService<RichBehaviorSpec>();

        var filter = new RichBehaviorFilter
        {
            Id = 7,
            IdArray = [10, 20],
            BoolCheck = new BoolFilter { IsNull = true },
            SecondaryBoolCheck = new BoolFilter { Value = true, IsNotNull = true },
            IntList = new ListFilter<int>(1, 2, 3),
            KeywordText = new StringFilter("abc*?") { Contains = true },
            Title = new StringFilter("hello world"),
            IntRange = new RangeFilter<int> { Start = 1, End = 100, IsExclusive = true },
            DateOnlyRange = new RangeFilter<DateOnly>
            {
                Start = new DateOnly(2024, 1, 1),
                End = new DateOnly(2024, 12, 31),
            },
            TitleOrCode = new StringFilter("match"),
        };

        const int threadCount = 32;
        using var barrier = new Barrier(threadCount);
        var exceptions = new ConcurrentBag<Exception>();
        var results = new string[threadCount];

        Parallel.For(0, threadCount, index =>
        {
            try
            {
                barrier.SignalAndWait();
                results[index] = spec.CreateFilterQuery(filter).ToPrettyString();
            }
            catch (Exception ex)
            {
                exceptions.Add(ex);
            }
        });

        exceptions.Should().BeEmpty();
        results.Distinct(StringComparer.Ordinal).Should().ContainSingle();
    }

    [Test]
    public void Array_And_Collection_Model_Fields_Support_Constant_String_List_Enumerable_And_Range_Filters()
    {
        using var provider = BuildProvider(cfg => cfg.AddSpecification<ArrayModelSpec>());
        var spec = provider.GetRequiredService<ArrayModelSpec>();

        var query = spec.CreateFilterQuery(new ArrayModelFilter
        {
            Tag = "sale",
            TagSearch = new StringFilter("pro") { Contains = true },
            CategoryIds = new ListFilter<int>(1, 2),
            CategoryArray = [3, 4],
            ScoreRange = new RangeFilter<int> { Start = 10, End = 20 },
        });

        var filters = AsClauses(ParseQuery(query)["bool"]!["filter"]);
        filters.Should().HaveCount(5);
        filters[0]["term"]!["tags"]!["value"]!.GetValue<string>().Should().Be("sale");
        filters[1]["wildcard"]!["tags"]!["value"]!.GetValue<string>().Should().Be("*pro*");
        filters[2]["terms"]!["categoryIds"]!.AsArray().Select(n => n!.GetValue<int>()).Should().Equal(1, 2);
        filters[3]["terms"]!["categoryIds"]!.AsArray().Select(n => n!.GetValue<int>()).Should().Equal(3, 4);
        filters[4]["range"]!["scores"]!["gte"]!.GetValue<int>().Should().Be(10);
        filters[4]["range"]!["scores"]!["lte"]!.GetValue<int>().Should().Be(20);

        var badAct = () => spec.CreateFilterQuery(new ArrayModelFilter { BadScoreFilter = new StringFilter("nope") });
        badAct.Should().Throw<AggregateException>()
            .WithInnerException<InvalidOperationException>();
    }

    [Test]
    public void Null_Elements_In_Enumerable_And_ListFilter_Emit_Valid_Exists_Clauses_Instead_Of_Null_Terms()
    {
        using var provider = BuildProvider(cfg => cfg.AddSpecification<NullElementListSpec>());
        var spec = provider.GetRequiredService<NullElementListSpec>();

        // Only [null] -> bool.must_not: [exists]
        var onlyNull = ParseQuery(spec.CreateFilterQuery(new NullElementListFilter
        {
            NullableIntArray = [null],
        }))["bool"]!.AsObject();
        onlyNull.ContainsKey("filter").Should().BeFalse();
        AsClauses(onlyNull["must_not"]).Should().ContainSingle()
            .Which["exists"]!["field"]!.GetValue<string>().Should().Be("nullableInt");

        // Mixed [1, 2, null] -> bool.filter: [bool.should: [terms([1, 2]), bool.must_not: [exists]], minimum_should_match: 1]
        var mixed = ParseQuery(spec.CreateFilterQuery(new NullElementListFilter
        {
            NullableIntArray = [1, 2, null],
        }))["bool"]!.AsObject();
        var mixedOr = AsClauses(mixed["filter"]).Should().ContainSingle().Subject["bool"]!.AsObject();
        mixedOr["minimum_should_match"]!.GetValue<int>().Should().Be(1);
        var mixedBranches = AsClauses(mixedOr["should"]);
        mixedBranches.Should().HaveCount(2);
        mixedBranches[0]["terms"]!["nullableInt"]!.AsArray().Select(n => n!.GetValue<int>()).Should().Equal(1, 2);
        AsClauses(mixedBranches[1]["bool"]!["must_not"]).Should().ContainSingle()
            .Which["exists"]!["field"]!.GetValue<string>().Should().Be("nullableInt");

        // Inverted [null] -> bool.filter: [exists]
        var invertedOnlyNull = ParseQuery(spec.CreateFilterQuery(new NullElementListFilter
        {
            NullableIntList = new ListFilter<int?>(new int?[] { null }) { IsInverted = true },
        }))["bool"]!.AsObject();
        invertedOnlyNull.ContainsKey("must_not").Should().BeFalse();
        AsClauses(invertedOnlyNull["filter"]).Should().ContainSingle()
            .Which["exists"]!["field"]!.GetValue<string>().Should().Be("nullableInt");

        // Inverted [1, 2, null] -> bool.filter: [exists] AND bool.must_not: [terms([1, 2])]
        var invertedMixed = ParseQuery(spec.CreateFilterQuery(new NullElementListFilter
        {
            NullableIntList = new ListFilter<int?>(new int?[] { 1, 2, null }) { IsInverted = true },
        }))["bool"]!.AsObject();
        AsClauses(invertedMixed["filter"]).Should().ContainSingle()
            .Which["exists"]!["field"]!.GetValue<string>().Should().Be("nullableInt");
        AsClauses(invertedMixed["must_not"]).Should().ContainSingle()
            .Which["terms"]!["nullableInt"]!.AsArray().Select(n => n!.GetValue<int>()).Should().Equal(1, 2);
    }

    [Test]
    public void Custom_Handler_Before_ConstantFilterHandler_And_Enum_Collections_Work_In_Elasticsearch()
    {
        var services = new ServiceCollection();
        services.AddLogging(c => c.AddDebug());
        services.AddElasticSpecification(cfg =>
        {
            cfg.AddSpecification<CustomElasticHandlerSpec>();
            cfg.FilterHandlers.AddBefore<XSpecification.Elasticsearch.Handlers.ConstantFilterHandler>(typeof(DateOnlyToDateTimeElasticHandler));
        });

        using var provider = services.BuildServiceProvider();
        var spec = provider.GetRequiredService<CustomElasticHandlerSpec>();

        var query = spec.CreateFilterQuery(new CustomElasticHandlerFilter
        {
            CreatedDate = new DateOnly(2024, 5, 1),
            StatusNames = ["Active", "Pending"],
        });

        var filters = AsClauses(ParseQuery(query)["bool"]!["filter"]);
        filters.Should().HaveCount(2);
        filters[0]["range"]!["createdAt"]!["gte"]!.GetValue<string>().Should().Be("2024-05-01");
        filters[1]["terms"]!["status"]!.AsArray().Select(n => n!.GetValue<long>()).Should().Equal(2L, 1L);
    }

    [Test]
    public void ConfigureField_In_Base_Spec_Survives_Derived_FieldNamingPolicy_And_ExpressionMemberVisitor_Handles_Casts()
    {
        using var provider = BuildProvider(cfg => cfg.AddSpecification<DerivedSnakeFullTextSpec>());
        var spec = provider.GetRequiredService<DerivedSnakeFullTextSpec>();

        var query = spec.CreateFilterQuery(new DerivedNamingFilter
        {
            FullTitle = new StringFilter("hello world"),
        });

        var json = ParseQuery(query);
        json["match_phrase"]!["full_title"]!["query"]!.GetValue<string>().Should().Be("hello world");
        json["match_phrase"]!["full_title"]!["boost"]!.GetValue<double>().Should().BeApproximately(3.5d, 1e-6);

        var castPath = QueryHelpers.GetPropertyPath<PolymorphicParentModel, string>(
            m => ((DerivedNestedModel)m.BaseNested).ChildName,
            JsonNamingPolicy.CamelCase);
        castPath.Should().Be("baseNested.childName");
    }

    private static ServiceProvider BuildProvider(
        Action<Core.Pipeline.IRegistrationConfigurator<ElasticFilterHandlerCollection>> configureSpec,
        Action<ElasticSpecificationConfiguration>? configureOptions = null)
    {
        var services = new ServiceCollection();
        services.AddLogging(c => c.AddDebug());
        services.AddElasticSpecification(configureSpec, configureOptions);
        return services.BuildServiceProvider();
    }

    private static JsonObject ParseQuery(Query query)
    {
        var node = JsonNode.Parse(query.ToPrettyString());
        return node!.AsObject();
    }

    private static IReadOnlyList<JsonNode> AsClauses(JsonNode? node)
    {
        node.Should().NotBeNull();
        return node switch
        {
            JsonArray arr => arr.Where(item => item is not null).Select(item => item!).ToArray(),
            JsonObject obj => [obj],
            _ => throw new InvalidOperationException($"Unexpected JSON node type: {node!.GetType().Name}"),
        };
    }

    private static string GetSingleTermFieldName(JsonNode clause)
    {
        var termObj = clause["term"]!.AsObject();
        return termObj.Single().Key;
    }

    public sealed class BehaviorModel
    {
        public int Id { get; set; }

        public string FirstName { get; set; } = string.Empty;

        public string SecondaryName { get; set; } = string.Empty;

        public bool IsActive { get; set; }

        public bool? NullableBool { get; set; }

        public bool? SecondaryNullableBool { get; set; }

        public int? NullableInt { get; set; }

        public int ScoreA { get; set; }

        public int ScoreB { get; set; }
    }

    public sealed class BehaviorFilter
    {
        public int? Id { get; set; }

        public string? FirstName { get; set; }

        public bool? IsActive { get; set; }

        public BoolFilter? BoolCheck { get; set; }

        public BoolFilter? SecondaryBoolCheck { get; set; }

        public int[]? IdArray { get; set; }

        public int[]? NullableIntArray { get; set; }

        public string? NameOrSecondary { get; set; }

        public int? ScoreBand { get; set; }
    }

    public sealed class BehaviorSpec : SpecificationBase<BehaviorModel, BehaviorFilter>
    {
        public BehaviorSpec(
            ILogger<BehaviorSpec> logger,
            ElasticSpecificationConfiguration configuration,
            IFilterHandlerPipeline handlerPipeline)
            : base(logger, configuration, handlerPipeline)
        {
            HandleField(f => f.BoolCheck, m => m.NullableBool);
            HandleField(f => f.SecondaryBoolCheck, m => m.SecondaryNullableBool);
            HandleField(f => f.IdArray, m => m.Id);
            HandleField(f => f.NullableIntArray, m => m.NullableInt);
            OrGroup(f => f.NameOrSecondary, m => m.FirstName, m => m.SecondaryName);
            AndGroup(f => f.ScoreBand, m => m.ScoreA, m => m.ScoreB);
        }
    }

    public sealed class FieldOptionsModel
    {
        public int Id { get; set; }

        public string BoostedScored { get; set; } = string.Empty;

        public string BoostedUnscored { get; set; } = string.Empty;

        public string FullTextTitle { get; set; } = string.Empty;
    }

    public sealed class FieldOptionsFilter
    {
        public int? Id { get; set; }

        public string? BoostedScored { get; set; }

        public string? BoostedUnscored { get; set; }

        public string? FullTextTitle { get; set; }
    }

    public sealed class FieldOptionsSpec : SpecificationBase<FieldOptionsModel, FieldOptionsFilter>
    {
        public FieldOptionsSpec(
            ILogger<FieldOptionsSpec> logger,
            ElasticSpecificationConfiguration configuration,
            IFilterHandlerPipeline handlerPipeline)
            : base(logger, configuration, handlerPipeline)
        {
            ConfigureField(m => m.BoostedScored, boost: 2.5f, disableScoring: false);
            ConfigureField(m => m.BoostedUnscored, boost: 2.5f, disableScoring: true);
            ConfigureField(m => m.FullTextTitle, isFullText: true);
        }
    }

    public sealed class NestedModel
    {
        public string ChildName { get; set; } = string.Empty;

        [JsonPropertyName("child_col")]
        public string CustomChild { get; set; } = string.Empty;
    }

    public sealed class NamingModel
    {
        public string FirstName { get; set; } = string.Empty;

        [JsonPropertyName("custom_col")]
        public string CustomColumn { get; set; } = string.Empty;

        public NestedModel Nested { get; set; } = new();
    }

    public sealed class NamingFilter
    {
        public string? FirstName { get; set; }

        public string? CustomColumn { get; set; }

        public string? ChildName { get; set; }

        public string? NestedCustom { get; set; }
    }

    public sealed class CamelNamingSpec : SpecificationBase<NamingModel, NamingFilter>
    {
        public CamelNamingSpec(
            ILogger<CamelNamingSpec> logger,
            ElasticSpecificationConfiguration configuration,
            IFilterHandlerPipeline handlerPipeline)
            : base(logger, configuration, handlerPipeline)
        {
            HandleField(f => f.ChildName, m => m.Nested.ChildName);
            HandleField(f => f.NestedCustom, m => m.Nested.CustomChild);
        }
    }

    public sealed class SnakeNamingSpec : SpecificationBase<NamingModel, NamingFilter>
    {
        public SnakeNamingSpec(
            ILogger<SnakeNamingSpec> logger,
            ElasticSpecificationConfiguration configuration,
            IFilterHandlerPipeline handlerPipeline)
            : base(logger, configuration, handlerPipeline)
        {
            HandleField(f => f.ChildName, m => m.Nested.ChildName);
            HandleField(f => f.NestedCustom, m => m.Nested.CustomChild);
        }

        protected override JsonNamingPolicy FieldNamingPolicy => JsonNamingPolicy.SnakeCaseLower;
    }

    public enum SampleStatus
    {
        Inactive = 0,
        Pending = 1,
        Active = 2,
    }

    public enum BigEnum : ulong
    {
        None = 0,
        HighBit = (ulong)long.MaxValue + 1UL,
    }

    public sealed class InvariantValuesModel
    {
        public decimal DecimalValue { get; set; }

        public double DoubleValue { get; set; }

        public float FloatValue { get; set; }

        public DateTime DateTimeValue { get; set; }

        public DateTimeOffset DateTimeOffsetValue { get; set; }

        public DateOnly DateOnlyValue { get; set; }

        public Guid GuidValue { get; set; }

        public SampleStatus Status { get; set; }

        public BigEnum BigFlags { get; set; }
    }

    public sealed class InvariantValuesFilter
    {
        public decimal? DecimalValue { get; set; }

        public double? DoubleValue { get; set; }

        public float? FloatValue { get; set; }

        public DateTime? DateTimeValue { get; set; }

        public DateTimeOffset? DateTimeOffsetValue { get; set; }

        public DateOnly? DateOnlyValue { get; set; }

        public Guid? GuidValue { get; set; }

        public SampleStatus? Status { get; set; }

        public BigEnum? BigFlags { get; set; }
    }

    public sealed class InvariantValuesSpec : SpecificationBase<InvariantValuesModel, InvariantValuesFilter>
    {
        public InvariantValuesSpec(
            ILogger<InvariantValuesSpec> logger,
            ElasticSpecificationConfiguration configuration,
            IFilterHandlerPipeline handlerPipeline)
            : base(logger, configuration, handlerPipeline)
        {
        }
    }

    public sealed class MixedGroupModel
    {
        public int Id { get; set; }

        public string ScoredName { get; set; } = string.Empty;

        public string UnscoredName { get; set; } = string.Empty;
    }

    public sealed class MixedGroupFilter
    {
        public int? Id { get; set; }

        public string? Search { get; set; }
    }

    public sealed class MixedGroupSpec : SpecificationBase<MixedGroupModel, MixedGroupFilter>
    {
        public MixedGroupSpec(
            ILogger<MixedGroupSpec> logger,
            ElasticSpecificationConfiguration configuration,
            IFilterHandlerPipeline handlerPipeline)
            : base(logger, configuration, handlerPipeline)
        {
            ConfigureField(m => m.ScoredName, disableScoring: false);
            OrGroup(f => f.Search, m => m.ScoredName, m => m.UnscoredName);
        }
    }

    public sealed class LeftCompositionSpec : SpecificationBase<BehaviorModel, BehaviorFilter>
    {
        public LeftCompositionSpec(
            ILogger<LeftCompositionSpec> logger,
            ElasticSpecificationConfiguration configuration,
            IFilterHandlerPipeline handlerPipeline)
            : base(logger, configuration, handlerPipeline)
        {
            IgnoreField(f => f.FirstName);
            IgnoreField(f => f.IsActive);
            IgnoreField(f => f.BoolCheck);
            IgnoreField(f => f.SecondaryBoolCheck);
            IgnoreField(f => f.IdArray);
            IgnoreField(f => f.NullableIntArray);
            IgnoreField(f => f.NameOrSecondary);
            IgnoreField(f => f.ScoreBand);
        }
    }

    public sealed class RightCompositionSpec : SpecificationBase<BehaviorModel, BehaviorFilter>
    {
        public RightCompositionSpec(
            ILogger<RightCompositionSpec> logger,
            ElasticSpecificationConfiguration configuration,
            IFilterHandlerPipeline handlerPipeline)
            : base(logger, configuration, handlerPipeline)
        {
            IgnoreField(f => f.Id);
            IgnoreField(f => f.IsActive);
            IgnoreField(f => f.BoolCheck);
            IgnoreField(f => f.SecondaryBoolCheck);
            IgnoreField(f => f.IdArray);
            IgnoreField(f => f.NullableIntArray);
            IgnoreField(f => f.NameOrSecondary);
            IgnoreField(f => f.ScoreBand);
        }
    }

    public sealed class CustomRawModel
    {
        public int Id { get; set; }

        public string RawCode { get; set; } = string.Empty;
    }

    public sealed class CustomRawFilter
    {
        public int? Id { get; set; }

        public string? RawCode { get; set; }
    }

    public sealed class CustomRawTermSpec : SpecificationBase<CustomRawModel, CustomRawFilter>
    {
        public CustomRawTermSpec(
            ILogger<CustomRawTermSpec> logger,
            ElasticSpecificationConfiguration configuration,
            IFilterHandlerPipeline handlerPipeline)
            : base(logger, configuration, handlerPipeline)
        {
            HandleField(f => f.RawCode, (_, filter) =>
            {
                if (string.IsNullOrEmpty(filter.RawCode))
                {
                    return null;
                }

                return new TermQuery(GetIndexFieldName(m => m.RawCode), FieldValue.String(filter.RawCode));
            });
        }
    }

    public sealed class LegacyOptionsModel
    {
        public int Id { get; set; }
    }

    public sealed class LegacyOptionsFilter
    {
        public int? Id { get; set; }
    }

#pragma warning disable CS0618
    public sealed class LegacyOptionsStrictSpec : SpecificationBase<LegacyOptionsModel, LegacyOptionsFilter>
    {
        public LegacyOptionsStrictSpec(
            ILogger<LegacyOptionsStrictSpec> logger,
            IOptions<XSpecification.Core.Options> options,
            IFilterHandlerPipeline handlerPipeline)
            : base(logger, options, handlerPipeline)
        {
        }
    }

    public sealed class LegacyOptionsHandledSpec : SpecificationBase<LegacyOptionsModel, LegacyOptionsFilter>
    {
        public LegacyOptionsHandledSpec(
            ILogger<LegacyOptionsHandledSpec> logger,
            IOptions<XSpecification.Core.Options> options,
            IFilterHandlerPipeline handlerPipeline)
            : base(logger, options, handlerPipeline)
        {
            HandleField(f => f.Id, m => m.Id);
        }
    }
#pragma warning restore CS0618

    private sealed class SpyLoggerFactory : ILoggerFactory
    {
        private readonly bool _debugEnabled;
        private int _debugChecks;

        public SpyLoggerFactory(bool debugEnabled)
        {
            _debugEnabled = debugEnabled;
        }

        public ConcurrentBag<string> LogCalls { get; } = new();

        public int DebugChecks => Volatile.Read(ref _debugChecks);

        public void AddProvider(ILoggerProvider provider)
        {
        }

        public ILogger CreateLogger(string categoryName) => new SpyLogger(this);

        public void Dispose()
        {
        }

        private sealed class SpyLogger : ILogger
        {
            private readonly SpyLoggerFactory _owner;

            public SpyLogger(SpyLoggerFactory owner)
            {
                _owner = owner;
            }

            public IDisposable? BeginScope<TState>(TState state)
                where TState : notnull => null;

            public bool IsEnabled(LogLevel logLevel)
            {
                if (logLevel == LogLevel.Debug)
                {
                    Interlocked.Increment(ref _owner._debugChecks);
                    return _owner._debugEnabled;
                }

                return false;
            }

            public void Log<TState>(
                LogLevel logLevel,
                EventId eventId,
                TState state,
                Exception? exception,
                Func<TState, Exception?, string> formatter)
            {
                _owner.LogCalls.Add(formatter(state, exception));
            }
        }
    }

    public sealed class RichBehaviorModel
    {
        public int Id { get; set; }

        public bool? BoolCheck { get; set; }

        public bool? SecondaryBoolCheck { get; set; }

        public int IntList { get; set; }

        public int ScoredBoostedList { get; set; }

        public int? NullableInt { get; set; }

        public string KeywordText { get; set; } = string.Empty;

        public string Title { get; set; } = string.Empty;

        public string Code { get; set; } = string.Empty;

        public int IntRange { get; set; }

        public decimal DecimalRange { get; set; }

        public DateTime DateTimeRange { get; set; }

        public DateTimeOffset DateTimeOffsetRange { get; set; }

        public DateOnly DateOnlyRange { get; set; }

        public int ScoredRange { get; set; }
    }

    public sealed class RichBehaviorFilter
    {
        public int? Id { get; set; }

        public int[]? IdArray { get; set; }

        public BoolFilter? BoolCheck { get; set; }

        public BoolFilter? SecondaryBoolCheck { get; set; }

        public ListFilter<int>? IntList { get; set; }

        public ListFilter<int>? ScoredBoostedList { get; set; }

        public ListFilter<int>? NullableIntList { get; set; }

        public StringFilter? KeywordText { get; set; }

        public StringFilter? Title { get; set; }

        public StringFilter? TitleOrCode { get; set; }

        public RangeFilter<int>? IntRange { get; set; }

        public RangeFilter<int>? NullableIntRange { get; set; }

        public RangeFilter<decimal>? DecimalRange { get; set; }

        public RangeFilter<DateTime>? DateTimeRange { get; set; }

        public RangeFilter<DateTimeOffset>? DateTimeOffsetRange { get; set; }

        public RangeFilter<DateOnly>? DateOnlyRange { get; set; }

        public RangeFilter<int>? ScoredRange { get; set; }
    }

    public sealed class RichBehaviorSpec : SpecificationBase<RichBehaviorModel, RichBehaviorFilter>
    {
        public RichBehaviorSpec(
            ILogger<RichBehaviorSpec> logger,
            ElasticSpecificationConfiguration configuration,
            IFilterHandlerPipeline handlerPipeline)
            : base(logger, configuration, handlerPipeline)
        {
            ConfigureField(m => m.Title, isFullText: true, boost: 3f);
            ConfigureField(m => m.ScoredBoostedList, boost: 4f, disableScoring: false);
            ConfigureField(m => m.ScoredRange, boost: 2.5f, disableScoring: false);

            HandleField(f => f.IdArray, m => m.Id);
            HandleField(f => f.NullableIntList, m => m.NullableInt);
            HandleField(f => f.NullableIntRange, m => m.NullableInt);
            OrGroup(f => f.TitleOrCode, m => m.Title, m => m.Code);
        }
    }

    public sealed class ArrayModel
    {
        public string[] Tags { get; set; } = [];

        public List<int> CategoryIds { get; set; } = [];

        public int[] Scores { get; set; } = [];
    }

    public sealed class ArrayModelFilter
    {
        public string? Tag { get; set; }

        public StringFilter? TagSearch { get; set; }

        public ListFilter<int>? CategoryIds { get; set; }

        public int[]? CategoryArray { get; set; }

        public RangeFilter<int>? ScoreRange { get; set; }

        public StringFilter? BadScoreFilter { get; set; }
    }

    public sealed class ArrayModelSpec : SpecificationBase<ArrayModel, ArrayModelFilter>
    {
        public ArrayModelSpec(
            ILogger<ArrayModelSpec> logger,
            ElasticSpecificationConfiguration configuration,
            IFilterHandlerPipeline handlerPipeline)
            : base(logger, configuration, handlerPipeline)
        {
            HandleField(f => f.Tag, m => m.Tags);
            HandleField(f => f.TagSearch, m => m.Tags);
            HandleField(f => f.CategoryArray, m => m.CategoryIds);
            HandleField(f => f.ScoreRange, m => m.Scores);
            HandleField(f => f.BadScoreFilter, m => m.Scores);
        }
    }

    public sealed class NullElementListModel
    {
        public int? NullableInt { get; set; }
    }

    public sealed class NullElementListFilter
    {
        public int?[]? NullableIntArray { get; set; }

        public ListFilter<int?>? NullableIntList { get; set; }
    }

    public sealed class NullElementListSpec : SpecificationBase<NullElementListModel, NullElementListFilter>
    {
        public NullElementListSpec(
            ILogger<NullElementListSpec> logger,
            ElasticSpecificationConfiguration configuration,
            IFilterHandlerPipeline handlerPipeline)
            : base(logger, configuration, handlerPipeline)
        {
            HandleField(f => f.NullableIntArray, m => m.NullableInt);
            HandleField(f => f.NullableIntList, m => m.NullableInt);
        }
    }

    public sealed class CustomElasticHandlerModel
    {
        public DateTime CreatedAt { get; set; }

        public SampleStatus Status { get; set; }
    }

    public sealed class CustomElasticHandlerFilter
    {
        public DateOnly? CreatedDate { get; set; }

        public string[]? StatusNames { get; set; }
    }

    public sealed class CustomElasticHandlerSpec : SpecificationBase<CustomElasticHandlerModel, CustomElasticHandlerFilter>
    {
        public CustomElasticHandlerSpec(
            ILogger<CustomElasticHandlerSpec> logger,
            ElasticSpecificationConfiguration configuration,
            IFilterHandlerPipeline handlerPipeline)
            : base(logger, configuration, handlerPipeline)
        {
            HandleField(f => f.CreatedDate, m => m.CreatedAt);
            HandleField(f => f.StatusNames, m => m.Status);
        }
    }

    public sealed class DateOnlyToDateTimeElasticHandler : XSpecification.Elasticsearch.Handlers.IFilterHandler
    {
        public bool CanHandle(QueryContext context) =>
            context.FilterPropertyValue is DateOnly && context.ModelProperty?.PropertyType == typeof(DateTime);

        public void Handle(QueryContext context, Action<QueryContext> next)
        {
            var date = (DateOnly)context.FilterPropertyValue!;
            context.AddQuery(new DateRangeQuery(context.IndexFieldName)
            {
                Gte = DateMath.Anchored(date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)),
            });
        }
    }

    public sealed class DerivedNamingModel
    {
        public string FullTitle { get; set; } = string.Empty;
    }

    public sealed class DerivedNamingFilter
    {
        public StringFilter? FullTitle { get; set; }
    }

    public abstract class BaseFullTextSpec : SpecificationBase<DerivedNamingModel, DerivedNamingFilter>
    {
        protected BaseFullTextSpec(
            ILogger logger,
            ElasticSpecificationConfiguration configuration,
            IFilterHandlerPipeline handlerPipeline)
            : base((ILogger<SpecificationBase<DerivedNamingModel, DerivedNamingFilter>>)logger, configuration, handlerPipeline)
        {
            ConfigureField(m => m.FullTitle, isFullText: true, boost: 3.5f);
        }
    }

    public sealed class DerivedSnakeFullTextSpec : BaseFullTextSpec
    {
        private readonly JsonNamingPolicy _policy;

        public DerivedSnakeFullTextSpec(
            ILogger<DerivedSnakeFullTextSpec> logger,
            ElasticSpecificationConfiguration configuration,
            IFilterHandlerPipeline handlerPipeline)
            : base(logger, configuration, handlerPipeline)
        {
            _policy = JsonNamingPolicy.SnakeCaseLower;
        }

        protected override JsonNamingPolicy FieldNamingPolicy => _policy;
    }

    public class BaseNestedModel
    {
    }

    public sealed class DerivedNestedModel : BaseNestedModel
    {
        public string ChildName { get; set; } = string.Empty;
    }

    public sealed class PolymorphicParentModel
    {
        public BaseNestedModel BaseNested { get; set; } = new DerivedNestedModel();
    }
}
