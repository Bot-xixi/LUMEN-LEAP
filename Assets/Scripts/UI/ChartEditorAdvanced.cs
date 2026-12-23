using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;
using UnityEngine.UI;

namespace LumenLeap
{
    /// <summary>v40 editor productivity layer: selection transforms, stronger snapping, waveform/preview helpers,
    /// static validation and batch tile-effect tools.</summary>
    public partial class ChartEditorController
    {
        private class ChartClip
        {
            public float startBeat, endBeat;
            public int minLane, maxLane;
            public NoteData[] notes = new NoteData[0];
            public YellowData[] yellow = new YellowData[0];
            public HoldData[] holds = new HoldData[0];
            public PadData[] pads = new PadData[0];
            public SlideData[] slides = new SlideData[0];
            public TileEffectData[] tileFx = new TileEffectData[0];
            public StageEventData[] stageEvents = new StageEventData[0];
        }

        private bool _advOpen, _snapEnabled = true, _snapToPreviousNote, _previewLoopAB;
        private int _snapMode, _advEventKind, _advPreset;
        private float _advTargetBeat, _advShiftBeats, _advRepeatGap = 4f, _advEventValue = 1f, _advEventDuration;
        private int _advRepeatCount = 2;
        private string _advEventName = "aurora";
        private float _previewMetroVolume = 0.72f;
        private ChartClip _clipboard;
        private RectTransform _advPanel, _advCard1, _advCard2, _advCard3, _advCard4;
        private RawImage _advWave;
        private Texture2D _advWaveTexture;
        private string _advWaveSig = "";
        private Text _advLog, _advClipText, _advSnapText, _advMetroText, _advABText, _advEventInfo, _advWaveInfo, _advKindText, _advBatchInfo;
        private InputField _advTargetInput, _advShiftInput, _advRepeatInput, _advGapInput, _advValueInput, _advNameInput, _advDurInput;
        private InputField _advBpmInput;
        private float _advBpmValue = 120f;
        private Text _advBpmInfo;

        private static string Inv(float v) { return v.ToString("0.###", CultureInfo.InvariantCulture); }

        private RectTransform AdvCard(int x, int y, int w, int h, string title)
        {
            var card = UiKit.TL(_advPanel, "AdvCard", x, y, w, h);
            UiKit.Round(card, new Color(0.032f, 0.052f, 0.128f, 0.97f), true);
            UiKit.AddOutline(card, new Color(0.24f, 0.36f, 0.64f, 0.8f));
            Lbl(card, "Title", title, 12, 8, w - 24, 28, 20, Palette.Cyan, TextAnchor.MiddleLeft, FontStyle.Bold);
            return card;
        }

        private void BuildAdvancedPanel()
        {
            _previewMetroVolume = Mathf.Clamp01(PlayerPrefs.GetFloat("ll_editor_metro_vol", 0.72f));
            _advPanel = UiKit.TL(_root, "AdvancedPanel", 360, 112, 1120, 944);
            UiKit.Round(_advPanel, new Color(0.020f, 0.032f, 0.084f, 0.995f), true);
            UiKit.AddOutline(_advPanel, new Color(0.30f, 0.58f, 0.88f, 0.95f));
            Lbl(_advPanel, "AdvTitle", "高级编辑  ·  批量 / 吸附 / 波形 / 演出 / 验证", 18, 10, 880, 30, 24, Palette.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
            Btn(_advPanel, "AdvClose", "关闭 ✕", 980, 8, 118, 34, ToggleAdvancedPanel, BtnStyle.Ghost, 18);
            Lbl(_advPanel, "AdvHint", "v40 · 高级面板覆盖网格；先拖选区域再打开，或打开后改数值再应用。", 18, 40, 1000, 20, 14, Palette.Muted);

            // ---------- ① selection ops ----------
            _advCard1 = AdvCard(16, 62, 350, 480, "① 选区复制 / 平移 / 镜像 / 重复");
            _advClipText = Lbl(_advCard1, "ClipInfo", "", 12, 38, 326, 42, 13, Palette.Muted, TextAnchor.UpperLeft, FontStyle.Normal, true);
            Btn(_advCard1, "CopySel", "复制选区 Ctrl+C", 12, 86, 158, 38, CopySelectionToClipboard, BtnStyle.Secondary, 16);
            Btn(_advCard1, "PasteSel", "粘贴到目标拍 Ctrl+V", 176, 86, 162, 38, () => PasteClipboardAt(_advTargetBeat), BtnStyle.Secondary, 15);
            Lbl(_advCard1, "TargetLbl", "目标拍", 12, 136, 150, 20, 13, Palette.Muted);
            _advTargetInput = UiKit.MakeInput(_advCard1, "TargetBeat", 0, 1, 0, 1, 12, -158, 158, 32, "0", raw =>
            {
                float v; if (float.TryParse((raw ?? "").Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out v)) _advTargetBeat = Mathf.Clamp(v, 0f, _chart.lengthBeats);
            }, 17);
            Lbl(_advCard1, "ShiftLbl", "平移拍数（+后 / −前）", 178, 136, 164, 20, 13, Palette.Muted);
            _advShiftInput = UiKit.MakeInput(_advCard1, "ShiftBeats", 0, 1, 0, 1, 178, -158, 160, 32, "4", raw =>
            {
                float v; if (float.TryParse((raw ?? "").Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out v)) _advShiftBeats = v;
            }, 17);
            Lbl(_advCard1, "RepeatLbl", "重复次数 N", 12, 200, 150, 20, 13, Palette.Muted);
            _advRepeatInput = UiKit.MakeInput(_advCard1, "RepeatCount", 0, 1, 0, 1, 12, -222, 158, 32, "2", raw =>
            {
                int v; if (int.TryParse((raw ?? "").Trim(), out v)) _advRepeatCount = Mathf.Clamp(v, 1, 64);
            }, 17);
            Lbl(_advCard1, "GapLbl", "间隔拍", 178, 200, 164, 20, 13, Palette.Muted);
            _advGapInput = UiKit.MakeInput(_advCard1, "RepeatGap", 0, 1, 0, 1, 178, -222, 160, 32, "4", raw =>
            {
                float v; if (float.TryParse((raw ?? "").Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out v)) _advRepeatGap = Mathf.Max(0.125f, v);
            }, 17);
            Btn(_advCard1, "ShiftSel", "整体平移选区", 12, 262, 326, 40, ShiftSelectionByReported, BtnStyle.Secondary, 18);
            Btn(_advCard1, "RepeatSel", "按间隔追加重复 N 次", 12, 310, 326, 40, RepeatSelectionByReported, BtnStyle.Secondary, 18);
            Btn(_advCard1, "MirrorSel", "左右镜像选区（换色）", 12, 358, 326, 40, MirrorSelectionByReported, BtnStyle.Secondary, 18);
            Btn(_advCard1, "ClearSel", "删除选区（含黄符/动效/演出）", 12, 406, 326, 40, DeleteWholeSelectionForAdvanced, BtnStyle.Ghost, 16);
            Lbl(_advCard1, "CopyHint", "复制保留黄符缝位与全部事件；粘贴沿用轨道列范围。", 12, 450, 326, 22, 13, Palette.Dim);

            // ---------- ② snap + preview ----------
            _advCard2 = AdvCard(378, 62, 350, 480, "② 吸附 / 试听辅助");
            Btn(_advCard2, "Triplet", "三连音（每拍3）", 12, 44, 158, 36, () => SetNoteDivisions(6), BtnStyle.Secondary, 16);
            Btn(_advCard2, "Quintuplet", "五连音（每拍5）", 178, 44, 160, 36, () => SetNoteDivisions(10), BtnStyle.Secondary, 16);
            _advSnapText = Btn(_advCard2, "SnapCycle", "吸附：等分网格", 12, 88, 326, 36, CycleSnapMode, BtnStyle.Secondary, 16).transform.Find("Label").GetComponent<Text>();
            _advABText = Btn(_advCard2, "ABToggle", "A-B 循环：关", 12, 132, 326, 36, ToggleABLoop, BtnStyle.Secondary, 16).transform.Find("Label").GetComponent<Text>();
            Btn(_advCard2, "SetA", "A ← 当前拍", 12, 176, 158, 36, () => SetABPoint(true), BtnStyle.Ghost, 16);
            Btn(_advCard2, "SetB", "B ← 当前拍", 178, 176, 160, 36, () => SetABPoint(false), BtnStyle.Ghost, 16);
            Btn(_advCard2, "PlayBar", "▶ 自动试听当前小节（4拍循环）", 12, 220, 326, 40, PlayCurrentBar, BtnStyle.Cyan, 17);
            Lbl(_advCard2, "MetroLbl", "节拍器音量", 12, 268, 120, 32, 13, Palette.Muted);
            Btn(_advCard2, "MetroMinus", "−", 118, 264, 38, 32, () => AdjustMetroVolume(-0.1f), BtnStyle.Ghost, 20);
            _advMetroText = Lbl(_advCard2, "MetroValue", "72%", 160, 264, 120, 32, 16, Palette.Text, TextAnchor.MiddleCenter, FontStyle.Bold);
            Btn(_advCard2, "MetroPlus", "＋", 284, 264, 40, 32, () => AdjustMetroVolume(0.1f), BtnStyle.Ghost, 20);
            _advWaveInfo = Lbl(_advCard2, "WaveInfo", "", 12, 302, 326, 60, 13, Palette.Muted, TextAnchor.UpperLeft, FontStyle.Normal, true);
            Btn(_advCard2, "RefreshWave", "刷新波形 / 音频", 12, 372, 326, 34, RefreshAdvancedPanel, BtnStyle.Ghost, 15);
            Lbl(_advCard2, "SnapHint", "三连/五连=每2拍等分6/10；『上一音符』在同轨前一音符处吸附。\n临时关吸附后可按连续小数拍落点。", 12, 410, 326, 56, 13, Palette.Dim, TextAnchor.UpperLeft, FontStyle.Normal, true);

            // ---------- ③ events + waveform ----------
            _advCard3 = AdvCard(740, 62, 364, 720, "③ 时间轴演出 / 波形");
            Lbl(_advCard3, "KindLbl", "事件类型（点击切换）", 12, 42, 200, 20, 13, Palette.Muted);
            _advKindText = Btn(_advCard3, "KindCycle", "亮度", 12, 62, 150, 34, CycleStageEventKind, BtnStyle.Secondary, 17).transform.Find("Label").GetComponent<Text>();
            _advValueInput = UiKit.MakeInput(_advCard3, "EventValue", 0, 1, 0, 1, 176, -62, 78, 34, "1.0", raw =>
            {
                float v; if (float.TryParse((raw ?? "").Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out v)) _advEventValue = v;
            }, 16);
            _advNameInput = UiKit.MakeInput(_advCard3, "EventName", 0, 1, 0, 1, 264, -62, 86, 34, "aurora", raw => _advEventName = (raw ?? "").Trim(), 15);
            Lbl(_advCard3, "ValueLbl", "数值(亮度0.25–2.2)", 176, 42, 174, 20, 13, Palette.Muted);
            _advDurInput = UiKit.MakeInput(_advCard3, "EventDur", 0, 1, 0, 1, 12, -122, 150, 32, "0", raw =>
            {
                float v; if (float.TryParse((raw ?? "").Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out v)) _advEventDuration = Mathf.Clamp(v, 0f, 64f);
            }, 16);
            Lbl(_advCard3, "DurLbl", "持续拍（0=立即切换）", 12, 102, 200, 20, 13, Palette.Muted);
            Btn(_advCard3, "AddEvent", "在定位拍添加事件", 176, 122, 174, 32, AddStageEvent, BtnStyle.Primary, 15);
            Btn(_advCard3, "PresetEvent", "填预设名", 12, 164, 150, 32, CycleStagePreset, BtnStyle.Ghost, 15);
            Btn(_advCard3, "DelEvent", "删最后一个", 176, 164, 174, 32, DeleteLastStageEvent, BtnStyle.Ghost, 15);
            _advEventInfo = Lbl(_advCard3, "EventList", "", 12, 204, 340, 150, 13, Palette.Muted, TextAnchor.UpperLeft, FontStyle.Normal, true);
            _advWave = UiKit.TL(_advCard3, "WaveImage", 12, 382, 340, 62).gameObject.AddComponent<RawImage>();
            _advWave.color = Color.white;
            _advWave.raycastTarget = false;
            Lbl(_advCard3, "WaveCaption", "音频波形 · 竖线=拍点（金=每4拍重音）· 粉点=能量峰", 12, 448, 340, 22, 12, Palette.Dim);
            Lbl(_advCard3, "EventHint", "亮度：曝光倍率｜背景：aurora / sunset / ice / void｜地砖：gold / cyan / rose / violet。\n事件按拍点生效，持续拍字段已保存供后续变速使用。", 12, 478, 340, 86, 13, Palette.Dim, TextAnchor.UpperLeft, FontStyle.Normal, true);

            // ---------- validator + batch tile FX ----------
            _advCard4 = AdvCard(16, 552, 712, 372, "④ 谱面验证器  /  ⑤ 批量地砖动效");
            Btn(_advCard4, "ValidateBtn", "静态检查谱面（行号列表）", 12, 42, 248, 36, RunStaticValidator, BtnStyle.Primary, 17);
            Lbl(_advCard4, "ValidatorHint", "检查：同格重叠 / HOLD 穿空 / 跳板落点无砖 / 越界拍 / 过密连续双押", 270, 46, 430, 24, 13, Palette.Dim);
            _advLog = Lbl(_advCard4, "ValidatorLog", "点击「静态检查谱面」查看带网格行号的结果。", 12, 82, 688, 140, 14, Palette.Muted, TextAnchor.UpperLeft, FontStyle.Normal, true);
            UiKit.Separator(_advCard4, 12, 228, 688, new Color(0.26f, 0.36f, 0.62f, 0.4f));
            Lbl(_advCard4, "BatchTitle", "批量地砖动效（先在网格拖选目标区，源动效来自右栏当前选中的地砖）", 12, 234, 688, 22, 15, Palette.H("#5AD8C8"), TextAnchor.MiddleLeft, FontStyle.Bold);
            Btn(_advCard4, "BatchCopy", "复制当前动效→选区", 12, 262, 166, 36, CopyTileFxToSelection, BtnStyle.Secondary, 15);
            Btn(_advCard4, "BatchJitter", "随机偏移", 186, 262, 130, 36, RandomizeSelectedTileFx, BtnStyle.Secondary, 15);
            Btn(_advCard4, "BatchReverse", "整段倒放", 324, 262, 130, 36, ReverseSelectedTileFx, BtnStyle.Secondary, 15);
            Btn(_advCard4, "BatchClear", "清除选区动效", 462, 262, 238, 36, ClearSelectedTileFxBatch, BtnStyle.Ghost, 15);
            _advBatchInfo = Lbl(_advCard4, "BatchInfo", "批量动效只作用于已启用地砖的格子；随机偏移会轻微抖动 XYZ 与速度。", 12, 304, 688, 50, 13, Palette.Muted, TextAnchor.UpperLeft, FontStyle.Normal, true);

            _advCard4.name = "AdvCardTools";
            var bpmCard = AdvCard(740, 788, 364, 136, "⑥ 分段 BPM（当前定位拍）");
            _advBpmInfo = Lbl(bpmCard, "BpmInfo", "", 12, 36, 340, 28, 13, Palette.Muted, TextAnchor.MiddleLeft, FontStyle.Normal, true);
            _advBpmInput = UiKit.MakeInput(bpmCard, "AdvBpmInput", 0, 1, 0, 1, 12, -70, 104, 32, "120", raw =>
            {
                float v; if (float.TryParse((raw ?? "").Trim().Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out v)) _advBpmValue = Mathf.Clamp(v, 40f, 300f);
            }, 17);
            Btn(bpmCard, "AdvBpmSet", "设为段落 BPM", 122, 70, 136, 32, SetTempoAtPlayhead, BtnStyle.Primary, 15);
            Btn(bpmCard, "AdvBpmDel", "删除此处", 264, 70, 88, 32, DeleteTempoAtPlayhead, BtnStyle.Ghost, 14);
            Lbl(bpmCard, "BpmHint", "第 0 拍修改基础 BPM；其它拍写入变速点。", 12, 108, 340, 20, 12, Palette.Dim);

            _advPanel.gameObject.SetActive(false);
            UpdateAdvTexts();
        }

        private void ToggleAdvancedPanel()
        {
            _advOpen = !_advOpen;
            _advPanel.gameObject.SetActive(_advOpen);
            if (_advOpen)
            {
                _advTargetBeat = Mathf.Round(_playheadBeat);
                if (_advTargetInput != null) _advTargetInput.SetTextWithoutNotify(_advTargetBeat.ToString("0.###", CultureInfo.InvariantCulture));
                _advBpmValue = Mathf.Clamp(_chart.TempoAtBeat(_playheadBeat), 40f, 300f);
                if (_advBpmInput != null) _advBpmInput.SetTextWithoutNotify(Mathf.RoundToInt(_advBpmValue).ToString(CultureInfo.InvariantCulture));
                RefreshAdvancedPanel();
            }
            else
            {
                RedrawGrid();
            }
        }

        private string SelectionSummary()
        {
            if (!_hasCellSelection) return "当前没有选区：在网格上拖选一块矩形（行 × 轨）。";
            float b0 = _chart.BeatOfRow(_selMinRow), b1 = _chart.BeatOfRow(_selMaxRow + 1);
            return "选区：第 " + (_selMinRow + 1) + "–" + (_selMaxRow + 1) + " 行 · 轨 " + (_selMinLane + 1) + "–" + (_selMaxLane + 1) + " · 拍 " + b0.ToString("0.###") + "–" + b1.ToString("0.###") + (_clipboard != null ? "  |  剪贴板 " + ClipCount(_clipboard) + " 物件" : "");
        }

        private static int ClipCount(ChartClip c)
        {
            return c.notes.Length + c.yellow.Length + c.holds.Length + c.pads.Length + c.slides.Length + c.tileFx.Length + c.stageEvents.Length;
        }

        private void UpdateAdvTexts()
        {
            if (_advClipText != null) _advClipText.text = SelectionSummary();
            if (_advBpmInfo != null) _advBpmInfo.text = "定位 " + _playheadBeat.ToString("0.###") + " 拍 · 当前 " + _chart.TempoAtBeat(_playheadBeat).ToString("0.#") + " BPM · 共 " + (_chart.BpmChangeCount + 1) + " 个速度段";
            if (_advSnapText != null) _advSnapText.text = "吸附模式：" + (_snapMode == 0 ? "等分网格" : _snapMode == 1 ? "上一音符" : "关闭（自由拍）") + "（点击切换）";
            if (_advABText != null) _advABText.text = "A-B 循环：" + (_previewLoopAB ? "开" : "关") + "  A " + _chart.previewStartSec.ToString("0.00") + "s / B " + _chart.previewEndSec.ToString("0.00") + "s";
            if (_advMetroText != null) _advMetroText.text = Mathf.RoundToInt(_previewMetroVolume * 100f) + "%";
            if (_advKindText != null) _advKindText.text = new[] { "亮度", "背景", "地砖颜色" }[Mathf.Clamp(_advEventKind, 0, 2)];
            if (_advEventInfo != null)
            {
                var sb = new StringBuilder();
                sb.Append("演出事件 ").Append(_chart.stageEvents != null ? _chart.stageEvents.Length : 0).Append(" 个：");
                if (_chart.stageEvents != null) for (int i = 0; i < _chart.stageEvents.Length && i < 7; i++)
                {
                    var e = _chart.stageEvents[i]; if (e == null) continue;
                    sb.Append("\n").Append(e.beat.ToString("0.###")).Append(" 拍 · ").Append(e.kind).Append(" · ").Append(e.value.ToString("0.00")).Append(" · ").Append(string.IsNullOrEmpty(e.text) ? "—" : e.text);
                }
                _advEventInfo.text = sb.ToString();
            }
        }

        private void RefreshAdvancedPanel()
        {
            UpdateAdvTexts();
            EnsureAdvWaveform();
        }

        // ================================================================== selection transforms
        private ChartClip CaptureSelection()
        {
            if (!_hasCellSelection) return null;
            int r0 = _selMinRow, r1 = _selMaxRow, l0 = _selMinLane, l1 = _selMaxLane;
            float b0 = _chart.BeatOfRow(r0), b1 = _chart.BeatOfRow(r1 + 1);
            float minX = (l0 - ChartData.CenterLane) * ChartData.LaneWidth - 1.0f;
            float maxX = (l1 - ChartData.CenterLane) * ChartData.LaneWidth + 1.0f;
            var clip = new ChartClip { startBeat = b0, endBeat = b1, minLane = l0, maxLane = l1 };
            var notes = new List<NoteData>(); var yellows = new List<YellowData>(); var holds = new List<HoldData>(); var pads = new List<PadData>();
            var slides = new List<SlideData>(); var fxs = new List<TileEffectData>(); var evs = new List<StageEventData>();
            float pe = 0.0001f;
            if (_chart.notes != null) foreach (var n in _chart.notes)
                if (n != null && n.lane >= l0 && n.lane <= l1 && n.beat >= b0 - pe && n.beat < b1 - pe)
                    notes.Add(new NoteData { beat = n.beat, lane = n.lane, color = n.color, height = n.height });
            if (_chart.yellowNotes != null) foreach (var y in _chart.yellowNotes)
                if (y != null && y.x >= minX - pe && y.x <= maxX + pe && y.beat >= b0 - pe && y.beat < b1 - pe)
                    yellows.Add(new YellowData { beat = y.beat, x = y.x, height = y.height });
            if (_chart.holds != null) foreach (var h in _chart.holds)
                if (h != null && h.lane >= l0 && h.lane <= l1 && h.beat >= b0 - pe && h.beat < b1 - pe)
                    holds.Add(new HoldData { beat = h.beat, lane = h.lane, color = h.color, lengthBeats = h.lengthBeats, height = h.height });
            if (_chart.pads != null) foreach (var p in _chart.pads)
                if (p != null && p.lane >= l0 && p.lane <= l1 && p.beat >= b0 - pe && p.beat < b1 - pe)
                    pads.Add(new PadData { beat = p.beat, lane = p.lane, airBeats = p.airBeats });
            if (_chart.slides != null) foreach (var s in _chart.slides)
                if (s != null && s.row >= r0 && s.row <= r1 && ((s.fromLane >= l0 && s.fromLane <= l1) || (s.toLane >= l0 && s.toLane <= l1)))
                    slides.Add(new SlideData { row = s.row, fromLane = s.fromLane, toLane = s.toLane, startBeat = s.startBeat, endBeat = s.endBeat });
            if (_chart.tileEffects != null) foreach (var e in _chart.tileEffects)
                if (e != null && e.row >= r0 && e.row <= r1 && e.lane >= l0 && e.lane <= l1) fxs.Add(CloneFx(e));
            if (_chart.stageEvents != null) foreach (var e in _chart.stageEvents)
                if (e != null && e.beat >= b0 - pe && e.beat < b1 - pe) evs.Add(new StageEventData { beat = e.beat, kind = e.kind, value = e.value, text = e.text, durationBeats = e.durationBeats });
            clip.notes = notes.ToArray(); clip.yellow = yellows.ToArray(); clip.holds = holds.ToArray(); clip.pads = pads.ToArray();
            clip.slides = slides.ToArray(); clip.tileFx = fxs.ToArray(); clip.stageEvents = evs.ToArray();
            return clip;
        }

        private static TileEffectData CloneFx(TileEffectData e)
        {
            return new TileEffectData { row = e.row, lane = e.lane, kind = e.kind, startBeat = e.startBeat, endBeat = e.endBeat,
                startX = e.startX, startY = e.startY, startZ = e.startZ, endX = e.endX, endY = e.endY, endZ = e.endZ,
                speed = e.speed, direction = e.direction, posture = e.posture, loop = e.loop, easing = e.easing };
        }

        private void CopySelectionToClipboard()
        {
            var c = CaptureSelection();
            if (c == null) { SetStatus("先拖选一段拍子再复制。", Palette.Gold); return; }
            _clipboard = c;
            SetStatus("已复制选区：" + ClipCount(c) + " 个物件 · 拍 " + c.startBeat.ToString("0.###") + "–" + c.endBeat.ToString("0.###") + "。", Palette.Cyan);
            UpdateAdvTexts();
        }

        private static T[] Merge<T>(T[] old, IEnumerable<T> more)
        {
            var list = new List<T>(old ?? new T[0]); list.AddRange(more); return list.ToArray();
        }

        private int ApplyClip(ChartClip c, float delta, bool isMirror = false)
        {
            float len = _chart.lengthBeats; int added = 0;
            if (c.notes.Length > 0)
            {
                var l = new List<NoteData>(_chart.notes ?? new NoteData[0]);
                foreach (var n in c.notes) { float b = n.beat + delta; if (b < -0.0001f || b > len + 0.0001f) continue; EnsureLaneActive(n.lane); if (n.height < 1.9f && !_chart.IsAirBeat(b)) EnsureTileSolid(_chart.RowOfBeat(b), n.lane); l.Add(new NoteData { beat = b, lane = n.lane, color = n.color, height = n.height }); added++; }
                _chart.notes = l.ToArray();
            }
            if (c.yellow.Length > 0)
            {
                var l = new List<YellowData>(_chart.yellowNotes ?? new YellowData[0]);
                foreach (var y in c.yellow)
                {
                    float b = y.beat + delta; if (b < -0.0001f || b > len + 0.0001f) continue;
                    int lane = Mathf.Clamp(Mathf.RoundToInt(y.x / ChartData.LaneWidth + ChartData.CenterLane), 0, ChartData.MaxLanes - 1);
                    EnsureLaneActive(lane);
                    if (!_chart.IsAirBeat(b)) EnsureTileSolid(_chart.RowOfBeat(b), lane);
                    l.Add(new YellowData { beat = b, x = y.x, height = y.height }); added++;
                }
                _chart.yellowNotes = l.ToArray();
            }
            if (c.holds.Length > 0)
            {
                var l = new List<HoldData>(_chart.holds ?? new HoldData[0]);
                foreach (var h in c.holds)
                {
                    float b = h.beat + delta; if (b < -0.0001f || b + h.lengthBeats > len + 0.0001f) continue;
                    EnsureLaneActive(h.lane);
                    int hr0 = _chart.RowOfBeat(b), hr1 = _chart.RowOfBeat(b + h.lengthBeats - 0.0001f);
                    for (int hr = hr0; hr <= hr1; hr++) EnsureTileSolid(hr, h.lane);
                    l.Add(new HoldData { beat = b, lane = h.lane, color = h.color, lengthBeats = h.lengthBeats, height = h.height }); added++;
                }
                _chart.holds = l.ToArray();
            }
            if (c.pads.Length > 0)
            {
                var l = new List<PadData>(_chart.pads ?? new PadData[0]);
                foreach (var p in c.pads)
                {
                    float b = p.beat + delta; if (b < -0.0001f || b > len + 0.0001f) continue;
                    EnsureLaneActive(p.lane); EnsureTileSolid(_chart.RowOfBeat(b), p.lane);
                    EnsureTileSolid(_chart.RowOfBeat(b + _chart.PadAirBeats(p)), p.lane);
                    l.Add(new PadData { beat = b, lane = p.lane, airBeats = p.airBeats }); added++;
                }
                _chart.pads = l.ToArray();
            }
            if (c.slides.Length > 0)
            {
                var l = new List<SlideData>(_chart.slides ?? new SlideData[0]);
                foreach (var s in c.slides) { float a = s.startBeat + delta, b = s.endBeat + delta; if (a < -0.0001f || b > len + 0.0001f) continue; EnsureLaneActive(s.fromLane); EnsureLaneActive(s.toLane); EnsureTileSolid(s.row, s.fromLane); EnsureTileSolid(s.row, s.toLane); l.Add(new SlideData { row = s.row, fromLane = s.fromLane, toLane = s.toLane, startBeat = a, endBeat = b }); added++; }
                _chart.slides = l.ToArray();
            }
            if (c.tileFx.Length > 0)
            {
                var l = new List<TileEffectData>(_chart.tileEffects ?? new TileEffectData[0]);
                foreach (var e in c.tileFx) { var q = CloneFx(e); q.startBeat += delta; q.endBeat += delta; if (q.startBeat < -0.0001f || q.endBeat > len + 0.0001f) continue; EnsureLaneActive(q.lane); EnsureTileSolid(q.row, q.lane); l.Add(q); added++; }
                _chart.tileEffects = l.ToArray();
            }
            if (c.stageEvents.Length > 0)
            {
                var l = new List<StageEventData>(_chart.stageEvents ?? new StageEventData[0]);
                foreach (var e in c.stageEvents) { float b = e.beat + delta; if (b < -0.0001f || b > len + 0.0001f) continue; l.Add(new StageEventData { beat = b, kind = e.kind, value = e.value, text = e.text, durationBeats = e.durationBeats }); added++; }
                _chart.stageEvents = l.ToArray();
            }
            return added;
        }

        private void EraseSelectionGeometry(int r0, int r1, int l0, int l1)
        {
            float b0 = _chart.BeatOfRow(r0), b1 = _chart.BeatOfRow(r1 + 1); float pe = 0.0001f;
            float minX = (l0 - ChartData.CenterLane) * ChartData.LaneWidth - 1.0f;
            float maxX = (l1 - ChartData.CenterLane) * ChartData.LaneWidth + 1.0f;
            if (_chart.notes != null) _chart.notes = new List<NoteData>(_chart.notes).FindAll(n => !(n != null && n.lane >= l0 && n.lane <= l1 && n.beat >= b0 - pe && n.beat < b1 - pe)).ToArray();
            if (_chart.yellowNotes != null) _chart.yellowNotes = new List<YellowData>(_chart.yellowNotes).FindAll(y => !(y != null && y.x >= minX - pe && y.x <= maxX + pe && y.beat >= b0 - pe && y.beat < b1 - pe)).ToArray();
            if (_chart.holds != null) _chart.holds = new List<HoldData>(_chart.holds).FindAll(h => !(h != null && h.lane >= l0 && h.lane <= l1 && h.beat >= b0 - pe && h.beat < b1 - pe)).ToArray();
            if (_chart.pads != null) _chart.pads = new List<PadData>(_chart.pads).FindAll(p => !(p != null && p.lane >= l0 && p.lane <= l1 && p.beat >= b0 - pe && p.beat < b1 - pe)).ToArray();
            if (_chart.slides != null) _chart.slides = new List<SlideData>(_chart.slides).FindAll(s => !(s != null && s.row >= r0 && s.row <= r1 && ((s.fromLane >= l0 && s.fromLane <= l1) || (s.toLane >= l0 && s.toLane <= l1)))).ToArray();
            if (_chart.tileEffects != null) _chart.tileEffects = new List<TileEffectData>(_chart.tileEffects).FindAll(e => !(e != null && e.row >= r0 && e.row <= r1 && e.lane >= l0 && e.lane <= l1)).ToArray();
            if (_chart.stageEvents != null) _chart.stageEvents = new List<StageEventData>(_chart.stageEvents).FindAll(e => !(e != null && e.beat >= b0 - pe && e.beat < b1 - pe)).ToArray();
        }

        private void PasteClipboardAt(float targetBeat)
        {
            if (_clipboard == null) { SetStatus("剪贴板为空：先拖选并复制。", Palette.Gold); return; }
            float delta = targetBeat - _clipboard.startBeat;
            PushUndo(); int added = ApplyClip(_clipboard, delta);
            if (added == 0) { PopUndoIfUnchanged(); SetStatus("粘贴超出曲长，没有可加入的物件。", Palette.Red); return; }
            _isDirty = true;
            AfterChartEdited("已粘贴 " + added + " 个物件到第 " + targetBeat.ToString("0.###") + " 拍（原选区起拍）。", Palette.Cyan);
        }

        private void ShiftSelectionByReported() { ShiftSelectionBy(_advShiftBeats); }
        private void ShiftSelectionBy(float delta)
        {
            if (!_hasCellSelection) { SetStatus("先拖选一段拍子再平移。", Palette.Gold); return; }
            var c = CaptureSelection();
            if (c.startBeat + delta < -0.0001f || c.endBeat + delta > _chart.lengthBeats + 0.0001f)
            { SetStatus("平移超出曲长（选区拍 " + c.startBeat.ToString("0.###") + "–" + c.endBeat.ToString("0.###") + "，位移 " + delta.ToString("0.###") + "）。", Palette.Red); return; }
            if (!CanApplyWholeClip(c, delta))
            { SetStatus("平移后至少一个长条、平移砖或地砖动效会超出曲长；本次未修改谱面。", Palette.Red); return; }
            int r0 = _selMinRow, r1 = _selMaxRow, l0 = _selMinLane, l1 = _selMaxLane;
            PushUndo(); EraseSelectionGeometry(r0, r1, l0, l1); int added = ApplyClip(c, delta);
            _isDirty = true; ClearCellSelection();
            AfterChartEdited("选区已整体平移 " + (delta >= 0 ? "+" : "") + delta.ToString("0.###") + " 拍，移动 " + added + " 个物件。", Palette.Cyan);
        }

        private bool CanApplyWholeClip(ChartClip c, float delta)
        {
            float len = _chart.lengthBeats;
            foreach (var n in c.notes) { float b = n.beat + delta; if (b < -0.0001f || b > len + 0.0001f) return false; }
            foreach (var y in c.yellow) { float b = y.beat + delta; if (b < -0.0001f || b > len + 0.0001f) return false; }
            foreach (var h in c.holds) { float b = h.beat + delta; if (b < -0.0001f || b + h.lengthBeats > len + 0.0001f) return false; }
            foreach (var p in c.pads) { float b = p.beat + delta; if (b < -0.0001f || b > len + 0.0001f) return false; }
            foreach (var s in c.slides) { float a = s.startBeat + delta, b = s.endBeat + delta; if (a < -0.0001f || b > len + 0.0001f) return false; }
            foreach (var e in c.tileFx) { float a = e.startBeat + delta, b = e.endBeat + delta; if (a < -0.0001f || b > len + 0.0001f) return false; }
            foreach (var e in c.stageEvents) { float b = e.beat + delta; if (b < -0.0001f || b > len + 0.0001f) return false; }
            return true;
        }

        private void SetTempoAtPlayhead()
        {
            StopPreview(false, false);
            float beat = Mathf.Round(_playheadBeat * 1000f) / 1000f;
            float bpm = Mathf.Clamp(Mathf.Round(_advBpmValue), 40f, 300f);
            float oldDuration = _chart.PreviewDurationSec;
            bool previewWasFull = _chart.previewStartSec <= 0.001f && Mathf.Abs(_chart.previewEndSec - oldDuration) <= 0.15f;
            PushUndo();
            if (beat <= 0.0005f)
            {
                _chart.bpm = bpm; _chart.sourceBpm = bpm;
            }
            else
            {
                var list = new List<BpmChangeData>(_chart.bpmChanges ?? new BpmChangeData[0]);
                var hit = list.Find(c => c != null && Mathf.Abs(c.beat - beat) < 0.0005f);
                if (hit != null) hit.bpm = bpm;
                else list.Add(new BpmChangeData { beat = beat, bpm = bpm });
                _chart.bpmChanges = list.ToArray();
                _chart.NormalizeBpmChanges();
            }
            if (!string.IsNullOrEmpty(_chart.audioName))
            {
                var clip = _app.Audio.Clip(_chart.audioName);
                if (clip != null && clip.length > 0.05f)
                {
                    float step = _chart.rowStepBeats;
                    float newLen = Mathf.Round(_chart.BeatAtSeconds(clip.length) / step) * step;
                    float authored = HighestAuthoredBeat();
                    if (authored > 0f) newLen = Mathf.Max(newLen, Mathf.Ceil((authored + step * 4f) / step) * step);
                    _chart.lengthBeats = Mathf.Max(step * 4f, newLen);
                }
            }
            if (previewWasFull) _chart.previewEndSec = _chart.PreviewDurationSec;
            _chart.NormalizePreviewRange(); _chart.EnsureRowBuffer();
            _isDirty = true; _playheadBeat = Mathf.Clamp(_playheadBeat, 0f, MaxPlayheadBeat);
            RefreshHeaderFields(); SnapScrollToPlayhead(); RedrawGrid(); UpdatePlayheadVisual(); UpdatePositionInfo(); RefreshAdvancedPanel();
            SetStatus("已在第 " + beat.ToString("0.###") + " 拍设置 " + bpm.ToString("0") + " BPM；全曲现为 " + (_chart.BpmChangeCount + 1) + " 个速度段。", Palette.Cyan);
        }

        private void DeleteTempoAtPlayhead()
        {
            float beat = Mathf.Round(_playheadBeat * 1000f) / 1000f;
            if (beat <= 0.0005f) { SetStatus("第 0 拍是基础 BPM，用顶部 −/+ 修改，不能删除。", Palette.Gold); return; }
            int removed = (_chart.bpmChanges != null ? _chart.bpmChanges.Length : 0) -
                          new List<BpmChangeData>(_chart.bpmChanges ?? new BpmChangeData[0]).FindAll(c => c == null || Mathf.Abs(c.beat - beat) >= 0.0005f).Count;
            if (removed <= 0) { SetStatus("当前定位拍没有可删除的变速点。", Palette.Muted); return; }
            var old = _chart.PreviewDurationSec;
            bool previewWasFull = _chart.previewStartSec <= 0.001f && Mathf.Abs(_chart.previewEndSec - old) <= 0.15f;
            PushUndo();
            var list = new List<BpmChangeData>(_chart.bpmChanges);
            list.RemoveAll(c => c != null && Mathf.Abs(c.beat - beat) < 0.0005f);
            _chart.bpmChanges = list.ToArray(); _chart.NormalizeBpmChanges();
            if (!string.IsNullOrEmpty(_chart.audioName))
            {
                var clip = _app.Audio.Clip(_chart.audioName);
                if (clip != null && clip.length > 0.05f)
                {
                    float step = _chart.rowStepBeats;
                    float newLen = Mathf.Round(_chart.BeatAtSeconds(clip.length) / step) * step;
                    float authored = HighestAuthoredBeat();
                    if (authored > 0f) newLen = Mathf.Max(newLen, Mathf.Ceil((authored + step * 4f) / step) * step);
                    _chart.lengthBeats = Mathf.Max(step * 4f, newLen); _chart.EnsureRowBuffer();
                }
            }
            if (previewWasFull) _chart.previewEndSec = _chart.PreviewDurationSec;
            _chart.NormalizePreviewRange(); _isDirty = true;
            RefreshHeaderFields(); RedrawGrid(); UpdateAdvTexts(); RefreshAdvancedPanel();
            SetStatus("已删除第 " + beat.ToString("0.###") + " 拍的变速点。", Palette.Muted);
        }

        private void RepeatSelectionByReported() { RepeatSelection(_advRepeatGap, _advRepeatCount); }
        private void RepeatSelection(float gap, int count)
        {
            if (!_hasCellSelection) { SetStatus("先拖选一段拍子再重复。", Palette.Gold); return; }
            var src = CaptureSelection();
            if (count < 1 || count > 64 || gap < 0.125f) { SetStatus("重复次数需 1–64，间隔拍至少 0.125。", Palette.Red); return; }
            PushUndo(); int total = 0;
            for (int k = 1; k <= count; k++) total += ApplyClip(src, gap * k);
            if (total == 0) { PopUndoIfUnchanged(); SetStatus("重复后超出曲长，没有新增内容。", Palette.Red); return; }
            _isDirty = true;
            AfterChartEdited("选区已按间隔 " + gap.ToString("0.###") + " 拍重复 " + count + " 次（共新增 " + total + " 个物件）。", Palette.Cyan);
        }

        private void MirrorSelectionByReported()
        {
            if (!_hasCellSelection) { SetStatus("先拖选一段拍子再镜像。", Palette.Gold); return; }
            var c = CaptureSelection();
            int r0 = _selMinRow, r1 = _selMaxRow, l0 = _selMinLane, l1 = _selMaxLane;
            foreach (var n in c.notes) { n.lane = 10 - n.lane; n.color = 1 - n.color; }
            foreach (var y in c.yellow) y.x = -y.x;
            foreach (var h in c.holds) { h.lane = 10 - h.lane; h.color = 1 - h.color; }
            foreach (var p in c.pads) p.lane = 10 - p.lane;
            foreach (var s in c.slides) { s.fromLane = 10 - s.fromLane; s.toLane = 10 - s.toLane; }
            foreach (var e in c.tileFx) { e.lane = 10 - e.lane; e.startX = -e.startX; e.endX = -e.endX; }
            PushUndo(); EraseSelectionGeometry(r0, r1, l0, l1); int added = ApplyClip(c, 0f);
            _isDirty = true; ClearCellSelection();
            AfterChartEdited("选区已左右镜像（轨道 11−n，蓝红互换），共 " + added + " 个物件。", Palette.Cyan);
        }

        private void DeleteWholeSelectionForAdvanced()
        {
            if (!_hasCellSelection) { SetStatus("先拖选一段拍子再删除。", Palette.Gold); return; }
            int r0 = _selMinRow, r1 = _selMaxRow, l0 = _selMinLane, l1 = _selMaxLane;
            PushUndo(); EraseSelectionGeometry(r0, r1, l0, l1); _isDirty = true;
            AfterChartEdited("已删除选区内的光块、黄符、长条、跳板、平移砖、地砖动效与演出事件。", Palette.Muted);
        }

        // ================================================================== snap / preview helpers
        private void CycleSnapMode()
        {
            _snapMode = (_snapMode + 1) % 3;
            _snapEnabled = _snapMode != 2;
            _snapToPreviousNote = _snapMode == 1;
            UpdateAdvTexts();
            RefreshPointerHover();
            SetStatus("音符吸附：" + (_snapMode == 0 ? "等分网格" : _snapMode == 1 ? "吸附到同轨前一音符" : "临时关闭（自由拍）") + "。", Palette.Cyan);
        }

        private void AdjustMetroVolume(float delta)
        {
            _previewMetroVolume = Mathf.Clamp01(Mathf.Round((_previewMetroVolume + delta) * 10f) / 10f);
            PlayerPrefs.SetFloat("ll_editor_metro_vol", _previewMetroVolume);
            if (_previewing && _previewUseMetro && _previewAudio != null) _previewAudio.volume = Mathf.Clamp01(_app.Settings.sfx) * _previewMetroVolume;
            UpdateAdvTexts();
        }

        private void ToggleABLoop()
        {
            _previewLoopAB = !_previewLoopAB;
            UpdateAdvTexts();
            SetStatus(_previewLoopAB ? "A-B 循环已开启：试听到达 B 秒会跳回 A 秒。" : "A-B 循环已关闭。", Palette.Cyan);
        }

        private float ABStartBeat => Mathf.Max(0f, _chart.BeatAtSeconds(_chart.previewStartSec - _chart.musicOffsetMs * 0.001f));
        private float ABEndBeat => Mathf.Clamp(_chart.BeatAtSeconds(_chart.previewEndSec - _chart.musicOffsetMs * 0.001f), 0f, _chart.lengthBeats);

        private void SetABPoint(bool start)
        {
            float sec = _chart.SecondsAtBeat(_playheadBeat) + _chart.musicOffsetMs * 0.001f;
            float fourBeats = Mathf.Max(0.05f, _chart.SecondsAtBeat(_playheadBeat + 4f) - _chart.SecondsAtBeat(_playheadBeat));
            float dur = _chart.PreviewDurationSec;
            if (start)
            {
                _chart.previewStartSec = Mathf.Clamp(sec, 0f, dur - 0.1f);
                if (_chart.previewEndSec <= _chart.previewStartSec + 0.05f) _chart.previewEndSec = Mathf.Min(dur, _chart.previewStartSec + fourBeats);
            }
            else
            {
                _chart.previewEndSec = Mathf.Clamp(sec, _chart.previewStartSec + 0.1f, dur);
                if (_chart.previewEndSec <= _chart.previewStartSec + 0.05f) _chart.previewStartSec = Mathf.Max(0f, _chart.previewEndSec - fourBeats);
            }
            _chart.NormalizePreviewRange(); _isDirty = true;
            RefreshPreviewSettingsUI(); UpdateAdvTexts();
            SetStatus("A-B 范围已更新：" + (start ? "A" : "B") + " = 第 " + _playheadBeat.ToString("0.00") + " 拍 / " + sec.ToString("0.00") + " 秒。", Palette.Cyan);
        }

        private void PlayCurrentBar()
        {
            float bar0 = Mathf.Floor(_playheadBeat / 4f) * 4f, bar1 = Mathf.Min(_chart.lengthBeats, bar0 + 4f);
            if (bar1 <= bar0 + 0.05f) return;
            _chart.previewStartSec = Mathf.Clamp(_chart.SecondsAtBeat(bar0) + _chart.musicOffsetMs * 0.001f, 0f, Mathf.Max(0f, _chart.PreviewDurationSec - 0.1f));
            _chart.previewEndSec = Mathf.Clamp(_chart.SecondsAtBeat(bar1) + _chart.musicOffsetMs * 0.001f, _chart.previewStartSec + 0.1f, _chart.PreviewDurationSec);
            _chart.NormalizePreviewRange();
            _previewLoopAB = true; _playheadBeat = bar0; _isDirty = true;
            RefreshPreviewSettingsUI(); UpdateAdvTexts();
            StopPreview(false, false); StartPreview();
            SetStatus("自动试听当前小节：" + bar0.ToString("0.0") + "–" + bar1.ToString("0.0") + " 拍（4 拍 A-B 循环）。", Palette.Cyan);
        }

        /// <summary>Called by preview Update at the computed beat; returns the beat to display.</summary>
        private float ApplyABLoopIfNeeded(float beat)
        {
            if (!_previewLoopAB) return beat;
            float endBeat = ABEndBeat;
            if (beat < endBeat) return beat;
            float startBeat = ABStartBeat;
            _previewStartBeat = startBeat;
            if (_previewUseMetro)
            {
                _previewMetroBeatAnchor = startBeat; _previewMetroTimeAnchor = Time.unscaledTime;
                if (_previewAudio != null && _previewAudio.clip != null)
                {
                    _previewAudio.time = Mathf.Clamp(_chart.SecondsAtBeat(startBeat), 0f, Mathf.Max(0f, _previewAudio.clip.length - 0.02f));
                    if (!_previewAudio.isPlaying) _previewAudio.Play();
                }
            }
            else if (_previewAudio != null && _previewAudio.clip != null)
            {
                _previewAudio.time = Mathf.Clamp(_chart.previewStartSec, 0f, Mathf.Max(0f, _previewAudio.clip.length - 0.02f));
            }
            return startBeat;
        }

        // ================================================================== stage events
        private void CycleStageEventKind()
        {
            _advEventKind = (_advEventKind + 1) % 3;
            _advPreset = 0;
            _advEventName = _advEventKind == 1 ? "aurora" : _advEventKind == 2 ? "gold" : "";
            if (_advNameInput != null) _advNameInput.SetTextWithoutNotify(_advEventName);
            UpdateAdvTexts();
        }

        private void CycleStagePreset()
        {
            if (_advEventKind == 1) { var a = new[] { "aurora", "sunset", "ice", "void" }; _advPreset = (_advPreset + 1) % a.Length; _advEventName = a[_advPreset]; }
            else if (_advEventKind == 2) { var a = new[] { "gold", "cyan", "rose", "violet" }; _advPreset = (_advPreset + 1) % a.Length; _advEventName = a[_advPreset]; }
            else { _advEventName = ""; SetStatus("亮度事件使用左侧数值（0.25–2.2），无需文本。", Palette.Muted); }
            if (_advNameInput != null) _advNameInput.SetTextWithoutNotify(_advEventName);
            UpdateAdvTexts();
        }

        private void AddStageEvent()
        {
            string kind = _advEventKind == 0 ? "brightness" : _advEventKind == 1 ? "background" : "tilecolor";
            float beat = Mathf.Clamp(_playheadBeat, 0f, _chart.lengthBeats);
            float value = Mathf.Clamp(_advEventValue, 0.25f, 2.2f);
            string text = (_advEventName ?? "").Trim();
            if (kind == "background" && text != "aurora" && text != "sunset" && text != "ice" && text != "void")
            { SetStatus("背景名请用 aurora / sunset / ice / void。", Palette.Red); return; }
            if (kind == "tilecolor" && text != "gold" && text != "cyan" && text != "rose" && text != "violet")
            { SetStatus("地砖颜色名请用 gold / cyan / rose / violet。", Palette.Red); return; }
            PushUndo();
            var l = new List<StageEventData>(_chart.stageEvents ?? new StageEventData[0]);
            l.Add(new StageEventData { beat = beat, kind = kind, value = value, text = text, durationBeats = Mathf.Max(0f, _advEventDuration) });
            l.Sort((a, b) => a.beat.CompareTo(b.beat));
            _chart.stageEvents = l.ToArray(); _isDirty = true;
            AfterChartEdited("已添加演出事件：第 " + beat.ToString("0.###") + " 拍 · " + kind + (kind == "brightness" ? " ×" + value.ToString("0.00") : " → " + text) + "。", Palette.Cyan);
            UpdateAdvTexts();
            RefreshGridAfterAdvancedEvent();
        }

        private void DeleteLastStageEvent()
        {
            if (_chart.stageEvents == null || _chart.stageEvents.Length == 0) { SetStatus("还没有演出事件。", Palette.Muted); return; }
            PushUndo();
            var l = new List<StageEventData>(_chart.stageEvents); l.RemoveAt(l.Count - 1); _chart.stageEvents = l.ToArray(); _isDirty = true;
            AfterChartEdited("已删除最后一个演出事件。", Palette.Muted);
            UpdateAdvTexts(); RefreshGridAfterAdvancedEvent();
        }

        private void RefreshGridAfterAdvancedEvent() { UpdateAdvTexts(); }

        // ================================================================== validator
        private void RunStaticValidator()
        {
            int e, w; string report = ChartValidator.Run(_chart, out e, out w);
            if (_advLog != null) _advLog.text = report;
            SetStatus("静态检查：错误 " + e + " · 提醒 " + w + "（详情见高级面板行号列表）。", e > 0 ? Palette.Red : w > 0 ? Palette.Gold : Palette.Cyan);
            Debug.Log("[LumenLeap] v40 validator errors=" + e + " warnings=" + w + "\n" + report);
        }

        // ================================================================== batch tile FX
        private void CopyTileFxToSelection()
        {
            var src = SelectedTileFx();
            if (src == null) { SetStatus("先在设置地砖模式点一块有动效的源地砖，再拖选目标区域。", Palette.Red); return; }
            if (!_hasCellSelection) { SetStatus("先在网格拖选目标地砖区域。", Palette.Red); return; }
            var copy = CloneFx(src); int added = 0;
            PushUndo();
            var l = new List<TileEffectData>(_chart.tileEffects ?? new TileEffectData[0]);
            for (int r = _selMinRow; r <= _selMaxRow; r++)
                for (int lane = _selMinLane; lane <= _selMaxLane; lane++)
                {
                    if (!_chart.HasTile(r, lane)) continue;
                    l.RemoveAll(e => e != null && e.row == r && e.lane == lane);
                    var q = CloneFx(copy); q.row = r; q.lane = lane; l.Add(q); added++;
                }
            _chart.tileEffects = l.ToArray(); _isDirty = true;
            AfterChartEdited("已将「" + src.kind + "」地砖动效复制到选区的 " + added + " 块实心砖。", Palette.H("#5AD8C8"));
            UpdateAdvTexts();
        }

        private void RandomizeSelectedTileFx()
        {
            if (!_hasCellSelection) { SetStatus("先拖选有地砖动效的区域。", Palette.Red); return; }
            int touched = 0;
            PushUndo();
            if (_chart.tileEffects != null) foreach (var e in _chart.tileEffects)
            {
                if (e == null || e.row < _selMinRow || e.row > _selMaxRow || e.lane < _selMinLane || e.lane > _selMaxLane) continue;
                e.startX += UnityEngine.Random.Range(-0.45f, 0.45f); e.startY += UnityEngine.Random.Range(-0.35f, 0.35f); e.startZ += UnityEngine.Random.Range(-0.45f, 0.45f);
                e.endX += UnityEngine.Random.Range(-0.45f, 0.45f); e.endY += UnityEngine.Random.Range(-0.35f, 0.35f); e.endZ += UnityEngine.Random.Range(-0.45f, 0.45f);
                e.speed = Mathf.Clamp(e.speed * UnityEngine.Random.Range(0.85f, 1.15f), 0.1f, 60f); touched++;
            }
            if (touched == 0) { PopUndoIfUnchanged(); SetStatus("选中区域里没有地砖动效。", Palette.Muted); return; }
            _isDirty = true;
            AfterChartEdited("选区地砖动效已随机偏移：" + touched + " 块（XYZ ±0.45m、速度 ±15%）。", Palette.H("#5AD8C8"));
            if (_advBatchInfo != null) _advBatchInfo.text = "已随机偏移 " + touched + " 块地砖的 XYZ 与速度；可继续倒放或覆盖。";
        }

        private void ReverseSelectedTileFx()
        {
            if (!_hasCellSelection) { SetStatus("先拖选有地砖动效的区域。", Palette.Red); return; }
            float b0 = _chart.BeatOfRow(_selMinRow), b1 = _chart.BeatOfRow(_selMaxRow + 1);
            int touched = 0; PushUndo();
            if (_chart.tileEffects != null) foreach (var e in _chart.tileEffects)
            {
                if (e == null || e.row < _selMinRow || e.row > _selMaxRow || e.lane < _selMinLane || e.lane > _selMaxLane) continue;
                float a = b0 + b1 - e.endBeat, b = b0 + b1 - e.startBeat;
                e.startBeat = Mathf.Max(b0, Mathf.Min(a, b)); e.endBeat = Mathf.Min(b1, Mathf.Max(a, b));
                if (e.kind == "flyin")
                {
                    float x = e.startX, y = e.startY, z = e.startZ;
                    e.kind = "move"; e.startX = 0f; e.startY = 0f; e.startZ = 0f; e.endX = x; e.endY = y; e.endZ = z; e.loop = 0;
                }
                else if (e.kind == "move")
                {
                    float x = e.startX, y = e.startY, z = e.startZ; e.startX = e.endX; e.startY = e.endY; e.startZ = e.endZ; e.endX = x; e.endY = y; e.endZ = z;
                }
                else e.direction = (e.direction + 2) & 3;
                touched++;
            }
            if (touched == 0) { PopUndoIfUnchanged(); SetStatus("选中区域里没有地砖动效。", Palette.Muted); return; }
            _isDirty = true;
            AfterChartEdited("选区地砖动效已整段倒放：" + touched + " 块（时间镜像，移动起终点互换，升降方向翻转）。", Palette.H("#5AD8C8"));
            if (_advBatchInfo != null) _advBatchInfo.text = "已倒放 " + touched + " 块砖的动效时间轴。";
        }

        private void ClearSelectedTileFxBatch()
        {
            if (!_hasCellSelection) { SetStatus("先拖选要清除动效的区域。", Palette.Red); return; }
            int removed = 0; PushUndo();
            if (_chart.tileEffects != null)
            {
                var l = new List<TileEffectData>(_chart.tileEffects);
                removed = l.RemoveAll(e => e != null && e.row >= _selMinRow && e.row <= _selMaxRow && e.lane >= _selMinLane && e.lane <= _selMaxLane);
                _chart.tileEffects = l.ToArray();
            }
            if (removed == 0) { PopUndoIfUnchanged(); SetStatus("选中区域里没有地砖动效。", Palette.Muted); return; }
            _isDirty = true;
            AfterChartEdited("已清除选区内 " + removed + " 块地砖的动效（地砖保留）。", Palette.Muted);
            if (_advBatchInfo != null) _advBatchInfo.text = "已清除 " + removed + " 条地砖动效。";
        }

        // ================================================================== waveform
        private void EnsureAdvWaveform()
        {
            if (_advWave == null) return;
            AudioClip clip = null;
            if (_app != null && _app.Audio != null && !string.IsNullOrEmpty(_chart.audioName)) clip = _app.Audio.Clip(_chart.audioName);
            if (clip == null)
            {
                if (_advWaveTexture != null) { Destroy(_advWaveTexture); _advWaveTexture = null; }
                if (_advWave != null) _advWave.texture = null;
                _advWaveSig = "";
                if (_advWaveInfo != null) _advWaveInfo.text = "没有可读取的音频波形。请先在左栏导入歌曲，或等待音频载入后点刷新。";
                return;
            }
            string sig = clip.name + "|" + clip.length.ToString("0.000") + "|" + _chart.lengthBeats.ToString("0.###") + "|" +
                         _chart.TempoSignature() + "|" + _chart.musicOffsetMs.ToString("0.0");
            if (sig == _advWaveSig && _advWave.texture != null) return;
            int w = 340, h = 62;
            float[] data;
            try { data = new float[clip.samples * clip.channels]; if (!clip.GetData(data, 0)) data = null; }
            catch { data = null; }
            if (data == null || data.Length == 0) { if (_advWaveInfo != null) _advWaveInfo.text = "音频压缩格式无法读取采样，已保留拍点网格但无波形。"; return; }
            if (_advWaveTexture != null) Destroy(_advWaveTexture);
            _advWaveTexture = new Texture2D(w, h, TextureFormat.RGBA32, false);
            _advWaveTexture.wrapMode = TextureWrapMode.Clamp; _advWaveTexture.filterMode = FilterMode.Bilinear;
            var px = new Color32[w * h]; var bg = new Color32(12, 21, 48, 255);
            for (int i = 0; i < px.Length; i++) px[i] = bg;
            var peaks = new float[w]; int ch = Mathf.Max(1, clip.channels); int frames = Mathf.Max(1, clip.samples);
            for (int x = 0; x < w; x++)
            {
                int s0 = Mathf.FloorToInt((float)x / w * frames), s1 = Mathf.Max(s0 + 1, Mathf.FloorToInt((float)(x + 1) / w * frames));
                float pk = 0f;
                for (int f = s0; f < s1 && f < frames; f += 1 + (s1 - s0) / 16)
                    for (int c = 0; c < ch; c++) { int idx = f * ch + c; if (idx < data.Length) pk = Mathf.Max(pk, Mathf.Abs(data[idx])); }
                peaks[x] = pk;
                int half = Mathf.Clamp(Mathf.RoundToInt(pk * (h * 0.44f)), 0, h / 2 - 2);
                var col = new Color32(72, 196, 255, 255);
                for (int y = h / 2 - half; y <= h / 2 + half; y++) px[y * w + x] = col;
            }
            // Beat grid: light lines every beat, gold every fourth.
            for (float b = 0f; b <= _chart.lengthBeats + 0.001f; b += 1f)
            {
                float t = _chart.SecondsAtBeat(b) + _chart.musicOffsetMs * 0.001f;
                int x = Mathf.RoundToInt(Mathf.Clamp01(t / Mathf.Max(0.02f, clip.length)) * (w - 1));
                bool accent = Mathf.RoundToInt(b) % 4 == 0;
                for (int y = 0; y < h; y += accent ? 1 : 3)
                    px[y * w + x] = accent ? new Color32(255, 210, 90, 200) : new Color32(100, 144, 210, 100);
            }
            float avg = 0f; for (int x = 0; x < w; x++) avg += peaks[x]; avg /= w;
            for (int x = 2; x < w - 2; x++)
                if (peaks[x] > avg * 1.65f && peaks[x] > peaks[x - 1] && peaks[x] >= peaks[x + 1])
                    for (int dy = -2; dy <= 2; dy++) { px[(h - 1 + dy) * w + x] = new Color32(255, 105, 170, 230); }
            _advWaveTexture.SetPixels32(px); _advWaveTexture.Apply();
            _advWave.texture = _advWaveTexture; _advWave.uvRect = new Rect(0, 0, 1, 1);
            _advWaveSign = sig; _advWaveSig = sig;
            if (_advWaveInfo != null) _advWaveInfo.text = "波形已载入：" + clip.length.ToString("0.0") + "s · " + _chart.lengthBeats.ToString("0") + " 拍 · " + w + " 列 · 金色=4拍小节线，粉点=能量峰";
        }
        private string _advWaveSign = "";

        // public dev hooks for automated checks (used by --v40qa)
        public void DevV40SnapMode(int mode) { _snapMode = Mathf.Clamp(mode, 0, 2); _snapEnabled = _snapMode != 2; _snapToPreviousNote = _snapMode == 1; UpdateAdvTexts(); RefreshPointerHover(); }
        public void DevV40Copy() { CopySelectionToClipboard(); }
        public void DevV40Paste(float beat) { _advTargetBeat = beat; PasteClipboardAt(beat); }
        public void DevV40Shift(float d) { _advShiftBeats = d; ShiftSelectionBy(d); }
        public void DevV40Mirror() { MirrorSelectionByReported(); }
        public void DevV40Repeat(float gap, int n) { _advRepeatGap = gap; _advRepeatCount = n; RepeatSelectionByReported(); }
        public void DevV40Validate() { RunStaticValidator(); }
        public void DevV40AddEvent() { AddStageEvent(); }
        public string DevV40Probe()
        {
            return "snapMode=" + _snapMode + " snapEnabled=" + _snapEnabled + " prev=" + _snapToPreviousNote +
                   " notes=" + _chart.notes.Length + " yellow=" + _chart.yellowNotes.Length + " holds=" + _chart.holds.Length +
                   " pads=" + _chart.pads.Length + " slides=" + _chart.slides.Length + " tileFx=" + _chart.tileEffects.Length + " events=" + _chart.stageEvents.Length +
                   " clip=" + (_clipboard != null ? ClipCount(_clipboard) : 0) + " sel=" + _hasCellSelection + " loopAB=" + _previewLoopAB;
        }
        public string DevV40EventProbe()
        {
            var sb = new StringBuilder(); if (_chart.stageEvents != null) foreach (var e in _chart.stageEvents) sb.Append(e.beat.ToString("0.###")).Append(":").Append(e.kind).Append("=").Append(e.value).Append("/").Append(e.text).Append("; ");
            return sb.ToString();
        }
        public string DevV40ValidatorText() { int e, w; return ChartValidator.Run(_chart, out e, out w); }
        public string DevV40WaveProbe() { return (_advWave != null && _advWave.texture != null ? "texture=" + _advWave.texture.width + "x" + _advWave.texture.height : "no-wave") + " " + (_advWaveInfo != null ? _advWaveInfo.text : ""); }
        public void DevV40OpenAdv(bool open) { if (_advOpen != open) ToggleAdvancedPanel(); }
        public void DevV40EventAt(float beat, int kind, float value, string text)
        {
            _playheadBeat = Mathf.Clamp(beat, 0f, _chart.lengthBeats);
            _advEventKind = Mathf.Clamp(kind, 0, 2); _advEventValue = value; _advEventName = text ?? ""; _advEventDuration = 0f;
            AddStageEvent();
        }
        public float DevV40SnapBeat(int row, int lane, float cellFrac)
        {
            _playheadBeat = Mathf.Clamp(_chart.BeatOfRow(row), 0f, MaxPlayheadBeat);
            SnapScrollToPlayhead();
            int vr = _viewRowStart + (_visibleRows - 1) - row;
            float colW = (GridWidth - RulerWidth) / EditorLaneCount;
            float x = RulerWidth + (lane + 0.5f) * colW;
            float y = vr * _rowHeight + _previewFrac * _rowHeight + Mathf.Clamp01(cellFrac) * _rowHeight;
            return NoteBeatAtLocal(new Vector2(x, -y), row, vr);
        }
        public void DevV40BatchCopy() { CopyTileFxToSelection(); }
        public void DevV40BatchJitter() { RandomizeSelectedTileFx(); }
        public void DevV40BatchReverse() { ReverseSelectedTileFx(); }
        public void DevV40BatchClear() { ClearSelectedTileFxBatch(); }
        public string DevV40TileFxProbe()
        {
            var sb = new StringBuilder(); int n = _chart.tileEffects != null ? _chart.tileEffects.Length : 0;
            sb.Append("tileFx=").Append(n).Append(" selectedFx=").Append(_selectedTileRow >= 0 ? (_selectedTileRow + "/" + _selectedTileLane) : "none");
            for (int i = 0; i < n && i < 3; i++)
            {
                var e = _chart.tileEffects[i];
                sb.Append(" [").Append(e.row).Append("/").Append(e.lane).Append(" ").Append(e.kind).Append(" ").Append(e.startBeat.ToString("0.##")).Append("..").Append(e.endBeat.ToString("0.##")).Append("]");
            }
            return sb.ToString();
        }

        public void DevV42SetTempo(float beat, float bpm)
        {
            StopPreview(false, false); _playheadBeat = Mathf.Clamp(beat, 0f, MaxPlayheadBeat);
            _advBpmValue = bpm; SetTempoAtPlayhead();
        }
        public string DevV42Probe()
        {
            return "base=" + _chart.bpm.ToString("0.##") + " changes=" + _chart.BpmChangeCount +
                   " t0=" + _chart.SecondsAtBeat(0f).ToString("0.###") + " t8=" + _chart.SecondsAtBeat(8f).ToString("0.###") +
                   " t16=" + _chart.SecondsAtBeat(16f).ToString("0.###") + " bAt=" + _chart.BeatAtSeconds(_chart.SecondsAtBeat(16f)).ToString("0.###") +
                   " sig=" + _chart.TempoSignature();
        }
        public void DevV42StartAutoPreview() { _playheadBeat = 0f; StartAutoPreview(); }
    }
}
