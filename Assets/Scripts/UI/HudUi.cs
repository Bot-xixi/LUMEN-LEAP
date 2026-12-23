using UnityEngine;
using UnityEngine.UI;

namespace LumenLeap
{
    /// <summary>In-run HUD (v2): top-left time + identity, top-right score/acc/combo-score/progress,
    /// top-centre combo, bottom-right counters (including BAD), judgement pop and countdown.</summary>
    public class HudUi
    {
        private RectTransform _root, _scoreRt, _comboRt, _judgeRt, _countRt, _progFill, _progressBg;
        private Text _title, _meta, _score, _comboNum, _comboLabel, _acc, _time, _counts, _judgeText, _countText;
        private Image _missFlash, _progFillImg, _progressBgImg, _progressOutline;
        private RectTransform _tutRt;
        private Text _tutStep, _tutText;
        private bool _tutVisible;
        private CanvasGroup _comboGroup;
        private ChartData _chart;
        private float _judgeT = 9f, _countT = 9f, _missT = 9f, _scorePulse = 0f;
        private bool _visible;
        private Vector3 _comboBaseScale = Vector3.one;
        private int _lastScore = -1, _lastCombo = -1, _lastAcc = -999, _lastAccCombo = -1, _lastP = -1, _lastGr = -1, _lastGo = -1, _lastBa = -1, _lastMiss = -1;
        private int _lastTimeSec = -1, _lastProgKey = -1, _lastComboTier = -1;
        private string _lastCountsKey = "";

        public RectTransform Root => _root;
        public bool Visible => _visible;

        public void Build(Transform canvas)
        {
            _root = UiKit.Stretch(canvas, "HUD");
            _root.SetAsLastSibling();
            _root.gameObject.SetActive(false);

            // subtle dark gradient strip at the top keeps the HUD readable over the 3D scene
            var topShade = UiKit.TL(_root, "TopShade", 0, 0, 1920, 176);
            UiKit.AddImage(topShade, new Color(0.02f, 0.03f, 0.09f, 0.52f), false, false);

            // ---------- top-left: big time + song identity card ----------
            _time = UiKit.LabelTL(_root, "Time", "00:00 / 00:00", 34, 20, 480, 52, 40, Palette.Text, TextAnchor.MiddleLeft, FontStyle.Bold, false, ArtLib.FontNum);
            UiKit.AddShadow(_time, new Color(0, 0, 0, 0.45f), 0, -3);

            // song name card lives in the bottom-left corner (v3)
            var idPanel = UiKit.BL(_root, "SongIdentity", 32, 28, 430, 68);
            UiKit.Round(idPanel, new Color(0.027f, 0.047f, 0.133f, 0.55f), false);
            UiKit.AddOutline(idPanel, new Color(0.28f, 0.38f, 0.67f, 0.55f));
            var portrait = UiKit.TL(idPanel, "Portrait", 12, 8, 52, 52);
            UiKit.AddImage(portrait, Color.white, false, false, ArtLib.Spr("fish_portrait"));
            _title = UiKit.LabelTL(idPanel, "Title", "", 76, 4, 340, 32, 25, Palette.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
            _meta = UiKit.LabelTL(idPanel, "Meta", "", 77, 35, 340, 24, 17, Palette.Muted, TextAnchor.MiddleLeft);

            // ---------- top-right: SCORE card ----------
            var scorePanel = UiKit.TR(_root, "ScorePanel", 28, 16, 360, 98);
            UiKit.Round(scorePanel, new Color(0.027f, 0.047f, 0.133f, 0.72f), false);
            UiKit.AddOutline(scorePanel, new Color(0.28f, 0.38f, 0.67f, 0.7f));
            UiKit.LabelTR(scorePanel, "ScoreLbl", "S C O R E", 20, 8, 320, 22, 16, Palette.Muted, TextAnchor.MiddleRight, FontStyle.Normal, false, ArtLib.FontNum);
            _scoreRt = UiKit.TR(scorePanel, "ScoreValue", 20, 24, 320, 62);
            _score = UiKit.AddText(_scoreRt, "0", 50, Palette.Text, TextAnchor.MiddleRight, FontStyle.Bold, false, ArtLib.FontNum);
            UiKit.AddShadow(_score, new Color(0, 0, 0, 0.5f), 0, -3);

            // ACC + combo score + progress below the score card
            _acc = UiKit.LabelTR(_root, "Accuracy", "ACC 0.00%  ·  连击分 0", 36, 118, 340, 30, 22, Palette.Muted, TextAnchor.MiddleRight);
            _progressBg = UiKit.TR(_root, "ProgressBg", 34, 152, 340, 11);
            _progressBgImg = UiKit.Round(_progressBg, new Color(0.24f, 0.86f, 1f, 0.14f), false);
            _progressOutline = UiKit.AddOutline(_progressBg, new Color(0.24f, 0.86f, 1f, 0.55f));
            _progFill = UiKit.TL(_progressBg, "Fill", 2, 2, 0, 7);
            _progFill.anchorMin = new Vector2(0, 0.5f);
            _progFill.anchorMax = new Vector2(0, 0.5f);
            _progFill.pivot = new Vector2(0, 0.5f);
            _progFill.anchoredPosition = new Vector2(0, 0);
            _progFill.sizeDelta = new Vector2(0, 7);
            _progFillImg = _progFill.gameObject.AddComponent<Image>();
            _progFillImg.sprite = ArtLib.Rounded;
            _progFillImg.type = Image.Type.Sliced;
            _progFillImg.color = Palette.Cyan;
            _progFillImg.raycastTarget = false;

            UiKit.LabelBR(_root, "PauseHint", "ESC / P  暂停", 36, 70, 340, 24, 17, Palette.Dim, TextAnchor.MiddleRight);

            // ---------- top-centre: combo ----------
            _comboRt = UiKit.Rect(_root, "Combo", 0.5f, 1f, 0.5f, 1f, 0, -141, 320, 104);
            _comboGroup = _comboRt.gameObject.AddComponent<CanvasGroup>();
            _comboGroup.alpha = 0.42f;
            _comboNum = UiKit.LabelAt(_comboRt, "Num", "0", 0.5f, 1f, 0.5f, 1f, 0, 0, 320, 76, 70, Palette.Text, TextAnchor.MiddleCenter, FontStyle.Bold, false, ArtLib.FontNum);
            UiKit.AddShadow(_comboNum, new Color(0, 0, 0, 0.55f), 0, -4);
            _comboLabel = UiKit.LabelAt(_comboRt, "Lbl", "C O M B O", 0.5f, 1f, 0.5f, 1f, 0, -76, 300, 26, 18, Palette.Cyan, TextAnchor.MiddleCenter, FontStyle.Normal, false, ArtLib.FontNum);

            // ---------- bottom-right: judgement counters (includes BAD) ----------
            _counts = UiKit.LabelBR(_root, "Counters", "", 38, 32, 800, 34, 22, Palette.Muted, TextAnchor.MiddleRight);

            // ---------- big judgement pop ----------
            _judgeRt = UiKit.Center(_root, "Judgement", 0, 6, 900, 160);
            _judgeText = UiKit.LabelAt(_judgeRt, "Word", "PERFECT", 0.5f, 0.5f, 0.5f, 0.5f, 0, 0, 900, 100, 74, Palette.Gold, TextAnchor.MiddleCenter, FontStyle.Bold, false, ArtLib.FontNum);
            UiKit.AddShadow(_judgeText, new Color(0, 0, 0, 0.65f), 0, -4);
            var jg = _judgeRt.gameObject.AddComponent<CanvasGroup>();
            jg.alpha = 0f;

            // ---------- countdown ----------
            _countRt = UiKit.Center(_root, "Countdown", 0, 25, 1100, 330);
            _countText = UiKit.LabelAt(_countRt, "Word", "3", 0.5f, 0.5f, 0.5f, 0.5f, 0, 0, 1100, 320, 240, Palette.Text, TextAnchor.MiddleCenter, FontStyle.Bold, false, ArtLib.FontNum);
            UiKit.AddShadow(_countText, new Color(0, 0, 0, 0.7f), 0, -8);
            UiKit.AddTextOutline(_countText, new Color(0.05f, 0.09f, 0.25f, 0.9f), 2.5f);
            var cg = _countRt.gameObject.AddComponent<CanvasGroup>();
            cg.alpha = 0f;

            // subtle full-screen tint on miss / bad
            _missFlash = UiKit.Stretch(_root, "MissFlash").gameObject.AddComponent<Image>();
            _missFlash.color = new Color(1f, 0.16f, 0.28f, 0f);
            _missFlash.raycastTarget = false;
            _missFlash.transform.SetAsFirstSibling();
            topShade.SetAsFirstSibling();

            // ---------- tutorial subtitles (non-modal, gameplay keeps running) ----------
            _tutRt = UiKit.Rect(_root, "TutorialCaption", 0.5f, 0.5f, 0.5f, 0.5f, 0f, 0f, 1520f, 136f);
            UiKit.Round(_tutRt, new Color(0.015f, 0.028f, 0.08f, 0.93f), false);
            UiKit.AddOutline(_tutRt, new Color(0.26f, 0.78f, 1f, 0.8f));
            var tutBar = UiKit.TL(_tutRt, "Accent", 12f, 18f, 6f, 100f);
            UiKit.Round(tutBar, Palette.Cyan, false);
            _tutStep = UiKit.LabelTL(_tutRt, "Step", "", 30f, 10f, 1440f, 26f, 19f, Palette.Cyan, TextAnchor.MiddleLeft, FontStyle.Normal, false, ArtLib.FontNum);
            _tutText = UiKit.LabelTL(_tutRt, "Text", "", 30f, 38f, 1450f, 88f, 28f, Palette.Text, TextAnchor.MiddleLeft, FontStyle.Normal, true);
            _tutText.lineSpacing = 1.12f;
            _tutRt.gameObject.SetActive(false);
            _tutVisible = false;
        }

        public void Show(ChartData chart)
        {
            _chart = chart;
            _root.gameObject.SetActive(true);
            _visible = true;
            HideTutorialCaption();

            _lastScore = -1; _lastCombo = -1; _lastAcc = -999; _lastAccCombo = -1;
            _lastP = _lastGr = _lastGo = _lastBa = _lastMiss = -1;
            _lastTimeSec = -1; _lastProgKey = -1; _lastComboTier = -1; _lastCountsKey = "";
            _judgeT = 9f; _countT = 9f; _missT = 9f; _scorePulse = 0f;

            Color accent = GameConstants.Hex(chart.colorHex);
            _title.text = chart.title;
            _meta.text = chart.difficulty + "  ·  " + Mathf.RoundToInt(chart.bpm) + " BPM  ·  " + chart.subtitle;
            _progressBgImg.color = new Color(accent.r, accent.g, accent.b, 0.14f);
            if (_progressOutline != null) _progressOutline.color = new Color(accent.r, accent.g, accent.b, 0.55f);
            _progFillImg.color = accent;
            _comboLabel.color = accent;
            _judgeRt.GetComponent<CanvasGroup>().alpha = 0f;
            _countRt.GetComponent<CanvasGroup>().alpha = 0f;
            _missFlash.color = new Color(1f, 0.16f, 0.28f, 0f);
            _counts.text = "";
            _time.text = "00:00 / " + FormatTime(chart.lengthBeats * (60f / chart.bpm));
            _score.text = "0";
            _comboNum.text = "0";
            _comboGroup.alpha = 0.42f;
            _acc.text = "ACC 0.00%  ·  连击分 0";
            _acc.color = Palette.Muted;
            _progFill.sizeDelta = new Vector2(0f, 7f);
        }

        public void Hide()
        {
            _visible = false;
            _tutVisible = false;
            if (_root != null) _root.gameObject.SetActive(false);
        }

        /// <summary>In-run tutorial subtitle. Purely informational: no raycast target, never pauses the game.</summary>
        public void ShowTutorialCaption(string step, string text)
        {
            if (_tutRt == null) return;
            if (!_tutVisible)
            {
                _tutVisible = true;
                _tutRt.gameObject.SetActive(true);
            }
            _tutStep.text = step ?? "";
            _tutText.text = text ?? "";
        }

        public void HideTutorialCaption()
        {
            _tutVisible = false;
            if (_tutRt != null) _tutRt.gameObject.SetActive(false);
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
                int tier = r.Combo >= 25 ? 2 : (r.Combo >= 10 ? 1 : 0);
                if (tier != _lastComboTier)
                {
                    _lastComboTier = tier;
                    if (tier == 2) { _comboNum.color = Palette.Pink; _comboLabel.color = Palette.HotPink; }
                    else if (tier == 1) { _comboNum.color = Palette.Gold; _comboLabel.color = Palette.Gold; }
                    else { _comboNum.color = Palette.Text; _comboLabel.color = GameConstants.Hex(_chart.colorHex); }
                }
                _comboBaseScale = Vector3.one * (r.Combo > 0 ? 1.10f : 1f);
            }
            int accInt = Mathf.RoundToInt(r.AccuracyLive * 1000f);
            if (accInt != _lastAcc || r.MaxCombo != _lastAccCombo)
            {
                _lastAcc = accInt;
                _lastAccCombo = r.MaxCombo;
                int comboScore = Mathf.RoundToInt(50000f * r.MaxCombo / Mathf.Max(1, r.TotalNotes));
                _acc.text = "ACC " + (r.AccuracyLive * 100f).ToString("0.00") + "%  ·  连击分 " + comboScore.ToString("N0");
                _acc.color = r.AccuracyLive < 0.7f ? Palette.HotPink : Palette.Muted;
            }
            float prog = r.Progress;
            int progKey = Mathf.RoundToInt(prog * 1000f);
            if (progKey != _lastProgKey)
            {
                _lastProgKey = progKey;
                float full = _progressBg.rect.width - 4f;
                if (full < 10f) full = 336f;
                _progFill.sizeDelta = new Vector2(Mathf.Max(0f, full * Mathf.Clamp01(prog)), 7f);
            }
            float total = _chart.lengthBeats * (60f / _chart.bpm);
            float cur = Mathf.Clamp(r.Beat * (60f / _chart.bpm), 0, total);
            int tSec = Mathf.FloorToInt(cur * 10f);
            if (tSec != _lastTimeSec)
            {
                _lastTimeSec = tSec;
                _time.text = FormatTime(cur) + " / " + FormatTime(total);
            }
            if (_lastP != r.PerfectCount || _lastGr != r.GreatCount || _lastGo != r.GoodCount ||
                _lastBa != r.BadCount || _lastMiss != r.MissCount)
            {
                _lastP = r.PerfectCount; _lastGr = r.GreatCount; _lastGo = r.GoodCount; _lastBa = r.BadCount; _lastMiss = r.MissCount;
                _counts.text = "<color=#FFD35C>PERFECT " + r.PerfectCount + "</color>   <color=#3EDCFF>GREAT " + r.GreatCount +
                    "</color>   <color=#C9D6FF>GOOD " + r.GoodCount + "</color>   <color=#FFB86B>BAD " + r.BadCount +
                    "</color>   <color=#FF6D88>MISS " + r.MissCount + "</color>";
            }
        }

        private void ApplyJudgementWord(string text, Color color, int size)
        {
            _judgeT = 0f;
            _judgeText.text = text;
            _judgeText.color = color;
            _judgeText.fontSize = size;
        }

        public void ShowJudgement(Judgement j, int combo)
        {
            switch (j)
            {
                case Judgement.Perfect:
                    ApplyJudgementWord("PERFECT", Palette.Gold, 78); break;
                case Judgement.Great:
                    ApplyJudgementWord("GREAT", Palette.Cyan, 74); break;
                case Judgement.Good:
                    ApplyJudgementWord("GOOD", new Color(0.867f, 0.906f, 1f), 68); break;
                case Judgement.Bad:
                    ApplyJudgementWord("BAD", new Color(1f, 0.72f, 0.42f), 68);
                    _missT = 0f; break;
                default:
                    ApplyJudgementWord("MISS", new Color(1f, 0.43f, 0.53f), 68);
                    _missT = 0f; break;
            }
        }

        /// <summary>Dev-QA: verify the big judgement word has no subtitle child anymore.</summary>
        public string DevJudgementProbe()
        {
            if (_judgeText == null || _judgeRt == null) return "null";
            return "word=" + _judgeText.text + " subLabel=" + (_judgeRt.Find("Points") != null) +
                   " wordY=" + _judgeText.rectTransform.anchoredPosition.y.ToString("0.0") + " visible=" + (_judgeT < 0.56f) + " rgb=" +
                   Mathf.RoundToInt(_judgeText.color.r * 255f) + "," + Mathf.RoundToInt(_judgeText.color.g * 255f) + "," + Mathf.RoundToInt(_judgeText.color.b * 255f);
        }

        /// <summary>v35: HOLD start no longer prints a big HOLD word; clears the previous popup instead (tail still shows its verdict).</summary>
        public void ShowHold()
        {
            ClearJudgement();
        }

        public void ClearJudgement()
        {
            _judgeT = 9f;
            if (_judgeRt != null)
            {
                var jg = _judgeRt.GetComponent<CanvasGroup>();
                if (jg != null) jg.alpha = 0f;
            }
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
