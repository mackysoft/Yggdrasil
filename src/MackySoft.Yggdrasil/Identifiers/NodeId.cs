using System;

namespace MackySoft.Yggdrasil.Identifiers
{
    /// <summary>Identifies a node in one tree definition's revision series.</summary>
    public readonly struct NodeId : IEquatable<NodeId>
    {
        public NodeId (Guid value)
        {
            if (value == Guid.Empty)
            {
                throw new ArgumentException("A node identifier is required.", nameof(value));
            }

            Value = value;
        }

        public Guid Value { get; }
        internal bool IsValid => Value != Guid.Empty;
        public bool Equals (NodeId other) => Value == other.Value;
        public override bool Equals (object obj) => obj is NodeId other && Equals(other);
        public override int GetHashCode () => Value.GetHashCode();
        public override string ToString () => Value.ToString("D");
        public static bool operator == (NodeId left, NodeId right) => left.Equals(right);
        public static bool operator != (NodeId left, NodeId right) => !left.Equals(right);
    }

}
