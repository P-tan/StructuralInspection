using System.Runtime.ExceptionServices;

namespace StructuralInspection;

// A change slot can encode its terminal state in the reference itself.
// Unlike a generic value slot it needs neither an int state array nor a
// separate exception array. A page is allocated only on first access.
internal sealed class DeferredChangeList
{
    private const int PageSize=64;
    private static readonly object NoChange=new();
    private static readonly object Evaluating=new();
    private readonly object?[]?[] pages;
    private Func<int,Change?>? factory;
    private int remaining;
    internal int Count { get; }
    internal bool HoldsFactory=>Volatile.Read(ref factory) is not null;

    internal DeferredChangeList(int count,Func<int,Change?> factory)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(count);
        ArgumentNullException.ThrowIfNull(factory);
        Count=count;
        pages=new object?[count/PageSize+(count%PageSize==0?0:1)][];
        remaining=count;
        this.factory=count==0?null:factory;
    }

    private static Change? Decode(object state)
    {
        if(state is Change change)return change;
        if(ReferenceEquals(state,NoChange))return null;
        if(state is ExceptionDispatchInfo failure)failure.Throw();
        throw new InvalidOperationException("Reentrant deferred change evaluation.");
    }

    internal Change? this[int index]
    {
        get
        {
            if((uint)index>=(uint)Count)throw new IndexOutOfRangeException();
            int pageIndex=index/PageSize,offset=index%PageSize;
            var page=Volatile.Read(ref pages[pageIndex]);
            if(page is null)
            {
                var candidate=new object?[Math.Min(PageSize,Count-pageIndex*PageSize)];
                page=Interlocked.CompareExchange(ref pages[pageIndex],candidate,null)??candidate;
            }
            var state=Volatile.Read(ref page[offset]);
            if(state is not null&&!ReferenceEquals(state,Evaluating))return Decode(state);
            lock(page)
            {
                state=page[offset];
                if(state is not null)return Decode(state);
                page[offset]=Evaluating;
                try
                {
                    var change=factory!(index);
                    Volatile.Write(ref page[offset],(object?)change??NoChange);
                    return change;
                }
                catch(Exception ex)
                {
                    Volatile.Write(ref page[offset],ExceptionDispatchInfo.Capture(ex));
                    throw;
                }
                finally
                {
                    if(Interlocked.Decrement(ref remaining)==0)Volatile.Write(ref factory,null);
                }
            }
        }
    }
}
