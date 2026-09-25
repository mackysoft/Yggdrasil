using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using MackySoft.Yggdrasil.Definitions;
using MackySoft.Yggdrasil.Definitions.Nodes;
using MackySoft.Yggdrasil.Definitions.Values;
using MackySoft.Yggdrasil.Diagnostics;
using MackySoft.Yggdrasil.Identifiers;
using MackySoft.Yggdrasil.Tasks;

namespace MackySoft.Yggdrasil.Editing
{
    /// <summary>Owns one mutable, UI-independent behavior tree editing session.</summary>
    public sealed class BehaviorTreeDocument<TContext>
    {
        private readonly Dictionary<NodeId, BehaviorNode<TContext>> nodesById = new Dictionary<NodeId, BehaviorNode<TContext>>();
        private readonly List<BehaviorNode<TContext>> nodeList = new List<BehaviorNode<TContext>>();
        private readonly ReadOnlyCollection<BehaviorNode<TContext>> nodes;
        private readonly HistoryEntry[] history;
        private int historyStart;
        private int historyCount;
        private int redoCount;
        private bool notifying;
        private BehaviorNode<TContext>? movingNode;
        private BehaviorNodePosition moveStartPosition;
        private BehaviorNode<TContext>? moveStartParent;
        private int moveStartIndex;
        private int moveGeneration;
        private BehaviorTreeDefinition<TContext>? lastDefinition;

        private BehaviorTreeDocument (BehaviorTreeId treeId, int historyCapacity)
        {
            TreeId = treeId;
            HistoryCapacity = historyCapacity;
            history = new HistoryEntry[historyCapacity];
            nodes = new ReadOnlyCollection<BehaviorNode<TContext>>(nodeList);
        }

        /// <summary>Raised after a document change has reached its final state.</summary>
        public event Action<BehaviorDocumentChange<TContext>>? Changed;

        /// <summary>Gets the identity shared by snapshots and definitions created from this document.</summary>
        public BehaviorTreeId TreeId { get; }

        /// <summary>Gets the selected execution root, if one is selected.</summary>
        public NodeId? RootId { get; private set; }

        /// <summary>Gets the stable view of nodes currently attached to this document.</summary>
        public IReadOnlyList<BehaviorNode<TContext>> Nodes => nodes;

        /// <summary>Gets whether a node move is active.</summary>
        public bool HasActiveMove => movingNode != null;

        /// <summary>Gets whether an operation can be undone.</summary>
        public bool CanUndo => historyCount > 0;

        /// <summary>Gets whether an operation can be redone.</summary>
        public bool CanRedo => redoCount > 0;

        /// <summary>Gets the configured operation history capacity.</summary>
        public int HistoryCapacity { get; }

        /// <summary>Gets the number assigned to the most recent document change.</summary>
        public long ChangeNumber { get; private set; }

        /// <summary>Creates an empty document with a new tree identity.</summary>
        public static BehaviorTreeDocument<TContext> Create (int historyCapacity = 128)
        {
            ValidateHistoryCapacity(historyCapacity);
            return new BehaviorTreeDocument<TContext>(new BehaviorTreeId(Guid.NewGuid()), historyCapacity);
        }

        /// <summary>Opens a new document from a completed definition.</summary>
        public static BehaviorTreeDocument<TContext> Open (BehaviorTreeDefinition<TContext> definition, int historyCapacity = 128)
        {
            if (definition == null)
            {
                throw new ArgumentNullException(nameof(definition));
            }
            ValidateHistoryCapacity(historyCapacity);

            BehaviorTreeDocument<TContext> result = new BehaviorTreeDocument<TContext>(definition.TreeId, historyCapacity)
            {
                lastDefinition = definition,
            };
            result.CopyDefinition(definition.Root, null);
            result.RootId = definition.Root.Id;
            return result;
        }

        /// <summary>Opens a new document from an in-memory document snapshot.</summary>
        public static BehaviorTreeDocument<TContext> Open (BehaviorTreeDocumentSnapshot<TContext> snapshot, int historyCapacity = 128)
        {
            if (snapshot == null)
            {
                throw new ArgumentNullException(nameof(snapshot));
            }
            ValidateHistoryCapacity(historyCapacity);
            return OpenValidated(snapshot.TreeId, snapshot.RootId, snapshot.Nodes, snapshot.ChangeNumber, historyCapacity, snapshot.LastSuccessfulDefinition);
        }

        /// <summary>Gets a node owned by this document.</summary>
        public BehaviorNode<TContext> GetNode (NodeId nodeId)
        {
            if (!TryGetNode(nodeId, out BehaviorNode<TContext>? node))
            {
                throw new ArgumentException("The node identifier does not belong to this document.", nameof(nodeId));
            }
            return node!;
        }

        /// <summary>Attempts to get a node owned by this document.</summary>
        public bool TryGetNode (NodeId nodeId, out BehaviorNode<TContext>? node) => nodesById.TryGetValue(nodeId, out node);

        /// <summary>Gets a type-safe argument view over one task node.</summary>
        /// <exception cref="ArgumentException">The node is not owned by this document or does not declare <typeparamref name="TArgs"/> arguments.</exception>
        public BehaviorTaskNode<TContext, TArgs> GetTaskNode<TArgs> (NodeId nodeId)
        {
            BehaviorNode<TContext> node = GetNode(nodeId);
            if (node.TaskContract?.ArgumentsType != typeof(TArgs))
            {
                throw new ArgumentException("The node does not declare the requested fixed argument type.", nameof(nodeId));
            }
            return new BehaviorTaskNode<TContext, TArgs>(this, node);
        }

        /// <summary>Adds an unattached composite node.</summary>
        public BehaviorNode<TContext> AddComposite (NodeKind kind, BehaviorNodePosition position)
        {
            EnsureMutationAllowed();
            if (kind != NodeKind.Sequence && kind != NodeKind.Selector && kind != NodeKind.ReactiveSelector)
            {
                throw new ArgumentException("The node kind must be a composite kind.", nameof(kind));
            }

            BehaviorNode<TContext> node = new BehaviorNode<TContext>(this, new NodeId(Guid.NewGuid()), kind, null, null, position);
            AddNode(node);
            Record(new HistoryEntry(HistoryKind.Add, node));
            Notify(new BehaviorDocumentChange<TContext>(BehaviorDocumentChangeKind.Add, node, null, null, false, false, false, true, NextChangeNumber()));
            return node;
        }

        /// <summary>Adds an unattached task node with no supplied argument value.</summary>
        public BehaviorNode<TContext> AddTask (NodeKind kind, BehaviorTaskContract<TContext> selectedContract, BehaviorNodePosition position)
        {
            EnsureMutationAllowed();
            ValidateTaskKind(kind, selectedContract);
            return AddTaskNode(kind, selectedContract, null, position);
        }

        /// <summary>Adds an unattached task node with a validated fixed argument value.</summary>
        /// <returns>The added node, or diagnostics without changing the document when <paramref name="arguments"/> is incompatible with the selected declared argument type.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="selectedContract"/> is <see langword="null"/>.</exception>
        /// <exception cref="ArgumentException"><paramref name="kind"/> does not match <paramref name="selectedContract"/>.</exception>
        /// <exception cref="InvalidOperationException">The document cannot accept a mutation, or <paramref name="selectedContract"/> declares no arguments.</exception>
        public BehaviorResult<BehaviorNode<TContext>> AddTask (NodeKind kind, BehaviorTaskContract<TContext> selectedContract, object? arguments, BehaviorNodePosition position)
        {
            EnsureMutationAllowed();
            ValidateTaskKind(kind, selectedContract);
            if (selectedContract.ArgumentsType == null)
            {
                throw new InvalidOperationException("The selected task contract does not declare arguments.");
            }

            BehaviorResult<BehaviorFixedArguments> fixedArguments = BehaviorFixedArguments.Create(selectedContract.ArgumentsType, arguments);
            return fixedArguments.IsSuccess
                ? BehaviorResult<BehaviorNode<TContext>>.Success(AddTaskNode(kind, selectedContract, fixedArguments.Value!, position))
                : BehaviorResult<BehaviorNode<TContext>>.Failure(fixedArguments.Diagnostics);
        }

        /// <summary>Changes the selected execution root.</summary>
        /// <returns>A successful result after selecting <paramref name="nodeId"/>, or diagnostics without changing the document when it does not identify an unattached node in this document.</returns>
        /// <exception cref="InvalidOperationException">The document cannot accept a mutation.</exception>
        public BehaviorResult SetRoot (NodeId? nodeId)
        {
            EnsureMutationAllowed();
            BehaviorNode<TContext>? node = null;
            if (nodeId.HasValue && (!nodesById.TryGetValue(nodeId.Value, out node) || node.Parent != null))
            {
                return Failure("The execution root must be a document node without a parent connection.");
            }
            if (RootId == nodeId)
            {
                return BehaviorResult.Success();
            }

            NodeId? previous = RootId;
            RootId = nodeId;
            Record(new HistoryEntry(previous, nodeId));
            Notify(new BehaviorDocumentChange<TContext>(BehaviorDocumentChangeKind.Root, node, null, null, false, false, false, true, NextChangeNumber()));
            return BehaviorResult.Success();
        }

        /// <summary>Connects a node beneath a parent at an explicit sibling index.</summary>
        /// <returns>A successful result after connecting the node, or diagnostics without changing the document when either node is unknown or the requested parent, cycle, or index is invalid.</returns>
        /// <exception cref="InvalidOperationException">The document cannot accept a mutation.</exception>
        public BehaviorResult Connect (NodeId parentId, NodeId childId, int childIndex)
        {
            EnsureMutationAllowed();
            if (!nodesById.TryGetValue(parentId, out BehaviorNode<TContext>? parent) || !nodesById.TryGetValue(childId, out BehaviorNode<TContext>? child))
            {
                return Failure("The connection requires nodes from this document.");
            }
            return RelocateAndRecord(child!, parent!, childIndex, BehaviorDocumentChangeKind.Connection);
        }

        /// <summary>Disconnects a node while retaining it in the document.</summary>
        public void Disconnect (NodeId childId)
        {
            EnsureMutationAllowed();
            if (!nodesById.TryGetValue(childId, out BehaviorNode<TContext>? child))
            {
                throw new ArgumentException("The node identifier does not belong to this document.", nameof(childId));
            }
            RelocateAndRecord(child!, null, 0, BehaviorDocumentChangeKind.Connection);
        }

        /// <summary>Changes one node position as a recorded operation.</summary>
        public void SetPosition (NodeId nodeId, BehaviorNodePosition position)
        {
            EnsureMutationAllowed();
            if (!nodesById.TryGetValue(nodeId, out BehaviorNode<TContext>? node))
            {
                throw new ArgumentException("The node identifier does not belong to this document.", nameof(nodeId));
            }
            if (node!.Position == position)
            {
                return;
            }

            BehaviorNodePosition previous = node.Position;
            node.MutablePosition = position;
            Record(new HistoryEntry(node, previous, position));
            Notify(new BehaviorDocumentChange<TContext>(BehaviorDocumentChangeKind.Move, node, node.Parent?.Id, node.Parent?.Id, true, false, false, true, NextChangeNumber()));
        }

        /// <summary>Replaces fixed arguments using the node's selected declared argument type.</summary>
        /// <returns>A successful result after replacing the value, or diagnostics without changing the document when the node has no fixed-argument contract or <paramref name="value"/> is incompatible with its declared type.</returns>
        /// <exception cref="InvalidOperationException">The document cannot accept a mutation.</exception>
        public BehaviorResult SetArguments (NodeId nodeId, object? value)
        {
            EnsureMutationAllowed();
            if (!nodesById.TryGetValue(nodeId, out BehaviorNode<TContext>? node) || node!.TaskContract?.ArgumentsType == null)
            {
                return Failure("The node does not accept fixed arguments.");
            }
            BehaviorResult<BehaviorFixedArguments> arguments = BehaviorFixedArguments.Create(node.TaskContract.ArgumentsType, value);
            if (!arguments.IsSuccess)
            {
                return BehaviorResult.Failure(arguments.Diagnostics);
            }

            BehaviorFixedArguments? previous = node.Arguments;
            BehaviorFixedArguments updated = arguments.Value!;
            node.MutableArguments = updated;
            Record(new HistoryEntry(node, previous, updated));
            Notify(new BehaviorDocumentChange<TContext>(BehaviorDocumentChangeKind.Arguments, node, node.Parent?.Id, node.Parent?.Id, false, false, true, true, NextChangeNumber()));
            return BehaviorResult.Success();
        }

        /// <summary>Clears a supplied fixed argument value while retaining its selected argument contract.</summary>
        public void ClearArguments (NodeId nodeId)
        {
            EnsureMutationAllowed();
            if (!nodesById.TryGetValue(nodeId, out BehaviorNode<TContext>? node) || node!.TaskContract?.ArgumentsType == null)
            {
                throw new ArgumentException("The node does not accept fixed arguments.", nameof(nodeId));
            }
            if (node.Arguments == null)
            {
                return;
            }

            BehaviorFixedArguments previous = node.Arguments;
            node.MutableArguments = null;
            Record(new HistoryEntry(node, previous, null));
            Notify(new BehaviorDocumentChange<TContext>(BehaviorDocumentChangeKind.Arguments, node, node.Parent?.Id, node.Parent?.Id, false, false, true, true, NextChangeNumber()));
        }

        /// <summary>Removes a node and its subtree from the document.</summary>
        public void Remove (NodeId nodeId)
        {
            EnsureMutationAllowed();
            if (!nodesById.TryGetValue(nodeId, out BehaviorNode<TContext>? node))
            {
                throw new ArgumentException("The node identifier does not belong to this document.", nameof(nodeId));
            }
            BehaviorNode<TContext>? parent = node!.Parent;
            NodeId? previousRoot = RootId;
            int index = IndexOf(node);
            BehaviorNode<TContext>[] removed = CollectSubtree(node);
            Detach(node);
            if (RootId == node.Id)
            {
                RootId = null;
            }
            foreach (BehaviorNode<TContext> removedNode in removed)
            {
                RemoveNode(removedNode);
            }
            Record(new HistoryEntry(node, parent, index, removed, previousRoot));
            Notify(new BehaviorDocumentChange<TContext>(BehaviorDocumentChangeKind.Remove, node, parent?.Id, null, false, true, false, true, NextChangeNumber()));
        }

        /// <summary>Starts a single-node move operation.</summary>
        public bool TryBeginNodeMove (BehaviorNode<TContext> node, out NodeMoveHandle handle)
        {
            handle = default;
            if (!CanMutate() || node == null || !ReferenceEquals(node.Document, this) || !node.IsInDocument)
            {
                return false;
            }

            movingNode = node;
            moveStartPosition = node.Position;
            moveStartParent = node.Parent;
            moveStartIndex = IndexOf(node);
            moveGeneration++;
            handle = new NodeMoveHandle(this, moveGeneration);
            return true;
        }

        /// <summary>Applies a validated preview position, parent, and sibling index to the active move.</summary>
        public bool TryUpdateNodeMove (NodeMoveHandle handle, BehaviorNodePosition position, NodeId? parentId, int siblingIndex)
        {
            if (!IsCurrentMove(handle))
            {
                return false;
            }
            BehaviorNode<TContext>? parent = null;
            if (parentId.HasValue && !nodesById.TryGetValue(parentId.Value, out parent))
            {
                return false;
            }
            if (!CanRelocate(movingNode!, parent, siblingIndex))
            {
                return false;
            }

            BehaviorNode<TContext> node = movingNode!;
            bool positionChanged = node.Position != position;
            bool hierarchyChanged = !ReferenceEquals(node.Parent, parent) || IndexOf(node) != siblingIndex;
            if (!positionChanged && !hierarchyChanged)
            {
                return true;
            }

            Relocate(node, parent, siblingIndex);
            node.MutablePosition = position;
            return true;
        }

        /// <summary>Commits the active move as at most one undoable operation.</summary>
        public bool TryCommitNodeMove (NodeMoveHandle handle)
        {
            if (!IsCurrentMove(handle))
            {
                return false;
            }
            BehaviorNode<TContext> node = movingNode!;
            bool positionChanged = node.Position != moveStartPosition;
            bool hierarchyChanged = !ReferenceEquals(node.Parent, moveStartParent) || IndexOf(node) != moveStartIndex;
            bool changed = positionChanged || hierarchyChanged;
            movingNode = null;
            if (changed)
            {
                Record(new HistoryEntry(node, moveStartPosition, node.Position, moveStartParent, moveStartIndex, node.Parent, IndexOf(node)));
                Notify(new BehaviorDocumentChange<TContext>(BehaviorDocumentChangeKind.Move, node, moveStartParent?.Id, node.Parent?.Id, positionChanged, hierarchyChanged, false, true, NextChangeNumber()));
            }
            return true;
        }

        /// <summary>Cancels the active move and restores its starting position and hierarchy.</summary>
        public bool TryCancelNodeMove (NodeMoveHandle handle)
        {
            if (!IsCurrentMove(handle))
            {
                return false;
            }
            BehaviorNode<TContext> node = movingNode!;
            bool positionChanged = node.Position != moveStartPosition;
            bool hierarchyChanged = !ReferenceEquals(node.Parent, moveStartParent) || IndexOf(node) != moveStartIndex;
            bool changed = positionChanged || hierarchyChanged;
            movingNode = null;
            if (changed)
            {
                BehaviorNode<TContext>? oldParent = node.Parent;
                Relocate(node, moveStartParent, moveStartIndex);
                node.MutablePosition = moveStartPosition;
                Notify(new BehaviorDocumentChange<TContext>(BehaviorDocumentChangeKind.Move, node, oldParent?.Id, moveStartParent?.Id, positionChanged, hierarchyChanged, false, false, NextChangeNumber()));
            }
            return true;
        }

        /// <summary>Undoes the most recently committed document operation.</summary>
        public bool TryUndo ()
        {
            if (!CanMutate() || historyCount == 0)
            {
                return false;
            }
            int index = (historyStart + historyCount - 1) % history.Length;
            HistoryEntry entry = history[index];
            Apply(entry, false);
            historyCount--;
            redoCount++;
            NotifyHistoryChange(entry, false);
            return true;
        }

        /// <summary>Reapplies the next undone document operation.</summary>
        public bool TryRedo ()
        {
            if (!CanMutate() || redoCount == 0)
            {
                return false;
            }
            int index = (historyStart + historyCount) % history.Length;
            HistoryEntry entry = history[index];
            Apply(entry, true);
            historyCount++;
            redoCount--;
            NotifyHistoryChange(entry, true);
            return true;
        }

        /// <summary>Captures the current document without creating task or runner instances.</summary>
        public BehaviorTreeDocumentSnapshot<TContext> CaptureSnapshot ()
        {
            if (notifying || movingNode != null)
            {
                throw new InvalidOperationException("The document cannot be captured while an operation is active.");
            }

            List<BehaviorNodeSnapshot<TContext>> captured = new List<BehaviorNodeSnapshot<TContext>>(nodeList.Count);
            foreach (BehaviorNode<TContext> node in nodeList)
            {
                NodeId[] children = new NodeId[node.ChildCount];
                for (int i = 0; i < children.Length; i++)
                {
                    children[i] = node.GetChild(i).Id;
                }
                captured.Add(new BehaviorNodeSnapshot<TContext>(node.Id, node.Kind, node.TaskContract, node.Arguments, node.Position, new ReadOnlyCollection<NodeId>(children)));
            }

            BehaviorResult<BehaviorTreeDefinition<TContext>> definition = CreateDefinition();
            if (definition.IsSuccess)
            {
                lastDefinition = definition.Value!;
            }
            return new BehaviorTreeDocumentSnapshot<TContext>(TreeId, RootId, ChangeNumber, new ReadOnlyCollection<BehaviorNodeSnapshot<TContext>>(captured), definition, lastDefinition);
        }

        private BehaviorNode<TContext> AddTaskNode (NodeKind kind, BehaviorTaskContract<TContext> contract, BehaviorFixedArguments? arguments, BehaviorNodePosition position)
        {
            BehaviorNode<TContext> node = new BehaviorNode<TContext>(this, new NodeId(Guid.NewGuid()), kind, contract, arguments, position);
            AddNode(node);
            Record(new HistoryEntry(HistoryKind.Add, node));
            Notify(new BehaviorDocumentChange<TContext>(BehaviorDocumentChangeKind.Add, node, null, null, false, false, false, true, NextChangeNumber()));
            return node;
        }

        private BehaviorResult RelocateAndRecord (BehaviorNode<TContext> node, BehaviorNode<TContext>? parent, int index, BehaviorDocumentChangeKind kind)
        {
            if (!CanRelocate(node, parent, index))
            {
                return Failure("The requested node connection is invalid.");
            }
            if (ReferenceEquals(node.Parent, parent) && IndexOf(node) == index)
            {
                return BehaviorResult.Success();
            }

            BehaviorNode<TContext>? beforeParent = node.Parent;
            int beforeIndex = IndexOf(node);
            Relocate(node, parent, index);
            Record(new HistoryEntry(node, beforeParent, beforeIndex, parent, IndexOf(node)));
            Notify(new BehaviorDocumentChange<TContext>(kind, node, beforeParent?.Id, parent?.Id, false, true, false, true, NextChangeNumber()));
            return BehaviorResult.Success();
        }

        internal BehaviorResult<BehaviorTreeDefinition<TContext>> CreateDefinition ()
        {
            if (!RootId.HasValue || !nodesById.TryGetValue(RootId.Value, out BehaviorNode<TContext>? root) || root!.Parent != null)
            {
                return Failure<BehaviorTreeDefinition<TContext>>("A snapshot definition requires one selected root that reaches every document node.");
            }
            BehaviorNode<TContext>? unreachable = FindUnreachableNode(root);
            if (unreachable != null)
            {
                return BehaviorResult<BehaviorTreeDefinition<TContext>>.Failure(new BehaviorDiagnostic(BehaviorDiagnosticKind.InvalidDefinition, "A snapshot definition cannot exclude a document node from its selected root.", unreachable.Id));
            }
            if (lastDefinition != null && IsSameExecutable(lastDefinition, root))
            {
                return BehaviorResult<BehaviorTreeDefinition<TContext>>.Success(lastDefinition);
            }

            BehaviorRevisionId revisionId = new BehaviorRevisionId(Guid.NewGuid());
            BehaviorResult<NodeDefinition<TContext>> frozen = Freeze(root, revisionId);
            if (!frozen.IsSuccess)
            {
                return BehaviorResult<BehaviorTreeDefinition<TContext>>.Failure(frozen.Diagnostics);
            }
            return lastDefinition == null
                ? BehaviorTreeDefinition<TContext>.Create(TreeId, revisionId, null, frozen.Value!)
                : lastDefinition.CreateRevision(revisionId, frozen.Value!);
        }

        private BehaviorResult<NodeDefinition<TContext>> Freeze (BehaviorNode<TContext> node, BehaviorRevisionId revisionId)
        {
            NodeDefinition<TContext>[] children = new NodeDefinition<TContext>[node.ChildCount];
            for (int i = 0; i < children.Length; i++)
            {
                BehaviorResult<NodeDefinition<TContext>> child = Freeze(node.GetChild(i), revisionId);
                if (!child.IsSuccess)
                {
                    return child;
                }
                children[i] = child.Value!;
            }
            BehaviorRevisionId? stamp = null;
            if (node.Kind == NodeKind.Action || node.Kind == NodeKind.Condition || node.Kind == NodeKind.When)
            {
                stamp = GetTaskConfigurationRevision(node, revisionId);
            }
            return NodeDefinition<TContext>.Create(node.Id, node.Kind, node.TaskContract, node.Arguments, stamp, children);
        }

        private BehaviorRevisionId GetTaskConfigurationRevision (BehaviorNode<TContext> node, BehaviorRevisionId revisionId)
        {
            if (lastDefinition != null && lastDefinition.TryGetNode(node.Id, out NodeDefinition<TContext>? previous)
                && previous != null && previous.Kind == node.Kind
                && ReferenceEquals(previous.TaskContract, node.TaskContract)
                && ReferenceEquals(previous.Arguments, node.Arguments)
                && previous.TaskConfigurationRevisionId.HasValue)
            {
                return previous.TaskConfigurationRevisionId.Value;
            }
            return revisionId;
        }

        private bool IsSameExecutable (BehaviorTreeDefinition<TContext> definition, BehaviorNode<TContext> root)
        {
            if (definition.Root.Id != root.Id || CountNodes(definition.Root) != nodeList.Count)
            {
                return false;
            }
            return IsSameExecutable(definition.Root, root);
        }

        private static bool IsSameExecutable (NodeDefinition<TContext> definition, BehaviorNode<TContext> node)
        {
            if (definition.Id != node.Id || definition.Kind != node.Kind || !ReferenceEquals(definition.TaskContract, node.TaskContract) || !ReferenceEquals(definition.Arguments, node.Arguments) || definition.Children.Count != node.ChildCount)
            {
                return false;
            }
            for (int i = 0; i < definition.Children.Count; i++)
            {
                if (!IsSameExecutable(definition.Children[i], node.GetChild(i)))
                {
                    return false;
                }
            }
            return true;
        }

        private static int CountNodes (NodeDefinition<TContext> node)
        {
            int count = 1;
            foreach (NodeDefinition<TContext> child in node.Children)
            {
                count += CountNodes(child);
            }
            return count;
        }

        private BehaviorNode<TContext>? FindUnreachableNode (BehaviorNode<TContext> root)
        {
            foreach (BehaviorNode<TContext> node in nodeList)
            {
                BehaviorNode<TContext>? current = node;
                while (current != null && !ReferenceEquals(current, root))
                {
                    current = current.Parent;
                }
                if (current == null)
                {
                    return node;
                }
            }
            return null;
        }

        private void CopyDefinition (NodeDefinition<TContext> source, BehaviorNode<TContext>? parent)
        {
            BehaviorNode<TContext> node = new BehaviorNode<TContext>(this, source.Id, source.Kind, source.TaskContract, source.Arguments, new BehaviorNodePosition(0, 0));
            AddNode(node);
            if (parent != null)
            {
                Attach(parent, node, parent.ChildCount);
            }
            foreach (NodeDefinition<TContext> child in source.Children)
            {
                CopyDefinition(child, node);
            }
        }

        internal NodeId InsertDefinition (NodeId parentId, int index, NodeDefinition<TContext> definition)
        {
            if (!CanMutate() || definition == null || !nodesById.TryGetValue(parentId, out BehaviorNode<TContext>? parent) || index < 0 || index > parent!.ChildCount || !CanInsertInto(parent))
            {
                throw new InvalidOperationException("The definition cannot be inserted at the requested parent and child index.");
            }
            if (ContainsKnownIdentity(definition))
            {
                throw new InvalidOperationException("The inserted definition contains a node identity already owned by this document.");
            }

            BehaviorNode<TContext> inserted = CopyDefinitionSubtree(definition);
            Attach(parent, inserted, index);
            return inserted.Id;
        }

        internal NodeId ReplaceDefinition (NodeId nodeId, NodeDefinition<TContext> definition)
        {
            if (!CanMutate() || definition == null || !nodesById.TryGetValue(nodeId, out BehaviorNode<TContext>? target) || ContainsKnownIdentity(definition))
            {
                throw new InvalidOperationException("The requested node cannot be replaced by this definition.");
            }

            BehaviorNode<TContext>? parent = target!.Parent;
            int index = IndexOf(target);
            BehaviorNode<TContext>[] removed = CollectSubtree(target);
            Detach(target);
            foreach (BehaviorNode<TContext> removedNode in removed)
            {
                RemoveNode(removedNode);
            }

            BehaviorNode<TContext> replacement = CopyDefinitionSubtree(definition);
            if (parent == null)
            {
                RootId = replacement.Id;
            }
            else
            {
                Attach(parent, replacement, index);
            }
            return replacement.Id;
        }

        private BehaviorNode<TContext> CopyDefinitionSubtree (NodeDefinition<TContext> source)
        {
            BehaviorNode<TContext> node = new BehaviorNode<TContext>(this, source.Id, source.Kind, source.TaskContract, source.Arguments, new BehaviorNodePosition(0, 0));
            AddNode(node);
            foreach (NodeDefinition<TContext> child in source.Children)
            {
                Attach(node, CopyDefinitionSubtree(child), node.ChildCount);
            }
            return node;
        }

        private bool ContainsKnownIdentity (NodeDefinition<TContext> definition)
        {
            if (nodesById.ContainsKey(definition.Id))
            {
                return true;
            }
            foreach (NodeDefinition<TContext> child in definition.Children)
            {
                if (ContainsKnownIdentity(child))
                {
                    return true;
                }
            }
            return false;
        }

        internal void RequireTaskNode (BehaviorNode<TContext> node, Type argumentsType)
        {
            if (node == null || !ReferenceEquals(node.Document, this) || !node.IsInDocument || !nodesById.TryGetValue(node.Id, out BehaviorNode<TContext>? owned) || !ReferenceEquals(owned, node) || node.TaskContract?.ArgumentsType != argumentsType)
            {
                throw new InvalidOperationException("The typed task node no longer belongs to this document.");
            }
        }

        internal void SetArguments<TArgs> (BehaviorNode<TContext> node, TArgs value)
        {
            EnsureMutationAllowed();
            RequireTaskNode(node, typeof(TArgs));
            BehaviorFixedArguments arguments = BehaviorFixedArguments.Create(value);
            BehaviorFixedArguments? previous = node.Arguments;
            node.MutableArguments = arguments;
            Record(new HistoryEntry(node, previous, arguments));
            Notify(new BehaviorDocumentChange<TContext>(BehaviorDocumentChangeKind.Arguments, node, node.Parent?.Id, node.Parent?.Id, false, false, true, true, NextChangeNumber()));
        }

        internal void ClearArguments (BehaviorNode<TContext> node, Type argumentsType)
        {
            EnsureMutationAllowed();
            RequireTaskNode(node, argumentsType);
            if (node.Arguments == null)
            {
                return;
            }
            BehaviorFixedArguments previous = node.Arguments;
            node.MutableArguments = null;
            Record(new HistoryEntry(node, previous, null));
            Notify(new BehaviorDocumentChange<TContext>(BehaviorDocumentChangeKind.Arguments, node, node.Parent?.Id, node.Parent?.Id, false, false, true, true, NextChangeNumber()));
        }

        internal static BehaviorResult ValidateReconstruction (BehaviorTreeId treeId, NodeId? rootId, IReadOnlyList<BehaviorNodeSnapshot<TContext>>? sources)
        {
            if (treeId.Value == Guid.Empty)
            {
                return Failure("A document tree identity is required.");
            }
            if (sources == null)
            {
                return Failure("A document node list is required.");
            }

            BehaviorResult<Dictionary<NodeId, BehaviorNodeSnapshot<TContext>>> indexed = IndexNodes(sources);
            if (!indexed.IsSuccess)
            {
                return BehaviorResult.Failure(indexed.Diagnostics);
            }
            Dictionary<NodeId, BehaviorNodeSnapshot<TContext>> byId = indexed.Value!;
            BehaviorResult root = ValidateRoot(rootId, byId);
            if (!root.IsSuccess)
            {
                return root;
            }

            BehaviorResult connections = ValidateConnections(rootId, byId);
            if (!connections.IsSuccess)
            {
                return connections;
            }
            return ValidateAcyclic(byId);
        }

        private static BehaviorResult<Dictionary<NodeId, BehaviorNodeSnapshot<TContext>>> IndexNodes (IReadOnlyList<BehaviorNodeSnapshot<TContext>> sources)
        {
            // NodeSnapshot creation owns node-local validation; reconstruction owns only document-wide relationships.
            Dictionary<NodeId, BehaviorNodeSnapshot<TContext>> byId = new Dictionary<NodeId, BehaviorNodeSnapshot<TContext>>(sources.Count);
            for (int i = 0; i < sources.Count; i++)
            {
                BehaviorNodeSnapshot<TContext>? source = sources[i];
                if (source == null)
                {
                    return InvalidIndex("A document node is required.");
                }
                if (!byId.TryAdd(source.Id, source))
                {
                    return InvalidIndex("The document contains duplicate node identities.");
                }
            }
            return BehaviorResult<Dictionary<NodeId, BehaviorNodeSnapshot<TContext>>>.Success(byId);
        }

        private static BehaviorResult ValidateRoot (NodeId? rootId, IReadOnlyDictionary<NodeId, BehaviorNodeSnapshot<TContext>> nodes)
        {
            return !rootId.HasValue || nodes.ContainsKey(rootId.Value)
                ? BehaviorResult.Success()
                : Failure("The selected root does not belong to the document.");
        }

        private static BehaviorResult ValidateConnections (NodeId? rootId, IReadOnlyDictionary<NodeId, BehaviorNodeSnapshot<TContext>> nodes)
        {
            Dictionary<NodeId, NodeId> parents = new Dictionary<NodeId, NodeId>();
            foreach (KeyValuePair<NodeId, BehaviorNodeSnapshot<TContext>> item in nodes)
            {
                BehaviorNodeSnapshot<TContext> source = item.Value;
                if (!BehaviorNodeSnapshot<TContext>.IsContainer(source.Kind) && source.Children.Count != 0)
                {
                    return Failure("A non-container node has children.");
                }
                if (source.Kind == NodeKind.When && source.Children.Count > 1)
                {
                    return Failure("A When node has more than one child.");
                }
                for (int i = 0; i < source.Children.Count; i++)
                {
                    NodeId childId = source.Children[i];
                    if (!nodes.ContainsKey(childId))
                    {
                        return Failure("A document child identity is unknown.");
                    }
                    if (!parents.TryAdd(childId, source.Id))
                    {
                        return Failure("A document node has more than one parent.");
                    }
                }
            }
            if (rootId.HasValue && parents.ContainsKey(rootId.Value))
            {
                return Failure("The selected root must not have a parent.");
            }
            return BehaviorResult.Success();
        }

        private static BehaviorResult ValidateAcyclic (IReadOnlyDictionary<NodeId, BehaviorNodeSnapshot<TContext>> nodes)
        {
            Dictionary<NodeId, byte> visitStates = new Dictionary<NodeId, byte>(nodes.Count);
            foreach (NodeId nodeId in nodes.Keys)
            {
                BehaviorResult cycle = ValidateAcyclic(nodeId, nodes, visitStates);
                if (!cycle.IsSuccess)
                {
                    return cycle;
                }
            }
            return BehaviorResult.Success();
        }

        private static BehaviorResult<Dictionary<NodeId, BehaviorNodeSnapshot<TContext>>> InvalidIndex (string message) =>
            BehaviorResult<Dictionary<NodeId, BehaviorNodeSnapshot<TContext>>>.Failure(new BehaviorDiagnostic(BehaviorDiagnosticKind.InvalidDefinition, message));

        internal static BehaviorTreeDocument<TContext> OpenValidated (BehaviorTreeId treeId, NodeId? rootId, IReadOnlyList<BehaviorNodeSnapshot<TContext>> sources, long changeNumber, int historyCapacity, BehaviorTreeDefinition<TContext>? lastSuccessfulDefinition)
        {
            BehaviorTreeDocument<TContext> result = new BehaviorTreeDocument<TContext>(treeId, historyCapacity)
            {
                RootId = rootId,
                ChangeNumber = changeNumber,
                lastDefinition = lastSuccessfulDefinition,
            };
            foreach (BehaviorNodeSnapshot<TContext> source in sources)
            {
                result.AddNode(new BehaviorNode<TContext>(result, source.Id, source.Kind, source.TaskContract, source.Arguments, source.Position));
            }
            foreach (BehaviorNodeSnapshot<TContext> source in sources)
            {
                BehaviorNode<TContext> parent = result.nodesById[source.Id];
                foreach (NodeId childId in source.Children)
                {
                    Attach(parent, result.nodesById[childId], parent.ChildCount);
                }
            }
            return result;
        }

        private static BehaviorResult ValidateAcyclic (NodeId nodeId, IReadOnlyDictionary<NodeId, BehaviorNodeSnapshot<TContext>> nodes, IDictionary<NodeId, byte> visitStates)
        {
            if (visitStates.TryGetValue(nodeId, out byte state))
            {
                return state == 1 ? Failure("The document contains a node connection cycle.") : BehaviorResult.Success();
            }
            visitStates.Add(nodeId, 1);
            foreach (NodeId childId in nodes[nodeId].Children)
            {
                BehaviorResult child = ValidateAcyclic(childId, nodes, visitStates);
                if (!child.IsSuccess)
                {
                    return child;
                }
            }
            visitStates[nodeId] = 2;
            return BehaviorResult.Success();
        }

        private bool CanMutate () => !notifying && movingNode == null && ChangeNumber < long.MaxValue;
        private void EnsureMutationAllowed ()
        {
            if (ChangeNumber == long.MaxValue)
            {
                throw new InvalidOperationException("The document change number has reached its maximum value.");
            }
            if (!CanMutate())
            {
                throw new InvalidOperationException("The document cannot be modified while an operation is active.");
            }
        }
        private static void ValidateTaskKind (NodeKind kind, BehaviorTaskContract<TContext> contract)
        {
            if (contract == null)
            {
                throw new ArgumentNullException(nameof(contract));
            }
            if (!IsTaskKind(kind, contract.Kind))
            {
                throw new ArgumentException("The node kind does not match the selected task contract.", nameof(kind));
            }
        }
        private bool IsCurrentMove (NodeMoveHandle handle) => !notifying && movingNode != null && ReferenceEquals(handle.Document, this) && handle.Generation == moveGeneration;
        private static bool IsTaskKind (NodeKind nodeKind, BehaviorTaskKind taskKind) => nodeKind == NodeKind.Action ? taskKind == BehaviorTaskKind.Action : (nodeKind == NodeKind.Condition || nodeKind == NodeKind.When) && taskKind == BehaviorTaskKind.Condition;
        private static void ValidateHistoryCapacity (int value)
        {
            if (value < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(value));
            }
        }
        private void AddNode (BehaviorNode<TContext> node)
        {
            node.IsInDocument = true;
            nodesById.Add(node.Id, node);
            nodeList.Add(node);
        }
        private void RemoveNode (BehaviorNode<TContext> node)
        {
            nodesById.Remove(node.Id);
            nodeList.Remove(node);
            node.IsInDocument = false;
        }
        private int IndexOf (BehaviorNode<TContext> node)
        {
            if (node.Parent == null)
            {
                return 0;
            }
            int index = 0;
            for (BehaviorNode<TContext>? current = node.Parent.FirstChild; current != null && !ReferenceEquals(current, node); current = current.NextSibling)
            {
                index++;
            }
            return index;
        }
        private bool CanAttach (BehaviorNode<TContext> parent, BehaviorNode<TContext> child) => (parent.Kind == NodeKind.Sequence || parent.Kind == NodeKind.Selector || parent.Kind == NodeKind.ReactiveSelector || parent.Kind == NodeKind.When) && !(parent.Kind == NodeKind.When && parent.ChildCount >= 1 && !ReferenceEquals(child.Parent, parent)) && !Contains(child, parent);
        private static bool CanInsertInto (BehaviorNode<TContext> parent) => (parent.Kind == NodeKind.Sequence || parent.Kind == NodeKind.Selector || parent.Kind == NodeKind.ReactiveSelector || parent.Kind == NodeKind.When) && (parent.Kind != NodeKind.When || parent.ChildCount == 0);
        private static bool Contains (BehaviorNode<TContext> root, BehaviorNode<TContext> candidate)
        {
            for (BehaviorNode<TContext>? current = candidate; current != null; current = current.Parent)
            {
                if (ReferenceEquals(current, root))
                {
                    return true;
                }
            }
            return false;
        }
        private bool CanRelocate (BehaviorNode<TContext> node, BehaviorNode<TContext>? parent, int index)
        {
            if (parent == null)
            {
                return index == 0;
            }
            if (RootId == node.Id || !CanAttach(parent, node))
            {
                return false;
            }
            int count = parent.ChildCount - (ReferenceEquals(node.Parent, parent) ? 1 : 0);
            return index >= 0 && index <= count;
        }
        private void Relocate (BehaviorNode<TContext> node, BehaviorNode<TContext>? parent, int index)
        {
            Detach(node);
            if (parent != null)
            {
                Attach(parent, node, index);
            }
        }
        private void Detach (BehaviorNode<TContext> node)
        {
            BehaviorNode<TContext>? parent = node.Parent;
            if (parent == null)
            {
                return;
            }
            if (node.PreviousSibling != null)
            {
                node.PreviousSibling.NextSibling = node.NextSibling;
            }
            else
            {
                parent.FirstChild = node.NextSibling;
            }

            if (node.NextSibling != null)
            {
                node.NextSibling.PreviousSibling = node.PreviousSibling;
            }
            else
            {
                parent.LastChild = node.PreviousSibling;
            }

            parent.ChildCount--;
            node.Parent = null;
            node.PreviousSibling = null;
            node.NextSibling = null;
        }
        private static void Attach (BehaviorNode<TContext> parent, BehaviorNode<TContext> child, int index)
        {
            if (index == parent.ChildCount)
            {
                child.PreviousSibling = parent.LastChild;
                if (parent.LastChild != null)
                {
                    parent.LastChild.NextSibling = child;
                }
                else
                {
                    parent.FirstChild = child;
                }

                parent.LastChild = child;
            }
            else
            {
                BehaviorNode<TContext> next = parent.GetChild(index);
                child.NextSibling = next;
                child.PreviousSibling = next.PreviousSibling;
                if (next.PreviousSibling != null)
                {
                    next.PreviousSibling.NextSibling = child;
                }
                else
                {
                    parent.FirstChild = child;
                }

                next.PreviousSibling = child;
            }
            child.Parent = parent;
            parent.ChildCount++;
        }
        private static BehaviorNode<TContext>[] CollectSubtree (BehaviorNode<TContext> root)
        {
            List<BehaviorNode<TContext>> result = new List<BehaviorNode<TContext>>();
            Collect(root, result);
            return result.ToArray();
        }
        private static void Collect (BehaviorNode<TContext> node, ICollection<BehaviorNode<TContext>> result)
        {
            result.Add(node);
            for (int i = 0; i < node.ChildCount; i++)
            {
                Collect(node.GetChild(i), result);
            }
        }
        private void Record (HistoryEntry entry)
        {
            if (history.Length == 0)
            {
                return;
            }

            if (redoCount > 0)
            {
                int redoStart = (historyStart + historyCount) % history.Length;
                for (int i = 0; i < redoCount; i++)
                {
                    history[(redoStart + i) % history.Length] = default;
                }

                redoCount = 0;
            }
            if (historyCount == history.Length)
            {
                history[historyStart] = default;
                historyStart = (historyStart + 1) % history.Length;
                historyCount--;
            }
            history[(historyStart + historyCount) % history.Length] = entry;
            historyCount++;
        }
        private void Apply (HistoryEntry entry, bool forward)
        {
            switch (entry.Kind)
            {
                case HistoryKind.Add:
                    ApplyAddedNode(entry.Node!, forward);
                    break;
                case HistoryKind.Root:
                    ApplyRoot(entry, forward);
                    break;
                case HistoryKind.Position:
                    ApplyPosition(entry, forward);
                    break;
                case HistoryKind.Arguments:
                    ApplyArguments(entry, forward);
                    break;
                case HistoryKind.Connection:
                    ApplyConnection(entry, forward);
                    break;
                case HistoryKind.Move:
                    ApplyMove(entry, forward);
                    break;
                case HistoryKind.Remove:
                    ApplyRemovedSubtree(entry, forward);
                    break;
            }
        }

        private void ApplyAddedNode (BehaviorNode<TContext> node, bool forward)
        {
            if (forward)
            {
                AddNode(node);
            }
            else
            {
                RemoveNode(node);
            }
        }

        private void ApplyRoot (HistoryEntry entry, bool forward) => RootId = forward ? entry.AfterRoot : entry.BeforeRoot;

        private static void ApplyPosition (HistoryEntry entry, bool forward) => entry.Node!.MutablePosition = forward ? entry.AfterPosition : entry.BeforePosition;

        private static void ApplyArguments (HistoryEntry entry, bool forward) => entry.Node!.MutableArguments = forward ? entry.AfterArguments : entry.BeforeArguments;

        private void ApplyConnection (HistoryEntry entry, bool forward)
        {
            Relocate(entry.Node!, forward ? entry.AfterParent : entry.BeforeParent, forward ? entry.AfterIndex : entry.BeforeIndex);
        }

        private void ApplyMove (HistoryEntry entry, bool forward)
        {
            ApplyConnection(entry, forward);
            ApplyPosition(entry, forward);
        }

        private void ApplyRemovedSubtree (HistoryEntry entry, bool forward)
        {
            if (forward)
            {
                RemoveSubtree(entry);
            }
            else
            {
                RestoreSubtree(entry);
            }
        }

        private void RemoveSubtree (HistoryEntry entry)
        {
            Detach(entry.Node!);
            if (RootId == entry.Node!.Id)
            {
                RootId = null;
            }
            foreach (BehaviorNode<TContext> node in entry.Removed!)
            {
                RemoveNode(node);
            }
        }

        private void RestoreSubtree (HistoryEntry entry)
        {
            foreach (BehaviorNode<TContext> node in entry.Removed!)
            {
                node.IsInDocument = true;
                AddNode(node);
            }
            if (entry.BeforeParent != null)
            {
                Attach(entry.BeforeParent, entry.Node!, entry.BeforeIndex);
            }

            RootId = entry.BeforeRoot;
        }

        private void NotifyHistoryChange (HistoryEntry entry, bool forward)
        {
            bool positionChanged = (entry.Kind == HistoryKind.Position || entry.Kind == HistoryKind.Move)
                && entry.BeforePosition != entry.AfterPosition;
            bool hierarchyChanged = entry.Kind == HistoryKind.Connection || entry.Kind == HistoryKind.Remove || entry.Kind == HistoryKind.Add
                || (entry.Kind == HistoryKind.Move && (!ReferenceEquals(entry.BeforeParent, entry.AfterParent) || entry.BeforeIndex != entry.AfterIndex));
            bool preservesParent = entry.Kind == HistoryKind.Position || entry.Kind == HistoryKind.Arguments;
            NodeId? beforeParent = preservesParent ? entry.Node?.Parent?.Id : entry.BeforeParent?.Id;
            NodeId? afterParent = preservesParent ? entry.Node?.Parent?.Id : entry.AfterParent?.Id;
            Notify(new BehaviorDocumentChange<TContext>(forward ? BehaviorDocumentChangeKind.Redo : BehaviorDocumentChangeKind.Undo,
                entry.Node, forward ? beforeParent : afterParent, forward ? afterParent : beforeParent,
                positionChanged, hierarchyChanged, entry.Kind == HistoryKind.Arguments, true, NextChangeNumber()));
        }

        private long NextChangeNumber () => ++ChangeNumber;
        private void Notify (BehaviorDocumentChange<TContext> change)
        {
            Action<BehaviorDocumentChange<TContext>>? changed = Changed;
            if (changed == null)
            {
                return;
            }

            notifying = true;
            try
            {
                changed(change);
            }
            finally
            {
                notifying = false;
            }
        }
        private static BehaviorResult Failure (string message) => BehaviorResult.Failure(new BehaviorDiagnostic(BehaviorDiagnosticKind.InvalidDefinition, message));
        private static BehaviorResult<T> Failure<T> (string message) => BehaviorResult<T>.Failure(new BehaviorDiagnostic(BehaviorDiagnosticKind.InvalidDefinition, message));

        private enum HistoryKind
        {
            Add,
            Remove,
            Root,
            Connection,
            Position,
            Arguments,
            Move,
        }
        private readonly struct HistoryEntry
        {
            internal HistoryEntry (HistoryKind kind, BehaviorNode<TContext> node) : this()
            {
                Kind = kind;
                Node = node;
            }
            internal HistoryEntry (NodeId? beforeRoot, NodeId? afterRoot) : this()
            {
                Kind = HistoryKind.Root;
                BeforeRoot = beforeRoot;
                AfterRoot = afterRoot;
            }
            internal HistoryEntry (BehaviorNode<TContext> node, BehaviorNodePosition before, BehaviorNodePosition after) : this()
            {
                Kind = HistoryKind.Position;
                Node = node;
                BeforePosition = before;
                AfterPosition = after;
            }
            internal HistoryEntry (BehaviorNode<TContext> node, BehaviorFixedArguments? before, BehaviorFixedArguments? after) : this()
            {
                Kind = HistoryKind.Arguments;
                Node = node;
                BeforeArguments = before;
                AfterArguments = after;
            }
            internal HistoryEntry (BehaviorNode<TContext> node, BehaviorNode<TContext>? beforeParent, int beforeIndex, BehaviorNode<TContext>? afterParent, int afterIndex) : this()
            {
                Kind = HistoryKind.Connection;
                Node = node;
                BeforeParent = beforeParent;
                BeforeIndex = beforeIndex;
                AfterParent = afterParent;
                AfterIndex = afterIndex;
            }
            internal HistoryEntry (BehaviorNode<TContext> node, BehaviorNodePosition beforePosition, BehaviorNodePosition afterPosition, BehaviorNode<TContext>? beforeParent, int beforeIndex, BehaviorNode<TContext>? afterParent, int afterIndex) : this()
            {
                Kind = HistoryKind.Move;
                Node = node;
                BeforePosition = beforePosition;
                AfterPosition = afterPosition;
                BeforeParent = beforeParent;
                BeforeIndex = beforeIndex;
                AfterParent = afterParent;
                AfterIndex = afterIndex;
            }
            internal HistoryEntry (BehaviorNode<TContext> node, BehaviorNode<TContext>? parent, int index, BehaviorNode<TContext>[] removed, NodeId? beforeRoot) : this()
            {
                Kind = HistoryKind.Remove;
                Node = node;
                BeforeParent = parent;
                BeforeIndex = index;
                Removed = removed;
                BeforeRoot = beforeRoot;
            }
            internal HistoryKind Kind { get; }
            internal BehaviorNode<TContext>? Node { get; }
            internal BehaviorNode<TContext>? BeforeParent { get; }
            internal BehaviorNode<TContext>? AfterParent { get; }
            internal int BeforeIndex { get; }
            internal int AfterIndex { get; }
            internal BehaviorNodePosition BeforePosition { get; }
            internal BehaviorNodePosition AfterPosition { get; }
            internal BehaviorFixedArguments? BeforeArguments { get; }
            internal BehaviorFixedArguments? AfterArguments { get; }
            internal NodeId? BeforeRoot { get; }
            internal NodeId? AfterRoot { get; }
            internal BehaviorNode<TContext>[]? Removed { get; }
        }
    }
}
