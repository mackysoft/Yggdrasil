using System;
using MackySoft.Yggdrasil.Tasks;
using MessagePack;
using MessagePack.Formatters;

namespace MackySoft.Yggdrasil.Persistence.MessagePack
{
    internal sealed class BehaviorTaskContractFormatter<TContext> : IMessagePackFormatter<BehaviorTaskContract<TContext>?>
    {
        public void Serialize (ref MessagePackWriter writer, BehaviorTaskContract<TContext>? value, MessagePackSerializerOptions options)
        {
            if (value == null)
            {
                writer.WriteNil();
                return;
            }

            writer.WriteArrayHeader(3);
            MessagePackFormatterAccess.Get<BehaviorTaskSource>(options).Serialize(ref writer, value.Source, options);
            MessagePackFormatterAccess.Get<BehaviorTaskKind>(options).Serialize(ref writer, value.Kind, options);
            if (value.ArgumentsType == null)
            {
                writer.WriteNil();
            }
            else
            {
                MessagePackFormatterAccess.WriteType(ref writer, value.ArgumentsType, options);
            }
        }

        public BehaviorTaskContract<TContext>? Deserialize (ref MessagePackReader reader, MessagePackSerializerOptions options)
        {
            if (reader.TryReadNil())
            {
                return null;
            }

            options.Security.DepthStep(ref reader);
            try
            {
                MessagePackFormatterAccess.RequireArrayLength(reader.ReadArrayHeader(), 3);
                BehaviorTaskSource source = MessagePackFormatterAccess.Get<BehaviorTaskSource>(options).Deserialize(ref reader, options)
                    ?? throw new MessagePackSerializationException("A task contract requires a task source.");
                BehaviorTaskKind kind = MessagePackFormatterAccess.Get<BehaviorTaskKind>(options).Deserialize(ref reader, options);
                Type? argumentsType = reader.TryReadNil() ? null : MessagePackFormatterAccess.ReadType(ref reader, options);
                var described = BehaviorTaskContracts<TContext>.Describe(source, kind, argumentsType);
                return described.IsSuccess
                    ? described.Value!
                    : throw new MessagePackSerializationException("The persisted task contract is invalid.");
            }
            finally
            {
                reader.Depth--;
            }
        }
    }
}
