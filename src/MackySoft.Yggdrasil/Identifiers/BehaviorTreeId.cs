using System;

namespace MackySoft.Yggdrasil.Identifiers
{
    /// <summary>Identifies one behavior tree definition lineage.</summary>
    public readonly struct BehaviorTreeId : IEquatable<BehaviorTreeId>
    {
        public BehaviorTreeId (Guid value)
        {
            if (value == Guid.Empty)
            {
                throw new ArgumentException("A behavior tree identifier is required.", nameof(value));
            }

            Value = value;
        }

        public Guid Value { get; }
        internal bool IsValid => Value != Guid.Empty;
        public bool Equals (BehaviorTreeId other) => Value.Equals(other.Value);
        public override bool Equals (object obj) => obj is BehaviorTreeId other && Equals(other);
        public override int GetHashCode () => Value.GetHashCode();
        public override string ToString () => Value.ToString("D");
        public static bool operator == (BehaviorTreeId left, BehaviorTreeId right) => left.Equals(right);
        public static bool operator != (BehaviorTreeId left, BehaviorTreeId right) => !left.Equals(right);
    }

}
