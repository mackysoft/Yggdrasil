using System;
using System.Buffers;
using System.Collections.Generic;
using MackySoft.Yggdrasil.Definitions;
using MackySoft.Yggdrasil.Execution;
using MackySoft.Yggdrasil.Persistence.MessagePack;
using MackySoft.Yggdrasil.Runtime;
using MackySoft.Yggdrasil.Runtime.State;
using MessagePack;
using MessagePack.Resolvers;
using Xunit;

namespace MackySoft.Yggdrasil.Tests;

public sealed class StatePersistenceContractTests
{
    private static readonly MessagePackSerializerOptions Options = MessagePackSerializerOptions.Standard
        .WithResolver(CompositeResolver.Create(YggdrasilMessagePackResolver.Instance, StandardResolver.Instance))
        .WithSecurity(MessagePackSecurity.UntrustedData);

    [Fact]
    public void Control_state_restores_a_sequence_against_a_fresh_code_definition_without_repeating_completed_actions ()
    {
        using var source = CreateDefinition().Compile().CreateRunner();
        List<string> context = [];
        Assert.Equal(BehaviorStatus.Running, source.Tick(context));
        var captured = source.CaptureState();
        byte[] bytes = MessagePackSerializer.Serialize(captured, Options);
        Assert.Equal("{\"State\":1,\"RunningPath\":[1]}", MessagePackSerializer.ConvertToJson(bytes));
        var transported = MessagePackSerializer.Deserialize<BehaviorRunnerControlState>(bytes, Options);
        using var restored = CreateDefinition().Compile().RestoreRunner(transported).GetValueOrThrow();
        List<string> restoredContext = [.. context];
        Assert.Equal(BehaviorStatus.Success, source.Tick(context));
        Assert.Equal(BehaviorStatus.Success, restored.Tick(restoredContext));
        Assert.Equal(new[] { "start", "work", "work", "finish" }, restoredContext);
        Assert.Equal(context, restoredContext);
        Assert.Equal(new[] { 1 }, captured.RunningPath);
    }

    [Fact]
    public void Pending_update_blocks_capture_without_applying_or_discarding_the_update ()
    {
        var definition = CreateDefinition();
        using var source = definition.Compile().CreateRunner();
        List<string> context = [];
        source.Tick(context);
        var pending = definition.Compile();
        source.RequestUpdate(pending);
        Assert.Throws<InvalidOperationException>(() => source.CaptureState());
        Assert.Same(pending, source.PendingTree);
        Assert.Equal(new[] { "start", "work" }, context);
        source.Tick(context);
        Assert.Same(pending, source.CurrentTree);
        Assert.Null(source.PendingTree);
        Assert.Equal(BehaviorRunnerState.Ready, source.CaptureState().State);
    }

    [Fact]
    public void Ordinary_state_arrays_round_trip_in_input_order ()
    {
        BehaviorRunnerControlState[] states = [
            new(BehaviorRunnerState.Running, [1]), new(BehaviorRunnerState.Ready, [])];
        var loaded = MessagePackSerializer.Deserialize<BehaviorRunnerControlState[]>(MessagePackSerializer.Serialize(states, Options), Options);
        var tree = CreateDefinition().Compile();
        using var running = tree.RestoreRunner(loaded[0]).GetValueOrThrow();
        using var ready = tree.RestoreRunner(loaded[1]).GetValueOrThrow();
        List<string> first = ["start", "work"];
        List<string> second = [];
        Assert.Equal(BehaviorStatus.Success, running.Tick(first));
        Assert.Equal(BehaviorStatus.Running, ready.Tick(second));
        Assert.Equal(new[] { "start", "work" }, second);
        ready.Shutdown(second);
    }

    [Theory]
    [InlineData("{\"State\":0}")]
    [InlineData("{\"State\":0,\"State\":0}")]
    [InlineData("{\"State\":0,\"Unknown\":[]}")]
    [InlineData("{\"State\":0,\"RunningPath\":null}")]
    [InlineData("{\"State\":0,\"RunningPath\":[\"1\"]}")]
    public void Message_pack_rejects_incomplete_or_malformed_control_state (string json)
    {
        byte[] bytes = MessagePackSerializer.ConvertFromJson(json);
        Assert.Throws<MessagePackSerializationException>(() => MessagePackSerializer.Deserialize<BehaviorRunnerControlState>(bytes, Options));
    }

    [Fact]
    public void Message_pack_accepts_fields_in_either_order ()
    {
        byte[] bytes = MessagePackSerializer.ConvertFromJson("{\"RunningPath\":[1],\"State\":1}");
        var loaded = MessagePackSerializer.Deserialize<BehaviorRunnerControlState>(bytes, Options);
        using var runner = CreateDefinition().Compile().RestoreRunner(loaded).GetValueOrThrow();
        List<string> context = ["start", "work"];
        Assert.Equal(BehaviorStatus.Success, runner.Tick(context));
    }

    [Theory]
    [InlineData("{\"State\":1,\"RunningPath\":[1]}")]
    [InlineData("{\"RunningPath\":[1],\"State\":1}")]
    public void Message_pack_reads_keys_and_paths_across_input_segments (string json)
    {
        byte[] bytes = MessagePackSerializer.ConvertFromJson(json);
        var first = new Segment(bytes.AsMemory(0, 1));
        var last = first;
        for (int i = 1; i < bytes.Length; i++)
        {
            last = last.Append(bytes.AsMemory(i, 1));
        }
        var input = new ReadOnlySequence<byte>(first, 0, last, last.Memory.Length);
        var loaded = MessagePackSerializer.Deserialize<BehaviorRunnerControlState>(input, Options);
        using var runner = CreateDefinition().Compile().RestoreRunner(loaded).GetValueOrThrow();
        List<string> context = ["start", "work"];
        Assert.Equal(BehaviorStatus.Success, runner.Tick(context));
        Assert.Equal(new[] { "start", "work", "work", "finish" }, context);
    }

    [Fact]
    public void Message_pack_rejects_a_truncated_path_before_allocating_its_advertised_length ()
    {
        var buffer = new ArrayBufferWriter<byte>();
        var writer = new MessagePackWriter(buffer);
        writer.WriteMapHeader(2);
        writer.Write("State");
        writer.Write(1);
        writer.Write("RunningPath");
        writer.WriteArrayHeader(int.MaxValue);
        writer.Flush();
        byte[] bytes = buffer.WrittenSpan.ToArray();
        Assert.Throws<MessagePackSerializationException>(() => MessagePackSerializer.Deserialize<BehaviorRunnerControlState>(bytes, Options));
    }

    [Fact]
    public void Message_pack_writes_control_state_to_a_reused_buffer_without_allocating ()
    {
        var state = new BehaviorRunnerControlState(BehaviorRunnerState.Running, [1, 0, 2]);
        var formatter = Options.Resolver.GetFormatterWithVerify<BehaviorRunnerControlState>();
        var buffer = new ArrayBufferWriter<byte>(256);
        for (int i = 0; i < 100; i++)
        {
            buffer.Clear();
            var warm = new MessagePackWriter(buffer);
            formatter.Serialize(ref warm, state, Options);
            warm.Flush();
        }

        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 1000; i++)
        {
            buffer.Clear();
            var writer = new MessagePackWriter(buffer);
            formatter.Serialize(ref writer, state, Options);
            writer.Flush();
        }
        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        Assert.Equal(0, allocated);
        var loaded = MessagePackSerializer.Deserialize<BehaviorRunnerControlState>(buffer.WrittenMemory, Options);
        Assert.Equal(state.State, loaded.State);
        Assert.Equal(state.RunningPath, loaded.RunningPath);
    }

    private sealed class Segment : ReadOnlySequenceSegment<byte>
    {
        internal Segment (ReadOnlyMemory<byte> memory) => Memory = memory;

        internal Segment Append (ReadOnlyMemory<byte> memory)
        {
            var next = new Segment(memory) { RunningIndex = RunningIndex + Memory.Length };
            Next = next;
            return next;
        }
    }

    private static BehaviorTreeDefinition<List<string>> CreateDefinition () => BehaviorTree.Define<List<string>>(builder => builder.Sequence(sequence =>
    {
        sequence.Action(static (in BehaviorTaskContext<List<string>> taskContext) => { taskContext.Context.Add("start"); return BehaviorStatus.Success; });
        sequence.Action(static (in BehaviorTaskContext<List<string>> taskContext) => { taskContext.Context.Add("work"); return taskContext.Context.Count < 3 ? BehaviorStatus.Running : BehaviorStatus.Success; });
        sequence.Action(static (in BehaviorTaskContext<List<string>> taskContext) => { taskContext.Context.Add("finish"); return BehaviorStatus.Success; });
    }));
}
