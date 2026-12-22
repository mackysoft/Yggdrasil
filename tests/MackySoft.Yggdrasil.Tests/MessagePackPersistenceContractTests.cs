#nullable enable
using System;
using System.Collections.Generic;
using MackySoft.Yggdrasil.Definitions;
using MackySoft.Yggdrasil.Diagnostics;
using MackySoft.Yggdrasil.Execution;
using MackySoft.Yggdrasil.Persistence.MessagePack;
using MackySoft.Yggdrasil.Runtime;
using MackySoft.Yggdrasil.Tasks;
using MessagePack;
using Xunit;

namespace MackySoft.Yggdrasil.Tests;

public sealed partial class MessagePackPersistenceContractTests
{
    [Fact]
    public void Reading_a_definition_does_not_construct_or_execute_its_tasks ()
    {
        ObservedAction.Constructions = 0;
        ObservedAction.Evaluations = 0;
        var definition = BehaviorTree.Define<object>(builder => builder.Action<ObservedAction>());
        var loaded = RoundTrip(definition, CreateOptions());
        Assert.Equal(0, ObservedAction.Constructions);
        Assert.Equal(0, ObservedAction.Evaluations);
        var tree = loaded.Compile();
        Assert.Equal(1, ObservedAction.Constructions);
        using var runner = tree.CreateRunner();
        Assert.Equal(0, ObservedAction.Evaluations);
        Assert.Equal(BehaviorStatus.Success, runner.Tick(new object()));
        Assert.Equal(1, ObservedAction.Evaluations);
    }

    [Fact]
    public void Native_message_pack_round_trips_definitions_with_primitive_generic_nested_and_nullable_arguments ()
    {
        BehaviorTreeDefinition<List<string>> definition = CreateArgumentDefinition();
        MessagePackSerializerOptions options = CreateOptions();

        BehaviorTreeDefinition<List<string>> restoredDefinition = RoundTrip(definition, options);
        Assert.Equal(["7", "3", "none"], Collect(restoredDefinition.Compile()));
    }

    [Fact]
    public void Default_message_pack_options_reject_a_direct_task_delegate_without_disrupting_execution ()
    {
        BehaviorAction<List<string>> action = static (in BehaviorTaskContext<List<string>> taskContext) =>
        {
            taskContext.Context.Add("run");
            return BehaviorStatus.Success;
        };
        BehaviorTreeDefinition<List<string>> definition = BehaviorTree.Define<List<string>>(builder => builder.Action(action));

        Assert.Throws<MessagePackSerializationException>(() => MessagePackSerializer.Serialize(definition, CreateOptions()));
        Assert.Equal(["run"], Collect(definition.Compile()));
    }

    [Fact]
    public void A_host_task_source_formatter_can_round_trip_a_direct_task_delegate ()
    {
        BehaviorTreeDefinition<List<string>> definition = BehaviorTree.Define<List<string>>(builder => builder.Action(HostDelegate));
        MessagePackSerializerOptions options = new(MessagePackFormatterFactory.Combine(
            new HostTaskSourceFactory(), YggdrasilMessagePackFormatterFactory.ForDefinitions(), MessagePackFormatterFactory.Default));

        BehaviorTreeDefinition<List<string>> restored = RoundTrip(definition, options);

        Assert.Equal(["host delegate"], Collect(restored.Compile()));
    }

    [Fact]
    public void A_definition_cannot_request_an_unregistered_task_or_argument_type ()
    {
        var definition = BehaviorTree.Define<List<string>>(builder => builder.Action<NumberAction, int>(7));
        byte[] bytes = MessagePackSerializer.Serialize(definition, CreateOptions());
        foreach (Type allowed in new[] { typeof(NumberAction), typeof(int) })
        {
            MessagePackSerializerOptions restricted = new(MessagePackFormatterFactory.Combine(
                YggdrasilMessagePackFormatterFactory.ForDefinitions(allowed), MessagePackFormatterFactory.Default));

            Assert.Throws<MessagePackSerializationException>(() => MessagePackSerializer.Deserialize<BehaviorTreeDefinition<List<string>>>(bytes, restricted));
            Assert.Throws<MessagePackSerializationException>(() => MessagePackSerializer.Serialize(definition, restricted));
        }
    }

    [Fact]
    public void A_definition_respects_the_host_depth_limit_in_both_directions ()
    {
        var definition = CreateArgumentDefinition();
        MessagePackSerializerOptions options = CreateOptions();
        byte[] bytes = MessagePackSerializer.Serialize(definition, options);
        MessagePackSerializerOptions shallow = options with { MaxDepth = 2 };

        Assert.Throws<MessagePackSerializationException>(() => MessagePackSerializer.Serialize(definition, shallow));
        Assert.Throws<MessagePackSerializationException>(() => MessagePackSerializer.Deserialize<BehaviorTreeDefinition<List<string>>>(bytes, shallow));
    }

    private static BehaviorTreeDefinition<List<string>> CreateArgumentDefinition () => BehaviorTree.Define<List<string>>(builder => builder.Sequence(children =>
    {
        children.Action<NumberAction, int>(7);
        children.Action<NestedAction, Dictionary<string, List<int>>>(new Dictionary<string, List<int>> { ["values"] = [1, 2, 3] });
        children.Action<NullableAction, int?>(null);
    }));

    private static List<string> Collect (CompiledTree<List<string>> tree)
    {
        using BehaviorTreeRunner<List<string>> runner = tree.CreateRunner();
        List<string> values = [];
        Assert.Equal(BehaviorStatus.Success, runner.Tick(values));
        return values;
    }

    private static BehaviorStatus HostDelegate (in BehaviorTaskContext<List<string>> taskContext)
    {
        taskContext.Context.Add("host delegate");
        return BehaviorStatus.Success;
    }

    private static MessagePackSerializerOptions CreateOptions () => new(MessagePackFormatterFactory.Combine(
        YggdrasilMessagePackFormatterFactory.ForDefinitions(
            typeof(ObservedAction), typeof(NumberAction), typeof(NestedAction), typeof(NullableAction),
            typeof(int), typeof(Dictionary<string, List<int>>), typeof(int?)),
        MessagePackFormatterFactory.Default));

    private static T RoundTrip<T> (T value, MessagePackSerializerOptions options) => MessagePackSerializer.Deserialize<T>(MessagePackSerializer.Serialize(value, options), options);

    private static T Require<T> (BehaviorResult<T> result)
    {
        Assert.True(result.IsSuccess, string.Join(" | ", result.Diagnostics));
        return result.Value!;
    }

    private sealed class NumberAction : IBehaviorAction<List<string>, int>
    {
        public BehaviorStatus Tick (in BehaviorTaskContext<List<string>> taskContext, in int value)
        {
            taskContext.Context.Add(value.ToString());
            return BehaviorStatus.Success;
        }
    }

    private sealed class NestedAction : IBehaviorAction<List<string>, Dictionary<string, List<int>>>
    {
        public BehaviorStatus Tick (in BehaviorTaskContext<List<string>> taskContext, in Dictionary<string, List<int>> value)
        {
            taskContext.Context.Add(value["values"].Count.ToString());
            return BehaviorStatus.Success;
        }
    }

    private sealed class NullableAction : IBehaviorAction<List<string>, int?>
    {
        public BehaviorStatus Tick (in BehaviorTaskContext<List<string>> taskContext, in int? value)
        {
            taskContext.Context.Add(value?.ToString() ?? "none");
            return BehaviorStatus.Success;
        }
    }

    private sealed class ObservedAction : IBehaviorAction<object>
    {
        public static int Constructions { get; set; }
        public static int Evaluations { get; set; }
        public ObservedAction () => Constructions++;
        public BehaviorStatus Tick (in BehaviorTaskContext<object> taskContext)
        {
            Evaluations++;
            return BehaviorStatus.Success;
        }
    }

    private sealed partial class HostTaskSourceFactory : MessagePackFormatterFactory
    {
        public override object? CreateFormatter<TWriteBuffer, TReadBuffer> (Type type) =>
            type == typeof(BehaviorTaskSource) ? new HostTaskSourceFormatter<TWriteBuffer, TReadBuffer>() : null;
    }

    private sealed partial class HostTaskSourceFormatter<TWriteBuffer, TReadBuffer> : IMessagePackFormatter<TWriteBuffer, TReadBuffer, BehaviorTaskSource?>
    {
        public void Initialize (MessagePackFormatterResolver resolver)
        {
        }

        public void Serialize (ref TWriteBuffer writer, ref SerializeState state, BehaviorTaskSource? value)
        {
            if (value == null || !Equals(value.TaskDelegate, (BehaviorAction<List<string>>)HostDelegate))
            {
                throw new MessagePackSerializationException("The host formatter only accepts its configured delegate.");
            }
            writer.WriteNil();
        }

        public void Deserialize (ref TReadBuffer reader, ref DeserializeState state, ref BehaviorTaskSource? value)
        {
            reader.Skip();
            value = BehaviorTaskSource.FromDelegate((BehaviorAction<List<string>>)HostDelegate);
        }
    }
}
