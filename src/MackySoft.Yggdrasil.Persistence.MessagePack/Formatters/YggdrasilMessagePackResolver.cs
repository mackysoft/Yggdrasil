using System;
using MackySoft.Yggdrasil.Definitions;
using MackySoft.Yggdrasil.Definitions.Values;
using MackySoft.Yggdrasil.Runtime.State;
using MackySoft.Yggdrasil.Tasks;
using MessagePack;
using MessagePack.Formatters;

namespace MackySoft.Yggdrasil.Persistence.MessagePack
{
    /// <summary>Resolves the MessagePack formatters supplied by the Yggdrasil MessagePack integration.</summary>
    /// <remarks>Configure this resolver ahead of a host resolver that supplies value and <see cref="Type"/> formatters.</remarks>
    public sealed class YggdrasilMessagePackResolver : IFormatterResolver
    {
        /// <summary>Gets the shared resolver instance.</summary>
        public static YggdrasilMessagePackResolver Instance { get; } = new YggdrasilMessagePackResolver();

        private YggdrasilMessagePackResolver ()
        {
        }

        /// <inheritdoc />
        public IMessagePackFormatter<T>? GetFormatter<T> () => FormatterCache<T>.Value;

        private static object? CreateFormatter (Type type)
        {
            if (type == typeof(BehaviorTaskSource))
            {
                return new BehaviorTaskSourceFormatter();
            }
            if (type == typeof(BehaviorFixedArguments))
            {
                return new BehaviorFixedArgumentsFormatter();
            }
            if (type == typeof(BehaviorRunnerControlState))
            {
                return new BehaviorRunnerControlStateFormatter();
            }
            if (!type.IsGenericType)
            {
                return null;
            }

            Type genericDefinition = type.GetGenericTypeDefinition();
            Type[] genericArguments = type.GetGenericArguments();
            if (genericDefinition == typeof(BehaviorTaskContract<>))
            {
                return CreateGeneric(typeof(BehaviorTaskContractFormatter<>), genericArguments);
            }
            if (genericDefinition == typeof(BehaviorTreeDefinition<>))
            {
                return CreateGeneric(typeof(BehaviorTreeDefinitionFormatter<>), genericArguments);
            }
            return null;
        }

        private static object CreateGeneric (Type genericDefinition, Type[] genericArguments)
        {
            return Activator.CreateInstance(genericDefinition.MakeGenericType(genericArguments))
                ?? throw new InvalidOperationException("The Yggdrasil MessagePack formatter could not be created.");
        }

        private static class FormatterCache<T>
        {
            internal static readonly IMessagePackFormatter<T>? Value = CreateFormatter(typeof(T)) as IMessagePackFormatter<T>;
        }
    }
}
