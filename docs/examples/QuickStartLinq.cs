// --8<-- [start:full]
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using XSpecification.Core;
using XSpecification.Linq;
using XSpecification.Linq.Pipeline;

namespace DocsExamples.QuickStartLinq;

public sealed class Customer
{
    public int Id { get; set; }
    public string FullName { get; set; } = string.Empty;
    public string Nickname { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
    public int Status { get; set; }
    public bool IsVip { get; set; }
}

// --8<-- [start:filter]
public sealed class CustomerFilter
{
    public StringFilter Name { get; set; } = new();
    public StringFilter Search { get; set; } = new();
    public RangeFilter<DateTime> RegisteredAt { get; set; } = new();
    public ListFilter<int> StatusIn { get; set; } = new();
    public BoolFilter IsVip { get; set; } = new();
}
// --8<-- [end:filter]

// --8<-- [start:spec]
public sealed class CustomerSpec : SpecificationBase<Customer, CustomerFilter>
{
    public CustomerSpec(
        ILogger<CustomerSpec> logger,
        LinqSpecificationConfiguration configuration,
        IFilterHandlerPipeline<Customer> pipeline)
        : base(logger, configuration, pipeline)
    {
        HandleField(f => f.Name, m => m.FullName);
        HandleField(f => f.RegisteredAt, m => m.CreatedAt);
        HandleField(f => f.StatusIn, m => m.Status);
        OrGroup(f => f.Search, m => m.FullName, m => m.Nickname);
    }
}
// --8<-- [end:spec]

public static class Program
{
    public static List<Customer> Run(IQueryable<Customer> customers)
    {
        // --8<-- [start:di]
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddLinqSpecification(cfg =>
        {
            cfg.AddSpecification<CustomerSpec>();
        });

        using var provider = services.BuildServiceProvider();
        provider.ValidateSpecifications();
        // --8<-- [end:di]

        // --8<-- [start:query]
        var spec = provider.GetRequiredService<CustomerSpec>();
        var filter = new CustomerFilter
        {
            Name = new StringFilter("Acme") { Contains = true },
            IsVip = true,
        };

        var predicate = spec.CreateFilterExpression(filter);
        return customers.Where(predicate).ToList();
        // --8<-- [end:query]
    }
}
// --8<-- [end:full]
