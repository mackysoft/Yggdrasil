using System;

namespace MackySoft.Yggdrasil.Identifiers
{
    /// <summary>Identifies one immutable revision of a behavior tree definition.</summary>
    public readonly struct BehaviorRevisionId : IEquatable<BehaviorRevisionId>
    {
        public BehaviorRevisionId (Guid value)
        {
            if (value == Guid.Empty)
            {
                throw new ArgumentException("A revision identifier is required.", nameof(value));
            }

            Value = value;
        }

        public Guid Value { get; }
        internal bool IsValid => Value != Guid.Empty;
        public bool Equals (BehaviorRevisionId other) => Value.Equals(other.Value);
        public override bool Equals (object obj) => obj is BehaviorRevisionId other && Equals(other);
        public override int GetHashCode () => Value.GetHashCode();
        public override string ToString () => Value.ToString("D");
        public static bool operator == (BehaviorRevisionId left, BehaviorRevisionId right) => left.Equals(right);
        public static bool operator != (BehaviorRevisionId left, BehaviorRevisionId right) => !left.Equals(right);
    }

}
