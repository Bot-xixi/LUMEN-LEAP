using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Networking;

namespace LumenLeap
{
    /// <summary>Menu preview music + pooled one-shot SFX.</summary>
    public class AudioManager : MonoBehaviour
    {
        private AudioSource _preview;
        private AudioSource _sfx;
        private AudioSource _menuTheme;
        private AudioSource _completeTheme;
        private const string MenuThemeClip = "menu_lumen_overture";
        private const float MenuThemeGain = 0.52f;
        // v63: dedicated bright fanfare for the completed-result screen.
        private const string CompleteThemeClip = "result_lumen_anthem";
        private const float CompleteThemeGain = 0.78f;
        private readonly Dictionary<string, AudioClip> _clips = new Dictionary<string, AudioClip>();
        private string _currentPreview = "";
        private bool _previewSegmentLoop;
        private float _previewRangeStart;
        private float _previewRangeEnd;
        private const float PreviewFadeInSec = 0.45f;
        private const float PreviewFadeOutSec = 0.65f;

        public void Initialize()
        {
            _preview = gameObject.AddComponent<AudioSource>();
            _preview.playOnAwake = false;
            _preview.loop = true;
            _preview.spatialBlend = 0f;
            _preview.volume = 0f;
            _preview.priority = 20;
            _sfx = gameObject.AddComponent<AudioSource>();
            _sfx.playOnAwake = false;
            _sfx.spatialBlend = 0f;
            _sfx.priority = 10;
            _menuTheme = gameObject.AddComponent<AudioSource>();
            _menuTheme.playOnAwake = false;
            _menuTheme.loop = true;
            _menuTheme.spatialBlend = 0f;
            _menuTheme.volume = 0f;
            _menuTheme.priority = 80;
            _completeTheme = gameObject.AddComponent<AudioSource>();
            _completeTheme.playOnAwake = false;
            _completeTheme.loop = true;
            _completeTheme.spatialBlend = 0f;
            _completeTheme.volume = 0f;
            _completeTheme.priority = 60;
            ApplySettings();
        }

        public void ApplySettings()
        {
            var s = SaveSystem.Settings;
            AudioListener.volume = Mathf.Clamp01(s.master);
            if (_preview != null) ApplyPreviewEnvelope();
            if (_menuTheme != null) _menuTheme.volume = Mathf.Clamp01(s.music) * MenuThemeGain;
            if (_completeTheme != null) _completeTheme.volume = Mathf.Clamp01(s.music) * CompleteThemeGain;
        }

        private void ApplyPreviewEnvelope()
        {
            if (_preview == null) return;
            float baseVol = Mathf.Clamp01(SaveSystem.Settings.music) * 0.52f;
            float env = 1f;
            if (_previewSegmentLoop && _previewRangeEnd > _previewRangeStart + 0.001f && _preview.clip != null)
            {
                float t = _preview.time;
                float len = _previewRangeEnd - _previewRangeStart;
                float fadeIn = Mathf.Min(PreviewFadeInSec, len * 0.30f);
                float fadeOut = Mathf.Min(PreviewFadeOutSec, len * 0.30f);
                if (fadeIn > 0.001f) env = Mathf.Min(env, Mathf.Clamp01((t - _previewRangeStart) / fadeIn));
                if (fadeOut > 0.001f) env = Mathf.Min(env, Mathf.Clamp01((_previewRangeEnd - t) / fadeOut));
            }
            _preview.volume = baseVol * Mathf.Clamp01(env);
        }

        /// <summary>v19: song-select preview loops only the chart's preview range, with fade-in at the start and fade-out at the end.</summary>
        private void Update()
        {
            if (_menuTheme != null && _menuTheme.isPlaying && GameApp.Instance != null)
            {
                var app = GameApp.Instance;
                bool menuContext = app.State == AppState.Menu ||
                    ((app.State == AppState.SettingsOverlay || app.State == AppState.HowToOverlay) && app.OverlayReturnState == AppState.Menu);
                if (!menuContext) StopMenuTheme();
            }
            if (_completeTheme != null && _completeTheme.isPlaying && GameApp.Instance != null && GameApp.Instance.State != AppState.Result)
                StopCompleteTheme();
            if (_preview == null || !_previewSegmentLoop || _preview.clip == null) return;
            if (!_preview.isPlaying)
            {
                // manual segment loop: the clip is not looping, so restart exactly at the range start
                _preview.time = _previewRangeStart;
                _preview.Play();
                ApplyPreviewEnvelope();
                return;
            }
            float t = _preview.time;
            if (t >= _previewRangeEnd - 0.002f || t < _previewRangeStart - 0.05f)
            {
                // stop before seeking: setting AudioSource.time while an MP3 source is still playing can be ignored
                _preview.Stop();
                _preview.time = _previewRangeStart;
                _preview.Play();
                ApplyPreviewEnvelope();
                return;
            }
            ApplyPreviewEnvelope();
        }

        /// <summary>v22: dedicated looping opening theme for the main menu (stops automatically outside AppState.Menu).</summary>
        public void PlayMenuTheme()
        {
            if (_menuTheme == null) return;
            if (_menuTheme.isPlaying) return;
            StopCompleteTheme();
            var clip = Clip(MenuThemeClip);
            if (clip == null)
            {
                Debug.LogWarning("AudioManager: menu theme clip missing (" + MenuThemeClip + ")");
                return;
            }
            _menuTheme.clip = clip;
            _menuTheme.loop = true;
            _menuTheme.volume = Mathf.Clamp01(SaveSystem.Settings.music) * MenuThemeGain;
            _menuTheme.Play();
        }

        public void StopMenuTheme()
        {
            if (_menuTheme != null && _menuTheme.isPlaying) _menuTheme.Stop();
        }

        /// <summary>v63: play the original Complete-result fanfare. Failed results never call this.</summary>
        public void PlayCompleteTheme()
        {
            if (_completeTheme == null) return;
            var clip = Clip(CompleteThemeClip);
            if (clip == null)
            {
                Debug.LogWarning("AudioManager: complete theme clip missing (" + CompleteThemeClip + ")");
                return;
            }
            StopPreview();
            StopMenuTheme();
            _completeTheme.Stop();
            _completeTheme.clip = clip;
            _completeTheme.loop = true;
            _completeTheme.pitch = 1f;
            _completeTheme.time = 0f;
            _completeTheme.volume = Mathf.Clamp01(SaveSystem.Settings.music) * CompleteThemeGain;
            _completeTheme.Play();
        }

        public void StopCompleteTheme()
        {
            if (_completeTheme != null && _completeTheme.isPlaying) _completeTheme.Stop();
        }

        /// <summary>Dev-QA v63: inspect the Complete fanfare source (never affects the Failed path).</summary>
        public string DevCompleteThemeProbe()
        {
            if (_completeTheme == null) return "none";
            return "playing=" + _completeTheme.isPlaying + " time=" + _completeTheme.time.ToString("0.000") +
                   " vol=" + _completeTheme.volume.ToString("0.000") + " loop=" + _completeTheme.loop +
                   " length=" + (_completeTheme.clip != null ? _completeTheme.clip.length.ToString("0.000") : "0") +
                   " clip=" + (_completeTheme.clip != null ? _completeTheme.clip.name : "null");
        }

        public void DevV63SeekCompleteNearEnd(float secondsLeft)
        {
            if (_completeTheme == null || _completeTheme.clip == null) return;
            _completeTheme.time = Mathf.Max(0f, _completeTheme.clip.length - Mathf.Max(0.05f, secondsLeft));
        }

        /// <summary>Dev-QA: report both menu theme and song-select preview so BGM routing can be verified from the log.</summary>
        public string DevMenuProbe()
        {
            string mt = "none", pv = "none";
            if (_menuTheme != null) mt = "playing=" + _menuTheme.isPlaying + " time=" + _menuTheme.time.ToString("0.000") + " vol=" + _menuTheme.volume.ToString("0.000") +
                                             " loop=" + _menuTheme.loop + " length=" + (_menuTheme.clip != null ? _menuTheme.clip.length.ToString("0.000") : "0") +
                                             " clip=" + (_menuTheme.clip != null ? _menuTheme.clip.name : "null");
            if (_preview != null) pv = "playing=" + _preview.isPlaying + " time=" + _preview.time.ToString("0.000") + " clip=" + (_preview.clip != null ? _preview.clip.name : "null");
            return "menu[" + mt + "] preview[" + pv + "]";
        }

        public AudioClip Clip(string name)
        {
            if (string.IsNullOrEmpty(name)) return null;
            AudioClip c;
            if (_clips.TryGetValue(name, out c)) return c;
            if (IsFileAudio(name)) return null; // custom files are preloaded asynchronously
            c = Resources.Load<AudioClip>("Audio/" + name);
            _clips[name] = c;
            return c;
        }

        public static bool IsFileAudio(string name)
        {
            return !string.IsNullOrEmpty(name) && File.Exists(name) && (name.IndexOf('/') >= 0 || name.IndexOf('\\') >= 0 || name.IndexOf(':') >= 0);
        }

        public bool HasClip(string name) { AudioClip c; return !string.IsNullOrEmpty(name) && _clips.TryGetValue(name, out c) && c != null; }

        /// <summary>Install a decoded clip under its final path and release the clip that previously occupied that slot.</summary>
        public void CacheFileClip(string key, AudioClip clip)
        {
            if (string.IsNullOrEmpty(key) || clip == null) return;
            AudioClip old;
            if (_clips.TryGetValue(key, out old) && old != null && !ReferenceEquals(old, clip)) Destroy(old);
            _clips[key] = clip;
        }

        /// <summary>Remove a file clip from the cache and release its native AudioClip.</summary>
        public void ForgetClip(string key)
        {
            if (string.IsNullOrEmpty(key)) return;
            if (_currentPreview == key) StopPreview();
            AudioClip old;
            if (_clips.TryGetValue(key, out old))
            {
                _clips.Remove(key);
                if (old != null) Destroy(old);
            }
        }

        /// <summary>Decode an audio file without publishing it to the cache (used by transactional imports).</summary>
        public IEnumerator DecodeAudioFileRoutine(string path, Action<AudioClip, string> done = null)
        {
            if (string.IsNullOrEmpty(path) || !File.Exists(path))
            {
                if (done != null) done(null, "找不到音频文件");
                yield break;
            }
            string ext = (Path.GetExtension(path) ?? "").ToLowerInvariant();
            AudioType type = ext == ".mp3" ? AudioType.MPEG : (ext == ".ogg" ? AudioType.OGGVORBIS : (ext == ".wav" ? AudioType.WAV : AudioType.UNKNOWN));
            if (type == AudioType.UNKNOWN)
            {
                if (done != null) done(null, "仅支持 MP3 / OGG / WAV 歌曲");
                yield break;
            }
            string uri;
            try { uri = new Uri(Path.GetFullPath(path)).AbsoluteUri; }
            catch { uri = "file:///" + path.Replace("\\", "/"); }
            using (var req = UnityWebRequestMultimedia.GetAudioClip(uri, type))
            {
                yield return req.SendWebRequest();
                if (req.result != UnityWebRequest.Result.Success)
                {
                    if (done != null) done(null, req.error);
                    yield break;
                }
                var clip = DownloadHandlerAudioClip.GetContent(req);
                if (clip == null)
                {
                    if (done != null) done(null, "无法解码这个音频文件");
                    yield break;
                }
                if (done != null) done(clip, null);
            }
        }

        /// <summary>Import a user song file (mp3 / ogg / wav), reusing the cache only when not force-reloading.</summary>
        public IEnumerator LoadAudioFileRoutine(string path, Action<AudioClip, string> done = null)
        {
            if (HasClip(path)) { if (done != null) done(_clips[path], null); yield break; }
            AudioClip decoded = null;
            string error = null;
            yield return DecodeAudioFileRoutine(path, (clip, err) => { decoded = clip; error = err; });
            if (decoded != null) CacheFileClip(path, decoded);
            if (done != null) done(decoded, error);
        }

        public void PlayPreview(ChartData chart, bool restartIfSame = false)
        {
            if (chart == null) return;
            StopCompleteTheme();
            StopMenuTheme();
            var clip = Clip(chart.audioName);
            if (clip == null)
            {
                StopPreview();
                return;
            }
            if (!restartIfSame && _currentPreview == chart.audioName && _preview.isPlaying) return;
            _previewSegmentLoop = false;
            _currentPreview = chart.audioName;
            _preview.Stop();
            _preview.clip = clip;
            _preview.loop = false;
            // v26: preview range is audio-time in seconds, used directly (not mapped through BPM / music offset).
            float start = chart.previewStartSec;
            float end = chart.previewEndSec;
            if (end <= start + 0.02f) { start = 0f; end = clip.length; }
            start = Mathf.Clamp(start, 0f, Mathf.Max(0f, clip.length - 0.05f));
            end = Mathf.Clamp(end, start + 0.05f, clip.length);
            _previewRangeStart = start;
            _previewRangeEnd = end;
            _previewSegmentLoop = true;
            _preview.time = start;
            _preview.volume = 0f;
            _preview.Play();
            ApplyPreviewEnvelope();
        }

        public void StopPreview()
        {
            _previewSegmentLoop = false;
            if (_preview != null) _preview.Stop();
            _currentPreview = "";
        }

        /// <summary>Dev-QA: inspect the song-select preview range / envelope state.</summary>
        public string DevPreviewProbe()
        {
            if (_preview == null) return "none";
            return "playing=" + _preview.isPlaying + " time=" + _preview.time.ToString("0.000") + " vol=" + _preview.volume.ToString("0.000") +
                   " range=" + _previewRangeStart.ToString("0.000") + ".." + _previewRangeEnd.ToString("0.000") + " segLoop=" + _previewSegmentLoop +
                   " clip=" + (_preview.clip != null ? _preview.clip.name : "null");
        }

        public void PlaySfx(string name, float volume = 1f)
        {
            var clip = Clip(name);
            if (clip == null || _sfx == null) return;
            _sfx.PlayOneShot(clip, Mathf.Clamp01(volume * SaveSystem.Settings.sfx));
        }

        public void PlayClick() { PlaySfx("sfx_click", 0.58f); }
        public void PlayBack() { PlaySfx("sfx_back", 0.65f); }

        /// <summary>Build a click track (used for custom BPM charts / chart-lab previews).</summary>
        public static AudioClip CreateClickTrack(float bpm, float beats, bool loop, string name = "Metronome")
        {
            int sr = 44100;
            int n = Mathf.Max(1, Mathf.CeilToInt(beats * 60f / Mathf.Max(1f, bpm) * sr));
            var data = new float[n];
            float spb = 60f / bpm;
            int beatCount = Mathf.CeilToInt(beats);
            for (int b = 0; b < beatCount; b++)
            {
                int start = Mathf.RoundToInt(b * spb * sr);
                bool accent = (b % 4) == 0;
                float freq = accent ? 1080f : 780f;
                float amp = accent ? 0.56f : 0.34f;
                int len = Mathf.Min((int)(0.065f * sr), n - start);
                for (int i = 0; i < len; i++)
                {
                    float t = i / (float)sr;
                    float env = Mathf.Exp(-t * 68f) * Mathf.Min(1f, t * 1600f);
                    data[start + i] += Mathf.Sin(2f * Mathf.PI * freq * t) * amp * env;
                }
            }
            var clip = AudioClip.Create(name, n, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        /// <summary>v42: metronome following a chart's piecewise BPM segments from startBeat.</summary>
        public static AudioClip CreateClickTrack(ChartData chart, float startBeat, float beats, string name = "MetronomeMap")
        {
            if (chart == null) return CreateClickTrack(120f, beats, false, name);
            int sr = 44100;
            double origin = chart.SecondsAtBeat(startBeat);
            double duration = Mathf.Max(0.05f, chart.SecondsAtBeat(startBeat + beats) - (float)origin);
            int n = Mathf.Max(1, Mathf.CeilToInt((float)duration * sr));
            var data = new float[n];
            int firstBeat = Mathf.CeilToInt(startBeat - 0.0001f);
            int lastBeat = Mathf.FloorToInt(startBeat + beats + 0.0001f);
            for (int b = firstBeat; b <= lastBeat; b++)
            {
                int start = Mathf.RoundToInt((chart.SecondsAtBeat(b) - (float)origin) * sr);
                if (start < 0 || start >= n) continue;
                bool accent = ((b % 4) + 4) % 4 == 0;
                float freq = accent ? 1080f : 780f;
                float amp = accent ? 0.56f : 0.34f;
                int len = Mathf.Min((int)(0.065f * sr), n - start);
                for (int i = 0; i < len; i++)
                {
                    float t = i / (float)sr;
                    float env = Mathf.Exp(-t * 68f) * Mathf.Min(1f, t * 1600f);
                    data[start + i] += Mathf.Sin(2f * Mathf.PI * freq * t) * amp * env;
                }
            }
            var clip = AudioClip.Create(name, n, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
