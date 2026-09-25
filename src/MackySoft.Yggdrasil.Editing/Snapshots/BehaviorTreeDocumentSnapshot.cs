using System.Collections.Generic;
using MackySoft.Yggdrasil.Definitions;
using MackySoft.Yggdrasil.Diagnostics;
using MackySoft.Yggdrasil.Identifiers;

namespace MackySoft.Yggdrasil.Editing
{
    /// <summary>Holds one immutable in-memory capture of an editing document.</summary>
    public sealed class BehaviorTreeDocumentSnapshot<TContext>
    {
        private readonly BehaviorResult<BehaviorTreeDefinition<TContext>> definition;
        private readonly BehaviorTreeDefinition<TContext>? lastSuccessfulDefinition;

        internal BehaviorTreeDocumentSnapshot (BehaviorTreeId treeId, NodeId? rootId, long changeNumber, IReadOnlyList<BehaviorNodeSnapshot<TContext>> nodes, BehaviorResult<BehaviorTreeDefinition<TContext>> definition, BehaviorTreeDefinition<TContext>? lastSuccessfulDefinition)
        {
            TreeId = treeId;
            RootId = rootId;
            ChangeNumber = changeNumber;
            Nodes = nodes;
            this.definition = definition;
            this.lastSuccessfulDefinition = lastSuccessfulDefinition;
        }

        /// <summary>Creates an immutable snapshot from externally assembled editing data.</summary>
        /// <returns>A snapshot when the change number and document-wide identities and connections are valid, including incomplete executable content; otherwise, diagnostics and no snapshot.</returns>
        /// <remarks>This method rejects a negative change number, missing or duplicate node identities, an unknown root or child, multiple parents, and cycles. It does not create tasks or runners.</remarks>
        public static BehaviorResult<BehaviorTreeDocumentSnapshot<TContext>> Create (
            BehaviorTreeId treeId,
            NodeId? rootId,
            long changeNumber,
            IReadOnlyList<BehaviorNodeSnapshot<TContext>> nodes)
        {
            if (changeNumber < 0)
            {
                return Invalid("A document change number cannot be negative.");
            }
            BehaviorResult validation = BehaviorTreeDocument<TContext>.ValidateReconstruction(treeId, rootId, nodes);
            if (!validation.IsSuccess)
            {
                return BehaviorResult<BehaviorTreeDocumentSnapshot<TContext>>.Failure(validation.Diagnostics);
            }

            BehaviorTreeDocument<TContext> document = BehaviorTreeDocument<TContext>.OpenValidated(treeId, rootId, nodes, changeNumber, 0, null);
            return BehaviorResult<BehaviorTreeDocumentSnapshot<TContext>>.Success(document.CaptureSnapshot());
        }

        /// <summary>Gets the document tree identity.</summary>
        public BehaviorTreeId TreeId { get; }
        /// <summary>Gets the selected execution root, if one was selected.</summary>
        public NodeId? RootId { get; }
        /// <summary>Gets the document change number captured by this snapshot.</summary>
        public long ChangeNumber { get; }
        /// <summary>Gets all captured nodes in document insertion order.</summary>
        public IReadOnlyList<BehaviorNodeSnapshot<TContext>> Nodes { get; }

        /// <summary>Gets the completed executable definition, or diagnostics when this snapshot is incomplete.</summary>
        public BehaviorResult<BehaviorTreeDefinition<TContext>> GetDefinition () => definition;

        internal BehaviorTreeDefinition<TContext>? LastSuccessfulDefinition => lastSuccessfulDefinition;

        private static BehaviorResult<BehaviorTreeDocumentSnapshot<TContext>> Invalid (string message) => BehaviorResult<BehaviorTreeDocumentSnapshot<TContext>>.Failure(new BehaviorDiagnostic(BehaviorDiagnosticKind.InvalidDefinition, message));
    }
}
