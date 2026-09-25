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

public sealed class AbortContractTests
{
    [Fact]
    public void Runner_abort_notifies_running_tasks_in_child_to_parent_order_and_returns_to_ready ()
    {
        AbortContext context = new();
        BehaviorTreeDefinition<AbortContext> definition = BehaviorTree.Define<AbortContext>(tree =>
            tree.ReactiveSelector(selector => selector.When<AbortableTrueCondition>(branch => branch.Action<AbortableRunningAction>())));
        using BehaviorTreeRunner<AbortContext> runner = definition.Compile(CreateResolver()).CreateRunner();

        Assert.Equal(BehaviorStatus.Running, runner.Tick(context));
        runner.Abort(context);

        Assert.Equal(BehaviorRunnerState.Ready, runner.State);
        Assert.Equal(["action", "condition"], context.AbortSources);
        Assert.All(context.Aborts, observation =>
        {
            Assert.Equal(BehaviorAbortReason.RunnerStopped, observation.Reason);
            Assert.Null(observation.Fault);
        });
    }

    [Fact]
    public void Reactive_selection_change_notifies_the_displaced_task_with_branch_changed ()
    {
        AbortContext context = new() { LowEnabled = true };
        BehaviorTreeDefinition<AbortContext> definition = BehaviorTree.Define<AbortContext>(tree =>
            tree.ReactiveSelector(selector =>
            {
                selector.When<HighCondition>(branch => branch.Action<SuccessAction>());
                selector.When<LowCondition>(branch => branch.Action<AbortableRunningAction>());
            }));
        using BehaviorTreeRunner<AbortContext> runner = definition.Compile(CreateResolver()).CreateRunner();

        Assert.Equal(BehaviorStatus.Running, runner.Tick(context));
        context.HighEnabled = true;
        Assert.Equal(BehaviorStatus.Success, runner.Tick(context));

        Assert.Equal(BehaviorAbortReason.BranchChanged, Assert.Single(context.Aborts).Reason);
    }

    [Fact]
    public void Replacing_a_running_task_notifies_it_with_revision_changed_when_the_update_applies ()
    {
        AbortContext context = new();
        NodeId action = default;
        BehaviorTreeDefinition<AbortContext> original = BehaviorTree.Define<AbortContext>(tree => action = tree.Action<AbortableRunningAction>());
        BehaviorTreeDefinition<AbortContext> changed = original.Edit(editor => editor.Replace(action, tree => tree.Action<SuccessAction>()));
        using BehaviorTreeRunner<AbortContext> runner = original.Compile(CreateResolver()).CreateRunner();

        Assert.Equal(BehaviorStatus.Running, runner.Tick(context));
        runner.RequestUpdate(changed.Compile());
        Assert.Equal(BehaviorStatus.Success, runner.Tick(context));

        Assert.Equal(BehaviorAbortReason.RevisionChanged, Assert.Single(context.Aborts).Reason);
    }

    [Fact]
    public void Task_fault_notifies_the_faulting_task_with_the_published_primary_fault ()
    {
        AbortContext context = new();
        BehaviorTreeDefinition<AbortContext> definition = BehaviorTree.Define<AbortContext>(tree => tree.Action<ThrowingAbortableAction>());
        using BehaviorTreeRunner<AbortContext> runner = definition.Compile(CreateResolver()).CreateRunner();

        Assert.Throws<InvalidOperationException>(() => runner.Tick(context));

        AbortObservation observation = Assert.Single(context.Aborts);
        Assert.Equal(BehaviorAbortReason.NodeFault, observation.Reason);
        Assert.Same(runner.Fault!.Primary, observation.Fault);
    }

    private static IBehaviorTaskResolver CreateResolver () => BehaviorTaskResolvers.Create(type => Activator.CreateInstance(type, nonPublic: true)!);

    private sealed class AbortContext
    {
        public List<AbortObservation> Aborts { get; } = [];

        public List<string> AbortSources { get; } = [];

        public bool HighEnabled { get; set; }

        public bool LowEnabled { get; set; }
    }

    private sealed class AbortObservation
    {
        public AbortObservation (BehaviorAbortReason reason, NodeFault? fault)
        {
            Reason = reason;
            Fault = fault;
        }

        public BehaviorAbortReason Reason { get; }

        public NodeFault? Fault { get; }
    }

    private sealed class HighCondition : IBehaviorCondition<AbortContext>
    {
        public bool Evaluate (in BehaviorTaskContext<AbortContext> taskContext) => taskContext.Context.HighEnabled;
    }

    private sealed class LowCondition : IBehaviorCondition<AbortContext>
    {
        public bool Evaluate (in BehaviorTaskContext<AbortContext> taskContext) => taskContext.Context.LowEnabled;
    }

    private sealed class AbortableTrueCondition : IBehaviorCondition<AbortContext>, IBehaviorAbortable<AbortContext>
    {
        public bool Evaluate (in BehaviorTaskContext<AbortContext> taskContext) => true;

        public void Abort (in BehaviorTaskContext<AbortContext> taskContext, BehaviorAbortReason reason, NodeFault? fault)
        {
            taskContext.Context.AbortSources.Add("condition");
            taskContext.Context.Aborts.Add(new AbortObservation(reason, fault));
        }
    }

    private sealed class AbortableRunningAction : IBehaviorAction<AbortContext>, IBehaviorAbortable<AbortContext>
    {
        public BehaviorStatus Tick (in BehaviorTaskContext<AbortContext> taskContext) => BehaviorStatus.Running;

        public void Abort (in BehaviorTaskContext<AbortContext> taskContext, BehaviorAbortReason reason, NodeFault? fault)
        {
            taskContext.Context.AbortSources.Add("action");
            taskContext.Context.Aborts.Add(new AbortObservation(reason, fault));
        }
    }

    private sealed class ThrowingAbortableAction : IBehaviorAction<AbortContext>, IBehaviorAbortable<AbortContext>
    {
        public BehaviorStatus Tick (in BehaviorTaskContext<AbortContext> taskContext) => throw new InvalidOperationException("fault");

        public void Abort (in BehaviorTaskContext<AbortContext> taskContext, BehaviorAbortReason reason, NodeFault? fault)
        {
            taskContext.Context.Aborts.Add(new AbortObservation(reason, fault));
        }
    }

    private sealed class SuccessAction : IBehaviorAction<AbortContext>
    {
        public BehaviorStatus Tick (in BehaviorTaskContext<AbortContext> taskContext) => BehaviorStatus.Success;
    }
}
