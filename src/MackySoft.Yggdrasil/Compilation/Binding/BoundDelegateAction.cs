using MackySoft.Yggdrasil.Execution;
using MackySoft.Yggdrasil.Tasks;

namespace MackySoft.Yggdrasil.Compilation.Binding
{
    internal sealed class BoundDelegateAction<TContext> : BoundTask<TContext>
    {
        private readonly BehaviorAction<TContext> action;

        internal BoundDelegateAction (BehaviorAction<TContext> action) => this.action = action;

        internal override object Instance => action;

        internal override BehaviorStatus Evaluate (in BehaviorTaskContext<TContext> taskContext) => action(in taskContext);
    }
}
