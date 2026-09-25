using System;
using MackySoft.Yggdrasil.Runtime.State;

namespace MackySoft.Yggdrasil.Runtime
{
    internal static class RunnerStateCapture<TContext>
    {
        internal static BehaviorRunnerControlState Capture (BehaviorTreeRunner<TContext> runner)
        {
            using (runner.EnterOperation())
            {
                runner.EnsureCanExecute();
                if (runner.pending != null)
                {
                    throw new InvalidOperationException("Apply the pending tree update through the normal tick before capturing state.");
                }

                int count = Math.Max(0, runner.runningPath.Count - 1);
                int[] path = count == 0 ? Array.Empty<int>() : new int[count];
                for (int i = 0; i < path.Length; i++)
                {
                    path[i] = runner.GetRunningChildIndex(runner.current.Nodes[runner.runningPath[i]]);
                }
                return new BehaviorRunnerControlState(runner.state, path);
            }
        }
    }
}
