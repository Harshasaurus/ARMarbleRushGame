using System;
using MarbleCraft.Core;
using UnityEngine.UIElements;

namespace MarbleCraft.UI
{
    /// <summary>5-step interactive tutorial guiding new players from piece selection to their first race.</summary>
    public sealed class TutorialController : IDisposable
    {
        public enum TutorialStep
        {
            SelectPiece = 0,
            PlacePiece = 1,
            RotateOrLayer = 2,
            PeekTrack = 3,
            StartRace = 4,
            Completed = 5
        }

        private static bool _forceReplayNextMatch;

        private readonly ISettingsService _settings;
        private readonly VisualElement _banner;
        private readonly Label _stepLabel;
        private readonly Label _textLabel;
        private readonly Button _skipButton;

        public TutorialStep CurrentStep { get; private set; } = TutorialStep.Completed;
        public bool IsActive => CurrentStep != TutorialStep.Completed;
        public bool HasCompleted => CurrentStep == TutorialStep.Completed;

        public event Action<TutorialStep> StepChanged;
        public event Action Finished;

        /// <summary>Requests forcing the 5-step tutorial on the next Match_Flat / Match_AR session load.</summary>
        public static void RequestReplayOnNextMatch() => _forceReplayNextMatch = true;

        /// <summary>Consumes the one-shot replay request flag.</summary>
        public static bool ConsumeReplayRequest()
        {
            bool requested = _forceReplayNextMatch;
            _forceReplayNextMatch = false;
            return requested;
        }

        public TutorialController(VisualElement root, ISettingsService settings, bool forceStart = false)
        {
            _settings = settings;
            if (root != null)
            {
                _banner = root.Q<VisualElement>("tutorial-banner");
                _stepLabel = root.Q<Label>("lbl-tutorial-step");
                _textLabel = root.Q<Label>("lbl-tutorial-text");
                _skipButton = root.Q<Button>("btn-tutorial-skip");
                if (_skipButton != null)
                {
                    _skipButton.clicked += Skip;
                }
            }

            bool shouldRun = forceStart || (_settings != null && !_settings.TutorialCompleted);
            CurrentStep = shouldRun ? TutorialStep.SelectPiece : TutorialStep.Completed;
            RefreshView();
        }

        public void Restart()
        {
            CurrentStep = TutorialStep.SelectPiece;
            RefreshView();
            StepChanged?.Invoke(CurrentStep);
        }

        public void Skip()
        {
            if (!IsActive) return;
            CompleteInternal();
        }

        public void NotifyPieceSelected()
        {
            if (CurrentStep == TutorialStep.SelectPiece)
            {
                AdvanceTo(TutorialStep.PlacePiece);
            }
        }

        public void NotifyPiecePlaced()
        {
            if (CurrentStep == TutorialStep.SelectPiece || CurrentStep == TutorialStep.PlacePiece)
            {
                AdvanceTo(TutorialStep.RotateOrLayer);
            }
        }

        public void NotifyRotatedOrLayered()
        {
            if (CurrentStep == TutorialStep.RotateOrLayer)
            {
                AdvanceTo(TutorialStep.PeekTrack);
            }
        }

        public void NotifyPeeked()
        {
            if (CurrentStep == TutorialStep.PeekTrack)
            {
                AdvanceTo(TutorialStep.StartRace);
            }
        }

        public void NotifyRaceStarted()
        {
            if (IsActive)
            {
                CompleteInternal();
            }
        }

        public static string GetStepTitle(TutorialStep step) => step switch
        {
            TutorialStep.SelectPiece => "TUTORIAL 1/5",
            TutorialStep.PlacePiece => "TUTORIAL 2/5",
            TutorialStep.RotateOrLayer => "TUTORIAL 3/5",
            TutorialStep.PeekTrack => "TUTORIAL 4/5",
            TutorialStep.StartRace => "TUTORIAL 5/5",
            _ => "DONE"
        };

        public static string GetStepInstruction(TutorialStep step) => step switch
        {
            TutorialStep.SelectPiece => "Tap a piece card in the bottom palette.",
            TutorialStep.PlacePiece => "Tap the grid, a placed piece, or a shadow preview to place it.",
            TutorialStep.RotateOrLayer => "Tap ROT 90°, LAYER +, or EXTEND + to shape your track.",
            TutorialStep.PeekTrack => "Tap PEEK 2S to preview the marble trajectory.",
            TutorialStep.StartRace => "Tap RACE! to drop your marble and start the run!",
            _ => string.Empty
        };

        private void AdvanceTo(TutorialStep next)
        {
            CurrentStep = next;
            RefreshView();
            StepChanged?.Invoke(CurrentStep);
        }

        private void CompleteInternal()
        {
            CurrentStep = TutorialStep.Completed;
            if (_settings != null)
            {
                _settings.TutorialCompleted = true;
                _settings.Save();
            }

            RefreshView();
            StepChanged?.Invoke(CurrentStep);
            Finished?.Invoke();
        }

        private void RefreshView()
        {
            if (_banner == null) return;
            _banner.style.display = IsActive ? DisplayStyle.Flex : DisplayStyle.None;
            if (!IsActive) return;
            if (_stepLabel != null) _stepLabel.text = GetStepTitle(CurrentStep);
            if (_textLabel != null) _textLabel.text = GetStepInstruction(CurrentStep);
        }

        public void Dispose()
        {
            if (_skipButton != null)
            {
                _skipButton.clicked -= Skip;
            }
        }
    }
}
