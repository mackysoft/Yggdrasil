using MackySoft.Yggdrasil.Execution;
using MackySoft.Yggdrasil.Tasks;
namespace MackySoft.Yggdrasil.Compilation.Binding
{
    internal sealed class BoundAction<TContext> : BoundTask<TContext>
    {
        private readonly IBehaviorAction<TContext> task;
        internal BoundAction (IBehaviorAction<TContext> task) => this.task = task;
        internal override object Instance => task;
        internal override BehaviorStatus Evaluate (in BehaviorTaskContext<TContext> taskContext) => task.Tick(in taskContext);
    }

}
