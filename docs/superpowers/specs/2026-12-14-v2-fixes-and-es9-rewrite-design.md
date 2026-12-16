# XSpecification 2.0 — Стабилизация ядра, очистка LINQ и перенос Elasticsearch на ES 9.6.1

**Дата:** 2026-12-14  
**Ветка:** `2.0`  
**Статус:** Согласовано

---

## 1. Контекст и цель (Intent & Why)

Ветка `2.0` после крупного рефакторинга (`7b5a30f`) оказалась в несогласованном состоянии: в репозиторий попали неподключённые прослойки (`XSpecification.Elasticsearch.Abstractions`, `XSpecification.Elasticsearch.V8`, `XSpecification.SourceGenerator`), часть новых фич (`BoolFilter`, `OrGroup`/`AndGroup`) либо не работает в runtime, либо не компилируется на фильтр-примитивах, `XSpecification.Elasticsearch` всё ещё держится на устаревшем NEST 7.x и имеет критическую деградацию производительности на логировании, а тесты проверяют лишь отсутствие исключений.

**Цель работы** — привести `XSpecification 2.0` к компактной, надёжной и честной библиотеке из трёх пакетов (`Core`, `Linq`, `Elasticsearch`), в которой:
- все заявленные фильтр-примитивы и хелперы работают одинаково и корректно в LINQ и Elasticsearch;
- `XSpecification.Elasticsearch` полностью переписан напрямую на официальный клиент `Elastic.Clients.Elasticsearch 9.6.1` без лишнего AST-слоя и без `NEST` / `Newtonsoft.Json`;
- `XSpecification.Linq` избавлен от тяжёлой связки `LinqKit.Core` + `Linq.Expression.Optimizer` (+ транзитивный `FSharp.Core`);
- сохранён рабочий путь миграции с 1.x через `[Obsolete]`-конструкторы `IOptions<Options>`;
- тесты проверяют реальный результат фильтрации (SQLite + сериализованный JSON Elasticsearch), а документация на 100% соответствует фактическому API.

---

## 2. Цели, не-цели и анти-цели

### Цели (Goals)
1. **Удалить незавершённые/лишние проекты:** `XSpecification.Elasticsearch.Abstractions`, `XSpecification.Elasticsearch.V8`, `XSpecification.SourceGenerator` (включая их ссылки из `XSpecification.slnx` и `Directory.Packages.props`).
2. **Закрыть все критические баги ядра и пайплайна:**
   - рабочая поддержка `BoolFilter` в обоих бэкендах;
   - устранение конфликта `ConstantFilterHandler` и `EnumerableFilterHandler` для `T[]`/`List<T>`/`IEnumerable<T>`;
   - исправление сигнатур `OrGroup`/`AndGroup` под разные типы свойства фильтра и модели (`<TFilterProp, TModelProp>`) и перенос общей логики в `Core`;
   - исправление `Clone()`/`Reset()`/`IsEmpty()`/`IListFilter.Values` у `ListFilter<T>` и `RangeFilter<T>`, выделение `NullableFilterBase`;
   - предсказуемый контракт `NullableFilterHandler` (сочетания `IsNotNull + Range/String/List/Bool` работают, `ListFilter { IsNotNull = true }` на non-nullable поле не даёт `false`);
   - корректная обработка `UseStartAsEquals` при `Start == null`, индексаторов и `new`-свойств в `TModel`/`TFilter`, `UnaryExpression` в `modelProp`, корректное логирование `modelProp.Body`, `volatile` для `_unhandledPropertiesChecked`, корректная проверка типов в `CreateResultFromFilterProperty`;
   - исправление DI-регистрации (`ISpecification` указывает на тот же синглтон, раздельные конфиги LINQ/ES, рабочий мост `IOptions<Options>`).
3. **Упростить `XSpecification.Linq`:** полностью убрать `LinqKit.Core` и `Linq.Expression.Optimizer` (и транзитивный `FSharp.Core`), перевести `LinqFilterContext`, `CombineResults` и `SpecificationCompositionExtensions` на `ParameterVisitor`.
4. **Переписать `XSpecification.Elasticsearch` на `Elastic.Clients.Elasticsearch 9.6.1`:**
   - вернуть `PackageId = XSpecification.Elasticsearch`;
   - удалить `NEST`, `Elasticsearch.Net`, `Newtonsoft.Json` и `NestQueryBackend.cs`;
   - разрешение имён полей через `System.Text.Json` (`[JsonPropertyName]` + переопределяемый `virtual JsonNamingPolicy FieldNamingPolicy`);
   - чистая модель без кастомных атрибутов + fluent-настройка `ConfigureField(...)` в спецификации (full-text, `Boost`, `DisableScoring`);
   - полноценно задействовать `QueryContext.DisableScoring` с плоским `BoolQuery`-сборщиком (`Must`/`Filter`/`MustNot`/`Should`);
   - поддержать `IsExclusive`, `DateTime`/`DateTimeOffset`/`DateOnly`, корректное преобразование `FieldValue` и экранирование wildcard `*`, `?`, `\`;
   - устранить безусловный `ToPrettyString()` (ленивый вызов под `IsEnabled(LogLevel.Debug)` + один кэшированный сериализатор).
5. **Починить NuGet-упаковку и анализаторы:** убрать сломанный `CopyProjectReferencesToPackage`, почистить `Directory.Build.props` (вернуть контроль `CS8618`, `CA1873` и др., удалить неиспользуемый `StyleCop.Analyzers.ruleset`, убрать `NSubstitute`).
6. **Переписать тесты на проверку поведения:** детерминированные тесты на реальных выборках в EF Core SQLite и проверки сериализованного Elasticsearch Query JSON для каждого хендлера, примитива, флага и композиции.
7. **Актуализировать документацию:** `README.md`, `MIGRATION.md`, `CHANGELOG.md`, `CONTRIBUTING.md`, `docs/*` строго по итоговому коду (без битых ссылок и некомпилируемых примеров).

### Не-цели (Non-goals)
- Поддержка NEST 7.x в ветке 2.0 (для NEST 7.x остаётся ветка/пакеты 1.x).
- Реализация Roslyn Source Generator и Native AOT в 2.0 (отложено на 2.1+).
- Полноценный DDD-композитор спецификаций поверх разных `TFilter` (остаётся композиция спецификаций с общими `TModel`, `TFilter`).
- Добавление реальных интеграционных тестов против поднятого контейнера Elasticsearch (проверяем сгенерированный JSON DSL через `RequestResponseSerializer`).

### Анти-цели (Anti-goals — что будет считаться провалом)
- Любой фильтр-примитив (`BoolFilter`, `RangeFilter.IsExclusive`, `IsNotNull + Range`, `T[]`), который молча игнорируется и возвращает нефильтрованный набор данных.
- Появление вложенных `bool.must -> bool.filter -> bool.must` матрёшек в сгенерированном ES JSON при обычной комбинации фильтров.
- Безусловная сериализация ES-запросов или создание `ElasticsearchClient` на горячем пути при выключенном `LogLevel.Debug`.
- Падение EF Core из-за `Expression.Invoke` при использовании результатов `CreateFilterExpression`, `OrGroup`, `AndGroup` или `SpecificationCompositionExtensions`.
- Дублирование `XSpecification.Core.dll` внутри пакетов `XSpecification.Linq.nupkg` / `XSpecification.Elasticsearch.nupkg`.

---

## 3. Ограничения (Constraints)

- **Целевые фреймворки:** `net8.0;net10.0` для всех библиотек и тестовых проектов; `XSpecification.Benchmarks` — `net8.0` (или `net10.0`, на усмотрение исполнителя — см. §6).
- **Версии пакетов:** фиксируются централизованно в `Directory.Packages.props` (`ManagePackageVersionsCentrally=true`); клиент Elasticsearch — `Elastic.Clients.Elasticsearch` версии `9.6.1` (уже задана в коммите `9b152b7`).
- **Сборка:** `TreatWarningsAsErrors=true`, `Nullable=enable` во всех проектах (включая тесты — убрать `#nullable disable` из тестов).
- **Совместимость 1.x (явное решение заказчика):** `[Obsolete]`-конструкторы `SpecificationBase(..., IOptions<Options>, ...)` и тип `XSpecification.Core.Options` **сохраняются** до 3.0 и должны успешно резолвиться из DI после `AddLinqSpecification` / `AddElasticSpecification`.
- **Потокобезопасность:** спецификации и пайплайны регистрируются как DI-синглтоны и должны быть безопасны при конкурентном использовании из многих потоков.

---

## 4. Рассмотренные подходы (Approaches)

### Подход 1 — Плоский пайплайн, единый `Core` и плоский `BoolQuery`-сборщик *(выбран заказчиком)*
- Общие механики (`NullableFilterBase`, `OrGroup`/`AndGroup`, единый контракт `CanHandle`/`next`) выносятся в `Core`; LINQ полностью освобождается от `LinqKit`/`Optimizer`/`FSharp.Core`; `XSpecification.Elasticsearch` строится напрямую на `Elastic.Clients.Elasticsearch 9.6.1` с плоским сборщиком `BoolQuery` (`Must`/`Filter`/`MustNot`/`Should`), `JsonNamingPolicy` и fluent-конфигурацией полей `ConfigureField`.
- **Плюсы:** чистый плоский ES JSON с кэшируемым `bool.filter`, отсутствие дублирования между бэкендами, минимальное дерево зависимостей, прозрачные тесты.
- **Трейдофф:** breaking change в `LinqFilterContext.Expression` (`Expression<Func<TModel, bool>>?` вместо `LinqKit.ExpressionStarter<TModel>`) и полная замена NEST-типов в `XSpecification.Elasticsearch` (ожидаемо для мажорного релиза 2.0).

### Подход 2 — Минимально-инвазивный порт 1-в-1 поверх старого каркаса *(отклонён)*
- Точечные правки багов в `Core`, сохранение дублированных `OrGroup`/`AndGroup` и `IsNull`/`IsNotNull`, портирование ES-хендлеров 1-в-1 с попарной обёрткой каждого запроса в `BoolQuery` при `DisableScoring`.
- **Почему отклонён:** даёт избыточно вложенный ES JSON (`bool.must[bool.filter[...]]`), оставляет дублирование в коде и усложняет проверку сгенерированного DSL в тестах при сравнимых трудозатратах.

---

## 5. Детальная спецификация изменений

### 5.1 Структура решения и пакеты

**Удалить из репозитория и `XSpecification.slnx`:**
- `XSpecification.Elasticsearch.Abstractions/`
- `XSpecification.Elasticsearch.V8/`
- `XSpecification.SourceGenerator/`

**Удалить из `Directory.Packages.props`:**
- `LinqKit.Core`, `Linq.Expression.Optimizer`
- `NEST`, `Elasticsearch.Net`, `Newtonsoft.Json`
- `Microsoft.CodeAnalysis.CSharp`, `Microsoft.CodeAnalysis.Analyzers`
- `NSubstitute` (не используется в тестах)

**Остающиеся production-пакеты (3 штуки):**
1. `XSpecification.Core` (`PackageId = XSpecification.Core`) — зависит только от `Microsoft.Extensions.DependencyInjection.Abstractions`.
2. `XSpecification.Linq` (`PackageId = XSpecification.Linq`) — зависит от `XSpecification.Core` (`ProjectReference`), `Microsoft.Extensions.Logging.Abstractions`, `Microsoft.Extensions.Options` (для `[Obsolete]`-конструктора).
3. `XSpecification.Elasticsearch` (**вернуть `PackageId = XSpecification.Elasticsearch`**, убрать `.Nest`) — зависит от `XSpecification.Core` (`ProjectReference`), `Elastic.Clients.Elasticsearch` (`9.6.1`), `Microsoft.Extensions.Logging.Abstractions`, `Microsoft.Extensions.Options` (для `[Obsolete]`-конструктора).

**Упаковка NuGet:**
- Удалить таргет `CopyProjectReferencesToPackage` и свойство `<TargetsForTfmSpecificContentInPackage>` из `XSpecification.Linq.csproj` и `XSpecification.Elasticsearch.csproj` — `XSpecification.Core` публикуется и подключается как нормальная транзитивная NuGet-зависимость.

---

### 5.2 `XSpecification.Core`

#### Фильтр-примитивы
- **Выделить `public abstract class NullableFilterBase : INullableFilter`** *(решение автора спеки)*:
  - Содержит взаимоисключающие свойства `IsNull` и `IsNotNull` (установка одного в `true` сбрасывает другое в `false`), `protected void ResetNullChecks()`, `protected bool HasNullCheck => IsNull || IsNotNull`.
  - Унаследовать `BoolFilter`, `StringFilter`, `ListFilter<T>`, `RangeFilter<T>` от `NullableFilterBase` (сохраняя все существующие публичные интерфейсы `INullableFilter`, `IListFilter`, `IRangeFilter`, `ICloneable`).
- **`ListFilter<T>`:**
  - `Reset()` сбрасывает `IsNotNull`, `IsNull`, `IsInverted = false`, `Values = null`.
  - `Clone()` копирует `IsNotNull`, `IsNull`, `IsInverted` и делает **глубокую копию списка** (`Values = Values != null ? new List<T>(Values) : null`).
  - `IListFilter.Values` setter: принимает любой `IEnumerable` (`null` → `Values = null`; `List<T>` → копия или присвоение; другой `IEnumerable<T>` → `ToList()`; нетипизированный `IEnumerable` → `Cast<T>().ToList()`), не падает с `InvalidCastException` на `T[]`.
  - **Семантика `Values == null` vs `Values = []` (явный контракт)** *(решение автора спеки)*:
    - `Values == null` → список не задан (`IsEmpty() == true`) — условие `IN (...)` не добавляется.
    - `Values = []` (пустая, но не-`null` коллекция) → явно передано пустое множество (`IsEmpty() == false`, `Count == 0`) — условие «входит в пустое множество» (`false` в LINQ / `MatchNoneQuery` в ES; при `IsInverted == true` — `true` / `MatchAllQuery`).
- **`RangeFilter<T>`:**
  - `Clone()` копирует `Start`, `End`, `IsExclusive`, `IsNotNull`, `IsNull`, `UseStartAsEquals`.
  - `Reset()` сбрасывает все перечисленные поля (включая `IsExclusive = false`).
  - `ToString()` включает `IsExclusive`.
- **`BoolFilter`:**
  - Без изменений контракта (`Value` (`bool?`), `IsNull`, `IsNotNull`, `HasValue()`, `Reset()`, `Clone()`, implicit `bool -> BoolFilter`), переводится на `NullableFilterBase`.

#### `SpecificationBase<TModel, TFilter, TResult>`
- **Безопасная рефлексия свойств:**
  - `FilterProperties`: только публичные экземплярные не-индексаторные читаемые свойства (`GetIndexParameters().Length == 0 && CanRead`).
  - `ModelProperties`: только публичные экземплярные не-индексаторные свойства; при `new`-перекрытии свойства в наследнике выбирать свойство наиболее производного типа (не падать на `ToDictionary`).
- **Потокобезопасность, валидация входа и `DisablePropertyAutoHandling = true`:**
  - `CreateFilterResult(TFilter filter)`: `ArgumentNullException.ThrowIfNull(filter)`.
  - `_unhandledPropertiesChecked`: пометить `volatile`.
  - **Строгий режим `DisablePropertyAutoHandling = true` (решение заказчика):** в конструкторе `SpecificationBase` при `disablePropertyAutoHandling == true` в `_unmatchedProps` (`UnhandledFilterProperties`) помещаются **все** свойства `FilterProperties` (а не только отсутствующие в `ModelProperties`). Разработчик обязан явно покрыть каждое свойство через `HandleField`, `IgnoreField`, `OrGroup` или `AndGroup`, иначе `CheckUnhandledProperties()` / `ValidateSpecifications()` бросит `InvalidOperationException`. При `disablePropertyAutoHandling == false` поведение прежнее: в `_unmatchedProps` попадают только свойства, которых нет в `ModelProperties`.
- **Общие `OrGroup` и `AndGroup` в `Core`:**
  - Добавить абстрактные/виртуальные методы комбинации в `XSpecification.Core.SpecificationBase<TModel, TFilter, TResult>`:
    - `protected abstract TResult CombineAnd(IReadOnlyCollection<TResult> results);` (заменяет/объединяется с `CombineResults`: `CombineResults` по умолчанию вызывает `CombineAnd(results)` или остаётся, а `CombineAnd`/`CombineOr` используются группами).
    - `protected abstract TResult CombineOr(IReadOnlyCollection<TResult> results);`
  - Перенести в `Core` оба хелпера с **двумя** типовыми параметрами:
    ```csharp
    protected void OrGroup<TFilterProp, TModelProp>(
        Expression<Func<TFilter, TFilterProp>> filterProp,
        params Expression<Func<TModel, TModelProp>>[] modelProps)

    protected void AndGroup<TFilterProp, TModelProp>(
        Expression<Func<TFilter, TFilterProp>> filterProp,
        params Expression<Func<TModel, TModelProp>>[] modelProps)
    ```
  - Валидация: `filterProp` и `modelProps` не `null`, `modelProps.Length > 0`, ни один элемент `modelProps` не `null`. При 0 ненулевых результатах хендлер возвращает `default`, при 1 — сам результат, при >1 — `CombineOr` / `CombineAnd`.
- **Проверка совместимости типов и `modelProp`:**
  - Извлечение `PropertyInfo` из `modelProp` делать через `ReflectionHelper.GetPropertyInfo(modelProp)` (корректно разворачивает `UnaryExpression` при boxing/convert, вместо `(modelProp.Body as MemberExpression)!`).
  - Исправить поломку `GetPropertyFilterType` + `CheckTypeCompatibility` для:
    1. обычных коллекций `T[]`/`List<T>` (не разворачивать `propType` до `elementType` перед `IsInstanceOfType`, проверять совместимость типа элемента с типом свойства модели);
    2. явных вызовов `CreateResultFromFilterProperty(prop, modelProp, customValue)` в `HandleField` (например, `filter.Conditional.ToString()` против `m => m.Name` или `new StringFilter(...)` против `m => m.Name`): проверять совместимость `sourceValue` с **целевым `modelProp`** (а не требовать совпадения с исходным `filterProp.PropertyType`), при этом несовместимые фильтры вроде `ListFilter<int>` → `DateTime?` по-прежнему должны бросать `AggregateException` с именем свойства фильтра.
- **Логирование ошибок:** в `CreateResultFromFilterProperty` обоих бэкендов логировать `modelProp.Body`, а не `modelProp.Name` (которое всегда `null`).

#### Конфигурация и DI (`SpecificationConfiguration`, `Options`, `RegistrationConfigurator`)
- `SpecificationConfiguration` сделать не-`sealed` (`public class SpecificationConfiguration`, исправить XML-доки — это класс, не `record`), оставить `DisablePropertyAutoHandling`.
- В `XSpecification.Linq` добавить `public sealed class LinqSpecificationConfiguration : SpecificationConfiguration { }`.
- В `XSpecification.Elasticsearch` добавить `public sealed class ElasticSpecificationConfiguration : SpecificationConfiguration { public bool DisableScoring { get; set; } = true; }` *(решение автора спеки: `DisableScoring = true` по умолчанию для структурированных фильтров — см. §5.5)*.
- `XSpecification.Core.Options` остаётся `[Obsolete]`.
- В `AddLinqSpecification` и `AddElasticSpecification`:
  - регистрировать соответствующий `*SpecificationConfiguration` как синглтон;
  - регистрировать `IOptions<Options>` через `services.TryAddSingleton(Microsoft.Extensions.Options.Options.Create(new Options { DisablePropertyAutoHandling = configuration.DisablePropertyAutoHandling }))`, чтобы `[Obsolete]`-конструкторы 1.x реально работали из DI *(решение автора спеки: если в одном DI-контейнере используются оба бэкенда со старыми `IOptions<Options>`-конструкторами, первый вызов задаёт `Options`, а новые 2.0-спецификации полностью изолированы через `LinqSpecificationConfiguration` / `ElasticSpecificationConfiguration`)*.
- В `RegistrationConfigurator<TSpec, TFilterCollection>`:
  - **интерфейс `IRegistrationConfigurator<out TFilterCollection>` сохраняется без изменения числа типовых параметров (решение заказчика)** ради source-совместимости с 1.x;
  - в `AddSpecification<TSpecification>()` и `AddSpecifications(params Type[])` добавить немедленную runtime-проверку: каждый переданный тип должен быть неабстрактным классом, реализующим `TSpec` (`!specType.IsClass || specType.IsAbstract || !typeof(TSpec).IsAssignableFrom(specType)` → `ArgumentException` прямо на этапе регистрации в DI);
  - регистрировать `TSpec` как делегат на синглтон:
    ```csharp
    _services.AddSingleton(specification);
    _services.AddSingleton(typeof(TSpec), sp => sp.GetRequiredService(specification));
    ```
    чтобы `ValidateSpecifications()` валидировал и прогревал реальные синглтон-инстансы.

#### Чистка `Core`
- Удалить из `ReflectionHelper.cs` неиспользуемые `CallGenericMethod`, `GetMethodInfo` (вместе с опечаткой `"Ambigous"`) и неиспользуемый ключ `Contains` из `TypeMethods`.
- Удалить `[Obsolete]`-метод `ExpressionExtensions.CreateClousre`? *Нет — оставим на 2.0 как уже помеченный до 3.0 (решение автора спеки: минимально ломаем мигрирующих с 1.x).*

---

### 5.3 Единый контракт пайплайна хендлеров (LINQ и Elasticsearch)

Чтобы оба бэкенда вели себя идентично и не возникало конфликтов между хендлерами:

1. **Все хендлеры определяют применимость по runtime-типу `context.FilterPropertyValue`** (а не по `context.FilterProperty.PropertyType`), чтобы кастомные `HandleField` могли подменять значение на любой `IFilter` или примитив.
2. **Порядок хендлеров по умолчанию** (одинаковый в LINQ и ES):
   1. `ConstantFilterHandler` — матчит `FilterPropertyValue is not IFilter && (FilterPropertyValue is string || FilterPropertyValue is not IEnumerable)`.
   2. `EnumerableFilterHandler` — матчит `FilterPropertyValue is IEnumerable && FilterPropertyValue is not string && FilterPropertyValue is not IFilter`.
   3. `NullableFilterHandler` — матчит `FilterPropertyValue is INullableFilter`.
   4. `BoolFilterHandler` *(новый)* — матчит `FilterPropertyValue is BoolFilter`.
   5. `ListFilterHandler` — матчит `FilterPropertyValue is IListFilter`.
   6. `StringFilterHandler` — матчит `FilterPropertyValue is StringFilter`.
   7. `RangeFilterHandler` — матчит `FilterPropertyValue is IRangeFilter`.
3. **Правило остановки (`short-circuit`) в `NullableFilterHandler`:**
   - Если `filter.IsNull == true`: добавляет проверку на `null` (`m.Prop == null` / `must_not exists`, либо `AlwaysFalse` в LINQ на non-nullable поле) и **НЕ вызывает `next(context)`** (дальнейшие проверки значения бессмысленны, если ищем `NULL`).
   - Если `filter.IsNotNull == true`: добавляет проверку на не-`null` (в LINQ — только если `propertyType.IsNullable()`, в ES — `ExistsQuery`) и **ВЫЗЫВАЕТ `next(context)`**! Таким образом, `new RangeFilter<DateTime> { Start = ..., IsNotNull = true }`, `new StringFilter("abc") { IsNotNull = true }`, `new BoolFilter { Value = true, IsNotNull = true }` применяют **оба** условия через `AND`.
   - Если оба `false`: просто вызывает `next(context)`.
   - Исключение для `StringFilter { IsNull = true, IsInverted = true }`: в `StringFilter` `IsInverted` применим к `IsNull`/`IsNotNull`? *Решение автора спеки:* для единообразия со всеми `INullableFilter` (`ListFilter`, `RangeFilter`, `BoolFilter`) `IsNull`/`IsNotNull` обрабатываются единообразно в `NullableFilterHandler` (для инверсии `IsNull` существует явный `IsNotNull`); мёртвые ветки `IsNull`/`IsNotNull` из `StringFilterHandler` удаляются, а `StringFilterHandler` при `stringFilter.IsEmpty()` возвращает `null`.
4. **Проверка пустоты в `ListFilterHandler`, `RangeFilterHandler`, `StringFilterHandler`, `BoolFilterHandler`:**
   - `BoolFilterHandler`: если `boolFilter.Value is not bool boolValue` → `null` (не добавляет условие, т.к. `IsNull`/`IsNotNull` уже обработал `NullableFilterHandler`). Иначе строит равенство с `boolValue` (в LINQ с учётом `bool?` модели; в ES — `TermQuery(field, boolValue)`).
   - `ListFilterHandler`: если `listFilter.IsEmpty()` (т.е. `Values == null`) → `null`. Если `Values` не `null`, но пуст (`Count == 0`): LINQ строит `false` (или `true` при `IsInverted`); ES строит `MatchNoneQuery` (или `MatchAllQuery` при `IsInverted`, либо `TermsQuery` с пустым списком). *(Деталь представления пустого списка в ES: `MatchNoneQuery` / `MatchAllQuery` — чище и быстрее; решение автора спеки.)*
   - `RangeFilterHandler`: если `UseStartAsEquals` и `Start == null` → игнорировать `UseStartAsEquals` (не падать на `null` в `ConstantFilterHandler`) либо вернуть `null` если и `End == null`; если `Start == null && End == null` → `null`.
   - `StringFilterHandler`: если `string.IsNullOrEmpty(filter.Value)` → `null`.

---

### 5.4 `XSpecification.Linq` (без `LinqKit` и `Linq.Expression.Optimizer`)

- **Удалить зависимости:** `LinqKit.Core`, `Linq.Expression.Optimizer`.
- **Удалить мёртвый код:** `KnownExpressions<TModel>.DoNothing` (и сам файл `KnownExpressions.cs`, заменив единственное использование на `static readonly Expression<Func<TModel, bool>>` или прямое `static _ => false` в `NullableFilterHandler`); в `EnumerableFilterHandler` заменить `FrozenDictionary` с 1 ключом на `static readonly MethodInfo ContainsMethod`.
- **`LinqFilterContext<TModel>`:**
  ```csharp
  public class LinqFilterContext<TModel> : Context
  {
      public Expression<Func<TModel, bool>>? Expression { get; set; }

      public void And(Expression<Func<TModel, bool>> predicate)
      {
          ArgumentNullException.ThrowIfNull(predicate);
          Expression = Expression == null
              ? predicate
              : ParameterVisitor.AndAlso(Expression, predicate);
      }

      public void Or(Expression<Func<TModel, bool>> predicate)
      {
          ArgumentNullException.ThrowIfNull(predicate);
          Expression = Expression == null
              ? predicate
              : ParameterVisitor.OrElse(Expression, predicate);
      }
  }
  ```
- **`SpecificationBase<TModel, TFilter>` (LINQ):**
  - Основной конструктор принимает `LinqSpecificationConfiguration`; `[Obsolete]`-конструктор принимает `IOptions<Options>` (конвертирует в `LinqSpecificationConfiguration`).
  - Удалить синхронную заглушку `CreateFilterExpressionAsync`.
  - `CombineAnd(results)` / `CombineResults(results)`: при 0 элементах возвращает `static _ => true`; при 1 — `results.First()`; при >1 — сворачивает через `ParameterVisitor.AndAlso`.
  - `CombineOr(results)`: сворачивает через `ParameterVisitor.OrElse`.
  - `OrGroup` / `AndGroup` наследуются из `Core.SpecificationBase`.
- **`SpecificationCompositionExtensions` (LINQ):**
  - `And` вызывает `ParameterVisitor.AndAlso(left.CreateFilterExpression(filter), right.CreateFilterExpression(filter))`.
  - `Or` вызывает `ParameterVisitor.OrElse(left.CreateFilterExpression(filter), right.CreateFilterExpression(filter))`.
  - Результирующее дерево не содержит `Expression.Invoke` и транслируется EF Core напрямую через `.Where(expr)` без `.AsExpandable()`.

---

### 5.5 `XSpecification.Elasticsearch` (полная переписка на `Elastic.Clients.Elasticsearch 9.6.1`)

#### Публичный контракт `SpecificationBase<TModel, TFilter>` и `ISpecification`
- `ISpecification`:
  ```csharp
  public interface ISpecification
  {
      Query CreateFilterQuery(object filter);
  }
  ```
- `SpecificationBase<TModel, TFilter> : XSpecification.Core.SpecificationBase<TModel, TFilter, Query>, ISpecification`:
  - Конструкторы:
    - основной: `(ILogger<SpecificationBase<TModel, TFilter>> logger, ElasticSpecificationConfiguration configuration, IFilterHandlerPipeline handlerPipeline)`;
    - `[Obsolete]`: `(ILogger<SpecificationBase<TModel, TFilter>> logger, IOptions<Options> options, IFilterHandlerPipeline handlerPipeline)` — создаёт `ElasticSpecificationConfiguration { DisablePropertyAutoHandling = options.Value.DisablePropertyAutoHandling }` (с дефолтным `DisableScoring = true`).
  - Удалить синхронную заглушку `CreateFilterQueryAsync`.
  - **Разрешение имён полей (без `Newtonsoft.Json`):**
    - `protected virtual JsonNamingPolicy FieldNamingPolicy => JsonNamingPolicy.CamelCase;` (переопределяется в конкретной спецификации!).
    - `QueryHelpers.GetPropertyPath<T, TProp>(Expression<Func<T, TProp>> indexPath, JsonNamingPolicy? namingPolicy)`: для каждого сегмента `MemberExpression` в пути берёт `[JsonPropertyName]` (если задан на `PropertyInfo`), иначе применяет `namingPolicy?.ConvertName(prop.Name) ?? prop.Name`, и склеивает через `"."`.
    - Почистить XML-документацию в `ExpressionMemberVisitor.cs` (удалить остаток `Pp3.Common`).
  - **Fluent-конфигурация полей (`ConfigureField`):**
    ```csharp
    public sealed record ElasticFieldOptions(
        bool IsFullText = false,
        float? Boost = null,
        bool? DisableScoring = null);

    protected void ConfigureField<TModelProp>(
        Expression<Func<TModel, TModelProp>> modelProp,
        bool isFullText = false,
        float? boost = null,
        bool? disableScoring = null)
    ```
    - Хранится по ключу пути поля (`GetIndexFieldName(modelProp)`) в словаре спецификации (повторный вызов для того же поля перезаписывает или бросает — *решение автора спеки: перезаписывает, т.к. это конфигурация метаданных модели, а не регистрация обработчика фильтра; при этом передаётся в `QueryContext`*).
    - **Вычисление эффективного `DisableScoring` для свойства:**
      1. Если в `ConfigureField` явно задан `disableScoring.HasValue` → берётся он.
      2. Иначе, если в `ConfigureField` задано `isFullText == true` → `false` (полнотекстовый поиск участвует в релевантности).
      3. Иначе → `_configuration.DisableScoring` (по умолчанию `true` — структурированные фильтры идут в кэшируемый `bool.filter`).
    - **`Boost`:** применяется к создаваемому `Query` (свойство `Boost` типа `float?` в ES 9.x) **только** когда `Boost.HasValue && !context.DisableScoring` (в non-scoring `filter`-контексте `boost` не имеет смысла).

#### `QueryContext` и плоский `BoolQuery`-сборщик
- **`QueryContext : Context`:**
  - `public required string IndexFieldName { get; init; }`
  - `public bool DisableScoring { get; init; }`
  - `public bool IsFullText { get; init; }`
  - `public float? Boost { get; init; }`
  - Сбор результатов внутри пайплайна:
    - `public void AddQuery(Query query, bool? disableScoring = null)` — добавляет в `FilterQueries`, если `disableScoring ?? DisableScoring` равно `true` (и `query` не является `BoolQuery` с единственным `MustNot`, который можно сразу положить в `MustNotQueries`), иначе в `MustQueries`.
    - `public void AddMustNot(Query query)` — добавляет в `MustNotQueries`.
    - `public Query? BuildQuery()` — собирает плоский `Query` для одного свойства (если списки пустые — `null`; если 1 элемент в `MustQueries` и остальное пусто — сам элемент; иначе `BoolQuery` с непустыми `Must`/`Filter`/`MustNot`).
- **`CombineAnd(IReadOnlyCollection<Query> results)` / `CombineResults`:**
  - Собирает общие списки `must`, `filter`, `mustNot`.
  - Для каждого ненулевого `q` из `results`:
    - если `q` — `BoolQuery` без `Should`, `MinimumShouldMatch`, `Boost`, `QueryName`: «расплющивает» его `Must`, `Filter`, `MustNot` в соответствующие общие списки;
    - иначе добавляет `q` в `must`.
  - Возвращает:
    - если всё пусто → `new MatchAllQuery()`;
    - если `must.Count == 1 && filter.Count == 0 && mustNot.Count == 0` → `must[0]`;
    - иначе → один плоский `new BoolQuery` только с непустыми коллекциями `Must`/`Filter`/`MustNot`.
- **`CombineOr(IReadOnlyCollection<Query> results)`:**
  - Если все элементы `results` являются обёртками `BoolQuery { Filter = [inner] }` (т.е. все ветки `OrGroup` имеют `DisableScoring = true`): разворачивает внутренние запросы в `should`, строит `var orQuery = new BoolQuery { Should = should, MinimumShouldMatch = 1 }` и возвращает `new BoolQuery { Filter = [orQuery] }` (чтобы при последующем `CombineAnd` вся OR-группа попала в `bool.filter` без скоринга!).
  - Иначе (если хотя бы одна ветка scored): разворачивает одноэлементные `Filter`-обёртки или оставляет запросы как есть и возвращает `new BoolQuery { Should = branches, MinimumShouldMatch = 1 }` (попадает в `bool.must` со скорингом).
- **`SpecificationCompositionExtensions` (ES):**
  - `And(left, right, filter)` объединяет результаты через ту же плоскую функцию `CombineAnd([left.CreateFilterQuery(filter), right.CreateFilterQuery(filter)])`.
  - `Or(left, right, filter)` объединяет результаты через `CombineOr([left.CreateFilterQuery(filter), right.CreateFilterQuery(filter)])`.

#### Хендлеры `XSpecification.Elasticsearch/Handlers/` (напрямую на `Elastic.Clients.Elasticsearch.QueryDsl`)
- **`FieldValueConverter` (internal helper):**
  - Преобразует `object?` в `Elastic.Clients.Elasticsearch.FieldValue` без локалезависимых потерь:
    - `null` → `FieldValue.Null`
    - `bool` → `FieldValue.Boolean(b)`
    - `string` → `FieldValue.String(s)`
    - `sbyte`/`byte`/`short`/`ushort`/`int`/`uint`/`long` → `FieldValue.Long(...)` (и `ulong` → `FieldValue.Ulong` / `double` в зависимости от доступных фабрик в 9.6.1)
    - `float`/`double` → `FieldValue.Double(...)`
    - `decimal` → `FieldValue.Double((double)m)` *(решение автора спеки: JSON/ES numeric поля не имеют отдельного decimal-типа; задокументировать в XML-комментарии)*
    - `DateTime dt` → `FieldValue.String(dt.ToString("O", CultureInfo.InvariantCulture))`
    - `DateTimeOffset dto` → `FieldValue.String(dto.ToString("O", CultureInfo.InvariantCulture))`
    - `DateOnly d` → `FieldValue.String(d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture))`
    - `Guid g` → `FieldValue.String(g.ToString("D"))`
    - `Enum e` → `FieldValue.String(e.ToString())` *(или numeric, согласованно с `ToString` — решение автора спеки: `Convert.ToInt64(e)` vs `e.ToString()`; по умолчанию `System.Text.Json` сериализует enum как число, поэтому **число `Convert.ToInt64(e)`** лучше соответствует дефолту ES 9.x `System.Text.Json`!)*
    - fallback → `FieldValue.String(Convert.ToString(value, CultureInfo.InvariantCulture) ?? string.Empty)`.
- **`ConstantFilterHandler`:** строит `TermQuery(context.IndexFieldName) { Value = FieldValueConverter.Convert(value), Boost = effectiveBoost }`.
- **`BoolFilterHandler`:** при `Value is bool b` строит `TermQuery(context.IndexFieldName) { Value = b, Boost = effectiveBoost }`.
- **`EnumerableFilterHandler`:**
  - Приводит элементы к типу свойства модели (с учётом `Nullable<T>`), конвертирует в `FieldValue[]`.
  - 0 элементов → `new MatchNoneQuery()`;
  - 1 элемент → `new TermQuery(field) { Value = values[0], Boost = effectiveBoost }`;
  - >1 элементов → `new TermsQuery(field) { Terms = new TermsQueryField(values), Boost = effectiveBoost }`.
- **`ListFilterHandler`:**
  - Если `value.IsEmpty()` (`Values == null`) → ничего не добавляет.
  - Если `Values` не `null` и пуст: при `IsInverted` → ничего не добавляет (или `MatchAllQuery`), иначе → `MatchNoneQuery`.
  - Иначе строит запрос через `EnumerableFilterHandler.BuildQuery(context)`: при `IsInverted` кладёт в `context.AddMustNot(inner)`, иначе в `context.AddQuery(inner)`.
- **`NullableFilterHandler`:**
  - `IsNull == true` → `context.AddMustNot(new ExistsQuery(field))` и **не вызывает `next`**.
  - `IsNotNull == true` → `context.AddQuery(new ExistsQuery(field), disableScoring: true)` и **вызывает `next`**.
- **`StringFilterHandler`:**
  - Если `stringFilter.IsEmpty()` → ничего не добавляет.
  - Экранирование wildcard-ввода (`EscapeWildcard(string)`): экранирует `\`, `*`, `?` (`\` → `\\`, `*` → `\*`, `?` → `\?`) перед подстановкой в `WildcardQuery`.
  - Построение запроса:
    - `Contains` + `IsFullText` → `MatchQuery(field) { Query = val, Boost = effectiveBoost }`
    - `Contains` + `!IsFullText` → `WildcardQuery(field) { Value = $"*{EscapeWildcard(val)}*", Boost = effectiveBoost }`
    - `StartsWith` → `WildcardQuery(field) { Value = $"{EscapeWildcard(val)}*", Boost = effectiveBoost }` *(Примечание: при `StartsWith` на keyword/text используется `WildcardQuery` как в 1.x; либо `PrefixQuery` — оставляем `WildcardQuery` ради сохранения семантики, указанной в доках, или `PrefixQuery`? Решение автора спеки: `WildcardQuery` с экранированием для 100% согласованности с `EndsWith`/`Contains`)*
    - `EndsWith` → `WildcardQuery(field) { Value = $"*{EscapeWildcard(val)}", Boost = effectiveBoost }`
    - Equal (ни один из флагов) + `IsFullText` → `MatchPhraseQuery(field) { Query = val, Boost = effectiveBoost }`
    - Equal + `!IsFullText` → `TermQuery(field) { Value = val, Boost = effectiveBoost }`
  - Если `stringFilter.IsInverted`: кладёт в `context.AddMustNot(query)` (без `Boost`), иначе в `context.AddQuery(query)`.
- **`RangeFilterHandler`:**
  - Если `rangeFilter.Start == null && rangeFilter.End == null` → ничего не добавляет.
  - Если `rangeFilter.UseStartAsEquals && rangeFilter.Start != null`: строит `TermQuery(field) { Value = FieldValueConverter.Convert(rangeFilter.Start), Boost = effectiveBoost }`.
  - Иначе ветвление по `rangeFilter.ElementType`:
    - **Даты** (`DateTime`, `DateTimeOffset`, `DateOnly`): `DateRangeQuery(field)` с **`Gt`/`Lt`** при `IsExclusive == true` и **`Gte`/`Lte`** при `IsExclusive == false` (для `DateTime` — ISO-8601 / `DateMath`, для `DateTimeOffset` — ISO-8601 `"O"` с сохранением смещения, для `DateOnly` — `"yyyy-MM-dd"`).
    - **Числа** (остальные struct-типы): `NumberRangeQuery(field)` с **`Gt`/`Lt`** при `IsExclusive == true` и **`Gte`/`Lte`** при `IsExclusive == false` (`Convert.ToDouble(..., CultureInfo.InvariantCulture)`).
  - Применяет `effectiveBoost` и добавляет через `context.AddQuery(query)`.

#### Логирование и `ToPrettyString`
- В `QueryHelpers.ToPrettyString(this Query query)`:
  - Использовать **один ленивый статический** `ElasticsearchClient` (инициализированный `new ElasticsearchClientSettings(new Uri("http://localhost:9200"))` без реальных сетевых вызовов) и его `RequestResponseSerializer.SerializeToString(query)`.
- Во всех 6/7 хендлерах вызывать логирование строго под гардой:
  ```csharp
  if (_logger.IsEnabled(LogLevel.Debug))
  {
      LogCreated...(query.ToPrettyString());
  }
  ```

---

### 5.6 Анализаторы и гигиена сборки

- В `Directory.Build.props` и `Directory.Packages.props` **(решение заказчика)**:
  - Удалить пакет `StyleCop.Analyzers`, неиспользуемый файл `StyleCop.Analyzers.ruleset`, файл `stylecop.json` (вместе с блоком `AdditionalFiles` для него и записью в `XSpecification.slnx`) и ~150 подавленных `SA*`-кодов из `<NoWarn>`.
  - Оставить встроенные `.NET Analyzers` (`EnableNETAnalyzers=true`, `AnalysisMode=AllEnabledByDefault`, `EnforceCodeStyleInBuild=true`) + `.editorconfig` + `Roslynator.Analyzers` с `TreatWarningsAsErrors=true`.
  - Убрать из `<NoWarn>` критические предупреждения: `CS8618` (неинициализированные non-nullable свойства), `CA1873` (дорогие аргументы логирования), `CA1852`, `CA1859`, `CA1860`.
- В тестовых проектах убрать `#nullable disable` (включить полноценный NRT) и переименовать `LinqTestSpec` внутри `XSpecification.Elastic.Tests` в `ElasticTestSpec` (и `IncompatibleLinqTestSpec` → `IncompatibleElasticTestSpec`).

---

### 5.7 Стратегия тестирования

В обоих тестовых проектах (`XSpecification.Linq.Tests` и `XSpecification.Elastic.Tests`):
1. **Детерминированные тесты поведения на известных данных (не `.Should().NotBeNull()`):**
   - **LINQ (EF Core SQLite in-memory + in-memory `AsQueryable()`):** фиксированный набор из 5–10 моделей с известными полями (включая `null`, граничные значения диапазонов, разные регистры/подстроки, `bool` и `bool?`). Для каждого фильтра проверяются **точные ID** попавших в выборку строк:
     - `ConstantFilterHandler` (примитивы, nullable, `string`, `bool`);
     - `EnumerableFilterHandler` с обычными `int[]` и `List<string>` (проверяет отсутствие конфликта с `ConstantFilterHandler`!);
     - `BoolFilter` (`unset`, `true`, `false`, `IsNull`, `IsNotNull`, `Value = true + IsNotNull = true`);
     - `ListFilter<T>` (значения, `IsInverted`, `Values == null`, `Values = []`, `Values = [] + IsInverted`, `IsNull`, `IsNotNull` на nullable и non-nullable полях, `Clone`/`Reset`);
     - `RangeFilter<T>` (inclusive, `IsExclusive = true`, только `Start`, только `End`, `UseStartAsEquals`, `UseStartAsEquals + Start == null`, `Start + IsNotNull = true`, `DateTime`/`DateTimeOffset`/`int`/`decimal`, `Clone`/`Reset`);
     - `StringFilter` (equal, `Contains`, `StartsWith`, `EndsWith`, `IsInverted`, `IsNull`, `IsNotNull`, `Value + IsNotNull`);
     - `OrGroup<TFilterProp, TModelProp>` и `AndGroup<TFilterProp, TModelProp>` с `StringFilter` → `string` и `RangeFilter<int>` → `int`;
     - `SpecificationCompositionExtensions.And` и `.Or` — на двух **разных** спецификациях с проверкой прямого выполнения в EF Core SQLite **без `.AsExpandable()`**;
     - `DisablePropertyAutoHandling = true` (проверка строгого режима: необработанное свойство с совпадающим именем на `TModel` бросает `InvalidOperationException` в `CreateFilterExpression` и `ValidateSpecifications()`, а при явном `HandleField`/`IgnoreField` для всех свойств — работает корректно);
     - `AddSpecification<string>()` / невалидный тип в `AddSpecifications(...)` бросает `ArgumentException` сразу при регистрации в DI;
     - `[Obsolete]`-конструктор с `IOptions<Options>` через реальный DI (`AddLinqSpecification`);
     - совместная регистрация `AddLinqSpecification` + `AddElasticSpecification` в одном `ServiceCollection` с разными `DisablePropertyAutoHandling`;
     - `ValidateSpecifications()` и проверка, что `ISpecification` резолвит тот же синглтон-инстанс;
     - модель с индексатором и `new`-свойством, а также `HandleField` с трансформацией типа (`Conditional.ToString()`).
   - **Elasticsearch (`XSpecification.Elastic.Tests`):**
     - Проверка сгенерированного JSON через `query.ToPrettyString()` (парсинг в `JsonDocument`/`JsonNode` с проверкой структуры, а не хрупкого форматирования):
       - плоский `BoolQuery` с разделением на `must` (scored full-text / `DisableScoring = false`), `filter` (`DisableScoring = true`), `must_not` (`IsInverted` / `IsNull`);
       - пустой фильтр → `match_all`;
       - каждый хендлер: `Constant`, `Enumerable` (`T[]`, 0/1/N элементов), `BoolFilter`, `ListFilter` (включая `IsInverted`, `Values = []`), `RangeFilter` (`IsExclusive`, `DateTime`, `DateTimeOffset`, `DateOnly`, `int`, `decimal`, `UseStartAsEquals`), `StringFilter` (keyword vs `ConfigureField(..., isFullText: true)`, экранирование `*`/`?`/`\`, `IsInverted`), `Nullable` (`IsNull` short-circuit vs `IsNotNull` + range);
       - `FieldNamingPolicy` (camelCase по умолчанию, `[JsonPropertyName]`, переопределение на `SnakeCaseLower`, вложенные свойства `Nested.Field`);
       - `Boost` (применяется при `DisableScoring = false` и НЕ попадает в non-scoring filter);
       - `OrGroup` (`bool.should` + `minimum_should_match: 1`, в `filter` если все ветки non-scoring, в `must` если есть full-text), `AndGroup`, `SpecificationCompositionExtensions.And`/`.Or`;
       - `[Obsolete]`-конструктор с `IOptions<Options>` через `AddElasticSpecification`;
       - проверка, что `ToPrettyString()` НЕ вызывается при выключенном `LogLevel.Debug` (или тест через `NullLogger`).
2. **Обновить `XSpecification.Benchmarks`:** адаптировать `BenchElasticSpecs` / `ElasticBenchmarks` под `Elastic.Clients.Elasticsearch 9.6.1` и `ElasticSpecificationConfiguration`.

---

### 5.8 Документация

Обновить в едином стиле под итоговый код 2.0:
- `README.md`: актуальные примеры 2.0 (без `IOptions<Options>` и `.Configure(...)`, с `LinqSpecificationConfiguration` / `ElasticSpecificationConfiguration`, `Elastic.Clients.Elasticsearch 9.x`, `BoolFilter`, `OrGroup`, `ConfigureField`), обновить Roadmap.
- `MIGRATION.md`: описать переход 1.x → 2.0 честно — сохранение `[Obsolete]` `IOptions<Options>`, удаление `LinqKit` (breaking change для кастомных LINQ-хендлеров), переезд `XSpecification.Elasticsearch` на `Elastic.Clients.Elasticsearch 9.x` (с `PackageId = XSpecification.Elasticsearch`), замену NEST-атрибутов на `ConfigureField` и `[JsonPropertyName]`/`FieldNamingPolicy`; убрать разделы про `SourceGenerator`, `Elasticsearch.Nest`, `Elasticsearch.V8`, `Abstractions`, `*Async`.
- `CHANGELOG.md`: привести секцию `2.0` в точное соответствие с реальными изменениями.
- `CONTRIBUTING.md`: исправить список проектов и `global.json` (`latestMajor`), убрать упоминание `NSubstitute` и `StyleCop`.
- `docs/*` и `mkdocs.yml`:
  - исправить примеры `StringFilter` в `docs/concepts/filter-primitives.md`;
  - исправить пример `HandleField` + `OrGroup` в `docs/getting-started.md`;
  - заменить `docs/backends/elasticsearch-nest.md` и `docs/backends/elasticsearch-v8.md` одним актуальным `docs/backends/elasticsearch.md`;
  - удалить `docs/source-generator.md` и ссылки на него из `mkdocs.yml` и `docs/performance.md`;
  - починить ссылку на `migration.md` в `mkdocs.yml` и `docs/index.md` (либо скопировать/вынести, либо убрать битую ссылку);
  - обновить `docs/backends/linq.md` (убрать `.AsExpandable()` / `LinqKit` / `CreateFilterExpressionAsync`).

---

## 6. Что остаётся на усмотрение исполнителя (Left to the Builder)

- Точные внутренние имена приватных вспомогательных методов и структур (`FieldValueConverter`, `EscapeWildcard`, внутренние хелперы расплющивания `BoolQuery`).
- Выбор `DateMath`-представления в `DateRangeQuery` (`DateMath.Anchored(...)` vs `DateMath.FromString(...)`) в пределах проверенного API `Elastic.Clients.Elasticsearch 9.6.1` при сохранении точной семантики `DateTime`, `DateTimeOffset` (с offset), `DateOnly` и `IsExclusive`.
- Выбор точной фабрики `FieldValue` для `ulong` / `short` / `byte` в `Elastic.Clients.Elasticsearch 9.6.1`.
- TargetFramework проекта `XSpecification.Benchmarks` (`net8.0` или `net10.0`).
- Детальная разбивка тестовых классов по файлам (один файл на хендлер/фичу vs группировка).

---

## 7. Сводка решений автора спеки (для проверки заказчиком)

1. `NullableFilterBase` выделен как общий базовый класс для 4 фильтров (`BoolFilter`, `StringFilter`, `ListFilter<T>`, `RangeFilter<T>`).
2. В `ListFilter<T>` сохранён семантический контраст: `Values == null` = фильтр не задан; `Values = []` = пустое множество (0 совпадений, или все при `IsInverted = true`).
3. `StringFilter` больше не дублирует `IsNull`/`IsNotNull` в `StringFilterHandler` — нулевые проверки целиком обрабатываются `NullableFilterHandler`.
4. Конфигурации разделены на `LinqSpecificationConfiguration` и `ElasticSpecificationConfiguration` (с `DisableScoring = true` по умолчанию), унаследованные от `SpecificationConfiguration`; для `[Obsolete]`-конструкторов `IOptions<Options>` регистрируется через `TryAddSingleton`.
5. `ConfigureField` при повторном вызове для одного и того же поля перезаписывает его метаданные; `Boost` применяется только при `!effectiveDisableScoring`.
6. Для `enum` в `FieldValueConverter` используется числовое значение (`Convert.ToInt64`), согласованное с дефолтом `System.Text.Json`, для `decimal` — `double`.
7. `[Obsolete]`-алиас `ExpressionExtensions.CreateClousre` сохранён до 3.0.
