using System;
using MackySoft.Yggdrasil.Definitions.Values;
using MackySoft.Yggdrasil.Execution;
using MackySoft.Yggdrasil.Tasks;
using Xunit;

namespace MackySoft.Yggdrasil.Tests;

public sealed class FixedArgumentsContractTests
{
    [Fact]
    public void Typed_argument_reads_preserve_values_without_allocating ()
    {
        var arguments = BehaviorFixedArguments.Create(42);
        var definition = BehaviorTree.Define<object>(builder => builder.Action<WithArguments, int>(42));
        var document = BehaviorTreeDocument<object>.Open(definition);
        var node = document.GetTaskNode<int>(definition.Root.Id);
        for (int i = 0; i < 100; i++)
        {
            _ = arguments.GetValue<int>();
            _ = node.GetArguments();
        }

        int total = 0;
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 1000; i++)
        {
            total += arguments.GetValue<int>() + node.GetArguments();
        }
        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        Assert.Equal(84000, total);
        Assert.Equal(0, allocated);
    }

    [Fact]
    public void Typed_reads_preserve_nullable_and_reference_values_and_require_the_declared_type ()
    {
        object reference = new();
        Assert.Same(reference, BehaviorFixedArguments.Create(reference).GetValue<object>());
        Assert.Null(BehaviorFixedArguments.Create<int?>(null).GetValue<int?>());
        Assert.Equal(42, BehaviorFixedArguments.Create<int?>(42).GetValue<int?>());
        Assert.Throws<InvalidOperationException>(() => BehaviorFixedArguments.Create(42).GetValue<long>());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Boxed_value_arguments_remain_independent_when_declared_as_an_interface (bool dynamic)
    {
        IMutableValue original = new MutableValue { Value = 42 };
        var arguments = dynamic
            ? BehaviorFixedArguments.Create(typeof(IMutableValue), original).GetValueOrThrow()
            : BehaviorFixedArguments.Create(original);
        original.Value = -1;
        IMutableValue read = arguments.GetValue<IMutableValue>();
        Assert.Equal(42, read.Value);
        read.Value = -2;
        var untyped = (IMutableValue)arguments.GetValue()!;
        Assert.Equal(42, untyped.Value);
        untyped.Value = -3;
        Assert.Equal(42, arguments.GetValue<IMutableValue>().Value);

        var concrete = BehaviorFixedArguments.Create(new MutableValue { Value = 42 });
        MutableValue copy = concrete.GetValue<MutableValue>();
        copy.Value = -4;
        Assert.Equal(42, concrete.GetValue<MutableValue>().Value);
    }

    private interface IMutableValue
    {
        int Value { get; set; }
    }

    private struct MutableValue : IMutableValue
    {
        public int Value { get; set; }
    }

    private sealed class WithArguments : IBehaviorAction<object, int>
    {
        public BehaviorStatus Tick (in BehaviorTaskContext<object> taskContext, in int value) => BehaviorStatus.Success;
    }
}
