using System;
using MackySoft.Yggdrasil.Definitions;
using MackySoft.Yggdrasil.Definitions.Nodes;
using MackySoft.Yggdrasil.Identifiers;

namespace MackySoft.Yggdrasil.Construction
{
    /// <summary>Creates immutable behavior tree definitions from a concise tree declaration.</summary>
    public static class BehaviorTree
    {
        /// <summary>Defines a new tree and its initial revision.</summary>
        /// <exception cref="ArgumentNullException">The definition callback is null.</exception>
        /// <exception cref="InvalidOperationException">The callback does not define one valid root.</exception>
        /// <remarks>Callback exceptions propagate without conversion to diagnostics. A failed builder operation prevents completion even when the callback catches it.</remarks>
        public static BehaviorTreeDefinition<TContext> Define<TContext> (Action<BehaviorTreeBuilder<TContext>> define)
        {
            if (define == null)
            {
                throw new ArgumentNullException(nameof(define));
            }

            BehaviorTreeId treeId = new BehaviorTreeId(Guid.NewGuid());
            BehaviorRevisionId revisionId = new BehaviorRevisionId(Guid.NewGuid());
            NodeDefinition<TContext> root = BuildNode(revisionId, define);
            return BehaviorTreeDefinition<TContext>.Create(treeId, revisionId, null, root).GetValueOrThrow();
        }

        /// <summary>Builds one immutable node subtree for a known revision.</summary>
        /// <exception cref="ArgumentException">The revision identity is invalid.</exception>
        /// <exception cref="ArgumentNullException">The definition callback is null.</exception>
        /// <exception cref="InvalidOperationException">The callback does not define one valid root.</exception>
        /// <remarks>A failed child callback or builder operation prevents completion even when the callback catches it.</remarks>
        public static NodeDefinition<TContext> BuildNode<TContext> (BehaviorRevisionId revisionId, Action<BehaviorTreeBuilder<TContext>> define)
        {
            if (!revisionId.IsValid)
            {
                throw new ArgumentException("A revision identifier is required.", nameof(revisionId));
            }
            if (define == null)
            {
                throw new ArgumentNullException(nameof(define));
            }

            BuildSession<TContext> session = new BuildSession<TContext>(revisionId);
            BehaviorTreeBuilder<TContext> builder = new BehaviorTreeBuilder<TContext>(session, null);
            try
            {
                define(builder);
            }
            finally
            {
                builder.Invalidate();
            }
            return session.FreezeRoot();
        }
    }
}
