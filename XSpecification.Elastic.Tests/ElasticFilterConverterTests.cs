using System;
using System.Collections;
using System.Linq;

using AutoFixture;
using AutoFixture.Kernel;

using FluentAssertions;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

using NUnit.Framework;

using XSpecification.Core;
using XSpecification.Elastic.Tests.Specs;
using XSpecification.Elasticsearch;
using XSpecification.Elasticsearch.Handlers;

namespace XSpecification.Elastic.Tests
{
    [TestFixture]
    public class ElasticFilterConverterTests
    {
        private ServiceProvider _serviceProvider = null!;

        [OneTimeSetUp]
        public void SetUp()
        {
            var services = new ServiceCollection();
            services.AddLogging(c =>
            {
                c.AddConsole().AddDebug();
                c.SetMinimumLevel(LogLevel.Trace);
            });

            services.AddElasticSpecification(cfg =>
            {
                cfg.AddSpecification<ElasticTestSpec>();
                cfg.AddSpecification<UnhandledTestSpec>();
                cfg.AddSpecification<IncompatibleElasticTestSpec>();

                cfg.FilterHandlers.AddBefore<ConstantFilterHandler>(typeof(TestFilterHandler));
                cfg.FilterHandlers.AddAfter<NullableFilterHandler>(typeof(TestFilterHandler2));

                // for coverage
                var enumerator = ((IEnumerable)cfg.FilterHandlers).GetEnumerator();
                enumerator.MoveNext();
                enumerator.Current.Should().NotBeNull();
                enumerator.Reset();
            });

            _serviceProvider = services.BuildServiceProvider();
        }

        [OneTimeTearDown]
        public void TearDown()
        {
            _serviceProvider.Dispose();
        }

        [Test]
        public void Ensure_Converters_Dont_Throw()
        {
            var spec = _serviceProvider.GetRequiredService<ElasticTestSpec>();

            var fixture = new Fixture();
            fixture.Behaviors.OfType<ThrowingRecursionBehavior>().ToList()
                   .ForEach(b => fixture.Behaviors.Remove(b));
            fixture.Behaviors.Add(new OmitOnRecursionBehavior(2));
            fixture.Customize<INullableFilter>(c => c.With(f => f.IsNull, false).With(f => f.IsNotNull, false));

            var context = new SpecimenContext(fixture);
            for (var i = 0; i < 10; i++)
            {
                var filter = context.Create<ElasticTestFilter>();
                var query = spec.CreateFilterQuery(filter);
                query.Should().NotBeNull();
            }
        }

        [Test]
        public void Ensure_Unhandled_Throws()
        {
            var spec = _serviceProvider.GetRequiredService<UnhandledTestSpec>();

            var filter = new ElasticTestFilter();

            Assert.That<Action>(() => { spec.CreateFilterQuery(filter); },
                Throws.InstanceOf<InvalidOperationException>().And.Message.Contains(nameof(ElasticTestFilter.Explicit)));
        }

        [Test]
        public void Ensure_Incompatible_Throws()
        {
            var spec = _serviceProvider.GetRequiredService<IncompatibleElasticTestSpec>();

            var filter = new IncompatibleElasticTestFilter { Incompatible = [1, 2] };

            var act = () => spec.CreateFilterQuery(filter);
            var ex = act.Should().Throw<AggregateException>().Which;
            ex.Message.Should().Contain(nameof(IncompatibleElasticTestFilter.Incompatible));
            ex.InnerException.Should().BeOfType<InvalidOperationException>()
              .Which.Message.Should().ContainEquivalentOf("incompatible");
        }

        [Test]
        public void Ensure_Validation_Throws()
        {
            Assert.That<Action>(() =>
                {
                    _serviceProvider.ValidateSpecifications();
                },
                Throws.InstanceOf<AggregateException>()
                      .And.Message.Contains("are not mapped"));
        }
    }
}
