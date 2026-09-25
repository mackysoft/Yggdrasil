using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using MackySoft.Yggdrasil.Definitions.Values;
using MackySoft.Yggdrasil.Diagnostics;
using MackySoft.Yggdrasil.Identifiers;
using MackySoft.Yggdrasil.Tasks;

namespace MackySoft.Yggdrasil.Definitions.Nodes
{
    /// <summary>Represents one validated, immutable node in a behavior tree definition.</summary>
    public sealed class NodeDefinition<TContext>
    {
        private NodeDefinition (NodeId id, NodeKind kind, BehaviorTaskContract<TContext>? taskContract, BehaviorFixedArguments? arguments, BehaviorRevisionId? taskConfigurationRevisionId, IReadOnlyList<NodeDefinition<TContext>> children)
        {
            Id = id;
            Kind = kind;
            TaskContract = taskContract;
            Arguments = arguments;
            TaskConfigurationRevisionId = taskConfigurationRevisionId;
            Children = children;
        }

        /// <summary>Gets the stable node identity.</summary>
        public NodeId Id { get; }

        /// <summary>Gets the node's structural role.</summary>
        public NodeKind Kind { get; }

        /// <summary>Gets the selected task invocation contract, or <see langword="null"/> for composite nodes.</summary>
        public BehaviorTaskContract<TContext>? TaskContract { get; }

        /// <summary>Gets the task source, or <see langword="null"/> for composite nodes.</summary>
        public BehaviorTaskSource? TaskSource => TaskContract?.Source;

        /// <summary>Gets the fixed task arguments, or <see langword="null"/> when no arguments are declared.</summary>
        public BehaviorFixedArguments? Arguments { get; }

        /// <summary>Gets the definition revision that last changed this node's task selection or fixed arguments.</summary>
        public BehaviorRevisionId? TaskConfigurationRevisionId { get; }

        /// <summary>Gets the explicitly ordered child nodes.</summary>
        public IReadOnlyList<NodeDefinition<TContext>> Children { get; }

        /// <summary>Creates a node after validating its task contract and structural role.</summary>
        /// <returns>The node, or diagnostics for an invalid identity, kind, task contract, arguments, revision, or child structure.</returns>
        /// <exception cref="ArgumentNullException">The children list is null.</exception>
        /// <exception cref="ArgumentException">The children list contains a null node.</exception>
        public static BehaviorResult<NodeDefinition<TContext>> Create (NodeId id, NodeKind kind, BehaviorTaskContract<TContext>? taskContract, BehaviorFixedArguments? arguments, BehaviorRevisionId? taskConfigurationRevisionId, IReadOnlyList<NodeDefinition<TContext>> children)
        {
            if (!id.IsValid)
            {
                return Invalid("A node identifier is required.", id);
            }
            if (!Enum.IsDefined(typeof(NodeKind), kind))
            {
                return Invalid("The node kind is invalid.", id);
            }
            if (children == null)
            {
                throw new ArgumentNullException(nameof(children));
            }

            NodeDefinition<TContext>[] copiedChildren = new NodeDefinition<TContext>[children.Count];
            for (int i = 0; i < copiedChildren.Length; i++)
            {
                copiedChildren[i] = children[i] ?? throw new ArgumentException("A node child is required.", nameof(children));
            }

            BehaviorResult task = ValidateTask(kind, taskContract, arguments, taskConfigurationRevisionId, id);
            if (!task.IsSuccess)
            {
                return BehaviorResult<NodeDefinition<TContext>>.Failure(task.Diagnostics);
            }

            BehaviorResult shape = ValidateShape(kind, copiedChildren, id);
            return shape.IsSuccess
                ? BehaviorResult<NodeDefinition<TContext>>.Success(new NodeDefinition<TContext>(id, kind, taskContract, arguments, taskConfigurationRevisionId, new ReadOnlyCollection<NodeDefinition<TContext>>(copiedChildren)))
                : BehaviorResult<NodeDefinition<TContext>>.Failure(shape.Diagnostics);
        }

        internal static bool IsTask (NodeKind kind) => kind == NodeKind.Action || kind == NodeKind.Condition || kind == NodeKind.When;

        internal static BehaviorTaskKind? GetTaskKind (NodeKind kind)
        {
            if (kind == NodeKind.Action)
            {
                return BehaviorTaskKind.Action;
            }
            if (kind == NodeKind.Condition || kind == NodeKind.When)
            {
                return BehaviorTaskKind.Condition;
            }
            return null;
        }

        internal static bool CanContainChild (NodeKind kind) => kind == NodeKind.Sequence || kind == NodeKind.Selector || kind == NodeKind.ReactiveSelector || kind == NodeKind.When;

        private static BehaviorResult ValidateTask (NodeKind kind, BehaviorTaskContract<TContext>? contract, BehaviorFixedArguments? arguments, BehaviorRevisionId? taskConfigurationRevisionId, NodeId id)
        {
            BehaviorTaskKind? requiredKind = GetTaskKind(kind);
            if (!requiredKind.HasValue)
            {
                return contract == null && arguments == null && taskConfigurationRevisionId == null
                    ? BehaviorResult.Success()
                    : InvalidResult("A composite node cannot have a task contract, arguments, or task revision.", id);
            }
            if (contract == null || !taskConfigurationRevisionId.HasValue || !taskConfigurationRevisionId.Value.IsValid)
            {
                return InvalidResult("A task node requires a contract and task revision.", id);
            }
            if (contract.Kind != requiredKind.Value)
            {
                return InvalidResult("The task contract is not valid for this node.", id);
            }
            if (contract.ArgumentsType == null)
            {
                return arguments == null
                    ? BehaviorResult.Success()
                    : InvalidResult("A task without declared arguments cannot contain fixed arguments.", id);
            }
            return arguments != null && arguments.ValueType == contract.ArgumentsType
                ? BehaviorResult.Success()
                : InvalidResult("A task with declared arguments requires fixed arguments of its declared type.", id);
        }

        private static BehaviorResult ValidateShape (NodeKind kind, IReadOnlyList<NodeDefinition<TContext>> children, NodeId id)
        {
            if ((kind == NodeKind.Action || kind == NodeKind.Condition) && children.Count != 0)
            {
                return InvalidResult("A leaf task node cannot have children.", id);
            }
            if (kind == NodeKind.When && children.Count != 1)
            {
                return InvalidResult("A When node must have exactly one child.", id);
            }
            if ((kind == NodeKind.Sequence || kind == NodeKind.Selector) && children.Count == 0)
            {
                return InvalidResult("A composite node must have at least one child.", id);
            }
            return kind == NodeKind.ReactiveSelector ? ValidateReactiveSelector(children, id) : BehaviorResult.Success();
        }

        private static BehaviorResult ValidateReactiveSelector (IReadOnlyList<NodeDefinition<TContext>> children, NodeId id)
        {
            if (children.Count == 0)
            {
                return InvalidResult("A reactive selector must have at least one When child.", id);
            }

            bool hasFallback = false;
            int whenCount = 0;
            foreach (NodeDefinition<TContext> child in children)
            {
                if (child.Kind == NodeKind.When)
                {
                    if (hasFallback)
                    {
                        return InvalidResult("A reactive selector cannot place a When node after its fallback.", id);
                    }
                    whenCount++;
                }
                else
                {
                    if (hasFallback)
                    {
                        return InvalidResult("A reactive selector can have only one fallback child.", id);
                    }
                    hasFallback = true;
                }
            }
            return whenCount == 0 ? InvalidResult("A reactive selector must have at least one When child.", id) : BehaviorResult.Success();
        }

        private static BehaviorResult<NodeDefinition<TContext>> Invalid (string message, NodeId id) => BehaviorResult<NodeDefinition<TContext>>.Failure(new BehaviorDiagnostic(BehaviorDiagnosticKind.InvalidDefinition, message, id));
        private static BehaviorResult InvalidResult (string message, NodeId id) => BehaviorResult.Failure(new BehaviorDiagnostic(BehaviorDiagnosticKind.InvalidDefinition, message, id));
    }
}
