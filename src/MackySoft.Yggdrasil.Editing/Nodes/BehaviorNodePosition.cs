using System;

namespace MackySoft.Yggdrasil.Editing
{
    /// <summary>Stores the two-dimensional position of a node in an editing document.</summary>
    public readonly struct BehaviorNodePosition : IEquatable<BehaviorNodePosition>
    {
        /// <summary>Initializes a finite node position.</summary>
        public BehaviorNodePosition (float x, float y)
        {
            if (float.IsNaN(x) || float.IsInfinity(x) || float.IsNaN(y) || float.IsInfinity(y))
            {
                throw new ArgumentOutOfRangeException(nameof(x), "A node position must contain finite coordinates.");
            }

            X = x;
            Y = y;
        }

        /// <summary>Gets the horizontal coordinate.</summary>
        public float X { get; }

        /// <summary>Gets the vertical coordinate.</summary>
        public float Y { get; }

        public bool Equals (BehaviorNodePosition other) => X.Equals(other.X) && Y.Equals(other.Y);
        public override bool Equals (object? obj) => obj is BehaviorNodePosition other && Equals(other);
        public override int GetHashCode () => HashCode.Combine(X, Y);
        public static bool operator == (BehaviorNodePosition left, BehaviorNodePosition right) => left.Equals(right);
        public static bool operator != (BehaviorNodePosition left, BehaviorNodePosition right) => !left.Equals(right);
    }
}
