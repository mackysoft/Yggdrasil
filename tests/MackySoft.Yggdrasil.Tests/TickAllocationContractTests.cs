using System;
using MackySoft.Yggdrasil.Definitions;
using MackySoft.Yggdrasil.Diagnostics;
using MackySoft.Yggdrasil.Execution;
using MackySoft.Yggdrasil.Identifiers;
using MackySoft.Yggdrasil.Runtime;
using MackySoft.Yggdrasil.Tasks;
using Xunit;

namespace MackySoft.Yggdrasil.Tests;

public sealed class TickAllocationContractTests
{
    [Theory]
    [InlineData(0, BehaviorStatus.Running)]
    [InlineData(8, BehaviorStatus.Running)]
    [InlineData(32, BehaviorStatus.Running)]
    [InlineData(8, BehaviorStatus.Success)]
    [InlineData(8, BehaviorStatus.Failure)]
    public void First_and_repeated_ticks_with_trace_reads_do_not_allocate (int depth, BehaviorStatus status)
    {
        var tree = BehaviorTree.Define<Context>(builder => AddChain(builder, depth)).Compile();
        Context context = new() { Result = status };
        Warm(tree, context);
        var runners = new BehaviorTreeRunner<Context>[100];
        for (int i = 0; i < runners.Length; i++)
        {
            runners[i] = tree.CreateRunner();
        }

        try
        {
            int matchingResults = 0;
            int matchingRecords = 0;
            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int step = 0; step < 10; step++)
            {
                foreach (var runner in runners)
                {
                    if (runner.Tick(context) == status && runner.Trace[runner.Trace.Length - 1].Status == status)
                    {
                        matchingResults++;
                    }
                    foreach (BehaviorNodeTrace record in runner.Trace)
                    {
                        if (record.Status == status)
                        {
                            matchingRecords++;
                        }
                    }
                }
            }
            long allocated = GC.GetAllocatedBytesForCurrentThread() - before;

            Assert.Equal(1000, matchingResults);
            Assert.Equal(1000 * (depth + 1), matchingRecords);
            Assert.Equal(0, allocated);
        }
        finally
        {
            foreach (var runner in runners)
            {
                runner.Shutdown(context);
            }
        }
    }

    [Fact]
    public void Reactive_branch_changes_and_full_fallback_evaluations_do_not_allocate ()
    {
        var tree = BehaviorTree.Define<Context>(builder => builder.ReactiveSelector(selector =>
        {
            for (int branch = 0; branch < 6; branch++)
            {
                selector.When<Eligible, int>(branch, child => AddChain(child, 8));
            }
            selector.Action<Run>();
        })).Compile();
        Context context = new();
        Warm(tree, context);
        using var runner = tree.CreateRunner();
        try
        {
            int failures = 0;
            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int step = 0; step < 100; step++)
            {
                context.Branch = step % 6;
                context.Result = BehaviorStatus.Running;
                runner.Tick(context);
            }
            context.Branch = -1;
            context.Result = BehaviorStatus.Failure;
            for (int step = 0; step < 10; step++)
            {
                if (runner.Tick(context) == BehaviorStatus.Failure)
                {
                    failures++;
                }
            }
            long allocated = GC.GetAllocatedBytesForCurrentThread() - before;

            Assert.Equal(100, context.Aborts);
            Assert.Equal(10, failures);
            Assert.Equal(0, allocated);
        }
        finally
        {
            runner.Shutdown(context);
        }
    }

    [Fact]
    public void Condition_loss_aborts_once_without_allocating ()
    {
        var tree = BehaviorTree.Define<Context>(builder =>
            builder.When<Eligible, int>(0, child => AddChain(child, 8))).Compile();
        Context context = new();
        Warm(tree, context);
        using var runner = tree.CreateRunner();
        long before = GC.GetAllocatedBytesForCurrentThread();
        BehaviorStatus initial = runner.Tick(context);
        context.Branch = 1;
        BehaviorStatus lost = runner.Tick(context);
        BehaviorStatus repeated = runner.Tick(context);
        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        Assert.Equal(BehaviorStatus.Running, initial);
        Assert.Equal(BehaviorStatus.Failure, lost);
        Assert.Equal(BehaviorStatus.Failure, repeated);
        Assert.Equal(1, context.Aborts);
        Assert.Equal(0, allocated);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Applying_a_prepared_update_continues_or_interrupts_without_allocating (bool replace)
    {
        NodeId root = default;
        NodeId preceding = default;
        NodeId action = default;
        BehaviorTreeDefinition<Context> definition = BehaviorTree.Define<Context>(builder => root = builder.Sequence(sequence =>
        {
            preceding = sequence.Action<Complete>();
            action = sequence.Action<Run>();
        }));
        var tree = definition.Compile();
        var changed = definition.Edit(editor =>
        {
            if (replace)
            {
                editor.Replace(action, child => AddChain(child, 16));
            }
            else
            {
                editor.Move(preceding, root, 1);
            }
        }).Compile();
        Context context = new();
        Warm(tree, context);
        Warm(changed, context);
        using var runner = tree.CreateRunner();
        try
        {
            runner.Tick(context);
            runner.RequestUpdate(changed);
            long before = GC.GetAllocatedBytesForCurrentThread();
            BehaviorStatus result = runner.Tick(context);
            long allocated = GC.GetAllocatedBytesForCurrentThread() - before;

            Assert.Equal(BehaviorStatus.Running, result);
            Assert.Same(changed, runner.CurrentTree);
            Assert.Equal(replace ? 1 : 0, context.Aborts);
            Assert.Equal(0, allocated);
        }
        finally
        {
            runner.Shutdown(context);
        }
    }

    [Fact]
    public void Trace_reports_evaluation_order_and_a_read_record_keeps_its_result ()
    {
        NodeId root = default;
        NodeId completed = default;
        NodeId action = default;
        var tree = BehaviorTree.Define<Context>(builder => root = builder.Sequence(sequence =>
        {
            completed = sequence.Action<Complete>();
            action = sequence.Action<Run>();
        })).Compile();
        Context context = new();
        using var runner = tree.CreateRunner();
        runner.Tick(context);
        Assert.Equal(completed, runner.Trace[0].NodeId);
        Assert.Equal(action, runner.Trace[1].NodeId);
        Assert.Equal(root, runner.Trace[2].NodeId);
        BehaviorNodeTrace running = runner.Trace[1];

        context.Result = BehaviorStatus.Success;
        runner.Tick(context);

        Assert.Equal(BehaviorStatus.Running, running.Status);
        Assert.Equal(action, runner.Trace[0].NodeId);
        Assert.Equal(BehaviorStatus.Success, runner.Trace[0].Status);
        Assert.Equal(tree.TreeId, running.TreeId);
        Assert.Equal(tree.RevisionId, running.RevisionId);
        Assert.Equal("root/1", running.NodePath);

        var changed = tree.Definition.Edit(editor => editor.Move(completed, root, 1)).Compile();
        runner.RequestUpdate(changed);
        runner.Tick(context);
        Assert.Equal(changed.RevisionId, runner.Trace[0].RevisionId);
        Assert.Equal("root/0", runner.Trace[0].NodePath);
        runner.Shutdown(context);
        Assert.Equal(tree.RevisionId, running.RevisionId);
        Assert.Equal("root/1", running.NodePath);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Successful_shutdown_notifies_running_work_without_allocating (bool running)
    {
        var tree = BehaviorTree.Define<Context>(builder => AddChain(builder, 8)).Compile();
        Context context = new();
        Warm(tree, context);
        using var runner = tree.CreateRunner();
        if (running)
        {
            runner.Tick(context);
        }

        long before = GC.GetAllocatedBytesForCurrentThread();
        runner.Shutdown(context);
        runner.Shutdown(context);
        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        Assert.Equal(running ? 1 : 0, context.Aborts);
        Assert.Equal(BehaviorRunnerState.Disposed, runner.State);
        Assert.Equal(0, allocated);
    }

    private static void AddChain (BehaviorTreeBuilder<Context> builder, int depth)
    {
        if (depth == 0)
        {
            builder.Action<Run>();
        }
        else
        {
            builder.Sequence(child => AddChain(child, depth - 1));
        }
    }

    private static void Warm (CompiledTree<Context> tree, Context context)
    {
        using var runner = tree.CreateRunner();
        runner.Tick(context);
        runner.Shutdown(context);
        context.Aborts = 0;
    }

    private sealed class Context
    {
        public int Branch { get; set; }
        public int Aborts { get; set; }
        public BehaviorStatus Result { get; set; } = BehaviorStatus.Running;
    }

    private sealed class Eligible : IBehaviorCondition<Context, int>
    {
        public bool Evaluate (in BehaviorTaskContext<Context> taskContext, in int branch) => taskContext.Context.Branch < 0 || taskContext.Context.Branch == branch;
    }

    private sealed class Run : IBehaviorAction<Context>, IBehaviorAbortable<Context>
    {
        public BehaviorStatus Tick (in BehaviorTaskContext<Context> taskContext) => taskContext.Context.Result;
        public void Abort (in BehaviorTaskContext<Context> taskContext, BehaviorAbortReason reason, NodeFault? fault) => taskContext.Context.Aborts++;
    }

    private sealed class Complete : IBehaviorAction<Context>
    {
        public BehaviorStatus Tick (in BehaviorTaskContext<Context> taskContext) => BehaviorStatus.Success;
    }
}
