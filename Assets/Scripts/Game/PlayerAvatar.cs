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
        // Re-measured for the cutout whale-girl sprite (hands rest higher and closer to the body).
        public const float HandOffsetX = 0.64f;
        public const float HandOffsetXBack = 0.88f;   // back-view hands sit outside the hair silhouette
        public const float HandOffsetY = 0.735f;
        public const float HandOffsetYBack = 0.631f;  // rear cutout is lowered by BackBodyDrop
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
        private const float BladeScale = 0.24f;       // slightly longer + brighter than the old 0.20
        // Forward/depth slash: blades sweep INWARD toward the front and are foreshortened,
        // instead of flinging down/behind the runner.
        private const float SwingLeft = -34f;
        private const float SwingRight = 34f;
        private const float AttackDuration = 0.23f;

        private SpriteRenderer _body;
        private SpriteRenderer _bladeL, _bladeR;
        private SpriteRenderer _glowL, _glowR;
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

            _bladeL = MakeBlade("BladeBlue", "blade_blue", new Vector3(-HandOffsetX, HandOffsetY, 0f), 21, out _trailL, new Color(0.35f, 0.90f, 1f, 1f), out _glowL);
            _bladeR = MakeBlade("BladeRed", "blade_red", new Vector3(HandOffsetX, HandOffsetY, 0f), 22, out _trailR, new Color(1f, 0.32f, 0.44f, 1f), out _glowR);
            ApplyAngles(RestLeft, RestRight);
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
            tip.transform.localPosition = new Vector3(0f, 5.05f, 0f);
            trail = tip.AddComponent<TrailRenderer>();
            trail.time = 0.18f;
            trail.startWidth = 0.38f;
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
            bool front = FrontShowcase;
            int lo = front ? 21 : 18;
            int ro = front ? 22 : 19;
            if (_bladeL != null) _bladeL.sortingOrder = lo;
            if (_bladeR != null) _bladeR.sortingOrder = ro;
            if (_glowL != null) _glowL.sortingOrder = lo + 1;
            if (_glowR != null) _glowR.sortingOrder = ro + 1;
            if (_trailL != null) _trailL.sortingOrder = front ? 24 : 16;
            if (_trailR != null) _trailR.sortingOrder = front ? 25 : 17;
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
                if (_trailL != null) { _trailL.Clear(); _trailL.emitting = true; }
            }
            else
            {
                _atkR = 0f;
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
            float handX = FrontShowcase ? HandOffsetX : HandOffsetXBack;
            if (_bladeL != null) _bladeL.transform.localPosition = new Vector3(-handX, handY, 0f);
            if (_bladeR != null) _bladeR.transform.localPosition = new Vector3(handX, handY, 0f);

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
    }
}
