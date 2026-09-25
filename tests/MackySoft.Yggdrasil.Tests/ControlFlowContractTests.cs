using System.Collections.Generic;
using MackySoft.Yggdrasil.Definitions;
using MackySoft.Yggdrasil.Diagnostics;
using MackySoft.Yggdrasil.Execution;
using MackySoft.Yggdrasil.Runtime;
using MackySoft.Yggdrasil.Tasks;
using Xunit;

namespace MackySoft.Yggdrasil.Tests;

public sealed class ControlFlowContractTests
{
    [Fact]
    public void Sequence_resumes_its_running_child_without_repeating_completed_predecessors ()
    {
        FlowContext context = new();
        BehaviorTreeDefinition<FlowContext> definition = BehaviorTree.Define<FlowContext>(tree =>
            tree.Sequence(sequence =>
            {
                sequence.Condition(static (in BehaviorTaskContext<FlowContext> taskContext) => taskContext.Context.RecordAndReturn("condition", true));
                sequence.Action(static (in BehaviorTaskContext<FlowContext> taskContext) => taskContext.Context.RunThenSucceed());
                sequence.Action(static (in BehaviorTaskContext<FlowContext> taskContext) => taskContext.Context.RecordAndReturn("final", BehaviorStatus.Success));
            }));
        using BehaviorTreeRunner<FlowContext> runner = definition.Compile().CreateRunner();

        Assert.Equal(BehaviorStatus.Running, runner.Tick(context));
        Assert.Equal(BehaviorStatus.Success, runner.Tick(context));

        Assert.Equal(["condition", "work:1", "work:2", "final"], context.Events);
    }

    [Fact]
    public void Selector_resumes_its_running_child_without_repeating_failed_predecessors ()
    {
        FlowContext context = new();
        BehaviorTreeDefinition<FlowContext> definition = BehaviorTree.Define<FlowContext>(tree =>
            tree.Selector(selector =>
            {
                selector.Action(static (in BehaviorTaskContext<FlowContext> taskContext) => taskContext.Context.RecordAndReturn("first", BehaviorStatus.Failure));
                selector.Action(static (in BehaviorTaskContext<FlowContext> taskContext) => taskContext.Context.RunThenSucceed());
            }));
        using BehaviorTreeRunner<FlowContext> runner = definition.Compile().CreateRunner();

        Assert.Equal(BehaviorStatus.Running, runner.Tick(context));
        Assert.Equal(BehaviorStatus.Success, runner.Tick(context));

        Assert.Equal(["first", "work:1", "work:2"], context.Events);
    }

    [Fact]
    public void Reactive_selector_rechecks_priority_and_stops_the_displaced_running_branch_before_new_work ()
    {
        ReactiveContext context = new() { LowEnabled = true };
        BehaviorTreeDefinition<ReactiveContext> definition = BehaviorTree.Define<ReactiveContext>(tree =>
            tree.ReactiveSelector(selector =>
            {
                selector.When(static (in BehaviorTaskContext<ReactiveContext> taskContext) => taskContext.Context.RecordAndReturn("high", taskContext.Context.HighEnabled), branch =>
                    branch.Action(static (in BehaviorTaskContext<ReactiveContext> taskContext) => taskContext.Context.RecordAndReturn("high-work", BehaviorStatus.Success)));
                selector.When(static (in BehaviorTaskContext<ReactiveContext> taskContext) => taskContext.Context.RecordAndReturn("low", taskContext.Context.LowEnabled), branch =>
                    branch.Action<AbortableLowAction>());
            }));
        using BehaviorTreeRunner<ReactiveContext> runner = definition.Compile(CreateResolver()).CreateRunner();

        Assert.Equal(BehaviorStatus.Running, runner.Tick(context));
        context.HighEnabled = true;
        Assert.Equal(BehaviorStatus.Success, runner.Tick(context));

        Assert.Equal(["high", "low", "low-work", "high", "low-abort:BranchChanged", "high-work"], context.Events);
    }

    private static IBehaviorTaskResolver CreateResolver () => BehaviorTaskResolvers.Create(type => System.Activator.CreateInstance(type, nonPublic: true)!);

    private sealed class FlowContext
    {
        public List<string> Events { get; } = [];

        private int workAttempts;

        public BehaviorStatus RunThenSucceed ()
        {
            int attempt = ++workAttempts;
            Events.Add($"work:{attempt}");
            return attempt == 1 ? BehaviorStatus.Running : BehaviorStatus.Success;
        }

        public bool RecordAndReturn (string value, bool result)
        {
            Events.Add(value);
            return result;
        }

        public BehaviorStatus RecordAndReturn (string value, BehaviorStatus result)
        {
            Events.Add(value);
            return result;
        }
    }

    private sealed class ReactiveContext
    {
        public List<string> Events { get; } = [];

        public bool HighEnabled { get; set; }

        public bool LowEnabled { get; set; }

        public bool RecordAndReturn (string value, bool result)
        {
            Events.Add(value);
            return result;
        }

        public BehaviorStatus RecordAndReturn (string value, BehaviorStatus result)
        {
            Events.Add(value);
            return result;
        }
    }

    private sealed class AbortableLowAction : IBehaviorAction<ReactiveContext>, IBehaviorAbortable<ReactiveContext>
    {
        public BehaviorStatus Tick (in BehaviorTaskContext<ReactiveContext> taskContext)
        {
            taskContext.Context.Events.Add("low-work");
            return BehaviorStatus.Running;
        }

        public void Abort (in BehaviorTaskContext<ReactiveContext> taskContext, BehaviorAbortReason reason, NodeFault? fault)
        {
            taskContext.Context.Events.Add($"low-abort:{reason}");
        }
    }
}
