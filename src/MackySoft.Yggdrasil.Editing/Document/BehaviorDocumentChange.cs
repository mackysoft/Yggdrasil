using MackySoft.Yggdrasil.Identifiers;

namespace MackySoft.Yggdrasil.Editing
{
    /// <summary>Describes the final state produced by one document change.</summary>
    public readonly struct BehaviorDocumentChange<TContext>
    {
        internal BehaviorDocumentChange (BehaviorDocumentChangeKind kind, BehaviorNode<TContext>? node, NodeId? oldParentId, NodeId? newParentId, bool positionChanged, bool hierarchyChanged, bool argumentsChanged, bool historyChanged, long changeNumber)
        {
            Kind = kind;
            Node = node;
            OldParentId = oldParentId;
            NewParentId = newParentId;
            PositionChanged = positionChanged;
            HierarchyChanged = hierarchyChanged;
            ArgumentsChanged = argumentsChanged;
            HistoryChanged = historyChanged;
            ChangeNumber = changeNumber;
        }

        /// <summary>Gets the operation that produced this change.</summary>
        public BehaviorDocumentChangeKind Kind { get; }
        /// <summary>Gets the affected node when the operation has one.</summary>
        public BehaviorNode<TContext>? Node { get; }
        /// <summary>Gets the parent before the change.</summary>
        public NodeId? OldParentId { get; }
        /// <summary>Gets the parent after the change.</summary>
        public NodeId? NewParentId { get; }
        /// <summary>Gets whether the node position changed.</summary>
        public bool PositionChanged { get; }
        /// <summary>Gets whether hierarchy or sibling order changed.</summary>
        public bool HierarchyChanged { get; }
        /// <summary>Gets whether fixed arguments changed.</summary>
        public bool ArgumentsChanged { get; }
        /// <summary>Gets whether the operation changed the undo or redo history.</summary>
        public bool HistoryChanged { get; }
        /// <summary>Gets the monotonically increasing document change number.</summary>
        public long ChangeNumber { get; }
    }
}
