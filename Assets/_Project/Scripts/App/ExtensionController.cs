using MarbleCraft.Data;
using MarbleCraft.Net;
using MarbleCraft.Presentation;
using MarbleCraft.Sim;
using MarbleCraft.UI;
using UnityEngine;

namespace MarbleCraft.App
{
    /// <summary>Coordinates open-end extension shadow previews, direct shadow taps, and the HUD EXTEND button.</summary>
    public sealed class ExtensionController
    {
        private readonly ExtensionShadowPool _shadowPool;
        private readonly ExtensionCandidate[] _candidates = new ExtensionCandidate[ExtensionShadowPool.MaxShadowSlots];
        private readonly PlacedPieceRecord[] _scratch = new PlacedPieceRecord[SimConstants.MaxBoardPieces];

        private bool _hasAnchor;
        private PlacedPieceRecord _anchor;
        private int _candidateCount;
        private byte _portalChannel = 1;

        public int CandidateCount => _candidateCount;
        public bool HasAnchor => _hasAnchor;
        public PlacedPieceRecord AnchorRecord => _anchor;

        public ExtensionController(ArenaMapper mapper, Transform arenaRoot, PieceRegistrySO registry)
        {
            _shadowPool = new ExtensionShadowPool(mapper, arenaRoot);
            _shadowPool.Initialize(registry, prewarmPerPiece: 1);
        }

        public void SetPortalChannel(byte portalChannel)
            => _portalChannel = portalChannel >= 1 && portalChannel <= 4 ? portalChannel : (byte)1;

        public void SetAnchor(PlacedPieceRecord record, LocalMatchLink link, MatchHudPresenter hud, bool allowVisible)
        {
            _hasAnchor = true;
            _anchor = record;
            Refresh(link, hud, allowVisible);
        }

        public void ClearAnchor(MatchHudPresenter hud)
        {
            _hasAnchor = false;
            _anchor = default;
            _candidateCount = 0;
            _shadowPool.HideAll();
            hud?.SetExtendAvailable(false);
        }

        public void RevalidateAfterBoardChange(LocalMatchLink link, MatchHudPresenter hud, bool allowVisible)
        {
            if (link == null)
            {
                ClearAnchor(hud);
                return;
            }

            if (_hasAnchor && !IsRecordStillPresent(link.World, _anchor))
            {
                _hasAnchor = false;
                // Fallback to latest player-placed record if available
                int count = link.World.CopyActiveRecordsTo(_scratch);
                for (int i = count - 1; i >= 0; i--)
                {
                    if (_scratch[i].OwnerSlot == 1)
                    {
                        _hasAnchor = true;
                        _anchor = _scratch[i];
                        break;
                    }
                }
            }

            Refresh(link, hud, allowVisible);
        }

        public void Refresh(LocalMatchLink link, MatchHudPresenter hud, bool allowVisible, ushort? targetPaletteOverride = null)
        {
            if (!_hasAnchor || !allowVisible || link == null)
            {
                _candidateCount = 0;
                _shadowPool.HideAll();
                hud?.SetExtendAvailable(false);
                return;
            }

            ushort targetPalette = targetPaletteOverride ?? (hud != null ? hud.SelectedPaletteIndex : _anchor.PaletteIndex);
            byte candidateFlags = 0;
            if (link.Specs != null && targetPalette < link.Specs.Length && link.Specs[targetPalette].PieceId == "portal_pair")
            {
                candidateFlags = _portalChannel;
            }

            _candidateCount = TrackExtensionAssist.CollectExtensionsForPiece(
                link.World,
                link.Validator,
                link.Specs,
                _anchor,
                targetPalette,
                candidateFlags,
                1,
                _candidates);

            if (_candidateCount > 0)
            {
                _shadowPool.SetCandidates(_candidates, _candidateCount);
                hud?.SetExtendAvailable(true);
            }
            else
            {
                _shadowPool.HideAll();
                hud?.SetExtendAvailable(false);
            }
        }

        public bool TryExtendPrimary(LocalMatchLink link, MatchHudPresenter hud, bool allowVisible)
        {
            if (_candidateCount <= 0 || link == null)
            {
                return false;
            }

            return PlaceCandidate(_candidates[0], link, hud, allowVisible);
        }

        public bool TryRaycastShadow(Ray ray, out ExtensionCandidate candidate, out int index, out float hitDistance)
        {
            candidate = default;
            if (_shadowPool.TryRaycastShadow(ray, out index, out hitDistance) &&
                _shadowPool.TryGetCandidate(index, out candidate))
            {
                return true;
            }

            index = -1;
            hitDistance = float.PositiveInfinity;
            return false;
        }

        public void SetHighlightedShadow(int index) => _shadowPool.SetHighlighted(index);

        public bool PlaceCandidate(in ExtensionCandidate cand, LocalMatchLink link, MatchHudPresenter hud, bool allowVisible)
        {
            if (link == null)
            {
                return false;
            }

            int beforeCount = link.World.TotalPieceCount;
            link.SendPlacePiece(new PlacePieceCommand(
                cand.PaletteIndex,
                (byte)cand.Origin.X,
                (byte)cand.Origin.Y,
                (byte)cand.Origin.Z,
                cand.RotStepsY,
                1,
                cand.Flags));

            if (link.World.TotalPieceCount > beforeCount)
            {
                SetAnchor(new PlacedPieceRecord(
                    cand.PaletteIndex,
                    (byte)cand.Origin.X,
                    (byte)cand.Origin.Y,
                    (byte)cand.Origin.Z,
                    cand.RotStepsY,
                    1,
                    cand.Flags), link, hud, allowVisible);
                return true;
            }

            return false;
        }

        private static bool IsRecordStillPresent(GridWorld world, PlacedPieceRecord record)
        {
            if (world == null || !record.Origin.IsInBounds())
            {
                return false;
            }

            CellOccupant occ = world.GetCell(record.X, record.Y, record.Z);
            if (!occ.IsOccupied || !world.IsRecordSlotActive(occ.RecordIndex))
            {
                return false;
            }

            return world.GetRecordAtSlot(occ.RecordIndex).Equals(record);
        }
    }
}
