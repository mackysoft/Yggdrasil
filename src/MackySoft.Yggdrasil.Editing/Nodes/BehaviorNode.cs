using System;
using MackySoft.Yggdrasil.Definitions.Nodes;
using MackySoft.Yggdrasil.Definitions.Values;
using MackySoft.Yggdrasil.Identifiers;
using MackySoft.Yggdrasil.Tasks;

namespace MackySoft.Yggdrasil.Editing
{
    /// <summary>Represents one mutable node owned by a behavior tree editing document.</summary>
    public sealed class BehaviorNode<TContext>
    {
        internal BehaviorNode (BehaviorTreeDocument<TContext> document, NodeId id, NodeKind kind, BehaviorTaskContract<TContext>? taskContract, BehaviorFixedArguments? arguments, BehaviorNodePosition position)
        {
            Document = document;
            Id = id;
            Kind = kind;
            TaskContract = taskContract;
            MutableArguments = arguments;
            MutablePosition = position;
            IsInDocument = true;
        }

        internal BehaviorTreeDocument<TContext> Document { get; }
        internal BehaviorNode<TContext>? PreviousSibling { get; set; }
        internal BehaviorNode<TContext>? NextSibling { get; set; }
        internal BehaviorNode<TContext>? FirstChild { get; set; }
        internal BehaviorNode<TContext>? LastChild { get; set; }
        internal BehaviorFixedArguments? MutableArguments { get; set; }
        internal BehaviorNodePosition MutablePosition { get; set; }

        /// <summary>Gets the node identity.</summary>
        public NodeId Id { get; }

        /// <summary>Gets the node kind.</summary>
        public NodeKind Kind { get; }

        /// <summary>Gets the selected task contract, or <see langword="null"/> for composite nodes.</summary>
        public BehaviorTaskContract<TContext>? TaskContract { get; }

        /// <summary>Gets the task source, or <see langword="null"/> for composite nodes.</summary>
        public BehaviorTaskSource? TaskSource => TaskContract?.Source;

        /// <summary>Gets the fixed arguments, or <see langword="null"/> when arguments are not supplied.</summary>
        public BehaviorFixedArguments? Arguments => MutableArguments;

        /// <summary>Gets the current document position.</summary>
        public BehaviorNodePosition Position => MutablePosition;

        /// <summary>Gets the parent node, or <see langword="null"/> when this node has no parent connection.</summary>
        public BehaviorNode<TContext>? Parent { get; internal set; }

        /// <summary>Gets the number of direct child nodes.</summary>
        public int ChildCount { get; internal set; }

        /// <summary>Gets whether this node currently belongs to its document.</summary>
        public bool IsInDocument { get; internal set; }

        /// <summary>Gets a child node at its explicit sibling index.</summary>
        public BehaviorNode<TContext> GetChild (int index)
        {
            if (index < 0 || index >= ChildCount)
            {
                throw new ArgumentOutOfRangeException(nameof(index));
            }

            BehaviorNode<TContext>? current = FirstChild;
            for (int i = 0; i < index; i++)
            {
                current = current!.NextSibling;
            }
            return current!;
        }
    }
}
