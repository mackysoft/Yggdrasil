using System;
using System.Collections.Generic;
using MackySoft.Yggdrasil.Definitions;
using MackySoft.Yggdrasil.Execution;
using MackySoft.Yggdrasil.Runtime;
using MackySoft.Yggdrasil.Tasks;
using Xunit;

namespace MackySoft.Yggdrasil.Tests;

public sealed class RunnerIsolationContractTests
{
    [Fact]
    public void Runners_created_from_one_compiled_tree_use_independent_context_state ()
    {
        BehaviorTreeDefinition<List<string>> definition = BehaviorTree.Define<List<string>>(tree => tree.Action<CountAction>());
        var tree = definition.Compile(CreateResolver());
        using BehaviorTreeRunner<List<string>> first = tree.CreateRunner();
        using BehaviorTreeRunner<List<string>> second = tree.CreateRunner();
        List<string> firstEvents = [];
        List<string> secondEvents = [];

        Assert.Equal(BehaviorStatus.Running, first.Tick(firstEvents));
        Assert.Equal(BehaviorStatus.Running, second.Tick(secondEvents));
        Assert.Equal(BehaviorStatus.Success, first.Tick(firstEvents));
        Assert.Equal(BehaviorStatus.Success, second.Tick(secondEvents));

        Assert.Equal(["step:1", "step:2"], firstEvents);
        Assert.Equal(["step:1", "step:2"], secondEvents);
    }

    private static IBehaviorTaskResolver CreateResolver () => BehaviorTaskResolvers.Create(type => Activator.CreateInstance(type, nonPublic: true)!);

    private sealed class CountAction : IBehaviorAction<List<string>>
    {
        public BehaviorStatus Tick (in BehaviorTaskContext<List<string>> taskContext)
        {
            int steps = taskContext.Context.Count + 1;
            taskContext.Context.Add($"step:{steps}");
            return steps == 1 ? BehaviorStatus.Running : BehaviorStatus.Success;
        }
    }
}
