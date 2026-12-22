using MessagePack;

namespace MackySoft.Yggdrasil.Persistence.MessagePack
{
    internal static class MessagePackFormatterAccess
    {
        internal static void RequireArrayLength (int actual, int expected)
        {
            if (actual != expected)
            {
                throw new MessagePackSerializationException("The MessagePack array has an invalid field count.");
            }
        }
    }
}
