using MackySoft.Yggdrasil.Diagnostics;
using MackySoft.Yggdrasil.Execution;

namespace MackySoft.Yggdrasil.Tasks
{
    /// <summary>Receives the reason an executing task is stopped.</summary>
    public interface IBehaviorAbortable<TContext>
    {
        /// <summary>
        /// Stops the task. <paramref name="fault"/> is non-null only when <paramref name="reason"/> is <see cref="BehaviorAbortReason.NodeFault"/>.
        /// </summary>
        void Abort (in BehaviorTaskContext<TContext> taskContext, BehaviorAbortReason reason, NodeFault? fault);
    }
}
