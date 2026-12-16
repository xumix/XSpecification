// --8<-- [start:full]
using System.Text.Json.Serialization;
using Elastic.Clients.Elasticsearch;
using Elastic.Clients.Elasticsearch.QueryDsl;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using XSpecification.Core;
using XSpecification.Elasticsearch;
using XSpecification.Elasticsearch.Pipeline;

namespace DocsExamples.QuickStartElastic;

public sealed class CustomerDoc
{
    public int Id { get; set; }
    public string FullName { get; set; } = string.Empty;
    public string Bio { get; set; } = string.Empty;

    [JsonPropertyName("account_tier")]
    public string Tier { get; set; } = string.Empty;
}

// --8<-- [start:filter]
public sealed class CustomerFilter
{
    public StringFilter Search { get; set; } = new();
    public StringFilter Tier { get; set; } = new();
}
// --8<-- [end:filter]

// --8<-- [start:spec]
public sealed class CustomerSpec : SpecificationBase<CustomerDoc, CustomerFilter>
{
    public CustomerSpec(
        ILogger<CustomerSpec> logger,
        ElasticSpecificationConfiguration configuration,
        IFilterHandlerPipeline pipeline)
        : base(logger, configuration, pipeline)
    {
        OrGroup(f => f.Search, m => m.FullName, m => m.Bio);
        ConfigureField(m => m.FullName, isFullText: true, boost: 2.0f);
        ConfigureField(m => m.Bio, isFullText: true);
    }
}
// --8<-- [end:spec]

public static class Program
{
    public static async Task<IReadOnlyCollection<CustomerDoc>> RunAsync(
        ElasticsearchClient client,
        CancellationToken cancellationToken)
    {
        // --8<-- [start:di]
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddElasticSpecification(cfg =>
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
            Search = new StringFilter("enterprise") { Contains = true },
            Tier = "gold",
        };

        Query query = spec.CreateFilterQuery(filter);
        var response = await client.SearchAsync<CustomerDoc>(
            s => s.Query(query).Size(100),
            cancellationToken);

        return response.Documents;
        // --8<-- [end:query]
    }
}
// --8<-- [end:full]
