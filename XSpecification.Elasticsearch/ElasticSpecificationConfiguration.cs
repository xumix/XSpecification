using XSpecification.Core;

namespace XSpecification.Elasticsearch;

/// <summary>
/// Runtime configuration for the Elasticsearch specification backend.
/// </summary>
public sealed class ElasticSpecificationConfiguration : SpecificationConfiguration
{
    /// <summary>
    /// When <see langword="true"/>, generated field queries are placed into non-scoring
    /// <c>bool.filter</c> clauses by default; when <see langword="false"/>, they are placed
    /// into scoring <c>bool.must</c> clauses. Individual fields can override this via
    /// <see cref="SpecificationBase{TModel,TFilter}.ConfigureField"/>. Defaults to <see langword="true"/>.
    /// </summary>
    public bool DisableScoring { get; set; } = true;
}
