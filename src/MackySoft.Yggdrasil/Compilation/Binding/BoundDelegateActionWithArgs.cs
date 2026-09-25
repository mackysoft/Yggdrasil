using MackySoft.Yggdrasil.Execution;
using MackySoft.Yggdrasil.Tasks;

namespace MackySoft.Yggdrasil.Compilation.Binding
{
    internal sealed class BoundDelegateActionWithArgs<TContext, TArgs> : BoundTask<TContext>
    {
        private readonly BehaviorAction<TContext, TArgs> action;
        private readonly TArgs args;

        internal BoundDelegateActionWithArgs (BehaviorAction<TContext, TArgs> action, TArgs args)
        {
            this.action = action;
            this.args = args;
        }

        internal override object Instance => action;

        internal override BehaviorStatus Evaluate (in BehaviorTaskContext<TContext> taskContext) => action(in taskContext, in args);
    }
}
