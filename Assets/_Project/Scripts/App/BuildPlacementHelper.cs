using MarbleCraft.Net;
using MarbleCraft.Presentation;
using MarbleCraft.Sim;
using MarbleCraft.UI;
using UnityEngine;

namespace MarbleCraft.App
{
    /// <summary>Shared zero-alloc build target resolution supporting piece stacking and erase hits.</summary>
    public static class BuildPlacementHelper
    {
        public static void ExecuteBuildAtRay(
            Ray ray,
            bool commitTap,
            ArenaMapper mapper,
            PieceViewPool piecePool,
            GhostPreview ghost,
            IMatchSession matchLink,
            MatchHudPresenter hud,
            int activeLayerY,
            byte activeRotStepsY,
            byte portalChannel,
            bool autoSnapEnabled,
            bool eraseMode,
            ExtensionController extensionController = null)
        {
            if (!eraseMode && extensionController != null && extensionController.CandidateCount > 0)
            {
                if (extensionController.TryRaycastShadow(ray, out ExtensionCandidate shadowCand, out int shadowIdx, out float shadowDist))
                {
                    float solidPieceDist = float.PositiveInfinity;
                    bool hasSolidPiece = piecePool != null && piecePool.TryRaycastPlacedPieces(
                        ray, matchLink.World, matchLink.Specs, out _, out _, out _, out solidPieceDist);

                    if (!hasSolidPiece || shadowDist <= solidPieceDist + 0.01f)
                    {
                        extensionController.SetHighlightedShadow(shadowIdx);
                        ghost.SetPose(default, 0, visible: false, GhostState.CyanValidStandalone);
                        if (commitTap)
                        {
                            extensionController.PlaceCandidate(shadowCand, matchLink, hud, allowVisible: true);
                        }

                        return;
                    }
                }

                extensionController.SetHighlightedShadow(-1);
            }

            if (!TryResolveBuildTarget(
                ray,
                mapper,
                piecePool,
                matchLink.World,
                matchLink.Specs,
                activeLayerY,
                eraseMode,
                out GridCoord cell,
                out _,
                out bool stackOutOfBounds))
            {
                ghost.SetPose(default, 0, visible: false, GhostState.CyanValidStandalone);
                return;
            }

            byte ownerSlot = matchLink.LocalOwnerSlot;
            if (eraseMode)
            {
                bool occupied = matchLink.World.IsOccupied(cell);
                ghost.SetPose(cell, activeRotStepsY, visible: true, occupied ? GhostState.MintValidConnected : GhostState.RedInvalid);
                if (commitTap)
                {
                    matchLink.SendRemovePiece((byte)cell.X, (byte)cell.Y, (byte)cell.Z, ownerSlot);
                }

                return;
            }

            ushort selected = hud.SelectedPaletteIndex;
            PieceSpec selectedSpec = matchLink.Specs != null && selected < matchLink.Specs.Length
                ? matchLink.Specs[selected]
                : default;

            if (stackOutOfBounds)
            {
                ghost.SetPose(selectedSpec, cell, activeRotStepsY, visible: true, GhostState.RedInvalid);
                if (commitTap)
                {
                    hud.ShowToastMessage("MAX BUILD HEIGHT REACHED (Y7)");
                }

                return;
            }

            SocketSnapResult snap = SocketSnapAssist.Evaluate(
                matchLink.World,
                matchLink.Validator,
                matchLink.Specs,
                selected,
                cell,
                activeRotStepsY,
                ownerSlot,
                autoSnapEnabled);

            GhostState ghostState = !snap.IsValid
                ? GhostState.RedInvalid
                : (snap.LowSpeedWarning
                    ? GhostState.AmberLowSpeedWarning
                    : (snap.SnappedToSocket ? GhostState.MintValidConnected : GhostState.CyanValidStandalone));

            ghost.SetPose(selectedSpec, snap.Origin, snap.RotStepsY, visible: true, ghostState);

            if (commitTap)
            {
                bool isPortal = selectedSpec.IsValid && selectedSpec.PieceId == "portal_pair";
                byte flags = isPortal ? portalChannel : (byte)0;
                int beforeCount = matchLink.World.TotalPieceCount;
                matchLink.SendPlacePiece(new PlacePieceCommand(
                    selected,
                    (byte)snap.Origin.X,
                    (byte)snap.Origin.Y,
                    (byte)snap.Origin.Z,
                    snap.RotStepsY,
                    ownerSlot,
                    flags));
                var placedRecord = new PlacedPieceRecord(
                    selected,
                    (byte)snap.Origin.X,
                    (byte)snap.Origin.Y,
                    (byte)snap.Origin.Z,
                    snap.RotStepsY,
                    ownerSlot,
                    flags);
                if (matchLink.World.TotalPieceCount > beforeCount)
                {
                    extensionController?.SetAnchor(placedRecord, matchLink, hud, allowVisible: true);
                }
                else
                {
                    extensionController?.SetPendingAnchor(placedRecord);
                }

                if (snap.IsValid && snap.LowSpeedWarning)
                {
                    hud.ShowToastMessage("LOW-SPEED LOOP WARNING: ADD BOOSTER!", 2.5f);
                }
            }
        }

        public static bool TryResolveBuildTarget(
            Ray ray,
            ArenaMapper mapper,
            PieceViewPool piecePool,
            GridWorld world,
            PieceSpec[] specs,
            int activeLayerY,
            bool eraseMode,
            out GridCoord targetCell,
            out bool hitPlacedPiece,
            out bool stackOutOfBounds)
        {
            stackOutOfBounds = false;
            bool hasPlane = mapper.TryRaycastLayerPlane(ray, activeLayerY, out GridCoord planeCell, out float planeDist);
            GridCoord hitPieceCell = default;
            int stackTopY = 0;
            float pieceDist = float.PositiveInfinity;
            bool hasPiece = piecePool != null && piecePool.TryRaycastPlacedPieces(
                ray,
                world,
                specs,
                out _,
                out hitPieceCell,
                out stackTopY,
                out pieceDist);

            bool pieceWins = hasPiece && (!hasPlane || pieceDist <= planeDist + 0.01f || (eraseMode && !world.IsOccupied(planeCell)));
            if (pieceWins)
            {
                hitPlacedPiece = true;
                if (eraseMode)
                {
                    targetCell = hitPieceCell;
                    return true;
                }

                if (stackTopY >= SimConstants.GridY)
                {
                    targetCell = new GridCoord(hitPieceCell.X, SimConstants.GridY - 1, hitPieceCell.Z);
                    stackOutOfBounds = true;
                    return true;
                }

                targetCell = new GridCoord(hitPieceCell.X, stackTopY, hitPieceCell.Z);
                return true;
            }

            hitPlacedPiece = false;
            if (hasPlane)
            {
                targetCell = planeCell;
                return true;
            }

            targetCell = default;
            return false;
        }

        public static LineRenderer CreateLayerSliceOutline(Transform arenaRoot)
        {
            if (arenaRoot == null)
            {
                return null;
            }

            var go = new GameObject("ActiveLayerSliceOutline");
            go.transform.SetParent(arenaRoot, false);
            var lr = go.AddComponent<LineRenderer>();
            lr.useWorldSpace = false;
            lr.loop = false;
            lr.positionCount = 5;
            lr.startWidth = 0.004f;
            lr.endWidth = 0.004f;

            Shader shader = Shader.Find("Sprites/Default")
                ?? Shader.Find("Universal Render Pipeline/Unlit")
                ?? Shader.Find("Universal Render Pipeline/Lit");
            if (shader != null)
            {
                lr.material = new Material(shader);
            }

            var color = new Color(0.18f, 0.88f, 0.96f, 0.55f);
            lr.startColor = color;
            lr.endColor = color;
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lr.receiveShadows = false;
            lr.enabled = false;
            return lr;
        }

        public static void UpdateLayerSliceOutline(LineRenderer lr, int activeLayerY, bool visible)
        {
            if (lr == null)
            {
                return;
            }

            bool show = visible && activeLayerY > 0;
            lr.enabled = show;
            if (!show)
            {
                return;
            }

            float hx = SimConstants.GridX * 0.5f;
            float hz = SimConstants.GridZ * 0.5f;
            float y = activeLayerY;
            lr.SetPosition(0, new Vector3(-hx, y, -hz));
            lr.SetPosition(1, new Vector3( hx, y, -hz));
            lr.SetPosition(2, new Vector3( hx, y,  hz));
            lr.SetPosition(3, new Vector3(-hx, y,  hz));
            lr.SetPosition(4, new Vector3(-hx, y, -hz));
        }
    }
}
