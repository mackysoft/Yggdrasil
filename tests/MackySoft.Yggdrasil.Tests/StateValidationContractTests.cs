using System;
using System.Collections.Generic;
using MackySoft.Yggdrasil.Execution;
using MackySoft.Yggdrasil.Runtime;
using MackySoft.Yggdrasil.Runtime.State;
using Xunit;

namespace MackySoft.Yggdrasil.Tests;

public sealed class StateValidationContractTests
{
    [Fact]
    public void State_owns_its_input_and_captured_state_survives_runner_changes ()
    {
        int[] input = [1];
        var state = new BehaviorRunnerControlState(BehaviorRunnerState.Running, input);
        input[0] = -1;
        Assert.Equal(new[] { 1 }, state.RunningPath);
        var writable = state.RunningPath as IList<int>;
        if (writable != null)
        {
            Assert.Throws<NotSupportedException>(() => writable[0] = -1);
        }

        var tree = BehaviorTree.Define<List<string>>(builder => builder.Sequence(sequence =>
        {
            sequence.Action(static (in BehaviorTaskContext<List<string>> taskContext) => { taskContext.Context.Add("start"); return BehaviorStatus.Success; });
            sequence.Action(static (in BehaviorTaskContext<List<string>> taskContext) => taskContext.Context.Count == 0 ? BehaviorStatus.Running : BehaviorStatus.Success);
        })).Compile();
        using var runner = tree.RestoreRunner(state).GetValueOrThrow();
        List<string> context = [];
        Assert.Equal(BehaviorStatus.Running, runner.Tick(context));
        var captured = runner.CaptureState();
        context.Add("finish");
        Assert.Equal(BehaviorStatus.Success, runner.Tick(context));
        runner.Shutdown(context);

        Assert.Equal(BehaviorRunnerState.Running, captured.State);
        Assert.Equal(new[] { 1 }, captured.RunningPath);
        using var restored = tree.RestoreRunner(captured).GetValueOrThrow();
        Assert.Equal(BehaviorStatus.Success, restored.Tick(context));
        Assert.Equal(new[] { "finish" }, context);
    }

    [Theory]
    [InlineData(BehaviorRunnerState.Ready, new[] { 1 })]
    [InlineData(BehaviorRunnerState.Running, new int[0])]
    [InlineData(BehaviorRunnerState.Running, new[] { -1 })]
    [InlineData(BehaviorRunnerState.Running, new[] { 2 })]
    [InlineData(BehaviorRunnerState.Running, new[] { 0 })]
    [InlineData(BehaviorRunnerState.Running, new[] { 1, 0 })]
    [InlineData(BehaviorRunnerState.Faulted, new int[0])]
    [InlineData(BehaviorRunnerState.Disposed, new int[0])]
    [InlineData((BehaviorRunnerState)99, new int[0])]
    public void Invalid_control_state_is_rejected_without_invoking_tasks (BehaviorRunnerState state, int[] path)
    {
        int calls = 0;
        var tree = BehaviorTree.Define<object>(builder => builder.Sequence(sequence =>
        {
            sequence.Condition((in BehaviorTaskContext<object> _) => { calls++; return true; });
            sequence.Action((in BehaviorTaskContext<object> _) => { calls++; return BehaviorStatus.Running; });
        })).Compile();
        var result = tree.RestoreRunner(new BehaviorRunnerControlState(state, path));
        Assert.False(result.IsSuccess);
        var diagnostic = Assert.Single(result.Diagnostics);
        Assert.NotNull(diagnostic.NodeId);
        Assert.NotNull(diagnostic.NodePath);
        Assert.Equal(0, calls);
    }

    [Fact]
    public void Empty_path_distinguishes_ready_from_a_running_root_action ()
    {
        var tree = BehaviorTree.Define<List<string>>(builder => builder.Action(
            (in BehaviorTaskContext<List<string>> taskContext) => { taskContext.Context.Add("tick"); return BehaviorStatus.Running; })).Compile();
        using var ready = tree.RestoreRunner(new BehaviorRunnerControlState(BehaviorRunnerState.Ready, [])).GetValueOrThrow();
        using var running = tree.RestoreRunner(new BehaviorRunnerControlState(BehaviorRunnerState.Running, [])).GetValueOrThrow();
        Assert.Equal(BehaviorRunnerState.Ready, ready.State);
        Assert.Equal(BehaviorRunnerState.Running, running.State);
        List<string> context = [];
        Assert.Equal(BehaviorStatus.Running, running.Tick(context));
        Assert.Equal(["tick"], context);
        running.Shutdown(context);
    }

    [Fact]
    public void A_conditional_path_must_reach_its_action ()
    {
        var tree = BehaviorTree.Define<object>(builder => builder.When(
            static (in BehaviorTaskContext<object> _) => true,
            child => child.Action(static (in BehaviorTaskContext<object> _) => BehaviorStatus.Running))).Compile();
        Assert.False(tree.RestoreRunner(new BehaviorRunnerControlState(BehaviorRunnerState.Running, [])).IsSuccess);
        using var runner = tree.RestoreRunner(new BehaviorRunnerControlState(BehaviorRunnerState.Running, [0])).GetValueOrThrow();
        Assert.Equal(BehaviorStatus.Running, runner.Tick(new object()));
        runner.Shutdown(new object());
    }
}
