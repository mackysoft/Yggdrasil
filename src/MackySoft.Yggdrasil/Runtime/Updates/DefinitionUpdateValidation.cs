using MackySoft.Yggdrasil.Definitions;
using MackySoft.Yggdrasil.Definitions.Nodes;
using MackySoft.Yggdrasil.Diagnostics;
using MackySoft.Yggdrasil.Identifiers;

namespace MackySoft.Yggdrasil.Runtime.Updates
{
    internal static class DefinitionUpdateValidation<TContext>
    {
        internal static BehaviorResult Validate (BehaviorTreeDefinition<TContext> current, BehaviorTreeDefinition<TContext> candidate)
        {
            if (current.TreeId != candidate.TreeId)
            {
                return Invalid("The current and pending definitions must belong to the same tree lineage.");
            }
            foreach (NodeDefinition<TContext> node in current.NodeIndex.Values)
            {
                if (candidate.TryGetNode(node.Id, out NodeDefinition<TContext>? next)
                    && (node.Kind != next!.Kind || node.TaskContract?.ArgumentsType != next.TaskContract?.ArgumentsType
                        || node.TaskSource?.TaskType != next.TaskSource?.TaskType
                        || !Equals(node.TaskSource?.TaskDelegate, next.TaskSource?.TaskDelegate)))
                {
                    return Invalid("A shared node identity has a different task contract.", node.Id);
                }
            }

            // Deserialization can reconstruct arguments independently. Admission does not imply that the running path can continue.
            return BehaviorResult.Success();
        }

        private static BehaviorResult Invalid (string message, NodeId? nodeId = null)
        {
            return BehaviorResult.Failure(new BehaviorDiagnostic(BehaviorDiagnosticKind.InvalidDefinition, message, nodeId));
        }
    }
}
