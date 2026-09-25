using MackySoft.Yggdrasil.Tasks;
using MessagePack;
using MessagePack.Formatters;

namespace MackySoft.Yggdrasil.Persistence.MessagePack
{
    internal sealed class BehaviorTaskSourceFormatter : IMessagePackFormatter<BehaviorTaskSource?>
    {
        public void Serialize (ref MessagePackWriter writer, BehaviorTaskSource? value, MessagePackSerializerOptions options)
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

            writer.WriteArrayHeader(1);
            MessagePackFormatterAccess.WriteType(ref writer, value.TaskType ?? throw new MessagePackSerializationException("A task source requires a task type."), options);
        }

        public BehaviorTaskSource? Deserialize (ref MessagePackReader reader, MessagePackSerializerOptions options)
        {
            if (reader.TryReadNil())
            {
                return null;
            }

            options.Security.DepthStep(ref reader);
            try
            {
                MessagePackFormatterAccess.RequireArrayLength(reader.ReadArrayHeader(), 1);
                return BehaviorTaskSource.FromType(MessagePackFormatterAccess.ReadType(ref reader, options));
            }
            finally
            {
                reader.Depth--;
            }
        }
    }
}
