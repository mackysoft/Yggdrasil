using System;
using System.Collections.Generic;
using MackySoft.Yggdrasil.Definitions;
using MackySoft.Yggdrasil.Definitions.Nodes;
using MackySoft.Yggdrasil.Definitions.Values;
using MackySoft.Yggdrasil.Identifiers;
using MackySoft.Yggdrasil.Tasks;
using MessagePack;

namespace MackySoft.Yggdrasil.Persistence.MessagePack
{
    internal sealed partial class BehaviorTreeDefinitionFormatter<TWriteBuffer, TReadBuffer, TContext>
        : IMessagePackFormatter<TWriteBuffer, TReadBuffer, BehaviorTreeDefinition<TContext>?>
    {
        private IMessagePackFormatter<TWriteBuffer, TReadBuffer, Guid> guidFormatter = null!;
        private IMessagePackFormatter<TWriteBuffer, TReadBuffer, NodeKind> kindFormatter = null!;
        private IMessagePackFormatter<TWriteBuffer, TReadBuffer, BehaviorTaskContract<TContext>?> contractFormatter = null!;
        private IMessagePackFormatter<TWriteBuffer, TReadBuffer, BehaviorFixedArguments?> argumentsFormatter = null!;

        public void Initialize (MessagePackFormatterResolver resolver)
        {
            guidFormatter = resolver.GetFormatter<TWriteBuffer, TReadBuffer, Guid>();
            kindFormatter = resolver.GetFormatter<TWriteBuffer, TReadBuffer, NodeKind>();
            contractFormatter = resolver.GetFormatter<TWriteBuffer, TReadBuffer, BehaviorTaskContract<TContext>?>();
            argumentsFormatter = resolver.GetFormatter<TWriteBuffer, TReadBuffer, BehaviorFixedArguments?>();
        }

        public void Serialize (ref TWriteBuffer writer, ref SerializeState state, BehaviorTreeDefinition<TContext>? value)
        {
            if (value == null)
            {
                writer.WriteNil();
                return;
            }

            state.Enter();
            writer.WriteArrayHeader(4);
            guidFormatter.Serialize(ref writer, ref state, value.TreeId.Value);
            guidFormatter.Serialize(ref writer, ref state, value.RevisionId.Value);
            WriteRevision(ref writer, ref state, value.ParentRevisionId);
            WriteNode(ref writer, ref state, value.Root);
            state.Exit();
        }

        public void Deserialize (ref TReadBuffer reader, ref DeserializeState state, ref BehaviorTreeDefinition<TContext>? value)
        {
            if (reader.TryReadNil())
            {
                value = null;
                return;
            }

            state.Enter();
            MessagePackFormatterAccess.RequireArrayLength(reader.ReadArrayHeader(ref state), 4);
            BehaviorTreeId treeId = new(ReadGuid(ref reader, ref state));
            BehaviorRevisionId revisionId = new(ReadGuid(ref reader, ref state));
            BehaviorRevisionId? parentRevisionId = ReadRevision(ref reader, ref state);
            NodeDefinition<TContext> root = ReadNode(ref reader, ref state);
            state.Exit();
            var created = BehaviorTreeDefinition<TContext>.Create(treeId, revisionId, parentRevisionId, root);
            value = created.IsSuccess
                ? created.Value!
                : throw new MessagePackSerializationException("The persisted behavior tree definition is invalid.");
        }

        private void WriteNode (ref TWriteBuffer writer, ref SerializeState state, NodeDefinition<TContext> node)
        {
            state.Enter();
            writer.WriteArrayHeader(6);
            guidFormatter.Serialize(ref writer, ref state, node.Id.Value);
            kindFormatter.Serialize(ref writer, ref state, node.Kind);
            WriteRevision(ref writer, ref state, node.TaskConfigurationRevisionId);
            contractFormatter.Serialize(ref writer, ref state, node.TaskContract);
            argumentsFormatter.Serialize(ref writer, ref state, node.Arguments);
            state.Enter();
            writer.WriteArrayHeader(node.Children.Count);
            foreach (NodeDefinition<TContext> child in node.Children)
            {
                WriteNode(ref writer, ref state, child);
            }
            state.Exit();
            state.Exit();
        }

        private NodeDefinition<TContext> ReadNode (ref TReadBuffer reader, ref DeserializeState state)
        {
            state.Enter();
            MessagePackFormatterAccess.RequireArrayLength(reader.ReadArrayHeader(ref state), 6);
            NodeId id = new(ReadGuid(ref reader, ref state));
            NodeKind kind = default;
            kindFormatter.Deserialize(ref reader, ref state, ref kind);
            BehaviorRevisionId? revision = ReadRevision(ref reader, ref state);
            BehaviorTaskContract<TContext>? contract = null;
            BehaviorFixedArguments? arguments = null;
            contractFormatter.Deserialize(ref reader, ref state, ref contract);
            argumentsFormatter.Deserialize(ref reader, ref state, ref arguments);
            state.Enter();
            int childCount = reader.ReadArrayHeader(ref state);
            List<NodeDefinition<TContext>> children = new(childCount);
            for (int i = 0; i < childCount; i++)
            {
                children.Add(ReadNode(ref reader, ref state));
            }
            state.Exit();
            state.Exit();
            var created = NodeDefinition<TContext>.Create(id, kind, contract, arguments, revision, children);
            return created.IsSuccess
                ? created.Value!
                : throw new MessagePackSerializationException("The persisted behavior node is invalid.");
        }

        private void WriteRevision (ref TWriteBuffer writer, ref SerializeState state, BehaviorRevisionId? revision)
        {
            if (revision.HasValue)
            {
                guidFormatter.Serialize(ref writer, ref state, revision.Value.Value);
            }
            else
            {
                writer.WriteNil();
            }
        }

        private BehaviorRevisionId? ReadRevision (ref TReadBuffer reader, ref DeserializeState state) =>
            reader.TryReadNil() ? null : new BehaviorRevisionId(ReadGuid(ref reader, ref state));

        private Guid ReadGuid (ref TReadBuffer reader, ref DeserializeState state)
        {
            Guid value = default;
            guidFormatter.Deserialize(ref reader, ref state, ref value);
            return value;
        }
    }
}
