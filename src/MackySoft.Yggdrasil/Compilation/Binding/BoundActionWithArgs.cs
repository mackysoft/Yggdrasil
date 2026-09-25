using MackySoft.Yggdrasil.Execution;
using MackySoft.Yggdrasil.Tasks;
namespace MackySoft.Yggdrasil.Compilation.Binding
{
    internal sealed class BoundActionWithArgs<TContext, TArgs> : BoundTask<TContext>
    {
        private readonly IBehaviorAction<TContext, TArgs> task;
        private readonly TArgs args;
        internal BoundActionWithArgs (IBehaviorAction<TContext, TArgs> task, TArgs args)
        {
            this.task = task;
            this.args = args;
        }

        internal override object Instance => task;
        internal override BehaviorStatus Evaluate (in BehaviorTaskContext<TContext> taskContext) => task.Tick(in taskContext, in args);
    }

}
