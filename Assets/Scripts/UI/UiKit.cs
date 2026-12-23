using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace LumenLeap
{
    public enum BtnStyle { Primary, Secondary, Ghost, Red, Gold, Cyan }

    /// <summary>Small code-first UGUI toolkit. All game UI is assembled at runtime.</summary>
    public static class UiKit
    {
        public static RectTransform Rect(Transform parent, string name, float ax, float ay, float px, float py, float x, float y, float w, float h)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = new Vector2(ax, ay);
            rt.pivot = new Vector2(px, py);
            rt.anchoredPosition = new Vector2(x, y);
            rt.sizeDelta = new Vector2(w, h);
            rt.localScale = Vector3.one;
            rt.localRotation = Quaternion.identity;
            return rt;
        }

        public static RectTransform TL(Transform parent, string name, float x, float y, float w, float h)
            => Rect(parent, name, 0f, 1f, 0f, 1f, x, -y, w, h);

        public static RectTransform TR(Transform parent, string name, float x, float y, float w, float h)
            => Rect(parent, name, 1f, 1f, 1f, 1f, -x, -y, w, h);

        public static RectTransform BL(Transform parent, string name, float x, float y, float w, float h)
            => Rect(parent, name, 0f, 0f, 0f, 0f, x, y, w, h);

        public static RectTransform BR(Transform parent, string name, float x, float y, float w, float h)
            => Rect(parent, name, 1f, 0f, 1f, 0f, -x, y, w, h);

        public static RectTransform Center(Transform parent, string name, float cx, float cy, float w, float h)
            => Rect(parent, name, 0.5f, 0.5f, 0.5f, 0.5f, cx, cy, w, h);

        public static RectTransform Stretch(Transform parent, string name, float left = 0, float top = 0, float right = 0, float bottom = 0)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.offsetMin = new Vector2(left, bottom);
            rt.offsetMax = new Vector2(-right, -top);
            rt.localScale = Vector3.one;
            rt.localRotation = Quaternion.identity;
            return rt;
        }

        public static RectTransform SubRect(RectTransform parent, string name, float ax, float ay, float px, float py, float x, float y, float w, float h)
            => Rect(parent, name, ax, ay, px, py, x, y, w, h);

        public static Image AddImage(RectTransform rt, Color color, bool rounded = false, bool raycast = false, Sprite spriteOverride = null)
        {
            var img = rt.gameObject.AddComponent<Image>();
            img.color = color;
            img.raycastTarget = raycast;
            if (spriteOverride != null)
            {
                img.sprite = spriteOverride;
                if (rounded) img.type = Image.Type.Sliced;
            }
            else if (rounded)
            {
                img.sprite = ArtLib.Rounded;
                img.type = Image.Type.Sliced;
            }
            return img;
        }

        public static Image Round(RectTransform rt, Color color, bool raycast = false)
        {
            return AddImage(rt, color, true, raycast, ArtLib.Rounded);
        }

        public static Image AddOutline(RectTransform rt, Color color, float thickness = 1f)
        {
            var child = Stretch(rt, "Outline");
            var img = child.gameObject.AddComponent<Image>();
            img.sprite = ArtLib.Outline;
            img.type = Image.Type.Sliced;
            img.color = color;
            img.raycastTarget = false;
            return img;
        }

        /// <summary>v41: full-bleed jacket image pre-clipped to the inner rounded shape of its outline frame.</summary>
        public static Image AddRoundedCover(RectTransform rt, Sprite source, float radiusPx)
        {
            var img = rt.gameObject.AddComponent<Image>();
            img.color = Color.white;
            img.raycastTarget = false;
            img.preserveAspect = true;
            float display = Mathf.Max(rt.rect.width, rt.rect.height);
            if (display <= 1f) display = Mathf.Max(rt.sizeDelta.x, rt.sizeDelta.y);
            img.sprite = ArtLib.RoundedCover(source, radiusPx, display);
            return img;
        }

        /// <summary>v20: outer frame for covers. The 9-slice outline is drawn just INSIDE its rect, so the rect is
        /// expanded by <paramref name="pad"/> px to make the visible border wrap around the image instead of
        /// cutting across its edge.</summary>
        public static Image AddOuterOutline(RectTransform rt, Color color, float pad = 9f)
        {
            var img = AddOutline(rt, color);
            if (img != null)
            {
                var ort = img.rectTransform;
                ort.offsetMin = new Vector2(-pad, -pad);
                ort.offsetMax = new Vector2(pad, pad);
            }
            return img;
        }

        public static RectTransform Panel(Transform parent, string name, float ax, float ay, float px, float py, float x, float y, float w, float h, Color fill, Color? border = null)
        {
            var rt = Rect(parent, name, ax, ay, px, py, x, y, w, h);
            Round(rt, fill, true);
            if (border.HasValue) AddOutline(rt, border.Value);
            return rt;
        }

        public static Text AddText(RectTransform rt, string content, float fontSize, Color color, TextAnchor align = TextAnchor.MiddleLeft,
            FontStyle style = FontStyle.Normal, bool wrap = false, Font font = null)
        {
            var t = rt.gameObject.AddComponent<Text>();
            t.font = font != null ? font : ArtLib.FontBody;
            t.fontSize = Mathf.RoundToInt(fontSize);
            t.color = color;
            t.alignment = align;
            t.fontStyle = style;
            t.text = content;
            t.raycastTarget = false;
            t.supportRichText = true;
            t.horizontalOverflow = wrap ? HorizontalWrapMode.Wrap : HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.lineSpacing = 1.05f;
            return t;
        }

        public static Text LabelAt(Transform parent, string name, string content, float ax, float ay, float px, float py,
            float x, float y, float w, float h, float fontSize, Color color, TextAnchor align = TextAnchor.MiddleLeft,
            FontStyle style = FontStyle.Normal, bool wrap = false, Font font = null)
        {
            var rt = Rect(parent, name, ax, ay, px, py, x, y, w, h);
            return AddText(rt, content, fontSize, color, align, style, wrap, font);
        }

        public static Text LabelTL(Transform parent, string name, string content, float x, float y, float w, float h, float fontSize, Color color,
            TextAnchor align = TextAnchor.MiddleLeft, FontStyle style = FontStyle.Normal, bool wrap = false, Font font = null)
            => LabelAt(parent, name, content, 0f, 1f, 0f, 1f, x, -y, w, h, fontSize, color, align, style, wrap, font);

        public static Text LabelTR(Transform parent, string name, string content, float x, float y, float w, float h, float fontSize, Color color,
            TextAnchor align = TextAnchor.MiddleRight, FontStyle style = FontStyle.Normal, bool wrap = false, Font font = null)
            => LabelAt(parent, name, content, 1f, 1f, 1f, 1f, -x, -y, w, h, fontSize, color, align, style, wrap, font);

        public static Text LabelCenter(Transform parent, string name, string content, float cx, float cy, float w, float h, float fontSize, Color color,
            TextAnchor align = TextAnchor.MiddleCenter, FontStyle style = FontStyle.Normal, bool wrap = false, Font font = null)
            => LabelAt(parent, name, content, 0.5f, 0.5f, 0.5f, 0.5f, cx, cy, w, h, fontSize, color, align, style, wrap, font);

        public static Text LabelBL(Transform parent, string name, string content, float x, float y, float w, float h, float fontSize, Color color,
            TextAnchor align = TextAnchor.MiddleLeft, FontStyle style = FontStyle.Normal, bool wrap = false, Font font = null)
            => LabelAt(parent, name, content, 0f, 0f, 0f, 0f, x, y, w, h, fontSize, color, align, style, wrap, font);

        public static Text LabelBR(Transform parent, string name, string content, float x, float y, float w, float h, float fontSize, Color color,
            TextAnchor align = TextAnchor.MiddleRight, FontStyle style = FontStyle.Normal, bool wrap = false, Font font = null)
            => LabelAt(parent, name, content, 1f, 0f, 1f, 0f, -x, y, w, h, fontSize, color, align, style, wrap, font);

        public static void AddShadow(Text t, Color? color = null, float dx = 0f, float dy = -3f)
        {
            var sh = t.gameObject.AddComponent<Shadow>();
            sh.effectColor = color ?? new Color(0f, 0f, 0f, 0.55f);
            sh.effectDistance = new Vector2(dx, dy);
            sh.useGraphicAlpha = true;
        }

        public static void AddTextOutline(Text t, Color color, float distance = 1.5f)
        {
            var sh = t.gameObject.AddComponent<Outline>();
            sh.effectColor = color;
            sh.effectDistance = new Vector2(distance, -distance);
            sh.useGraphicAlpha = true;
        }

        public static Button MakeButton(Transform parent, string name, string label, float ax, float ay, float px, float py,
            float x, float y, float w, float h, Action onClick, BtnStyle style = BtnStyle.Secondary, float fontSize = 27)
        {
            Color fill, border, txt;
            switch (style)
            {
                case BtnStyle.Primary: fill = Palette.Blue; border = Palette.Cyan; txt = Palette.Text; break;
                case BtnStyle.Red: fill = Palette.H("#B22A4C"); border = Palette.Red; txt = Palette.Text; break;
                case BtnStyle.Gold: fill = Palette.H("#9A6C1E"); border = Palette.Gold; txt = Palette.Text; break;
                case BtnStyle.Cyan: fill = Palette.H("#135B7C"); border = Palette.Cyan; txt = Palette.Text; break;
                case BtnStyle.Ghost: fill = new Color(1f, 1f, 1f, 0.045f); border = new Color(1f, 1f, 1f, 0.20f); txt = Palette.Text; break;
                default: fill = Palette.H("#162048"); border = Palette.H("#3A4F93"); txt = Palette.Text; break;
            }
            return MakeButtonCustom(parent, name, label, ax, ay, px, py, x, y, w, h, onClick, fill, border, txt, fontSize);
        }

        public static Button MakeButtonCustom(Transform parent, string name, string label, float ax, float ay, float px, float py,
            float x, float y, float w, float h, Action onClick, Color fill, Color border, Color textColor, float fontSize = 27)
        {
            var rt = Rect(parent, name, ax, ay, px, py, x, y, w, h);
            var bg = Round(rt, fill, true);
            AddOutline(rt, border);
            var txtRt = Stretch(rt, "Label", 14, 2, 14, 4);
            var t = AddText(txtRt, label, fontSize, textColor, TextAnchor.MiddleCenter, FontStyle.Normal);
            var btn = rt.gameObject.AddComponent<Button>();
            btn.targetGraphic = bg;
            btn.transition = Selectable.Transition.None;
            btn.navigation = new Navigation { mode = Navigation.Mode.None };
            if (onClick != null) btn.onClick.AddListener(() => onClick());
            var fx = rt.gameObject.AddComponent<UiButtonFx>();
            fx.Bind(btn, bg, fill);
            return btn;
        }

        public static Button MakeIconButton(Transform parent, string name, string symbol, float ax, float ay, float px, float py,
            float x, float y, float w, float h, Action onClick, BtnStyle style = BtnStyle.Secondary, float fontSize = 28)
        {
            var b = MakeButton(parent, name, symbol, ax, ay, px, py, x, y, w, h, onClick, style, fontSize);
            // The generic button label has asymmetric insets and the glyph's optical centre sits a little
            // above its line box.  Use a full symmetric rect and nudge the icon up so "×" is dead-centre.
            var lr = b.transform.Find("Label") as RectTransform;
            if (lr != null)
            {
                lr.offsetMin = Vector2.zero;
                lr.offsetMax = Vector2.zero;
                lr.anchoredPosition = new Vector2(0f, 6f);
                var txt = lr.GetComponent<Text>();
                if (txt != null) txt.alignment = TextAnchor.MiddleCenter;
            }
            return b;
        }

        public static Image Pill(Transform parent, string name, string text, float ax, float ay, float px, float py,
            float x, float y, float w, float h, Color accent, float fontSize = 22, Color? textColor = null)
        {
            var rt = Rect(parent, name, ax, ay, px, py, x, y, w, h);
            var bg = Round(rt, new Color(accent.r * 0.24f, accent.g * 0.24f, accent.b * 0.24f, 0.9f), false);
            AddOutline(rt, new Color(accent.r, accent.g, accent.b, 0.7f));
            var t = AddText(Stretch(rt, "Text", 4, 0, 4, 2), text, fontSize, textColor ?? accent, TextAnchor.MiddleCenter, FontStyle.Bold);
            return bg;
        }

        public static Slider MakeSlider(Transform parent, string name, float ax, float ay, float px, float py,
            float x, float y, float w, float h, float min, float max, float value, Action<float> onChange, Color accent, bool wholeNumbers = false)
        {
            var root = Rect(parent, name, ax, ay, px, py, x, y, w, h);

            var bg = Stretch(root, "Background", 12, h * 0.5f - 6f, 12, h * 0.5f - 6f);
            bg.gameObject.AddComponent<Image>().sprite = ArtLib.Rounded;
            var bgImg = bg.GetComponent<Image>();
            bgImg.type = Image.Type.Sliced;
            bgImg.color = Palette.H("#233563");
            bgImg.raycastTarget = true;

            var fillArea = Stretch(root, "Fill Area", 12, h * 0.5f - 6f, 12, h * 0.5f - 6f);
            var fill = Stretch(fillArea, "Fill", 0, 0, 0, 0);
            var fillImg = fill.gameObject.AddComponent<Image>();
            fillImg.sprite = ArtLib.Rounded;
            fillImg.type = Image.Type.Sliced;
            fillImg.color = accent;
            fillImg.raycastTarget = false;

            var handleArea = Stretch(root, "Handle Slide Area", 15, 0, 15, 0);
            var handle = SubRect(handleArea, "Handle", 0f, 0.5f, 0.5f, 0.5f, 0, 0, 30, 30);
            var handleImg = handle.gameObject.AddComponent<Image>();
            handleImg.sprite = ArtLib.Circle;
            handleImg.color = Palette.Text;
            handleImg.raycastTarget = true;
            // small colored centre
            var dot = Center(handle, "Dot", 0, 0, 12, 12);
            var dotImg = dot.gameObject.AddComponent<Image>();
            dotImg.sprite = ArtLib.Circle;
            dotImg.color = accent;
            dotImg.raycastTarget = false;

            var slider = root.gameObject.AddComponent<Slider>();
            slider.fillRect = fill;
            slider.handleRect = handle;
            slider.targetGraphic = handleImg;
            slider.direction = UnityEngine.UI.Slider.Direction.LeftToRight;
            slider.minValue = min;
            slider.maxValue = max;
            slider.wholeNumbers = wholeNumbers;
            slider.navigation = new Navigation { mode = Navigation.Mode.None };
            slider.value = Mathf.Clamp(value, min, max);
            if (onChange != null)
            {
                slider.onValueChanged.AddListener(v => onChange(v));
            }
            return slider;
        }

        public static InputField MakeInput(Transform parent, string name, float ax, float ay, float px, float py,
            float x, float y, float w, float h, string initial, Action<string> onChanged, float fontSize = 26)
        {
            var root = Rect(parent, name, ax, ay, px, py, x, y, w, h);
            var bg = Round(root, Palette.H("#0C1430"), true);
            AddOutline(root, Palette.BorderSoft);
            var textRt = Stretch(root, "Text", 16, 2, 16, 3);
            var text = AddText(textRt, initial, fontSize, Palette.Text, TextAnchor.MiddleLeft, FontStyle.Normal);
            text.supportRichText = false;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            var placeholder = Stretch(root, "Placeholder", 16, 2, 16, 3);
            var ph = AddText(placeholder, "输入曲名…", fontSize, Palette.Dim, TextAnchor.MiddleLeft);
            ph.fontStyle = FontStyle.Italic;
            var field = root.gameObject.AddComponent<InputField>();
            field.targetGraphic = bg;
            field.textComponent = text;
            field.placeholder = ph;
            field.lineType = InputField.LineType.SingleLine;
            field.caretColor = Palette.Cyan;
            field.selectionColor = new Color(0.24f, 0.86f, 1f, 0.35f);
            field.text = initial ?? "";
            field.navigation = new Navigation { mode = Navigation.Mode.None };
            if (onChanged != null)
            {
                field.onEndEdit.AddListener(v => onChanged(v));
            }
            return field;
        }

        public static void Separator(Transform parent, float x, float y, float w, Color color)
        {
            var rt = TL(parent, "Sep", x, y, w, 2);
            AddImage(rt, color, false, false);
        }

        /// <summary>Non-clickable background that blocks clicks to the screen behind it.</summary>
        public static Image Blocker(Transform parent, string name, Color color)
        {
            var rt = Stretch(parent, name);
            var img = AddImage(rt, color, false, true);
            return img;
        }

        public static void DestroyChildren(Transform t)
        {
            if (t == null) return;
            for (int i = t.childCount - 1; i >= 0; i--)
            {
                var go = t.GetChild(i).gameObject;
                go.SetActive(false);
                UnityEngine.Object.Destroy(go);
            }
        }
    }

    public class UiButtonFx : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler, IPointerClickHandler
    {
        private Button _button;
        private Image _bg;
        private Color _base;
        private bool _hover, _down;
        private Vector3 _targetScale = Vector3.one;
        /// <summary>v31: main-menu buttons disable hover scaling so their left/right edges never break alignment.</summary>
        public bool hoverScale = true;

        public void Bind(Button b, Image bg, Color baseColor)
        {
            _button = b;
            _bg = bg;
            _base = baseColor;
        }

        public void SetBaseColor(Color c)
        {
            _base = c;
        }

        public void OnPointerEnter(PointerEventData e) { _hover = true; }
        public void OnPointerExit(PointerEventData e) { _hover = false; _down = false; }
        public void OnPointerDown(PointerEventData e) { if (e.button == PointerEventData.InputButton.Left) _down = true; }
        public void OnPointerUp(PointerEventData e) { _down = false; }

        public void OnPointerClick(PointerEventData e)
        {
            if (e.button != PointerEventData.InputButton.Left) return;
            if (_button != null && !_button.IsInteractable()) return;
            var app = GameApp.Instance;
            if (app != null && app.Audio != null) app.Audio.PlayClick();
        }

        private void OnDisable()
        {
            _hover = false;
            _down = false;
            transform.localScale = Vector3.one;
            if (_bg != null) _bg.color = _base;
        }

        private void Update()
        {
            bool interactable = _button == null || _button.IsInteractable();
            _targetScale = interactable ? (_down ? Vector3.one * 0.965f : ((_hover && hoverScale) ? Vector3.one * 1.035f : Vector3.one)) : Vector3.one;
            transform.localScale = Vector3.Lerp(transform.localScale, _targetScale, 1f - Mathf.Exp(-Time.unscaledDeltaTime * 22f));
            if (_bg != null)
            {
                Color target = _base;
                if (!interactable) target = Color.Lerp(_base, new Color(0.2f, 0.22f, 0.3f, _base.a), 0.6f);
                else if (_hover) target = Color.Lerp(_base, Color.white, 0.14f);
                _bg.color = Color.Lerp(_bg.color, target, 1f - Mathf.Exp(-Time.unscaledDeltaTime * 22f));
            }
        }
    }
}
