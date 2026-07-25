using System.Reflection;
using UnityEngine;

namespace SineusModding.Api
{
    /// <summary>
    /// Read-only access to the game's "Make a choice" buff-selection screen
    /// (UIRandBuffSelectionPanel): whether it is currently open, and how many
    /// rerolls/skips/bans the local player has left. The panel keeps these in
    /// private fields (initialized lazily from LocalBonusRepository the first
    /// time each action is used), so they're read via reflection, mirroring
    /// the panel's own init logic for the not-yet-initialized (-1) case.
    /// </summary>
    public static class ChoicePanel
    {
        private static UIRandBuffSelectionPanel _cachedPanel;
        private static FieldInfo _fRerolls;
        private static FieldInfo _fSkips;
        private static FieldInfo _fBans;
        private static FieldInfo _fActiveRequest;
        private static FieldInfo _fButtonsLayout;
        private static FieldInfo _fRerollButton;
        private static FieldInfo _fSkipButton;
        private static FieldInfo _fBanButton;
        private static bool _reflectionInitialized;

        /// <summary>True while the buff-selection screen is open; outputs the remaining reroll/skip/ban counts.</summary>
        public static bool TryGetCounts(out int rerolls, out int skips, out int bans)
        {
            rerolls = 0;
            skips = 0;
            bans = 0;
            try
            {
                EnsureReflection();
                if (_fActiveRequest == null || _fButtonsLayout == null)
                {
                    return false;
                }

                if (_cachedPanel == null)
                {
                    _cachedPanel = Object.FindAnyObjectByType<UIRandBuffSelectionPanel>(FindObjectsInactive.Include);
                    if (_cachedPanel == null)
                    {
                        return false;
                    }
                }

                object activeRequest = _fActiveRequest.GetValue(_cachedPanel);
                GameObject layout = _fButtonsLayout.GetValue(_cachedPanel) as GameObject;
                if (activeRequest == null || layout == null || !layout.activeInHierarchy)
                {
                    return false;
                }

                rerolls = ResolveCount(_fRerolls, "Bonus_Reroll");
                skips = ResolveCount(_fSkips, "Bonus_Skip");
                bans = ResolveCount(_fBans, "Bonus_Ban");
                return true;
            }
            catch
            {
                _cachedPanel = null;
                return false;
            }
        }

        private static int ResolveCount(FieldInfo field, string bonusId)
        {
            int raw = field == null ? -1 : (int)field.GetValue(_cachedPanel);
            if (raw >= 0)
            {
                return raw;
            }

            // Panel hasn't lazily initialized this count yet - mirror its init source.
            try
            {
                if (ConfigManager.I != null && ConfigManager.I.IsInDemoMode)
                {
                    return 3;
                }
            }
            catch
            {
                // ConfigManager not available yet - fall through to the repository.
            }

            try
            {
                LocalBonusRepository repository = LocalBonusRepository.I;
                return repository == null ? 0 : repository.GetLevel(bonusId);
            }
            catch
            {
                return 0;
            }
        }

        private static void EnsureReflection()
        {
            if (_reflectionInitialized)
            {
                return;
            }
            _reflectionInitialized = true;

            const BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic;
            System.Type type = typeof(UIRandBuffSelectionPanel);
            _fRerolls = type.GetField("_rerollsRemaining", Flags);
            _fSkips = type.GetField("_skipsRemaining", Flags);
            _fBans = type.GetField("_bansRemaining", Flags);
            _fActiveRequest = type.GetField("activeRequest", Flags);
            _fButtonsLayout = type.GetField("buttonsLayout", Flags);
            _fRerollButton = type.GetField("rerollButton", Flags);
            _fSkipButton = type.GetField("skipButton", Flags);
            _fBanButton = type.GetField("banPerSessionButton", Flags);
        }

        /// <summary>
        /// Screen-space bounding rect (GUI coordinates, origin top-left) of the
        /// visible Reroll/Skip/Ban action-button stack on the selection screen,
        /// so mods can anchor their own UI to it. Falls back to the cards
        /// container if no action button is currently shown. False when neither
        /// is available.
        /// </summary>
        public static bool TryGetActionStackScreenRect(out Rect screenRect)
        {
            screenRect = default;
            try
            {
                EnsureReflection();
                if (_cachedPanel == null)
                {
                    return false;
                }

                bool any = false;
                Rect union = default;
                AccumulateButtonRect(_fRerollButton, ref union, ref any);
                AccumulateButtonRect(_fSkipButton, ref union, ref any);
                AccumulateButtonRect(_fBanButton, ref union, ref any);

                if (!any && _fButtonsLayout != null &&
                    _fButtonsLayout.GetValue(_cachedPanel) is GameObject layout &&
                    layout.activeInHierarchy &&
                    layout.transform is RectTransform layoutRect)
                {
                    union = GuiRectOf(layoutRect);
                    any = true;
                }

                screenRect = union;
                return any;
            }
            catch
            {
                return false;
            }
        }

        private static void AccumulateButtonRect(FieldInfo buttonField, ref Rect union, ref bool any)
        {
            if (!TryGetButtonRect(buttonField, out Rect rect))
            {
                return;
            }

            union = any ? Rect.MinMaxRect(
                Mathf.Min(union.xMin, rect.xMin), Mathf.Min(union.yMin, rect.yMin),
                Mathf.Max(union.xMax, rect.xMax), Mathf.Max(union.yMax, rect.yMax)) : rect;
            any = true;
        }

        private static bool TryGetButtonRect(FieldInfo buttonField, out Rect screenRect)
        {
            screenRect = default;

            // Buttons are UnityEngine.UI.Button, but reading them as Component
            // avoids taking an assembly reference on the UI module.
            if (buttonField == null || !(buttonField.GetValue(_cachedPanel) is Component button) ||
                button == null || !button.gameObject.activeInHierarchy ||
                !(button.transform is RectTransform rectTransform))
            {
                return false;
            }

            screenRect = GuiRectOf(rectTransform);
            return true;
        }

        /// <summary>Screen-space rect of just the Reroll button, for anchoring a badge/counter directly onto it.</summary>
        public static bool TryGetRerollButtonScreenRect(out Rect screenRect)
        {
            EnsureReflectionSafe();
            return TryGetButtonRect(_fRerollButton, out screenRect);
        }

        /// <summary>Screen-space rect of just the Skip button, for anchoring a badge/counter directly onto it.</summary>
        public static bool TryGetSkipButtonScreenRect(out Rect screenRect)
        {
            EnsureReflectionSafe();
            return TryGetButtonRect(_fSkipButton, out screenRect);
        }

        /// <summary>Screen-space rect of just the Ban button, for anchoring a badge/counter directly onto it.</summary>
        public static bool TryGetBanButtonScreenRect(out Rect screenRect)
        {
            EnsureReflectionSafe();
            return TryGetButtonRect(_fBanButton, out screenRect);
        }

        private static void EnsureReflectionSafe()
        {
            try
            {
                EnsureReflection();
                if (_cachedPanel == null)
                {
                    _cachedPanel = Object.FindAnyObjectByType<UIRandBuffSelectionPanel>(FindObjectsInactive.Include);
                }
            }
            catch
            {
                // Panel not available yet - callers treat a false return as "not shown".
            }
        }

        private static Rect GuiRectOf(RectTransform rectTransform)
        {
            Vector3[] corners = new Vector3[4];
            rectTransform.GetWorldCorners(corners);

            Canvas canvas = rectTransform.GetComponentInParent<Canvas>();
            Camera cam = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;

            Vector2 a = WorldToGuiPoint(corners[0], cam);
            Vector2 b = WorldToGuiPoint(corners[2], cam);
            return Rect.MinMaxRect(
                Mathf.Min(a.x, b.x), Mathf.Min(a.y, b.y),
                Mathf.Max(a.x, b.x), Mathf.Max(a.y, b.y));
        }

        private static Vector2 WorldToGuiPoint(Vector3 worldPoint, Camera cam)
        {
            Vector3 screenPoint = cam == null ? worldPoint : cam.WorldToScreenPoint(worldPoint);
            return new Vector2(screenPoint.x, Screen.height - screenPoint.y);
        }
    }
}
