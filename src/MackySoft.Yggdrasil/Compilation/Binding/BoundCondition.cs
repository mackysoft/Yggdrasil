using MackySoft.Yggdrasil.Execution;
using MackySoft.Yggdrasil.Tasks;
namespace MackySoft.Yggdrasil.Compilation.Binding
{
    internal sealed class BoundCondition<TContext> : BoundTask<TContext>
    {
        private readonly IBehaviorCondition<TContext> task;
        internal BoundCondition (IBehaviorCondition<TContext> task) => this.task = task;
        internal override object Instance => task;
        internal override BehaviorStatus Evaluate (in BehaviorTaskContext<TContext> taskContext) => task.Evaluate(in taskContext) ? BehaviorStatus.Success : BehaviorStatus.Failure;
    }

}
