namespace MackySoft.Yggdrasil.Editing
{
    /// <summary>Identifies one active node move in its owning document.</summary>
    public readonly struct NodeMoveHandle
    {
        internal NodeMoveHandle (object document, int generation)
        {
            Document = document;
            Generation = generation;
        }

        internal object? Document { get; }
        internal int Generation { get; }
    }
}
