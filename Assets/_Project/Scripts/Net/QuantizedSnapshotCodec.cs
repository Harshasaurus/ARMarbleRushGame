using MarbleCraft.Physics;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

namespace MarbleCraft.Net
{
    /// <summary>Packs MarbleSnapshot poses into exactly 18 bytes/marble (<= 1.54 KB/s for 4 marbles at 20 Hz).</summary>
    public static class QuantizedSnapshotCodec
    {
        public const int BytesPerMarble = 18;
        public const int HeaderBytes = 5; // float elapsed (4) + byte count (1)
        private const float PosScale = 1000f; // ±32.767 sim m at 1 mm precision
        private const float RotScale = 32767f;
        private const float VelScale = 6f; // ±21.1 sim m/s (covers 18 u/s clamp)

        public static int ComputePacketSize(int marbleCount) => HeaderBytes + marbleCount * BytesPerMarble;

        public static void WriteMarble(ref FastBufferWriter writer, in MarbleSnapshot s)
        {
            short px = QuantizeShort(s.Position.x, PosScale);
            short py = QuantizeShort(s.Position.y, PosScale);
            short pz = QuantizeShort(s.Position.z, PosScale);

            Quaternion q = NormalizeSafe(s.Rotation);
            short rx = QuantizeShort(q.x, RotScale);
            short ry = QuantizeShort(q.y, RotScale);
            short rz = QuantizeShort(q.z, RotScale);
            short rw = QuantizeShort(q.w, RotScale);

            sbyte vx = QuantizeSByte(s.Velocity.x, VelScale);
            sbyte vy = QuantizeSByte(s.Velocity.y, VelScale);
            sbyte vz = QuantizeSByte(s.Velocity.z, VelScale);

            byte meta = (byte)(
                (s.MarbleId & 0x03) |
                ((s.OwnerSlot & 0x03) << 2) |
                ((s.StateFlags & 0x0F) << 4));

            writer.WriteValueSafe(px);
            writer.WriteValueSafe(py);
            writer.WriteValueSafe(pz);
            writer.WriteValueSafe(rx);
            writer.WriteValueSafe(ry);
            writer.WriteValueSafe(rz);
            writer.WriteValueSafe(rw);
            writer.WriteValueSafe(vx);
            writer.WriteValueSafe(vy);
            writer.WriteValueSafe(vz);
            writer.WriteValueSafe(meta);
        }

        public static MarbleSnapshot ReadMarble(ref FastBufferReader reader)
        {
            reader.ReadValueSafe(out short px);
            reader.ReadValueSafe(out short py);
            reader.ReadValueSafe(out short pz);
            reader.ReadValueSafe(out short rx);
            reader.ReadValueSafe(out short ry);
            reader.ReadValueSafe(out short rz);
            reader.ReadValueSafe(out short rw);
            reader.ReadValueSafe(out sbyte vx);
            reader.ReadValueSafe(out sbyte vy);
            reader.ReadValueSafe(out sbyte vz);
            reader.ReadValueSafe(out byte meta);

            var pos = new Vector3(px / PosScale, py / PosScale, pz / PosScale);
            var rot = NormalizeSafe(new Quaternion(rx / RotScale, ry / RotScale, rz / RotScale, rw / RotScale));
            var vel = new Vector3(vx / VelScale, vy / VelScale, vz / VelScale);
            byte id = (byte)(meta & 0x03);
            byte owner = (byte)((meta >> 2) & 0x03);
            byte flags = (byte)((meta >> 4) & 0x0F);

            return new MarbleSnapshot(id, owner, pos, rot, vel, flags, 0f);
        }

        private static short QuantizeShort(float value, float scale)
        {
            int scaled = Mathf.RoundToInt(value * scale);
            return (short)Mathf.Clamp(scaled, short.MinValue, short.MaxValue);
        }

        private static sbyte QuantizeSByte(float value, float scale)
        {
            int scaled = Mathf.RoundToInt(value * scale);
            return (sbyte)Mathf.Clamp(scaled, sbyte.MinValue, sbyte.MaxValue);
        }

        private static Quaternion NormalizeSafe(Quaternion q)
        {
            float magSq = q.x * q.x + q.y * q.y + q.z * q.z + q.w * q.w;
            if (magSq < 1e-6f) return Quaternion.identity;
            float inv = 1f / Mathf.Sqrt(magSq);
            return new Quaternion(q.x * inv, q.y * inv, q.z * inv, q.w * inv);
        }
    }
}
