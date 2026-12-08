using System;
using UnityEngine;

namespace MarbleCraft.Data
{
    /// <summary>Canonical catalog indexing all shippable PieceDefinitionSO entries by PaletteIndex.</summary>
    [CreateAssetMenu(menuName = "MarbleCraft/Piece Registry")]
    public sealed class PieceRegistrySO : ScriptableObject
    {
        /// <summary>Ordered piece catalog where array index equals binary PaletteIndex.</summary>
        public PieceDefinitionSO[] Pieces = Array.Empty<PieceDefinitionSO>();

        /// <summary>Looks up a PieceDefinitionSO and its palette index by immutable PieceId.</summary>
        public bool TryGetById(string pieceId, out ushort paletteIndex, out PieceDefinitionSO definition)
        {
            if (Pieces != null && !string.IsNullOrEmpty(pieceId))
            {
                for (int i = 0; i < Pieces.Length; i++)
                {
                    PieceDefinitionSO candidate = Pieces[i];
                    if (candidate != null && string.Equals(candidate.PieceId, pieceId, StringComparison.Ordinal))
                    {
                        paletteIndex = (ushort)i;
                        definition = candidate;
                        return true;
                    }
                }
            }

            paletteIndex = 0;
            definition = null;
            return false;
        }
    }
}
