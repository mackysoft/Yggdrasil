using System;
using System.Runtime.ExceptionServices;
using MackySoft.Yggdrasil.Execution;

namespace MackySoft.Yggdrasil.Runtime
{
    internal static class RunnerTick<TContext>
    {
        internal static BehaviorStatus Execute (BehaviorTreeRunner<TContext> runner, TContext context)
        {
            using (runner.EnterOperation())
            {
                runner.EnsureCanExecute();
                try
                {
                    Prepare(runner, context);
                    return Evaluate(runner, context);
                }
                catch (Exception exception)
                {
                    runner.FaultRunner(context, exception, runner.activePath);
                    ExceptionDispatchInfo.Capture(exception).Throw();
                    throw;
                }
            }
        }

        private static void Prepare (BehaviorTreeRunner<TContext> runner, TContext context)
        {
            runner.ClearTrace();
            runner.abortNotified.Clear();
            runner.ApplyPending(context);
            runner.activePath.Clear();
            runner.nextRunningPath.Clear();
        }

        private static BehaviorStatus Evaluate (BehaviorTreeRunner<TContext> runner, TContext context)
        {
            BehaviorStatus status = runner.EvaluateNode(runner.current.Root, context);
            Complete(runner, status);
            return status;
        }

        private static void Complete (BehaviorTreeRunner<TContext> runner, BehaviorStatus status)
        {
            if (status == BehaviorStatus.Running)
            {
                runner.runningPath.Clear();
                runner.runningPath.AddRange(runner.nextRunningPath);
                runner.state = BehaviorRunnerState.Running;
                return;
            }

            runner.ClearExecutionState();
            runner.state = BehaviorRunnerState.Ready;
        }
    }

}
