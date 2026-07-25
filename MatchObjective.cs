using System;
using System.Reflection;
using Unity.Netcode;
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

        /// <summary>
        /// True during the ~2-minute "Siege Wave" Patch 1.1 introduced right
        /// after the final boss dies (enemies attack the Beacon/buildings/
        /// towers) - DayNightController.IsEndlessNight does NOT go true until
        /// this siege ends, so mods that only gated on IsEndlessNight went
        /// dark for this whole window post-1.1. Facade over
        /// DayNightController.IsFinalBossSiege.
        /// </summary>
        public static bool IsFinalBossSiege
        {
            get
            {
                try
                {
                    return DayNightController.I != null && DayNightController.I.IsFinalBossSiege;
                }
                catch
                {
                    return false;
                }
            }
        }

        /// <summary>
        /// True from the moment the final boss dies onward - covers both the
        /// new Patch 1.1 Siege Wave and the endless post-siege "final wave"
        /// that follows it. Prefer this over IsEndlessNight alone for any
        /// mod logic that should span the whole post-boss experience.
        /// </summary>
        public static bool IsPostBossPhase => IsFinalBossSiege || IsEndlessNight;

        private static readonly FieldInfo _fFinalBossSiegeEndTime =
            typeof(DayNightController).GetField("_finalBossSiegeEndTimeNet", BindingFlags.NonPublic | BindingFlags.Instance);

        /// <summary>
        /// Seconds remaining in the ~2-minute Siege Wave (see IsFinalBossSiege),
        /// counting down to when the endless final wave itself starts. 0 when
        /// the siege isn't active. DayNightController tracks the siege's end
        /// time (_finalBossSiegeEndTimeNet, a server NetworkVariable&lt;float&gt;
        /// compared against SessionTimerService.I.ElapsedTime) but doesn't
        /// expose the remaining time publicly, so this reads that field via
        /// reflection.
        /// </summary>
        public static float FinalBossSiegeSecondsRemaining
        {
            get
            {
                try
                {
                    DayNightController controller = DayNightController.I;
                    if (controller == null || !controller.IsFinalBossSiege)
                    {
                        return 0f;
                    }
                    var endTimeVar = (NetworkVariable<float>)_fFinalBossSiegeEndTime.GetValue(controller);
                    float elapsed = SineusArena.SessionTimerService.I.ElapsedTime;
                    return Mathf.Max(0f, endTimeVar.Value - elapsed);
                }
                catch
                {
                    return 0f;
                }
            }
        }

        /// <summary>True once the endless post-siege final wave has started (mirrors DayNightController.IsEndlessNight).</summary>
        public static bool IsEndlessNight
        {
            get
            {
                try
                {
                    return DayNightController.I != null && DayNightController.I.IsEndlessNight;
                }
                catch
                {
                    return false;
                }
            }
        }

        /// <summary>
        /// 0-based index of the current stage within the match (mirrors
        /// GameStageManager.CurrentStage - a single match can move through
        /// several stages, e.g. "2/3" in the game's own HUD, all while
        /// IsInMatch stays true throughout). -1 if not currently resolvable
        /// (no match running). Poll this rather than relying on IsInMatch
        /// alone for any per-stage state that should reset on stage change.
        /// </summary>
        public static int CurrentStage
        {
            get
            {
                try
                {
                    return GameStageManager.I != null ? GameStageManager.I.CurrentStage : -1;
                }
                catch
                {
                    return -1;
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
