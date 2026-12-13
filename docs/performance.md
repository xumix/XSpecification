# Performance

## Hot-path optimisations (2.0)

| Hot path | 1.x | 2.0 |
| --- | --- | --- |
| Pipeline DI resolution | `GetRequiredService(handlerType)` per `Execute` call | Resolved once per pipeline and cached behind `Lazy<Action<TContext>>` |
| `CreateResultFromFilterProperty` | `MakeGenericMethod` + `MethodInfo.Invoke` per call | Compiled `Expression.Lambda` dispatcher cached in `ConcurrentDictionary` |
| Static method-info lookups | Mutable `IDictionary<string, MethodInfo>` | `FrozenDictionary<string, MethodInfo>` |
| Unhandled-property check | `Any()` per `CreateFilterResult` call | One-shot `volatile` validation on first use |
| LINQ expression combination | `LinqKit.Core` (`Expression.Invoke`) + `Linq.Expression.Optimizer` (+ transitive `FSharp.Core`) | Direct `ParameterVisitor` tree rewriting with zero `LinqKit` / `FSharp.Core` overhead |
| Elasticsearch debug logging | Per-call client serializer / eager serialization | Single lazy static `ElasticsearchClient` serializer guarded by `_logger.IsEnabled(LogLevel.Debug)` |

## Benchmarks

The repo includes `XSpecification.Benchmarks` (BenchmarkDotNet) covering both backends:

- `LinqBenchmarks.SmallFilter` / `LinqBenchmarks.LargeFilter` (`BenchLinqSmallSpec.CreateFilterExpression`)
- `ElasticBenchmarks.SmallFilter` / `ElasticBenchmarks.LargeFilter` (`BenchElasticSmallSpec.CreateFilterQuery`)

Run them locally with:

```bash
dotnet run --project XSpecification.Benchmarks/XSpecification.Benchmarks.csproj -c Release
```

## Thread safety

`FilterHandlerPipelineBase<TContext>` builds its delegate chain exactly once via
`LazyThreadSafetyMode.ExecutionAndPublication`; subsequent `Execute` calls take a single field read.
Specifications can be used concurrently from multiple threads as long as custom registered handlers
are stateless or thread-safe (all built-in handlers are stateless).

`SpecificationBase` caches compiled property dispatchers in a `ConcurrentDictionary` keyed by
model property type, and marks `_unhandledPropertiesChecked` as `volatile`, making concurrent
first-time use safe.

## AOT / trimming

The 2.0 runtime path uses reflection (`MakeGenericMethod`, `Expression.Compile`, property reflection),
so `SpecificationBase<TModel, TFilter, TResult>` is annotated with `[RequiresUnreferencedCode]` and
`[RequiresDynamicCode]` to surface clear warnings in trimming/AOT builds. Compile-time source
generation and Native AOT compatibility are deferred to a future `2.1+` release.
