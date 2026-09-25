using System;
using System.Collections.Generic;
using MackySoft.Yggdrasil.Definitions.Nodes;
using MackySoft.Yggdrasil.Diagnostics;
using MackySoft.Yggdrasil.Identifiers;

namespace MackySoft.Yggdrasil.Definitions
{
    /// <summary>Represents one immutable revision in a behavior tree definition lineage.</summary>
    public sealed class BehaviorTreeDefinition<TContext>
    {
        private readonly Dictionary<NodeId, NodeDefinition<TContext>> nodes;

        private BehaviorTreeDefinition (BehaviorTreeId treeId, BehaviorRevisionId revisionId, BehaviorRevisionId? parentRevisionId, NodeDefinition<TContext> root, Dictionary<NodeId, NodeDefinition<TContext>> nodes)
        {
            TreeId = treeId;
            RevisionId = revisionId;
            ParentRevisionId = parentRevisionId;
            Root = root;
            this.nodes = nodes;
        }

        public BehaviorTreeId TreeId { get; }
        public BehaviorRevisionId RevisionId { get; }
        public BehaviorRevisionId? ParentRevisionId { get; }
        public NodeDefinition<TContext> Root { get; }

        internal IReadOnlyDictionary<NodeId, NodeDefinition<TContext>> NodeIndex => nodes;

        /// <summary>Creates an initial or externally reconstructed definition.</summary>
        /// <returns>The definition, or diagnostics for invalid identities, a missing root, duplicate nodes, or inconsistent task revision stamps.</returns>
        public static BehaviorResult<BehaviorTreeDefinition<TContext>> Create (BehaviorTreeId treeId, BehaviorRevisionId revisionId, BehaviorRevisionId? parentRevisionId, NodeDefinition<TContext> root)
        {
            if (!treeId.IsValid || !revisionId.IsValid || root == null)
            {
                return Invalid("A tree identity, revision identity, and root node are required.");
            }
            if (parentRevisionId.HasValue && (!parentRevisionId.Value.IsValid || parentRevisionId.Value == revisionId))
            {
                return Invalid("A parent revision must be valid and different from the current revision.");
            }
            BehaviorResult<Dictionary<NodeId, NodeDefinition<TContext>>> index = Index(root);
            if (!index.IsSuccess)
            {
                return BehaviorResult<BehaviorTreeDefinition<TContext>>.Failure(index.Diagnostics);
            }
            if (!parentRevisionId.HasValue && !InitialTaskStampsMatch(index.Value!, revisionId))
            {
                return Invalid("Every task in an initial definition must be stamped with its definition revision.");
            }
            return BehaviorResult<BehaviorTreeDefinition<TContext>>.Success(new BehaviorTreeDefinition<TContext>(treeId, revisionId, parentRevisionId, root, index.Value!));
        }

        public NodeDefinition<TContext> GetNode (NodeId nodeId)
        {
            if (!TryGetNode(nodeId, out NodeDefinition<TContext>? node))
            {
                throw new ArgumentException("The node identifier does not belong to this definition.", nameof(nodeId));
            }
            return node!;
        }

        public bool TryGetNode (NodeId nodeId, out NodeDefinition<TContext>? node) => nodes.TryGetValue(nodeId, out node);

        /// <summary>Creates a new revision that descends from this definition.</summary>
        /// <returns>The new definition, or diagnostics when its identities, nodes, or task revision continuity are invalid.</returns>
        public BehaviorResult<BehaviorTreeDefinition<TContext>> CreateRevision (BehaviorRevisionId revisionId, NodeDefinition<TContext> root)
        {
            if (!revisionId.IsValid || revisionId == RevisionId || root == null)
            {
                return Invalid("A new revision identity and root node are required.");
            }
            BehaviorResult<Dictionary<NodeId, NodeDefinition<TContext>>> candidate = Index(root);
            if (!candidate.IsSuccess)
            {
                return BehaviorResult<BehaviorTreeDefinition<TContext>>.Failure(candidate.Diagnostics);
            }
            BehaviorResult continuity = ValidateRevision(candidate.Value!, revisionId);
            return continuity.IsSuccess
                ? BehaviorResult<BehaviorTreeDefinition<TContext>>.Success(new BehaviorTreeDefinition<TContext>(TreeId, revisionId, RevisionId, root, candidate.Value!))
                : BehaviorResult<BehaviorTreeDefinition<TContext>>.Failure(continuity.Diagnostics);
        }

        private BehaviorResult ValidateRevision (Dictionary<NodeId, NodeDefinition<TContext>> candidate, BehaviorRevisionId revisionId)
        {
            foreach (KeyValuePair<NodeId, NodeDefinition<TContext>> item in candidate)
            {
                if (!nodes.TryGetValue(item.Key, out NodeDefinition<TContext>? previous))
                {
                    if (IsTask(item.Value) && item.Value.TaskConfigurationRevisionId != revisionId)
                    {
                        return InvalidResult("A new task node must be stamped with the new definition revision.");
                    }
                    continue;
                }
                if (!HasStableStaticContract(previous, item.Value))
                {
                    return InvalidResult("An inherited node must preserve its kind, source form, and argument type.");
                }
                if (IsTask(item.Value))
                {
                    if (item.Value.TaskConfigurationRevisionId == previous.TaskConfigurationRevisionId && !ReferenceEquals(item.Value.Arguments, previous.Arguments))
                    {
                        return InvalidResult("An unchanged task revision must retain the same argument wrapper.");
                    }
                    if (item.Value.TaskConfigurationRevisionId != previous.TaskConfigurationRevisionId && item.Value.TaskConfigurationRevisionId != revisionId)
                    {
                        return InvalidResult("A changed task must be stamped with the new definition revision.");
                    }
                }
            }
            return BehaviorResult.Success();
        }

        private static bool HasStableStaticContract (NodeDefinition<TContext> previous, NodeDefinition<TContext> candidate)
        {
            if (previous.Kind != candidate.Kind || (previous.TaskSource == null) != (candidate.TaskSource == null) || (previous.Arguments == null) != (candidate.Arguments == null))
            {
                return false;
            }
            if (previous.Arguments != null && previous.Arguments.ValueType != candidate.Arguments!.ValueType)
            {
                return false;
            }
            if (previous.TaskSource == null)
            {
                return true;
            }
            return previous.TaskSource.TaskType == candidate.TaskSource!.TaskType
                && Equals(previous.TaskSource.TaskDelegate, candidate.TaskSource.TaskDelegate);
        }

        private static BehaviorResult<Dictionary<NodeId, NodeDefinition<TContext>>> Index (NodeDefinition<TContext> root)
        {
            Dictionary<NodeId, NodeDefinition<TContext>> result = new Dictionary<NodeId, NodeDefinition<TContext>>();
            return AddToIndex(root, result)
                ? BehaviorResult<Dictionary<NodeId, NodeDefinition<TContext>>>.Success(result)
                : BehaviorResult<Dictionary<NodeId, NodeDefinition<TContext>>>.Failure(new BehaviorDiagnostic(BehaviorDiagnosticKind.DuplicateIdentifier, "A node identifier occurs more than once in the definition."));
        }

        private static bool AddToIndex (NodeDefinition<TContext> node, IDictionary<NodeId, NodeDefinition<TContext>> result)
        {
            if (result.ContainsKey(node.Id))
            {
                return false;
            }
            result.Add(node.Id, node);
            foreach (NodeDefinition<TContext> child in node.Children)
            {
                if (!AddToIndex(child, result))
                {
                    return false;
                }
            }
            return true;
        }

        private static bool InitialTaskStampsMatch (IEnumerable<KeyValuePair<NodeId, NodeDefinition<TContext>>> index, BehaviorRevisionId revisionId)
        {
            foreach (KeyValuePair<NodeId, NodeDefinition<TContext>> item in index)
            {
                if (IsTask(item.Value) && item.Value.TaskConfigurationRevisionId != revisionId)
                {
                    return false;
                }
            }
            return true;
        }

        private static bool IsTask (NodeDefinition<TContext> node) => node.Kind == NodeKind.Action || node.Kind == NodeKind.Condition || node.Kind == NodeKind.When;
        private static BehaviorResult<BehaviorTreeDefinition<TContext>> Invalid (string message) => BehaviorResult<BehaviorTreeDefinition<TContext>>.Failure(new BehaviorDiagnostic(BehaviorDiagnosticKind.InvalidDefinition, message));
        private static BehaviorResult InvalidResult (string message) => BehaviorResult.Failure(new BehaviorDiagnostic(BehaviorDiagnosticKind.InvalidDefinition, message));
    }
}
