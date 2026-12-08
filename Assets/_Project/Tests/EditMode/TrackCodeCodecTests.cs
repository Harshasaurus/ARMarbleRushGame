using System;
using System.IO;
using System.IO.Compression;
using MarbleCraft.Sim;
using NUnit.Framework;

namespace MarbleCraft.Tests.EditMode
{
    /// <summary>Verifies M1 binary MR1- Track Code serialization, validation, and attack resistance.</summary>
    public sealed class TrackCodeCodecTests
    {
        private PieceSpec[] _specs;

        [SetUp]
        public void SetUp()
        {
            _specs = TestPieceSpecs.CreateCanonicalCatalog();
        }

        [Test]
        public void RoundTrip_EmptyAndSinglePieceTracks_PreserveExactFields()
        {
            var empty = new TrackData(GameMode.SoloPuzzle, 100, Array.Empty<PlacedPieceRecord>(), flags: 3);
            string emptyCode = TrackCodeCodec.Encode(empty);
            Assert.That(emptyCode, Does.StartWith("MR1-"));

            TrackDecodeResult decodedEmpty = TrackCodeCodec.Decode(emptyCode, _specs);
            Assert.IsTrue(decodedEmpty.IsSuccess);
            Assert.AreEqual(GameMode.SoloPuzzle, decodedEmpty.Track.Mode);
            Assert.AreEqual(100, decodedEmpty.Track.BudgetKp);
            Assert.AreEqual(3, decodedEmpty.Track.Flags);
            Assert.AreEqual(0, decodedEmpty.Track.Pieces.Length);

            var singlePiece = new PlacedPieceRecord(2, 6, 3, 4, rotStepsY: 3, ownerSlot: 1, flags: 5);
            var single = new TrackData(GameMode.SharedChaos, 100, new[] { singlePiece });
            string singleCode = TrackCodeCodec.Encode(single);
            TrackDecodeResult decodedSingle = TrackCodeCodec.Decode(singleCode, _specs);

            Assert.IsTrue(decodedSingle.IsSuccess);
            Assert.AreEqual(1, decodedSingle.Track.Pieces.Length);
            Assert.AreEqual(singlePiece, decodedSingle.Track.Pieces[0]);
        }

        [Test]
        public void RoundTrip_SixtyFourPieceTrack_AcrossAllRotationsAndOwnerSlots_DecodesIdentically()
        {
            var pieces = new PlacedPieceRecord[SimConstants.MaxBoardPieces];
            int idx = 0;

            // Place 64 valid non-overlapping 1x1x1 pieces (x = 4..11 [8], z = 0..7 [8]) -> 32 Slot 1, 32 Slot 2
            for (int x = 4; x < 12; x++)
            {
                for (int z = 0; z < 8; z++)
                {
                    byte rot = (byte)((x + z) & 3);
                    byte owner = idx < 32 ? (byte)1 : (byte)2;
                    ushort palette = (ushort)((idx & 1) == 0 ? 0 : 2); // ramp_gentle (5 KP) or turn_banked_90 (6 KP)
                    byte flags = (byte)(idx & 7);
                    pieces[idx++] = new PlacedPieceRecord(palette, (byte)x, 0, (byte)z, rot, owner, flags);
                }
            }

            var original = new TrackData(GameMode.SharedChaos, 500, pieces);
            string code = TrackCodeCodec.Encode(original);
            Assert.That(code, Does.StartWith("MR1-"));

            TrackDecodeResult decoded = TrackCodeCodec.Decode(code, _specs);
            Assert.IsTrue(decoded.IsSuccess, decoded.Message);
            Assert.AreEqual(64, decoded.Track.Pieces.Length);

            for (int i = 0; i < 64; i++)
            {
                Assert.AreEqual(pieces[i], decoded.Track.Pieces[i], $"Mismatch at piece index {i}");
            }
        }

        [Test]
        public void CorruptCrc_And_MalformedStrings_FailCleanlyWithoutExceptions()
        {
            var valid = new TrackData(GameMode.SharedChaos, 100, new[]
            {
                new PlacedPieceRecord(0, 5, 1, 3, 1, 1)
            });
            string code = TrackCodeCodec.Encode(valid);

            // Corrupt trailing character before checksum verification
            char[] chars = code.ToCharArray();
            chars[chars.Length - 1] = chars[chars.Length - 1] == 'A' ? 'B' : 'A';
            string corrupted = new string(chars);

            TrackDecodeResult corruptRes = TrackCodeCodec.Decode(corrupted, _specs);
            Assert.IsFalse(corruptRes.IsSuccess);
            Assert.IsTrue(
                corruptRes.Status == TrackDecodeStatus.CorruptCrc
                || corruptRes.Status == TrackDecodeStatus.DecompressFailed
                || corruptRes.Status == TrackDecodeStatus.InvalidBase64
                || corruptRes.Status == TrackDecodeStatus.InvalidLength);

            Assert.AreEqual(TrackDecodeStatus.InvalidPrefix, TrackCodeCodec.Decode("BAD-1234", _specs).Status);
            Assert.AreEqual(TrackDecodeStatus.InvalidBase64, TrackCodeCodec.Decode("MR1-***!***", _specs).Status);
            Assert.AreEqual(TrackDecodeStatus.InvalidPrefix, TrackCodeCodec.Decode(string.Empty, _specs).Status);

            // Flip byte directly inside uncompressed CRC trailer then recompress to guarantee CorruptCrc path
            byte[] deterministicRaw = { 1, 2, 16, 8, 10, 100, 0, 0, 0xAA, 0x55 };
            string crcMismatchCode = EncodeRawBytes(deterministicRaw);
            Assert.AreEqual(TrackDecodeStatus.CorruptCrc, TrackCodeCodec.Decode(crcMismatchCode, _specs).Status);
        }

        [Test]
        public void ZipBomb_And_UnknownPaletteIndex_And_HaloViolation_RejectGracefully()
        {
            // 1. Zip bomb (> 16 KB decompressed)
            byte[] bombBytes = new byte[SimConstants.MaxTrackCodeDecompressedBytes + 4096];
            string bombCode = EncodeRawBytes(bombBytes);
            TrackDecodeResult bombResult = TrackCodeCodec.Decode(bombCode, _specs);
            Assert.IsFalse(bombResult.IsSuccess);
            Assert.AreEqual(TrackDecodeStatus.ZipBombExceeded, bombResult.Status);

            // 2. Unknown PaletteIndex (99)
            var unknownTrack = new TrackData(GameMode.SharedChaos, 100, new[]
            {
                new PlacedPieceRecord(99, 5, 0, 4, 0, 1)
            });
            string unknownCode = TrackCodeCodec.Encode(unknownTrack);
            TrackDecodeResult unknownRes = TrackCodeCodec.Decode(unknownCode, _specs);
            Assert.IsFalse(unknownRes.IsSuccess);
            Assert.AreEqual(TrackDecodeStatus.UnknownPiece, unknownRes.Status);

            // 3. Halo tampering fails PlacementValidator cleanly
            var haloTrack = new TrackData(GameMode.SharedChaos, 100, new[]
            {
                new PlacedPieceRecord(0, 14, 0, 4, 0, 1)
            });
            string haloCode = TrackCodeCodec.Encode(haloTrack);
            TrackDecodeResult haloRes = TrackCodeCodec.Decode(haloCode, _specs);
            Assert.IsFalse(haloRes.IsSuccess);
            Assert.AreEqual(TrackDecodeStatus.ValidationFailed, haloRes.Status);
            Assert.AreEqual(RejectReason.ProtectedHalo, haloRes.PlacementReason);
        }

        private static string EncodeRawBytes(byte[] raw)
        {
            using (var ms = new MemoryStream())
            {
                using (var deflate = new DeflateStream(ms, CompressionLevel.Optimal, leaveOpen: true))
                {
                    deflate.Write(raw, 0, raw.Length);
                }

                string b64 = Convert.ToBase64String(ms.ToArray())
                    .TrimEnd('=')
                    .Replace('+', '-')
                    .Replace('/', '_');
                return SimConstants.TrackCodePrefix + b64;
            }
        }
    }
}
