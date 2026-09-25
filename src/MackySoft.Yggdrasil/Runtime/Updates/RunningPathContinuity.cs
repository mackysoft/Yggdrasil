using MackySoft.Yggdrasil.Definitions.Nodes;
using MackySoft.Yggdrasil.Identifiers;
namespace MackySoft.Yggdrasil.Runtime.Updates
{
    internal static class RunningPathContinuity<TContext>
    {


        internal static bool IsPreserved (NodeDefinition<TContext> currentNode, NodeDefinition<TContext> candidateNode, NodeDefinition<TContext>? currentParent, NodeDefinition<TContext>? candidateParent)
        {
            return HasSameExecutionIdentity(currentNode, candidateNode) && HasSameParentChildRelationship(currentNode.Id, currentParent, candidateParent);
        }

        private static bool HasSameExecutionIdentity (NodeDefinition<TContext> currentNode, NodeDefinition<TContext> candidateNode)
        {
            return currentNode.Id == candidateNode.Id
                && currentNode.Kind == candidateNode.Kind
                && currentNode.TaskSource?.TaskType == candidateNode.TaskSource?.TaskType
                && Equals(currentNode.TaskSource?.TaskDelegate, candidateNode.TaskSource?.TaskDelegate)
                && currentNode.TaskConfigurationRevisionId == candidateNode.TaskConfigurationRevisionId
                // Imported identifiers do not prove that the bound arguments are unchanged.
                && ReferenceEquals(currentNode.Arguments, candidateNode.Arguments);
        }

        private static bool HasSameParentChildRelationship (NodeId nodeId, NodeDefinition<TContext>? currentParent, NodeDefinition<TContext>? candidateParent)
        {
            if (currentParent == null || candidateParent == null)
            {
                return currentParent == null && candidateParent == null;
            }

            return IsChild(currentParent, nodeId) && IsChild(candidateParent, nodeId);
        }

        private static bool IsChild (NodeDefinition<TContext> parent, NodeId childId)
        {
            for (int i = 0; i < parent.Children.Count; i++)
            {
                if (parent.Children[i].Id == childId)
                {
                    return true;
                }
            }

            return false;
        }
    }
}
