using System;
using MackySoft.Yggdrasil.Identifiers;

namespace MackySoft.Yggdrasil.Diagnostics
{
    /// <summary>Describes one invalid behavior tree input with its affected location when known.</summary>
    public sealed class BehaviorDiagnostic
    {
        public BehaviorDiagnostic (BehaviorDiagnosticKind kind, string message, NodeId? nodeId = null, string? nodePath = null)
        {
            Kind = kind;
            Message = message ?? throw new ArgumentNullException(nameof(message));
            NodeId = nodeId;
            NodePath = nodePath;
        }

        public BehaviorDiagnosticKind Kind { get; }
        public string Message { get; }
        public NodeId? NodeId { get; }
        public string? NodePath { get; }

        public override string ToString ()
        {
            string location = NodePath != null
                ? " at " + NodePath
                : NodeId.HasValue ? " at node " + NodeId.Value : string.Empty;
            return Kind + ": " + Message + location;
        }
    }

}
