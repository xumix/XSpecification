using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

using XSpecification.Core;
using XSpecification.Core.Pipeline;
using XSpecification.Elasticsearch.Handlers;
using XSpecification.Elasticsearch.Pipeline;

namespace XSpecification.Elasticsearch;

public static class ServiceRegistrationExtensions
{
    /// <summary>
    /// Register the Elasticsearch (Elastic.Clients.Elasticsearch 9.x) specification backend.
    /// Use the optional <paramref name="configure"/> callback to customize
    /// <see cref="ElasticSpecificationConfiguration"/>.
    /// </summary>
    public static IServiceCollection AddElasticSpecification(
        this IServiceCollection services,
        Action<IRegistrationConfigurator<ElasticFilterHandlerCollection>> configureAction,
        Action<ElasticSpecificationConfiguration>? configure = null)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configureAction);

        var configuration = new ElasticSpecificationConfiguration();
        configure?.Invoke(configuration);
        services.AddSingleton(configuration);
#pragma warning disable CS0618
        services.TryAddSingleton(
            Microsoft.Extensions.Options.Options.Create(
                new Options { DisablePropertyAutoHandling = configuration.DisablePropertyAutoHandling }));
#pragma warning restore CS0618

        var configurator = new RegistrationConfigurator<ISpecification, ElasticFilterHandlerCollection>(services);
        services.AddSingleton<IFilterHandlerPipeline, FilterHandlerPipeline>();
        services.AddSingleton(configurator.FilterHandlers);

        configurator.FilterHandlers.AddLast(typeof(ConstantFilterHandler));
        configurator.FilterHandlers.AddLast(typeof(EnumerableFilterHandler));
        configurator.FilterHandlers.AddLast(typeof(NullableFilterHandler));
        configurator.FilterHandlers.AddLast(typeof(BoolFilterHandler));
        configurator.FilterHandlers.AddLast(typeof(ListFilterHandler));
        configurator.FilterHandlers.AddLast(typeof(StringFilterHandler));
        configurator.FilterHandlers.AddLast(typeof(RangeFilterHandler));

        configureAction(configurator);
        configurator.Configure();

        return services;
    }

    /// <summary>
    /// Validates all registered Elasticsearch specifications in the service provider by attempting
    /// to build a query with a default filter instance.
    /// </summary>
    /// <param name="serviceProvider">The service provider containing the specifications to validate.</param>
    /// <exception cref="AggregateException">
    /// Thrown when one or more specifications fail validation. The inner exceptions contain
    /// details of each validation failure.
    /// </exception>
    public static void ValidateSpecifications(this IServiceProvider serviceProvider)
    {
        SpecificationValidator.Validate<ISpecification>(serviceProvider, (spec, filter) => spec.CreateFilterQuery(filter));
    }
}
