using MackySoft.Yggdrasil.Execution;
using MackySoft.Yggdrasil.Tasks;

namespace MackySoft.Yggdrasil.Compilation.Binding
{
    internal sealed class BoundDelegateConditionWithArgs<TContext, TArgs> : BoundTask<TContext>
    {
        private readonly BehaviorCondition<TContext, TArgs> condition;
        private readonly TArgs args;

        internal BoundDelegateConditionWithArgs (BehaviorCondition<TContext, TArgs> condition, TArgs args)
        {
            this.condition = condition;
            this.args = args;
        }

        internal override object Instance => condition;

        internal override BehaviorStatus Evaluate (in BehaviorTaskContext<TContext> taskContext) => condition(in taskContext, in args) ? BehaviorStatus.Success : BehaviorStatus.Failure;
    }
}
