using UnityEngine;
using UnityEngine.UI;

namespace LumenLeap
{
    /// <summary>In-run HUD: score, combo, accuracy, progress, judgement pop, countdown.</summary>
    public class HudUi
    {
        private RectTransform _root, _scoreRt, _comboRt, _judgeRt, _countRt, _progFill;
        private Text _title, _meta, _score, _comboNum, _comboLabel, _acc, _time, _counts, _judgeText, _judgePoints, _countText, _progressPct;
        private Image _missFlash, _progressBg;
        private CanvasGroup _comboGroup;
        private ChartData _chart;
        private float _judgeT = 9f, _countT = 9f, _missT = 9f, _scorePulse = 0f;
        private bool _visible;
        private Vector3 _comboBaseScale = Vector3.one;
        private int _lastScore = -1, _lastCombo = -1, _lastAcc = -999, _lastP = -1, _lastGr = -1, _lastGo = -1, _lastMiss = -1;
        private float _lastProg = -1f, _lastTime = -1f;

        public RectTransform Root => _root;
        public bool Visible => _visible;

        public void Build(Transform canvas)
        {
            _root = UiKit.Stretch(canvas, "HUD");
            _root.SetAsLastSibling();
            _root.gameObject.SetActive(false);

            // subtle dark gradients at top and bottom keep the HUD readable over the 3D scene
            var topShade = UiKit.TL(_root, "TopShade", 0, 0, 1920, 170);
            UiKit.AddImage(topShade, new Color(0.02f, 0.03f, 0.09f, 0.52f), false, false);

            // ---------- top-left: song identity ----------
            var idPanel = UiKit.TL(_root, "SongIdentity", 28, 22, 600, 100);
            UiKit.AddImage(UiKit.Stretch(idPanel, "b", 0, 0, 0, 0), new Color(0.03f, 0.05f, 0.13f, 0.58f), true, false);
            UiKit.AddOutline(idPanel, new Color(0.26f, 0.36f, 0.67f, 0.55f));
            var portrait = UiKit.TL(idPanel, "Portrait", 14, 9, 82, 82);
            var pImg = UiKit.AddImage(portrait, Color.white, false, false, ArtLib.Spr("fish_portrait"));
            _title = UiKit.LabelTL(idPanel, "Title", "", 110, 12, 470, 46, 34, Palette.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
            UiKit.AddShadow(_title, new Color(0, 0, 0, 0.4f), 0, -2);
            _meta = UiKit.LabelTL(idPanel, "Meta", "", 111, 57, 470, 30, 20, Palette.Muted, TextAnchor.MiddleLeft);

            // ---------- top-centre: score ----------
            var scorePanel = UiKit.Rect(_root, "ScorePanel", 0.5f, 1f, 0.5f, 1f, 0, -16, 430, 114);
            UiKit.Round(scorePanel, new Color(0.03f, 0.05f, 0.13f, 0.72f), false);
            UiKit.AddOutline(scorePanel, new Color(0.26f, 0.36f, 0.67f, 0.7f));
            UiKit.LabelAt(scorePanel, "ScoreLbl", "S C O R E", 0.5f, 1f, 0.5f, 1f, 0, -10, 300, 24, 17, Palette.Muted, TextAnchor.MiddleCenter, FontStyle.Normal, false, ArtLib.FontNum);
            _scoreRt = UiKit.Center(scorePanel, "ScoreValue", 0, -10, 400, 60);
            _score = UiKit.AddText(_scoreRt, "0", 52, Palette.Text, TextAnchor.MiddleCenter, FontStyle.Bold, false, ArtLib.FontNum);
            UiKit.AddShadow(_score, new Color(0, 0, 0, 0.5f), 0, -3);

            // combo directly under the score
            _comboRt = UiKit.Rect(_root, "Combo", 0.5f, 1f, 0.5f, 1f, 0, -142, 320, 102);
            _comboGroup = _comboRt.gameObject.AddComponent<CanvasGroup>();
            _comboGroup.alpha = 0.45f;
            _comboNum = UiKit.LabelAt(_comboRt, "Num", "0", 0.5f, 1f, 0.5f, 1f, 0, 0, 320, 74, 70, Palette.Text, TextAnchor.MiddleCenter, FontStyle.Bold, false, ArtLib.FontNum);
            UiKit.AddShadow(_comboNum, new Color(0, 0, 0, 0.55f), 0, -4);
            _comboLabel = UiKit.LabelAt(_comboRt, "Lbl", "C O M B O", 0.5f, 1f, 0.5f, 1f, 0, -73, 300, 26, 18, Palette.Cyan, TextAnchor.MiddleCenter, FontStyle.Normal, false, ArtLib.FontNum);

            // ---------- top-right: progress / accuracy / pause hint ----------
            _time = UiKit.LabelTR(_root, "Time", "00:00 / 00:00", 42, 24, 440, 36, 26, Palette.Text, TextAnchor.MiddleRight, FontStyle.Normal, false, ArtLib.FontNum);
            var pb = UiKit.TR(_root, "ProgressBg", 42, 66, 410, 14);
            _progressBg = UiKit.Round(pb, new Color(0.08f, 0.12f, 0.27f, 0.95f), false);
            UiKit.AddOutline(pb, new Color(0.2f, 0.3f, 0.56f, 0.8f));
            _progFill = UiKit.TL(pb, "Fill", 2, 2, 0, 10);
            _progFill.anchorMin = new Vector2(0, 0.5f);
            _progFill.anchorMax = new Vector2(0, 0.5f);
            _progFill.pivot = new Vector2(0, 0.5f);
            _progFill.anchoredPosition = new Vector2(0, 0);
            _progFill.sizeDelta = new Vector2(0, 10);
            var pfImg = _progFill.gameObject.AddComponent<Image>();
            pfImg.sprite = ArtLib.Rounded;
            pfImg.type = Image.Type.Sliced;
            pfImg.color = Palette.Cyan;
            pfImg.raycastTarget = false;
            _acc = UiKit.LabelTR(_root, "Accuracy", "准确率 100.0%", 42, 86, 440, 30, 22, Palette.Muted, TextAnchor.MiddleRight);
            UiKit.LabelTR(_root, "PauseHint", "ESC / P  暂停", 42, 118, 440, 26, 18, Palette.Dim, TextAnchor.MiddleRight);

            // ---------- bottom-left: controls reminder ----------
            var hint = UiKit.BL(_root, "ControlHint", 32, 26, 760, 62);
            UiKit.Round(hint, new Color(0.03f, 0.05f, 0.13f, 0.66f), false);
            UiKit.AddOutline(hint, new Color(0.24f, 0.34f, 0.62f, 0.5f));
            float x = 18f;
            x = AddKey(hint, "A", x, 14f, 38f, 34f, Palette.Cyan);
            x = AddKey(hint, "D", x + 6f, 14f, 38f, 34f, Palette.Cyan);
            UiKit.LabelBL(hint, "MoveLbl", "左右移动", x + 10f, 9, 120, 42, 22, Palette.Text);
            x += 138f;
            var mb = UiKit.BL(hint, "MouseB", x, 8, 38, 46);
            UiKit.AddImage(mb, Color.white, false, false, ArtLib.Spr("mouse_blue"));
            UiKit.LabelBL(hint, "BlueLbl", "左键 · 蓝刃", x + 44, 9, 160, 42, 22, Palette.Cyan);
            x += 206f;
            var mr = UiKit.BL(hint, "MouseR", x, 8, 38, 46);
            UiKit.AddImage(mr, Color.white, false, false, ArtLib.Spr("mouse_red"));
            UiKit.LabelBL(hint, "RedLbl", "右键 · 红刃", x + 44, 9, 160, 42, 22, Palette.Red);

            // ---------- bottom-right: judgement counters ----------
            _counts = UiKit.LabelBR(_root, "Counters", "", 38, 34, 760, 32, 22, Palette.Muted, TextAnchor.MiddleRight);

            // ---------- big judgement pop ----------
            _judgeRt = UiKit.Center(_root, "Judgement", 0, 64, 900, 150);
            _judgeText = UiKit.LabelAt(_judgeRt, "Word", "PERFECT", 0.5f, 0.5f, 0.5f, 0.5f, 0, 20, 900, 100, 74, Palette.Gold, TextAnchor.MiddleCenter, FontStyle.Bold, false, ArtLib.FontNum);
            UiKit.AddShadow(_judgeText, new Color(0, 0, 0, 0.65f), 0, -4);
            _judgePoints = UiKit.LabelAt(_judgeRt, "Points", "+1000", 0.5f, 0.5f, 0.5f, 0.5f, 0, -44, 500, 34, 26, Palette.Text, TextAnchor.MiddleCenter, FontStyle.Bold, false, ArtLib.FontNum);
            var jg = _judgeRt.gameObject.AddComponent<CanvasGroup>();
            jg.alpha = 0f;

            // ---------- countdown ----------
            _countRt = UiKit.Center(_root, "Countdown", 0, 20, 1100, 330);
            _countText = UiKit.LabelAt(_countRt, "Word", "3", 0.5f, 0.5f, 0.5f, 0.5f, 0, 0, 1100, 320, 240, Palette.Text, TextAnchor.MiddleCenter, FontStyle.Bold, false, ArtLib.FontNum);
            UiKit.AddShadow(_countText, new Color(0, 0, 0, 0.7f), 0, -8);
            UiKit.AddTextOutline(_countText, new Color(0.05f, 0.09f, 0.25f, 0.9f), 2.5f);
            var cg = _countRt.gameObject.AddComponent<CanvasGroup>();
            cg.alpha = 0f;

            // subtle full-screen tint on miss
            _missFlash = UiKit.Stretch(_root, "MissFlash").gameObject.AddComponent<Image>();
            _missFlash.color = new Color(1f, 0.16f, 0.28f, 0f);
            _missFlash.raycastTarget = false;
            _missFlash.transform.SetAsFirstSibling();
            // top shade should be behind the widgets; put it at the start
            topShade.SetAsFirstSibling();
        }

        private float AddKey(Transform parent, string label, float x, float y, float w, float h, Color accent)
        {
            var rt = UiKit.BL(parent, "Key_" + label, x, y, w, h);
            UiKit.Round(rt, new Color(0.09f, 0.14f, 0.31f, 1f), false);
            UiKit.AddOutline(rt, new Color(accent.r, accent.g, accent.b, 0.65f));
            UiKit.AddText(UiKit.Stretch(rt, "t", 2, 0, 2, 2), label, 23, Palette.Text, TextAnchor.MiddleCenter, FontStyle.Bold, false, ArtLib.FontNum);
            return x + w;
        }

        public void Show(ChartData chart)
        {
            _chart = chart;
            _root.gameObject.SetActive(true);
            _visible = true;
            _lastScore = -1; _lastCombo = -1; _lastAcc = -999; _lastP = _lastGr = _lastGo = _lastMiss = -1;
            _lastProg = -1f; _lastTime = -1f;
            _judgeT = 9f; _countT = 9f; _missT = 9f; _scorePulse = 0f;
            _title.text = chart.title;
            _meta.text = chart.difficulty + "  ·  " + Mathf.RoundToInt(chart.bpm) + " BPM  ·  " + chart.subtitle;
            Color accent = GameConstants.Hex(chart.colorHex);
            _progressBg.color = new Color(accent.r * 0.16f, accent.g * 0.16f, accent.b * 0.2f, 0.95f);
            ((Image)_progFill.GetComponent<Image>()).color = accent;
            _comboLabel.color = accent;
            ((CanvasGroup)_judgeRt.GetComponent<CanvasGroup>()).alpha = 0f;
            ((CanvasGroup)_countRt.GetComponent<CanvasGroup>()).alpha = 0f;
            _missFlash.color = new Color(1f, 0.16f, 0.28f, 0f);
            _counts.text = "";
            _title.text = chart.title;
            _time.text = "00:00 / " + FormatTime(chart.lengthBeats * (60f / chart.bpm));
            _score.text = "0";
            _comboNum.text = "0";
            _comboGroup.alpha = 0.45f;
            _acc.text = "准确率 100.0%";
            _progressPct = null;
        }

        public void Hide()
        {
            _visible = false;
            if (_root != null) _root.gameObject.SetActive(false);
        }

        private static string FormatTime(float sec)
        {
            sec = Mathf.Max(0f, sec);
            int s = Mathf.FloorToInt(sec);
            return (s / 60).ToString("00") + ":" + (s % 60).ToString("00");
        }

        public void SetChart(ChartData chart)
        {
            _chart = chart;
        }

        public void Refresh(RunnerGame r)
        {
            if (!_visible || r == null) return;
            if (_chart == null || _chart != r.Chart) { Show(r.Chart); }

            if (_lastScore != r.Score)
            {
                _lastScore = r.Score;
                _score.text = r.Score.ToString("N0");
                _scorePulse = 1f;
            }
            if (_lastCombo != r.Combo)
            {
                _lastCombo = r.Combo;
                _comboNum.text = r.Combo.ToString();
                _comboGroup.alpha = r.Combo > 0 ? 1f : 0.42f;
                if (r.Combo >= 25) { _comboNum.color = Palette.Pink; _comboLabel.color = Palette.Pink; }
                else if (r.Combo >= 10) { _comboNum.color = Palette.Gold; _comboLabel.color = Palette.Gold; }
                else { _comboNum.color = Palette.Text; _comboLabel.color = GameConstants.Hex(_chart.colorHex); }
                _comboBaseScale = Vector3.one * (r.Combo > 0 ? 1.10f : 1f);
            }
            int accInt = Mathf.RoundToInt(r.AccuracyLive * 1000f);
            if (accInt != _lastAcc)
            {
                _lastAcc = accInt;
                _acc.text = "准确率 " + (r.AccuracyLive * 100f).ToString("0.0") + "%";
                _acc.color = r.AccuracyLive < 0.7f ? Palette.HotPink : Palette.Muted;
            }
            float prog = r.Progress;
            if (Mathf.Abs(prog - _lastProg) > 0.0005f)
            {
                _lastProg = prog;
                float full = _progressBg.rectTransform.rect.width - 4f;
                if (full < 10f) full = 406f;
                _progFill.sizeDelta = new Vector2(Mathf.Max(0f, full * Mathf.Clamp01(prog)), 10f);
            }
            float total = _chart.lengthBeats * (60f / _chart.bpm);
            float cur = Mathf.Clamp(r.Beat * (60f / _chart.bpm), 0, total);
            if (Mathf.Abs(cur - _lastTime) > 0.1f)
            {
                _lastTime = cur;
                _time.text = FormatTime(cur) + " / " + FormatTime(total);
            }
            if (_lastP != r.PerfectCount || _lastGr != r.GreatCount || _lastGo != r.GoodCount || _lastMiss != r.MissCount)
            {
                _lastP = r.PerfectCount; _lastGr = r.GreatCount; _lastGo = r.GoodCount; _lastMiss = r.MissCount;
                _counts.text = "<color=#FFD35C>PERFECT " + r.PerfectCount + "</color>   <color=#3EDCFF>GREAT " + r.GreatCount +
                    "</color>   <color=#C9D6FF>GOOD " + r.GoodCount + "</color>   <color=#FF6D88>MISS " + r.MissCount + "</color>";
            }
        }

        public void ShowJudgement(Judgement j, int combo, int points)
        {
            _judgeT = 0f;
            switch (j)
            {
                case Judgement.Perfect: _judgeText.text = "PERFECT"; _judgeText.color = Palette.Gold; _judgeText.fontSize = 78; break;
                case Judgement.Great: _judgeText.text = "GREAT"; _judgeText.color = Palette.Cyan; _judgeText.fontSize = 74; break;
                case Judgement.Good: _judgeText.text = "GOOD"; _judgeText.color = new Color(0.86f, 0.9f, 1f); _judgeText.fontSize = 68; break;
                default: _judgeText.text = "MISS"; _judgeText.color = new Color(1f, 0.45f, 0.58f); _judgeText.fontSize = 68; _missT = 0f; break;
            }
            _judgePoints.text = j == Judgement.Miss ? "连击中断 · 继续向前" : "+" + points.ToString("N0");
            _judgePoints.color = j == Judgement.Miss ? new Color(0.75f, 0.8f, 0.95f) : new Color(0.96f, 0.97f, 1f);
        }

        public void ShowCountdown(string label)
        {
            if (string.IsNullOrEmpty(label))
            {
                _countT = 9f;
                return;
            }
            _countT = 0f;
            _countText.text = label;
            _countText.color = label == "GO!" ? Palette.Gold : Palette.Text;
            _countText.fontSize = label == "GO!" ? 210 : 240;
        }

        public void Tick(float dt)
        {
            if (!_visible || _root == null) return;
            // judgement pop
            var jg = _judgeRt.GetComponent<CanvasGroup>();
            if (_judgeT < 0.56f)
            {
                _judgeT += dt;
                float u = Mathf.Clamp01(_judgeT / 0.56f);
                float pop = Mathf.Clamp01(_judgeT / 0.10f);
                float sc = Mathf.Lerp(1.38f, 1f, 1f - (1f - pop) * (1f - pop));
                _judgeRt.localScale = Vector3.one * sc;
                jg.alpha = u < 0.62f ? 1f : Mathf.Clamp01(1f - (u - 0.62f) / 0.38f);
            }
            else
            {
                jg.alpha = 0f;
            }
            // countdown
            var cg = _countRt.GetComponent<CanvasGroup>();
            if (_countT < 0.85f)
            {
                _countT += dt;
                float u = Mathf.Clamp01(_countT / 0.85f);
                float pop = Mathf.Clamp01(_countT / 0.16f);
                float sc = Mathf.Lerp(0.55f, 1f, 1f - (1f - pop) * (1f - pop)) + 0.04f * Mathf.Clamp01((_countT - 0.16f) / 0.69f);
                _countRt.localScale = Vector3.one * sc;
                cg.alpha = u < 0.68f ? 1f : Mathf.Clamp01(1f - (u - 0.68f) / 0.32f);
            }
            else cg.alpha = 0f;

            // miss tint
            if (_missT < 0.26f)
            {
                _missT += dt;
                float u = Mathf.Clamp01(_missT / 0.26f);
                _missFlash.color = new Color(1f, 0.16f, 0.28f, Mathf.Sin(u * Mathf.PI) * 0.12f);
            }
            else _missFlash.color = new Color(1f, 0.16f, 0.28f, 0f);

            // score punch
            if (_scorePulse > 0f)
            {
                _scorePulse = Mathf.Max(0f, _scorePulse - dt * 5.5f);
                _scoreRt.localScale = Vector3.one * (1f + 0.08f * _scorePulse);
            }
            _comboBaseScale = Vector3.Lerp(_comboBaseScale, Vector3.one, 1f - Mathf.Exp(-dt * 14f));
            _comboRt.localScale = _comboBaseScale;
        }
    }
}
