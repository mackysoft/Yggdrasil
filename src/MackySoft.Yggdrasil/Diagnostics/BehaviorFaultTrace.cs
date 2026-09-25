using System;
using MackySoft.Yggdrasil.Identifiers;

namespace MackySoft.Yggdrasil.Diagnostics
{
    /// <summary>Records an exception observed while a runner was transitioning to the faulted state.</summary>
    public sealed class BehaviorFaultTrace
    {
        internal BehaviorFaultTrace (int ordinal, NodeId nodeId, string nodePath, Exception exception)
        {
            Ordinal = ordinal;
            NodeId = nodeId;
            NodePath = nodePath;
            Exception = exception;
        }

        public int Ordinal { get; }
        public NodeId NodeId { get; }
        public string NodePath { get; }
        public Exception Exception { get; }
    }

}
