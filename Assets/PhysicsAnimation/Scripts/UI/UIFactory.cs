using System;
using UnityEngine;
using UnityEngine.UI;

namespace PhysicsAnimation
{
    /// <summary>运行时 UGUI 构件工厂：免手工拖拽场景，所有面板由代码生成。</summary>
    public static class UIFactory
    {
        public static readonly Color TextColor = new Color(0.12f, 0.14f, 0.18f);
        public static readonly Color HeaderColor = new Color(0.12f, 0.34f, 0.60f);
        public static readonly Color AccentColor = new Color(0.15f, 0.52f, 0.95f);
        public static readonly Color PanelColor = new Color(1f, 1f, 1f, 0.96f);
        public static readonly Color SoftColor = new Color(0.91f, 0.94f, 0.98f);

        private static Font _font;

        public static Font Font
        {
            get
            {
                if (_font != null) return _font;
                _font = Font.CreateDynamicFontFromOSFont(
                    new[] { "Microsoft YaHei", "SimHei", "PingFang SC", "Arial" }, 18);
                if (_font == null) _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                return _font;
            }
        }

        public static GameObject Node(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax,
            Vector2 offsetMin, Vector2 offsetMax)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            RectTransform rect = (RectTransform)go.transform;
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.offsetMin = offsetMin;
            rect.offsetMax = offsetMax;
            return go;
        }

        public static GameObject Panel(string name, Transform parent, Color color, Vector2 anchorMin,
            Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax)
        {
            GameObject go = Node(name, parent, anchorMin, anchorMax, offsetMin, offsetMax);
            go.AddComponent<CanvasRenderer>();
            go.AddComponent<Image>().color = color;
            return go;
        }

        public static Text Label(string name, Transform parent, string text, int fontSize = 15,
            Color? color = null, TextAnchor alignment = TextAnchor.MiddleLeft)
        {
            GameObject go = Node(name, parent, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            go.AddComponent<CanvasRenderer>();
            Text label = go.AddComponent<Text>();
            label.font = Font;
            label.fontSize = fontSize;
            label.text = text;
            label.color = color ?? TextColor;
            label.alignment = alignment;
            label.horizontalOverflow = HorizontalWrapMode.Wrap;
            label.verticalOverflow = VerticalWrapMode.Overflow;
            label.raycastTarget = false;
            return label;
        }

        public static Button MakeButton(string name, Transform parent, string text, Action onClick,
            Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax,
            Color? background = null, int fontSize = 15)
        {
            GameObject go = Panel(name, parent, background ?? AccentColor,
                anchorMin, anchorMax, offsetMin, offsetMax);
            Button button = go.AddComponent<Button>();
            button.targetGraphic = go.GetComponent<Image>();
            ColorBlock colors = button.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(0.88f, 0.93f, 1f);
            colors.pressedColor = new Color(0.75f, 0.84f, 0.96f);
            colors.selectedColor = Color.white;
            button.colors = colors;
            if (onClick != null) button.onClick.AddListener(() => onClick());

            GameObject textNode = Node("Text", go.transform, Vector2.zero, Vector2.one,
                new Vector2(6f, 2f), new Vector2(-6f, -2f));
            textNode.AddComponent<CanvasRenderer>();
            Text label = textNode.AddComponent<Text>();
            label.font = Font;
            label.fontSize = fontSize;
            label.text = text;
            label.color = (background ?? AccentColor).grayscale < 0.45f ? Color.white : TextColor;
            label.alignment = TextAnchor.MiddleCenter;
            label.raycastTarget = false;
            return button;
        }

        public sealed class SliderRow
        {
            public Slider Slider;
            public Text Value;
        }

        public static SliderRow MakeSlider(string name, Transform parent, string text, float min, float max,
            float value, Action<float> onChanged, int decimals = 2)
        {
            GameObject row = Node(name, parent, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            row.AddComponent<LayoutElement>().preferredHeight = 46f;

            Text label = Label("Label", row.transform, text, 14);
            RectTransform labelRect = (RectTransform)label.transform;
            labelRect.anchorMin = new Vector2(0f, 0.55f);
            labelRect.anchorMax = new Vector2(1f, 1f);

            GameObject sliderNode = Node("Slider", row.transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            sliderNode.AddComponent<CanvasRenderer>();
            Slider slider = sliderNode.AddComponent<Slider>();
            RectTransform sliderRect = (RectTransform)sliderNode.transform;
            sliderRect.anchorMin = new Vector2(0f, 0f);
            sliderRect.anchorMax = new Vector2(0.72f, 0.55f);

            GameObject fillArea = Node("Fill Area", sliderNode.transform, new Vector2(0f, 0.35f),
                new Vector2(1f, 0.65f), Vector2.zero, Vector2.zero);
            GameObject fill = Panel("Fill", fillArea.transform, AccentColor, Vector2.zero, Vector2.one,
                Vector2.zero, Vector2.zero);
            Image fillImage = fill.GetComponent<Image>();

            GameObject handleArea = Node("Handle Slide Area", sliderNode.transform, Vector2.zero, Vector2.one,
                new Vector2(8f, 0f), new Vector2(-8f, 0f));
            GameObject handle = Panel("Handle", handleArea.transform, Color.white, new Vector2(0f, 0f),
                new Vector2(0f, 1f), new Vector2(-7f, 0f), new Vector2(7f, 0f));
            handle.GetComponent<Image>().raycastTarget = true;

            slider.fillRect = (RectTransform)fill.transform;
            slider.handleRect = (RectTransform)handle.transform;
            slider.targetGraphic = handle.GetComponent<Image>();
            slider.minValue = min;
            slider.maxValue = max;
            slider.value = value;
            slider.onValueChanged.AddListener(v => onChanged?.Invoke(v));

            Text valueText = Label("Value", row.transform, value.ToString("F" + decimals), 14, TextColor,
                TextAnchor.MiddleRight);
            RectTransform valueRect = (RectTransform)valueText.transform;
            valueRect.anchorMin = new Vector2(0.72f, 0f);
            valueRect.anchorMax = new Vector2(1f, 0.55f);

            return new SliderRow { Slider = slider, Value = valueText };
        }

        public static Toggle MakeToggle(string name, Transform parent, string text, bool value, Action<bool> onChanged)
        {
            GameObject row = Node(name, parent, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            row.AddComponent<LayoutElement>().preferredHeight = 32f;

            GameObject box = Panel("Box", row.transform, Color.white, new Vector2(0f, 0.15f),
                new Vector2(0f, 0.85f), new Vector2(4f, 0f), new Vector2(36f, 0f));
            GameObject check = Panel("Check", box.transform, AccentColor, Vector2.zero, Vector2.one,
                new Vector2(3f, 3f), new Vector2(-3f, -3f));
            Toggle toggle = box.AddComponent<Toggle>();
            toggle.targetGraphic = box.GetComponent<Image>();
            toggle.graphic = check.GetComponent<Image>();
            toggle.isOn = value;
            toggle.onValueChanged.AddListener(on => onChanged?.Invoke(on));

            Text label = Label("Label", row.transform, text, 14);
            RectTransform rect = (RectTransform)label.transform;
            rect.anchorMin = new Vector2(0f, 0f);
            rect.anchorMax = new Vector2(1f, 1f);
            rect.offsetMin = new Vector2(44f, 0f);
            return toggle;
        }

        public static InputField MakeInput(string name, Transform parent, string text, string value, Action<string> onChanged)
        {
            GameObject row = Node(name, parent, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            row.AddComponent<LayoutElement>().preferredHeight = 32f;
            Text label = Label("Label", row.transform, text, 14);
            RectTransform labelRect = (RectTransform)label.transform;
            labelRect.anchorMin = new Vector2(0f, 0f);
            labelRect.anchorMax = new Vector2(0.58f, 1f);

            GameObject inputNode = Panel("Input", row.transform, Color.white, new Vector2(0.58f, 0.05f),
                new Vector2(1f, 0.95f), Vector2.zero, Vector2.zero);
            InputField input = inputNode.AddComponent<InputField>();
            GameObject textNode = Node("Text", inputNode.transform, Vector2.zero, Vector2.one,
                new Vector2(6f, 2f), new Vector2(-6f, -2f));
            textNode.AddComponent<CanvasRenderer>();
            Text content = textNode.AddComponent<Text>();
            content.font = Font;
            content.fontSize = 14;
            content.color = TextColor;
            content.raycastTarget = false;
            input.textComponent = content;
            input.text = value;
            input.onValueChanged.AddListener(v => onChanged?.Invoke(v));
            return input;
        }

        public static ScrollRect MakeScrollView(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax,
            Vector2 offsetMin, Vector2 offsetMax, out RectTransform content)
        {
            GameObject view = Panel(name, parent, SoftColor, anchorMin, anchorMax, offsetMin, offsetMax);
            GameObject viewport = Node("Viewport", view.transform, Vector2.zero, Vector2.one,
                new Vector2(2f, 2f), new Vector2(-2f, -2f));
            viewport.AddComponent<CanvasRenderer>();
            Image image = viewport.AddComponent<Image>();
            image.color = new Color(1f, 1f, 1f, 0.001f);
            viewport.AddComponent<Mask>().showMaskGraphic = false;

            GameObject contentNode = Node("Content", viewport.transform, new Vector2(0f, 1f), new Vector2(1f, 1f),
                Vector2.zero, Vector2.zero);
            content = (RectTransform)contentNode.transform;
            VerticalLayoutGroup layout = contentNode.AddComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(10, 10, 8, 8);
            layout.spacing = 6f;
            layout.childAlignment = TextAnchor.UpperLeft;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
            contentNode.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            ScrollRect scroll = view.AddComponent<ScrollRect>();
            scroll.viewport = (RectTransform)viewport.transform;
            scroll.content = content;
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.scrollSensitivity = 22f;
            return scroll;
        }

        public static VerticalLayoutGroup MakeGroup(string name, Transform parent, string title,
            Action<Button> onHeader, out GameObject body)
        {
            GameObject group = Node(name, parent, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            VerticalLayoutGroup groupLayout = group.AddComponent<VerticalLayoutGroup>();
            groupLayout.spacing = 4f;
            groupLayout.childControlWidth = true;
            groupLayout.childControlHeight = true;
            groupLayout.childForceExpandWidth = true;
            groupLayout.childForceExpandHeight = false;
            group.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            Button header = null;
            header = MakeButton("Header", group.transform, title, () => onHeader?.Invoke(header),
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, HeaderColor, 15);
            header.gameObject.AddComponent<LayoutElement>().preferredHeight = 34f;

            GameObject bodyNode = Node("Body", group.transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            VerticalLayoutGroup bodyLayout = bodyNode.AddComponent<VerticalLayoutGroup>();
            bodyLayout.spacing = 3f;
            bodyLayout.childControlWidth = true;
            bodyLayout.childControlHeight = true;
            bodyLayout.childForceExpandWidth = true;
            bodyLayout.childForceExpandHeight = false;
            bodyNode.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            body = bodyNode;
            return groupLayout;
        }
    }
}
