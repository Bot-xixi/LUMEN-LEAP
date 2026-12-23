using System;
using System.IO;
using UnityEngine;
using GLTFast;

namespace LumenLeap
{
    /// <summary>
    /// v33: DeepFish3D rigged avatar (CC0 character + base-6 CC0 clips only). Loads the bundled GLB asynchronously
    /// and supplies the legacy Animation component. PlayerAvatar keeps its 2D sprites as a fallback until Ready.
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
                string path = Path.Combine(Application.streamingAssetsPath, "DeepFish3D", "dafeiyu_cc0.glb");
                _gltf = new GltfImport();
                var settings = new ImportSettings { AnimationMethod = AnimationMethod.Legacy };
                bool ok = await _gltf.LoadGltfBinary(File.ReadAllBytes(path), new Uri(path), settings);
                if (!ok) { Failed = true; Info = "load=false"; Debug.LogWarning("[LumenLeap] DeepFish3D load failed"); return; }
                var instantiator = new GameObjectInstantiator(_gltf, transform);
                bool inst = await _gltf.InstantiateMainSceneAsync(instantiator);
                if (!inst) { Failed = true; Info = "instantiate=false"; Debug.LogWarning("[LumenLeap] DeepFish3D instantiate failed"); return; }
                _anim = instantiator.SceneInstance.LegacyAnimation;
                foreach (var t in GetComponentsInChildren<Transform>(true))
                {
                    if (t.name == "hand_l") HandLeft = t;
                    else if (t.name == "hand_r") HandRight = t;
                }
                // glTFast material generation needs its built-in shaders which are stripped from the player build.
                // Remap to our own unlit shader with the CC0 textures extracted from the same GLB.
                await System.Threading.Tasks.Task.Yield();
                int replaced = ApplyAvatarMaterials();
                transform.localScale = Vector3.one * BackScale;
                transform.localPosition = new Vector3(0f, BackLocalY, 0f);
                transform.localRotation = Quaternion.identity;
                Ready = true;
                Info = "load=True inst=True anim=" + (_anim != null) + " mats=" + replaced +
                       " handL=" + (HandLeft != null) + " handR=" + (HandRight != null);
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
                    }
                    var nm = new Material(shader);
                    nm.name = rend.name + "_DeepFish";
                    nm.mainTexture = tex;
                    nm.SetColor("_Color", col);
                    mats[mi] = nm;
                    replaced++;
                }
                rend.sharedMaterials = mats;
            }
            return replaced;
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
            }
            if (!Mathf.Approximately(_lastSpeed, animSpeed))
            {
                _lastSpeed = animSpeed;
                var st = _anim[_clip];
                if (st != null) st.speed = animSpeed;
            }
        }

        /// <summary>Dev-QA: world-space hand-bone positions for checking that the blades are attached to the model hands.</summary>
        public string DevHandsProbe()
        {
            if (HandLeft == null || HandRight == null) return "missing hand bones";
            return "L=" + HandLeft.position.x.ToString("0.000") + "," + HandLeft.position.y.ToString("0.000") + "," + HandLeft.position.z.ToString("0.000") +
                   " R=" + HandRight.position.x.ToString("0.000") + "," + HandRight.position.y.ToString("0.000") + "," + HandRight.position.z.ToString("0.000");
        }
    }
}
