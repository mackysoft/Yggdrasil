using System;
using System.Collections.Generic;
using MackySoft.Yggdrasil.Compilation.Binding;
using MackySoft.Yggdrasil.Definitions;
using MackySoft.Yggdrasil.Definitions.Nodes;
using MackySoft.Yggdrasil.Diagnostics;
using MackySoft.Yggdrasil.Identifiers;
using MackySoft.Yggdrasil.Tasks;

namespace MackySoft.Yggdrasil.Compilation
{
    /// <summary>Holds the immutable execution structure shared by all runners of one definition revision.</summary>
    public sealed class CompiledTree<TContext>
    {
        private readonly Dictionary<NodeId, BehaviorNodeLocation> locations = new Dictionary<NodeId, BehaviorNodeLocation>();
        private readonly Dictionary<NodeId, BoundTask<TContext>> tasks = new Dictionary<NodeId, BoundTask<TContext>>();

        internal CompiledTree (BehaviorTreeDefinition<TContext> definition, IBehaviorTaskResolver taskResolver)
        {
            Definition = definition ?? throw new ArgumentNullException(nameof(definition));
            List<NodeDefinition<TContext>> taskNodes = new List<NodeDefinition<TContext>>();
            Index(definition.Root, "root", 1, false, taskNodes);
            Dictionary<Type, object> resolvedTasks = new Dictionary<Type, object>();
            foreach (NodeDefinition<TContext> node in taskNodes)
            {
                object source = node.TaskSource!.TaskDelegate
                    ?? ResolveTask(node.TaskSource.TaskType!, taskResolver, resolvedTasks);
                tasks.Add(node.Id, BoundTaskFactory<TContext>.Create(node, source));
            }
        }

        /// <summary>Gets the immutable definition used by this compiled tree.</summary>
        public BehaviorTreeDefinition<TContext> Definition { get; }
        public BehaviorTreeId TreeId => Definition.TreeId;
        public BehaviorRevisionId RevisionId => Definition.RevisionId;
        internal NodeDefinition<TContext> Root => Definition.Root;
        internal IReadOnlyDictionary<NodeId, NodeDefinition<TContext>> Nodes => Definition.NodeIndex;
        internal IReadOnlyDictionary<NodeId, BehaviorNodeLocation> Locations => locations;
        internal IReadOnlyDictionary<NodeId, BoundTask<TContext>> Tasks => tasks;
        internal int MaximumDepth { get; private set; }
        internal int MaximumTraceCount { get; private set; }

        private static object ResolveTask (Type taskType, IBehaviorTaskResolver resolver, IDictionary<Type, object> resolvedTasks)
        {
            if (resolvedTasks.TryGetValue(taskType, out object existing))
            {
                return existing;
            }
            object task = resolver.ResolveTask(taskType)
                ?? throw new InvalidOperationException("A task resolver returned null.");
            if (!taskType.IsInstanceOfType(task))
            {
                throw new InvalidOperationException("The resolved task does not implement the requested type: " + taskType.FullName);
            }
            resolvedTasks.Add(taskType, task);
            return task;
        }

        private void Index (NodeDefinition<TContext> node, string path, int depth, bool reactiveChild, ICollection<NodeDefinition<TContext>> taskNodes)
        {
            locations.Add(node.Id, new BehaviorNodeLocation(TreeId, RevisionId, node.Id, path));
            MaximumDepth = Math.Max(MaximumDepth, depth);
            // A reactive When records both its eligibility check and its child result.
            MaximumTraceCount += reactiveChild && node.Kind == NodeKind.When ? 2 : 1;
            if (node.TaskSource != null)
            {
                taskNodes.Add(node);
            }
            for (int i = 0; i < node.Children.Count; i++)
            {
                Index(node.Children[i], path + "/" + i, depth + 1, node.Kind == NodeKind.ReactiveSelector, taskNodes);
            }
        }
    }
}
