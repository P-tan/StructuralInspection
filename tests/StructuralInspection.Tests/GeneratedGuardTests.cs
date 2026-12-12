using System.Runtime.CompilerServices;
using System.Runtime.Loader;
using static StructuralInspection.InspectionNode;
using static StructuralInspection.Change;
using Member = StructuralInspection.PathSegment.Member;
using Element = StructuralInspection.PathSegment.Key;
using Index = StructuralInspection.PathSegment.Index;
using Xunit;

namespace StructuralInspection.Tests;

[GenerateInspection]
public sealed class V2RecursiveNode
{
    [InspectionIgnore] public int Reads;
    private int value;
    public int AValue { get { Reads++;return value; } init=>this.value=value; }
    public IReadOnlyList<V2RecursiveNode> Children { get; set; }=[];
}

public sealed class GeneratedGuardTests
{
    [Fact]
    public void Recursive_default_detects_ancestor_cycles_and_preserves_laziness()
    {
        var a=new V2RecursiveNode{AValue=1};
        var b=new V2RecursiveNode{AValue=2};
        a.Children=[a];b.Children=[b];
        var changes=a.CompareStructure(b).Changes;
        Assert.Equal(0,a.Reads);
        Assert.True(changes.Any());
        Assert.Equal(1,a.Reads);
        var failure=Assert.Throws<InvalidOperationException>(()=>changes.ToArray());
        Assert.Same(failure,Assert.Throws<InvalidOperationException>(()=>changes.ToArray()));
        Assert.Equal(1,a.Reads);
        Assert.Throws<InvalidOperationException>(()=>a.Inspect().EnumerateNodes().ToArray());
        var identical=a.CompareStructure(a);
        Assert.Same(identical.Before,identical.After);
        Assert.False(identical.HasChanges);
        Assert.Empty(identical.Changes);
        Assert.Throws<InvalidOperationException>(()=>new V2RecursiveNode().CompareStructure(b).Changes.ToArray());
    }

    [Fact]
    public void Recursive_default_handles_dags_and_depth_limit()
    {
        var leaf=new V2RecursiveNode{AValue=3};
        var a=new V2RecursiveNode{Children=[leaf,leaf]};
        var b=new V2RecursiveNode{Children=[new V2RecursiveNode{AValue=4},leaf]};
        Assert.Equal(ReflectionInspection.Inspect(a),a.Inspect());
        Assert.Equal(a.Inspect().CompareStructure(b.Inspect()).Changes.ToArray(),a.CompareStructure(b).Changes.ToArray());
        Assert.Equal(ReflectionInspection.CompareStructure(a,b).Changes.ToArray(),a.CompareStructure(b).Changes.ToArray());
        var deep=new V2RecursiveNode();
        for(int i=0;i<300;i++)deep=new V2RecursiveNode{Children=[deep]};
        Assert.Contains("depth",Assert.Throws<InvalidOperationException>(()=>deep.Inspect().EnumerateNodes().ToArray()).Message,StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Options_owned_cache_publishes_one_plan_and_does_not_share_traversal_state()
    {
        var builder=InspectionConfiguration.CreateBuilder();
        builder.For<V2RecursiveNode>().Member(x=>x.AValue).Include();
        var options=builder.Build();
        var key=new object();
        int calls=0;
        var plans=await Task.WhenAll(Enumerable.Range(0,16).Select(_=>Task.Run(()=>
            options.GetPlan(key,()=>{Interlocked.Increment(ref calls);return new object();}))));
        Assert.All(plans,p=>Assert.Same(plans[0],p));
        Assert.Equal(1,calls);
        var results=await Task.WhenAll(Enumerable.Range(0,16).Select(i=>Task.Run(()=>
        {
            var a=new V2RecursiveNode{Children=[new V2RecursiveNode{AValue=i}]};
            var b=new V2RecursiveNode{Children=[new V2RecursiveNode{AValue=i+1}]};
            return a.CompareStructure(b,options).Changes.ToArray();
        })));
        Assert.All(results,r=>Assert.IsType<Modified>(Assert.Single(r)));
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static (WeakReference Context,WeakReference Type) LoadAndUnload()
    {
        var context=new AssemblyLoadContext("v2-real-schema-plan",isCollectible:true);
        var assembly=context.LoadFromAssemblyPath(typeof(V2OrdinaryStruct).Assembly.Location);
        var type=assembly.GetType(typeof(V2OrdinaryStruct).FullName!,throwOnError:true)!;
        var schema=ReflectionSchema.Get(type);
        Assert.NotEmpty(schema.Members);
        var plan=InspectionConfiguration.Empty.GetPlan(type,()=>new ReflectionPlanBuilder(InspectionConfiguration.Empty).Build(type));
        Assert.IsType<Group>(plan.InspectNode(Activator.CreateInstance(type),new TraversalState(),PathSegment.Root.Instance));
        var references=(new WeakReference(context),new WeakReference(type));
        context.Unload();
        return references;
    }

    [Fact]
    public void Actual_reflection_schema_and_default_plan_cache_allow_collectible_unload()
    {
        var (context,type)=LoadAndUnload();
        for(int i=0;i<20&&(context.IsAlive||type.IsAlive);i++)
        {
            GC.Collect();GC.WaitForPendingFinalizers();GC.Collect();
        }
        Assert.False(context.IsAlive);
        Assert.False(type.IsAlive);
    }
}
