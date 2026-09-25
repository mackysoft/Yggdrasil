using System;
using System.Runtime.ExceptionServices;
using MackySoft.Yggdrasil.Execution;

namespace MackySoft.Yggdrasil.Runtime
{
    internal static class RunnerAbort<TContext>
    {
        internal static void Execute (BehaviorTreeRunner<TContext> runner, TContext context)
        {
            using (runner.EnterOperation())
            {
                runner.EnsureCanExecute();
                if (runner.state == BehaviorRunnerState.Running)
                {
                    AbortRunningPath(runner, context);
                }
            }
        }

        private static void AbortRunningPath (BehaviorTreeRunner<TContext> runner, TContext context)
        {
            runner.activePath.Clear();
            runner.activePath.AddRange(runner.runningPath);
            runner.abortNotified.Clear();
            try
            {
                runner.AbortPath(context, runner.runningPath, BehaviorAbortReason.RunnerStopped, null);
                runner.ClearExecutionState();
                runner.state = BehaviorRunnerState.Ready;
            }
            catch (Exception exception)
            {
                runner.FaultRunner(context, exception, runner.activePath);
                ExceptionDispatchInfo.Capture(exception).Throw();
                throw;
            }
        }
    }

}
