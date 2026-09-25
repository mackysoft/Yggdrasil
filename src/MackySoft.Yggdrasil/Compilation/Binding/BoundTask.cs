using MackySoft.Yggdrasil.Execution;
namespace MackySoft.Yggdrasil.Compilation.Binding
{
    internal abstract class BoundTask<TContext>
    {
        internal abstract BehaviorStatus Evaluate (in BehaviorTaskContext<TContext> taskContext);
        internal abstract object Instance { get; }
    }

}
