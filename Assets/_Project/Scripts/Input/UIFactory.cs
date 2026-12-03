using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace ARFunctionLab
{
    public static class UIFactory
    {
        /// <summary>Quest uses a translucent high-contrast theme; desktop keeps the original paper UI.</summary>
        public static bool SpatialMode;
        public static Color Ink { get { return SpatialMode ? new Color(0.91f, 0.96f, 1f) : new Color(0.08f, 0.16f, 0.25f); } }
        public static Color Accent { get { return SpatialMode ? new Color(0.18f, 0.72f, 0.95f) : new Color(0.07f, 0.40f, 0.71f); } }
        public static Color Muted { get { return SpatialMode ? new Color(0.62f, 0.72f, 0.82f) : new Color(0.35f, 0.43f, 0.52f); } }
        public static Color Paper { get { return SpatialMode ? new Color(0.025f, 0.055f, 0.09f, 0.82f) : new Color(0.941f, 0.965f, 0.988f); } }
        public static Color Card { get { return SpatialMode ? new Color(0.065f, 0.12f, 0.18f, 0.92f) : Color.white; } }
        public static Color ControlSurface { get { return SpatialMode ? new Color(0.10f, 0.18f, 0.25f, 0.96f) : Color.white; } }
        public static Color ActionKey { get { return SpatialMode ? new Color(0.12f, 0.23f, 0.32f, 0.98f) : new Color(0.86f, 0.91f, 0.95f); } }
        public static Color SelectedTab { get { return SpatialMode ? new Color(0.08f, 0.38f, 0.55f, 0.98f) : new Color(0.74f, 0.87f, 0.97f); } }
        public static Color MenuBackground { get { return SpatialMode ? new Color(0.035f, 0.09f, 0.14f, 0.98f) : new Color(0.87f, 0.92f, 0.97f); } }
        public static TMP_FontAsset Font;
        private static Sprite rounded;

        // A sliced sprite keeps corners round without stretching them on wide keys.
        private static Sprite Rounded
        {
            get
            {
                if (rounded != null) return rounded;
                const int size = 32;
                Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
                texture.hideFlags = HideFlags.HideAndDontSave;
                for (int y = 0; y < size; y++)
                    for (int x = 0; x < size; x++)
                    {
                        float dx = Mathf.Max(Mathf.Abs(x - 15.5f) - 6, 0);
                        float dy = Mathf.Max(Mathf.Abs(y - 15.5f) - 6, 0);
                        texture.SetPixel(x, y, new Color(1, 1, 1, Mathf.Clamp01(10 - Mathf.Sqrt(dx * dx + dy * dy))));
                    }
                texture.Apply();
                rounded = Sprite.Create(texture, new Rect(0, 0, size, size), Vector2.one * 0.5f, 100, 0, SpriteMeshType.FullRect, Vector4.one * 12);
                rounded.hideFlags = HideFlags.HideAndDontSave;
                return rounded;
            }
        }

        public static void Round(Image image)
        {
            image.sprite = Rounded;
            image.type = Image.Type.Sliced;
        }

        public static void SpatialBorder(Image image, float alpha = 0.24f)
        {
            if (!SpatialMode) return;
            Outline border = image.gameObject.AddComponent<Outline>();
            border.effectColor = new Color(Accent.r, Accent.g, Accent.b, alpha);
            border.effectDistance = new Vector2(1.5f, -1.5f);
            border.useGraphicAlpha = true;
        }

        public static RectTransform Rect(string name, Transform parent, float x, float y, float width, float height)
        {
            GameObject item = new GameObject(name, typeof(RectTransform));
            RectTransform rect = item.GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = new Vector2(0, 1);
            rect.anchorMax = new Vector2(0, 1);
            rect.pivot = new Vector2(0, 1);
            rect.anchoredPosition = new Vector2(x, -y);
            rect.sizeDelta = new Vector2(width, height);
            return rect;
        }

        public static Image Panel(string name, Transform parent, float x, float y, float width, float height, Color color)
        {
            Image image = Rect(name, parent, x, y, width, height).gameObject.AddComponent<Image>();
            image.color = color;
            return image;
        }

        public static TextMeshProUGUI Label(string name, Transform parent, float x, float y, float width, float height, string text, float size, Color color)
        {
            TextMeshProUGUI label = Rect(name, parent, x, y, width, height).gameObject.AddComponent<TextMeshProUGUI>();
            label.font = Font != null ? Font : TMP_Settings.defaultFontAsset;
            label.fontSize = size;
            label.text = text;
            label.color = color;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.overflowMode = TextOverflowModes.Ellipsis;
            label.alignment = TextAlignmentOptions.MidlineLeft;
            label.raycastTarget = false;
            return label;
        }

        public static Button Button(string name, Transform parent, float x, float y, float width, float height, string text, UnityAction action, bool primary = false)
        {
            Image image = Panel(name, parent, x, y, width, height, primary ? Accent : ControlSurface);
            Round(image);
            Button button = image.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            Navigation navigation = new Navigation();
            navigation.mode = Navigation.Mode.None;
            button.navigation = navigation;
            ColorBlock colors = button.colors;
            colors.highlightedColor = new Color(0.87f, 0.94f, 1);
            colors.pressedColor = new Color(0.67f, 0.82f, 0.95f);
            button.colors = colors;
            TextMeshProUGUI label = Label("Label", image.transform, 3, 0, width - 6, height, text, 23, primary ? Color.white : Ink);
            label.alignment = TextAlignmentOptions.Center;
            button.onClick.AddListener(action);
            return button;
        }

        public static Slider SliderControl(string name, Transform parent, float x, float y, float width, float height, UnityAction<float> action)
        {
            RectTransform root = Rect(name, parent, x, y, width, height);
            Image hitArea = root.gameObject.AddComponent<Image>();
            hitArea.color = new Color(1, 1, 1, 0);

            Slider slider = root.gameObject.AddComponent<Slider>();
            slider.direction = UnityEngine.UI.Slider.Direction.LeftToRight;
            Navigation navigation = new Navigation();
            navigation.mode = Navigation.Mode.None;
            slider.navigation = navigation;

            Image track = StretchImage("Track", root, new Vector2(0, 0.40f), new Vector2(1, 0.60f), ActionKey);
            Round(track);
            track.raycastTarget = false;

            RectTransform fillArea = StretchRect("Fill Area", root, new Vector2(0, 0.40f), new Vector2(1, 0.60f), 10, 10);
            Image fill = StretchImage("Fill", fillArea, Vector2.zero, Vector2.one, Accent);
            Round(fill);
            fill.raycastTarget = false;

            RectTransform handleArea = StretchRect("Handle Slide Area", root, Vector2.zero, Vector2.one, 14, 14);
            Image handle = StretchImage("Handle", handleArea, new Vector2(0, 0.5f), new Vector2(0, 0.5f), Color.white);
            handle.rectTransform.sizeDelta = new Vector2(28, 28);
            Round(handle);
            handle.raycastTarget = false;

            slider.fillRect = fill.rectTransform;
            slider.handleRect = handle.rectTransform;
            slider.targetGraphic = handle;
            slider.onValueChanged.AddListener(action);
            return slider;
        }

        private static RectTransform StretchRect(
            string name,
            Transform parent,
            Vector2 anchorMin,
            Vector2 anchorMax,
            float left,
            float right)
        {
            GameObject item = new GameObject(name, typeof(RectTransform));
            RectTransform rect = item.GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.offsetMin = new Vector2(left, 0);
            rect.offsetMax = new Vector2(-right, 0);
            return rect;
        }

        private static Image StretchImage(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax, Color color)
        {
            RectTransform rect = StretchRect(name, parent, anchorMin, anchorMax, 0, 0);
            Image image = rect.gameObject.AddComponent<Image>();
            image.color = color;
            return image;
        }

    }
}
