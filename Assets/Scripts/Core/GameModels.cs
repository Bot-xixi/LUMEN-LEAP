using System;
using System.Collections.Generic;
using UnityEngine;

namespace LumenLeap
{
    public enum AppState
    {
        Boot,
        Menu,
        SongSelect,
        Loading,
        Playing,
        Paused,
        Result,
        ChartEditor,
        ChartLibrary,
        SettingsOverlay,
        HowToOverlay
    }

    public enum ResultExitKind { Retry, SongSelect, Menu, Editor }

    public enum Judgement { Perfect, Great, Good, Bad, Miss }

    [Serializable]
    public class RowData
    {
        public int mask = 15;
        public string fx = "SSSS";
    }

    [Serializable]
    public class NoteData
    {
        public float beat;
        public int lane;
        public int color;   // 0 = blue / left hand, 1 = red / right hand
        public float height; // world height of the crystal center, in meters
    }

    /// <summary>v42: tempo change at an absolute beat; the new tempo holds until the next change.</summary>
    [Serializable]
    public class BpmChangeData
    {
        public float beat;
        public float bpm;
    }

    /// <summary>v39: yellow Drag-like touch note. It has no click judgement and may sit between two lanes.</summary>
    [Serializable]
    public class YellowData
    {
        public float beat;
        public float x; // world X, not lane index: seam notes lie halfway between LaneCenterX(lane) values
        public float height = 1.32f;
    }

    [Serializable]
    public class PadData
    {
        public float beat;
        public int lane;
        // v16: per-pad airtime in beats. <=0 keeps the chart-wide jumpAirBeats (old charts & new default pads).
        public float airBeats;
    }

    [Serializable]
    public class SlideData
    {
        public int row;            // tile row (z position stays fixed)
        public int fromLane;       // start lane at startBeat
        public int toLane;         // end lane at endBeat
        public float startBeat;    // movement starts (absolute chart beat)
        public float endBeat;      // movement ends (absolute chart beat)
    }

    /// <summary>v34: per-tile motion program for the editor's "设置地砖" mode. All positions are world-unit offsets
    /// from the tile's normal base position, so speed settings / lane widths never invalidate saved effects.</summary>
    [Serializable]
    public class TileEffectData
    {
        public int row;
        public int lane;
        public string kind = "move"; // move / flyup / fall / flyin
        public float startBeat;
        public float endBeat;
        // move: start/end offsets; flyin: start offset only; flyup/fall use speed+direction.
        public float startX, startY, startZ;
        public float endX, endY, endZ;
        public float speed = 4f;
        public int direction = 2; // 0 forward(+Z), 1 backward(-Z), 2 up(+Y), 3 down(-Y)
        public int posture = 0; // 0 keep horizontal, 1 flip/tumble
        public int loop = 0; // 0 once, 1 ping-pong loop (move)
        public int easing = 0; // 0 linear, 1 slow->fast, 2 fast->slow, 3 ease-in-out
    }

    /// <summary>v58: optional per-tile color override chosen from the editor spectrum.</summary>
    [Serializable]
    public class TileColorEntry
    {
        public int row;
        public int lane;
        public string colorHex = "#FFFFFF";
    }

    /// <summary>v40: timeline stage cue — brightness, background palette or tile colour.</summary>
    [Serializable]
    public class StageEventData
    {
        public float beat;
        public string kind = "brightness"; // brightness / background / tilecolor
        public float value = 1f;
        public string text = "";
        public float durationBeats = 0f;
    }

    [Serializable]
    public class HoldData
    {
        public float beat;
        public int lane;
        public int color;
        public float lengthBeats = 1f;
        public float height = 1.32f;
    }

    [Serializable]
    public class ChartData
    {
        public string id = "custom-chart";
        public string title = "未命名曲目";
        public string subtitle = "UNTITLED TRACK";
        public string artist = "Lumen Leap Studio";
        public string difficulty = "自定义";
        public string difficultyKey = "custom";
        public string colorHex = "#3EDCFF";
        public string audioName = "";
        public string description = "在制谱工坊里写下的全新光轨。";
        public float bpm = 120f;
        public float sourceBpm = 120f;
        public float lengthBeats = 64f;
        public float rowStepBeats = 0.5f;
        public float jumpAirBeats = 2f;
        // v17: editor/gameplay music alignment offset in milliseconds, 0.5ms resolution. Positive = music later.
        public float musicOffsetMs = 0f;
        // v26: song-select preview loops this AUDIO-TIME range in seconds (inclusive start, exclusive end).
        // Start/end are direct audio seconds, independent of BPM and do NOT include musicOffsetMs.
        public float previewStartSec = -1f;
        public float previewEndSec = -1f;
        // Legacy v19-v25 saved beat range. Only read once by NormalizePreviewRange to migrate old save files.
        public float previewStartBeat = 0f;
        public float previewEndBeat = 0f;
        public int stars = 3;
        public int seed = 1;
        public BpmChangeData[] bpmChanges = new BpmChangeData[0];
        public int noteCount;
        public int padCount;
        public RowData[] rows = new RowData[0];
        public NoteData[] notes = new NoteData[0];
        public YellowData[] yellowNotes = new YellowData[0];
        public PadData[] pads = new PadData[0];
        // v17: optional explicit slide-tile motion config (row/from/to/startBeat/endBeat)
        public SlideData[] slides = new SlideData[0];
        public TileEffectData[] tileEffects = new TileEffectData[0];
        public TileColorEntry[] tileColors = new TileColorEntry[0];
        public StageEventData[] stageEvents = new StageEventData[0];
        public HoldData[] holds = new HoldData[0];
        public int format = 0;
        public int leftExtra = 0;
        public int rightExtra = 0;
        // v4 song-select metadata (generated difficulty variants share a songId)
        public string songId = "";
        public float difficultyValue = 0f;
        public string jacket = "";
        public int songOrder = 0;
        // v9: saved autoplay route (chart-authored waypoints) + the result of the last path validation
        public AutoRoutePoint[] autoRoute = new AutoRoutePoint[0];
        public bool autoRouteValid = false;
        public string autoRouteError = "";

        [NonSerialized] public bool isBuiltIn;
        [NonSerialized] public string filePath;

        public const float LaneWidth = 2f;
        public const float RowDepth = 2f;
        public const int CenterLane = 5;
        public const int MaxLanes = 11;
        public int ClampedLeft => Mathf.Clamp(leftExtra, 0, 3);
        public int ClampedRight => Mathf.Clamp(rightExtra, 0, 3);
        public int LaneMin => 3 - ClampedLeft;
        public int LaneMax => 7 + ClampedRight;
        public int LaneCount => LaneMax - LaneMin + 1;
        public int ActiveMask()
        {
            int m = 0; for (int l = LaneMin; l <= LaneMax; l++) m |= 1 << l; return m;
        }
        public string DefaultFx() { return "SSSSSSSSSSS"; }
        public static float LaneCenterX(int lane) => (lane - CenterLane) * LaneWidth;

        /// <summary>v26: preview range is in seconds. Migrates old beat-range save data once and keeps it non-empty.</summary>
        public void NormalizePreviewRange()
        {
            float duration = PreviewDurationSec;
            bool hasSec = !float.IsNaN(previewStartSec) && !float.IsInfinity(previewStartSec) &&
                          !float.IsNaN(previewEndSec) && !float.IsInfinity(previewEndSec) &&
                          previewEndSec > previewStartSec + 0.001f;
            if (!hasSec)
            {
                // v19-v25 files only have beat columns. Convert that saved range to absolute audio seconds.
                bool hasLegacyBeatRange = previewEndBeat > previewStartBeat + 0.001f && previewStartBeat >= 0f;
                if (hasLegacyBeatRange)
                {
                    float secPerBeat = 60f / Mathf.Max(1f, bpm);
                    previewStartSec = previewStartBeat * secPerBeat;
                    previewEndSec = previewEndBeat * secPerBeat;
                }
                else
                {
                    previewStartSec = 0f;
                    previewEndSec = duration;
                }
            }
            if (float.IsNaN(previewStartSec) || float.IsInfinity(previewStartSec)) previewStartSec = 0f;
            if (float.IsNaN(previewEndSec) || float.IsInfinity(previewEndSec)) previewEndSec = duration;
            previewStartSec = Mathf.Clamp(previewStartSec, 0f, Mathf.Max(0f, duration - 0.1f));
            if (previewEndSec <= previewStartSec + 0.01f || previewEndSec > duration + 0.001f)
                previewEndSec = duration;
            previewEndSec = Mathf.Clamp(previewEndSec, previewStartSec + 0.1f, duration);
        }

        /// <summary>v26: playable audio-time duration of this chart (seconds).</summary>
        public float PreviewDurationSec => Mathf.Max(0.1f, SecondsAtBeat(lengthBeats));

        /// <summary>v42: sort, de-duplicate and validate tempo changes. A change at beat 0 updates the base BPM.</summary>
        public void NormalizeBpmChanges()
        {
            if (bpmChanges == null) { bpmChanges = new BpmChangeData[0]; return; }
            var list = new List<BpmChangeData>();
            for (int i = 0; i < bpmChanges.Length; i++)
            {
                var c = bpmChanges[i];
                if (c == null || float.IsNaN(c.beat) || float.IsInfinity(c.beat) || float.IsNaN(c.bpm) || float.IsInfinity(c.bpm)) continue;
                c.beat = Mathf.Max(0f, c.beat);
                c.bpm = Mathf.Clamp(c.bpm, 20f, 400f);
                if (c.beat <= 0.0005f)
                {
                    if (Mathf.Abs(sourceBpm - bpm) < 0.001f) sourceBpm = c.bpm;
                    bpm = c.bpm; continue;
                }
                list.Add(c);
            }
            list.Sort((a, b) => a.beat.CompareTo(b.beat));
            for (int i = list.Count - 1; i > 0; i--)
                if (Mathf.Abs(list[i].beat - list[i - 1].beat) < 0.0005f) list.RemoveAt(i - 1);
            bpmChanges = list.ToArray();
        }

        public int BpmChangeCount => bpmChanges != null ? bpmChanges.Length : 0;

        /// <summary>Active tempo at an absolute chart beat.</summary>
        public float TempoAtBeat(float beat)
        {
            float tempo = Mathf.Max(1f, bpm);
            if (bpmChanges == null) return tempo;
            for (int i = 0; i < bpmChanges.Length; i++)
            {
                var c = bpmChanges[i];
                if (c == null) continue;
                if (c.beat > beat + 0.0001f) break;
                if (c.bpm > 1f) tempo = c.bpm;
            }
            return tempo;
        }

        public float SecondsPerBeatAt(float beat) => 60f / Mathf.Max(1f, TempoAtBeat(beat));

        /// <summary>Absolute chart/audio time at a beat, piecewise-linear across tempo segments.</summary>
        public float SecondsAtBeat(float beat)
        {
            if (beat <= 0f) return beat * 60f / Mathf.Max(1f, bpm);
            double seconds = 0d;
            float previousBeat = 0f, tempo = Mathf.Max(1f, bpm);
            if (bpmChanges != null)
            {
                for (int i = 0; i < bpmChanges.Length; i++)
                {
                    var c = bpmChanges[i];
                    if (c == null || c.bpm <= 1f) continue;
                    if (c.beat >= beat)
                    {
                        seconds += (beat - previousBeat) * 60d / tempo;
                        return (float)seconds;
                    }
                    seconds += (c.beat - previousBeat) * 60d / tempo;
                    previousBeat = c.beat;
                    tempo = c.bpm;
                }
            }
            seconds += (beat - previousBeat) * 60d / tempo;
            return (float)seconds;
        }

        /// <summary>Inverse of SecondsAtBeat; derives the playhead beat from the audio clock.</summary>
        public float BeatAtSeconds(float seconds)
        {
            if (seconds <= 0f) return seconds * Mathf.Max(1f, bpm) / 60f;
            double elapsed = 0d;
            float previousBeat = 0f, tempo = Mathf.Max(1f, bpm);
            if (bpmChanges != null)
            {
                for (int i = 0; i < bpmChanges.Length; i++)
                {
                    var c = bpmChanges[i];
                    if (c == null || c.bpm <= 1f) continue;
                    double segment = (c.beat - previousBeat) * 60d / tempo;
                    if (elapsed + segment >= seconds)
                        return previousBeat + (float)((seconds - elapsed) * tempo / 60d);
                    elapsed += segment;
                    previousBeat = c.beat;
                    tempo = c.bpm;
                }
            }
            return previousBeat + (float)((seconds - elapsed) * tempo / 60d);
        }

        public string TempoSignature()
        {
            var sb = new System.Text.StringBuilder();
            sb.Append(Mathf.RoundToInt(bpm * 1000f));
            if (bpmChanges != null) for (int i = 0; i < bpmChanges.Length; i++)
            {
                var c = bpmChanges[i]; if (c == null) continue;
                sb.Append('|').Append(Mathf.RoundToInt(c.beat * 1000f)).Append(':').Append(Mathf.RoundToInt(c.bpm * 1000f));
            }
            return sb.ToString();
        }

        public void EnsureDefaults()
        {
            if (rowStepBeats <= 0.001f) rowStepBeats = 0.5f;
            if (jumpAirBeats <= 0.01f) jumpAirBeats = 2f;
            if (float.IsNaN(musicOffsetMs) || float.IsInfinity(musicOffsetMs)) musicOffsetMs = 0f;
            musicOffsetMs = Mathf.Clamp(musicOffsetMs, -2000f, 2000f);
            if (bpm <= 1f) bpm = 120f;
            if (sourceBpm <= 1f) sourceBpm = bpm;
            if (lengthBeats <= 1f) lengthBeats = 32f;
            NormalizeBpmChanges();
            NormalizePreviewRange();
            if (rows == null) rows = new RowData[0];
            if (notes == null) notes = new NoteData[0];
            if (yellowNotes == null) yellowNotes = new YellowData[0];
            if (pads == null) pads = new PadData[0];
            if (slides == null) slides = new SlideData[0];
            if (tileEffects == null) tileEffects = new TileEffectData[0];
            if (tileColors == null) tileColors = new TileColorEntry[0];
            if (stageEvents == null) stageEvents = new StageEventData[0];
            if (holds == null) holds = new HoldData[0];
            if (string.IsNullOrEmpty(colorHex)) colorHex = "#3EDCFF";
            if (string.IsNullOrEmpty(difficulty)) difficulty = "自定义";
            if (string.IsNullOrEmpty(difficultyKey)) difficultyKey = "custom";
            if (format < 2)
            {
                // legacy 4-lane -> v2 11-slot coordinate: old lanes 0..3 -> 3..6, lane 7 solid; notes/pads +3.
                leftExtra = 0; rightExtra = 0;
                for (int r = 0; r < rows.Length; r++)
                {
                    var row = rows[r] ?? new RowData();
                    rows[r] = row;
                    int om = row.mask; string of = string.IsNullOrEmpty(row.fx) ? "SSSS" : row.fx.PadRight(4, 'S');
                    int nm = 0; var nf = DefaultFx().ToCharArray();
                    for (int l = 0; l < 4; l++) if ((om & (1 << l)) != 0) { nm |= 1 << (l + 3); nf[l + 3] = of[l]; }
                    nm |= 1 << 7;
                    row.mask = nm; row.fx = new string(nf);
                }
                for (int i = 0; i < notes.Length; i++) if (notes[i] != null) notes[i].lane += 3;
                for (int i = 0; i < pads.Length; i++) if (pads[i] != null) pads[i].lane += 3;
                var hs = new List<HoldData>(holds ?? new HoldData[0]);
                hs.Add(new HoldData { beat = 1f, lane = CenterLane, color = 0, lengthBeats = 2f, height = 1.32f });
                hs.Add(new HoldData { beat = 4f, lane = CenterLane, color = 1, lengthBeats = 2f, height = 1.32f });
                holds = hs.ToArray();
                format = 2;
            }
            leftExtra = Mathf.Clamp(leftExtra, 0, 3); rightExtra = Mathf.Clamp(rightExtra, 0, 3);
            if (string.IsNullOrEmpty(songId)) songId = id;
            if (difficultyValue <= 0.01f) difficultyValue = Mathf.Max(1, stars);
            for (int i = 0; i < holds.Length; i++)
            {
                if (holds[i] == null) continue;
                if (holds[i].lengthBeats <= 0.01f) holds[i].lengthBeats = 1f;
                if (holds[i].height <= 0.01f) holds[i].height = 1.32f;
            }
            EnsureRowBuffer();
            for (int r = 0; r < rows.Length; r++)
            {
                if (rows[r] == null) rows[r] = new RowData { mask = ActiveMask(), fx = DefaultFx() };
                if (string.IsNullOrEmpty(rows[r].fx)) rows[r].fx = DefaultFx();
                if (rows[r].fx.Length < 11) rows[r].fx = rows[r].fx.PadRight(11, 'S'); else if (rows[r].fx.Length > 11) rows[r].fx = rows[r].fx.Substring(0, 11);
            }
        }

        public void EnsureRowBuffer()
        {
            int need = Mathf.CeilToInt(lengthBeats / rowStepBeats) + 12;
            if (rows == null) rows = new RowData[0];
            if (rows.Length >= need) return;
            var old = rows;
            rows = new RowData[need];
            for (int i = 0; i < need; i++)
            {
                if (i < old.Length && old[i] != null)
                {
                    rows[i] = old[i];
                }
                else
                {
                    rows[i] = new RowData { mask = ActiveMask(), fx = DefaultFx() };
                }
            }
        }

        public ChartData Clone()
        {
            var copy = JsonUtility.FromJson<ChartData>(JsonUtility.ToJson(this));
            copy.isBuiltIn = false;
            copy.filePath = null;
            copy.EnsureDefaults();
            return copy;
        }

        public float SecondsPerBeat => SecondsPerBeatAt(0f);
        public float RunSpeed => RowDepth / (rowStepBeats * SecondsPerBeat);
        public float ZOfBeat(float beat) => beat * RowDepth / rowStepBeats;
        public int RowCount => rows != null ? rows.Length : 0;
        public int RowOfBeat(float beat) => Mathf.FloorToInt(beat / rowStepBeats + 0.0001f);
        public float BeatOfRow(int row) => row * rowStepBeats;

        public int MaskAtRow(int row)
        {
            if (rows == null || row < 0 || row >= rows.Length) return ActiveMask();
            return rows[row].mask;
        }

        public string FxAt(int row)
        {
            if (rows == null || row < 0 || row >= rows.Length || rows[row] == null) return DefaultFx();
            var f = rows[row].fx;
            if (string.IsNullOrEmpty(f)) return DefaultFx();
            if (f.Length < 11) f = f.PadRight(11, 'S');
            return f;
        }

        public bool HasTile(int row, int lane)
        {
            if (lane < LaneMin || lane > LaneMax) return false;
            return (MaskAtRow(row) & (1 << lane)) != 0;
        }

        public List<PadData> PadsAtRow(int row)
        {
            var result = new List<PadData>();
            if (pads == null) return result;
            float b = BeatOfRow(row);
            for (int i = 0; i < pads.Length; i++)
            {
                if (pads[i] != null && Mathf.Abs(pads[i].beat - b) < 0.001f) result.Add(pads[i]);
            }
            return result;
        }

        public bool PadAt(int row, int lane)
        {
            if (pads == null) return false;
            float b = BeatOfRow(row);
            for (int i = 0; i < pads.Length; i++)
            {
                if (pads[i] != null && pads[i].lane == lane && Mathf.Abs(pads[i].beat - b) < 0.001f) return true;
            }
            return false;
        }

        public SlideData SlideAt(int row, int fromLane)
        {
            if (slides == null) return null;
            for (int i = 0; i < slides.Length; i++)
            {
                var s = slides[i];
                if (s != null && s.row == row && s.fromLane == fromLane) return s;
            }
            return null;
        }

        public TileEffectData TileEffectAt(int row, int lane)
        {
            if (tileEffects == null) return null;
            for (int i = 0; i < tileEffects.Length; i++)
            {
                var e = tileEffects[i];
                if (e != null && e.row == row && e.lane == lane) return e;
            }
            return null;
        }

        public string TileColorHex(int row, int lane)
        {
            if (tileColors == null) return "";
            for (int i = 0; i < tileColors.Length; i++)
            {
                var c = tileColors[i];
                if (c != null && c.row == row && c.lane == lane) return c.colorHex ?? "";
            }
            return "";
        }

        public List<NoteData> NotesInRow(int row, int lane)
        {
            var result = new List<NoteData>();
            if (notes == null) return result;
            for (int i = 0; i < notes.Length; i++)
            {
                var n = notes[i];
                // v57: the row that draws a note must be exactly the row the engine/editor uses for its beat.
                // The old hi=BeatOfRow(row+1)-0.0001 strict test excluded a free-snap note clamped to hi-0.0001,
                // so RedrawGrid drew it at the top of the NEXT row instead of under the pointer line.
                if (n != null && n.lane == lane && RowOfBeat(n.beat) == row) result.Add(n);
            }
            return result;
        }

        /// <summary>True when the beat lies inside an active jump arc.</summary>
        public bool IsAirBeat(float beat)
        {
            if (pads == null) return false;
            for (int i = 0; i < pads.Length; i++)
            {
                var p = pads[i];
                if (p == null) continue;
                float start = p.beat + rowStepBeats * 0.5f;
                float end = start + PadAirBeats(p);
                if (beat > start - 0.0001f && beat < end - 0.0001f) return true;
            }
            return false;
        }

        /// <summary>v16: effective airtime for one jump pad (custom airBeats, else the chart-wide default).</summary>
        public float PadAirBeats(PadData p)
        {
            float a = p != null && p.airBeats > 0.01f ? p.airBeats : jumpAirBeats;
            return Mathf.Clamp(a, 0.01f, 64f);
        }

        public float NoteHeightForBeat(float beat)
        {
            return IsAirBeat(beat) ? 2.45f : 1.32f;
        }

        public int CountGaps()
        {
            int gaps = 0;
            if (rows == null) return 0;
            for (int r = 0; r < rows.Length; r++)
            {
                int m = rows[r] != null ? rows[r].mask : 0;
                for (int l = LaneMin; l <= LaneMax; l++) if ((m & (1 << l)) == 0) gaps++;
            }
            return gaps;
        }

        public int CountGapRows()
        {
            int gaps = 0;
            if (rows == null) return 0;
            for (int r = 0; r < rows.Length; r++)
            {
                if (rows[r] != null && rows[r].mask != ActiveMask()) gaps++;
            }
            return gaps;
        }
    }

    [Serializable]
    public class SettingsData
    {
        public float sensitivity = 1.2f; // 0.5 .. 2.4
        public float master = 0.88f;     // 0 .. 1
        public float music = 0.84f;      // 0 .. 1
        public float sfx = 0.86f;        // 0 .. 1
        public float offsetMs = 0f;      // -120 .. 120
        public bool chordGlow = true;     // v6: red+blue chord notes get an extra glowing aura
        public float runSpeed = 1f;      // 0.60 .. 1.60, sampled at run start
        // v2 movement key bindings: two slots per direction (KeyCode names; "None" = unbound).
        public string leftKey1 = "A";
        public string leftKey2 = "LeftArrow";
        public string rightKey1 = "D";
        public string rightKey2 = "RightArrow";
        // 4 control schemes (not a plain bitmask):
        // 0 = keyboard move + mouse slash (A, default), 1 = mouse move + keyboard slash (B),
        // 2 = keyboard move + keyboard slash (C), 3 = mouse move + mouse slash (D).
        public int controlMode = 0;
        public string slashBlue = "Q";
        public string slashRed = "E";
        // Dual-keyboard mode C uses its own defaults so the right hand rests on J/L (left hand keeps A/D moving).
        public string slashBlueC = "J";
        public string slashRedC = "L";

        public float OffsetSec => offsetMs * 0.001f;
        public bool MoveByMouse => controlMode == 1 || controlMode == 3;       // B / D
        public bool SlashByKeyboard => controlMode == 1 || controlMode == 2;   // B / C
        public string SlashBlueKey => controlMode == 2 ? slashBlueC : slashBlue;
        public string SlashRedKey => controlMode == 2 ? slashRedC : slashRed;
    }

    /// <summary>A waypoint of the pre-designed autoplay path: at this beat the runner should head for this lane.</summary>
    [Serializable]
    public class AutoRoutePoint
    {
        public float beat;
        public int lane;
        public string kind = "path";
    }

    public class ResultData
    {
        public ChartData chart;
        public bool failed;
        public bool finished;
        public bool isTest;
        public bool isAutoplay;
        public string failReason = "";
        public int score;
        public float accuracy; // 0..1
        public int maxCombo;
        public int perfect, great, good, bad, miss;
        public int totalNotes;
        public int derivedRank; // 0 V+, 1 V, 2 S, 3 A, 4 B, 5 C, 6 D, 7 F (score based)
        public bool newBest;
        public bool fullCombo;

        /// <summary>Complete and Failed describe how the run ended, independently of the score-based letter grade.</summary>
        public bool IsComplete => finished && !failed;
        public string OutcomeLabel => IsComplete ? "Complete" : "Failed";

        public string RankLetter
        {
            get
            {
                switch (derivedRank)
                {
                    case 0: return "V+";
                    case 1: return "V";
                    case 2: return "S";
                    case 3: return "A";
                    case 4: return "B";
                    case 5: return "C";
                    case 6: return "D";
                    default: return "F";
                }
            }
        }

        /// <summary>Score based grading: &lt;600k F, &lt;680k D, &lt;760k C, &lt;820k B, &lt;900k A, &lt;960k S, &lt;1M V, 1M V+.</summary>
        public static int RankFromScore(int score)
        {
            if (score >= 1000000) return 0;
            if (score >= 960000) return 1;
            if (score >= 900000) return 2;
            if (score >= 820000) return 3;
            if (score >= 760000) return 4;
            if (score >= 680000) return 5;
            if (score >= 600000) return 6;
            return 7;
        }

        /// <summary>Compatibility overload: a mid-run fall no longer forces the letter grade to F.</summary>
        public static int RankFromScore(int score, bool ignoredFailure) => RankFromScore(score);
    }

    [Serializable]
    public class BestRecord
    {
        public int score;
        public float accuracy;
        public int maxCombo;
        public string rank = "-";
        public bool fullCombo;
        public bool hasRecord;
    }

    /// <summary>Helpers for the editable left/right movement key bindings.</summary>
    public static class MoveKeys
    {
        public static KeyCode Parse(string name, KeyCode fallback)
        {
            if (string.IsNullOrEmpty(name)) return KeyCode.None;
            KeyCode k;
            if (Enum.TryParse(name, true, out k)) return k;
            return fallback;
        }

        public static string Label(KeyCode k)
        {
            switch (k)
            {
                case KeyCode.None: return "—";
                case KeyCode.LeftArrow: return "←";
                case KeyCode.RightArrow: return "→";
                case KeyCode.UpArrow: return "↑";
                case KeyCode.DownArrow: return "↓";
                case KeyCode.Space: return "空格";
                case KeyCode.Return: return "Enter";
                case KeyCode.Backspace: return "退格";
                case KeyCode.Delete: return "Del";
                case KeyCode.Tab: return "Tab";
                case KeyCode.LeftShift: return "左Shift";
                case KeyCode.RightShift: return "右Shift";
                case KeyCode.LeftControl: return "左Ctrl";
                case KeyCode.RightControl: return "右Ctrl";
                case KeyCode.LeftAlt: return "左Alt";
                case KeyCode.RightAlt: return "右Alt";
                case KeyCode.Semicolon: return ";";
                case KeyCode.Comma: return ",";
                case KeyCode.Period: return ".";
                case KeyCode.Slash: return "/";
                case KeyCode.Minus: return "-";
                case KeyCode.Equals: return "=";
                case KeyCode.LeftBracket: return "[";
                case KeyCode.RightBracket: return "]";
                case KeyCode.BackQuote: return "`";
            }
            string s = k.ToString();
            if (s.Length == 6 && s.StartsWith("Alpha")) return s.Substring(5);
            if (s.StartsWith("Keypad")) return "小键盘" + s.Substring(6);
            return s;
        }

        /// <summary>Keyboard keys only (excludes mouse buttons and joystick buttons; Escape is reserved for cancel).</summary>
        public static bool IsBindableKey(KeyCode k)
        {
            int v = (int)k;
            return v > 0 && v < (int)KeyCode.Mouse0;
        }
    }

    public static class GameConstants
    {
        public const string GameTitle = "鲸跃光轨";
        public const string GameTitleEn = "LUMEN LEAP";
        public const string Version = "1.0.0";
        public const float PerfectWindow = 0.060f;
        public const float GreatWindow = 0.100f;
        public const float GoodWindow = 0.160f;
        public const float BadWindow = 0.180f;
        public const int FullScore = 1000000;
        public const int MaxComboScore = 50000;
        public const int MaxAccuracyScore = 950000;
        public const float BaseMoveSpeed = 10f; // units/s at sensitivity 1.0; one lane is 2 units
        public const int ScorePerfect = 1000;
        public const int ScoreGreat = 700;
        public const int ScoreGood = 400;
        public const float JumpHeight = 2.7f;

        public static Color Hex(string hex)
        {
            Color c;
            if (ColorUtility.TryParseHtmlString(hex, out c)) return c;
            return Color.white;
        }
    }
}
