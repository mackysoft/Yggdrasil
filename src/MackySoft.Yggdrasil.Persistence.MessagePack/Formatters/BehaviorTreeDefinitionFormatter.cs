using System.Collections.Generic;
using MackySoft.Yggdrasil.Definitions;
using MackySoft.Yggdrasil.Definitions.Nodes;
using MackySoft.Yggdrasil.Definitions.Values;
using MackySoft.Yggdrasil.Identifiers;
using MackySoft.Yggdrasil.Tasks;
using MessagePack;
using MessagePack.Formatters;

namespace MackySoft.Yggdrasil.Persistence.MessagePack
{
    internal sealed class BehaviorTreeDefinitionFormatter<TContext> : IMessagePackFormatter<BehaviorTreeDefinition<TContext>?>
    {
        public void Serialize (ref MessagePackWriter writer, BehaviorTreeDefinition<TContext>? value, MessagePackSerializerOptions options)
        {
            if (value == null)
            {
                writer.WriteNil();
                return;
            }
            WriteDefinition(ref writer, value, options);
        }

        public BehaviorTreeDefinition<TContext>? Deserialize (ref MessagePackReader reader, MessagePackSerializerOptions options)
        {
            return reader.TryReadNil() ? null : ReadDefinition(ref reader, options);
        }

        private static void WriteDefinition (ref MessagePackWriter writer, BehaviorTreeDefinition<TContext> definition, MessagePackSerializerOptions options)
        {
            writer.WriteArrayHeader(4);
            MessagePackFormatterAccess.WriteGuid(ref writer, definition.TreeId.Value, options);
            MessagePackFormatterAccess.WriteGuid(ref writer, definition.RevisionId.Value, options);
            if (definition.ParentRevisionId.HasValue)
            {
                MessagePackFormatterAccess.WriteGuid(ref writer, definition.ParentRevisionId.Value.Value, options);
            }
            else
            {
                writer.WriteNil();
            }
            WriteNode(ref writer, definition.Root, options);
        }

        private static BehaviorTreeDefinition<TContext> ReadDefinition (ref MessagePackReader reader, MessagePackSerializerOptions options)
        {
            options.Security.DepthStep(ref reader);
            try
            {
                MessagePackFormatterAccess.RequireArrayLength(reader.ReadArrayHeader(), 4);
                BehaviorTreeId treeId = new BehaviorTreeId(MessagePackFormatterAccess.ReadGuid(ref reader, options));
                BehaviorRevisionId revisionId = new BehaviorRevisionId(MessagePackFormatterAccess.ReadGuid(ref reader, options));
                BehaviorRevisionId? parentRevisionId = reader.TryReadNil()
                    ? (BehaviorRevisionId?)null
                    : new BehaviorRevisionId(MessagePackFormatterAccess.ReadGuid(ref reader, options));
                NodeDefinition<TContext> root = ReadNode(ref reader, options);
                var created = BehaviorTreeDefinition<TContext>.Create(treeId, revisionId, parentRevisionId, root);
                return created.IsSuccess
                    ? created.Value!
                    : throw new MessagePackSerializationException("The persisted behavior tree definition is invalid.");
            }
            finally
            {
                reader.Depth--;
            }
        }

        private static void WriteNode (ref MessagePackWriter writer, NodeDefinition<TContext> node, MessagePackSerializerOptions options)
        {
            writer.WriteArrayHeader(6);
            MessagePackFormatterAccess.WriteGuid(ref writer, node.Id.Value, options);
            MessagePackFormatterAccess.Get<NodeKind>(options).Serialize(ref writer, node.Kind, options);
            if (node.TaskConfigurationRevisionId.HasValue)
            {
                MessagePackFormatterAccess.WriteGuid(ref writer, node.TaskConfigurationRevisionId.Value.Value, options);
            }
            else
            {
                writer.WriteNil();
            }
            MessagePackFormatterAccess.Get<BehaviorTaskContract<TContext>>(options).Serialize(ref writer, node.TaskContract!, options);
            MessagePackFormatterAccess.Get<BehaviorFixedArguments?>(options).Serialize(ref writer, node.Arguments, options);
            writer.WriteArrayHeader(node.Children.Count);
            foreach (NodeDefinition<TContext> child in node.Children)
            {
                WriteNode(ref writer, child, options);
            }
        }

        private static NodeDefinition<TContext> ReadNode (ref MessagePackReader reader, MessagePackSerializerOptions options)
        {
            options.Security.DepthStep(ref reader);
            try
            {
                MessagePackFormatterAccess.RequireArrayLength(reader.ReadArrayHeader(), 6);
                NodeId id = new NodeId(MessagePackFormatterAccess.ReadGuid(ref reader, options));
                NodeKind kind = MessagePackFormatterAccess.Get<NodeKind>(options).Deserialize(ref reader, options);
                BehaviorRevisionId? taskConfigurationRevisionId = reader.TryReadNil()
                    ? (BehaviorRevisionId?)null
                    : new BehaviorRevisionId(MessagePackFormatterAccess.ReadGuid(ref reader, options));
                BehaviorTaskContract<TContext>? contract = MessagePackFormatterAccess.Get<BehaviorTaskContract<TContext>>(options).Deserialize(ref reader, options);
                BehaviorFixedArguments? fixedArguments = MessagePackFormatterAccess.Get<BehaviorFixedArguments?>(options).Deserialize(ref reader, options);
                options.Security.DepthStep(ref reader);
                try
                {
                    int childCount = reader.ReadArrayHeader();
                    List<NodeDefinition<TContext>> children = new List<NodeDefinition<TContext>>(childCount);
                    for (int i = 0; i < childCount; i++)
                    {
                        children.Add(ReadNode(ref reader, options));
                    }
                    var created = NodeDefinition<TContext>.Create(id, kind, contract, fixedArguments, taskConfigurationRevisionId, children);
                    return created.IsSuccess
                        ? created.Value!
                        : throw new MessagePackSerializationException("The persisted behavior node is invalid.");
                }
                finally
                {
                    reader.Depth--;
                }
            }
            finally
            {
                reader.Depth--;
            }
        }

    }
}
