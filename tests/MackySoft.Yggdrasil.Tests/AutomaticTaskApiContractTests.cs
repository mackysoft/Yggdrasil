using System;
using System.Collections.Generic;
using MackySoft.Yggdrasil.Definitions;
using MackySoft.Yggdrasil.Execution;
using MackySoft.Yggdrasil.Runtime;
using MackySoft.Yggdrasil.Tasks;
using Xunit;

namespace MackySoft.Yggdrasil.Tests;

public sealed class AutomaticTaskApiContractTests
{
    [Fact]
    public void Definition_runs_typed_generic_argument_and_delegate_tasks_without_extra_setup ()
    {
        BehaviorTreeDefinition<List<string>> definition = BehaviorTree.Define<List<string>>(tree =>
            tree.Sequence(sequence =>
            {
                sequence.Action<PlainAction>();
                sequence.Action<GenericAction<string>, string>("generic");
                sequence.Action<ArgumentAction, int>(7);
                sequence.Action(static (in BehaviorTaskContext<List<string>> taskContext) =>
                {
                    taskContext.Context.Add("delegate");
                    return BehaviorStatus.Success;
                });
            }));
        IBehaviorTaskResolver resolver = BehaviorTaskResolvers.Create(type => Activator.CreateInstance(type, nonPublic: true)!);
        using BehaviorTreeRunner<List<string>> runner = definition.Compile(resolver).CreateRunner();
        List<string> events = [];

        Assert.Equal(BehaviorStatus.Success, runner.Tick(events));

        Assert.Equal(["plain", "generic", "argument:7", "delegate"], events);
    }

    [Fact]
    public void Resolver_resolves_each_task_type_once_for_all_placements_and_runners ()
    {
        BehaviorTreeDefinition<List<int>> definition = BehaviorTree.Define<List<int>>(tree =>
            tree.Sequence(sequence =>
            {
                sequence.Action<InstanceAction>();
                sequence.Action<InstanceAction>();
            }));
        List<InstanceAction> created = [];
        IBehaviorTaskResolver resolver = BehaviorTaskResolvers.Create(type =>
        {
            Assert.Equal(typeof(InstanceAction), type);
            InstanceAction task = new(created.Count + 1);
            created.Add(task);
            return task;
        });
        var tree = definition.Compile(resolver);
        using BehaviorTreeRunner<List<int>> first = tree.CreateRunner();
        using BehaviorTreeRunner<List<int>> second = tree.CreateRunner();
        List<int> firstEvents = [];
        List<int> secondEvents = [];

        Assert.Equal(BehaviorStatus.Success, first.Tick(firstEvents));
        Assert.Equal(BehaviorStatus.Success, second.Tick(secondEvents));

        Assert.Single(created);
        Assert.Equal([1, 1], firstEvents);
        Assert.Equal([1, 1], secondEvents);
    }

    [Fact]
    public void Compilation_rejects_the_wrong_task_type_without_disposing_the_host_object ()
    {
        BehaviorTreeDefinition<object> definition = BehaviorTree.Define<object>(tree => tree.Action<ExpectedAction>());
        DisposableWrongAction created = new();
        IBehaviorTaskResolver resolver = BehaviorTaskResolvers.Create(_ => created);

        InvalidOperationException exception = Assert.Throws<InvalidOperationException>(() => definition.Compile(resolver).CreateRunner());

        Assert.Contains(nameof(ExpectedAction), exception.Message);
        Assert.Equal(0, created.DisposeCount);
    }

    private sealed class PlainAction : IBehaviorAction<List<string>>
    {
        public BehaviorStatus Tick (in BehaviorTaskContext<List<string>> taskContext)
        {
            taskContext.Context.Add("plain");
            return BehaviorStatus.Success;
        }
    }

    private sealed class GenericAction<T> : IBehaviorAction<List<string>, T>
    {
        public BehaviorStatus Tick (in BehaviorTaskContext<List<string>> taskContext, in T arguments)
        {
            taskContext.Context.Add(arguments!.ToString()!);
            return BehaviorStatus.Success;
        }
    }

    private sealed class ArgumentAction : IBehaviorAction<List<string>, int>
    {
        public BehaviorStatus Tick (in BehaviorTaskContext<List<string>> taskContext, in int arguments)
        {
            taskContext.Context.Add($"argument:{arguments}");
            return BehaviorStatus.Success;
        }
    }

    private sealed class InstanceAction : IBehaviorAction<List<int>>
    {
        private readonly int instance;

        public InstanceAction (int instance) => this.instance = instance;

        public BehaviorStatus Tick (in BehaviorTaskContext<List<int>> taskContext)
        {
            taskContext.Context.Add(instance);
            return BehaviorStatus.Success;
        }
    }

    private sealed class ExpectedAction : IBehaviorAction<object>
    {
        public BehaviorStatus Tick (in BehaviorTaskContext<object> taskContext) => BehaviorStatus.Success;
    }

    private sealed class DisposableWrongAction : IDisposable
    {
        public int DisposeCount { get; private set; }

        public void Dispose () => DisposeCount++;
    }
}
