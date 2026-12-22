using System;
using MackySoft.Yggdrasil.Tasks;
using MessagePack;

namespace MackySoft.Yggdrasil.Persistence.MessagePack
{
    internal sealed partial class BehaviorTaskContractFormatter<TWriteBuffer, TReadBuffer, TContext>
        : IMessagePackFormatter<TWriteBuffer, TReadBuffer, BehaviorTaskContract<TContext>?>
    {
        private IMessagePackFormatter<TWriteBuffer, TReadBuffer, BehaviorTaskSource?> sourceFormatter = null!;
        private IMessagePackFormatter<TWriteBuffer, TReadBuffer, BehaviorTaskKind> kindFormatter = null!;
        private IMessagePackFormatter<TWriteBuffer, TReadBuffer, Type?> typeFormatter = null!;

        public void Initialize (MessagePackFormatterResolver resolver)
        {
            sourceFormatter = resolver.GetFormatter<TWriteBuffer, TReadBuffer, BehaviorTaskSource?>();
            kindFormatter = resolver.GetFormatter<TWriteBuffer, TReadBuffer, BehaviorTaskKind>();
            typeFormatter = resolver.GetFormatter<TWriteBuffer, TReadBuffer, Type?>();
        }

        public void Serialize (ref TWriteBuffer writer, ref SerializeState state, BehaviorTaskContract<TContext>? value)
        {
            if (value == null)
            {
                writer.WriteNil();
                return;
            }

            state.Enter();
            writer.WriteArrayHeader(3);
            sourceFormatter.Serialize(ref writer, ref state, value.Source);
            kindFormatter.Serialize(ref writer, ref state, value.Kind);
            if (value.ArgumentsType == null)
            {
                writer.WriteNil();
            }
            else
            {
                typeFormatter.Serialize(ref writer, ref state, value.ArgumentsType);
            }
            state.Exit();
        }

        public void Deserialize (ref TReadBuffer reader, ref DeserializeState state, ref BehaviorTaskContract<TContext>? value)
        {
            if (reader.TryReadNil())
            {
                value = null;
                return;
            }

            state.Enter();
            MessagePackFormatterAccess.RequireArrayLength(reader.ReadArrayHeader(ref state), 3);
            BehaviorTaskSource? source = null;
            BehaviorTaskKind kind = default;
            Type? argumentsType = null;
            sourceFormatter.Deserialize(ref reader, ref state, ref source);
            kindFormatter.Deserialize(ref reader, ref state, ref kind);
            if (!reader.TryReadNil())
            {
                typeFormatter.Deserialize(ref reader, ref state, ref argumentsType);
            }
            state.Exit();
            var described = BehaviorTaskContracts<TContext>.Describe(
                source ?? throw new MessagePackSerializationException("A task contract requires a task source."), kind, argumentsType);
            value = described.IsSuccess
                ? described.Value!
                : throw new MessagePackSerializationException("The persisted task contract is invalid.");
        }
    }
}
