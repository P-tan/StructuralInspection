using System.Linq.Expressions;
using static StructuralInspection.InspectionNode;
using static StructuralInspection.Change;
using Member = StructuralInspection.PathSegment.Member;
using Element = StructuralInspection.PathSegment.Key;
using Index = StructuralInspection.PathSegment.Index;
using Xunit;

namespace StructuralInspection.Tests;

public sealed class InspectionOptionsTests
{
    private sealed class Model
    {
        public int Field;
        public int Property => throw new InvalidOperationException("Getter must not run during configuration.");
        public string Name { get; } = "";
        public Model? Child { get; }
        public IReadOnlyList<Model> Items { get; } = [];
        public IReadOnlySet<Model> Set { get; } = new HashSet<Model>();
        public IReadOnlyDictionary<int,Model> Map { get; } = new Dictionary<int,Model>();
        public static int Static => 0;
        public Model(int field=0) => Field=field;
    }

    [Fact]
    public void Build_creates_independent_immutable_snapshots()
    {
        var builder=InspectionOptions.CreateBuilder();
        builder.For<Model>().Member(x=>x.Field).Ignore();
        var first=builder.Build();
        builder.For<Model>().Member(x=>x.Property).Atomic();
        var second=builder.Build();
        var field=InspectionSelector.Resolve<Model,int>(x=>x.Field);
        var property=InspectionSelector.Resolve<Model,int>(x=>x.Property);
        Assert.Equal(Projection.Ignore,first.Resolve(typeof(Model),field,typeof(int),OptionAxis.Projection));
        Assert.Null(first.Resolve(typeof(Model),property,typeof(int),OptionAxis.Decomposition));
        Assert.Equal(Decomposition.Atomic,second.Resolve(typeof(Model),property,typeof(int),OptionAxis.Decomposition));
        Assert.Single(first.Rules);
        Assert.Equal(2,second.Rules.Count);
        Assert.Same(InspectionOptions.Empty,InspectionOptions.CreateBuilder().Build());
    }

    [Fact]
    public void Axes_resolve_independently_in_precedence_order()
    {
        var builder=InspectionOptions.CreateBuilder();
        builder.For<int>().Atomic().Equality(EqualityComparer<int>.Default,"integer-v1");
        builder.For<Model>().Member(x=>x.Field).Structural().Ignore().DisplayName("Field label");
        var options=builder.Build();
        var field=InspectionSelector.Resolve<Model,int>(x=>x.Field);
        var property=InspectionSelector.Resolve<Model,int>(x=>x.Property);
        Assert.Equal(Decomposition.Structural,options.Resolve(typeof(Model),field,typeof(int),OptionAxis.Decomposition,
            Decomposition.Atomic,Decomposition.Atomic));
        Assert.Equal(Decomposition.Atomic,options.Resolve(typeof(Model),property,typeof(int),OptionAxis.Decomposition,
            Decomposition.Structural));
        Assert.Equal(Projection.Ignore,options.Resolve(typeof(Model),field,typeof(int),OptionAxis.Projection,Projection.Include));
        Assert.Equal("Field label",options.Resolve(typeof(Model),field,typeof(int),OptionAxis.DisplayName,"Attribute"));
        Assert.Equal("integer-v1",Assert.IsType<EqualityRule<int>>(options.Resolve(typeof(Model),field,typeof(int),OptionAxis.Equality)).PolicyId);
        Assert.Equal("member-attribute",options.Resolve(typeof(Model),property,typeof(int),OptionAxis.DisplayName,"member-attribute","type-attribute","default"));
        Assert.Equal("type-attribute",options.Resolve(typeof(Model),property,typeof(int),OptionAxis.DisplayName,null,"type-attribute","default"));
        Assert.Equal("default",options.Resolve(typeof(Model),property,typeof(int),OptionAxis.DisplayName,null,null,"default"));
    }

    [Fact]
    public void Conflicting_rules_and_unsupported_selectors_fail_without_getters()
    {
        var builder=InspectionOptions.CreateBuilder();
        var type=builder.For<Model>();
        type.Member(x=>x.Field).Ignore().Ignore();
        Assert.Throws<InvalidOperationException>(()=>type.Member(x=>x.Field).Include());
        type.Atomic();
        Assert.Throws<InvalidOperationException>(()=>type.Structural());
        Assert.Throws<ArgumentException>(()=>type.Member(x=>x.Field+1));
        Assert.Throws<ArgumentException>(()=>type.Member(x=>x.Child!.Field));
        Assert.Throws<ArgumentException>(()=>type.Member(x=>Model.Static));
        Assert.Throws<ArgumentException>(()=>type.Member<object>(x=>x.Field));
        Assert.Throws<ArgumentException>(()=>type.Key(x=>x.Field+1));
        Assert.Throws<ArgumentException>(()=>type.Member(x=>x.Field).Equality(EqualityComparer<int>.Default," "));
        Assert.Throws<InvalidOperationException>(()=>type.Member(x=>x.Set).Elements<Model>());
        Assert.Throws<InvalidOperationException>(()=>type.Member(x=>x.Map).Elements<KeyValuePair<int,Model>>());
    }

    [Fact]
    public void Typed_composite_key_and_collection_override_are_retained()
    {
        var builder=InspectionOptions.CreateBuilder();
        var comparer=EqualityComparer<(int,string)>.Default;
        builder.For<Model>().KeyBy(x=>(x.Field,x.Name),comparer,"tuple-v1");
        builder.For<Model>().Member(x=>x.Items).Elements<Model>().Positional();
        var options=builder.Build();
        var rule=Assert.IsType<ComputedKeyRule<Model,(int,string)>>(options.Resolve(typeof(Model),null,typeof(Model),OptionAxis.Identity));
        Assert.Equal((42,""),rule.Selector(new Model(42)));
        Assert.Same(comparer,rule.Comparer);
        Assert.Equal("tuple-v1",rule.PolicyId);
        var items=InspectionSelector.Resolve<Model,IReadOnlyList<Model>>(x=>x.Items);
        Assert.IsType<PositionalRule<Model>>(options.Resolve(typeof(Model),items,typeof(Model),OptionAxis.Identity));
    }
}
