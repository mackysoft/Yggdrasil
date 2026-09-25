using System;
using System.Collections.Generic;
using MackySoft.Yggdrasil.Diagnostics;
using MackySoft.Yggdrasil.Execution;
using MackySoft.Yggdrasil.Identifiers;

namespace MackySoft.Yggdrasil.Runtime
{
    internal static class RunnerFaultHandler<TContext>
    {
        internal static void Fault (BehaviorTreeRunner<TContext> runner, TContext context, Exception primaryException, IReadOnlyList<NodeId> path)
        {
            NodeFault primary = CreatePrimaryFault(runner, primaryException, path);
            List<BehaviorFaultTrace> traces = CreateTraces(primary, primaryException);
            NotifyRemainingAbortables(runner, context, path, primary, traces);
            runner.ClearExecutionState();
            runner.state = BehaviorRunnerState.Faulted;
            runner.fault = new BehaviorRunnerFault(primary, traces);
        }

        private static NodeFault CreatePrimaryFault (BehaviorTreeRunner<TContext> runner, Exception exception, IReadOnlyList<NodeId> path)
        {
            NodeId nodeId = ResolveFaultNodeId(runner.lastInvokedNode, path);
            string nodePath = (runner.current.Locations.TryGetValue(nodeId, out var value) ? value.NodePath : "root");
            return new NodeFault(runner.current.TreeId, runner.current.RevisionId, nodeId, nodePath, exception);
        }

        private static NodeId ResolveFaultNodeId (NodeId lastInvokedNode, IReadOnlyList<NodeId> path)
        {
            if (lastInvokedNode.IsValid || path.Count == 0)
            {
                return lastInvokedNode;
            }
            return path[path.Count - 1];
        }

        private static List<BehaviorFaultTrace> CreateTraces (NodeFault primary, Exception exception)
        {
            return new List<BehaviorFaultTrace>
            {
                new BehaviorFaultTrace(1, primary.NodeId, primary.NodePath, exception)
            };
        }

        private static void NotifyRemainingAbortables (BehaviorTreeRunner<TContext> runner, TContext context, IReadOnlyList<NodeId> path, NodeFault primary, List<BehaviorFaultTrace> traces)
        {
            RunnerFaultTransition<TContext> transition = new RunnerFaultTransition<TContext>(runner, context, primary, traces);
            transition.Notify(path);
            transition.Notify(runner.runningPath);
        }
    }
}
