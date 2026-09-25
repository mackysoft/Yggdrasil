using System;
using System.Collections.Generic;
using MackySoft.Yggdrasil.Compilation.Binding;
using MackySoft.Yggdrasil.Execution;
using MackySoft.Yggdrasil.Identifiers;
using MackySoft.Yggdrasil.Tasks;

namespace MackySoft.Yggdrasil.Runtime
{
    internal static class RunnerShutdown<TContext>
    {
        internal static void Execute (BehaviorTreeRunner<TContext> runner, TContext context)
        {
            using (runner.EnterOperation())
            {
                if (runner.state == BehaviorRunnerState.Disposed)
                {
                    return;
                }

                runner.state = BehaviorRunnerState.Disposed;
                List<Exception>? exceptions = null;
                AbortRunningTasks(runner, context, ref exceptions);
                ClearRunner(runner);
                ThrowIfAny(exceptions);
            }
        }

        private static void AbortRunningTasks (BehaviorTreeRunner<TContext> runner, TContext context, ref List<Exception>? exceptions)
        {
            for (int i = runner.runningPath.Count - 1; i >= 0; i--)
            {
                NotifyAbort(runner, context, runner.runningPath[i], ref exceptions);
            }
        }

        private static void NotifyAbort (BehaviorTreeRunner<TContext> runner, TContext context, NodeId nodeId, ref List<Exception>? exceptions)
        {
            if (!runner.current.Tasks.TryGetValue(nodeId, out BoundTask<TContext>? task)
                || !(task.Instance is IBehaviorAbortable<TContext> abortable))
            {
                return;
            }

            try
            {
                BehaviorTaskContext<TContext> taskContext = new BehaviorTaskContext<TContext>(context, nodeId);
                abortable.Abort(in taskContext, BehaviorAbortReason.RunnerStopped, null);
            }
            catch (Exception exception)
            {
                (exceptions ??= new List<Exception>()).Add(exception);
            }
        }

        private static void ClearRunner (BehaviorTreeRunner<TContext> runner)
        {
            runner.ClearExecutionState();
            runner.pending = null;
            runner.current = null!;
        }

        private static void ThrowIfAny (IReadOnlyList<Exception>? exceptions)
        {
            if (exceptions != null)
            {
                throw new AggregateException(exceptions);
            }
        }
    }
}
