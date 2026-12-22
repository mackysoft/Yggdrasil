using System;
using System.Collections.Generic;
using MackySoft.Yggdrasil.Definitions;
using MackySoft.Yggdrasil.Definitions.Values;
using MackySoft.Yggdrasil.Runtime.State;
using MackySoft.Yggdrasil.Tasks;
using MessagePack;
#if NETSTANDARD2_1
using SerializerFoundation;
#endif

namespace MackySoft.Yggdrasil.Persistence.MessagePack
{
    /// <summary>Supplies MessagePack formatters for runner control states and tree definitions.</summary>
    /// <remarks>Use <see cref="ForDefinitions"/> for trees that reference task or argument types.</remarks>
    public sealed partial class YggdrasilMessagePackFormatterFactory : MessagePackFormatterFactory
    {
        private readonly Dictionary<string, Type>? types;

        /// <summary>Gets the shared factory for control states or a host with its own type formatter.</summary>
        public static YggdrasilMessagePackFormatterFactory Instance { get; } = new();

        private YggdrasilMessagePackFormatterFactory ()
        {
        }

        private YggdrasilMessagePackFormatterFactory (Type[] allowedTypes)
        {
            types = new Dictionary<string, Type>(StringComparer.Ordinal);
            foreach (Type type in allowedTypes)
            {
                string name = type?.AssemblyQualifiedName ?? throw new ArgumentException("A concrete behavior type is required.", nameof(allowedTypes));
                types[name] = type;
            }
        }

        /// <summary>Enables type references in tree definitions for the listed task and argument types only.</summary>
        /// <param name="allowedTypes">Types the host permits a definition to name.</param>
        /// <returns>A factory that resolves type names without loading assemblies from the input.</returns>
        public static YggdrasilMessagePackFormatterFactory ForDefinitions (params Type[] allowedTypes) =>
            new(allowedTypes ?? throw new ArgumentNullException(nameof(allowedTypes)));

        /// <summary>Creates the formatter for a supported Yggdrasil type, or leaves it to the next factory.</summary>
#if NET10_0_OR_GREATER
        public override object? CreateFormatter<TWriteBuffer, TReadBuffer> (Type type)
#else
        public object? CreateFormatter<TWriteBuffer, TReadBuffer> (Type type)
            where TWriteBuffer : struct, IWriteBuffer
            where TReadBuffer : struct, IReadBuffer
#endif
        {
            if (type == typeof(BehaviorRunnerControlState))
            {
                return new BehaviorRunnerControlStateFormatter<TWriteBuffer, TReadBuffer>();
            }
            if (type == typeof(Type) && types != null)
            {
                return new BehaviorTypeFormatter<TWriteBuffer, TReadBuffer>(types);
            }
            if (type == typeof(BehaviorTaskSource))
            {
                return new BehaviorTaskSourceFormatter<TWriteBuffer, TReadBuffer>();
            }
            if (type == typeof(BehaviorFixedArguments))
            {
                return new BehaviorFixedArgumentsFormatter<TWriteBuffer, TReadBuffer>();
            }
            if (!type.IsGenericType)
            {
                return null;
            }

            Type definition = type.GetGenericTypeDefinition();
            if (definition == typeof(BehaviorTaskContract<>))
            {
                return CreateGeneric(typeof(BehaviorTaskContractFormatter<,,>));
            }
            if (definition == typeof(BehaviorTreeDefinition<>))
            {
                return CreateGeneric(typeof(BehaviorTreeDefinitionFormatter<,,>));
            }
            return null;

            object CreateGeneric (Type formatter)
            {
                return Activator.CreateInstance(formatter.MakeGenericType(typeof(TWriteBuffer), typeof(TReadBuffer), type.GetGenericArguments()[0]))
                    ?? throw new InvalidOperationException("The Yggdrasil MessagePack formatter could not be created.");
            }
        }
    }
}
