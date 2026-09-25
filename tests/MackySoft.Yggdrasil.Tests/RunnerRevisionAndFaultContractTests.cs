using System;
using System.Collections.Generic;
using MackySoft.Yggdrasil.Definitions;
using MackySoft.Yggdrasil.Diagnostics;
using MackySoft.Yggdrasil.Execution;
using MackySoft.Yggdrasil.Identifiers;
using MackySoft.Yggdrasil.Runtime;
using MackySoft.Yggdrasil.Tasks;
using Xunit;

namespace MackySoft.Yggdrasil.Tests;

public sealed class RunnerRevisionAndFaultContractTests
{
    [Fact]
    public void Moving_a_completed_predecessor_keeps_the_running_task_continuing_on_the_next_tick ()
    {
        UpdateContext context = new();
        NodeId root = default;
        NodeId first = default;
        BehaviorTreeDefinition<UpdateContext> original = BehaviorTree.Define<UpdateContext>(tree => root = tree.Sequence(sequence =>
        {
            first = sequence.Action<FirstAction>();
            sequence.Action<RunningAction>();
        }));
        BehaviorTreeDefinition<UpdateContext> changed = original.Edit(editor => editor.Move(first, root, 1));
        using BehaviorTreeRunner<UpdateContext> runner = original.Compile(CreateResolver()).CreateRunner();

        Assert.Equal(BehaviorStatus.Running, runner.Tick(context));
        runner.RequestUpdate(changed.Compile());
        Assert.Equal(BehaviorStatus.Success, runner.Tick(context));

        Assert.Equal(["first", "running:1", "running:2", "first"], context.Events);
        Assert.DoesNotContain(BehaviorAbortReason.RevisionChanged, context.AbortReasons);
    }

    [Fact]
    public void Changing_the_arguments_of_a_running_task_interrupts_it_when_the_update_applies ()
    {
        UpdateContext context = new();
        NodeId action = default;
        BehaviorTreeDefinition<UpdateContext> original = BehaviorTree.Define<UpdateContext>(tree => action = tree.Action<ArgumentRunningAction, int>(1));
        BehaviorTreeDefinition<UpdateContext> changed = original.Edit(editor => editor.SetArguments(action, 2));
        using BehaviorTreeRunner<UpdateContext> runner = original.Compile(CreateResolver()).CreateRunner();

        Assert.Equal(BehaviorStatus.Running, runner.Tick(context));
        runner.RequestUpdate(changed.Compile());
        Assert.Equal(BehaviorStatus.Running, runner.Tick(context));

        Assert.Equal(["run:1", "abort:RevisionChanged", "run:2"], context.Events);
        runner.Shutdown(context);
    }

    [Fact]
    public void Failed_update_preparation_leaves_the_current_running_tree_and_task_unchanged ()
    {
        UpdateContext context = new();
        NodeId action = default;
        BehaviorTreeDefinition<UpdateContext> original = BehaviorTree.Define<UpdateContext>(tree => action = tree.Action<RunningAction>());
        BehaviorTreeDefinition<UpdateContext> changed = original.Edit(editor => editor.Replace(action, tree => tree.Action<RequiresUnavailableTask>()));
        IBehaviorTaskResolver resolver = BehaviorTaskResolvers.Create(type => type == typeof(RequiresUnavailableTask)
            ? throw new InvalidOperationException("unavailable")
            : new RunningAction());
        using BehaviorTreeRunner<UpdateContext> runner = original.Compile(resolver).CreateRunner();

        Assert.Equal(BehaviorStatus.Running, runner.Tick(context));
        InvalidOperationException exception = Assert.Throws<InvalidOperationException>(() => runner.RequestUpdate(changed.Compile(resolver)));
        Assert.Equal("unavailable", exception.Message);
        Assert.Null(runner.PendingTree);
        Assert.Equal(BehaviorStatus.Success, runner.Tick(context));

        Assert.Equal(["running:1", "running:2"], context.Events);
        Assert.Empty(context.AbortReasons);
    }

    [Fact]
    public void Updating_from_a_different_tree_is_rejected_without_changing_the_running_tree ()
    {
        UpdateContext context = new();
        BehaviorTreeDefinition<UpdateContext> current = BehaviorTree.Define<UpdateContext>(tree => tree.Action<RunningAction>());
        BehaviorTreeDefinition<UpdateContext> unrelated = BehaviorTree.Define<UpdateContext>(tree => tree.Action<RunningAction>());
        using BehaviorTreeRunner<UpdateContext> runner = current.Compile(CreateResolver()).CreateRunner();

        Assert.Equal(BehaviorStatus.Running, runner.Tick(context));
        Assert.Throws<ArgumentException>(() => runner.RequestUpdate(unrelated.Compile()));

        Assert.Null(runner.PendingTree);
        Assert.Equal(BehaviorStatus.Success, runner.Tick(context));
        Assert.Equal(["running:1", "running:2"], context.Events);
    }

    private static IBehaviorTaskResolver CreateResolver () => BehaviorTaskResolvers.Create(type => Activator.CreateInstance(type, nonPublic: true)!);

    private sealed class UpdateContext
    {
        public List<string> Events { get; } = [];
        public int Calls { get; set; }

        public List<BehaviorAbortReason> AbortReasons { get; } = [];
    }

    private sealed class FirstAction : IBehaviorAction<UpdateContext>
    {
        public BehaviorStatus Tick (in BehaviorTaskContext<UpdateContext> taskContext)
        {
            taskContext.Context.Events.Add("first");
            return BehaviorStatus.Success;
        }
    }

    private sealed class RunningAction : IBehaviorAction<UpdateContext>, IBehaviorAbortable<UpdateContext>
    {
        public BehaviorStatus Tick (in BehaviorTaskContext<UpdateContext> taskContext)
        {
            int calls = ++taskContext.Context.Calls;
            taskContext.Context.Events.Add($"running:{calls}");
            return calls == 1 ? BehaviorStatus.Running : BehaviorStatus.Success;
        }

        public void Abort (in BehaviorTaskContext<UpdateContext> taskContext, BehaviorAbortReason reason, NodeFault? fault)
        {
            taskContext.Context.AbortReasons.Add(reason);
        }
    }

    private sealed class ArgumentRunningAction : IBehaviorAction<UpdateContext, int>, IBehaviorAbortable<UpdateContext>
    {
        public BehaviorStatus Tick (in BehaviorTaskContext<UpdateContext> taskContext, in int arguments)
        {
            taskContext.Context.Events.Add($"run:{arguments}");
            return BehaviorStatus.Running;
        }

        public void Abort (in BehaviorTaskContext<UpdateContext> taskContext, BehaviorAbortReason reason, NodeFault? fault)
        {
            taskContext.Context.Events.Add($"abort:{reason}");
        }
    }

    private sealed class RequiresUnavailableTask : IBehaviorAction<UpdateContext>
    {
        public BehaviorStatus Tick (in BehaviorTaskContext<UpdateContext> taskContext) => BehaviorStatus.Success;
    }
}
