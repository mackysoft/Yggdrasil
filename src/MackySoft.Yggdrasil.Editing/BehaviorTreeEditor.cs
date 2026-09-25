using System;
using System.Runtime.ExceptionServices;
using MackySoft.Yggdrasil.Construction;
using MackySoft.Yggdrasil.Definitions;
using MackySoft.Yggdrasil.Diagnostics;
using MackySoft.Yggdrasil.Identifiers;

namespace MackySoft.Yggdrasil.Editing
{
    /// <summary>Edits one completed definition through a short-lived transaction.</summary>
    public sealed class BehaviorTreeEditor<TContext>
    {
        private readonly BehaviorTreeDocument<TContext> document;
        private readonly BehaviorRevisionId revisionId;
        private bool active = true;
        private Exception? failure;

        internal BehaviorTreeEditor (BehaviorTreeDefinition<TContext> definition, BehaviorRevisionId revisionId)
        {
            document = BehaviorTreeDocument<TContext>.Open(definition, historyCapacity: 0);
            this.revisionId = revisionId;
        }

        /// <summary>Inserts a newly built node beneath a parent at the specified child index.</summary>
        public NodeId Insert (NodeId parentId, int index, Action<BehaviorTreeBuilder<TContext>> define)
        {
            RequireActive();
            return Execute(() => document.InsertDefinition(parentId, index, BehaviorTree.BuildNode(revisionId, define)));
        }

        /// <summary>Replaces a node with a newly built node and returns the replacement identity.</summary>
        public NodeId Replace (NodeId nodeId, Action<BehaviorTreeBuilder<TContext>> define)
        {
            RequireActive();
            return Execute(() => document.ReplaceDefinition(nodeId, BehaviorTree.BuildNode(revisionId, define)));
        }

        /// <summary>Moves an existing non-root node to a parent and index evaluated after removal.</summary>
        public void Move (NodeId nodeId, NodeId parentId, int index)
        {
            RequireActive();
            if (document.RootId == nodeId)
            {
                Fail("The root node cannot be moved.");
            }
            Execute(() => Require(document.Connect(parentId, nodeId, index)));
        }

        /// <summary>Removes an existing non-root node and its subtree.</summary>
        public void Remove (NodeId nodeId)
        {
            RequireActive();
            if (document.RootId == nodeId)
            {
                Fail("The root node cannot be removed.");
            }
            Execute(() => document.Remove(nodeId));
        }

        /// <summary>Changes fixed task arguments while preserving the node identity and static argument type.</summary>
        public void SetArguments<TArgs> (NodeId nodeId, TArgs arguments)
        {
            RequireActive();
            Execute(() => Require(document.SetArguments(nodeId, arguments)));
        }

        private void RecordFailure (Exception exception)
        {
            failure ??= exception;
        }

        internal void Invalidate () => active = false;

        internal BehaviorTreeDefinition<TContext> Complete ()
        {
            if (failure != null)
            {
                ExceptionDispatchInfo.Capture(failure).Throw();
            }
            return document.CreateDefinition().GetValueOrThrow();
        }

        private T Execute<T> (Func<T> operation)
        {
            try
            {
                return operation();
            }
            catch (Exception exception)
            {
                RecordFailure(exception);
                throw;
            }
        }

        private void Execute (Action operation)
        {
            try
            {
                operation();
            }
            catch (Exception exception)
            {
                RecordFailure(exception);
                throw;
            }
        }

        private void Require (BehaviorResult result)
        {
            if (!result.IsSuccess)
            {
                Fail(result.Diagnostics[0].Message);
            }
        }

        private void RequireActive ()
        {
            if (!active)
            {
                Fail("This behavior tree editor is no longer active.");
            }
        }

        private void Fail (string message)
        {
            InvalidOperationException exception = new InvalidOperationException(message);
            RecordFailure(exception);
            throw exception;
        }
    }
}
