using System.Collections.Generic;
using MackySoft.Yggdrasil.Definitions;
using MackySoft.Yggdrasil.Definitions.Nodes;
using MackySoft.Yggdrasil.Diagnostics;
using MackySoft.Yggdrasil.Execution;
using MackySoft.Yggdrasil.Runtime;
using MackySoft.Yggdrasil.Tasks;
using Xunit;

namespace MackySoft.Yggdrasil.Tests;

public sealed class ConditionalBranchContractTests
{
    [Theory]
    [InlineData(NodeKind.When)]
    [InlineData(NodeKind.Sequence)]
    [InlineData(NodeKind.Selector)]
    public void Losing_a_condition_aborts_the_running_branch_once_and_leaves_a_restorable_snapshot (NodeKind parent)
    {
        ConditionContext context = new();
        BehaviorTreeDefinition<ConditionContext> definition = Define(parent);
        using BehaviorTreeRunner<ConditionContext> runner = definition.Compile().CreateRunner();
        try
        {
            Assert.Equal(BehaviorStatus.Running, runner.Tick(context));
            context.Enabled = false;
            BehaviorStatus expected = parent == NodeKind.Selector ? BehaviorStatus.Running : BehaviorStatus.Failure;

            Assert.Equal(expected, runner.Tick(context));
            Assert.Equal(["action", "condition"], context.Aborted);
            Assert.All(context.Reasons, reason => Assert.Equal(BehaviorAbortReason.BranchChanged, reason));
            Assert.Equal(expected, runner.Tick(context));
            Assert.Equal(2, context.Aborted.Count);

            var restored = runner.CurrentTree.RestoreRunner(runner.CaptureState());
            Assert.True(restored.IsSuccess, string.Join(" | ", restored.Diagnostics));
            using BehaviorTreeRunner<ConditionContext> resumed = restored.Value;
            try
            {
                Assert.Equal(expected, resumed.Tick(context));
                Assert.Equal(2, context.Aborted.Count);
            }
            finally
            {
                resumed.Shutdown(context);
            }
        }
        finally
        {
            runner.Shutdown(context);
        }
    }

    [Theory]
    [InlineData(BehaviorStatus.Success)]
    [InlineData(BehaviorStatus.Failure)]
    public void A_child_that_finishes_while_its_condition_holds_is_not_aborted (BehaviorStatus completion)
    {
        ConditionContext context = new();
        using BehaviorTreeRunner<ConditionContext> runner = Define(NodeKind.When).Compile().CreateRunner();
        try
        {
            Assert.Equal(BehaviorStatus.Running, runner.Tick(context));
            context.PrimaryStatus = completion;

            Assert.Equal(completion, runner.Tick(context));
            Assert.Empty(context.Aborted);
            var restored = runner.CurrentTree.RestoreRunner(runner.CaptureState());
            Assert.True(restored.IsSuccess, string.Join(" | ", restored.Diagnostics));
            restored.Value.Dispose();
        }
        finally
        {
            runner.Shutdown(context);
        }
    }

    private static BehaviorTreeDefinition<ConditionContext> Define (NodeKind parent)
    {
        return BehaviorTree.Define<ConditionContext>(tree =>
        {
            static void AddBranch (BehaviorTreeBuilder<ConditionContext> branch) =>
                branch.When<EnabledCondition>(child => child.Sequence(sequence => sequence.Action<PrimaryAction>()));

            if (parent == NodeKind.When)
            {
                AddBranch(tree);
            }
            else if (parent == NodeKind.Sequence)
            {
                tree.Sequence(AddBranch);
            }
            else
            {
                tree.Selector(selector =>
                {
                    AddBranch(selector);
                    selector.Action<FallbackAction>();
                });
            }
        });
    }

    private sealed class ConditionContext
    {
        public bool Enabled { get; set; } = true;
        public BehaviorStatus PrimaryStatus { get; set; } = BehaviorStatus.Running;
        public List<string> Aborted { get; } = [];
        public List<BehaviorAbortReason> Reasons { get; } = [];
    }

    private sealed class EnabledCondition : IBehaviorCondition<ConditionContext>, IBehaviorAbortable<ConditionContext>
    {
        public bool Evaluate (in BehaviorTaskContext<ConditionContext> taskContext) => taskContext.Context.Enabled;

        public void Abort (in BehaviorTaskContext<ConditionContext> taskContext, BehaviorAbortReason reason, NodeFault? fault)
        {
            taskContext.Context.Aborted.Add("condition");
            taskContext.Context.Reasons.Add(reason);
        }
    }

    private sealed class PrimaryAction : IBehaviorAction<ConditionContext>, IBehaviorAbortable<ConditionContext>
    {
        public BehaviorStatus Tick (in BehaviorTaskContext<ConditionContext> taskContext) => taskContext.Context.PrimaryStatus;

        public void Abort (in BehaviorTaskContext<ConditionContext> taskContext, BehaviorAbortReason reason, NodeFault? fault)
        {
            taskContext.Context.Aborted.Add("action");
            taskContext.Context.Reasons.Add(reason);
        }
    }

    private sealed class FallbackAction : IBehaviorAction<ConditionContext>
    {
        public BehaviorStatus Tick (in BehaviorTaskContext<ConditionContext> taskContext) => BehaviorStatus.Running;
    }
}
