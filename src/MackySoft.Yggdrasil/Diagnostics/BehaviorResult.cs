using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace MackySoft.Yggdrasil.Diagnostics
{
    public readonly struct BehaviorResult
    {
        private readonly bool initialized;
        private readonly ReadOnlyCollection<BehaviorDiagnostic>? diagnostics;

        public bool IsSuccess => initialized && diagnostics == null;

        public IReadOnlyList<BehaviorDiagnostic> Diagnostics => initialized
            ? (IReadOnlyList<BehaviorDiagnostic>?)diagnostics ?? EmptyDiagnostics.Instance
            : UninitializedDiagnostics.Instance;

        private BehaviorResult (ReadOnlyCollection<BehaviorDiagnostic>? diagnostics)
        {
            initialized = true;
            this.diagnostics = diagnostics;
        }

        public static BehaviorResult Success () => new BehaviorResult(null);
        public static BehaviorResult Failure (params BehaviorDiagnostic[] diagnostics) => new BehaviorResult(CreateDiagnostics(diagnostics));
        public static BehaviorResult Failure (IEnumerable<BehaviorDiagnostic> diagnostics) => new BehaviorResult(CreateDiagnostics(diagnostics));

        private static ReadOnlyCollection<BehaviorDiagnostic> CreateDiagnostics (IEnumerable<BehaviorDiagnostic> source)
        {
            if (source == null)
            {
                throw new ArgumentNullException(nameof(source));
            }
            List<BehaviorDiagnostic> list = new List<BehaviorDiagnostic>(source);
            if (list.Count == 0)
            {
                throw new ArgumentException("A failed behavior result must contain a diagnostic.", nameof(source));
            }
            foreach (BehaviorDiagnostic diagnostic in list)
            {
                if (diagnostic == null)
                {
                    throw new ArgumentException("A failed behavior result cannot contain a null diagnostic.", nameof(source));
                }
            }
            return new ReadOnlyCollection<BehaviorDiagnostic>(list);
        }
    }
}
