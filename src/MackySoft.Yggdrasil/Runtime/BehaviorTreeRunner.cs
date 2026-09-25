using System;
using System.Collections.Generic;
using MackySoft.Yggdrasil.Compilation;
using MackySoft.Yggdrasil.Definitions.Nodes;
using MackySoft.Yggdrasil.Diagnostics;
using MackySoft.Yggdrasil.Execution;
using MackySoft.Yggdrasil.Identifiers;
using MackySoft.Yggdrasil.Runtime.State;
using MackySoft.Yggdrasil.Runtime.Updates;
using MackySoft.Yggdrasil.Tasks;

namespace MackySoft.Yggdrasil.Runtime
{
    public sealed class BehaviorTreeRunner<TContext> : IDisposable
    {
        internal readonly object operationGate = new object();

        internal readonly List<NodeId> activePath = new List<NodeId>();

        internal readonly List<NodeId> runningPath = new List<NodeId>();

        internal readonly List<NodeId> nextRunningPath = new List<NodeId>();

        private BehaviorNodeTrace[] trace = Array.Empty<BehaviorNodeTrace>();

        private int traceCount;

        internal readonly HashSet<NodeId> abortNotified = new HashSet<NodeId>();

        internal CompiledTree<TContext> current;

        internal CompiledTree<TContext>? pending;

        internal BehaviorRunnerState state;

        internal BehaviorRunnerFault? fault;

        internal bool operationActive;

        internal NodeId lastInvokedNode;

        public CompiledTree<TContext> CurrentTree => current ?? throw new ObjectDisposedException(nameof(BehaviorTreeRunner<TContext>));

        public CompiledTree<TContext>? PendingTree => pending;

        public BehaviorRunnerState State => state;

        public BehaviorRunnerFault? Fault => fault;

        /// <summary>Gets the most recent tick's node results in evaluation order.</summary>
        /// <remarks>Reading and enumerating this view do not allocate. Consume it before the next runner operation; copy individual records to retain them.</remarks>
        public ReadOnlySpan<BehaviorNodeTrace> Trace => trace.AsSpan(0, traceCount);

        internal BehaviorTreeRunner (CompiledTree<TContext> current)
        {
            this.current = current ?? throw new ArgumentNullException(nameof(current));
            PrepareCapacity(current);
            state = BehaviorRunnerState.Ready;
        }

        internal void PrepareCapacity (CompiledTree<TContext> tree)
        {
            activePath.Capacity = Math.Max(activePath.Capacity, tree.MaximumDepth);
            runningPath.Capacity = Math.Max(runningPath.Capacity, tree.MaximumDepth);
            nextRunningPath.Capacity = Math.Max(nextRunningPath.Capacity, tree.MaximumDepth);
            if (trace.Length < tree.MaximumTraceCount)
            {
                Array.Resize(ref trace, tree.MaximumTraceCount);
            }
            abortNotified.EnsureCapacity(tree.MaximumDepth);
        }

        public BehaviorStatus Tick (TContext context)
        {
            return RunnerTick<TContext>.Execute(this, context);
        }

        public void Abort (TContext context)
        {
            RunnerAbort<TContext>.Execute(this, context);
        }

        /// <summary>Prepares an update from the same tree for application at the next tick.</summary>
        /// <remarks>The candidate is already compiled. This operation does not create or dispose task instances.</remarks>
        /// <exception cref="ArgumentException">The candidate belongs to another tree or changes the task contract of an existing node identity.</exception>
        /// <exception cref="InvalidOperationException">The runner is faulted, disposed, or already executing an operation.</exception>
        public void RequestUpdate (CompiledTree<TContext> compiled)
        {
            RunnerUpdate<TContext>.Request(this, compiled);
        }

        /// <summary>Captures control-flow state without advancing execution.</summary>
        /// <returns>An immutable snapshot that remains usable after this runner advances or shuts down.</returns>
        /// <remarks>Application state belongs to the host and is not captured. No task callback is invoked.</remarks>
        /// <exception cref="InvalidOperationException">The runner cannot be captured in its current state.</exception>
        public BehaviorRunnerControlState CaptureState ()
        {
            return RunnerStateCapture<TContext>.Capture(this);
        }

        public void Shutdown (TContext context)
        {
            RunnerShutdown<TContext>.Execute(this, context);
        }

        public void Dispose ()
        {
            using (EnterOperation())
            {
                if (state == BehaviorRunnerState.Disposed)
                {
                    return;
                }

                if (state == BehaviorRunnerState.Running)
                {
                    throw new InvalidOperationException("Shutdown a running behavior tree before disposing its runner.");
                }

                state = BehaviorRunnerState.Disposed;
                pending = null;
                current = null!;
                ClearExecutionState();
            }
        }

        internal void ApplyPending (TContext context)
        {
            if (pending == null)
            {
                return;
            }
            CompiledTree<TContext> candidate = pending;
            if (state == BehaviorRunnerState.Running)
            {
                int commonPathLength = GetCommonPathLength(candidate);
                if (commonPathLength < runningPath.Count)
                {
                    AbortPath(context, runningPath, BehaviorAbortReason.RevisionChanged, null, commonPathLength);
                    runningPath.RemoveRange(commonPathLength, runningPath.Count - commonPathLength);
                }
            }
            current = candidate;
            pending = null;
        }



        private int GetCommonPathLength (CompiledTree<TContext> candidate)
        {
            int commonPathLength = 0;
            NodeDefinition<TContext>? currentParent = null;
            NodeDefinition<TContext>? candidateParent = null;
            foreach (NodeId nodeId in runningPath)
            {
                if (!current.Nodes.TryGetValue(nodeId, out NodeDefinition<TContext> currentNode) || !candidate.Nodes.TryGetValue(nodeId, out NodeDefinition<TContext> candidateNode))
                {
                    break;
                }
                if (!RunningPathContinuity<TContext>.IsPreserved(currentNode, candidateNode, currentParent, candidateParent))
                {
                    break;
                }

                currentParent = currentNode;
                candidateParent = candidateNode;
                commonPathLength++;
            }
            return commonPathLength;
        }

        internal BehaviorStatus EvaluateNode (NodeDefinition<TContext> node, TContext context)
        {
            return RunnerEvaluation<TContext>.EvaluateNode(this, node, context);
        }

        internal BehaviorStatus EvaluateSequence (NodeDefinition<TContext> node, TContext context)
        {
            return RunnerEvaluation<TContext>.EvaluateSequence(this, node, context);
        }

        internal BehaviorStatus EvaluateSelector (NodeDefinition<TContext> node, TContext context)
        {
            return RunnerEvaluation<TContext>.EvaluateSelector(this, node, context);
        }

        internal BehaviorStatus EvaluateReactiveSelector (NodeDefinition<TContext> node, TContext context)
        {
            return RunnerEvaluation<TContext>.EvaluateReactiveSelector(this, node, context);
        }

        internal BehaviorStatus EvaluateWhenBranch (NodeDefinition<TContext> node, TContext context)
        {
            return RunnerEvaluation<TContext>.EvaluateWhenBranch(this, node, context);
        }

        internal BehaviorStatus EvaluateWhenCondition (NodeDefinition<TContext> node, TContext context)
        {
            return RunnerEvaluation<TContext>.EvaluateWhenCondition(this, node, context);
        }

        internal BehaviorStatus EvaluateWhenChild (NodeDefinition<TContext> node, TContext context)
        {
            return RunnerEvaluation<TContext>.EvaluateWhenChild(this, node, context);
        }

        internal BehaviorStatus EvaluateTask (NodeDefinition<TContext> node, TContext context)
        {
            return RunnerEvaluation<TContext>.EvaluateTask(this, node, context);
        }

        internal void AbortRunningSubtree (TContext context, NodeId root, BehaviorAbortReason reason)
        {
            int num = runningPath.IndexOf(root);
            if (num >= 0)
            {
                AbortPath(context, runningPath, reason, null, num);
                runningPath.RemoveRange(num, runningPath.Count - num);
            }
        }

        internal void AbortPath (TContext context, IReadOnlyList<NodeId> path, BehaviorAbortReason reason, NodeFault? faultValue, int startIndex = 0)
        {
            for (int i = path.Count - 1; i >= startIndex; i--)
            {
                NodeId nodeId = (lastInvokedNode = path[i]);
                if (current.Tasks.TryGetValue(nodeId, out var value) && value.Instance is IBehaviorAbortable<TContext> behaviorAbortable)
                {
                    abortNotified.Add(nodeId);
                    BehaviorTaskContext<TContext> taskContext = new BehaviorTaskContext<TContext>(context, nodeId);
                    behaviorAbortable.Abort(in taskContext, reason, faultValue);
                }
            }
        }

        internal void FaultRunner (TContext context, Exception primaryException, IReadOnlyList<NodeId> path)
        {
            RunnerFaultHandler<TContext>.Fault(this, context, primaryException, path);
        }

        internal int GetRunningChildIndex (NodeDefinition<TContext> node)
        {
            int depth = runningPath.IndexOf(node.Id);
            if (depth < 0 || depth + 1 == runningPath.Count)
            {
                return -1;
            }

            NodeId child = runningPath[depth + 1];
            for (int i = 0; i < node.Children.Count; i++)
            {
                if (node.Children[i].Id == child)
                {
                    return i;
                }
            }
            return -1;
        }

        internal void RecordTrace (NodeDefinition<TContext> node, BehaviorStatus status)
        {
            trace[traceCount++] = new BehaviorNodeTrace(current.Locations[node.Id], status);
        }

        internal void ClearTrace ()
        {
            Array.Clear(trace, 0, traceCount);
            traceCount = 0;
        }

        internal void ClearExecutionState ()
        {
            runningPath.Clear();
            activePath.Clear();
            nextRunningPath.Clear();
        }

        internal void EnsureCanExecute ()
        {
            if (state == BehaviorRunnerState.Faulted)
            {
                throw new InvalidOperationException("A faulted behavior runner only permits diagnostics and disposal.");
            }
            if (state == BehaviorRunnerState.Disposed)
            {
                throw new ObjectDisposedException("BehaviorTreeRunner");
            }
        }

        internal OperationScope EnterOperation ()
        {
            lock (operationGate)
            {
                if (operationActive)
                {
                    throw new InvalidOperationException("Concurrent or reentrant behavior runner operations are not allowed.");
                }
                operationActive = true;
                return new OperationScope(this);
            }
        }

        private void ExitOperation ()
        {
            lock (operationGate)
            {
                operationActive = false;
            }
        }

        internal readonly struct OperationScope : IDisposable
        {
            private readonly BehaviorTreeRunner<TContext> runner;

            internal OperationScope (BehaviorTreeRunner<TContext> runner)
            {
                this.runner = runner;
            }

            public void Dispose ()
            {
                runner.ExitOperation();
            }
        }






    }
}
