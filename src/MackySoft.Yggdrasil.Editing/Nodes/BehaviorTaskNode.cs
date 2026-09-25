using System;
using MackySoft.Yggdrasil.Identifiers;
using MackySoft.Yggdrasil.Tasks;

namespace MackySoft.Yggdrasil.Editing
{
    /// <summary>Provides type-safe fixed-argument operations for one task node owned by a document.</summary>
    public sealed class BehaviorTaskNode<TContext, TArgs>
    {
        private readonly BehaviorTreeDocument<TContext> document;
        private readonly BehaviorNode<TContext> node;

        internal BehaviorTaskNode (BehaviorTreeDocument<TContext> document, BehaviorNode<TContext> node)
        {
            this.document = document;
            this.node = node;
        }

        /// <summary>Gets the mutable document node shared with untyped editing operations.</summary>
        public BehaviorNode<TContext> Node => node;

        /// <summary>Gets the node identity.</summary>
        public NodeId Id => node.Id;

        /// <summary>Gets the selected task contract whose declared argument type is <typeparamref name="TArgs"/>.</summary>
        public BehaviorTaskContract<TContext> TaskContract => node.TaskContract!;

        /// <summary>Gets whether a fixed argument value has been supplied.</summary>
        public bool HasArguments => node.Arguments != null;

        /// <summary>Gets the supplied fixed argument value.</summary>
        /// <exception cref="InvalidOperationException">The node has been removed, belongs to another document, or has no supplied value.</exception>
        public TArgs GetArguments ()
        {
            document.RequireTaskNode(node, typeof(TArgs));
            if (node.Arguments == null)
            {
                throw new InvalidOperationException("The task node has no supplied fixed arguments.");
            }
            return node.Arguments.GetValue<TArgs>();
        }

        /// <summary>Replaces the fixed argument value without runtime value-type selection.</summary>
        /// <exception cref="InvalidOperationException">The node has been removed, belongs to another document, or the document cannot be modified.</exception>
        public void SetArguments (TArgs value)
        {
            document.SetArguments(node, value);
        }

        /// <summary>Clears the supplied fixed argument value while retaining its declared type.</summary>
        /// <exception cref="InvalidOperationException">The node has been removed, belongs to another document, or the document cannot be modified.</exception>
        public void ClearArguments ()
        {
            document.ClearArguments(node, typeof(TArgs));
        }
    }
}
