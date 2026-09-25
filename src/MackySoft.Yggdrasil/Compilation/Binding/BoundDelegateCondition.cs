using MackySoft.Yggdrasil.Execution;
using MackySoft.Yggdrasil.Tasks;

namespace MackySoft.Yggdrasil.Compilation.Binding
{
    internal sealed class BoundDelegateCondition<TContext> : BoundTask<TContext>
    {
        private readonly BehaviorCondition<TContext> condition;

        internal BoundDelegateCondition (BehaviorCondition<TContext> condition) => this.condition = condition;

        internal override object Instance => condition;

        internal override BehaviorStatus Evaluate (in BehaviorTaskContext<TContext> taskContext) => condition(in taskContext) ? BehaviorStatus.Success : BehaviorStatus.Failure;
    }
}
