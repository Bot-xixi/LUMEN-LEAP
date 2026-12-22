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
        private readonly Dictionary<string, AudioClip> _clips = new Dictionary<string, AudioClip>();
        private string _currentPreview = "";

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
            ApplySettings();
        }

        public void ApplySettings()
        {
            var s = SaveSystem.Settings;
            AudioListener.volume = Mathf.Clamp01(s.master);
            if (_preview != null) _preview.volume = Mathf.Clamp01(s.music) * 0.52f;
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

        /// <summary>v9: import a user song file (mp3 / ogg / wav) as an AudioClip and cache it under its absolute path.</summary>
        public IEnumerator LoadAudioFileRoutine(string path, Action<AudioClip, string> done = null)
        {
            if (HasClip(path)) { if (done != null) done(_clips[path], null); yield break; }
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
                _clips[path] = clip;
                if (done != null) done(clip, null);
            }
        }

        public void PlayPreview(ChartData chart, bool restartIfSame = false)
        {
            if (chart == null) return;
            var clip = Clip(chart.audioName);
            if (clip == null)
            {
                StopPreview();
                return;
            }
            if (!restartIfSame && _currentPreview == chart.audioName && _preview.isPlaying) return;
            _currentPreview = chart.audioName;
            _preview.Stop();
            _preview.clip = clip;
            _preview.loop = true;
            _preview.time = Mathf.Min(clip.length * 0.3f, 8f);
            _preview.volume = Mathf.Clamp01(SaveSystem.Settings.music) * 0.52f;
            _preview.Play();
        }

        public void StopPreview()
        {
            if (_preview != null) _preview.Stop();
            _currentPreview = "";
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
    }
}
