using Elastic.Clients.Elasticsearch.QueryDsl;

namespace XSpecification.Elasticsearch;

public interface ISpecification
{
    Query CreateFilterQuery(object filter);
}
