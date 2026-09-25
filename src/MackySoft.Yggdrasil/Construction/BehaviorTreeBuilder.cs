using System;
using MackySoft.Yggdrasil.Definitions.Nodes;
using MackySoft.Yggdrasil.Definitions.Values;
using MackySoft.Yggdrasil.Diagnostics;
using MackySoft.Yggdrasil.Identifiers;
using MackySoft.Yggdrasil.Tasks;

namespace MackySoft.Yggdrasil.Construction
{
    /// <summary>Defines a root node or the children of a composite or conditional node.</summary>
    public sealed class BehaviorTreeBuilder<TContext>
    {
        private readonly BuildSession<TContext> session;
        private readonly DraftNode<TContext>? parent;
        private bool active = true;

        internal BehaviorTreeBuilder (BuildSession<TContext> session, DraftNode<TContext>? parent)
        {
            this.session = session;
            this.parent = parent;
        }

        public NodeId Sequence (Action<BehaviorTreeBuilder<TContext>> define) => Composite(NodeKind.Sequence, define);
        public NodeId Selector (Action<BehaviorTreeBuilder<TContext>> define) => Composite(NodeKind.Selector, define);
        public NodeId ReactiveSelector (Action<BehaviorTreeBuilder<TContext>> define) => Composite(NodeKind.ReactiveSelector, define);

        public NodeId Action<TTask> () where TTask : class, IBehaviorAction<TContext> => Task(NodeKind.Action, Describe(BehaviorTaskSource.FromType(typeof(TTask)), BehaviorTaskKind.Action, null), null);
        public NodeId Action<TTask, TArgs> (TArgs args) where TTask : class, IBehaviorAction<TContext, TArgs> => Task(NodeKind.Action, Describe(BehaviorTaskSource.FromType(typeof(TTask)), BehaviorTaskKind.Action, typeof(TArgs)), BehaviorFixedArguments.Create(args));
        public NodeId Action (BehaviorAction<TContext> action) => Task(NodeKind.Action, Describe(BehaviorTaskSource.FromDelegate(RequireDelegate(action, nameof(action))), BehaviorTaskKind.Action, null), null);
        public NodeId Action<TArgs> (TArgs args, BehaviorAction<TContext, TArgs> action) => Task(NodeKind.Action, Describe(BehaviorTaskSource.FromDelegate(RequireDelegate(action, nameof(action))), BehaviorTaskKind.Action, typeof(TArgs)), BehaviorFixedArguments.Create(args));
        public NodeId Action (Type taskType) => Task(NodeKind.Action, Describe(RequireTaskType(taskType), BehaviorTaskKind.Action, null), null);
        public NodeId Action (Type taskType, Type declaredArgumentsType, object? value) => Task(NodeKind.Action, Describe(RequireTaskType(taskType), BehaviorTaskKind.Action, declaredArgumentsType), Value(declaredArgumentsType, value));

        public NodeId Condition<TTask> () where TTask : class, IBehaviorCondition<TContext> => Task(NodeKind.Condition, Describe(BehaviorTaskSource.FromType(typeof(TTask)), BehaviorTaskKind.Condition, null), null);
        public NodeId Condition<TTask, TArgs> (TArgs args) where TTask : class, IBehaviorCondition<TContext, TArgs> => Task(NodeKind.Condition, Describe(BehaviorTaskSource.FromType(typeof(TTask)), BehaviorTaskKind.Condition, typeof(TArgs)), BehaviorFixedArguments.Create(args));
        public NodeId Condition (BehaviorCondition<TContext> condition) => Task(NodeKind.Condition, Describe(BehaviorTaskSource.FromDelegate(RequireDelegate(condition, nameof(condition))), BehaviorTaskKind.Condition, null), null);
        public NodeId Condition<TArgs> (TArgs args, BehaviorCondition<TContext, TArgs> condition) => Task(NodeKind.Condition, Describe(BehaviorTaskSource.FromDelegate(RequireDelegate(condition, nameof(condition))), BehaviorTaskKind.Condition, typeof(TArgs)), BehaviorFixedArguments.Create(args));
        public NodeId Condition (Type taskType) => Task(NodeKind.Condition, Describe(RequireTaskType(taskType), BehaviorTaskKind.Condition, null), null);
        public NodeId Condition (Type taskType, Type declaredArgumentsType, object? value) => Task(NodeKind.Condition, Describe(RequireTaskType(taskType), BehaviorTaskKind.Condition, declaredArgumentsType), Value(declaredArgumentsType, value));

        public NodeId When<TTask> (Action<BehaviorTreeBuilder<TContext>> define) where TTask : class, IBehaviorCondition<TContext> => WhenCore(Describe(BehaviorTaskSource.FromType(typeof(TTask)), BehaviorTaskKind.Condition, null), null, define);
        public NodeId When<TTask, TArgs> (TArgs args, Action<BehaviorTreeBuilder<TContext>> define) where TTask : class, IBehaviorCondition<TContext, TArgs> => WhenCore(Describe(BehaviorTaskSource.FromType(typeof(TTask)), BehaviorTaskKind.Condition, typeof(TArgs)), BehaviorFixedArguments.Create(args), define);
        public NodeId When (BehaviorCondition<TContext> condition, Action<BehaviorTreeBuilder<TContext>> define) => WhenCore(Describe(BehaviorTaskSource.FromDelegate(RequireDelegate(condition, nameof(condition))), BehaviorTaskKind.Condition, null), null, define);
        public NodeId When<TArgs> (TArgs args, BehaviorCondition<TContext, TArgs> condition, Action<BehaviorTreeBuilder<TContext>> define) => WhenCore(Describe(BehaviorTaskSource.FromDelegate(RequireDelegate(condition, nameof(condition))), BehaviorTaskKind.Condition, typeof(TArgs)), BehaviorFixedArguments.Create(args), define);
        public NodeId When (Type taskType, Action<BehaviorTreeBuilder<TContext>> define) => WhenCore(Describe(RequireTaskType(taskType), BehaviorTaskKind.Condition, null), null, define);
        public NodeId When (Type taskType, Type declaredArgumentsType, object? value, Action<BehaviorTreeBuilder<TContext>> define) => WhenCore(Describe(RequireTaskType(taskType), BehaviorTaskKind.Condition, declaredArgumentsType), Value(declaredArgumentsType, value), define);

        private NodeId Composite (NodeKind kind, Action<BehaviorTreeBuilder<TContext>> define)
        {
            RequireCallback(define, nameof(define));
            DraftNode<TContext> node = Add(kind, null, null);
            InvokeChildBuilder(node, define);
            return node.Id;
        }

        private NodeId Task (NodeKind kind, BehaviorTaskContract<TContext> contract, BehaviorFixedArguments? arguments) => Add(kind, contract, arguments).Id;

        private NodeId WhenCore (BehaviorTaskContract<TContext> contract, BehaviorFixedArguments? arguments, Action<BehaviorTreeBuilder<TContext>> define)
        {
            RequireCallback(define, nameof(define));
            DraftNode<TContext> node = Add(NodeKind.When, contract, arguments);
            InvokeChildBuilder(node, define);
            return node.Id;
        }

        private DraftNode<TContext> Add (NodeKind kind, BehaviorTaskContract<TContext>? contract, BehaviorFixedArguments? arguments)
        {
            EnsureActive();
            DraftNode<TContext> node = new DraftNode<TContext>(new NodeId(Guid.NewGuid()), kind, contract, arguments, NodeDefinition<TContext>.IsTask(kind) ? session.RevisionId : (BehaviorRevisionId?)null);
            if (parent == null)
            {
                session.SetRoot(node);
            }
            else
            {
                parent.Children.Add(node);
            }
            return node;
        }

        private void InvokeChildBuilder (DraftNode<TContext> node, Action<BehaviorTreeBuilder<TContext>> define)
        {
            BehaviorTreeBuilder<TContext> child = new BehaviorTreeBuilder<TContext>(session, node);
            try
            {
                define(child);
            }
            catch (Exception exception)
            {
                session.RecordFailure(exception);
                throw;
            }
            finally
            {
                child.Invalidate();
            }
        }

        private BehaviorTaskSource RequireTaskType (Type taskType)
        {
            EnsureActive();
            if (taskType == null)
            {
                throw session.RecordFailure(new ArgumentNullException(nameof(taskType)));
            }
            return BehaviorTaskSource.FromType(taskType);
        }

        private BehaviorTaskContract<TContext> Describe (BehaviorTaskSource source, BehaviorTaskKind kind, Type? argumentsType)
        {
            BehaviorResult<BehaviorTaskContract<TContext>> result = BehaviorTaskContracts<TContext>.Describe(source, kind, argumentsType);
            if (!result.IsSuccess)
            {
                throw session.RecordFailure(new ArgumentException(result.Diagnostics[0].Message));
            }
            return result.Value!;
        }

        private BehaviorFixedArguments Value (Type declaredArgumentsType, object? value)
        {
            if (declaredArgumentsType == null)
            {
                throw session.RecordFailure(new ArgumentNullException(nameof(declaredArgumentsType)));
            }
            BehaviorResult<BehaviorFixedArguments> result = BehaviorFixedArguments.Create(declaredArgumentsType, value);
            if (!result.IsSuccess)
            {
                throw session.RecordFailure(new ArgumentException(result.Diagnostics[0].Message, nameof(value)));
            }
            return result.Value!;
        }

        private void RequireCallback (Action<BehaviorTreeBuilder<TContext>>? callback, string parameterName)
        {
            EnsureActive();
            if (callback == null)
            {
                throw session.RecordFailure(new ArgumentNullException(parameterName));
            }
        }

        private TDelegate RequireDelegate<TDelegate> (TDelegate value, string parameterName) where TDelegate : Delegate
        {
            EnsureActive();
            if (value == null)
            {
                throw session.RecordFailure(new ArgumentNullException(parameterName));
            }
            return value;
        }

        private void EnsureActive ()
        {
            if (!active)
            {
                throw session.RecordFailure(new InvalidOperationException("This behavior tree builder is no longer active."));
            }
        }

        internal void Invalidate () => active = false;
    }

}
