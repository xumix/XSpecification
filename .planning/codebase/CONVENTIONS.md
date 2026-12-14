---
last_mapped_commit: 79e6de614388894212d61ab03e156abaf737a436
last_mapped_at: 2026-12-14
---
# Coding Conventions

**Analysis Date:** 2026-12-14

## Naming Patterns

**Files:**
- Use `PascalCase` matching the primary type name: `StringFilter.cs`, `SpecificationBase.cs`, `FilterHandlerPipelineBase.cs`.
- Suffix filter primitives with `Filter`: `XSpecification.Core/StringFilter.cs`, `XSpecification.Core/RangeFilter.cs`, `XSpecification.Core/ListFilter.cs`, `XSpecification.Core/BoolFilter.cs`.
- Suffix pipeline handlers with `FilterHandler`: `XSpecification.Linq/Handlers/StringFilterHandler.cs`, `XSpecification.Elasticsearch/Handlers/RangeFilterHandler.cs`.
- Suffix extension classes with `Extensions`: `XSpecification.Linq/ServiceRegistrationExtensions.cs`, `XSpecification.Elasticsearch/SpecificationCompositionExtensions.cs`, `XSpecification.Linq/Handlers/ExpressionExtensions.cs`.
- Prefix interfaces with `I`: `XSpecification.Core/IFilter.cs`, `XSpecification.Core/Pipeline/IFilterHandlerCollection.cs`, `XSpecification.Linq/Handlers/IFilterHandler.cs`.

**Functions / Methods:**
- Use `PascalCase` for all public, protected, internal, and private methods: `CreateFilterExpression`, `CombineResults`, `CheckModelCompatibility`, `BuildPipeline`.
- Prefix boolean predicates with `Is`, `Has`, `Can`, or `Try`: `IsEmpty()`, `HasValue()`, `CanHandle(...)`, `TryGetEnumerableElementType(...)`.
- Prefix source-generated log methods with `Log`: `LogCreatedStringExpressionExpression`, `LogCreatedStringQuery`.

**Variables & Fields:**
- Use `_camelCase` for private instance fields: `_logger`, `_handlerPipeline`, `_unmatchedProps`, `_explicitHandlers`.
- Use `PascalCase` for `private static readonly` fields and `const` fields: `FilterProperties`, `ModelProperties`, `TypeMethods`, `TerminateAction`, `CommonFlags` (see `XSpecification.Core/SpecificationBase.cs`, `XSpecification.Core/ReflectionHelper.cs`).
- Use `camelCase` for local variables and parameters.
- Prefer `var` for built-in types and whenever the type is apparent (enforced as build errors via `.editorconfig`: `csharp_style_var_for_built_in_types = true : error`, `csharp_style_var_when_type_is_apparent = true : error`).
- Do NOT qualify instance members with `this.` (enforced as build errors via `.editorconfig`: `dotnet_style_qualification_for_field/property/method/event = false : error`).

**Types:**
- Use `PascalCase` for classes, interfaces, records, structs, enums, and delegates.
- Prefix generic type parameters with `T` and use descriptive names: `TModel`, `TFilter`, `TResult`, `TProperty`, `TContext`, `TFilterProp`, `TModelProp`.
- Mark handler classes `public partial class` to support `[LoggerMessage]` source generation (`XSpecification.Linq/Handlers/*.cs`, `XSpecification.Elasticsearch/Handlers/*.cs`).
- Mark internal implementation classes `sealed` where inheritance is not intended (e.g., `internal sealed class FilterHandlerPipeline` in `XSpecification.Elasticsearch/Pipeline/FilterHandlerPipeline.cs`).

## Code Style

**Formatting:**
- Configured in `.editorconfig` and `XSpecification.sln.DotSettings`.
- Line endings: `crlf` (`end_of_line = crlf`), UTF-8 charset, final newline required, trailing whitespace trimmed.
- Indentation: 4 spaces for `.cs` files; 2 spaces for `.xml`, `.props`, `.config`, `.json` files.
- Braces: Always required for control flow statements (`csharp_prefer_braces = true : error`).
- Language version: `<LangVersion>latest</LangVersion>` in `Directory.Build.props`, with `<Nullable>enable</Nullable>` and `<ImplicitUsings>enable</ImplicitUsings>` across all library projects (`XSpecification.Core`, `XSpecification.Linq`, `XSpecification.Elasticsearch`).
- Use predefined C# type aliases (`string`, `int`, `bool`) instead of framework types (`String`, `Int32`, `Boolean`) — enforced as build errors (`dotnet_style_predefined_type_for_locals_parameters_members = true : error`, `dotnet_style_predefined_type_for_member_access = true : error`).
- Prefer pattern matching (`is not null`, `switch` expressions), expression-bodied properties/accessors, and collection/object initializers.
- Use file-scoped namespaces (`namespace XSpecification.Core;`). Note: `XSpecification.Core/ReflectionHelper.cs` is the lone legacy exception still using block-scoped namespace syntax.

**Linting & Static Analysis:**
- Configured centrally in `Directory.Build.props`:
  - `<EnableNETAnalyzers>true</EnableNETAnalyzers>`
  - `<AnalysisMode>AllEnabledByDefault</AnalysisMode>`
  - `<EnforceCodeStyleInBuild>true</EnforceCodeStyleInBuild>`
  - `<TreatWarningsAsErrors>true</TreatWarningsAsErrors>`
  - `<WarningsAsErrors>CS0649;CS0169</WarningsAsErrors>`
  - `Roslynator.Analyzers` (v5.1.0, centrally pinned in `Directory.Packages.props`) is applied to every project.
- Intentional analyzer suppressions are documented and centralized in `Directory.Build.props` under `<NoWarn>` (e.g., `CS1591`, `CA1031`, `CA1710`, `CA1812`, `CA1848`, `CA2227`, `CA2254`). Do not add new suppressions without documenting the rationale in `Directory.Build.props`.
- Central Package Management (`<ManagePackageVersionsCentrally>true</ManagePackageVersionsCentrally>` in `Directory.Packages.props`): never put `Version=` on `<PackageReference>` elements in `.csproj` files.

## Import Organization

**Order:**
Separate `using` directive groups by a single blank line (matching `BLANK_LINES_BETWEEN_USING_GROUPS = 1` in `XSpecification.sln.DotSettings`), ordered alphabetically within each group:
1. `System.*` namespaces (when not covered by implicit usings)
2. Third-party namespaces (e.g., `Elastic.Clients.Elasticsearch.*`, `AutoFixture.*`, `FluentAssertions`)
3. `Microsoft.*` namespaces (e.g., `Microsoft.Extensions.DependencyInjection`, `Microsoft.Extensions.Logging`)
4. Test framework namespaces in test projects (`NUnit.Framework`)
5. Project namespaces (`XSpecification.Core`, `XSpecification.Linq.*`, `XSpecification.Elasticsearch.*`)

Example (`XSpecification.Elasticsearch/SpecificationBase.cs`):
```csharp
using System.Globalization;
using System.Linq.Expressions;
using System.Reflection;
using System.Text.Json;

using Elastic.Clients.Elasticsearch.QueryDsl;

using Microsoft.Extensions.Logging;

using XSpecification.Core;
using XSpecification.Elasticsearch.Pipeline;

namespace XSpecification.Elasticsearch;
```

**Path Aliases:**
- Not used. Use fully qualified type names inline only when disambiguating identical names across backends (e.g., `XSpecification.Core.SpecificationBase<TModel, TFilter, TResult>` in `XSpecification.Linq/SpecificationBase.cs` and `XSpecification.Elasticsearch/SpecificationBase.cs`, or `Microsoft.Extensions.Options.Options.Create(...)` when `XSpecification.Core.Options` is in scope).

## Error Handling

**Patterns:**
- Guard all public and protected parameters with `ArgumentNullException.ThrowIfNull(...)` (see `XSpecification.Core/SpecificationBase.cs`, `XSpecification.Linq/Handlers/StringFilterHandler.cs`, `XSpecification.Elasticsearch/SpecificationBase.cs`).
- In constructors calling `base(...)`, guard arguments inline with null-coalescing throw:
  ```csharp
  : base((configuration ?? throw new ArgumentNullException(nameof(configuration))).DisablePropertyAutoHandling)
  ```
- Throw `InvalidOperationException` for configuration and compatibility violations:
  - Unmapped filter properties (`XSpecification.Core/SpecificationBase.cs:329`)
  - Duplicate explicit field handler registration (`XSpecification.Core/SpecificationBase.cs:239`)
  - Incompatible filter value vs. model property types (`XSpecification.Core/ReflectionHelper.cs:315`)
- Throw `ArgumentException` for invalid expressions or empty required parameter arrays (`XSpecification.Core/ReflectionHelper.cs:88`, `XSpecification.Core/SpecificationBase.cs:259`).
- Wrap per-property pipeline execution failures in `AggregateException` with contextual message (filter property name, model expression body, specification type) after logging the error (`XSpecification.Linq/SpecificationBase.cs:104-110`, `XSpecification.Elasticsearch/SpecificationBase.cs:144-160`).
- Aggregate startup validation failures across all registered specifications into a single `AggregateException` (`XSpecification.Core/SpecificationValidator.cs:61-64`).

## Logging

**Framework:** `Microsoft.Extensions.Logging.Abstractions` (`ILogger<T>` injected via constructor).

**Patterns:**
- In filter handlers (`XSpecification.Linq/Handlers/*FilterHandler.cs` and `XSpecification.Elasticsearch/Handlers/*FilterHandler.cs`), use compile-time source-generated `[LoggerMessage]` partial methods at `LogLevel.Debug`:
  ```csharp
  public partial class StringFilterHandler : IFilterHandler
  {
      private readonly ILogger<StringFilterHandler> _logger;

      // ...
      [LoggerMessage(LogLevel.Debug, "Created String query: {Query}")]
      partial void LogCreatedStringQuery(string query);
  }
  ```
- In Elasticsearch handlers, guard expensive query serialization (`query.ToPrettyString()`) with `if (_logger.IsEnabled(LogLevel.Debug))` before invoking the log method (`XSpecification.Elasticsearch/Handlers/StringFilterHandler.cs:39-42`).
- In `SpecificationBase` error catch blocks, call `_logger.LogError(e, ...)` with structured placeholders before throwing `AggregateException` (`XSpecification.Elasticsearch/SpecificationBase.cs:146-151`).
- `XSpecification.Core` has no logging dependency; keep core primitives logging-free.

## Comments

**When to Comment:**
- Write concise inline comments explaining non-obvious performance optimizations, thread-safety invariants, or design intent (e.g., why `CreateResultDispatcherCache` replaces `MakeGenericMethod`, why `ExecutionAndPublication` is used on `Lazy<T>`, why `IsTrimmable` is not set).
- Avoid narrating obvious code.

**XML Documentation:**
- `<GenerateDocumentationFile>true</GenerateDocumentationFile>` is enabled globally in `Directory.Build.props` (`CS1591` is currently suppressed for gradual rollout).
- Add `<summary>`, `<param>`, `<typeparam>`, and `<exception>` XML doc comments on new public APIs, configuration properties, extension methods, and protected customization hooks (see `XSpecification.Core/SpecificationValidator.cs`, `XSpecification.Elasticsearch/SpecificationBase.cs`, `XSpecification.Linq/ServiceRegistrationExtensions.cs`).
- Use `/// <inheritdoc />` on interface implementations and overrides (matches `DocumentationGenerationKind = Inherit` in `XSpecification.sln.DotSettings`).
- Mark deprecated APIs with `[Obsolete("... This ... will be removed in 3.0.")]` and wrap intentional internal calls to obsolete members with `#pragma warning disable CS0618` / `#pragma warning restore CS0618` (`XSpecification.Linq/ServiceRegistrationExtensions.cs:28-32`).

## Function Design

**Size:**
- Keep handler `Handle` methods focused on: (1) null guards, (2) `ReflectionHelper.CheckModelCompatibility(...)`, (3) delegating expression/query construction to a `protected static` (or `protected internal static`) helper (`GetExpression` / `BuildQuery`), (4) debug logging and attaching result to context, and (5) invoking `next(context)`.

**Parameters:**
- Accept `Action<TContext> next` as the final parameter in pipeline handler methods.
- Provide optional configuration callbacks (`Action<LinqSpecificationConfiguration>? configure = null`) rather than combinatorial method overloads (`XSpecification.Linq/ServiceRegistrationExtensions.cs:17-20`).
- Use `Expression<Func<TFilter, TProp>>` and `Expression<Func<TModel, TModelProp>>` for strongly-typed property selection instead of magic strings.

**Return Values:**
- Return `null` / `default` from filter property handlers and `GetExpression`/`BuildQuery` helpers when a filter has no active criteria (empty/unset); callers skip `null` results so no redundant predicates are emitted.
- Return `IServiceCollection` from DI registration extension methods for fluent chaining.
- Annotate reflection/dynamic-code entry points with `[RequiresUnreferencedCode(...)]` and `[RequiresDynamicCode(...)]` (`XSpecification.Core/SpecificationBase.cs:8-9`).

## Module Design

**Exports / Visibility:**
- One primary public type per file, matching the file name.
- Keep pipeline implementation classes (`FilterHandlerPipeline`) `internal` and expose their contract via `public interface IFilterHandlerPipeline` (or `IFilterHandlerPipeline<TModel>`).
- Expose immutable or read-only views (`IReadOnlyCollection<string> UnhandledFilterProperties`, `IReadOnlyDictionary<string, FilterPropertyHandler> ExplicitHandlers`) rather than mutable backing collections (`XSpecification.Core/SpecificationBase.cs:76-79`).
- Separate backend-specific configuration (`LinqSpecificationConfiguration`, `ElasticSpecificationConfiguration`) inheriting from `SpecificationConfiguration` so both backends can coexist in a single `IServiceCollection` without options collisions.

**Static Caching & Thread Safety:**
- Cache reflection metadata (`PropertyInfo[]`, `Dictionary<string, PropertyInfo>`, `FrozenDictionary<string, MethodInfo>`, compiled `Expression` dispatchers in `ConcurrentDictionary`) in `private static readonly` fields so hot paths avoid repeated reflection (`XSpecification.Core/SpecificationBase.cs:14-48`, `XSpecification.Linq/Handlers/StringFilterHandler.cs:14-25`).
- Use `Lazy<T>` with `LazyThreadSafetyMode.ExecutionAndPublication` for one-time pipeline construction (`XSpecification.Core/Pipeline/FilterHandlerPipelineBase.cs:25`).

---

*Convention analysis: 2026-12-14*
