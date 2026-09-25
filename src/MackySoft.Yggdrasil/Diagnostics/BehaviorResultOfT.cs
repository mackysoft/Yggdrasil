using System;
using System.Collections.Generic;

namespace MackySoft.Yggdrasil.Diagnostics
{
    /// <summary>Contains a validated value or diagnostics explaining why an input was rejected.</summary>
    /// <typeparam name="T">The success value type. Use a nullable type when null is a valid success value.</typeparam>
    public readonly struct BehaviorResult<T>
    {
        private readonly bool initialized;
        private readonly T value;
        private readonly IReadOnlyList<BehaviorDiagnostic>? diagnostics;

        public bool IsSuccess => initialized && diagnostics == null;
        public T Value
        {
            get
            {
                if (!IsSuccess)
                {
                    throw new InvalidOperationException("A failed or uninitialized behavior result has no value.");
                }
                return value;
            }
        }
        public IReadOnlyList<BehaviorDiagnostic> Diagnostics => initialized ? diagnostics ?? EmptyDiagnostics.Instance : UninitializedDiagnostics.Instance;

        public T GetValueOrThrow ()
        {
            if (IsSuccess)
            {
                return value;
            }

            throw new InvalidOperationException("Behavior operation failed: " + string.Join(" ", Diagnostics));
        }

        private BehaviorResult (T value)
        {
            initialized = true;
            this.value = value;
            diagnostics = null;
        }
        private BehaviorResult (IReadOnlyList<BehaviorDiagnostic> diagnostics)
        {
            initialized = true;
            value = default!;
            this.diagnostics = diagnostics;
        }
        public static BehaviorResult<T> Success (T value) => new BehaviorResult<T>(value);
        public static BehaviorResult<T> Failure (params BehaviorDiagnostic[] diagnostics) => new BehaviorResult<T>(BehaviorResult.Failure(diagnostics).Diagnostics);
        public static BehaviorResult<T> Failure (IEnumerable<BehaviorDiagnostic> diagnostics) => new BehaviorResult<T>(BehaviorResult.Failure(diagnostics).Diagnostics);
    }
}
