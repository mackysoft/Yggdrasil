using System;
using MackySoft.Yggdrasil.Definitions.Nodes;
using MackySoft.Yggdrasil.Execution;
using MackySoft.Yggdrasil.Tasks;
using Xunit;

namespace MackySoft.Yggdrasil.Tests;

public sealed class ConstructionFailureContractTests
{
    [Theory]
    [InlineData(NodeKind.Action, false)]
    [InlineData(NodeKind.Action, true)]
    [InlineData(NodeKind.Condition, false)]
    [InlineData(NodeKind.Condition, true)]
    [InlineData(NodeKind.When, false)]
    [InlineData(NodeKind.When, true)]
    public void A_caught_null_task_type_prevents_a_partial_definition_from_being_published (NodeKind kind, bool hasArguments)
    {
        AssertCannotComplete(builder =>
        {
            switch (kind)
            {
                case NodeKind.Action:
                    if (hasArguments)
                    {
                        builder.Action((Type)null!, typeof(int), 0);
                    }
                    else
                    {
                        builder.Action((Type)null!);
                    }
                    break;
                case NodeKind.Condition:
                    if (hasArguments)
                    {
                        builder.Condition((Type)null!, typeof(int), 0);
                    }
                    else
                    {
                        builder.Condition((Type)null!);
                    }
                    break;
                case NodeKind.When:
                    if (hasArguments)
                    {
                        builder.When((Type)null!, typeof(int), 0, child => child.Action<SuccessAction>());
                    }
                    else
                    {
                        builder.When((Type)null!, child => child.Action<SuccessAction>());
                    }
                    break;
            }
        });
    }

    [Theory]
    [InlineData(NodeKind.Action)]
    [InlineData(NodeKind.Condition)]
    [InlineData(NodeKind.When)]
    public void A_caught_null_argument_type_prevents_a_partial_definition_from_being_published (NodeKind kind)
    {
        AssertCannotComplete(builder =>
        {
            switch (kind)
            {
                case NodeKind.Action:
                    builder.Action(typeof(SuccessAction), null!, 0);
                    break;
                case NodeKind.Condition:
                    builder.Condition(typeof(TrueCondition), null!, 0);
                    break;
                case NodeKind.When:
                    builder.When(typeof(TrueCondition), null!, 0, child => child.Action<SuccessAction>());
                    break;
            }
        });
    }

    private static void AssertCannotComplete (Action<BehaviorTreeBuilder<object>> invalidOperation)
    {
        ArgumentNullException? caught = null;
        ArgumentNullException failure = Assert.Throws<ArgumentNullException>(() => BehaviorTree.Define<object>(tree => tree.Sequence(children =>
        {
            children.Action<SuccessAction>();
            try
            {
                invalidOperation(children);
            }
            catch (ArgumentNullException exception)
            {
                caught = exception;
            }
        })));

        Assert.Same(caught, failure);
    }

    private sealed class SuccessAction : IBehaviorAction<object>
    {
        public BehaviorStatus Tick (in BehaviorTaskContext<object> taskContext) => BehaviorStatus.Success;
    }

    private sealed class TrueCondition : IBehaviorCondition<object>
    {
        public bool Evaluate (in BehaviorTaskContext<object> taskContext) => true;
    }
}
