using System;
using System.Reflection;
using MackySoft.Yggdrasil.Diagnostics;
using MackySoft.Yggdrasil.Tasks;

namespace MackySoft.Yggdrasil.Definitions.Values
{
    /// <summary>Holds fixed task arguments shared by an immutable definition.</summary>
    /// <remarks>
    /// The caller and the task must not modify a reference-type value or content reachable from it after creation.
    /// Value types are boxed independently when received and read, but references contained by a value type are not copied.
    /// Supply a new value to an editing operation when changing task settings.
    /// </remarks>
    public sealed class BehaviorFixedArguments
    {
        private readonly object? value;
        private static readonly MethodInfo BoxCloneMethod = typeof(object).GetMethod("MemberwiseClone", BindingFlags.Instance | BindingFlags.NonPublic)!;

        private BehaviorFixedArguments (Type valueType, object? value)
        {
            ValueType = valueType;
            this.value = value;
        }

        /// <summary>Gets the declared argument type.</summary>
        public Type ValueType { get; }

        /// <summary>Gets the fixed argument value.</summary>
        /// <remarks>Each access independently boxes a value type. Reference-type values are shared under the ownership contract of this type.</remarks>
        public object? GetValue () => CopyBoxedValue(value);

        /// <summary>Gets fixed arguments using their declared type without boxing a value-type result.</summary>
        /// <exception cref="InvalidOperationException">The requested type is not the declared argument type.</exception>
        /// <remarks>Reference-type results follow the same ownership rules as <see cref="GetValue()"/>.</remarks>
        public T GetValue<T> ()
        {
            if (typeof(T) != ValueType)
            {
                throw new InvalidOperationException("The requested type is not the declared argument type.");
            }
            return (T)(typeof(T).IsValueType ? value : CopyBoxedValue(value))!;
        }

        /// <summary>Creates fixed arguments using the generic argument type as the declared type.</summary>
        /// <remarks>The caller must not modify a reference-type value or its reachable content after this call succeeds.</remarks>
        public static BehaviorFixedArguments Create<T> (T value) => new BehaviorFixedArguments(typeof(T), typeof(T).IsValueType ? value : CopyBoxedValue(value));

        /// <summary>Creates fixed arguments after validating the declared type and supplied value.</summary>
        /// <returns>The fixed arguments, or diagnostics when the declared type is unsupported or the value cannot be assigned to it.</returns>
        /// <exception cref="ArgumentNullException">The declared value type is null.</exception>
        /// <remarks>The caller must not modify a reference-type value or its reachable content after this call succeeds.</remarks>
        public static BehaviorResult<BehaviorFixedArguments> Create (Type valueType, object? value)
        {
            if (valueType == null)
            {
                throw new ArgumentNullException(nameof(valueType));
            }

            if (!BehaviorTaskArgumentTypes.IsValid(valueType))
            {
                return BehaviorResult<BehaviorFixedArguments>.Failure(new BehaviorDiagnostic(BehaviorDiagnosticKind.InvalidValue, "The declared argument type cannot be used for a task argument."));
            }

            if (!IsCompatible(valueType, value))
            {
                return BehaviorResult<BehaviorFixedArguments>.Failure(new BehaviorDiagnostic(BehaviorDiagnosticKind.InvalidValue, "The value does not match its declared argument type."));
            }

            return BehaviorResult<BehaviorFixedArguments>.Success(new BehaviorFixedArguments(valueType, CopyBoxedValue(value)));
        }

        internal static bool IsCompatible (Type valueType, object? value)
        {
            if (value == null)
            {
                return !valueType.IsValueType || Nullable.GetUnderlyingType(valueType) != null;
            }

            Type? nullableType = Nullable.GetUnderlyingType(valueType);
            return nullableType == null ? valueType.IsInstanceOfType(value) : nullableType.IsInstanceOfType(value);
        }

        private static object? CopyBoxedValue (object? value) => value != null && value.GetType().IsValueType ? BoxCloneMethod.Invoke(value, null) : value;
    }
}
