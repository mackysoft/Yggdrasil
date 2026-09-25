using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using MackySoft.Yggdrasil.Definitions.Nodes;
using MackySoft.Yggdrasil.Definitions.Values;
using MackySoft.Yggdrasil.Diagnostics;
using MackySoft.Yggdrasil.Identifiers;
using MackySoft.Yggdrasil.Tasks;

namespace MackySoft.Yggdrasil.Editing
{
    /// <summary>Represents the fixed content of one node captured from an editing document.</summary>
    public sealed class BehaviorNodeSnapshot<TContext>
    {
        internal BehaviorNodeSnapshot (NodeId id, NodeKind kind, BehaviorTaskContract<TContext>? taskContract, BehaviorFixedArguments? arguments, BehaviorNodePosition position, IReadOnlyList<NodeId> children)
        {
            Id = id;
            Kind = kind;
            TaskContract = taskContract;
            Arguments = arguments;
            Position = position;
            Children = children;
        }

        /// <summary>Creates one immutable node input for validated document reconstruction.</summary>
        /// <returns>Diagnostics when the node kind, task contract, or fixed arguments are inconsistent.</returns>
        public static BehaviorResult<BehaviorNodeSnapshot<TContext>> Create (
            NodeId id,
            NodeKind kind,
            BehaviorTaskContract<TContext>? taskContract,
            BehaviorFixedArguments? arguments,
            BehaviorNodePosition position,
            IReadOnlyList<NodeId> children)
        {
            BehaviorResult validation = Validate(id, kind, taskContract, arguments, children);
            if (!validation.IsSuccess)
            {
                return BehaviorResult<BehaviorNodeSnapshot<TContext>>.Failure(validation.Diagnostics);
            }

            NodeId[] copiedChildren = new NodeId[children.Count];
            for (int i = 0; i < copiedChildren.Length; i++)
            {
                copiedChildren[i] = children[i];
            }
            return BehaviorResult<BehaviorNodeSnapshot<TContext>>.Success(
                new BehaviorNodeSnapshot<TContext>(id, kind, taskContract, arguments, position, new ReadOnlyCollection<NodeId>(copiedChildren)));
        }

        /// <summary>Gets the node identity.</summary>
        public NodeId Id { get; }
        /// <summary>Gets the node kind.</summary>
        public NodeKind Kind { get; }
        /// <summary>Gets the selected task contract, or <see langword="null"/> for composite nodes.</summary>
        public BehaviorTaskContract<TContext>? TaskContract { get; }
        /// <summary>Gets the fixed arguments, or <see langword="null"/> when no value is supplied.</summary>
        public BehaviorFixedArguments? Arguments { get; }
        /// <summary>Gets the captured node position.</summary>
        public BehaviorNodePosition Position { get; }
        /// <summary>Gets child identities in their explicit sibling order.</summary>
        public IReadOnlyList<NodeId> Children { get; }

        internal static BehaviorResult Validate (
            NodeId id,
            NodeKind kind,
            BehaviorTaskContract<TContext>? taskContract,
            BehaviorFixedArguments? arguments,
            IReadOnlyList<NodeId>? children)
        {
            if (id.Value == Guid.Empty)
            {
                return Invalid("A node identity is required.");
            }
            if (children == null)
            {
                return Invalid("A child identity list is required.");
            }
            if (!IsKnownKind(kind))
            {
                return Invalid("The node kind is not supported.");
            }
            if (!TryGetTaskKind(kind, out BehaviorTaskKind taskKind))
            {
                return taskContract == null && arguments == null
                    ? BehaviorResult.Success()
                    : Invalid("Composite nodes cannot have a task contract or fixed arguments.");
            }
            if (taskContract == null)
            {
                return Invalid("A task node requires a task contract.");
            }
            if (taskContract.Kind != taskKind)
            {
                return Invalid("The task contract does not match the node kind.");
            }

            BehaviorResult<BehaviorTaskContract<TContext>> described = BehaviorTaskContracts<TContext>.Describe(taskContract.Source, taskContract.Kind, taskContract.ArgumentsType);
            if (!described.IsSuccess)
            {
                return BehaviorResult.Failure(described.Diagnostics);
            }
            if (taskContract.ArgumentsType == null)
            {
                return arguments == null
                    ? BehaviorResult.Success()
                    : Invalid("A task contract without arguments cannot have fixed arguments.");
            }
            return arguments == null || arguments.ValueType == taskContract.ArgumentsType
                ? BehaviorResult.Success()
                : Invalid("The fixed argument type does not match the task contract.");
        }

        internal static bool IsContainer (NodeKind kind) => kind == NodeKind.Sequence || kind == NodeKind.Selector || kind == NodeKind.ReactiveSelector || kind == NodeKind.When;

        private static bool IsKnownKind (NodeKind kind) => kind == NodeKind.Sequence || kind == NodeKind.Selector || kind == NodeKind.ReactiveSelector || kind == NodeKind.When || kind == NodeKind.Condition || kind == NodeKind.Action;

        private static bool TryGetTaskKind (NodeKind kind, out BehaviorTaskKind taskKind)
        {
            if (kind == NodeKind.Action)
            {
                taskKind = BehaviorTaskKind.Action;
                return true;
            }
            if (kind == NodeKind.Condition || kind == NodeKind.When)
            {
                taskKind = BehaviorTaskKind.Condition;
                return true;
            }
            taskKind = default;
            return false;
        }

        private static BehaviorResult Invalid (string message) => BehaviorResult.Failure(new BehaviorDiagnostic(BehaviorDiagnosticKind.InvalidDefinition, message));
    }
}
