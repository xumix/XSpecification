using System.Globalization;
using System.Linq.Expressions;
using System.Reflection;
using System.Text.Json;

using Elastic.Clients.Elasticsearch.QueryDsl;

using Microsoft.Extensions.Logging;

using XSpecification.Core;
using XSpecification.Elasticsearch.Pipeline;

namespace XSpecification.Elasticsearch;

public abstract class SpecificationBase<TModel, TFilter>
    : XSpecification.Core.SpecificationBase<TModel, TFilter, Query>,
        ISpecification
    where TFilter : class, new()
    where TModel : class, new()
{
    private readonly ILogger<SpecificationBase<TModel, TFilter>> _logger;
    private readonly ElasticSpecificationConfiguration _configuration;
    private readonly IFilterHandlerPipeline _handlerPipeline;
    private readonly Dictionary<string, ElasticFieldOptions> _fieldOptions = new(StringComparer.Ordinal);

    protected SpecificationBase(
        ILogger<SpecificationBase<TModel, TFilter>> logger,
        ElasticSpecificationConfiguration configuration,
        IFilterHandlerPipeline handlerPipeline)
        : base((configuration ?? throw new ArgumentNullException(nameof(configuration))).DisablePropertyAutoHandling)
    {
        ArgumentNullException.ThrowIfNull(logger);
        ArgumentNullException.ThrowIfNull(handlerPipeline);

        _logger = logger;
        _configuration = configuration;
        _handlerPipeline = handlerPipeline;
    }

    /// <summary>
    /// Backward-compatible constructor that accepts the legacy <see cref="Options"/> wrapped in
    /// <see cref="Microsoft.Extensions.Options.IOptions{TOptions}"/>. Prefer the
    /// <see cref="ElasticSpecificationConfiguration"/> overload.
    /// </summary>
    [Obsolete("Use the ElasticSpecificationConfiguration overload. This constructor will be removed in 3.0.")]
    protected SpecificationBase(
        ILogger<SpecificationBase<TModel, TFilter>> logger,
        Microsoft.Extensions.Options.IOptions<Options> options,
        IFilterHandlerPipeline handlerPipeline)
        : this(
            logger,
            new ElasticSpecificationConfiguration
            {
                DisablePropertyAutoHandling = (options ?? throw new ArgumentNullException(nameof(options))).Value.DisablePropertyAutoHandling,
            },
            handlerPipeline)
    {
    }

    /// <summary>
    /// Naming policy applied to model property path segments when no
    /// <see cref="System.Text.Json.Serialization.JsonPropertyNameAttribute"/> is present.
    /// Defaults to <see cref="JsonNamingPolicy.CamelCase"/>.
    /// </summary>
    protected virtual JsonNamingPolicy FieldNamingPolicy => JsonNamingPolicy.CamelCase;

    public virtual Query CreateFilterQuery(TFilter filter)
    {
        ArgumentNullException.ThrowIfNull(filter);
        return CreateFilterResult(filter);
    }

    /// <summary>
    /// Configures Elasticsearch query metadata (full-text mode, boost, and scoring override)
    /// for <paramref name="modelProp"/>. Repeated calls for the same field overwrite the
    /// previous configuration.
    /// </summary>
    protected void ConfigureField<TModelProp>(
        Expression<Func<TModel, TModelProp>> modelProp,
        bool isFullText = false,
        float? boost = null,
        bool? disableScoring = null)
    {
        ArgumentNullException.ThrowIfNull(modelProp);

        var fieldKey = GetClrPropertyPath(modelProp);
        _fieldOptions[fieldKey] = new ElasticFieldOptions(isFullText, boost, disableScoring);
    }

    protected virtual Query? CreateQueryFromFilterProperty<TProperty>(
        PropertyInfo filterProp,
        Expression<Func<TModel, TProperty>>? modelProp,
        object? sourceValue)
    {
        return CreateResultFromFilterProperty(filterProp, modelProp, sourceValue);
    }

    protected override Query CombineResults(IReadOnlyCollection<Query> results) =>
        SpecificationCompositionExtensions.CombineAnd(results);

    protected override Query CombineOr(IReadOnlyCollection<Query> results) =>
        SpecificationCompositionExtensions.CombineOr(results);

    protected override Query? CreateResultFromFilterProperty<TProperty>(
        PropertyInfo filterProp,
        Expression<Func<TModel, TProperty>>? modelProp,
        object? sourceValue)
    {
        ArgumentNullException.ThrowIfNull(filterProp);

        if (modelProp == null || sourceValue == null
            || (sourceValue is string sourceText && string.IsNullOrEmpty(sourceText)))
        {
            return null;
        }

        try
        {
            var modelProperty = ReflectionHelper.GetPropertyInfo(modelProp);

            var indexFieldName = GetIndexFieldName<TProperty>(modelProp);
            _fieldOptions.TryGetValue(GetClrPropertyPath(modelProp), out var fieldOptions);

            var isFullText = fieldOptions?.IsFullText ?? false;
            var disableScoring = fieldOptions?.DisableScoring
                ?? (isFullText ? false : _configuration.DisableScoring);

            var context = new QueryContext
            {
                FilterProperty = filterProp,
                FilterPropertyValue = sourceValue,
                ModelProperty = modelProperty,
                ModelPropertyExpression = modelProp,
                IndexFieldName = indexFieldName,
                DisableScoring = disableScoring,
                IsFullText = isFullText,
                Boost = fieldOptions?.Boost,
            };

            _handlerPipeline.Execute(context);

            return context.BuildQuery();
        }
        catch (Exception e)
        {
            _logger.LogError(
                e,
                "Unable to create filter {SpecificationType} for property: {FilterProperty}, model field: {ModelField}",
                GetType(),
                filterProp.Name,
                modelProp.Body);
            throw new AggregateException(
                string.Format(
                    CultureInfo.InvariantCulture,
                    "Unable to create filter {2} for property: {0}, model field: {1}",
                    filterProp.Name,
                    modelProp.Body,
                    GetType().Name),
                e);
        }
    }

    protected virtual string GetIndexFieldName<TProp>(Expression<Func<TModel, TProp>> indexPath)
    {
        return GetIndexFieldName<TModel, TProp>(indexPath);
    }

    protected virtual string GetIndexFieldName<T, TProp>(Expression<Func<T, TProp>> indexPath)
    {
        return QueryHelpers.GetPropertyPath(indexPath, FieldNamingPolicy);
    }

    /// <inheritdoc />
    Query ISpecification.CreateFilterQuery(object filter)
    {
        ArgumentNullException.ThrowIfNull(filter);
        return CreateFilterQuery((TFilter)filter);
    }

    private static string GetClrPropertyPath<TProp>(Expression<Func<TModel, TProp>> modelProp)
    {
        var parts = modelProp.GetPropertyPathParts();
        if (parts is null || parts.Length == 0)
        {
            throw new InvalidOperationException($"No member path found in expression '{modelProp}'.");
        }

        return string.Join(".", parts);
    }
}
