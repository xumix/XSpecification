using Microsoft.Extensions.DependencyInjection;

namespace XSpecification.Core.Pipeline;

public class RegistrationConfigurator<TSpec, TFilterCollection> : IRegistrationConfigurator<TFilterCollection>
    where TFilterCollection : IFilterHandlerCollection, new()
{
    private readonly IServiceCollection _services;
    private readonly List<Type> _specifications = new List<Type>();

    public RegistrationConfigurator(IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);
        _services = services;
    }

    public TFilterCollection FilterHandlers { get; } = new TFilterCollection();

    public IEnumerable<Type> Specifications => _specifications.ToArray();

    public IServiceCollection Services => _services;

    public void AddSpecification<TSpecification>()
    {
        AddSpecifications(typeof(TSpecification));
    }

    public void AddSpecifications(params Type[] specTypes)
    {
        ArgumentNullException.ThrowIfNull(specTypes);

        foreach (var specType in specTypes)
        {
            if (specType is null)
            {
                throw new ArgumentException("Specification type cannot be null.", nameof(specTypes));
            }

            if (!specType.IsClass
                || specType.IsAbstract
                || specType.ContainsGenericParameters
                || !typeof(TSpec).IsAssignableFrom(specType))
            {
                throw new ArgumentException(
                    $"Type '{specType}' must be a non-abstract class assignable to '{typeof(TSpec)}'.",
                    nameof(specTypes));
            }
        }

        _specifications.AddRange(specTypes);
    }

    public void Configure()
    {
        foreach (var handler in FilterHandlers)
        {
            _services.AddSingleton(handler);
        }

        foreach (var specification in _specifications)
        {
            _services.AddSingleton(specification);
            _services.AddSingleton(typeof(TSpec), sp => sp.GetRequiredService(specification));
        }
    }
}
