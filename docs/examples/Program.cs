using System.Reflection;
using XSpecification.Core;
using XSpecification.Elasticsearch;
using XSpecification.Linq;

var assemblies = new (string Key, Assembly Assembly)[]
{
    ("core", typeof(BoolFilter).Assembly),
    ("linq", typeof(LinqSpecificationConfiguration).Assembly),
    ("elasticsearch", typeof(ElasticSpecificationConfiguration).Assembly),
};

foreach (var (key, assembly) in assemblies)
{
    var names = assembly.GetExportedTypes()
        .Where(t => !t.IsNested)
        .Select(t => t.Name.Split('`')[0])
        .Distinct(StringComparer.Ordinal)
        .OrderBy(n => n, StringComparer.Ordinal);

    foreach (var name in names)
    {
        Console.WriteLine($"{key}:{name}");
    }
}
