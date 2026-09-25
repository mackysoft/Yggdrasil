using MackySoft.Yggdrasil.Compilation;
using MackySoft.Yggdrasil.Definitions.Nodes;
using MackySoft.Yggdrasil.Diagnostics;
using MackySoft.Yggdrasil.Execution;
using MackySoft.Yggdrasil.Runtime.State;

namespace MackySoft.Yggdrasil.Runtime
{
    internal static class RunnerStateValidation<TContext>
    {
        internal static BehaviorResult Validate (CompiledTree<TContext> current, BehaviorRunnerControlState data)
        {
            if (data.State == BehaviorRunnerState.Ready)
            {
                return data.RunningPath.Count == 0
                    ? BehaviorResult.Success()
                    : Invalid(current, current.Root, "A ready runner must have an empty running path.");
            }
            if (data.State != BehaviorRunnerState.Running)
            {
                return Invalid(current, current.Root, "Only ready or running state can be restored.");
            }

            NodeDefinition<TContext> node = current.Root;
            for (int i = 0; i < data.RunningPath.Count; i++)
            {
                int childIndex = data.RunningPath[i];
                if (childIndex < 0 || childIndex >= node.Children.Count)
                {
                    return Invalid(current, node, "The running path contains a child index outside this node's children.");
                }
                node = node.Children[childIndex];
            }
            return node.Kind == NodeKind.Action
                ? BehaviorResult.Success()
                : Invalid(current, node, "A running path must end at an action.");
        }

        private static BehaviorResult Invalid (CompiledTree<TContext> current, NodeDefinition<TContext> node, string message)
        {
            return BehaviorResult.Failure(new BehaviorDiagnostic(
                BehaviorDiagnosticKind.InvalidState, message, node.Id, current.Locations[node.Id].NodePath));
        }
    }
}
