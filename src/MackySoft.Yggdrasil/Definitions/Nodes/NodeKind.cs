namespace MackySoft.Yggdrasil.Definitions.Nodes
{
    /// <summary>Classifies the execution role of a behavior tree node.</summary>
    public enum NodeKind
    {
        Sequence,
        Selector,
        ReactiveSelector,
        When,
        Condition,
        Action,
    }

}
