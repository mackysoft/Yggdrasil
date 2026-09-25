using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using MackySoft.Yggdrasil.Execution;

namespace MackySoft.Yggdrasil.Runtime.State
{
    /// <summary>Contains control-flow state to restore against a tree supplied by the host.</summary>
    public sealed class BehaviorRunnerControlState
    {
        public BehaviorRunnerControlState (BehaviorRunnerState state, IReadOnlyList<int> runningPath)
            : this(state, CopyPath(runningPath))
        {
        }

        // The core passes newly allocated paths that cannot be mutated by a caller.
        internal BehaviorRunnerControlState (BehaviorRunnerState state, int[] ownedPath)
        {
            State = state;
            RunningPath = ownedPath.Length == 0
                ? Array.Empty<int>()
                : new ReadOnlyCollection<int>(ownedPath);
        }

        private static int[] CopyPath (IReadOnlyList<int> runningPath)
        {
            if (runningPath == null)
            {
                throw new ArgumentNullException(nameof(runningPath));
            }
            if (runningPath.Count == 0)
            {
                return Array.Empty<int>();
            }
            int[] result = new int[runningPath.Count];
            for (int i = 0; i < result.Length; i++)
            {
                result[i] = runningPath[i];
            }
            return result;
        }

        public BehaviorRunnerState State { get; }

        /// <summary>Child ordinals from the root to the running action. Ready state has an empty path.</summary>
        /// <remarks>A running root action also has an empty path.</remarks>
        public IReadOnlyList<int> RunningPath { get; }
    }
}
