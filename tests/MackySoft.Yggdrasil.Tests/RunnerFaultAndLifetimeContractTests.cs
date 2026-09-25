using System;
using System.Collections.Generic;
using System.Linq;
using MackySoft.Yggdrasil.Definitions;
using MackySoft.Yggdrasil.Diagnostics;
using MackySoft.Yggdrasil.Execution;
using MackySoft.Yggdrasil.Runtime;
using MackySoft.Yggdrasil.Tasks;
using Xunit;

namespace MackySoft.Yggdrasil.Tests;

public sealed class RunnerFaultAndLifetimeContractTests
{
    [Fact]
    public void Fault_preserves_the_primary_exception_and_records_abort_callback_failures ()
    {
        FaultContext context = new();
        BehaviorTreeDefinition<FaultContext> definition = BehaviorTree.Define<FaultContext>(tree => tree.Action<FaultingAction>());
        using BehaviorTreeRunner<FaultContext> runner = definition.Compile(CreateResolver()).CreateRunner();

        InvalidOperationException primary = Assert.Throws<InvalidOperationException>(() => runner.Tick(context));

        Assert.Equal(BehaviorRunnerState.Faulted, runner.State);
        Assert.Same(primary, runner.Fault!.Primary.Exception);
        Assert.Contains(nameof(FaultingAction.ThrowPrimary), primary.StackTrace);
        Assert.Equal(["primary", "secondary"], runner.Fault.Traces.Select(trace => trace.Exception.Message));
        Assert.Throws<InvalidOperationException>(() => runner.Tick(context));
    }

    [Fact]
    public void Shutdown_reports_abort_failure_without_disposing_shared_tasks_or_services ()
    {
        List<string> events = [];
        LifetimeService service = new();
        BehaviorTreeDefinition<LifetimeContext> definition = BehaviorTree.Define<LifetimeContext>(tree =>
            tree.Sequence(sequence =>
            {
                sequence.Action<ThrowingAbortAndDisposeAction>();
                sequence.Action<SecondDisposableAction>();
            }));
        IBehaviorTaskResolver resolver = BehaviorTaskResolvers.Create(type => type == typeof(ThrowingAbortAndDisposeAction)
            ? new ThrowingAbortAndDisposeAction(events, service)
            : new SecondDisposableAction(events));
        LifetimeContext context = new();
        using BehaviorTreeRunner<LifetimeContext> runner = definition.Compile(resolver).CreateRunner();

        Assert.Equal(BehaviorStatus.Running, runner.Tick(context));
        AggregateException exception = Assert.Throws<AggregateException>(() => runner.Shutdown(context));

        Assert.Equal(BehaviorRunnerState.Disposed, runner.State);
        Assert.Contains("abort", events);
        Assert.Equal(["abort"], events);
        Assert.Contains(exception.Flatten().InnerExceptions, item => item.Message == "abort");
        Assert.Equal(0, service.DisposeCount);
        service.Dispose();
        Assert.Equal(1, service.DisposeCount);
    }

    [Fact]
    public void Dispose_requires_shutdown_while_running_and_never_disposes_shared_tasks ()
    {
        List<string> events = [];
        BehaviorTreeDefinition<object> runningDefinition = BehaviorTree.Define<object>(tree => tree.Action<RunningDisposableAction>());
        using BehaviorTreeRunner<object> running = runningDefinition.Compile(BehaviorTaskResolvers.Create(_ => new RunningDisposableAction(events))).CreateRunner();

        Assert.Equal(BehaviorStatus.Running, running.Tick(new object()));
        Assert.Throws<InvalidOperationException>(running.Dispose);
        Assert.Equal(BehaviorRunnerState.Running, running.State);
        running.Shutdown(new object());
        running.Dispose();

        Assert.Empty(events);
    }

    private static IBehaviorTaskResolver CreateResolver () => BehaviorTaskResolvers.Create(type => Activator.CreateInstance(type, nonPublic: true)!);

    private sealed class FaultContext
    {
    }

    private sealed class LifetimeContext
    {
    }

    private sealed class FaultingAction : IBehaviorAction<FaultContext>, IBehaviorAbortable<FaultContext>
    {
        public BehaviorStatus Tick (in BehaviorTaskContext<FaultContext> taskContext) => ThrowPrimary();

        public void Abort (in BehaviorTaskContext<FaultContext> taskContext, BehaviorAbortReason reason, NodeFault? fault)
        {
            if (reason == BehaviorAbortReason.NodeFault)
            {
                throw new InvalidOperationException("secondary");
            }
        }

        public static BehaviorStatus ThrowPrimary () => throw new InvalidOperationException("primary");
    }

    private sealed class LifetimeService : IDisposable
    {
        public int DisposeCount { get; private set; }

        public void Dispose () => DisposeCount++;
    }

    private sealed class ThrowingAbortAndDisposeAction : IBehaviorAction<LifetimeContext>, IBehaviorAbortable<LifetimeContext>, IDisposable
    {
        private readonly List<string> events;
        private readonly LifetimeService service;

        public ThrowingAbortAndDisposeAction (List<string> events, LifetimeService service)
        {
            this.events = events;
            this.service = service;
        }

        public BehaviorStatus Tick (in BehaviorTaskContext<LifetimeContext> taskContext) => BehaviorStatus.Running;

        public void Abort (in BehaviorTaskContext<LifetimeContext> taskContext, BehaviorAbortReason reason, NodeFault? fault)
        {
            events.Add("abort");
            throw new InvalidOperationException("abort");
        }

        public void Dispose ()
        {
            _ = service;
            events.Add("dispose:first");
            throw new InvalidOperationException("dispose:first");
        }
    }

    private sealed class SecondDisposableAction : IBehaviorAction<LifetimeContext>, IDisposable
    {
        private readonly List<string> events;

        public SecondDisposableAction (List<string> events) => this.events = events;

        public BehaviorStatus Tick (in BehaviorTaskContext<LifetimeContext> taskContext) => BehaviorStatus.Success;

        public void Dispose () => events.Add("dispose:second");
    }

    private sealed class RunningDisposableAction : IBehaviorAction<object>, IDisposable
    {
        private readonly List<string> events;

        public RunningDisposableAction (List<string> events) => this.events = events;

        public BehaviorStatus Tick (in BehaviorTaskContext<object> taskContext) => BehaviorStatus.Running;

        public void Dispose () => events.Add("dispose:running");
    }
}
