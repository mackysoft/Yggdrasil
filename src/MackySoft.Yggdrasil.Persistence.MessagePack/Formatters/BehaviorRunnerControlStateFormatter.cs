using System;
using System.Text;
using MackySoft.Yggdrasil.Execution;
using MackySoft.Yggdrasil.Runtime.State;
using MessagePack;

namespace MackySoft.Yggdrasil.Persistence.MessagePack
{
    internal sealed partial class BehaviorRunnerControlStateFormatter<TWriteBuffer, TReadBuffer>
        : IMessagePackFormatter<TWriteBuffer, TReadBuffer, BehaviorRunnerControlState?>
    {
        private static readonly byte[] StateKey = Encoding.UTF8.GetBytes(nameof(BehaviorRunnerControlState.State));
        private static readonly byte[] RunningPathKey = Encoding.UTF8.GetBytes(nameof(BehaviorRunnerControlState.RunningPath));

        public void Initialize (MessagePackFormatterResolver resolver)
        {
        }

        public void Serialize (ref TWriteBuffer writer, ref SerializeState state, BehaviorRunnerControlState? value)
        {
            if (value == null)
            {
                writer.WriteNil();
                return;
            }
            state.Enter();
            writer.WriteMapHeader(2);
            writer.WriteString(StateKey);
            writer.WriteInt32((int)value.State);
            writer.WriteString(RunningPathKey);
            state.Enter();
            writer.WriteArrayHeader(value.RunningPath.Count);
            for (int i = 0; i < value.RunningPath.Count; i++)
            {
                writer.WriteInt32(value.RunningPath[i]);
            }
            state.Exit();
            state.Exit();
        }

        public void Deserialize (ref TReadBuffer reader, ref DeserializeState state, ref BehaviorRunnerControlState? value)
        {
            if (reader.TryReadNil())
            {
                value = null;
                return;
            }
            state.Enter();
            if (reader.ReadMapHeader(ref state) != 2)
            {
                throw new MessagePackSerializationException("Control state requires State and RunningPath.");
            }
            BehaviorRunnerState? status = null;
            int[]? path = null;
            for (int i = 0; i < 2; i++)
            {
                int length = reader.ReadStringHeader();
                if (length == StateKey.Length && !status.HasValue)
                {
                    ReadKey(ref reader, StateKey);
                    status = (BehaviorRunnerState)reader.ReadInt32();
                }
                else if (length == RunningPathKey.Length && path == null)
                {
                    ReadKey(ref reader, RunningPathKey);
                    state.Enter();
                    int count = reader.ReadArrayHeader(ref state);
                    if (count > reader.BytesRemaining)
                    {
                        throw new MessagePackSerializationException("The running path is truncated.");
                    }
                    path = count == 0 ? Array.Empty<int>() : new int[count];
                    for (int j = 0; j < count; j++)
                    {
                        path[j] = reader.ReadInt32();
                    }
                    state.Exit();
                }
                else
                {
                    throw new MessagePackSerializationException("Control state contains an unknown or duplicate field.");
                }
            }
            state.Exit();
            value = new BehaviorRunnerControlState(status!.Value, path!);
        }

        private static void ReadKey (ref TReadBuffer reader, ReadOnlySpan<byte> expected)
        {
            if (!reader.TryGetSpan(expected.Length, out var span) || !span.Slice(0, expected.Length).SequenceEqual(expected))
            {
                throw new MessagePackSerializationException("Control state contains an invalid field.");
            }
            reader.Advance(expected.Length);
        }
    }
}
