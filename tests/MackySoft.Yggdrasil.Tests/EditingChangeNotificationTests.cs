using System.Collections.Generic;
using MackySoft.Yggdrasil.Definitions.Nodes;
using MackySoft.Yggdrasil.Identifiers;
using Xunit;

namespace MackySoft.Yggdrasil.Tests;

public sealed class EditingChangeNotificationTests
{
    [Fact]
    public void Selecting_or_clearing_the_root_does_not_report_a_parent_relationship ()
    {
        var document = BehaviorTreeDocument<object>.Create();
        var first = document.AddComposite(NodeKind.Sequence, default);
        var second = document.AddComposite(NodeKind.Selector, default);
        var changes = new List<BehaviorDocumentChange<object>>();
        document.Changed += changes.Add;

        document.SetRoot(first.Id).GetValueOrThrow();
        document.SetRoot(second.Id).GetValueOrThrow();
        document.SetRoot(null).GetValueOrThrow();

        Assert.Null(document.RootId);
        Assert.Equal(3, changes.Count);
        Assert.Same(first, changes[0].Node);
        Assert.Same(second, changes[1].Node);
        Assert.Null(changes[2].Node);
        Assert.All(changes, change => Assert.Equal(BehaviorDocumentChangeKind.Root, change.Kind));

        Assert.True(document.TryUndo());
        Assert.Equal(second.Id, document.RootId);
        Assert.True(document.TryRedo());
        Assert.Null(document.RootId);
        Assert.All(changes, change =>
        {
            Assert.Null(change.OldParentId);
            Assert.Null(change.NewParentId);
            Assert.False(change.PositionChanged);
            Assert.False(change.HierarchyChanged);
        });
    }

    [Theory]
    [InlineData(true, false, false)]
    [InlineData(false, true, false)]
    [InlineData(false, false, true)]
    [InlineData(true, true, false)]
    public void Move_notifications_and_history_describe_only_the_values_that_changed (bool movePosition, bool reparent, bool reorder)
    {
        var document = BehaviorTreeDocument<object>.Create();
        var parent = document.AddComposite(NodeKind.Sequence, default);
        var otherParent = document.AddComposite(NodeKind.Selector, default);
        var first = document.AddComposite(NodeKind.Sequence, default);
        var node = document.AddComposite(NodeKind.Selector, default);
        document.Connect(parent.Id, first.Id, 0).GetValueOrThrow();
        document.Connect(parent.Id, node.Id, 1).GetValueOrThrow();
        var changes = new List<BehaviorDocumentChange<object>>();
        document.Changed += changes.Add;
        var position = movePosition ? new BehaviorNodePosition(12, 34) : node.Position;
        var targetParent = reparent ? otherParent : parent;
        int targetIndex = reparent || reorder ? 0 : 1;

        Assert.True(document.TryBeginNodeMove(node, out NodeMoveHandle move));
        Assert.True(document.TryUpdateNodeMove(move, position, targetParent.Id, targetIndex));
        Assert.True(document.TryCommitNodeMove(move));
        AssertChange(Assert.Single(changes), BehaviorDocumentChangeKind.Move, parent.Id, targetParent.Id, true);
        Assert.Same(targetParent, node.Parent);
        Assert.Same(node, targetParent.GetChild(targetIndex));
        Assert.Equal(position, node.Position);

        Assert.True(document.TryUndo());
        AssertChange(changes[1], BehaviorDocumentChangeKind.Undo, targetParent.Id, parent.Id, true);
        Assert.Same(parent, node.Parent);
        Assert.Same(node, parent.GetChild(1));
        Assert.Equal(default, node.Position);

        Assert.True(document.TryRedo());
        AssertChange(changes[2], BehaviorDocumentChangeKind.Redo, parent.Id, targetParent.Id, true);
        Assert.Same(node, targetParent.GetChild(targetIndex));
        Assert.Equal(position, node.Position);

        Assert.True(document.TryBeginNodeMove(node, out NodeMoveHandle cancelled));
        Assert.True(document.TryUpdateNodeMove(cancelled, default, parent.Id, 1));
        Assert.True(document.TryCancelNodeMove(cancelled));
        AssertChange(changes[3], BehaviorDocumentChangeKind.Move, parent.Id, targetParent.Id, false);
        Assert.Same(node, targetParent.GetChild(targetIndex));
        Assert.Equal(position, node.Position);

        void AssertChange (BehaviorDocumentChange<object> change, BehaviorDocumentChangeKind kind, NodeId before, NodeId after, bool historyChanged)
        {
            Assert.Equal(kind, change.Kind);
            Assert.Same(node, change.Node);
            Assert.Equal(before, change.OldParentId);
            Assert.Equal(after, change.NewParentId);
            Assert.Equal(movePosition, change.PositionChanged);
            Assert.Equal(reparent || reorder, change.HierarchyChanged);
            Assert.False(change.ArgumentsChanged);
            Assert.Equal(historyChanged, change.HistoryChanged);
        }
    }

    [Fact]
    public void Setting_position_and_its_history_keep_the_existing_parent_in_notifications ()
    {
        var document = BehaviorTreeDocument<object>.Create();
        var parent = document.AddComposite(NodeKind.Sequence, default);
        var node = document.AddComposite(NodeKind.Selector, default);
        document.Connect(parent.Id, node.Id, 0).GetValueOrThrow();
        var changes = new List<BehaviorDocumentChange<object>>();
        document.Changed += changes.Add;

        document.SetPosition(node.Id, new BehaviorNodePosition(1, 2));
        Assert.True(document.TryUndo());
        Assert.True(document.TryRedo());

        Assert.Equal(3, changes.Count);
        Assert.Equal(BehaviorDocumentChangeKind.Move, changes[0].Kind);
        Assert.All(changes, change =>
        {
            Assert.Equal(parent.Id, change.OldParentId);
            Assert.Equal(parent.Id, change.NewParentId);
            Assert.True(change.PositionChanged);
            Assert.False(change.HierarchyChanged);
        });
    }

    [Fact]
    public void Document_membership_survives_disconnection_and_returns_when_removal_is_undone ()
    {
        var document = BehaviorTreeDocument<object>.Create();
        var parent = document.AddComposite(NodeKind.Sequence, default);
        var node = document.AddComposite(NodeKind.Selector, default);
        Assert.True(node.IsInDocument);
        Assert.Null(node.Parent);

        document.Connect(parent.Id, node.Id, 0).GetValueOrThrow();
        document.Disconnect(node.Id);
        Assert.True(node.IsInDocument);
        Assert.Null(node.Parent);

        document.Remove(node.Id);
        Assert.False(node.IsInDocument);
        Assert.True(document.TryUndo());
        Assert.True(node.IsInDocument);
        Assert.Same(node, document.GetNode(node.Id));
    }
}
