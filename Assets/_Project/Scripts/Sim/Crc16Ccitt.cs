namespace MarbleCraft.Sim
{
    /// <summary>Deterministic CCITT-FALSE CRC-16 (poly 0x1021, init 0xFFFF) for Track Codes.</summary>
    public static class Crc16Ccitt
    {
        /// <summary>Computes 16-bit CRC over buffer[offset .. offset + count - 1].</summary>
        public static ushort Compute(byte[] buffer, int offset, int count)
        {
            ushort crc = 0xFFFF;
            for (int i = 0; i < count; i++)
            {
                crc ^= (ushort)(buffer[offset + i] << 8);
                for (int bit = 0; bit < 8; bit++)
                {
                    if ((crc & 0x8000) != 0)
                    {
                        crc = (ushort)((crc << 1) ^ 0x1021);
                    }
                    else
                    {
                        crc <<= 1;
                    }
                }
            }

            return crc;
        }
    }
}
