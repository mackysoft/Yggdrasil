using System;
using System.Collections.Generic;
using MackySoft.Yggdrasil.Definitions;
using MackySoft.Yggdrasil.Definitions.Values;
using MackySoft.Yggdrasil.Execution;
using MackySoft.Yggdrasil.Identifiers;
using MackySoft.Yggdrasil.Runtime;
using MackySoft.Yggdrasil.Tasks;
using Xunit;

namespace MackySoft.Yggdrasil.Tests;

public sealed class RedesignContractTests
{
    [Fact]
    public void Definition_accepts_ordinary_reference_settings_without_a_marker_or_registration ()
    {
        BehaviorTreeDefinition<object> arrayDefinition = BehaviorTree.Define<object>(tree => tree.Action<int[]>([1], static (in BehaviorTaskContext<object> _, in int[] __) => BehaviorStatus.Success));
        BehaviorTreeDefinition<object> listDefinition = BehaviorTree.Define<object>(tree => tree.Action<List<int>>(new List<int> { 1 }, static (in BehaviorTaskContext<object> _, in List<int> __) => BehaviorStatus.Success));

        ImmutableNames names = new(["kept"]);
        BehaviorTreeDefinition<List<string>> definition = BehaviorTree.Define<List<string>>(tree => tree.Action<ImmutableNames>(names, ReadNames));
        using BehaviorTreeRunner<List<string>> runner = definition.Compile().CreateRunner();
        List<string> observed = [];

        Assert.Equal(BehaviorStatus.Success, runner.Tick(observed));
        Assert.Equal(["kept"], observed);
        Assert.Equal(BehaviorStatus.Success, Tick(arrayDefinition));
        Assert.Equal(BehaviorStatus.Success, Tick(listDefinition));
    }

    [Fact]
    public void Fixed_settings_preserve_their_declared_interface_type ()
    {
        ICountSettings supplied = new DirectCounter { Count = 1 };
        BehaviorTreeDefinition<List<int>> definition = BehaviorTree.Define<List<int>>(tree => tree.Action<ICountSettings>(supplied, ReadMarker));
        BehaviorFixedArguments arguments = definition.Root.Arguments!;
        using BehaviorTreeRunner<List<int>> runner = definition.Compile().CreateRunner();
        List<int> values = [];

        Assert.Equal(typeof(ICountSettings), arguments.ValueType);
        Assert.NotSame(supplied, arguments.GetValue());
        Assert.Equal(BehaviorStatus.Success, runner.Tick(values));
        Assert.Equal([1], values);
    }

    [Fact]
    public void Caught_child_builder_failure_keeps_define_and_edit_transactions_unpublished ()
    {
        InvalidOperationException failedDefine = Assert.Throws<InvalidOperationException>(() => BehaviorTree.Define<object>(tree =>
        {
            try
            {
                tree.Sequence(child =>
                {
                    child.Action<SuccessAction>();
                    throw new InvalidOperationException("bad child");
                }
               );
            }
            catch (InvalidOperationException)
            {
            }
        }));
        BehaviorTreeDefinition<object> original = BehaviorTree.Define<object>(tree => tree.Action<SuccessAction>());
        InvalidOperationException failedEdit = Assert.Throws<InvalidOperationException>(() => original.Edit(editor =>
        {
            try
            {
                editor.Replace(original.Root.Id, child =>
                {
                    child.Action<SuccessAction>();
                    throw new InvalidOperationException("bad child");
                }
               );
            }
            catch (InvalidOperationException)
            {
            }
        }));

        Assert.Equal("bad child", failedDefine.Message);
        Assert.Equal("bad child", failedEdit.Message);
        Assert.Equal(BehaviorStatus.Success, Tick(original));
    }

    [Fact]
    public void Edit_issues_a_revision_only_for_change_and_history_selects_existing_revisions ()
    {
        NodeId action = default;
        BehaviorTreeDefinition<List<int>> original = BehaviorTree.Define<List<int>>(tree => action = tree.Action<int>(1, Record));
        BehaviorTreeHistory<List<int>> history = new(original);
        BehaviorTreeDefinition<List<int>> changed = history.Edit(editor => editor.SetArguments(action, 2));
        BehaviorTreeDefinition<List<int>> compiledAgain = changed.Compile().Definition;
        Assert.True(history.TryUndo());
        BehaviorTreeDefinition<List<int>> undone = history.Current;
        Assert.True(history.TryRedo());
        BehaviorTreeDefinition<List<int>> redone = history.Current;

        Assert.NotEqual(original.RevisionId, changed.RevisionId);
        Assert.Equal(action, changed.Root.Id);
        Assert.Equal(changed.RevisionId, changed.Root.TaskConfigurationRevisionId);
        Assert.Equal(changed.RevisionId, compiledAgain.RevisionId);
        Assert.Equal(original.RevisionId, undone.RevisionId);
        Assert.Equal(changed.RevisionId, redone.RevisionId);
        Assert.Equal([1], Tick(original));
        Assert.Equal([2], Tick(changed));
    }

    private static BehaviorStatus ReadNames (in BehaviorTaskContext<List<string>> taskContext, in ImmutableNames names)
    {
        taskContext.Context.AddRange(names.Values);
        return BehaviorStatus.Success;
    }

    private static BehaviorStatus Record (in BehaviorTaskContext<List<int>> taskContext, in int value)
    {
        taskContext.Context.Add(value);
        return BehaviorStatus.Success;
    }

    private static BehaviorStatus ReadMarker (in BehaviorTaskContext<List<int>> taskContext, in ICountSettings marker)
    {
        taskContext.Context.Add(marker.Count);
        return BehaviorStatus.Success;
    }

    private static BehaviorStatus Tick (BehaviorTreeDefinition<object> definition)
    {
        using BehaviorTreeRunner<object> runner = definition.Compile().CreateRunner();
        return runner.Tick(new object());
    }

    private static List<int> Tick (BehaviorTreeDefinition<List<int>> definition)
    {
        using BehaviorTreeRunner<List<int>> runner = definition.Compile().CreateRunner();
        List<int> values = [];
        Assert.Equal(BehaviorStatus.Success, runner.Tick(values));
        return values;
    }

    private sealed class ImmutableNames
    {
        public ImmutableNames (IReadOnlyList<string> values) => Values = new List<string>(values).AsReadOnly();
        public IReadOnlyList<string> Values { get; }
    }

    private interface ICountSettings
    {
        int Count { get; set; }
    }

    private struct DirectCounter : ICountSettings
    {
        public int Count { get; set; }
    }

    private sealed class SuccessAction : IBehaviorAction<object>
    {
        public BehaviorStatus Tick (in BehaviorTaskContext<object> taskContext) => BehaviorStatus.Success;
    }
}
