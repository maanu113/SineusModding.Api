using UnityEngine;

namespace SineusModding.Api
{
    /// <summary>
    /// Small reusable IMGUI "update available" banner. Each mod owns one
    /// instance, calls Show() once UpdateChecker reports UpdateAvailable,
    /// and Draw() every OnGUI - stays hidden until shown, dismissible, and
    /// styled to match the rest of this project's mods (dark panel, gold
    /// border/header, same font resolution as LiveStatsOverlay/EndlessBounty).
    /// </summary>
    public sealed class UpdateNotice
    {
        private const int WindowId = 0x0D8A7E;

        private readonly string _modName;
        private bool _visible;
        private string _latestVersion;
        private string _releaseUrl;

        private Rect _rect;
        private GUIStyle _windowStyle;
        private GUIStyle _textStyle;
        private GUIStyle _buttonStyle;
        private bool _stylesReady;
        private Texture2D _panelTexture;
        private Font _uiFont;

        public UpdateNotice(string modName)
        {
            _modName = modName;
        }

        public void Show(string latestVersion, string releaseUrl)
        {
            _latestVersion = latestVersion;
            _releaseUrl = releaseUrl;
            _visible = true;
            _rect = new Rect(20f, 20f, 340f, 10f);
        }

        public void Draw()
        {
            if (!_visible)
            {
                return;
            }

            EnsureStyles();
            _rect = ClampToScreen(_rect);
            _rect = GUILayout.Window(WindowId, _rect, DrawWindow, string.Empty, _windowStyle, GUILayout.Width(_rect.width));
        }

        private void DrawWindow(int windowId)
        {
            GUILayout.Label($"<color=#E6C478><b>{_modName}</b></color> <color=#7CE07C>update available</color>", _textStyle);
            GUILayout.Label($"<color=#9FB4BA>New version:</color> <color=#FFFFFF>{_latestVersion}</color>", _textStyle);
            GUILayout.Label($"<color=#9FB4BA>Get it at:</color>\n<color=#6FD3E0>{_releaseUrl}</color>", _textStyle);

            GUILayout.Space(6f);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Copy link", _buttonStyle))
            {
                GUIUtility.systemCopyBuffer = _releaseUrl;
            }
            if (GUILayout.Button("Dismiss", _buttonStyle))
            {
                _visible = false;
            }
            GUILayout.EndHorizontal();

            GUI.DragWindow(new Rect(0f, 0f, 10000f, 24f));
        }

        private static Rect ClampToScreen(Rect rect)
        {
            float x = Mathf.Clamp(rect.x, 0f, Mathf.Max(0f, Screen.width - rect.width));
            float y = Mathf.Clamp(rect.y, 0f, Mathf.Max(0f, Screen.height - rect.height));
            return new Rect(x, y, rect.width, rect.height);
        }

        private void EnsureStyles()
        {
            if (_stylesReady && _panelTexture != null && _uiFont != null)
            {
                return;
            }

            _uiFont = Font.CreateDynamicFontFromOSFont(new[] { "Segoe UI", "Segoe UI Semibold", "Arial" }, 13);
            if (_uiFont != null)
            {
                _uiFont.hideFlags = HideFlags.HideAndDontSave;
            }

            Color panelBg = new Color32(10, 26, 34, 235);
            Color panelBorder = new Color32(198, 158, 74, 255);
            Color bodyText = new Color32(224, 230, 232, 255);

            _panelTexture = MakeBorderedTexture(panelBg, panelBorder);

            _windowStyle = new GUIStyle(GUI.skin.window)
            {
                font = _uiFont,
                border = new RectOffset(2, 2, 2, 2),
                overflow = new RectOffset(0, 0, 0, 0),
                margin = new RectOffset(0, 0, 0, 0),
                normal = { background = _panelTexture },
                onNormal = { background = _panelTexture },
                hover = { background = _panelTexture },
                onHover = { background = _panelTexture },
                active = { background = _panelTexture },
                onActive = { background = _panelTexture },
                focused = { background = _panelTexture },
                onFocused = { background = _panelTexture },
                padding = new RectOffset(10, 10, 10, 10)
            };

            _textStyle = new GUIStyle(GUI.skin.label)
            {
                font = _uiFont,
                fontSize = 13,
                richText = true,
                wordWrap = true,
                normal = { textColor = bodyText }
            };

            _buttonStyle = new GUIStyle(GUI.skin.button)
            {
                font = _uiFont,
                fontSize = 12
            };

            _stylesReady = true;
        }

        private static Texture2D MakeBorderedTexture(Color fill, Color border)
        {
            const int size = 12;
            const int borderWidth = 2;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                hideFlags = HideFlags.HideAndDontSave
            };
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    bool isBorder = x < borderWidth || y < borderWidth || x >= size - borderWidth || y >= size - borderWidth;
                    tex.SetPixel(x, y, isBorder ? border : fill);
                }
            }
            tex.Apply();
            return tex;
        }
    }
}
