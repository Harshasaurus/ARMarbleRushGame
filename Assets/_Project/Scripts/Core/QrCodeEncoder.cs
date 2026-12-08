using System;
using System.Text;

namespace MarbleCraft.Core
{
    /// <summary>Pure-C# ISO 18004 Byte-Mode QR Code generator (Versions 1–9, Error Correction Level L, max 230 UTF-8 bytes).</summary>
    public static class QrCodeEncoder
    {
        private readonly struct VersionSpec
        {
            public readonly int Version;
            public readonly int Size;
            public readonly int TotalDataCodewords;
            public readonly int EcPerBlock;
            public readonly int Blocks;
            public readonly int[] AlignCenters;
            public readonly int VersionBits;

            public VersionSpec(int version, int size, int totalData, int ecPerBlock, int blocks, int[] alignCenters, int versionBits)
            {
                Version = version;
                Size = size;
                TotalDataCodewords = totalData;
                EcPerBlock = ecPerBlock;
                Blocks = blocks;
                AlignCenters = alignCenters;
                VersionBits = versionBits;
            }
        }

        private static readonly VersionSpec[] Versions =
        {
            new VersionSpec(1, 21, 19, 7, 1, Array.Empty<int>(), 0),
            new VersionSpec(2, 25, 34, 10, 1, new[] { 6, 18 }, 0),
            new VersionSpec(3, 29, 55, 15, 1, new[] { 6, 22 }, 0),
            new VersionSpec(4, 33, 80, 20, 1, new[] { 6, 26 }, 0),
            new VersionSpec(5, 37, 108, 26, 1, new[] { 6, 30 }, 0),
            new VersionSpec(6, 41, 136, 18, 2, new[] { 6, 34 }, 0),
            new VersionSpec(7, 45, 156, 20, 2, new[] { 6, 22, 38 }, 0x07C94),
            new VersionSpec(8, 49, 194, 24, 2, new[] { 6, 24, 42 }, 0x085BC),
            new VersionSpec(9, 53, 232, 30, 2, new[] { 6, 26, 46 }, 0x09A99)
        };

        // Precomputed BCH(15,5) format strings for EC Level L (01) with masks 0..7 XOR 0x5412
        private static readonly int[] FormatL = { 0x77C4, 0x72F3, 0x7DAA, 0x789D, 0x662F, 0x6318, 0x6C41, 0x6976 };

        /// <summary>Encodes UTF-8 text into a square black/white module array (true = dark module) with 4-module quiet zone.</summary>
        public static bool EncodeMatrix(string text, out int size, out bool[] modules)
        {
            byte[] utf8 = Encoding.UTF8.GetBytes(text ?? string.Empty);
            VersionSpec spec = default;
            bool found = false;
            for (int i = 0; i < Versions.Length; i++)
            {
                if (utf8.Length <= Versions[i].TotalDataCodewords - 2)
                {
                    spec = Versions[i];
                    found = true;
                    break;
                }
            }

            if (!found)
            {
                size = 0;
                modules = Array.Empty<bool>();
                return false;
            }

            byte[] data = BuildDataCodewords(utf8, spec.TotalDataCodewords);
            byte[] stream = InterleaveWithEcc(data, spec);

            int n = spec.Size;
            var bestModules = new bool[n * n];
            int bestPenalty = int.MaxValue;

            for (int mask = 0; mask < 8; mask++)
            {
                var grid = new bool[n * n];
                var isFunc = new bool[n * n];
                PlaceFunctionPatterns(grid, isFunc, spec, mask);
                PlaceDataBits(grid, isFunc, n, stream);
                ApplyMask(grid, isFunc, n, mask);
                int penalty = EvaluatePenalty(grid, n);
                if (penalty < bestPenalty)
                {
                    bestPenalty = penalty;
                    Array.Copy(grid, bestModules, grid.Length);
                }
            }

            const int quiet = 4;
            size = n + quiet * 2;
            modules = new bool[size * size];
            for (int y = 0; y < n; y++)
            {
                for (int x = 0; x < n; x++)
                {
                    modules[(y + quiet) * size + (x + quiet)] = bestModules[y * n + x];
                }
            }

            return true;
        }

        private static byte[] BuildDataCodewords(byte[] utf8, int capacity)
        {
            var buf = new byte[capacity];
            int bitPos = 0;

            AppendBits(buf, ref bitPos, 0b0100, 4); // Byte mode
            AppendBits(buf, ref bitPos, utf8.Length, 8);
            for (int i = 0; i < utf8.Length; i++)
            {
                AppendBits(buf, ref bitPos, utf8[i], 8);
            }

            int maxBits = capacity * 8;
            int term = Math.Min(4, maxBits - bitPos);
            AppendBits(buf, ref bitPos, 0, term);
            if ((bitPos & 7) != 0)
            {
                bitPos = (bitPos + 7) & ~7;
            }

            int idx = bitPos >> 3;
            bool alt = true;
            while (idx < capacity)
            {
                buf[idx++] = alt ? (byte)0xEC : (byte)0x11;
                alt = !alt;
            }

            return buf;
        }

        private static void AppendBits(byte[] buf, ref int bitPos, int value, int count)
        {
            for (int i = count - 1; i >= 0; i--)
            {
                if (((value >> i) & 1) != 0)
                {
                    buf[bitPos >> 3] |= (byte)(1 << (7 - (bitPos & 7)));
                }

                bitPos++;
            }
        }

        private static byte[] InterleaveWithEcc(byte[] data, in VersionSpec spec)
        {
            int blockDataLen = spec.TotalDataCodewords / spec.Blocks;
            int ecLen = spec.EcPerBlock;
            byte[] poly = ComputeRsGenerator(ecLen);

            var dataBlocks = new byte[spec.Blocks][];
            var eccBlocks = new byte[spec.Blocks][];
            for (int b = 0; b < spec.Blocks; b++)
            {
                dataBlocks[b] = new byte[blockDataLen];
                Array.Copy(data, b * blockDataLen, dataBlocks[b], 0, blockDataLen);
                eccBlocks[b] = ComputeRsRemainder(dataBlocks[b], poly, ecLen);
            }

            var result = new byte[spec.TotalDataCodewords + spec.Blocks * ecLen];
            int k = 0;
            for (int i = 0; i < blockDataLen; i++)
            {
                for (int b = 0; b < spec.Blocks; b++)
                {
                    result[k++] = dataBlocks[b][i];
                }
            }

            for (int i = 0; i < ecLen; i++)
            {
                for (int b = 0; b < spec.Blocks; b++)
                {
                    result[k++] = eccBlocks[b][i];
                }
            }

            return result;
        }

        private static byte[] ComputeRsGenerator(int degree)
        {
            var result = new byte[degree];
            result[degree - 1] = 1;
            byte root = 1;
            for (int i = 0; i < degree; i++)
            {
                for (int j = 0; j < degree; j++)
                {
                    result[j] = GfMul(result[j], root);
                    if (j + 1 < degree)
                    {
                        result[j] ^= result[j + 1];
                    }
                }

                root = GfMul(root, 0x02);
            }

            return result;
        }

        private static byte[] ComputeRsRemainder(byte[] data, byte[] gen, int degree)
        {
            var rem = new byte[degree];
            for (int i = 0; i < data.Length; i++)
            {
                byte factor = (byte)(data[i] ^ rem[0]);
                Array.Copy(rem, 1, rem, 0, degree - 1);
                rem[degree - 1] = 0;
                for (int j = 0; j < degree; j++)
                {
                    rem[j] ^= GfMul(gen[j], factor);
                }
            }

            return rem;
        }

        private static byte GfMul(byte x, byte y)
        {
            int z = 0;
            for (int i = 7; i >= 0; i--)
            {
                z = (z << 1) ^ ((z >> 7) * 0x11D);
                z ^= ((y >> i) & 1) * x;
            }

            return (byte)z;
        }

        private static void PlaceFunctionPatterns(bool[] grid, bool[] isFunc, in VersionSpec spec, int mask)
        {
            int n = spec.Size;
            DrawFinder(grid, isFunc, n, 0, 0);
            DrawFinder(grid, isFunc, n, n - 7, 0);
            DrawFinder(grid, isFunc, n, 0, n - 7);

            for (int i = 8; i < n - 8; i++)
            {
                bool dark = (i & 1) == 0;
                SetFunc(grid, isFunc, n, i, 6, dark);
                SetFunc(grid, isFunc, n, 6, i, dark);
            }

            SetFunc(grid, isFunc, n, 8, 4 * spec.Version + 9, true); // Dark module

            int[] centers = spec.AlignCenters;
            for (int i = 0; i < centers.Length; i++)
            {
                for (int j = 0; j < centers.Length; j++)
                {
                    if ((i == 0 && j == 0) || (i == 0 && j == centers.Length - 1) || (i == centers.Length - 1 && j == 0))
                    {
                        continue;
                    }

                    DrawAlignment(grid, isFunc, n, centers[i], centers[j]);
                }
            }

            DrawFormatBits(grid, isFunc, n, mask);
            if (spec.Version >= 7)
            {
                DrawVersionBits(grid, isFunc, n, spec.VersionBits);
            }
        }

        private static void DrawFinder(bool[] grid, bool[] isFunc, int n, int left, int top)
        {
            for (int dy = -1; dy <= 7; dy++)
            {
                int y = top + dy;
                if (y < 0 || y >= n)
                {
                    continue;
                }

                for (int dx = -1; dx <= 7; dx++)
                {
                    int x = left + dx;
                    if (x < 0 || x >= n)
                    {
                        continue;
                    }

                    int dist = Math.Max(Math.Abs(dx - 3), Math.Abs(dy - 3));
                    bool dark = dist != 2 && dist != 4;
                    SetFunc(grid, isFunc, n, x, y, dark);
                }
            }
        }

        private static void DrawAlignment(bool[] grid, bool[] isFunc, int n, int cx, int cy)
        {
            for (int dy = -2; dy <= 2; dy++)
            {
                for (int dx = -2; dx <= 2; dx++)
                {
                    int dist = Math.Max(Math.Abs(dx), Math.Abs(dy));
                    SetFunc(grid, isFunc, n, cx + dx, cy + dy, dist != 1);
                }
            }
        }

        private static void DrawFormatBits(bool[] grid, bool[] isFunc, int n, int mask)
        {
            int bits = FormatL[mask & 7];
            for (int i = 0; i <= 5; i++) SetFunc(grid, isFunc, n, 8, i, ((bits >> i) & 1) != 0);
            SetFunc(grid, isFunc, n, 8, 7, ((bits >> 6) & 1) != 0);
            SetFunc(grid, isFunc, n, 8, 8, ((bits >> 7) & 1) != 0);
            SetFunc(grid, isFunc, n, 7, 8, ((bits >> 8) & 1) != 0);
            for (int i = 9; i < 15; i++) SetFunc(grid, isFunc, n, 14 - i, 8, ((bits >> i) & 1) != 0);

            for (int i = 0; i < 8; i++) SetFunc(grid, isFunc, n, n - 1 - i, 8, ((bits >> i) & 1) != 0);
            for (int i = 8; i < 15; i++) SetFunc(grid, isFunc, n, 8, n - 15 + i, ((bits >> i) & 1) != 0);
        }

        private static void DrawVersionBits(bool[] grid, bool[] isFunc, int n, int vBits)
        {
            for (int i = 0; i < 18; i++)
            {
                bool bit = ((vBits >> i) & 1) != 0;
                int a = n - 11 + i % 3;
                int b = i / 3;
                SetFunc(grid, isFunc, n, a, b, bit);
                SetFunc(grid, isFunc, n, b, a, bit);
            }
        }

        private static void SetFunc(bool[] grid, bool[] isFunc, int n, int x, int y, bool dark)
        {
            int idx = y * n + x;
            isFunc[idx] = true;
            grid[idx] = dark;
        }

        private static void PlaceDataBits(bool[] grid, bool[] isFunc, int n, byte[] stream)
        {
            int bitIdx = 0;
            int totalBits = stream.Length * 8;
            for (int right = n - 1; right >= 1; right -= 2)
            {
                if (right == 6)
                {
                    right = 5;
                }

                for (int vert = 0; vert < n; vert++)
                {
                    bool upward = ((right + 1) & 2) == 0;
                    int y = upward ? (n - 1 - vert) : vert;
                    for (int j = 0; j < 2; j++)
                    {
                        int x = right - j;
                        int idx = y * n + x;
                        if (!isFunc[idx])
                        {
                            bool bit = false;
                            if (bitIdx < totalBits)
                            {
                                bit = ((stream[bitIdx >> 3] >> (7 - (bitIdx & 7))) & 1) != 0;
                                bitIdx++;
                            }

                            grid[idx] = bit;
                        }
                    }
                }
            }
        }

        private static void ApplyMask(bool[] grid, bool[] isFunc, int n, int mask)
        {
            for (int y = 0; y < n; y++)
            {
                for (int x = 0; x < n; x++)
                {
                    int idx = y * n + x;
                    if (isFunc[idx])
                    {
                        continue;
                    }

                    bool invert = mask switch
                    {
                        0 => ((x + y) & 1) == 0,
                        1 => (y & 1) == 0,
                        2 => (x % 3) == 0,
                        3 => ((x + y) % 3) == 0,
                        4 => (((x / 3) + (y >> 1)) & 1) == 0,
                        5 => ((x * y) & 1) + ((x * y) % 3) == 0,
                        6 => ((((x * y) & 1) + ((x * y) % 3)) & 1) == 0,
                        _ => ((((x + y) & 1) + ((x * y) % 3)) & 1) == 0
                    };

                    if (invert)
                    {
                        grid[idx] = !grid[idx];
                    }
                }
            }
        }

        private static int EvaluatePenalty(bool[] grid, int n)
        {
            int penalty = 0;
            for (int y = 0; y < n; y++)
            {
                int run = 1;
                for (int x = 1; x < n; x++)
                {
                    if (grid[y * n + x] == grid[y * n + x - 1])
                    {
                        run++;
                        if (run == 5) penalty += 3;
                        else if (run > 5) penalty += 1;
                    }
                    else
                    {
                        run = 1;
                    }
                }
            }

            for (int x = 0; x < n; x++)
            {
                int run = 1;
                for (int y = 1; y < n; y++)
                {
                    if (grid[y * n + x] == grid[(y - 1) * n + x])
                    {
                        run++;
                        if (run == 5) penalty += 3;
                        else if (run > 5) penalty += 1;
                    }
                    else
                    {
                        run = 1;
                    }
                }
            }

            for (int y = 0; y < n - 1; y++)
            {
                for (int x = 0; x < n - 1; x++)
                {
                    bool c = grid[y * n + x];
                    if (c == grid[y * n + x + 1] && c == grid[(y + 1) * n + x] && c == grid[(y + 1) * n + x + 1])
                    {
                        penalty += 3;
                    }
                }
            }

            return penalty;
        }
    }
}
