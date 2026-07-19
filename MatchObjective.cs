using System;
using UnityEngine;

namespace SineusModding.Api
{
    /// <summary>
    /// Facade over the game's own objective/quest-step system
    /// (LevelQuestManager / BossLairFounder), the same system that drives the
    /// always-on "Find the boss's lair" HUD banner. Mods can use this as a
    /// reliable "a match is actively running" / "objective changed" signal,
    /// since - unlike PlayerGameDataManager or StatsModule - the events here
    /// (<see cref="StepChanged"/>, <see cref="BossLairFound"/>) are STATIC and
    /// keep firing correctly across match spawn/despawn without needing to
    /// re-resolve a per-match service instance every frame.
    /// </summary>
    public static class MatchObjective
    {
        /// <summary>Raised when the current quest step changes (oldStep, newStep). Mirrors LevelQuestManager.OnQuestStepChanged.</summary>
        public static event Action<QuestStep, QuestStep> StepChanged;

        /// <summary>Raised when the local player finds the boss's lair. Mirrors BossLairFounder.OnBossLairFound.</summary>
        public static event Action BossLairFound;

        private static bool _subscribed;

        /// <summary>Subscribes to the underlying game events exactly once per plugin lifetime; safe to call every frame.</summary>
        public static void EnsureSubscribed()
        {
            if (_subscribed)
            {
                return;
            }

            LevelQuestManager.OnQuestStepChanged += OnStepChanged;
            BossLairFounder.OnBossLairFound += OnBossLairFound;
            _subscribed = true;
        }

        public static bool TryGetCurrentStep(out QuestStep step)
        {
            try
            {
                LevelQuestManager manager = LevelQuestManager.I;
                if (manager == null)
                {
                    step = default;
                    return false;
                }
                step = (QuestStep)manager.CurrentStep;
                return true;
            }
            catch
            {
                step = default;
                return false;
            }
        }

        /// <summary>
        /// True while an actual match is running and the objective system has a
        /// resolvable current step (i.e. the same condition under which the
        /// game's own "Find the boss's lair" style HUD banner is shown). False
        /// in the main menu, lobby, or between matches.
        ///
        /// NOTE: this goes false once LevelQuestManager.CurrentStep stops
        /// resolving, which happens once the quest chain reaches
        /// QuestStep.Completed - but gameplay continues well past that point
        /// (the endless "final wave" the player can keep fighting until
        /// they're overwhelmed). Prefer IsInMatch for any UI that should stay
        /// visible for the whole match, not just until the quest chain ends.
        /// </summary>
        public static bool IsMatchActive => TryGetCurrentStep(out _);


        /// <summary>
        /// True while an actual match is running, based on GameStageManager
        /// (a per-match spawned singleton) rather than the quest-step chain -
        /// stays true through the endless post-boss "final wave" phase, unlike
        /// IsMatchActive. False in the main menu, lobby, or between matches.
        /// </summary>
        public static bool IsInMatch
        {
            get
            {
                try
                {
                    return GameStageManager.I != null;
                }
                catch
                {
                    return false;
                }
            }
        }

        private static UILevelQuestPanel _cachedBannerPanel;
        private static RectTransform _cachedBannerRect;

        /// <summary>
        /// Screen-space bounding rect (Unity GUI coordinates: origin top-left,
        /// Y down) of the game's own "Find the boss's lair" style objective
        /// banner (UILevelQuestPanel), if it currently exists in the scene.
        /// Lets mods dock their own UI next to/underneath the real banner
        /// instead of guessing a fixed position.
        /// </summary>
        public static bool TryGetObjectiveBannerScreenRect(out Rect screenRect)
        {
            try
            {
                if (_cachedBannerRect == null)
                {
                    _cachedBannerPanel = UnityEngine.Object.FindAnyObjectByType<UILevelQuestPanel>(FindObjectsInactive.Include);
                    _cachedBannerRect = _cachedBannerPanel == null ? null : _cachedBannerPanel.GetComponent<RectTransform>();
                }

                if (_cachedBannerRect == null)
                {
                    screenRect = default;
                    return false;
                }

                Vector3[] corners = new Vector3[4];
                _cachedBannerRect.GetWorldCorners(corners);

                Camera cam = ResolveCanvasCamera(_cachedBannerRect);
                Vector2 min = WorldToGuiPoint(corners[0], cam);
                Vector2 max = WorldToGuiPoint(corners[2], cam);

                float x = Mathf.Min(min.x, max.x);
                float y = Mathf.Min(min.y, max.y);
                float width = Mathf.Abs(max.x - min.x);
                float height = Mathf.Abs(max.y - min.y);

                screenRect = new Rect(x, y, width, height);
                return true;
            }
            catch
            {
                _cachedBannerPanel = null;
                _cachedBannerRect = null;
                screenRect = default;
                return false;
            }
        }

        private static Camera ResolveCanvasCamera(RectTransform rect)
        {
            Canvas canvas = rect.GetComponentInParent<Canvas>();
            if (canvas == null)
            {
                return null;
            }
            return canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
        }

        private static Vector2 WorldToGuiPoint(Vector3 worldPoint, Camera cam)
        {
            Vector3 screenPoint = cam == null ? worldPoint : cam.WorldToScreenPoint(worldPoint);
            return new Vector2(screenPoint.x, Screen.height - screenPoint.y);
        }

        private static void OnStepChanged(LevelQuestManager.QuestStep oldStep, LevelQuestManager.QuestStep newStep)
        {
            StepChanged?.Invoke((QuestStep)oldStep, (QuestStep)newStep);
        }

        private static void OnBossLairFound()
        {
            BossLairFound?.Invoke();
        }
    }

    /// <summary>Mirrors LevelQuestManager.QuestStep so consumers don't need a direct reference to the game's internal enum.</summary>
    public enum QuestStep : byte
    {
        FindBossLair,
        SummonBoss,
        DefeatBoss,
        ActivateSvetoch,
        Completed
    }
}
