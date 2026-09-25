using System;
using MackySoft.Yggdrasil.Definitions.Values;
using MessagePack;
using MessagePack.Formatters;

namespace MackySoft.Yggdrasil.Persistence.MessagePack
{
    internal sealed class BehaviorFixedArgumentsFormatter : IMessagePackFormatter<BehaviorFixedArguments?>
    {
        public void Serialize (ref MessagePackWriter writer, BehaviorFixedArguments? value, MessagePackSerializerOptions options)
        {
            if (value == null)
            {
                writer.WriteNil();
                return;
            }

            writer.WriteArrayHeader(2);
            MessagePackFormatterAccess.WriteType(ref writer, value.ValueType, options);
            MessagePackSerializer.Serialize(value.ValueType, ref writer, value.GetValue(), options);
        }

        public BehaviorFixedArguments? Deserialize (ref MessagePackReader reader, MessagePackSerializerOptions options)
        {
            if (reader.TryReadNil())
            {
                return null;
            }

            options.Security.DepthStep(ref reader);
            try
            {
                MessagePackFormatterAccess.RequireArrayLength(reader.ReadArrayHeader(), 2);
                Type valueType = MessagePackFormatterAccess.ReadType(ref reader, options);
                object? value = MessagePackSerializer.Deserialize(valueType, ref reader, options);
                var created = BehaviorFixedArguments.Create(valueType, value);
                return created.IsSuccess
                    ? created.Value!
                    : throw new MessagePackSerializationException("The persisted fixed arguments are invalid.");
            }
            finally
            {
                reader.Depth--;
            }
        }
    }
}
