using UnityEngine;

namespace LumenLeap
{
    public enum AvatarMode { Idle, Run, Jump, Fall }

    /// <summary>
    /// The chibi blue-haired whale girl runner (cut out from the user's
    /// three-view sheet). Gameplay shows her REAR view because the camera runs
    /// behind her; the main menu uses a front-facing showcase idle pose.
    /// Equipped with a short cyan left saber and red right saber.
    /// </summary>
    public class PlayerAvatar : MonoBehaviour
    {
        public const float BodyScale = 0.52f;
        public const float BodyCenterY = 1.20f;
        // v11: these are positions relative to the avatar ROOT, whose transform is also the body SpriteRenderer
        // (scale BodyScale, localPosition BodyCenterY). Pixel hands 178/332,338 on the 512px sheet with 100 ppu
        // -> root-local x -0.78 / +0.76, y -0.82. The old positive values landed at the temples instead.
        public const float HandOffsetXLeft = 0.78f;
        public const float HandOffsetXRight = 0.76f;
        public const float HandOffsetY = -0.82f;
        public const float HandOffsetXBackLeft = 0.78f;
        public const float HandOffsetXBackRight = 0.76f;
        public const float HandOffsetYBack = -0.82f;  // same local grip; BackBodyDrop already moves the whole root
        public const float BackBodyDrop = -0.104f;    // 20 sprite px in world units
        /// <summary>True only for the menu stage: front-facing portrait showcase, never runs backwards.</summary>
        public bool FrontShowcase = false;
        /// <summary>0 freezes the pose clock (static countdown scene); 1 is the normal animation rate.</summary>
        public float AnimSpeed = 1f;
        /// <summary>+1 falls to the runner's left, -1 to the right (v2 outward slide).</summary>
        public float FallRotSign = 1f;
        private const float RestLeft = 24f;
        private const float RestRight = -24f;
        private const float BackRest = 32f;           // wider idle angle so the blades peek out from behind the hair
        private const float BackSwing = 72f;
        private const float BladeScale = 0.30f;       // local to the .52-scaled avatar root -> ~.84 world height
        // Forward/depth slash: blades sweep INWARD toward the front and are foreshortened,
        // instead of flinging down/behind the runner.
        private const float SwingLeft = -34f;
        private const float SwingRight = 34f;
        private const float AttackDuration = 0.23f;
        private const float SlashArcDuration = 0.28f;

        private SpriteRenderer _body;
        private DeepFish3DModel _model3d;
        private bool _logged3DBounds;
        private bool _loggedHandAttach;
        private SpriteRenderer _bladeL, _bladeR;
        private SpriteRenderer _glowL, _glowR;
        private SpriteRenderer _slashArcL, _slashArcR;
        private float _slashArcTimeL = -1f, _slashArcTimeR = -1f;
        private TrailRenderer _trailL, _trailR;
        private SpriteRenderer _shadow;
        private AvatarMode _mode = AvatarMode.Idle;
        private float _modeTime;
        private float _animTime;
        private float _atkL = -1f, _atkR = -1f;
        private float _bodyBob;
        private float _sway;
        private string _lastBodySprite = "";
        public bool IsAttacking => _atkL >= 0f || _atkR >= 0f;

        public static PlayerAvatar Create(Transform parent, string name = "Avatar")
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            return go.AddComponent<PlayerAvatar>();
        }

        private void Awake()
        {
            _body = gameObject.AddComponent<SpriteRenderer>();
            _body.sprite = ArtLib.Spr("fish_idle_0");
            _body.sortingOrder = 20;
            transform.localPosition = Vector3.zero;

            _bladeL = MakeBlade("BladeBlue", "blade_blue", new Vector3(-HandOffsetXLeft, HandOffsetY, 0f), 24, out _trailL, new Color(0.35f, 0.90f, 1f, 1f), out _glowL);
            _bladeR = MakeBlade("BladeRed", "blade_red", new Vector3(HandOffsetXRight, HandOffsetY, 0f), 25, out _trailR, new Color(1f, 0.32f, 0.44f, 1f), out _glowR);
            _slashArcL = MakeSlashArc("SlashArcBlue", "slash_arc", 22);
            _slashArcR = MakeSlashArc("SlashArcRed", "slash_arc", 23);
            ApplyAngles(RestLeft, RestRight);
            // v33: use the rigged DeepFish3D model when available; the original sprite stays as a fallback until the
            // GLB has loaded (and if loading ever fails, the game keeps the old look).
            var modelGo = new GameObject("DeepFish3DModel");
            modelGo.transform.SetParent(transform, false);
            _model3d = modelGo.AddComponent<DeepFish3DModel>();
        }

        /// <summary>Bright crescent slash flash shown in front of the character on every hand swing (manual or autoplay).</summary>
        private SpriteRenderer MakeSlashArc(string name, string tex, int order)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            go.transform.localPosition = new Vector3(0f, 0.05f, 0f); // root origin == body-sprite centre
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = ArtLib.Spr(tex);
            sr.sharedMaterial = ArtLib.GlowMat(tex);
            sr.sortingOrder = order;
            sr.color = new Color(1f, 1f, 1f, 0f);
            go.SetActive(false);
            return sr;
        }

        private void UpdateSlashArc(ref float t, SpriteRenderer arc, bool left, float dt)
        {
            if (arc == null || t < 0f) return;
            t += dt;
            float u = Mathf.Clamp01(t / SlashArcDuration);
            if (u >= 1f)
            {
                t = -1f;
                arc.gameObject.SetActive(false);
                return;
            }
            arc.gameObject.SetActive(true);
            Color c = left ? new Color(0.42f, 0.92f, 1f, 1f) : new Color(1f, 0.36f, 0.50f, 1f);
            c.a = Mathf.Sin(u * Mathf.PI) * 0.95f;
            arc.color = c;
            float s = Mathf.Lerp(0.52f, 0.98f, Mathf.SmoothStep(0f, 1f, u));
            arc.transform.localScale = new Vector3(s, s, 1f);
            arc.transform.localPosition = new Vector3(0f, 0.05f, 0f);
            arc.transform.localRotation = Quaternion.Euler(0f, 0f, left ? Mathf.Lerp(-62f, 28f, u) : Mathf.Lerp(62f, -28f, u));
        }

        private SpriteRenderer MakeBlade(string name, string tex, Vector3 pos, int order, out TrailRenderer trail, Color trailColor, out SpriteRenderer glow)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            go.transform.localPosition = pos;
            var sr = go.AddComponent<SpriteRenderer>();
            // 裁掉贴图底部 11% 的手柄（原来握点以下的手柄会浮在人物外面）。
            // 新 sprite 的 rect 从握点起，pivot 放在底边 -> 只画从握点到剑尖的剑身。
            var texture = ArtLib.Tex(tex);
            if (texture != null)
                sr.sprite = Sprite.Create(texture, new Rect(0f, texture.height * 0.11f, texture.width, texture.height * 0.89f), new Vector2(0.5f, 0f), 100f, 0, SpriteMeshType.FullRect);
            else
                sr.sprite = ArtLib.SprPivot(tex, 0.5f, 0.11f);
            sr.sortingOrder = order;
            sr.color = Color.white;
            go.transform.localScale = Vector3.one * BladeScale;

            // v4: additive bright core + halo so the blades are clearly luminous against the dark track.
            // (It lives on a child so it follows every swing and foreshortening scale.)
            var glowGo = new GameObject("Glow");
            glowGo.transform.SetParent(go.transform, false);
            glowGo.transform.localPosition = new Vector3(0f, 0f, 0f);
            glowGo.transform.localScale = new Vector3(1.10f, 1.08f, 1f);
            glow = glowGo.AddComponent<SpriteRenderer>();
            glow.sprite = sr.sprite;
            var glowShader = Resources.Load<Shader>("Shaders/Glow");
            if (glowShader != null)
            {
                var gm = new Material(glowShader);
                gm.mainTexture = texture;
                gm.SetColor("_Color", trailColor);
                gm.SetFloat("_Intensity", 1.65f);
                gm.renderQueue = 3008;
                glow.sharedMaterial = gm;
            }
            glow.color = new Color(0.80f, 0.92f, 1f, 0.80f);
            glow.sortingOrder = order + 1;

            var tip = new GameObject("Tip");
            tip.transform.SetParent(go.transform, false);
            tip.transform.localPosition = new Vector3(0f, 5.72f, 0f);
            trail = tip.AddComponent<TrailRenderer>();
            trail.time = 0.22f;
            trail.startWidth = 1.45f;   // local to the 0.24-scaled blade -> visibly thick world-space ribbon
            trail.endWidth = 0.0f;
            trail.minVertexDistance = 0.035f;
            trail.alignment = LineAlignment.View;
            trail.textureMode = LineTextureMode.Stretch;
            trail.numCapVertices = 4;
            trail.sharedMaterial = ArtLib.GlowMat("glow_soft");
            trail.sortingOrder = order - 6;
            trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            trail.receiveShadows = false;
            trail.emitting = false;
            var g = new Gradient();
            g.SetKeys(
                new[] { new GradientColorKey(Color.Lerp(trailColor, Color.white, 0.55f), 0f), new GradientColorKey(trailColor, 0.35f), new GradientColorKey(trailColor, 1f) },
                new[] { new GradientAlphaKey(0.95f, 0f), new GradientAlphaKey(0.55f, 0.4f), new GradientAlphaKey(0f, 1f) });
            trail.colorGradient = g;
            return sr;
        }

        /// <summary>
        /// Gameplay camera is behind the whale girl, so the sabers are held by hands that sit
        /// mostly behind her hair/dress: draw them BELOW the body (partially occluded).
        /// The menu showcase faces the player instead, where blades sit in front of the body.
        /// </summary>
        private void ApplyBladeSorting()
        {
            // v11: draw both sabers above the body in menu AND gameplay. The old back-view orders (18/19)
            // hid the whole swing behind the hair/dress, which is why hits had no visible slash.
            if (_bladeL != null) _bladeL.sortingOrder = 24;
            if (_glowL != null) _glowL.sortingOrder = 25;
            if (_bladeR != null) _bladeR.sortingOrder = 26;
            if (_glowR != null) _glowR.sortingOrder = 27;
            if (_trailL != null) _trailL.sortingOrder = 28;
            if (_trailR != null) _trailR.sortingOrder = 29;
        }

        public void BindShadow(SpriteRenderer shadow)
        {
            _shadow = shadow;
            if (_shadow != null)
            {
                _shadow.transform.SetParent(transform.parent, false);
                _shadow.sortingOrder = 4;
            }
        }

        public void SetMode(AvatarMode mode)
        {
            if (_mode != mode)
            {
                _mode = mode;
                _modeTime = 0f;
            }
        }

        public void ResetPose()
        {
            _mode = AvatarMode.Idle;
            _modeTime = 0f;
            _animTime = 0f;
            _atkL = -1f;
            _atkR = -1f;
            _slashArcTimeL = -1f;
            _slashArcTimeR = -1f;
            if (_slashArcL != null) _slashArcL.gameObject.SetActive(false);
            if (_slashArcR != null) _slashArcR.gameObject.SetActive(false);
            ApplyAngles(FrontShowcase ? RestLeft : BackRest, FrontShowcase ? RestRight : -BackRest);
            if (_trailL != null) { _trailL.emitting = false; _trailL.Clear(); }
            if (_trailR != null) { _trailR.emitting = false; _trailR.Clear(); }
        }

        public void TriggerHand(int color)
        {
            if (_mode == AvatarMode.Fall) return;
            if (color == 0)
            {
                _atkL = 0f;
                _slashArcTimeL = 0f;
                if (_trailL != null) { _trailL.Clear(); _trailL.emitting = true; }
            }
            else
            {
                _atkR = 0f;
                _slashArcTimeR = 0f;
                if (_trailR != null) { _trailR.Clear(); _trailR.emitting = true; }
            }
            // a quick lean sells the impact
            _sway = color == 0 ? -0.10f : 0.10f;
        }

        private void ApplyAngles(float left, float right)
        {
            if (_bladeL != null) _bladeL.transform.localRotation = Quaternion.Euler(0f, 0f, left);
            if (_bladeR != null) _bladeR.transform.localRotation = Quaternion.Euler(0f, 0f, right);
        }

        private void SetBodySprite(string name)
        {
            if (_lastBodySprite == name) return;
            _lastBodySprite = name;
            _body.sprite = ArtLib.Spr(name);
        }

        private void Update()
        {
            float dt = Time.deltaTime * AnimSpeed;
            _animTime += dt;
            _modeTime += dt;
            _sway = Mathf.Lerp(_sway, 0f, 1f - Mathf.Exp(-dt * 16f));

            if (_atkL >= 0f)
            {
                _atkL += dt;
                if (_atkL >= AttackDuration) { _atkL = -1f; if (_trailL != null) _trailL.emitting = false; }
            }
            if (_atkR >= 0f)
            {
                _atkR += dt;
                if (_atkR >= AttackDuration) { _atkR = -1f; if (_trailR != null) _trailR.emitting = false; }
            }
            UpdateSlashArc(ref _slashArcTimeL, _slashArcL, true, dt);
            UpdateSlashArc(ref _slashArcTimeR, _slashArcR, false, dt);

            float restL = FrontShowcase ? RestLeft : BackRest;
            float restR = FrontShowcase ? RestRight : -BackRest;
            float leftAngle = restL + Mathf.Sin(_animTime * 2.2f) * 2.2f;
            float rightAngle = restR - Mathf.Sin(_animTime * 2.2f + 0.8f) * 2.2f;
            if (_mode == AvatarMode.Jump) { leftAngle = 34f; rightAngle = -34f; }
            if (_mode == AvatarMode.Fall) { leftAngle = 62f + Mathf.Sin(_animTime * 15f) * 12f; rightAngle = -62f + Mathf.Cos(_animTime * 14f) * 12f; }
            float pulseL = 0f, pulseR = 0f;
            if (_atkL >= 0f)
            {
                float u = Mathf.Clamp01(_atkL / AttackDuration);
                float p = u < 0.38f ? Mathf.SmoothStep(0f, 1f, u / 0.38f) : 1f - Mathf.SmoothStep(0f, 1f, (u - 0.38f) / 0.62f);
                // back view: swing outward (towards the audience) so the blade is not hidden behind the body at the peak
                leftAngle = Mathf.Lerp(restL, FrontShowcase ? SwingLeft : BackSwing, p);
                pulseL = p;
            }
            if (_atkR >= 0f)
            {
                float u = Mathf.Clamp01(_atkR / AttackDuration);
                float p = u < 0.38f ? Mathf.SmoothStep(0f, 1f, u / 0.38f) : 1f - Mathf.SmoothStep(0f, 1f, (u - 0.38f) / 0.62f);
                rightAngle = Mathf.Lerp(restR, FrontShowcase ? SwingRight : -BackSwing, p);
                pulseR = p;
            }
            ApplyAngles(leftAngle, rightAngle);
            ApplyBladeSorting();
            // 朝 +Z 前方送出时的透视压缩：在 2D Sprite 上用 Y 向缩短（X 不变）近似。
            if (_bladeL != null) _bladeL.transform.localScale = new Vector3(BladeScale, BladeScale * Mathf.Lerp(1f, 0.62f, pulseL), 1f);
            if (_bladeR != null) _bladeR.transform.localScale = new Vector3(BladeScale, BladeScale * Mathf.Lerp(1f, 0.62f, pulseR), 1f);
            float handY = FrontShowcase ? HandOffsetY : HandOffsetYBack;
            float handXL = FrontShowcase ? HandOffsetXLeft : HandOffsetXBackLeft;
            float handXR = FrontShowcase ? HandOffsetXRight : HandOffsetXBackRight;
            if (_bladeL != null) _bladeL.transform.localPosition = new Vector3(-handXL, handY, 0f);
            if (_bladeR != null) _bladeR.transform.localPosition = new Vector3(handXR, handY, 0f);

            // sprite + procedural bounce
            float bob = 0f;
            string prefix = FrontShowcase ? "fish_" : "fish_back_";
            if (_atkL >= 0f && _atkL < 0.17f)
            {
                SetBodySprite(prefix + "swing_blue");
            }
            else if (_atkR >= 0f && _atkR < 0.17f)
            {
                SetBodySprite(prefix + "swing_red");
            }
            else if (FrontShowcase)
            {
                // Menu display pose: faces the player and idles (no running towards camera).
                SetBodySprite(_animTime % 4.1f > 3.92f ? "fish_idle_1" : "fish_idle_0");
                bob = Mathf.Sin(_animTime * 2.2f) * 0.028f;
            }
            else
            {
                switch (_mode)
                {
                    case AvatarMode.Fall:
                        SetBodySprite("fish_back_fail");
                        break;
                    case AvatarMode.Jump:
                        SetBodySprite("fish_back_jump");
                        break;
                    case AvatarMode.Run:
                        SetBodySprite("fish_back_run_" + (Mathf.FloorToInt(_animTime * 16f) & 7));
                        bob = Mathf.Abs(Mathf.Sin(_animTime * 17.27f)) * 0.035f;
                        break;
                    default:
                        SetBodySprite(_animTime % 4.1f > 3.92f ? "fish_back_idle_1" : "fish_back_idle_0");
                        bob = Mathf.Sin(_animTime * 2.2f) * 0.028f;
                        break;
                }
            }
            _bodyBob = Mathf.Lerp(_bodyBob, bob, 1f - Mathf.Exp(-dt * 30f));

            float rotZ = _sway * 32f;
            if (_mode == AvatarMode.Fall)
            {
                rotZ = -32f * FallRotSign * Mathf.Clamp01(_modeTime * 1.35f) + Mathf.Sin(_animTime * 13f) * 5f;
            }
            else if (_mode == AvatarMode.Jump)
            {
                rotZ += 4f;
            }
            transform.localRotation = Quaternion.Lerp(transform.localRotation, Quaternion.Euler(0f, 0f, rotZ), 1f - Mathf.Exp(-dt * 16f));
            transform.localPosition = new Vector3(_sway * 0.55f, _bodyBob, 0f);
            _body.transform.localPosition = new Vector3(0f, BodyCenterY + (FrontShowcase ? 0f : BackBodyDrop), 0f);
            _body.transform.localScale = Vector3.one * BodyScale;

            if (_model3d != null)
            {
                if (_model3d.Ready)
                {
                    if (_body.enabled) _body.enabled = false;
                    _model3d.Sync(_mode, FrontShowcase, AnimSpeed);
                    if (!_logged3DBounds)
                    {
                        _logged3DBounds = true;
                        Bounds mb = new Bounds();
                        bool first = true;
                        foreach (var mr in _model3d.GetComponentsInChildren<Renderer>(true))
                        {
                            if (first) { mb = mr.bounds; first = false; } else mb.Encapsulate(mr.bounds);
                        }
                        Debug.Log("[LumenLeap] v33 avatarBounds sprite=" + _body.bounds.size.x.ToString("0.00") + "x" + _body.bounds.size.y.ToString("0.00") +
                                  " spriteCenter=" + _body.bounds.center + " model=" + mb.size.x.ToString("0.00") + "x" + mb.size.y.ToString("0.00") + "x" + mb.size.z.ToString("0.00") +
                                  " modelCenter=" + mb.center + " modelMinY=" + mb.min.y.ToString("0.000") + " modelMaxY=" + mb.max.y.ToString("0.000"));
                    }
                }
                else if (_model3d.Failed && !_body.enabled) _body.enabled = true;
            }

            if (_shadow != null)
            {
                float h = Mathf.Max(0f, transform.parent != null ? transform.parent.position.y : 0f);
                float f = Mathf.Clamp01(1f - h / 5f);
                var c = _shadow.color;
                c.a = Mathf.Lerp(0.16f, 0.48f, f);
                _shadow.color = c;
                _shadow.transform.localScale = new Vector3(Mathf.Lerp(0.6f, 1.15f, f), Mathf.Lerp(0.22f, 0.46f, f), 1f);
                _shadow.transform.localPosition = new Vector3((transform.parent != null ? transform.parent.localPosition.x : 0f), 0.035f, 0f);
            }
        }

        /// <summary>
        /// v35: the right/left blade sprites are children of the avatar root so they stay on the gameplay sorting layer.
        /// After the legacy bone animation evaluates (Update → Animation → LateUpdate), move each blade's bottom grip
        /// onto the matching DeepFish3D hand bone's world position (converted back into avatar-root space).
        /// </summary>
        private void LateUpdate()
        {
            if (_model3d == null || !_model3d.Ready || _model3d.HandLeft == null || _model3d.HandRight == null) return;
            // FrontShowcase turns the model 180° around Y, which swaps anatomical left/right on screen. Keep the
            // established blue-blade-on-screen-left / red-on-screen-right layout by swapping the hand targets there.
            Transform blueHand = FrontShowcase ? _model3d.HandRight : _model3d.HandLeft;
            Transform redHand = FrontShowcase ? _model3d.HandLeft : _model3d.HandRight;
            // The 3D avatar now writes depth. Keep the blade sprites on the same screen projection as the hand but a
            // little closer to the camera, so the grip stays in the palm and the blade is not hidden by the model.
            Vector3 leftLocal = transform.InverseTransformPoint(blueHand.position);
            Vector3 rightLocal = transform.InverseTransformPoint(redHand.position);
            float leftScaled = 1f, rightScaled = 1f;
            if (_bladeL != null)
            {
                _bladeL.transform.position = blueHand.position;
                leftScaled = PushBladeInFront(_bladeL.transform);
                _bladeL.transform.localScale *= leftScaled;
                leftLocal = _bladeL.transform.localPosition;
            }
            if (_bladeR != null)
            {
                _bladeR.transform.position = redHand.position;
                rightScaled = PushBladeInFront(_bladeR.transform);
                _bladeR.transform.localScale *= rightScaled;
                rightLocal = _bladeR.transform.localPosition;
            }
            // Slash arcs are world-space sprites too; put them a little in front of the 3D mesh for the same reason.
            if (_slashArcL != null && _slashArcL.gameObject.activeSelf)
            {
                float sk = PushBladeInFront(_slashArcL.transform);
                _slashArcL.transform.localScale *= sk;
            }
            if (_slashArcR != null && _slashArcR.gameObject.activeSelf)
            {
                float sk = PushBladeInFront(_slashArcR.transform);
                _slashArcR.transform.localScale *= sk;
            }
            if (!_loggedHandAttach)
            {
                _loggedHandAttach = true;
                Debug.Log("[LumenLeap] v35 handAttach blueBone=" + blueHand.name + " blueBladeLocal=" + leftLocal.x.ToString("0.000") + "," + leftLocal.y.ToString("0.000") +
                          " redBone=" + redHand.name + " redBladeLocal=" + rightLocal.x.ToString("0.000") + "," + rightLocal.y.ToString("0.000") +
                          " depthScale=" + leftScaled.ToString("0.00") + "/" + rightScaled.ToString("0.00") + " " + _model3d.DevHandsProbe());
            }
        }

        /// <summary>Move a sprite along the camera ray to the same screen point but nearer; return its perspective size compensation.</summary>
        private float PushBladeInFront(Transform sprite)
        {
            var app = GameApp.Instance;
            Camera cam = app != null ? app.MainCamera : Camera.main;
            if (cam == null) return 1f;
            Vector3 camPos = cam.transform.position;
            Vector3 ray = sprite.position - camPos;
            float dist = ray.magnitude;
            if (dist < 0.2f) return 1f;
            float k = Mathf.Clamp((dist - 1.45f) / dist, 0.5f, 1f);
            sprite.localPosition = transform.InverseTransformPoint(camPos + ray * k);
            return k;
        }
    }
}
