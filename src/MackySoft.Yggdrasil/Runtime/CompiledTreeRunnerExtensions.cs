using System;
using MackySoft.Yggdrasil.Compilation;
using MackySoft.Yggdrasil.Diagnostics;
using MackySoft.Yggdrasil.Runtime.State;

namespace MackySoft.Yggdrasil.Runtime
{
    public static class CompiledTreeRunnerExtensions
    {
        /// <summary>Creates independent control-flow state using the tree's shared task implementations.</summary>
        public static BehaviorTreeRunner<TContext> CreateRunner<TContext> (this CompiledTree<TContext> tree)
        {
            if (tree == null)
            {
                throw new ArgumentNullException(nameof(tree));
            }

            return new BehaviorTreeRunner<TContext>(tree);
        }

        /// <summary>Restores control-flow state without invoking task code or changing host state.</summary>
        public static BehaviorResult<BehaviorTreeRunner<TContext>> RestoreRunner<TContext> (
            this CompiledTree<TContext> tree, BehaviorRunnerControlState state)
        {
            return RunnerStateRestore<TContext>.Restore(tree, state);
        }

    }
}
