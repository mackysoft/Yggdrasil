using System.Collections.Generic;
using MackySoft.Yggdrasil.Definitions.Nodes;
using MackySoft.Yggdrasil.Definitions.Values;
using MackySoft.Yggdrasil.Identifiers;
using MackySoft.Yggdrasil.Tasks;

namespace MackySoft.Yggdrasil.Construction
{
    internal sealed class DraftNode<TContext>
    {
        internal DraftNode (NodeId id, NodeKind kind, BehaviorTaskContract<TContext>? taskContract, BehaviorFixedArguments? arguments, BehaviorRevisionId? taskConfigurationRevisionId)
        {
            Id = id;
            Kind = kind;
            TaskContract = taskContract;
            Arguments = arguments;
            TaskConfigurationRevisionId = taskConfigurationRevisionId;
        }

        internal NodeId Id { get; }
        internal NodeKind Kind { get; }
        internal BehaviorTaskContract<TContext>? TaskContract { get; }
        internal BehaviorFixedArguments? Arguments { get; }
        internal BehaviorRevisionId? TaskConfigurationRevisionId { get; }
        internal List<DraftNode<TContext>> Children { get; } = new List<DraftNode<TContext>>();
    }
}
