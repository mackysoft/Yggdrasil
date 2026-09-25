using System;
using System.Collections.Generic;
using MackySoft.Yggdrasil.Definitions.Nodes;
using MackySoft.Yggdrasil.Definitions.Values;
using MackySoft.Yggdrasil.Diagnostics;
using MackySoft.Yggdrasil.Execution;
using MackySoft.Yggdrasil.Identifiers;
using MackySoft.Yggdrasil.Tasks;
using Xunit;

namespace MackySoft.Yggdrasil.Tests;

public sealed class EditingTypedDocumentContractTests
{
    [Fact]
    public void Typed_task_operations_share_the_document_node_history_notifications_and_removal_rules ()
    {
        var document = BehaviorTreeDocument<List<string>>.Create();
        BehaviorNode<List<string>> node = document.AddTask(NodeKind.Action, Select<RecordText, string>(), new BehaviorNodePosition(4, 5));
        BehaviorTaskNode<List<string>, string> typed = document.GetTaskNode<string>(node.Id);
        int changes = 0;
        document.Changed += _ => changes++;

        typed.SetArguments("typed value");

        Assert.Same(node, typed.Node);
        Assert.Equal("typed value", typed.GetArguments());
        Assert.True(typed.HasArguments);
        Assert.Equal(1, changes);
        Assert.True(document.TryUndo());
        Assert.False(typed.HasArguments);
        Assert.Throws<InvalidOperationException>(typed.GetArguments);
        Assert.True(document.TryRedo());
        Assert.Equal("typed value", typed.GetArguments());

        typed.ClearArguments();
        document.Remove(node.Id);

        Assert.Throws<InvalidOperationException>(() => typed.SetArguments("removed"));
        Assert.Throws<InvalidOperationException>(typed.GetArguments);
    }

    [Fact]
    public void External_snapshot_reconstructs_incomplete_document_content_and_rejects_broken_references ()
    {
        NodeId rootId = new(Guid.NewGuid());
        NodeId actionId = new(Guid.NewGuid());
        BehaviorTaskContract<List<string>> contract = Select<RecordText, string>();
        BehaviorNodeSnapshot<List<string>> root = Require(BehaviorNodeSnapshot<List<string>>.Create(
            rootId, NodeKind.Sequence, null, null, new BehaviorNodePosition(1, 2), [actionId]));
        BehaviorNodeSnapshot<List<string>> incompleteAction = Require(BehaviorNodeSnapshot<List<string>>.Create(
            actionId, NodeKind.Action, contract, null, new BehaviorNodePosition(3, 4), []));
        BehaviorTreeId treeId = new(Guid.NewGuid());

        BehaviorTreeDocumentSnapshot<List<string>> snapshot = Require(BehaviorTreeDocumentSnapshot<List<string>>.Create(
            treeId, rootId, 7, [root, incompleteAction]));
        BehaviorTreeDocument<List<string>> document = BehaviorTreeDocument<List<string>>.Open(snapshot);

        Assert.Equal(treeId, document.TreeId);
        Assert.Equal(new BehaviorNodePosition(3, 4), document.GetNode(actionId).Position);
        Assert.Equal(actionId, document.GetNode(rootId).GetChild(0).Id);
        Assert.False(snapshot.GetDefinition().IsSuccess);
        Assert.False(document.GetTaskNode<string>(actionId).HasArguments);

        BehaviorNodeSnapshot<List<string>> brokenRoot = Require(BehaviorNodeSnapshot<List<string>>.Create(
            rootId, NodeKind.Sequence, null, null, new BehaviorNodePosition(1, 2), [new NodeId(Guid.NewGuid())]));

        Assert.False(BehaviorTreeDocumentSnapshot<List<string>>.Create(treeId, rootId, 7, [brokenRoot]).IsSuccess);
    }

    [Fact]
    public void External_reconstruction_rejects_cycles_shared_children_and_wrong_task_argument_types ()
    {
        BehaviorTreeId treeId = new(Guid.NewGuid());
        NodeId first = new(Guid.NewGuid());
        NodeId second = new(Guid.NewGuid());
        BehaviorNodeSnapshot<List<string>> cycleFirst = Require(BehaviorNodeSnapshot<List<string>>.Create(
            first, NodeKind.Sequence, null, null, new BehaviorNodePosition(1, 1), [second]));
        BehaviorNodeSnapshot<List<string>> cycleSecond = Require(BehaviorNodeSnapshot<List<string>>.Create(
            second, NodeKind.Sequence, null, null, new BehaviorNodePosition(2, 2), [first]));

        Assert.False(BehaviorTreeDocumentSnapshot<List<string>>.Create(treeId, first, 0, [cycleFirst, cycleSecond]).IsSuccess);

        NodeId otherParent = new(Guid.NewGuid());
        NodeId child = new(Guid.NewGuid());
        BehaviorNodeSnapshot<List<string>> firstParent = Require(BehaviorNodeSnapshot<List<string>>.Create(
            first, NodeKind.Sequence, null, null, new BehaviorNodePosition(1, 1), [child]));
        BehaviorNodeSnapshot<List<string>> secondParent = Require(BehaviorNodeSnapshot<List<string>>.Create(
            otherParent, NodeKind.Sequence, null, null, new BehaviorNodePosition(2, 2), [child]));
        BehaviorNodeSnapshot<List<string>> sharedChild = Require(BehaviorNodeSnapshot<List<string>>.Create(
            child, NodeKind.Action, Select<RecordText, string>(), null, new BehaviorNodePosition(3, 3), []));

        Assert.False(BehaviorTreeDocumentSnapshot<List<string>>.Create(treeId, null, 0, [firstParent, secondParent, sharedChild]).IsSuccess);
        Assert.False(BehaviorNodeSnapshot<List<string>>.Create(
            child, NodeKind.Action, Select<RecordText, string>(), BehaviorFixedArguments.Create(42), new BehaviorNodePosition(3, 3), []).IsSuccess);
    }

    [Fact]
    public void Externally_reconstructed_maximum_change_number_accepts_a_final_change_and_then_preserves_the_document ()
    {
        BehaviorTreeId treeId = new(Guid.NewGuid());
        NodeId rootId = new(Guid.NewGuid());
        BehaviorNodeSnapshot<List<string>> root = Require(BehaviorNodeSnapshot<List<string>>.Create(
            rootId, NodeKind.Sequence, null, null, new BehaviorNodePosition(1, 2), []));
        BehaviorTreeDocumentSnapshot<List<string>> input = Require(BehaviorTreeDocumentSnapshot<List<string>>.Create(
            treeId, rootId, long.MaxValue - 1, [root]));
        BehaviorTreeDocument<List<string>> document = BehaviorTreeDocument<List<string>>.Open(input);
        int notifications = 0;
        document.Changed += _ => notifications++;

        document.SetPosition(rootId, new BehaviorNodePosition(3, 4));

        Assert.Equal(long.MaxValue, document.ChangeNumber);
        Assert.Equal(1, notifications);
        Assert.Throws<InvalidOperationException>(() => document.SetPosition(rootId, new BehaviorNodePosition(5, 6)));
        Assert.False(document.TryUndo());
        Assert.Equal(new BehaviorNodePosition(3, 4), document.GetNode(rootId).Position);
        Assert.Equal(1, notifications);

        BehaviorTreeDocumentSnapshot<List<string>> captured = document.CaptureSnapshot();
        BehaviorTreeDocument<List<string>> reopened = BehaviorTreeDocument<List<string>>.Open(captured);
        Assert.Equal(long.MaxValue, captured.ChangeNumber);
        Assert.Equal(new BehaviorNodePosition(3, 4), reopened.GetNode(rootId).Position);
    }

    private static BehaviorTaskContract<List<string>> Select<TTask, TArgs> ()
        => Require(BehaviorTaskContracts<List<string>>.Select(typeof(TTask), BehaviorTaskKind.Action, typeof(TArgs)));

    private static T Require<T> (BehaviorResult<T> result)
    {
        Assert.True(result.IsSuccess, string.Join(" | ", result.Diagnostics));
        return result.Value!;
    }

    private sealed class RecordText : IBehaviorAction<List<string>, string>
    {
        public BehaviorStatus Tick (in BehaviorTaskContext<List<string>> taskContext, in string value) => BehaviorStatus.Success;
    }
}
