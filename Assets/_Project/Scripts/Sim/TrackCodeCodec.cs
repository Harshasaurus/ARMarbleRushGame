using System;
using System.IO;
using System.IO.Compression;

namespace MarbleCraft.Sim
{
    /// <summary>Binary + Deflate + CRC-16 + Base64Url codec for shareable MR1- Track Codes (GDD Section 5).</summary>
    public static class TrackCodeCodec
    {
        private const int HeaderBytes = 8;
        private const int RecordBytes = 5;
        private const int CrcBytes = 2;
        private const int MinRawBytes = HeaderBytes + CrcBytes;

        /// <summary>Encodes a TrackData snapshot into a compact MR1- Base64Url string.</summary>
        public static string Encode(TrackData track)
        {
            if (track == null)
            {
                throw new ArgumentNullException(nameof(track));
            }

            PlacedPieceRecord[] pieces = track.Pieces ?? Array.Empty<PlacedPieceRecord>();
            if (pieces.Length > SimConstants.MaxBoardPieces)
            {
                throw new ArgumentOutOfRangeException(nameof(track), "Track piece count exceeds MaxBoardPieces (64).");
            }

            int payloadSize = HeaderBytes + pieces.Length * RecordBytes;
            byte[] raw = new byte[payloadSize + CrcBytes];

            raw[0] = track.Version == 0 ? (byte)1 : track.Version;
            raw[1] = (byte)track.Mode;
            raw[2] = SimConstants.GridX;
            raw[3] = SimConstants.GridY;
            raw[4] = SimConstants.GridZ;
            raw[5] = (byte)(track.BudgetKp & 0xFF);
            raw[6] = (byte)((track.BudgetKp >> 8) & 0xFF);
            raw[7] = track.Flags;

            int offset = HeaderBytes;
            for (int i = 0; i < pieces.Length; i++)
            {
                PlacedPieceRecord p = pieces[i];
                ushort packedCellAndRot = (ushort)(
                    (p.X & 0xF)
                    | ((p.Y & 0x7) << 4)
                    | ((p.Z & 0xF) << 7)
                    | ((p.RotStepsY & 0x3) << 11)
                    | ((p.OwnerSlot & 0x3) << 13));

                raw[offset] = (byte)(p.PaletteIndex & 0xFF);
                raw[offset + 1] = (byte)((p.PaletteIndex >> 8) & 0xFF);
                raw[offset + 2] = (byte)(packedCellAndRot & 0xFF);
                raw[offset + 3] = (byte)((packedCellAndRot >> 8) & 0xFF);
                raw[offset + 4] = p.Flags;
                offset += RecordBytes;
            }

            ushort crc = Crc16Ccitt.Compute(raw, 0, payloadSize);
            raw[payloadSize] = (byte)(crc & 0xFF);
            raw[payloadSize + 1] = (byte)((crc >> 8) & 0xFF);

            byte[] compressed;
            using (var ms = new MemoryStream())
            {
                using (var deflate = new DeflateStream(ms, CompressionLevel.Optimal, leaveOpen: true))
                {
                    deflate.Write(raw, 0, raw.Length);
                }

                compressed = ms.ToArray();
            }

            return SimConstants.TrackCodePrefix + ToBase64Url(compressed);
        }

        /// <summary>Decodes and validates an MR1- Track Code without throwing exceptions on malformed input.</summary>
        public static TrackDecodeResult Decode(string code, PieceSpec[] specs)
        {
            if (string.IsNullOrWhiteSpace(code))
            {
                return TrackDecodeResult.Fail(TrackDecodeStatus.InvalidPrefix, "Track code is empty.");
            }

            string trimmed = code.Trim();
            if (!trimmed.StartsWith(SimConstants.TrackCodePrefix, StringComparison.Ordinal))
            {
                return TrackDecodeResult.Fail(TrackDecodeStatus.InvalidPrefix, "Track code must begin with MR1-.");
            }

            string body = trimmed.Substring(SimConstants.TrackCodePrefix.Length);
            if (!TryFromBase64Url(body, out byte[] compressed) || compressed.Length == 0)
            {
                return TrackDecodeResult.Fail(TrackDecodeStatus.InvalidBase64, "Invalid Base64Url encoding.");
            }

            TrackDecodeStatus decompressStatus = TryDecompressBounded(compressed, out byte[] raw, out int rawLen);
            if (decompressStatus != TrackDecodeStatus.Ok)
            {
                string msg = decompressStatus == TrackDecodeStatus.ZipBombExceeded
                    ? "Decompressed payload exceeded 16 KB safety cap."
                    : "Corrupt compressed Track Code stream.";
                return TrackDecodeResult.Fail(decompressStatus, msg);
            }

            if (rawLen < MinRawBytes || ((rawLen - MinRawBytes) % RecordBytes) != 0)
            {
                return TrackDecodeResult.Fail(TrackDecodeStatus.InvalidLength, "Malformed track record length.");
            }

            int payloadSize = rawLen - CrcBytes;
            ushort expectedCrc = (ushort)(raw[payloadSize] | (raw[payloadSize + 1] << 8));
            ushort actualCrc = Crc16Ccitt.Compute(raw, 0, payloadSize);
            if (expectedCrc != actualCrc)
            {
                return TrackDecodeResult.Fail(TrackDecodeStatus.CorruptCrc, "CRC-16 checksum mismatch.");
            }

            byte version = raw[0];
            byte modeByte = raw[1];
            byte gridX = raw[2];
            byte gridY = raw[3];
            byte gridZ = raw[4];
            ushort budgetKp = (ushort)(raw[5] | (raw[6] << 8));
            byte flags = raw[7];

            if (version != 1
                || modeByte > (byte)GameMode.BestOf3
                || gridX != SimConstants.GridX
                || gridY != SimConstants.GridY
                || gridZ != SimConstants.GridZ)
            {
                return TrackDecodeResult.Fail(TrackDecodeStatus.InvalidHeader, "Unsupported track header version, mode, or dimensions.");
            }

            int pieceCount = (payloadSize - HeaderBytes) / RecordBytes;
            if (pieceCount > SimConstants.MaxBoardPieces)
            {
                return TrackDecodeResult.Fail(TrackDecodeStatus.PieceCapExceeded, "Track contains more than 64 pieces.");
            }

            if (specs == null)
            {
                return TrackDecodeResult.Fail(TrackDecodeStatus.UnknownPiece, "Piece specification catalog missing.");
            }

            var pieces = new PlacedPieceRecord[pieceCount];
            int offset = HeaderBytes;
            for (int i = 0; i < pieceCount; i++)
            {
                ushort paletteIndex = (ushort)(raw[offset] | (raw[offset + 1] << 8));
                if (paletteIndex >= specs.Length || !specs[paletteIndex].IsValid)
                {
                    return TrackDecodeResult.Fail(TrackDecodeStatus.UnknownPiece, $"Unknown PaletteIndex {paletteIndex} at piece {i}.");
                }

                ushort packed = (ushort)(raw[offset + 2] | (raw[offset + 3] << 8));
                byte variantFlags = raw[offset + 4];
                offset += RecordBytes;

                byte x = (byte)(packed & 0xF);
                byte y = (byte)((packed >> 4) & 0x7);
                byte z = (byte)((packed >> 7) & 0xF);
                byte rotStepsY = (byte)((packed >> 11) & 0x3);
                byte ownerSlot = (byte)((packed >> 13) & 0x3);

                pieces[i] = new PlacedPieceRecord(paletteIndex, x, y, z, rotStepsY, ownerSlot, variantFlags);
            }

            var mode = (GameMode)modeByte;
            var world = new GridWorld(mode, budgetKp);
            var validator = new PlacementValidator(world, specs);

            for (int i = 0; i < pieces.Length; i++)
            {
                PlacedPieceRecord rec = pieces[i];
                PlacementResult res = validator.TryPlace(
                    rec.PaletteIndex,
                    rec.Origin,
                    rec.RotStepsY,
                    rec.OwnerSlot,
                    rec.Flags,
                    MatchPhase.BuildPhase);

                if (!res.Accepted)
                {
                    return TrackDecodeResult.Fail(
                        TrackDecodeStatus.ValidationFailed,
                        $"Piece {i} rejected by PlacementValidator: {res.Reason}",
                        res.Reason);
                }
            }

            var track = new TrackData(mode, budgetKp, pieces, flags) { Version = version };
            return TrackDecodeResult.Success(track);
        }

        private static TrackDecodeStatus TryDecompressBounded(byte[] compressed, out byte[] raw, out int totalBytes)
        {
            raw = new byte[SimConstants.MaxTrackCodeDecompressedBytes + 1];
            totalBytes = 0;

            try
            {
                using (var input = new MemoryStream(compressed))
                using (var deflate = new DeflateStream(input, CompressionMode.Decompress))
                {
                    while (true)
                    {
                        int remaining = raw.Length - totalBytes;
                        int read = deflate.Read(raw, totalBytes, remaining);
                        if (read == 0)
                        {
                            break;
                        }

                        totalBytes += read;
                        if (totalBytes > SimConstants.MaxTrackCodeDecompressedBytes)
                        {
                            return TrackDecodeStatus.ZipBombExceeded;
                        }
                    }
                }

                return TrackDecodeStatus.Ok;
            }
            catch (InvalidDataException)
            {
                return TrackDecodeStatus.DecompressFailed;
            }
            catch (Exception)
            {
                return TrackDecodeStatus.DecompressFailed;
            }
        }

        private static string ToBase64Url(byte[] bytes)
        {
            string b64 = Convert.ToBase64String(bytes);
            int trimmedLen = b64.Length;
            while (trimmedLen > 0 && b64[trimmedLen - 1] == '=')
            {
                trimmedLen--;
            }

            char[] chars = new char[trimmedLen];
            for (int i = 0; i < trimmedLen; i++)
            {
                char c = b64[i];
                if (c == '+')
                {
                    chars[i] = '-';
                }
                else if (c == '/')
                {
                    chars[i] = '_';
                }
                else
                {
                    chars[i] = c;
                }
            }

            return new string(chars);
        }

        private static bool TryFromBase64Url(string text, out byte[] bytes)
        {
            bytes = null;
            if (string.IsNullOrEmpty(text))
            {
                return false;
            }

            int mod4 = text.Length & 3;
            if (mod4 == 1)
            {
                return false;
            }

            int pad = mod4 == 0 ? 0 : 4 - mod4;
            char[] chars = new char[text.Length + pad];
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                if (c == '-')
                {
                    chars[i] = '+';
                }
                else if (c == '_')
                {
                    chars[i] = '/';
                }
                else if ((c >= 'A' && c <= 'Z')
                    || (c >= 'a' && c <= 'z')
                    || (c >= '0' && c <= '9'))
                {
                    chars[i] = c;
                }
                else
                {
                    return false;
                }
            }

            for (int i = 0; i < pad; i++)
            {
                chars[text.Length + i] = '=';
            }

            try
            {
                bytes = Convert.FromBase64String(new string(chars));
                return true;
            }
            catch (FormatException)
            {
                return false;
            }
        }
    }
}
