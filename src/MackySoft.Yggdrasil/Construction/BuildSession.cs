using System;
using System.Runtime.ExceptionServices;
using MackySoft.Yggdrasil.Definitions.Nodes;
using MackySoft.Yggdrasil.Identifiers;

namespace MackySoft.Yggdrasil.Construction
{
    internal sealed class BuildSession<TContext>
    {
        private DraftNode<TContext>? root;
        private Exception? failure;

        internal BuildSession (BehaviorRevisionId revisionId)
        {
            RevisionId = revisionId;
        }

        internal BehaviorRevisionId RevisionId { get; }

        internal Exception RecordFailure (Exception exception)
        {
            failure ??= exception;
            return exception;
        }

        internal void SetRoot (DraftNode<TContext> node)
        {
            if (root != null)
            {
                throw RecordFailure(new InvalidOperationException("A behavior tree must contain exactly one root node."));
            }
            root = node;
        }

        internal NodeDefinition<TContext> FreezeRoot ()
        {
            // A callback may catch an operation failure, but cannot commit the partially built tree.
            if (failure != null)
            {
                ExceptionDispatchInfo.Capture(failure).Throw();
            }
            if (root == null)
            {
                throw new InvalidOperationException("A behavior tree must contain one root node.");
            }
            return Freeze(root);
        }

        private NodeDefinition<TContext> Freeze (DraftNode<TContext> draft)
        {
            NodeDefinition<TContext>[] children = new NodeDefinition<TContext>[draft.Children.Count];
            for (int i = 0; i < children.Length; i++)
            {
                children[i] = Freeze(draft.Children[i]);
            }
            return NodeDefinition<TContext>.Create(draft.Id, draft.Kind, draft.TaskContract, draft.Arguments, draft.TaskConfigurationRevisionId, children).GetValueOrThrow();
        }
    }
}
