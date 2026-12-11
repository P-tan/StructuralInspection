using System.Collections.Immutable;
using Xunit;

namespace StructuralInspection.Tests;

// Test-only generic composition kernel. This uses typed input and mapping
// delegates, but not a production catalog or source generator entry point.
public sealed class V4CatalogCompositionProbeTests
{
    private sealed record Reference(string Catalog, string Field);
    private sealed record Definition(Reference Id, Reference? Parent, Type? ValueType);
    private sealed record Field<TSource>(Definition Definition, Func<TSource, object?>? Read);

    // Values and metadata are independent. A mapping is memoized only inside
    // one evaluation (never on a reusable catalog or across different inputs).
    private sealed class Session<TSource>(TSource input)
    {
        private readonly Dictionary<object, object?> mapped = new(ReferenceEqualityComparer.Instance);
        internal TSource Input { get; } = input;
        internal TView Map<TView>(object token, Func<TSource,TView> map)
        {
            if (!mapped.TryGetValue(token, out var result))
            {
                result = map(Input);
                mapped.Add(token,result);
            }
            return (TView)result!;
        }
    }

    private sealed record BoundField<TSource>(
        Definition Definition, Func<Session<TSource>,object?>? Read);

    private sealed class Catalog<TSource>
    {
        private readonly ImmutableArray<BoundField<TSource>> fields;
        private Catalog(ImmutableArray<BoundField<TSource>> fields) => this.fields=fields;

        internal static Catalog<TSource> Create(params Field<TSource>[] definitions)
            => new(definitions.Select(field=>new BoundField<TSource>(field.Definition,
                field.Read is {} read ? session=>read(session.Input) : null)).ToImmutableArray());

        internal ImmutableArray<Definition> Definitions =>
            fields.Select(field=>field.Definition).ToImmutableArray();

        internal Catalog<TSource> Extend<TView>(Catalog<TView> extension, Func<TSource,TView> map)
        {
            // The map token is per composition, not per field.
            var token = new object();
            var additions = extension.fields.Select(field=>
                new BoundField<TSource>(field.Definition, field.Read is {} read
                    ? session=>read(session.Map(token,source=>
                        new Session<TView>(map(source))))
                    : null));
            var combined = fields.AddRange(additions);
            Validate(combined.Select(field=>field.Definition));
            return new(combined);
        }

        internal Prepared<TSource> Prepare(params Reference[] selected)
        {
            Validate(Definitions);
            var byId=fields.ToDictionary(field=>field.Definition.Id);
            if (selected.Distinct().Count()!=selected.Length)
                throw new ArgumentException("Duplicate field selection.");
            return new(selected.Select(id=>
                byId.TryGetValue(id,out var field) && field.Read is not null
                    ? field : throw new ArgumentException("Unknown or non-scalar field.")).ToImmutableArray());
        }

        private static void Validate(IEnumerable<Definition> definitions)
        {
            var index = new Dictionary<Reference, Definition>();
            foreach (var definition in definitions)
                if (!index.TryAdd(definition.Id,definition))
                    throw new ArgumentException("Duplicate field ID.");

            foreach (var definition in index.Values)
            {
                var ancestors = new HashSet<Reference> { definition.Id };
                var parent=definition.Parent;
                while (parent is not null)
                {
                    if (!ancestors.Add(parent))
                        throw new ArgumentException("Parent cycle.");
                    if (!index.TryGetValue(parent,out var next) || next.ValueType is not null)
                        throw new ArgumentException("Missing or scalar parent.");
                    parent=next.Parent;
                }
            }
        }
    }

    private sealed class Prepared<TSource>(ImmutableArray<BoundField<TSource>> fields)
    {
        internal IEnumerable<(Reference Id,object? Value)> Evaluate(TSource source)
        {
            var session=new Session<TSource>(source);
            foreach(var field in fields)
                yield return (field.Definition.Id,field.Read!(session));
        }
    }

    // Extend the existing typed repeat's element catalog. Key extraction and
    // comparer are owned by the original repeat, never by an extension.
    private sealed class Repeat<TSource,TElement,TKey>(
        Reference scope, Func<TSource,IReadOnlyList<TElement>> getElements,
        Func<TElement,TKey> getKey, IEqualityComparer<TKey> comparer,
        Catalog<TElement> elementCatalog) where TKey:notnull
    {
        internal Reference Scope { get; } = scope;
        internal Repeat<TSource,TElement,TKey> Extend<TView>(
            Catalog<TView> extension, Func<TElement,TView> map)
            => new(scope,getElements,getKey,comparer,elementCatalog.Extend(extension,map));

        internal PreparedRepeat Prepare(params Reference[] fields)
            => new(getElements,getKey,comparer,elementCatalog.Prepare(fields));

        internal sealed class PreparedRepeat(
            Func<TSource,IReadOnlyList<TElement>> getElements,
            Func<TElement,TKey> getKey, IEqualityComparer<TKey> comparer,
            Prepared<TElement> values)
        {
            // Read keys once per visited scope. A specific-key lookup still
            // validates the entire scope before reading any selected value.
            internal IEnumerable<(TKey Key,Reference Id,object? Value)> Evaluate(
                TSource source, TKey key)
            {
                var elements=getElements(source);
                var index=new Dictionary<TKey,(TKey Actual,TElement Value)>(comparer);
                foreach(var element in elements)
                {
                    var actual=getKey(element);
                    if(!index.TryAdd(actual,(actual,element)))
                        throw new ArgumentException("Duplicate element identity.");
                }
                if(!index.TryGetValue(key,out var row)) yield break;
                foreach(var value in values.Evaluate(row.Value))
                    yield return (row.Actual,value.Id,value.Value);
            }
        }
    }

    private sealed record Model(double Flow, Row[] Rows);
    private sealed record Row(string Key,double Area);
    private sealed record RootView(Model Model);
    private sealed record QualityView(Row Row);

    private static readonly Reference Pump=new("method","pump");
    private static readonly Reference Flow=new("method","flow");
    private static readonly Reference Volume=new("metrics","volume");
    private static readonly Reference Rate=new("metrics","rate");
    private static readonly Reference Forbidden=new("metrics","forbidden");
    private static readonly Reference Rows=new("method","rows");
    private static readonly Reference Area=new("method","area");
    private static readonly Reference Score=new("quality","score");
    private static readonly Reference Score2=new("quality","score2");

    private static Catalog<Model> RootCatalog()
        => Catalog<Model>.Create(new(new(Pump,null,null),null),
            new(new(Flow,Pump,typeof(double)),source=>source.Flow));

    private static Catalog<RootView> Extension()
        => Catalog<RootView>.Create(
            new(new(Volume,Pump,typeof(double)),view=>view.Model.Flow*60),
            new(new(Rate,Pump,typeof(double)),view=>view.Model.Flow*2),
            new(new(Forbidden,Pump,typeof(double)),_=>throw new InvalidOperationException("Unselected")));

    [Fact]
    public void Root_composition_is_immutable_and_selected_fields_share_one_typed_mapper()
    {
        var original=RootCatalog();
        int maps=0;
        var combined=original.Extend(Extension(),source=> { maps++; return new RootView(source); });
        Assert.Equal(2,original.Definitions.Length);
        Assert.Equal(5,combined.Definitions.Length);
        Assert.Equal(0,maps);
        var plan=combined.Prepare(Flow,Volume,Rate);
        Assert.Equal(0,maps);
        var model=new Model(2,[]);
        var result=plan.Evaluate(model).ToArray();
        Assert.Equal(new[]{Flow,Volume,Rate},result.Select(value=>value.Id));
        Assert.Equal(new object?[]{2d,120d,4d},result.Select(value=>value.Value));
        Assert.Equal(1,maps);
        Assert.Equal(180d,plan.Evaluate(new Model(3,[])).ElementAt(1).Value);
        Assert.Equal(2,maps);
        Assert.Single(combined.Prepare(Flow).Evaluate(model));
        Assert.Equal(2,maps);
    }

    [Fact]
    public void Invalid_composition_and_selection_are_rejected_without_mapping()
    {
        var root=RootCatalog();
        static RootView Map(Model _) => throw new InvalidOperationException("Must not map.");
        Assert.Throws<ArgumentException>(()=>root.Extend(
            Catalog<RootView>.Create(new Field<RootView>(new(Flow,null,typeof(double)),_=>1d)),Map));
        Assert.Throws<ArgumentException>(()=>root.Extend(
            Catalog<RootView>.Create(new Field<RootView>(new(Volume,Flow,typeof(double)),_=>1d)),Map));
        Assert.Throws<ArgumentException>(()=>root.Extend(
            Catalog<RootView>.Create(new Field<RootView>(new(Volume,Rate,null),null),
                new Field<RootView>(new(Rate,Volume,null),null)),Map));
        var composed=root.Extend(Extension(),Map);
        Assert.Throws<ArgumentException>(()=>composed.Prepare(Pump));
        Assert.Throws<ArgumentException>(()=>composed.Prepare(Flow,Flow));
        Assert.Throws<ArgumentException>(()=>root.Prepare(Volume));
    }

    [Fact]
    public void Element_extension_reuses_scope_actual_key_comparer_and_mapper()
    {
        int keys=0,maps=0,reads=0;
        var element=Catalog<Row>.Create(new Field<Row>(new(Area,null,typeof(double)),row=>row.Area));
        var repeat=new Repeat<Model,Row,string>(Rows,source=>source.Rows,
            row=> { keys++; return row.Key; },StringComparer.OrdinalIgnoreCase,element);
        var quality=Catalog<QualityView>.Create(
            new Field<QualityView>(new(Score,null,typeof(double)),view=> { reads++; return view.Row.Area*2; }),
            new Field<QualityView>(new(Score2,null,typeof(double)),view=> { reads++; return view.Row.Area*3; }));
        var combined=repeat.Extend(quality,row=> { maps++; return new QualityView(row); });
        Assert.Equal(Rows,combined.Scope);
        var plan=combined.Prepare(Area,Score,Score2);
        var model=new Model(0,[new("PEAK-A",5),new("PEAK-B",10)]);
        var actual=plan.Evaluate(model,"peak-b").ToArray();
        Assert.Equal(new object?[]{10d,20d,30d},actual.Select(value=>value.Value));
        Assert.All(actual,value=>Assert.Equal("PEAK-B",value.Key));
        Assert.Equal(2,keys);
        Assert.Equal(1,maps);
        Assert.Equal(2,reads);
        Assert.Empty(plan.Evaluate(model,"missing"));
        Assert.Equal(4,keys);
        Assert.Equal(1,maps);
        Assert.Throws<ArgumentException>(()=>plan.Evaluate(
            new Model(0,[new("a",1),new("A",2)]),"a").ToArray());
        Assert.Equal(1,maps);
        Assert.Equal(2,reads);
    }
}
