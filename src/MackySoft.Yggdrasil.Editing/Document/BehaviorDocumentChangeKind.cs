namespace MackySoft.Yggdrasil.Editing
{
    /// <summary>Classifies a completed editing document operation.</summary>
    public enum BehaviorDocumentChangeKind
    {
        Add,
        Remove,
        Root,
        Connection,
        Move,
        Arguments,
        Undo,
        Redo,
    }
}
