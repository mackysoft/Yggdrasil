using System.Collections.Generic;
using MackySoft.Yggdrasil.Definitions;
using MackySoft.Yggdrasil.Execution;
using MackySoft.Yggdrasil.Identifiers;
using MackySoft.Yggdrasil.Runtime;
using MackySoft.Yggdrasil.Tasks;
using Xunit;

namespace MackySoft.Yggdrasil.Tests;

public sealed class DefinitionContractTests
{
    [Fact]
    public void Argument_edits_preserve_node_identity_and_do_not_change_an_existing_compiled_tree ()
    {
        NodeId action = default;
        var definition = BehaviorTree.Define<List<int>>(tree => tree.Sequence(children =>
            action = children.Action<RecordValue, int>(1)));
        var originalTree = definition.Compile();
        var edited = definition.Edit(editor => editor.SetArguments(action, 2));
        using var originalRunner = originalTree.CreateRunner();
        using var editedRunner = edited.Compile().CreateRunner();
        List<int> originalValues = [];
        List<int> editedValues = [];

        Assert.Equal(BehaviorStatus.Success, originalRunner.Tick(originalValues));
        Assert.Equal(BehaviorStatus.Success, editedRunner.Tick(editedValues));
        Assert.Equal([1], originalValues);
        Assert.Equal([2], editedValues);
        Assert.Equal(action, edited.Root.Children[0].Id);
        Assert.Equal(definition.RevisionId, originalTree.RevisionId);
    }

    [Fact]
    public void Replacing_a_task_issues_a_new_node_identity_and_publishes_only_the_replacement ()
    {
        var original = BehaviorTree.Define<List<int>>(tree => tree.Action<RecordValue, int>(1));
        NodeId replacement = default;
        var edited = original.Edit(editor => replacement = editor.Replace(original.Root.Id,
            tree => tree.Action<RecordValue, int>(2)));

        Assert.NotEqual(original.Root.Id, replacement);
        Assert.Equal(replacement, edited.Root.Id);
        Assert.Equal([1], Tick(original));
        Assert.Equal([2], Tick(edited));
    }

    [Fact]
    public void Editor_addition_after_removal_issues_a_new_node_identity ()
    {
        NodeId removed = default;
        var original = BehaviorTree.Define<List<int>>(tree => tree.Sequence(children =>
            removed = children.Action<RecordValue, int>(1)));
        NodeId added = default;
        var edited = original.Edit(editor =>
        {
            editor.Remove(removed);
            added = editor.Insert(original.Root.Id, 0, tree => tree.Action<RecordValue, int>(2));
        });

        Assert.NotEqual(removed, added);
        Assert.False(edited.TryGetNode(removed, out _));
        Assert.Equal([2], Tick(edited));
        Assert.Equal([1], Tick(original));
    }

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
}
