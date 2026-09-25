using MackySoft.Yggdrasil.Identifiers;

namespace MackySoft.Yggdrasil.Diagnostics
{
    /// <summary>Identifies one compiled node independently of a runner or task instance.</summary>
    internal sealed class BehaviorNodeLocation
    {
        internal BehaviorNodeLocation (BehaviorTreeId treeId, BehaviorRevisionId revisionId, NodeId nodeId, string nodePath)
        {
            TreeId = treeId;
            RevisionId = revisionId;
            NodeId = nodeId;
            NodePath = nodePath;
        }

        internal BehaviorTreeId TreeId { get; }
        internal BehaviorRevisionId RevisionId { get; }
        internal NodeId NodeId { get; }
        internal string NodePath { get; }
    }
}
