using System;
using MackySoft.Yggdrasil.Tasks;
using MessagePack;

namespace MackySoft.Yggdrasil.Persistence.MessagePack
{
    internal sealed partial class BehaviorTaskSourceFormatter<TWriteBuffer, TReadBuffer> : IMessagePackFormatter<TWriteBuffer, TReadBuffer, BehaviorTaskSource?>
    {
        private IMessagePackFormatter<TWriteBuffer, TReadBuffer, Type?> typeFormatter = null!;

        public void Initialize (MessagePackFormatterResolver resolver)
        {
            typeFormatter = resolver.GetFormatter<TWriteBuffer, TReadBuffer, Type?>();
        }

        public void Serialize (ref TWriteBuffer writer, ref SerializeState state, BehaviorTaskSource? value)
        {
            if (value == null)
            {
                writer.WriteNil();
                return;
            }
            if (value.TaskDelegate != null)
            {
                throw new MessagePackSerializationException("A directly invoked task delegate requires a host formatter.");
            }

            state.Enter();
            writer.WriteArrayHeader(1);
            typeFormatter.Serialize(ref writer, ref state, value.TaskType ?? throw new MessagePackSerializationException("A task source requires a task type."));
            state.Exit();
        }

        public void Deserialize (ref TReadBuffer reader, ref DeserializeState state, ref BehaviorTaskSource? value)
        {
            if (reader.TryReadNil())
            {
                value = null;
                return;
            }

            state.Enter();
            MessagePackFormatterAccess.RequireArrayLength(reader.ReadArrayHeader(ref state), 1);
            Type? taskType = null;
            typeFormatter.Deserialize(ref reader, ref state, ref taskType);
            state.Exit();
            value = BehaviorTaskSource.FromType(taskType ?? throw new MessagePackSerializationException("A task source requires a task type."));
        }
    }
}
