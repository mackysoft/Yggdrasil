using System;
using System.Collections.Generic;
using MackySoft.Yggdrasil.Definitions;
using MackySoft.Yggdrasil.Execution;
using MackySoft.Yggdrasil.Identifiers;
using MackySoft.Yggdrasil.Runtime;
using MackySoft.Yggdrasil.Tasks;
using Xunit;

namespace MackySoft.Yggdrasil.Tests;

public sealed class EditingAndLineageContractTests
{
    [Fact]
    public void Escaped_nested_and_edit_builders_and_editor_cannot_change_published_definitions ()
    {
        BehaviorTreeBuilder<List<int>>? nested = null;
        var original = BehaviorTree.Define<List<int>>(tree => tree.Sequence(children => children.Sequence(branch =>
        {
            nested = branch;
            branch.Action<RecordValue, int>(1);
        })));
        BehaviorTreeEditor<List<int>>? escapedEditor = null;
        BehaviorTreeBuilder<List<int>>? editBuilder = null;
        var edited = original.Edit(editor =>
        {
            escapedEditor = editor;
            editor.Insert(original.Root.Id, 1, tree =>
            {
                editBuilder = tree;
                tree.Action<RecordValue, int>(2);
            });
        });

        Assert.Throws<InvalidOperationException>(() => nested!.Action<RecordValue, int>(3));
        Assert.Throws<InvalidOperationException>(() => editBuilder!.Action<RecordValue, int>(4));
        Assert.Throws<InvalidOperationException>(() => escapedEditor!.Remove(original.Root.Children[0].Id));
        Assert.Equal([1], Tick(original));
        Assert.Equal([1, 2], Tick(edited));
    }

    [Fact]
    public void Failed_edit_does_not_publish_staged_structure_or_alter_history ()
    {
        var original = CreateDefinition(1);
        BehaviorTreeHistory<List<int>> history = new(original);
        var changed = history.Edit(editor => editor.SetArguments(original.Root.Id, 2));
        Assert.True(history.TryUndo());

        InvalidOperationException failed = Assert.Throws<InvalidOperationException>(() => history.Edit(editor =>
        {
            editor.Replace(original.Root.Id, tree => tree.Action<RecordValue, int>(3));
            ThrowEdit();
        }));

        Assert.Equal("reject edit", failed.Message);
        Assert.Contains(nameof(ThrowEdit), failed.StackTrace);
        Assert.Equal(original.RevisionId, history.Current.RevisionId);
        Assert.False(history.CanUndo);
        Assert.True(history.CanRedo);
        Assert.Equal([1], Tick(history.Current));
        Assert.True(history.TryRedo());
        Assert.Equal(changed.RevisionId, history.Current.RevisionId);
        Assert.True(history.TryUndo());
        var branched = history.Edit(editor => editor.SetArguments(original.Root.Id, 4));
        Assert.False(history.CanRedo);
        Assert.Equal([4], Tick(branched));
    }

    [Fact]
    public void Independent_edits_issue_distinct_revisions_and_task_setting_stamps ()
    {
        var original = CreateDefinition(1);
        var first = original.Edit(editor => editor.SetArguments(original.Root.Id, 2));
        var second = original.Edit(editor => editor.SetArguments(original.Root.Id, 3));

        Assert.Equal(original.TreeId, first.TreeId);
        Assert.Equal(original.TreeId, second.TreeId);
        Assert.Equal(original.RevisionId, first.ParentRevisionId);
        Assert.Equal(original.RevisionId, second.ParentRevisionId);
        Assert.Equal(original.Root.Id, first.Root.Id);
        Assert.Equal(original.Root.Id, second.Root.Id);
        Assert.NotEqual(first.RevisionId, second.RevisionId);
        Assert.NotEqual(first.Root.TaskConfigurationRevisionId, second.Root.TaskConfigurationRevisionId);
        Assert.Equal(first.RevisionId, first.Root.TaskConfigurationRevisionId);
        Assert.Equal(second.RevisionId, second.Root.TaskConfigurationRevisionId);
        Assert.Equal(first.RevisionId, first.Compile().RevisionId);
        Assert.Equal(first.RevisionId, first.Compile().RevisionId);
        Assert.Equal([1], Tick(original));
        Assert.Equal([2], Tick(first));
        Assert.Equal([3], Tick(second));
    }

    [Fact]
    public void Move_uses_the_destination_index_after_removal_and_preserves_the_task_identity ()
    {
        NodeId moved = default;
        var original = BehaviorTree.Define<List<int>>(tree => tree.Sequence(children =>
        {
            moved = children.Action<RecordValue, int>(1);
            children.Action<RecordValue, int>(2);
            children.Action<RecordValue, int>(3);
        }));
        var edited = original.Edit(editor => editor.Move(moved, original.Root.Id, 2));

        Assert.Equal(moved, edited.Root.Children[2].Id);
        Assert.Equal(original.GetNode(moved).TaskConfigurationRevisionId, edited.GetNode(moved).TaskConfigurationRevisionId);
        Assert.Equal([2, 3, 1], Tick(edited));
        Assert.Equal([1, 2, 3], Tick(original));
        Assert.Throws<InvalidOperationException>(() => original.Edit(editor => editor.Move(original.Root.Id, moved, 0)));
        Assert.Throws<InvalidOperationException>(() => original.Edit(editor => editor.Remove(original.Root.Id)));
        Assert.Equal([1, 2, 3], Tick(original));
    }

    private static BehaviorTreeDefinition<List<int>> CreateDefinition (int value)
        => BehaviorTree.Define<List<int>>(tree => tree.Action<RecordValue, int>(value));

    private static List<int> Tick (BehaviorTreeDefinition<List<int>> definition)
    {
        using var runner = definition.Compile().CreateRunner();
        List<int> values = [];
        Assert.Equal(BehaviorStatus.Success, runner.Tick(values));
        return values;
    }

    private sealed class RecordValue : IBehaviorAction<List<int>, int>
    {
        public BehaviorStatus Tick (in BehaviorTaskContext<List<int>> taskContext, in int value)
        {
            taskContext.Context.Add(value);
            return BehaviorStatus.Success;
        }
    }

    private static void ThrowEdit () => throw new InvalidOperationException("reject edit");

    private sealed class RecordOne : IBehaviorAction<List<int>>
    {
        public BehaviorStatus Tick (in BehaviorTaskContext<List<int>> taskContext)
        {
            taskContext.Context.Add(1);
            return BehaviorStatus.Success;
        }
    }
}
