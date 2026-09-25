using System;
using MessagePack;
using MessagePack.Formatters;

namespace MackySoft.Yggdrasil.Persistence.MessagePack
{
    internal static class MessagePackFormatterAccess
    {
        internal static IMessagePackFormatter<T> Get<T> (MessagePackSerializerOptions options)
        {
            return options.Resolver.GetFormatter<T>()
                ?? throw new MessagePackSerializationException("The configured resolver does not provide a formatter for '" + typeof(T).FullName + "'.");
        }

        internal static void WriteType (ref MessagePackWriter writer, Type type, MessagePackSerializerOptions options)
        {
            Get<Type>(options).Serialize(ref writer, type, options);
        }

        internal static Type ReadType (ref MessagePackReader reader, MessagePackSerializerOptions options)
        {
            return Get<Type>(options).Deserialize(ref reader, options)
                ?? throw new MessagePackSerializationException("A persisted type is required.");
        }

        internal static void WriteGuid (ref MessagePackWriter writer, Guid value, MessagePackSerializerOptions options)
        {
            Get<Guid>(options).Serialize(ref writer, value, options);
        }

        internal static Guid ReadGuid (ref MessagePackReader reader, MessagePackSerializerOptions options)
        {
            return Get<Guid>(options).Deserialize(ref reader, options);
        }

        internal static void RequireArrayLength (int actual, int expected)
        {
            if (actual != expected)
            {
                throw new MessagePackSerializationException("The MessagePack array has an invalid field count.");
            }
        }
    }
}
