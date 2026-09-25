using System;
using MackySoft.Yggdrasil.Definitions.Nodes;
using MackySoft.Yggdrasil.Execution;

namespace MackySoft.Yggdrasil.Runtime
{

    internal static class RunnerEvaluation<TContext>
    {
        internal static BehaviorStatus EvaluateNode (BehaviorTreeRunner<TContext> runner, NodeDefinition<TContext> node, TContext context)
        {
            runner.activePath.Add(node.Id);
            BehaviorStatus status = EvaluateByKind(runner, node, context);
            runner.RecordTrace(node, status);
            CaptureRunningPath(runner, status);
            runner.activePath.RemoveAt(runner.activePath.Count - 1);
            return status;
        }

        private static BehaviorStatus EvaluateByKind (BehaviorTreeRunner<TContext> runner, NodeDefinition<TContext> node, TContext context)
        {
            return node.Kind == NodeKind.Sequence || node.Kind == NodeKind.Selector
                ? EvaluateComposite(runner, node, context)
                : EvaluateSpecialNode(runner, node, context);
        }

        private static BehaviorStatus EvaluateSpecialNode (BehaviorTreeRunner<TContext> runner, NodeDefinition<TContext> node, TContext context)
        {
            if (node.Kind == NodeKind.ReactiveSelector)
            {
                return EvaluateReactiveSelector(runner, node, context);
            }

            return node.Kind == NodeKind.When
                ? EvaluateWhenBranch(runner, node, context)
                : EvaluateTaskOrThrow(runner, node, context);
        }

        private static BehaviorStatus EvaluateTaskOrThrow (BehaviorTreeRunner<TContext> runner, NodeDefinition<TContext> node, TContext context)
        {
            return node.Kind == NodeKind.Condition || node.Kind == NodeKind.Action
                ? EvaluateTask(runner, node, context)
                : ThrowUnsupportedNodeKind();
        }

        private static BehaviorStatus ThrowUnsupportedNodeKind () => throw new InvalidOperationException("The compiled tree contains an unsupported node kind.");

        private static BehaviorStatus EvaluateComposite (BehaviorTreeRunner<TContext> runner, NodeDefinition<TContext> node, TContext context)
        {
            return node.Kind == NodeKind.Sequence
                ? EvaluateSequence(runner, node, context)
                : EvaluateSelector(runner, node, context);
        }

        private static void CaptureRunningPath (BehaviorTreeRunner<TContext> runner, BehaviorStatus status)
        {
            if (status == BehaviorStatus.Running && runner.nextRunningPath.Count == 0)
            {
                runner.nextRunningPath.AddRange(runner.activePath);
            }
        }

        internal static BehaviorStatus EvaluateSequence (BehaviorTreeRunner<TContext> runner, NodeDefinition<TContext> node, TContext context)
        {
            int start = Math.Max(0, runner.GetRunningChildIndex(node));
            for (int i = start; i < node.Children.Count; i++)
            {
                BehaviorStatus status = EvaluateNode(runner, node.Children[i], context);
                if (status == BehaviorStatus.Running)
                {
                    return BehaviorStatus.Running;
                }

                if (status == BehaviorStatus.Failure)
                {
                    return BehaviorStatus.Failure;
                }
            }

            return BehaviorStatus.Success;
        }

        internal static BehaviorStatus EvaluateSelector (BehaviorTreeRunner<TContext> runner, NodeDefinition<TContext> node, TContext context)
        {
            int start = Math.Max(0, runner.GetRunningChildIndex(node));
            for (int i = start; i < node.Children.Count; i++)
            {
                BehaviorStatus status = EvaluateNode(runner, node.Children[i], context);
                if (status == BehaviorStatus.Running)
                {
                    return BehaviorStatus.Running;
                }

                if (status == BehaviorStatus.Success)
                {
                    return BehaviorStatus.Success;
                }
            }

            return BehaviorStatus.Failure;
        }

        internal static BehaviorStatus EvaluateReactiveSelector (BehaviorTreeRunner<TContext> runner, NodeDefinition<TContext> node, TContext context)
        {
            int selectedIndex = runner.GetRunningChildIndex(node);
            for (int i = 0; i < node.Children.Count; i++)
            {
                NodeDefinition<TContext> branch = node.Children[i];
                if (!IsEligible(runner, branch, context))
                {
                    continue;
                }

                AbortDisplacedBranch(runner, node, selectedIndex, i, context);
                BehaviorStatus status = EvaluateBranch(runner, branch, context);
                if (status != BehaviorStatus.Failure)
                {
                    return status;
                }

                ClearFailedCandidate(runner, branch);
                selectedIndex = -1;
            }

            return FailReactiveSelector(runner, node, selectedIndex, context);
        }

        private static bool IsEligible (BehaviorTreeRunner<TContext> runner, NodeDefinition<TContext> branch, TContext context)
        {
            return branch.Kind != NodeKind.When || EvaluateWhenCondition(runner, branch, context) == BehaviorStatus.Success;
        }

        private static void AbortDisplacedBranch (BehaviorTreeRunner<TContext> runner, NodeDefinition<TContext> node, int previousIndex, int selectedIndex, TContext context)
        {
            if (previousIndex >= 0 && previousIndex != selectedIndex)
            {
                runner.AbortRunningSubtree(context, node.Children[previousIndex].Id, BehaviorAbortReason.BranchChanged);
            }
        }

        private static BehaviorStatus EvaluateBranch (BehaviorTreeRunner<TContext> runner, NodeDefinition<TContext> branch, TContext context)
        {
            return branch.Kind == NodeKind.When
                ? EvaluateWhenChild(runner, branch, context)
                : EvaluateNode(runner, branch, context);
        }

        private static void ClearFailedCandidate (BehaviorTreeRunner<TContext> runner, NodeDefinition<TContext> branch)
        {
            int pathStart = runner.runningPath.IndexOf(branch.Id);
            if (pathStart >= 0)
            {
                runner.runningPath.RemoveRange(pathStart, runner.runningPath.Count - pathStart);
            }

        }

        private static BehaviorStatus FailReactiveSelector (BehaviorTreeRunner<TContext> runner, NodeDefinition<TContext> node, int previousIndex, TContext context)
        {
            if (previousIndex >= 0)
            {
                runner.AbortRunningSubtree(context, node.Children[previousIndex].Id, BehaviorAbortReason.BranchChanged);
            }

            return BehaviorStatus.Failure;
        }

        internal static BehaviorStatus EvaluateWhenBranch (BehaviorTreeRunner<TContext> runner, NodeDefinition<TContext> node, TContext context)
        {
            if (EvaluateTask(runner, node, context) == BehaviorStatus.Success)
            {
                return EvaluateNode(runner, node.Children[0], context);
            }

            runner.AbortRunningSubtree(context, node.Id, BehaviorAbortReason.BranchChanged);
            return BehaviorStatus.Failure;
        }

        internal static BehaviorStatus EvaluateWhenCondition (BehaviorTreeRunner<TContext> runner, NodeDefinition<TContext> node, TContext context)
        {
            runner.activePath.Add(node.Id);
            BehaviorStatus status = EvaluateTask(runner, node, context);
            runner.RecordTrace(node, status);
            runner.activePath.RemoveAt(runner.activePath.Count - 1);
            return status;
        }

        internal static BehaviorStatus EvaluateWhenChild (BehaviorTreeRunner<TContext> runner, NodeDefinition<TContext> node, TContext context)
        {
            runner.activePath.Add(node.Id);
            BehaviorStatus status = EvaluateNode(runner, node.Children[0], context);
            runner.RecordTrace(node, status);
            CaptureRunningPath(runner, status);
            runner.activePath.RemoveAt(runner.activePath.Count - 1);
            return status;
        }

        internal static BehaviorStatus EvaluateTask (BehaviorTreeRunner<TContext> runner, NodeDefinition<TContext> node, TContext context)
        {
            runner.lastInvokedNode = node.Id;
            BehaviorTaskContext<TContext> taskContext = new BehaviorTaskContext<TContext>(context, node.Id);
            BehaviorStatus result = runner.current.Tasks[node.Id].Evaluate(in taskContext);
            if (result != BehaviorStatus.Success && result != BehaviorStatus.Failure && result != BehaviorStatus.Running)
            {
                throw new InvalidOperationException("A behavior action returned an unsupported status.");
            }

            return result;
        }
    }
}
