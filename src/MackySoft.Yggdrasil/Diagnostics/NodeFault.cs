using System;
using MackySoft.Yggdrasil.Identifiers;

namespace MackySoft.Yggdrasil.Diagnostics
{
    /// <summary>Describes the primary failure that stopped a runner.</summary>
    public sealed class NodeFault
    {
        internal NodeFault (BehaviorTreeId treeId, BehaviorRevisionId revisionId, NodeId nodeId, string nodePath, Exception exception)
        {
            TreeId = treeId;
            RevisionId = revisionId;
            NodeId = nodeId;
            NodePath = nodePath;
            Exception = exception;
        }

        public BehaviorTreeId TreeId { get; }
        public BehaviorRevisionId RevisionId { get; }
        public NodeId NodeId { get; }
        public string NodePath { get; }
        public Exception Exception { get; }
    }

}
