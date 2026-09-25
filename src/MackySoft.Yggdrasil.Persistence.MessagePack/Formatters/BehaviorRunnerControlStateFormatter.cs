using System;
using System.Buffers;
using System.Text;
using MackySoft.Yggdrasil.Execution;
using MackySoft.Yggdrasil.Runtime.State;
using MessagePack;
using MessagePack.Formatters;

namespace MackySoft.Yggdrasil.Persistence.MessagePack
{
    internal sealed class BehaviorRunnerControlStateFormatter : IMessagePackFormatter<BehaviorRunnerControlState?>
    {
        private static readonly byte[] StateKey = Encoding.UTF8.GetBytes(nameof(BehaviorRunnerControlState.State));
        private static readonly byte[] RunningPathKey = Encoding.UTF8.GetBytes(nameof(BehaviorRunnerControlState.RunningPath));

        public void Serialize (ref MessagePackWriter writer, BehaviorRunnerControlState? value, MessagePackSerializerOptions options)
        {
            if (value == null)
            {
                writer.WriteNil();
                return;
            }
            writer.WriteMapHeader(2);
            writer.Write(nameof(BehaviorRunnerControlState.State));
            writer.Write((int)value.State);
            writer.Write(nameof(BehaviorRunnerControlState.RunningPath));
            writer.WriteArrayHeader(value.RunningPath.Count);
            for (int i = 0; i < value.RunningPath.Count; i++)
            {
                writer.Write(value.RunningPath[i]);
            }
        }

        public BehaviorRunnerControlState? Deserialize (ref MessagePackReader reader, MessagePackSerializerOptions options)
        {
            if (reader.TryReadNil())
            {
                return null;
            }
            options.Security.DepthStep(ref reader);
            try
            {
                if (reader.ReadMapHeader() != 2)
                {
                    throw new MessagePackSerializationException("Control state requires State and RunningPath.");
                }
                BehaviorRunnerState? state = null;
                int[]? path = null;
                for (int i = 0; i < 2; i++)
                {
                    ReadOnlySequence<byte>? key = reader.ReadStringSequence();
                    if (MatchesKey(key, StateKey) && !state.HasValue)
                    {
                        state = (BehaviorRunnerState)reader.ReadInt32();
                    }
                    else if (MatchesKey(key, RunningPathKey) && path == null)
                    {
                        path = ReadRunningPath(ref reader, options);
                    }
                    else
                    {
                        throw new MessagePackSerializationException("Control state contains an unknown or duplicate field.");
                    }
                }
                return new BehaviorRunnerControlState(state!.Value, path!);
            }
            finally
            {
                reader.Depth--;
            }
        }

        private static bool MatchesKey (ReadOnlySequence<byte>? key, ReadOnlySpan<byte> expected)
        {
            if (!key.HasValue || key.Value.Length != expected.Length)
            {
                return false;
            }
            int offset = 0;
            foreach (ReadOnlyMemory<byte> segment in key.Value)
            {
                if (!segment.Span.SequenceEqual(expected.Slice(offset, segment.Length)))
                {
                    return false;
                }
                offset += segment.Length;
            }
            return true;
        }

        private static int[] ReadRunningPath (ref MessagePackReader reader, MessagePackSerializerOptions options)
        {
            options.Security.DepthStep(ref reader);
            try
            {
                int count = reader.ReadArrayHeader();
                // Every encoded integer needs at least one byte. Check before allocating from an untrusted count.
                if (count > reader.Sequence.Length - reader.Consumed)
                {
                    throw new MessagePackSerializationException("The running path is truncated.");
                }
                int[] result = count == 0 ? Array.Empty<int>() : new int[count];
                for (int i = 0; i < count; i++)
                {
                    result[i] = reader.ReadInt32();
                }
                return result;
            }
            finally
            {
                reader.Depth--;
            }
        }
    }
}
