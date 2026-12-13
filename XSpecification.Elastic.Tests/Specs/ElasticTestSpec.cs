using System;
using System.Globalization;

using Elastic.Clients.Elasticsearch;
using Elastic.Clients.Elasticsearch.QueryDsl;

using Microsoft.Extensions.Logging;

using XSpecification.Elasticsearch;
using XSpecification.Elasticsearch.Pipeline;

namespace XSpecification.Elastic.Tests.Specs;

public class ElasticTestSpec : SpecificationBase<ElasticTestModel, ElasticTestFilter>
{
    /// <inheritdoc />
    public ElasticTestSpec(
        ILogger<ElasticTestSpec> logger,
        ElasticSpecificationConfiguration configuration,
        IFilterHandlerPipeline handlerPipeline)
        : base(logger, configuration, handlerPipeline)
    {
        IgnoreField(f => f.Ignored);
        HandleField(f => f.Explicit, m => m.UnmatchingProperty);
        HandleField(f => f.Conditional, (prop, filter) =>
        {
            if (filter.Conditional)
            {
                return CreateQueryFromFilterProperty(prop, f => f.Name, filter.Conditional.ToString());
            }

            if (!filter.Conditional && filter.Id == 312)
            {
                Query q1 = new TermQuery(
                    GetIndexFieldName(f => f.Date),
                    FieldValue.String(DateTime.Today.ToString("O", CultureInfo.InvariantCulture)));
                Query q2 = new TermQuery(GetIndexFieldName(f => f.UnmatchingProperty), FieldValue.Long(123));
                return q1 && q2;
            }

            return null;
        });
        HandleField(f => f.NameOrListName, (prop, filter) =>
        {
            var ne = CreateQueryFromFilterProperty(prop, f => f.Name, filter.NameOrListName);
            var le = CreateQueryFromFilterProperty(prop, f => f.ListName, filter.NameOrListName);

            if (ne != null && le != null)
            {
                return CombineOr([ne, le]);
            }

            return ne ?? le;
        });
    }
}
