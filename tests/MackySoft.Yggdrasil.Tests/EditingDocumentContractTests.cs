using System;
using System.Collections.Generic;
using MackySoft.Yggdrasil.Definitions;
using MackySoft.Yggdrasil.Definitions.Nodes;
using MackySoft.Yggdrasil.Execution;
using MackySoft.Yggdrasil.Identifiers;
using MackySoft.Yggdrasil.Runtime;
using MackySoft.Yggdrasil.Tasks;
using Xunit;

namespace MackySoft.Yggdrasil.Tests;

public sealed class EditingDocumentContractTests
{
    [Fact]
    public void Snapshots_of_empty_and_incomplete_documents_can_be_opened_without_becoming_executable ()
    {
        var empty = BehaviorTreeDocument<List<string>>.Create();
        var emptySnapshot = empty.CaptureSnapshot();

        Assert.Empty(emptySnapshot.Nodes);
        Assert.Null(emptySnapshot.RootId);
        Assert.False(emptySnapshot.GetDefinition().IsSuccess);
        Assert.Empty(BehaviorTreeDocument<List<string>>.Open(emptySnapshot).Nodes);

        var document = BehaviorTreeDocument<List<string>>.Create();
        var root = document.AddComposite(NodeKind.Sequence, new BehaviorNodePosition(1, 2));
        var disconnected = document.AddComposite(NodeKind.ReactiveSelector, new BehaviorNodePosition(3, 4));
        var missingArguments = document.AddTask(NodeKind.Action, Select<RecordInt, int>(), new BehaviorNodePosition(5, 6));
        object? nullArgument = null;
        var suppliedNull = document.AddTask(NodeKind.Action, Select<RecordText, string>(), nullArgument, new BehaviorNodePosition(7, 8)).GetValueOrThrow();
        document.SetRoot(root.Id).GetValueOrThrow();
        document.Connect(root.Id, missingArguments.Id, 0).GetValueOrThrow();

        var snapshot = document.CaptureSnapshot();
        var restored = BehaviorTreeDocument<List<string>>.Open(snapshot);

        Assert.False(snapshot.GetDefinition().IsSuccess);
        Assert.Equal(root.Id, restored.RootId);
        Assert.Equal(new BehaviorNodePosition(1, 2), restored.GetNode(root.Id).Position);
        Assert.Equal(missingArguments.Id, restored.GetNode(root.Id).GetChild(0).Id);
        Assert.Equal(disconnected.Id, restored.GetNode(disconnected.Id).Id);
        Assert.Null(restored.GetNode(missingArguments.Id).Arguments);
        Assert.Equal(typeof(string), restored.GetNode(suppliedNull.Id).Arguments!.ValueType);
        Assert.Null(restored.GetNode(suppliedNull.Id).Arguments!.GetValue());
    }

    [Fact]
    public void Completed_snapshot_is_fixed_and_only_it_produces_a_definition_that_runs_in_document_order ()
    {
        var document = CreateCompletedDocument(out BehaviorNode<List<string>> first, out BehaviorNode<List<string>> second);
        var snapshot = document.CaptureSnapshot();
        var definition = snapshot.GetDefinition().GetValueOrThrow();

        Assert.Same(definition, snapshot.GetDefinition().GetValueOrThrow());
        Assert.Equal(["first", "second"], Tick(definition));

        document.SetPosition(first.Id, new BehaviorNodePosition(90, 91));
        document.SetArguments(second.Id, "changed").GetValueOrThrow();
        var later = document.CaptureSnapshot().GetDefinition().GetValueOrThrow();

        Assert.Equal(new BehaviorNodePosition(10, 0), Find(snapshot, first.Id).Position);
        Assert.Equal("second", Find(snapshot, second.Id).Arguments!.GetValue());
        Assert.Equal(["first", "second"], Tick(snapshot.GetDefinition().GetValueOrThrow()));
        Assert.Equal(["first", "changed"], Tick(later));
    }

    [Fact]
    public void Snapshot_saves_preserve_definition_identity_for_layout_and_establish_parent_and_task_stamps_for_execution_changes ()
    {
        var document = CreateCompletedDocument(out BehaviorNode<List<string>> first, out BehaviorNode<List<string>> second);
        var baseline = document.CaptureSnapshot().GetDefinition().GetValueOrThrow();

        document.SetPosition(first.Id, new BehaviorNodePosition(100, 200));
        var layoutOnly = document.CaptureSnapshot().GetDefinition().GetValueOrThrow();
        document.SetArguments(second.Id, "updated").GetValueOrThrow();
        var settingsChanged = document.CaptureSnapshot().GetDefinition().GetValueOrThrow();

        Assert.Same(baseline, layoutOnly);
        Assert.Equal(baseline.RevisionId, layoutOnly.RevisionId);
        Assert.Equal(baseline.RevisionId, settingsChanged.ParentRevisionId);
        Assert.NotEqual(baseline.RevisionId, settingsChanged.RevisionId);
        Assert.Equal(baseline.GetNode(first.Id).TaskConfigurationRevisionId, settingsChanged.GetNode(first.Id).TaskConfigurationRevisionId);
        Assert.NotEqual(baseline.GetNode(second.Id).TaskConfigurationRevisionId, settingsChanged.GetNode(second.Id).TaskConfigurationRevisionId);

        Assert.True(document.TryBeginNodeMove(second, out NodeMoveHandle move));
        Assert.True(document.TryUpdateNodeMove(move, second.Position, document.GetNode(first.Id).Parent!.Id, 0));
        Assert.True(document.TryCommitNodeMove(move));
        var structureChanged = document.CaptureSnapshot().GetDefinition().GetValueOrThrow();

        Assert.Equal(settingsChanged.RevisionId, structureChanged.ParentRevisionId);
        Assert.Equal(settingsChanged.GetNode(first.Id).TaskConfigurationRevisionId, structureChanged.GetNode(first.Id).TaskConfigurationRevisionId);
        Assert.Equal(settingsChanged.GetNode(second.Id).TaskConfigurationRevisionId, structureChanged.GetNode(second.Id).TaskConfigurationRevisionId);

        document.ClearArguments(second.Id);
        Assert.False(document.CaptureSnapshot().GetDefinition().IsSuccess);
        document.SetArguments(second.Id, "restored").GetValueOrThrow();
        var afterIncompleteSave = document.CaptureSnapshot().GetDefinition().GetValueOrThrow();

        Assert.Equal(structureChanged.RevisionId, afterIncompleteSave.ParentRevisionId);
    }

    [Fact]
    public void Reopening_an_incomplete_snapshot_keeps_its_last_successful_definition_as_the_next_save_parent ()
    {
        var source = CreateCompletedDocument(out BehaviorNode<List<string>> first, out BehaviorNode<List<string>> second);
        var baseline = source.CaptureSnapshot().GetDefinition().GetValueOrThrow();
        var editing = BehaviorTreeDocument<List<string>>.Open(baseline);

        editing.ClearArguments(second.Id);
        var incomplete = editing.CaptureSnapshot();
        var reopened = BehaviorTreeDocument<List<string>>.Open(incomplete);
        reopened.SetArguments(second.Id, "recovered").GetValueOrThrow();
        var recovered = reopened.CaptureSnapshot().GetDefinition().GetValueOrThrow();

        Assert.False(incomplete.GetDefinition().IsSuccess);
        Assert.Equal(baseline.RevisionId, recovered.ParentRevisionId);
        Assert.Equal(baseline.GetNode(first.Id).TaskConfigurationRevisionId, recovered.GetNode(first.Id).TaskConfigurationRevisionId);
        Assert.NotEqual(baseline.GetNode(second.Id).TaskConfigurationRevisionId, recovered.GetNode(second.Id).TaskConfigurationRevisionId);
    }

    [Fact]
    public void Document_node_references_stay_current_through_edits_moves_history_and_snapshot_capture ()
    {
        var document = CreateCompletedDocument(out BehaviorNode<List<string>> first, out BehaviorNode<List<string>> second);
        var root = first.Parent!;

        document.SetPosition(first.Id, new BehaviorNodePosition(30, 40));
        document.SetArguments(second.Id, "edited").GetValueOrThrow();
        Assert.True(document.TryBeginNodeMove(second, out NodeMoveHandle cancelled));
        Assert.True(document.TryUpdateNodeMove(cancelled, new BehaviorNodePosition(50, 60), root.Id, 0));
        Assert.True(document.TryCancelNodeMove(cancelled));
        Assert.True(document.TryBeginNodeMove(second, out NodeMoveHandle committed));
        Assert.True(document.TryUpdateNodeMove(committed, new BehaviorNodePosition(70, 80), root.Id, 0));
        Assert.True(document.TryCommitNodeMove(committed));
        Assert.True(document.TryUndo());
        Assert.True(document.TryUndo());
        Assert.Equal("second", second.Arguments!.GetValue());
        Assert.True(document.TryRedo());
        Assert.Equal("edited", second.Arguments!.GetValue());
        Assert.True(document.TryRedo());
        document.CaptureSnapshot();

        Assert.Same(root, document.GetNode(root.Id));
        Assert.Same(first, document.GetNode(first.Id));
        Assert.Same(second, document.GetNode(second.Id));
        Assert.Same(second, root.GetChild(0));
        Assert.Equal("edited", second.Arguments!.GetValue());
        Assert.Equal(new BehaviorNodePosition(70, 80), second.Position);
    }

    [Fact]
    public void Move_is_one_undoable_operation_and_cancel_noop_or_rejection_do_not_discard_redo ()
    {
        var document = CreateCompletedDocument(out BehaviorNode<List<string>> first, out BehaviorNode<List<string>> second);
        var root = first.Parent!;

        Assert.True(document.TryBeginNodeMove(second, out NodeMoveHandle drag));
        Assert.True(document.TryUpdateNodeMove(drag, new BehaviorNodePosition(21, 22), root.Id, 0));
        Assert.True(document.TryUpdateNodeMove(drag, new BehaviorNodePosition(23, 24), root.Id, 0));
        Assert.True(document.TryCommitNodeMove(drag));
        Assert.Same(second, root.GetChild(0));
        Assert.True(document.TryUndo());
        Assert.Same(first, root.GetChild(0));
        Assert.True(document.CanRedo);

        Assert.True(document.TryBeginNodeMove(first, out NodeMoveHandle cancelled));
        Assert.True(document.TryUpdateNodeMove(cancelled, new BehaviorNodePosition(31, 32), root.Id, 1));
        Assert.True(document.TryCancelNodeMove(cancelled));
        Assert.True(document.CanRedo);
        Assert.True(document.TryBeginNodeMove(first, out NodeMoveHandle noChange));
        Assert.True(document.TryCommitNodeMove(noChange));
        Assert.True(document.CanRedo);
        Assert.True(document.TryBeginNodeMove(first, out NodeMoveHandle rejected));
        Assert.False(document.TryUpdateNodeMove(rejected, first.Position, root.Id, -1));
        Assert.True(document.TryCancelNodeMove(rejected));
        Assert.True(document.CanRedo);
        Assert.True(document.TryRedo());

        document.SetPosition(first.Id, new BehaviorNodePosition(41, 42));
        Assert.False(document.CanRedo);
    }

    [Fact]
    public void Move_history_discards_only_the_oldest_operation_when_capacity_is_exceeded ()
    {
        var definition = CreateCompletedDocument(out _, out _).CaptureSnapshot().GetDefinition().GetValueOrThrow();
        var document = BehaviorTreeDocument<List<string>>.Open(definition, historyCapacity: 2);
        var first = document.GetNode(definition.Root.Children[0].Id);

        Move(document, first, new BehaviorNodePosition(1, 1));
        Move(document, first, new BehaviorNodePosition(2, 2));
        Move(document, first, new BehaviorNodePosition(3, 3));

        Assert.True(document.TryUndo());
        Assert.Equal(new BehaviorNodePosition(2, 2), first.Position);
        Assert.True(document.TryUndo());
        Assert.Equal(new BehaviorNodePosition(1, 1), first.Position);
        Assert.False(document.TryUndo());
    }

    [Fact]
    public void Invalid_move_inputs_and_handles_leave_the_document_at_its_last_valid_state ()
    {
        var document = BehaviorTreeDocument<List<string>>.Create();
        var root = document.AddComposite(NodeKind.Sequence, new BehaviorNodePosition(0, 0));
        var branch = document.AddComposite(NodeKind.Sequence, new BehaviorNodePosition(1, 1));
        var nested = document.AddComposite(NodeKind.Sequence, new BehaviorNodePosition(2, 2));
        var leaf = document.AddTask(NodeKind.Action, Select<RecordText, string>(), "leaf", new BehaviorNodePosition(3, 3)).GetValueOrThrow();
        var extra = document.AddTask(NodeKind.Action, Select<RecordText, string>(), "extra", new BehaviorNodePosition(4, 4)).GetValueOrThrow();
        document.SetRoot(root.Id).GetValueOrThrow();
        document.Connect(root.Id, branch.Id, 0).GetValueOrThrow();
        document.Connect(branch.Id, nested.Id, 0).GetValueOrThrow();
        document.Connect(nested.Id, leaf.Id, 0).GetValueOrThrow();
        bool canUndoBeforeInvalidMoves = document.CanUndo;

        Assert.True(document.TryBeginNodeMove(branch, out NodeMoveHandle handle));
        Assert.False(document.TryUpdateNodeMove(handle, branch.Position, nested.Id, 0));
        Assert.False(document.TryUpdateNodeMove(handle, branch.Position, leaf.Id, 0));
        Assert.False(document.TryUpdateNodeMove(handle, branch.Position, root.Id, -1));
        Assert.False(document.TryBeginNodeMove(extra, out _));
        Assert.Same(root, branch.Parent);
        Assert.Same(nested, branch.GetChild(0));
        Assert.True(document.TryCancelNodeMove(handle));
        Assert.False(document.HasActiveMove);

        var other = BehaviorTreeDocument<List<string>>.Create();
        Assert.False(other.TryBeginNodeMove(branch, out _));
        Assert.False(document.TryUpdateNodeMove(default, branch.Position, root.Id, 0));
        Assert.True(document.TryBeginNodeMove(branch, out NodeMoveHandle stale));
        Assert.True(document.TryCancelNodeMove(stale));
        Assert.False(document.TryCommitNodeMove(stale));
        Assert.Same(root, branch.Parent);
        Assert.Same(nested, branch.GetChild(0));
        Assert.Equal(canUndoBeforeInvalidMoves, document.CanUndo);
    }

    [Fact]
    public void Change_observers_see_final_state_reject_reentry_and_do_not_leave_moves_active_when_they_throw ()
    {
        var document = CreateCompletedDocument(out BehaviorNode<List<string>> first, out _);
        var root = first.Parent!;
        bool observedFinalState = false;
        bool reentryRejected = false;
        document.Changed += change =>
        {
            if (change.Kind != BehaviorDocumentChangeKind.Move || !change.HistoryChanged)
            {
                return;
            }
            observedFinalState = ReferenceEquals(document.GetNode(first.Id), first) && first.Position == new BehaviorNodePosition(55, 56);
            reentryRejected = Record.Exception(document.CaptureSnapshot) is InvalidOperationException && !document.TryUndo();
        };

        Assert.True(document.TryBeginNodeMove(first, out NodeMoveHandle move));
        Assert.True(document.TryUpdateNodeMove(move, new BehaviorNodePosition(55, 56), root.Id, 0));
        Assert.True(document.TryCommitNodeMove(move));
        Assert.True(observedFinalState);
        Assert.True(reentryRejected);

        document.Changed += change =>
        {
            if (change.HistoryChanged)
            {
                throw new InvalidOperationException("observer failure");
            }
        };
        Assert.True(document.TryBeginNodeMove(first, out NodeMoveHandle throwingMove));
        Assert.True(document.TryUpdateNodeMove(throwingMove, new BehaviorNodePosition(57, 58), root.Id, 0));
        Assert.Throws<InvalidOperationException>(() => document.TryCommitNodeMove(throwingMove));
        Assert.False(document.HasActiveMove);
        Assert.True(document.TryBeginNodeMove(first, out NodeMoveHandle next));
        Assert.True(document.TryCancelNodeMove(next));
    }

    [Fact]
    public void Prepared_move_operations_allocate_no_library_managed_memory_in_release ()
    {
        var document = CreateMoveReadyDocument(out BehaviorNode<List<string>> node, out BehaviorNode<List<string>> firstParent, out BehaviorNode<List<string>> secondParent);
        document.Changed += IgnoreChange;

        Assert.Equal(0, Measure(() => RunMoveUndoRedo(document, node, firstParent, secondParent)));
        Assert.Equal(0, Measure(() => RunMoveCancel(document, node, firstParent, secondParent)));
        Assert.Equal(0, Measure(() => RunHistoryOverflow(document, node, firstParent)));
        Assert.Equal(0, Measure(() => RunRejectedAndStaleHandles(document, node, firstParent)));
    }

    [Fact]
    public void Document_uses_the_selected_declared_argument_type_and_never_constructs_tasks_before_runner_creation ()
    {
        CountingAction.Reset();
        var contracts = BehaviorTaskContracts<List<string>>.GetContracts(typeof(CountingAction));
        var counting = BehaviorTaskContracts<List<string>>.Select(typeof(CountingAction), BehaviorTaskKind.Action).GetValueOrThrow();
        var animal = Select<RecordAnimal, IAnimal>();
        var document = BehaviorTreeDocument<List<string>>.Create();
        object value = new Dog("dog");
        var animalNode = document.AddTask(NodeKind.Action, animal, value, new BehaviorNodePosition(0, 0)).GetValueOrThrow();
        var countingNode = document.AddTask(NodeKind.Action, counting, new BehaviorNodePosition(1, 0));
        var root = document.AddComposite(NodeKind.Sequence, new BehaviorNodePosition(2, 0));
        document.SetRoot(root.Id).GetValueOrThrow();
        document.Connect(root.Id, animalNode.Id, 0).GetValueOrThrow();
        document.Connect(root.Id, countingNode.Id, 1).GetValueOrThrow();
        var snapshot = document.CaptureSnapshot();
        BehaviorTreeDocument<List<string>>.Open(snapshot);

        Assert.NotEmpty(contracts);
        Assert.Equal(0, CountingAction.Created);
        Assert.Equal(typeof(IAnimal), animalNode.Arguments!.ValueType);
        Assert.Equal(["dog"], Tick(snapshot.GetDefinition().GetValueOrThrow()));
        Assert.Equal(1, CountingAction.Created);
    }

    private static BehaviorTreeDocument<List<string>> CreateCompletedDocument (out BehaviorNode<List<string>> first, out BehaviorNode<List<string>> second)
    {
        var document = BehaviorTreeDocument<List<string>>.Create();
        var root = document.AddComposite(NodeKind.Sequence, new BehaviorNodePosition(0, 0));
        first = document.AddTask(NodeKind.Action, Select<RecordText, string>(), "first", new BehaviorNodePosition(10, 0)).GetValueOrThrow();
        second = document.AddTask(NodeKind.Action, Select<RecordText, string>(), "second", new BehaviorNodePosition(20, 0)).GetValueOrThrow();
        document.SetRoot(root.Id).GetValueOrThrow();
        document.Connect(root.Id, first.Id, 0).GetValueOrThrow();
        document.Connect(root.Id, second.Id, 1).GetValueOrThrow();
        return document;
    }

    private static BehaviorTreeDocument<List<string>> CreateMoveReadyDocument (out BehaviorNode<List<string>> node, out BehaviorNode<List<string>> firstParent, out BehaviorNode<List<string>> secondParent)
    {
        var document = BehaviorTreeDocument<List<string>>.Create(historyCapacity: 4);
        var root = document.AddComposite(NodeKind.Sequence, new BehaviorNodePosition(0, 0));
        firstParent = document.AddComposite(NodeKind.Sequence, new BehaviorNodePosition(1, 0));
        secondParent = document.AddComposite(NodeKind.Sequence, new BehaviorNodePosition(2, 0));
        node = document.AddTask(NodeKind.Action, Select<RecordText, string>(), "node", new BehaviorNodePosition(3, 0)).GetValueOrThrow();
        document.SetRoot(root.Id).GetValueOrThrow();
        document.Connect(root.Id, firstParent.Id, 0).GetValueOrThrow();
        document.Connect(root.Id, secondParent.Id, 1).GetValueOrThrow();
        document.Connect(firstParent.Id, node.Id, 0).GetValueOrThrow();
        return document;
    }

    private static void Move (BehaviorTreeDocument<List<string>> document, BehaviorNode<List<string>> node, BehaviorNodePosition position)
    {
        Assert.True(document.TryBeginNodeMove(node, out NodeMoveHandle handle));
        Assert.True(document.TryUpdateNodeMove(handle, position, node.Parent?.Id, 0));
        Assert.True(document.TryCommitNodeMove(handle));
    }

    private static void RunMoveUndoRedo (BehaviorTreeDocument<List<string>> document, BehaviorNode<List<string>> node, BehaviorNode<List<string>> firstParent, BehaviorNode<List<string>> secondParent)
    {
        BehaviorNode<List<string>> startParent = node.Parent!;
        BehaviorNode<List<string>> targetParent = ReferenceEquals(startParent, firstParent) ? secondParent : firstParent;
        BehaviorNodePosition startPosition = node.Position;
        bool succeeded = document.TryBeginNodeMove(node, out NodeMoveHandle handle);
        for (int i = 0; i < 128; i++)
        {
            succeeded &= document.TryUpdateNodeMove(handle, new BehaviorNodePosition(100 + i, 200 + i), targetParent.Id, 0);
        }
        succeeded &= document.TryCommitNodeMove(handle);
        succeeded &= ReferenceEquals(node.Parent, targetParent) && node.Position == new BehaviorNodePosition(227, 327);
        succeeded &= document.TryUndo();
        succeeded &= ReferenceEquals(node.Parent, startParent) && node.Position == startPosition;
        succeeded &= document.TryRedo();
        succeeded &= ReferenceEquals(node.Parent, targetParent) && node.Position == new BehaviorNodePosition(227, 327);
        if (!succeeded)
        {
            throw new InvalidOperationException();
        }
    }

    private static void RunMoveCancel (BehaviorTreeDocument<List<string>> document, BehaviorNode<List<string>> node, BehaviorNode<List<string>> firstParent, BehaviorNode<List<string>> secondParent)
    {
        BehaviorNode<List<string>> startParent = node.Parent!;
        BehaviorNode<List<string>> targetParent = ReferenceEquals(startParent, firstParent) ? secondParent : firstParent;
        BehaviorNodePosition startPosition = node.Position;
        bool succeeded = document.TryBeginNodeMove(node, out NodeMoveHandle handle);
        succeeded &= document.TryUpdateNodeMove(handle, new BehaviorNodePosition(12, 12), targetParent.Id, 0);
        succeeded &= document.TryCancelNodeMove(handle);
        succeeded &= ReferenceEquals(node.Parent, startParent) && node.Position == startPosition;
        if (!succeeded)
        {
            throw new InvalidOperationException();
        }
    }

    private static void RunHistoryOverflow (BehaviorTreeDocument<List<string>> document, BehaviorNode<List<string>> node, BehaviorNode<List<string>> parent)
    {
        bool succeeded = document.TryBeginNodeMove(node, out NodeMoveHandle first);
        succeeded &= document.TryUpdateNodeMove(first, new BehaviorNodePosition(13, 13), parent.Id, 0);
        succeeded &= document.TryCommitNodeMove(first);
        succeeded &= document.TryBeginNodeMove(node, out NodeMoveHandle second);
        succeeded &= document.TryUpdateNodeMove(second, new BehaviorNodePosition(14, 14), parent.Id, 0);
        succeeded &= document.TryCommitNodeMove(second);
        succeeded &= document.TryBeginNodeMove(node, out NodeMoveHandle third);
        succeeded &= document.TryUpdateNodeMove(third, new BehaviorNodePosition(15, 15), parent.Id, 0);
        succeeded &= document.TryCommitNodeMove(third);
        if (!succeeded)
        {
            throw new InvalidOperationException();
        }
    }

    private static void RunRejectedAndStaleHandles (BehaviorTreeDocument<List<string>> document, BehaviorNode<List<string>> node, BehaviorNode<List<string>> parent)
    {
        bool succeeded = document.TryBeginNodeMove(node, out NodeMoveHandle handle);
        succeeded &= !document.TryUpdateNodeMove(default, node.Position, parent.Id, 0);
        succeeded &= !document.TryUpdateNodeMove(handle, node.Position, parent.Id, -1);
        succeeded &= document.TryCancelNodeMove(handle);
        succeeded &= !document.TryCommitNodeMove(handle);
        if (!succeeded)
        {
            throw new InvalidOperationException();
        }
    }

    private static long Measure (Action action)
    {
        action();
        long before = GC.GetAllocatedBytesForCurrentThread();
        action();
        return GC.GetAllocatedBytesForCurrentThread() - before;
    }

    private static BehaviorTaskContract<List<string>> Select<TTask, TArguments> ()
        => BehaviorTaskContracts<List<string>>.Select(typeof(TTask), BehaviorTaskKind.Action, typeof(TArguments)).GetValueOrThrow();

    private static BehaviorNodeSnapshot<List<string>> Find (BehaviorTreeDocumentSnapshot<List<string>> snapshot, NodeId id)
    {
        foreach (BehaviorNodeSnapshot<List<string>> node in snapshot.Nodes)
        {
            if (node.Id == id)
            {
                return node;
            }
        }
        throw new InvalidOperationException("The snapshot did not include its document node.");
    }

    private static List<string> Tick (BehaviorTreeDefinition<List<string>> definition)
    {
        using var runner = definition.Compile().CreateRunner();
        List<string> result = [];
        Assert.Equal(BehaviorStatus.Success, runner.Tick(result));
        return result;
    }

    private static void IgnoreChange (BehaviorDocumentChange<List<string>> change)
    {
    }

    private sealed class RecordText : IBehaviorAction<List<string>, string>
    {
        public BehaviorStatus Tick (in BehaviorTaskContext<List<string>> taskContext, in string value)
        {
            taskContext.Context.Add(value);
            return BehaviorStatus.Success;
        }
    }

    private sealed class RecordInt : IBehaviorAction<List<string>, int>
    {
        public BehaviorStatus Tick (in BehaviorTaskContext<List<string>> taskContext, in int value)
        {
            taskContext.Context.Add(value.ToString());
            return BehaviorStatus.Success;
        }
    }

    private interface IAnimal
    {
        string Name { get; }
    }

    private sealed class Dog : IAnimal
    {
        public Dog (string name) => Name = name;
        public string Name { get; }
    }

    private sealed class RecordAnimal : IBehaviorAction<List<string>, IAnimal>
    {
        public BehaviorStatus Tick (in BehaviorTaskContext<List<string>> taskContext, in IAnimal value)
        {
            taskContext.Context.Add(value.Name);
            return BehaviorStatus.Success;
        }
    }

    private sealed class CountingAction : IBehaviorAction<List<string>>
    {
        public static int Created { get; private set; }
        public CountingAction () => Created++;
        public static void Reset () => Created = 0;
        public BehaviorStatus Tick (in BehaviorTaskContext<List<string>> taskContext) => BehaviorStatus.Success;
    }
}

internal static class EditingDocumentBehaviorResultExtensions
{
    internal static void GetValueOrThrow (this MackySoft.Yggdrasil.Diagnostics.BehaviorResult result)
        => Assert.True(result.IsSuccess, string.Join(" | ", result.Diagnostics));
}
