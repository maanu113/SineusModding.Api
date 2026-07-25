using System;
using System.Reflection;
using UnityEngine;

namespace SineusModding.Api
{
    /// <summary>
    /// Read-only access to the separately-installed DpsMeter mod's window, found via
    /// reflection (no compile-time reference) so this stays optional: everything here
    /// degrades to "not present" if DpsMeter isn't installed.
    /// </summary>
    public static class DpsMeterHook
    {
        private const string ControllerTypeName = "DpsMeter.DpsMeterController";
        private const float SearchRetryInterval = 2f;

        private static Component _controller;
        private static FieldInfo _fWindowRect;
        private static FieldInfo _fVisible;
        private static float _nextSearchTime;

        public static bool IsPresent
        {
            get
            {
                EnsureController();
                return _controller != null;
            }
        }

        public static bool IsVisible
        {
            get
            {
                EnsureController();
                if (_controller == null)
                {
                    return false;
                }
                try
                {
                    return _fVisible == null || (bool)_fVisible.GetValue(_controller);
                }
                catch
                {
                    return false;
                }
            }
        }

        public static bool TryGetWindowScreenRect(out Rect screenRect)
        {
            screenRect = default;
            EnsureController();
            if (_controller == null || !IsVisible)
            {
                return false;
            }

            try
            {
                if (_fWindowRect != null && _fWindowRect.GetValue(_controller) is RectTransform rectTransform)
                {
                    screenRect = GuiRectOf(rectTransform);
                    return true;
                }
                return false;
            }
            catch
            {
                _controller = null;
                return false;
            }
        }

        private static void EnsureController()
        {
            if (_controller != null || Time.unscaledTime < _nextSearchTime)
            {
                return;
            }
            _nextSearchTime = Time.unscaledTime + SearchRetryInterval;

            try
            {
                foreach (Assembly assembly in AppDomain.CurrentDomain.GetAssemblies())
                {
                    System.Type type = assembly.GetType(ControllerTypeName, throwOnError: false);
                    if (type == null)
                    {
                        continue;
                    }

                    if (UnityEngine.Object.FindAnyObjectByType(type, FindObjectsInactive.Include) is Component component)
                    {
                        _fWindowRect = type.GetField("_windowRect", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                        _fVisible = type.GetField("_visible", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                        _controller = component;
                        break;
                    }
                }
            }
            catch
            {
                _controller = null;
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
