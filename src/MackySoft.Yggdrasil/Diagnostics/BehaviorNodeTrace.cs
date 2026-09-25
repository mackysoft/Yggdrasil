using MackySoft.Yggdrasil.Execution;
using MackySoft.Yggdrasil.Identifiers;
namespace MackySoft.Yggdrasil.Diagnostics
{
    /// <summary>Records one node result in evaluation order.</summary>
    public readonly struct BehaviorNodeTrace
    {
        private readonly BehaviorNodeLocation? location;

        internal BehaviorNodeTrace (BehaviorNodeLocation location, BehaviorStatus status)
        {
            this.location = location;
            Status = status;
        }

        public BehaviorTreeId TreeId => location?.TreeId ?? default;
        public BehaviorRevisionId RevisionId => location?.RevisionId ?? default;
        public NodeId NodeId => location?.NodeId ?? default;
        public string NodePath => location?.NodePath ?? string.Empty;
        public BehaviorStatus Status { get; }
    }

}
