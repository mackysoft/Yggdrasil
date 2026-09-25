using MackySoft.Yggdrasil.Execution;
using MackySoft.Yggdrasil.Tasks;
namespace MackySoft.Yggdrasil.Compilation.Binding
{
    internal sealed class BoundConditionWithArgs<TContext, TArgs> : BoundTask<TContext>
    {
        private readonly IBehaviorCondition<TContext, TArgs> task;
        private readonly TArgs args;
        internal BoundConditionWithArgs (IBehaviorCondition<TContext, TArgs> task, TArgs args)
        {
            this.task = task;
            this.args = args;
        }

        internal override object Instance => task;
        internal override BehaviorStatus Evaluate (in BehaviorTaskContext<TContext> taskContext) => task.Evaluate(in taskContext, in args) ? BehaviorStatus.Success : BehaviorStatus.Failure;
    }

}
