using System;
using MackySoft.Yggdrasil.Compilation;
using MackySoft.Yggdrasil.Diagnostics;
using MackySoft.Yggdrasil.Execution;
using MackySoft.Yggdrasil.Runtime.State;

namespace MackySoft.Yggdrasil.Runtime
{
    internal static class RunnerStateRestore<TContext>
    {
        internal static BehaviorResult<BehaviorTreeRunner<TContext>> Restore (
            CompiledTree<TContext> current, BehaviorRunnerControlState state)
        {
            if (current == null)
            {
                throw new ArgumentNullException(nameof(current));
            }
            if (state == null)
            {
                throw new ArgumentNullException(nameof(state));
            }
            var validation = RunnerStateValidation<TContext>.Validate(current, state);
            if (!validation.IsSuccess)
            {
                return BehaviorResult<BehaviorTreeRunner<TContext>>.Failure(validation.Diagnostics);
            }

            BehaviorTreeRunner<TContext> runner = new BehaviorTreeRunner<TContext>(current);
            if (state.State == BehaviorRunnerState.Running)
            {
                var node = current.Root;
                runner.runningPath.Add(node.Id);
                for (int i = 0; i < state.RunningPath.Count; i++)
                {
                    node = node.Children[state.RunningPath[i]];
                    runner.runningPath.Add(node.Id);
                }
            }
            runner.state = state.State;
            return BehaviorResult<BehaviorTreeRunner<TContext>>.Success(runner);
        }
    }
}
