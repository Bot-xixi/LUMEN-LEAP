using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using UnityEngine;
using GLTFast;

namespace LumenLeap
{
    /// <summary>
    /// DeepFish3D rigged avatar (CC0 character + base-6 CC0 clips only). v36 preloads the shared GltfImport once,
    /// adds a procedural run-cycle overlay, and the 2D sprite is used only for the main-menu cover (gameplay is 3D-only).
    /// </summary>
    public class DeepFish3DModel : MonoBehaviour
    {
        public bool Ready;
        public bool Failed;
        public string Info = "";
        public Transform HandLeft { get; private set; }
        public Transform HandRight { get; private set; }
        private GltfImport _gltf;
        private Animation _anim;
        private string _clip = "";
        private bool _yawSet;
        private bool _front;
        private float _lastSpeed = float.NaN;
        private static GltfImport s_SharedGltf;
        private static Task<bool> s_LoadTask;
        public const float RunPhaseSpeed = 12.5f;
        private Transform _armL, _armR, _forearmL, _forearmR, _thighL, _thighR, _legL, _legR, _footL, _footR, _spine;
        private Quaternion _thighLRest, _thighRRest, _legLRest, _legRRest, _footLRest, _footRRest;
        private bool _runPoseApplied;
        private readonly List<Material> _ownedMaterials = new List<Material>();
        private readonly List<Renderer> _winterRenderers = new List<Renderer>();
        private readonly List<Renderer> _navyOnlyRenderers = new List<Renderer>();
        private bool _outfitApplied, _outfitWinter;
        public bool WinterOutfit => _outfitWinter;
        public int WinterPartCount => _winterRenderers.Count;

        /// <summary>Load the GLB once at app start so gameplay can instantiate the 3D avatar synchronously without a 2D flash.</summary>
        public static void Prewarm()
        {
            bool shouldRetry = s_LoadTask == null ||
                (s_LoadTask.IsCompleted && (s_LoadTask.IsFaulted || s_LoadTask.IsCanceled ||
                 (s_LoadTask.Status == TaskStatus.RanToCompletion && !s_LoadTask.Result)));
            if (shouldRetry) s_LoadTask = LoadSharedAsync();
        }

        private static async Task<bool> LoadSharedAsync()
        {
            try
            {
                string path = Path.Combine(Application.streamingAssetsPath, "DeepFish3D", "dafeiyu_cc0.glb");
                var gltf = new GltfImport();
                var settings = new ImportSettings { AnimationMethod = AnimationMethod.Legacy };
                bool ok = await gltf.LoadGltfBinary(File.ReadAllBytes(path), new Uri(path), settings);
                if (!ok) { Debug.LogWarning("[LumenLeap] DeepFish3D preload failed"); return false; }
                s_SharedGltf = gltf;
                Debug.Log("[LumenLeap] DeepFish3D prewarm ready");
                return true;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[LumenLeap] DeepFish3D preload exception " + e);
                return false;
            }
        }

        // v33: calibrated to the visible alpha bounds of the old 512px sprites (PPU 100, PlayerAvatar root scale 0.52).
        // The front idle visible box is ~2.465 world high; the rear running/idle box is ~2.61 high with the tail drop.
        // Model rest bounds are 0.92 x 1.23 x 0.78; these constants make the new 3D silhouette occupy the same spot.
        private const float FrontScale = 3.885f;
        private const float FrontLocalY = -2.308f;
        private const float BackScale = 4.08f;
        private const float BackLocalY = -2.56f;

        async void Start()
        {
            try
            {
                var owner = GetComponentInParent<PlayerAvatar>();
                if (owner != null && owner.FrontShowcase) { Info = "cover2D"; return; }
                Prewarm();
                bool ok = await s_LoadTask;
                if (!ok || s_SharedGltf == null) { Failed = true; Info = "load=false"; Debug.LogWarning("[LumenLeap] DeepFish3D load failed"); return; }
                _gltf = s_SharedGltf;
                var instantiator = new GameObjectInstantiator(_gltf, transform);
                bool inst = await _gltf.InstantiateMainSceneAsync(instantiator);
                if (!inst) { Failed = true; Info = "instantiate=false"; Debug.LogWarning("[LumenLeap] DeepFish3D instantiate failed"); return; }
                _anim = instantiator.SceneInstance.LegacyAnimation;
                foreach (var t in GetComponentsInChildren<Transform>(true))
                {
                    if (t.name == "hand_l") HandLeft = t;
                    else if (t.name == "hand_r") HandRight = t;
                    else if (t.name == "arm_fk_l") _armL = t;
                    else if (t.name == "arm_fk_r") _armR = t;
                    else if (t.name == "forearm_fk_l") _forearmL = t;
                    else if (t.name == "forearm_fk_r") _forearmR = t;
                    else if (t.name == "thigh_fk_l") _thighL = t;
                    else if (t.name == "thigh_fk_r") _thighR = t;
                    else if (t.name == "leg_fk_l") _legL = t;
                    else if (t.name == "leg_fk_r") _legR = t;
                    else if (t.name == "foot_l") _footL = t;
                    else if (t.name == "foot_r") _footR = t;
                    else if (t.name == "spine_02_x") _spine = t;
                }
                if (_thighL != null) _thighLRest = _thighL.localRotation;
                if (_thighR != null) _thighRRest = _thighR.localRotation;
                if (_legL != null) _legLRest = _legL.localRotation;
                if (_legR != null) _legRRest = _legR.localRotation;
                if (_footL != null) _footLRest = _footL.localRotation;
                if (_footR != null) _footRRest = _footR.localRotation;
                // glTFast material generation needs its built-in shaders which are stripped from the player build.
                // Remap to our own unlit shader with the CC0 textures extracted from the same GLB.
                await System.Threading.Tasks.Task.Yield();
                int replaced = ApplyAvatarMaterials();
                SetOutfit(GameApp.Instance != null ? GameApp.Instance.SkinId : "whale_default");
                transform.localScale = Vector3.one * BackScale;
                transform.localPosition = new Vector3(0f, BackLocalY, 0f);
                transform.localRotation = Quaternion.identity;
                Ready = true;
                Info = "load=True inst=True anim=" + (_anim != null) + " mats=" + replaced +
                       " handL=" + (HandLeft != null) + " handR=" + (HandRight != null) +
                       " runBones=" + (_thighL != null && _thighR != null && _legL != null && _legR != null && _armL != null && _armR != null);
                if (_anim != null) { _anim.Play("idle"); _clip = "idle"; }
                Debug.Log("[LumenLeap] DeepFish3D ready " + Info);
            }
            catch (Exception e)
            {
                Failed = true;
                Info = "EX:" + e.GetType().Name + ":" + e.Message;
                Debug.LogWarning("[LumenLeap] DeepFish3D exception " + e);
            }
        }

        private int ApplyAvatarMaterials()
        {
            var shader = Shader.Find("LumenLeap/DeepFishAvatar");
            if (shader == null) return 0;
            int replaced = 0;
            foreach (var rend in GetComponentsInChildren<Renderer>(true))
            {
                var mats = rend.sharedMaterials;
                for (int mi = 0; mi < mats.Length; mi++)
                {
                    Texture tex = null;
                    Color col = Color.white;
                    switch (rend.name)
                    {
                        case "Head": tex = Resources.Load<Texture2D>("DeepFish3D/tex_skin"); break;
                        case "Skin0": tex = Resources.Load<Texture2D>("DeepFish3D/tex_body0"); break;
                        case "Skin1": tex = Resources.Load<Texture2D>("DeepFish3D/tex_body1"); break;
                        case "Expression": tex = Resources.Load<Texture2D>("DeepFish3D/tex_faces"); break;
                        case "hair": case "cheek_l": case "cheek_r": tex = Resources.Load<Texture2D>("DeepFish3D/tex_hair"); break;
                        case "dress": tex = Resources.Load<Texture2D>("DeepFish3D/tex_dress"); break;
                        case "hat": tex = Resources.Load<Texture2D>("DeepFish3D/tex_hat"); break;
                        case "shoe_l": case "shoe_r": tex = Resources.Load<Texture2D>("DeepFish3D/tex_shoe"); break;
                        case "tail": tex = Resources.Load<Texture2D>("DeepFish3D/tex_tail"); break;
                        case "ahoge": col = new Color(0.052f, 0.087f, 0.285f, 1f); break;
                        case "WinterSweater": tex = Resources.Load<Texture2D>("DeepFish3D/tex_winter_sweater"); break;
                        case "WinterSkirt": tex = Resources.Load<Texture2D>("DeepFish3D/tex_winter_skirt"); break;
                        case "WinterHat": tex = Resources.Load<Texture2D>("DeepFish3D/tex_winter_hat"); break;
                        case "WinterBag": tex = Resources.Load<Texture2D>("DeepFish3D/tex_winter_bag"); break;
                        case "WinterBootL": case "WinterBootR": tex = Resources.Load<Texture2D>("DeepFish3D/tex_winter_shoes"); break;
                        case "WinterStrap": col = new Color(0.161f, 0.204f, 0.412f, 1f); break;
                    }
                    var nm = new Material(shader);
                    nm.name = rend.name + "_DeepFish";
                    nm.mainTexture = tex;
                    nm.SetColor("_Color", col);
                    mats[mi] = nm;
                    _ownedMaterials.Add(nm);
                    replaced++;
                }
                rend.sharedMaterials = mats;
                if (rend.name.StartsWith("Winter", StringComparison.Ordinal)) _winterRenderers.Add(rend);
                else if (rend.name == "dress" || rend.name == "hat" || rend.name == "shoe_l" || rend.name == "shoe_r") _navyOnlyRenderers.Add(rend);
            }
            return replaced;
        }

        /// <summary>v48: DeepFish3D whale-winter wardrobe. Hide only the three navy garments + shoes; the base face/hair/tail stay.</summary>
        public void SetOutfit(string skinId)
        {
            bool winter = string.Equals(skinId, "whale_winter", StringComparison.OrdinalIgnoreCase);
            if (_outfitApplied && winter == _outfitWinter) return;
            _outfitApplied = true; _outfitWinter = winter;
            for (int i = 0; i < _winterRenderers.Count; i++) if (_winterRenderers[i] != null) _winterRenderers[i].gameObject.SetActive(winter);
            for (int i = 0; i < _navyOnlyRenderers.Count; i++) if (_navyOnlyRenderers[i] != null) _navyOnlyRenderers[i].gameObject.SetActive(!winter);
            Debug.Log("[LumenLeap] v48 outfit=" + (winter ? "whale_winter" : "whale_default") + " winterParts=" + _winterRenderers.Count + " navyParts=" + _navyOnlyRenderers.Count);
        }

        public string DevWinterMeshProbe()
        {
            var sb = new System.Text.StringBuilder();
            for (int i = 0; i < _winterRenderers.Count; i++)
            {
                var r = _winterRenderers[i]; if (r == null) continue;
                var b = r.bounds;
                if (i > 0) sb.Append(" | ");
                sb.Append(r.name).Append(" y=").Append(b.center.y.ToString("0.00")).Append(" c=").Append(b.center.x.ToString("0.00")).Append(",").Append(b.center.z.ToString("0.00"))
                    .Append(" size=").Append(b.size.x.ToString("0.00")).Append("x").Append(b.size.y.ToString("0.00")).Append("x").Append(b.size.z.ToString("0.00"));
            }
            return sb.ToString();
        }

        /// <summary>Called every PlayerAvatar.Update. Only idle/wave/nod/jump/spin/tilt are used (CC0 base clips).</summary>
        public void Sync(AvatarMode mode, bool frontShowcase, float animSpeed)
        {
            if (!Ready || _anim == null) return;
            if (_front != frontShowcase || !_yawSet)
            {
                _front = frontShowcase;
                _yawSet = true;
                // The GLB faces +Z (away from the chase camera). The menu looks at her from behind the chase camera too,
                // so turn only the showcase 180° around Y to show her face; gameplay keeps the natural back view.
                transform.localScale = Vector3.one * (frontShowcase ? FrontScale : BackScale);
                transform.localPosition = new Vector3(0f, frontShowcase ? FrontLocalY : BackLocalY, 0f);
                transform.localRotation = Quaternion.Euler(0f, frontShowcase ? 180f : 0f, 0f);
            }
            string target = "idle";
            if (!frontShowcase)
            {
                if (mode == AvatarMode.Jump) target = "jump";
                else if (mode == AvatarMode.Fall) target = "tilt";
            }
            if (target != _clip)
            {
                _clip = target;
                _anim.Play(target);
                _lastSpeed = float.NaN;
                if (target == "idle")
                {
                    // idle does not key the leg chains; clear whatever the previous jump clip left there.
                    if (_legL != null) _legL.localRotation = _legLRest;
                    if (_legR != null) _legR.localRotation = _legRRest;
                    if (_footL != null) _footL.localRotation = _footLRest;
                    if (_footR != null) _footR.localRotation = _footRRest;
                }
            }
            float effectiveSpeed = animSpeed * (mode == AvatarMode.Run && !frontShowcase ? 1.22f : 1f);
            if (!Mathf.Approximately(_lastSpeed, effectiveSpeed))
            {
                _lastSpeed = effectiveSpeed;
                var st = _anim[_clip];
                if (st != null) st.speed = effectiveSpeed;
            }
        }

        /// <summary>v36: procedural run overlay, applied after legacy Animation evaluation. Thighs swing alternately
        /// around the model's lateral axis (rest-pose * world delta), knees flex on the forward/recovery swing and the
        /// arms counter-swing opposite the legs. Jump/tilt clips keep their own full-body poses.</summary>
        public void ApplyProceduralPose(AvatarMode mode, float animTime)
        {
            bool run = Ready && !_front && mode == AvatarMode.Run && _thighL != null && _thighR != null && _legL != null && _legR != null;
            if (!run)
            {
                if (_runPoseApplied)
                {
                    if (_thighL != null) _thighL.localRotation = _thighLRest;
                    if (_thighR != null) _thighR.localRotation = _thighRRest;
                    if (_legL != null && _clip != "jump") _legL.localRotation = _legLRest;
                    if (_legR != null && _clip != "jump") _legR.localRotation = _legRRest;
                    if (_footL != null && _clip != "jump") _footL.localRotation = _footLRest;
                    if (_footR != null && _clip != "jump") _footR.localRotation = _footRRest;
                    _runPoseApplied = false;
                }
                return;
            }
            _runPoseApplied = true;
            Vector3 axis = transform.right;
            float phase = animTime * RunPhaseSpeed;
            float s = Mathf.Sin(phase);
            float thighL = s * 35f;
            float thighR = -s * 35f;
            float kneeL = 8f + Mathf.Max(0f, -s) * 56f;
            float kneeR = 8f + Mathf.Max(0f, s) * 56f;
            _thighL.localRotation = _thighLRest;
            _thighR.localRotation = _thighRRest;
            _thighL.rotation = Quaternion.AngleAxis(thighL, axis) * _thighL.rotation;
            _thighR.rotation = Quaternion.AngleAxis(thighR, axis) * _thighR.rotation;
            _legL.localRotation = _legLRest;
            _legR.localRotation = _legRRest;
            _legL.rotation = Quaternion.AngleAxis(kneeL, axis) * _legL.rotation;
            _legR.rotation = Quaternion.AngleAxis(kneeR, axis) * _legR.rotation;
            if (_footL != null) { _footL.localRotation = _footLRest; _footL.rotation = Quaternion.AngleAxis(-(thighL + kneeL) * 0.42f, axis) * _footL.rotation; }
            if (_footR != null) { _footR.localRotation = _footRRest; _footR.rotation = Quaternion.AngleAxis(-(thighR + kneeR) * 0.42f, axis) * _footR.rotation; }
            // The idle clip has already authored the arms this frame; add a counter-swing on top in world space.
            // v37: also abduct the arms outward so the hands (and therefore both sword grips) clear the hair silhouette
            // in the rear-camera view. This is what makes the blades read as held rather than emerging from the back.
            Vector3 fwd = transform.forward;
            if (_armL != null)
            {
                _armL.rotation = Quaternion.AngleAxis(-s * 34f, axis) * _armL.rotation;
                _armL.rotation = Quaternion.AngleAxis(-55f, fwd) * _armL.rotation;
            }
            if (_armR != null)
            {
                _armR.rotation = Quaternion.AngleAxis(s * 34f, axis) * _armR.rotation;
                _armR.rotation = Quaternion.AngleAxis(55f, fwd) * _armR.rotation;
            }
            if (_spine != null) _spine.rotation = Quaternion.AngleAxis(7f, axis) * _spine.rotation;
        }

        /// <summary>Dev-QA: world-space hand-bone positions for checking that the blades are attached to the model hands.</summary>
        public string DevHandsProbe()
        {
            if (HandLeft == null || HandRight == null) return "missing hand bones";
            return "L=" + HandLeft.position.x.ToString("0.000") + "," + HandLeft.position.y.ToString("0.000") + "," + HandLeft.position.z.ToString("0.000") +
                   " R=" + HandRight.position.x.ToString("0.000") + "," + HandRight.position.y.ToString("0.000") + "," + HandRight.position.z.ToString("0.000");
        }

        public string DevRunProbe()
        {
            if (_thighL == null || _legL == null || _armL == null) return "noRunBones";
            return "thighL=" + _thighL.rotation.eulerAngles.x.ToString("0.0") + " thighR=" + _thighR.rotation.eulerAngles.x.ToString("0.0") +
                   " armL=" + _armL.rotation.eulerAngles.x.ToString("0.0") + " armR=" + _armR.rotation.eulerAngles.x.ToString("0.0") +
                   " footL=" + _footL.position.x.ToString("0.00") + "," + _footL.position.y.ToString("0.00") + "," + _footL.position.z.ToString("0.00") +
                   " footR=" + _footR.position.x.ToString("0.00") + "," + _footR.position.y.ToString("0.00") + "," + _footR.position.z.ToString("0.00");
        }

        private void OnDestroy()
        {
            for (int i = 0; i < _ownedMaterials.Count; i++)
                if (_ownedMaterials[i] != null) Destroy(_ownedMaterials[i]);
            _ownedMaterials.Clear();
        }
    }
}
