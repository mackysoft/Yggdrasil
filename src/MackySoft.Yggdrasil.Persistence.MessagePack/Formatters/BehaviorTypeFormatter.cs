using System;
using System.Collections.Generic;
using MessagePack;

namespace MackySoft.Yggdrasil.Persistence.MessagePack
{
    internal sealed partial class BehaviorTypeFormatter<TWriteBuffer, TReadBuffer> : IMessagePackFormatter<TWriteBuffer, TReadBuffer, Type?>
    {
        private readonly IReadOnlyDictionary<string, Type> types;
        private IMessagePackFormatter<TWriteBuffer, TReadBuffer, string?> nameFormatter = null!;

        internal BehaviorTypeFormatter (IReadOnlyDictionary<string, Type> types)
        {
            this.types = types;
        }

        public void Initialize (MessagePackFormatterResolver resolver)
        {
            nameFormatter = resolver.GetFormatter<TWriteBuffer, TReadBuffer, string?>();
        }

        public void Serialize (ref TWriteBuffer writer, ref SerializeState state, Type? value)
        {
            string? name = value?.AssemblyQualifiedName;
            if (name == null || !types.TryGetValue(name, out var allowed) || allowed != value)
            {
                throw new MessagePackSerializationException("The behavior type is not registered.");
            }
            nameFormatter.Serialize(ref writer, ref state, name);
        }

        public void Deserialize (ref TReadBuffer reader, ref DeserializeState state, ref Type? value)
        {
            string? name = null;
            nameFormatter.Deserialize(ref reader, ref state, ref name);
            if (name == null || !types.TryGetValue(name, out value))
            {
                throw new MessagePackSerializationException("The persisted behavior type is not registered.");
            }
        }
    }
}
