using MarbleCraft.Core;
using UnityEngine;

namespace MarbleCraft.UI
{
    /// <summary>Converts pure-C# QrCodeEncoder bit matrices into crisp point-sampled UI Toolkit Texture2D images.</summary>
    public static class QrTextureHelper
    {
        private static readonly Color32 DarkColor = new Color32(11, 25, 41, 255);
        private static readonly Color32 LightColor = new Color32(255, 255, 255, 255);

        /// <summary>Encodes text (e.g. an MR1- Track Code) into a crisp FilterMode.Point Texture2D QR code.</summary>
        public static Texture2D CreateTexture(string text, int pixelsPerModule = 4)
        {
            if (!QrCodeEncoder.EncodeMatrix(text, out int matrixSize, out bool[] modules))
            {
                return null;
            }

            int scale = Mathf.Clamp(pixelsPerModule, 2, 12);
            int texSize = matrixSize * scale;
            var pixels = new Color32[texSize * texSize];

            for (int my = 0; my < matrixSize; my++)
            {
                // Flip Y so module row 0 lands at top of Texture2D
                int texBaseY = (matrixSize - 1 - my) * scale;
                for (int mx = 0; mx < matrixSize; mx++)
                {
                    Color32 col = modules[my * matrixSize + mx] ? DarkColor : LightColor;
                    int texBaseX = mx * scale;
                    for (int py = 0; py < scale; py++)
                    {
                        int rowOffset = (texBaseY + py) * texSize + texBaseX;
                        for (int px = 0; px < scale; px++)
                        {
                            pixels[rowOffset + px] = col;
                        }
                    }
                }
            }

            var tex = new Texture2D(texSize, texSize, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };
            tex.SetPixels32(pixels);
            tex.Apply(false, false);
            return tex;
        }
    }
}
