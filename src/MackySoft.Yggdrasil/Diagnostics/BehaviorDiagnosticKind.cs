namespace MackySoft.Yggdrasil.Diagnostics
{
    /// <summary>Classifies validation and restoration failures that can be handled without running a tree.</summary>
    public enum BehaviorDiagnosticKind
    {
        InvalidDefinition,
        DuplicateIdentifier,
        InvalidTask,
        UnknownValueType,
        InvalidValue,
        InvalidState,
    }

}
