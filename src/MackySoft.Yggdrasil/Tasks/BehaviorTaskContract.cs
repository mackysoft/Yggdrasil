using System;

namespace MackySoft.Yggdrasil.Tasks
{
    /// <summary>Represents one selected behavior task invocation contract.</summary>
    public sealed class BehaviorTaskContract<TContext>
    {
        internal BehaviorTaskContract (BehaviorTaskSource source, BehaviorTaskKind kind, Type? argumentsType)
        {
            Source = source;
            Kind = kind;
            ArgumentsType = argumentsType;
        }

        /// <summary>Gets the task class or delegate invoked by this contract.</summary>
        public BehaviorTaskSource Source { get; }

        /// <summary>Gets the task role.</summary>
        public BehaviorTaskKind Kind { get; }

        /// <summary>Gets the declared argument type, or <see langword="null"/> when the task takes no arguments.</summary>
        public Type? ArgumentsType { get; }
    }
}
