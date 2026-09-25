using System;
using System.Collections.Generic;
using MackySoft.Yggdrasil.Compilation.Binding;
using MackySoft.Yggdrasil.Diagnostics;
using MackySoft.Yggdrasil.Execution;
using MackySoft.Yggdrasil.Identifiers;
using MackySoft.Yggdrasil.Tasks;

namespace MackySoft.Yggdrasil.Runtime
{
    internal sealed class RunnerFaultTransition<TContext>
    {
        private readonly BehaviorTreeRunner<TContext> runner;
        private readonly TContext context;
        private readonly NodeFault primary;
        private readonly List<BehaviorFaultTrace> traces;
        private readonly HashSet<NodeId> notified;

        internal RunnerFaultTransition (BehaviorTreeRunner<TContext> runner, TContext context, NodeFault primary, List<BehaviorFaultTrace> traces)
        {
            this.runner = runner;
            this.context = context;
            this.primary = primary;
            this.traces = traces;
            notified = new HashSet<NodeId>(runner.abortNotified);
        }

        internal void Notify (IReadOnlyList<NodeId> path)
        {
            for (int i = path.Count - 1; i >= 0; i--)
            {
                NotifyNode(path[i]);
            }
        }

        private void NotifyNode (NodeId nodeId)
        {
            if (!TryGetAbortable(nodeId, out IBehaviorAbortable<TContext> abortable))
            {
                return;
            }

            try
            {
                Abort(nodeId, abortable);
            }
            catch (Exception secondary)
            {
                traces.Add(new BehaviorFaultTrace(traces.Count + 1, nodeId, runner.current.Locations[nodeId].NodePath, secondary));
            }
        }

        private bool TryGetAbortable (NodeId nodeId, out IBehaviorAbortable<TContext> abortable)
        {
            if (!notified.Add(nodeId)
                || !runner.current.Tasks.TryGetValue(nodeId, out BoundTask<TContext> task)
                || !(task.Instance is IBehaviorAbortable<TContext> resolved))
            {
                abortable = null!;
                return false;
            }

            abortable = resolved;
            return true;
        }

        private void Abort (NodeId nodeId, IBehaviorAbortable<TContext> abortable)
        {
            runner.abortNotified.Add(nodeId);
            BehaviorTaskContext<TContext> taskContext = new BehaviorTaskContext<TContext>(context, nodeId);
            abortable.Abort(in taskContext, BehaviorAbortReason.NodeFault, primary);
        }
    }

}
