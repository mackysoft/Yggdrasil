using System;
using System.Collections.Concurrent;
using MackySoft.Yggdrasil.Definitions.Values;
using MessagePack;

namespace MackySoft.Yggdrasil.Persistence.MessagePack
{
    internal sealed partial class BehaviorFixedArgumentsFormatter<TWriteBuffer, TReadBuffer>
        : IMessagePackFormatter<TWriteBuffer, TReadBuffer, BehaviorFixedArguments?>
    {
        private readonly ConcurrentDictionary<Type, ArgumentFormatter> arguments = new();
        private MessagePackFormatterResolver resolver = null!;
        private IMessagePackFormatter<TWriteBuffer, TReadBuffer, Type?> typeFormatter = null!;

        public void Initialize (MessagePackFormatterResolver resolver)
        {
            this.resolver = resolver;
            typeFormatter = resolver.GetFormatter<TWriteBuffer, TReadBuffer, Type?>();
        }

        public void Serialize (ref TWriteBuffer writer, ref SerializeState state, BehaviorFixedArguments? value)
        {
            if (value == null)
            {
                writer.WriteNil();
                return;
            }

            state.Enter();
            writer.WriteArrayHeader(2);
            typeFormatter.Serialize(ref writer, ref state, value.ValueType);
            arguments.GetOrAdd(value.ValueType, CreateFormatter).Write(ref writer, ref state, value.GetValue());
            state.Exit();
        }

        public void Deserialize (ref TReadBuffer reader, ref DeserializeState state, ref BehaviorFixedArguments? value)
        {
            if (reader.TryReadNil())
            {
                value = null;
                return;
            }

            state.Enter();
            MessagePackFormatterAccess.RequireArrayLength(reader.ReadArrayHeader(ref state), 2);
            Type? valueType = null;
            typeFormatter.Deserialize(ref reader, ref state, ref valueType);
            if (valueType == null)
            {
                throw new MessagePackSerializationException("A fixed argument type is required.");
            }
            object? argument = arguments.GetOrAdd(valueType, CreateFormatter).Read(ref reader, ref state);
            state.Exit();
            var created = BehaviorFixedArguments.Create(valueType, argument);
            value = created.IsSuccess
                ? created.Value!
                : throw new MessagePackSerializationException("The persisted fixed arguments are invalid.");
        }

        private ArgumentFormatter CreateFormatter (Type type)
        {
            // Keep the enclosing message's depth budget and the host's formatters for the runtime argument type.
            Type formatter = typeof(TypedArgumentFormatter<>).GetGenericTypeDefinition()
                .MakeGenericType(typeof(TWriteBuffer), typeof(TReadBuffer), type);
            return (ArgumentFormatter)Activator.CreateInstance(formatter, resolver)!;
        }

        private abstract class ArgumentFormatter
        {
            internal abstract void Write (ref TWriteBuffer writer, ref SerializeState state, object? value);
            internal abstract object? Read (ref TReadBuffer reader, ref DeserializeState state);
        }

        private sealed class TypedArgumentFormatter<T> : ArgumentFormatter
        {
            private readonly IMessagePackFormatter<TWriteBuffer, TReadBuffer, T> formatter;

            public TypedArgumentFormatter (MessagePackFormatterResolver resolver)
            {
                formatter = resolver.GetFormatter<TWriteBuffer, TReadBuffer, T>();
            }

            internal override void Write (ref TWriteBuffer writer, ref SerializeState state, object? value) =>
                formatter.Serialize(ref writer, ref state, (T)value!);

            internal override object? Read (ref TReadBuffer reader, ref DeserializeState state)
            {
                T value = default!;
                formatter.Deserialize(ref reader, ref state, ref value);
                return value;
            }
        }
    }
}
