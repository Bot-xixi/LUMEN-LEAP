using UnityEngine;

namespace LumenLeap
{
    public enum AvatarMode { Idle, Run, Jump, Fall }

    /// <summary>
    /// The chibi blue-haired whale girl runner (cut out from the user's
    /// three-view sheet). Gameplay shows her REAR view because the camera runs
    /// behind her; the main menu uses a front-facing showcase idle pose.
    /// Anatomical left is always blue and anatomical right is always red; the front showcase mirrors their screen sides.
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
        // v50: front-facing winter sprite hands (character's left blue is screen-right, right red is screen-left).
        public const float WinterFrontBlueX = 0.846f;
        public const float WinterFrontRedX = -0.922f;
        public const float WinterFrontHandY = -1.230f;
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
        private const float AttackDuration = 0.30f;
        private const float SlashArcDuration = 0.28f;

        private SpriteRenderer _body;
        private DeepFish3DModel _model3d;
        private Sword3D _swordL, _swordR;
        private WinterSlashFx _winterSlashL, _winterSlashR;
        private bool _swordWinterStyle;
        private bool _logged3DBounds;
        private bool _loggedHandAttach;
        private SpriteRenderer _bladeL, _bladeR;
        private SpriteRenderer _glowL, _glowR;
        private Material _glowMatL, _glowMatR;
        private Sprite _bladeSpriteL, _bladeSpriteR;
        private Sprite _winterBladeSpriteL, _winterBladeSpriteR;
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
        private bool _loggedFallback;
        private bool _winterLook;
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
            _winterLook = GameApp.Instance != null && GameApp.Instance.SkinId == "whale_winter";
            _body.sprite = ArtLib.Spr(_winterLook ? "fish_winter_idle_0" : "fish_idle_0");
            _body.sortingOrder = 20;
            transform.localPosition = Vector3.zero;

            _bladeL = MakeBlade("BladeBlue", "blade_blue", new Vector3(-HandOffsetXLeft, HandOffsetY, 0f), 24, out _trailL, new Color(0.35f, 0.90f, 1f, 1f), out _glowL, out _glowMatL, out _bladeSpriteL);
            _bladeR = MakeBlade("BladeRed", "blade_red", new Vector3(HandOffsetXRight, HandOffsetY, 0f), 25, out _trailR, new Color(1f, 0.32f, 0.44f, 1f), out _glowR, out _glowMatR, out _bladeSpriteR);
            ApplyMenuBladeSprites(_winterLook);
            _slashArcL = MakeSlashArc("SlashArcBlue", "slash_arc", 22);
            _slashArcR = MakeSlashArc("SlashArcRed", "slash_arc", 23);
            ApplyAngles(RestLeft, RestRight);
            // v36: create the 3D model in Awake so its prewarmed instantiation can finish before the first gameplay
            // frame. DeepFish3DModel.Start skips work for FrontShowcase (the cover stays 2D).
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
            float sweepL = Mathf.Lerp(-62f, 28f, u), sweepR = Mathf.Lerp(62f, -28f, u);
            if (FrontShowcase) { sweepL = -sweepL; sweepR = -sweepR; }
            arc.transform.localRotation = Quaternion.Euler(0f, 0f, left ? sweepL : sweepR);
        }

        private SpriteRenderer MakeBlade(string name, string tex, Vector3 pos, int order, out TrailRenderer trail, Color trailColor,
            out SpriteRenderer glow, out Material glowMat, out Sprite ownedSprite)
        {
            glowMat = null;
            ownedSprite = null;
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            go.transform.localPosition = pos;
            var sr = go.AddComponent<SpriteRenderer>();
            // 裁掉贴图底部 11% 的手柄（原来握点以下的手柄会浮在人物外面）。
            // 新 sprite 的 rect 从握点起，pivot 放在底边 -> 只画从握点到剑尖的剑身。
            var texture = ArtLib.Tex(tex);
            if (texture != null)
            {
                ownedSprite = Sprite.Create(texture, new Rect(0f, texture.height * 0.11f, texture.width, texture.height * 0.89f), new Vector2(0.5f, 0f), 100f, 0, SpriteMeshType.FullRect);
                ownedSprite.name = tex;
                sr.sprite = ownedSprite;
            }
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
                glowMat = gm;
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
            ApplyAngles(FrontShowcase ? -RestLeft : BackRest, FrontShowcase ? -RestRight : -BackRest);
            if (_trailL != null) { _trailL.emitting = false; _trailL.Clear(); }
            if (_trailR != null) { _trailR.emitting = false; _trailR.Clear(); }
            if (_swordL != null) _swordL.ResetSlash();
            if (_swordR != null) _swordR.ResetSlash();
            if (_winterSlashL != null) _winterSlashL.ResetFx();
            if (_winterSlashR != null) _winterSlashR.ResetFx();
        }

        public void TriggerHand(int color)
        {
            if (_mode == AvatarMode.Fall) return;
            if (color == 0)
            {
                _atkL = 0f;
                _slashArcTimeL = 0f;
                if (_trailL != null) { _trailL.Clear(); _trailL.emitting = true; }
                if (_swordL != null) _swordL.BeginSlash();
                if (_winterSlashL != null) _winterSlashL.Begin();
            }
            else
            {
                _atkR = 0f;
                _slashArcTimeR = 0f;
                if (_trailR != null) { _trailR.Clear(); _trailR.emitting = true; }
                if (_swordR != null) _swordR.BeginSlash();
                if (_winterSlashR != null) _winterSlashR.Begin();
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

        /// <summary>v51: the 2D menu weapons follow the skin too. Winter sprites are drawn with a curved crystal blade,
        /// raised ridge, crystal tongues and a gold flower guard in anatomical-left blue / right red. The old menu blade
        /// textures are restored when switching back to the default skin.</summary>
        private void ApplyMenuBladeSprites(bool winter)
        {
            if (_bladeL == null || _bladeR == null) return;
            var texL = ArtLib.Tex(winter ? "winter_blade_blue" : "blade_blue");
            var texR = ArtLib.Tex(winter ? "winter_blade_red" : "blade_red");
            if (winter)
            {
                if (_winterBladeSpriteL == null && texL != null)
                { _winterBladeSpriteL = Sprite.Create(texL, new Rect(0f, 0f, texL.width, texL.height), new Vector2(0.5f, 50f / 640f), 100f, 0, SpriteMeshType.FullRect); _winterBladeSpriteL.name = "winter_blade_blue"; }
                if (_winterBladeSpriteR == null && texR != null)
                { _winterBladeSpriteR = Sprite.Create(texR, new Rect(0f, 0f, texR.width, texR.height), new Vector2(0.5f, 50f / 640f), 100f, 0, SpriteMeshType.FullRect); _winterBladeSpriteR.name = "winter_blade_red"; }
            }
            bool useWinter = winter && _winterBladeSpriteL != null && _winterBladeSpriteR != null;
            _bladeL.sprite = useWinter ? _winterBladeSpriteL : _bladeSpriteL;
            _bladeR.sprite = useWinter ? _winterBladeSpriteR : _bladeSpriteR;
            if (_glowL != null) _glowL.sprite = _bladeL.sprite;
            if (_glowR != null) _glowR.sprite = _bladeR.sprite;
            if (_glowMatL != null) _glowMatL.mainTexture = useWinter ? texL : ArtLib.Tex("blade_blue");
            if (_glowMatR != null) _glowMatR.mainTexture = useWinter ? texR : ArtLib.Tex("blade_red");
            if (_trailL != null) _trailL.transform.localPosition = new Vector3(0f, useWinter ? 5.68f : 5.72f, 0f);
            if (_trailR != null) _trailR.transform.localPosition = new Vector3(0f, useWinter ? 5.68f : 5.72f, 0f);
        }

        private void Update()
        {
            float dt = Time.deltaTime * AnimSpeed;
            bool winterNow = GameApp.Instance != null && GameApp.Instance.SkinId == "whale_winter";
            if (winterNow != _winterLook) { _winterLook = winterNow; _lastBodySprite = ""; ApplyMenuBladeSprites(_winterLook); }
            bool want3D = !FrontShowcase;
            if (want3D) EnsureModel3D();
            // If the GLB cannot be loaded or instantiated, keep the rear-view 2D gameplay sprite as a visible fallback.
            bool use3D = want3D && !(_model3d != null && _model3d.Failed);
            if (want3D && !use3D && !_loggedFallback)
            {
                _loggedFallback = true;
                Debug.LogWarning("[LumenLeap] DeepFish3D unavailable; gameplay fell back to the 2D rear-view avatar.");
            }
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
            if (!use3D)
            {
                UpdateSlashArc(ref _slashArcTimeL, _slashArcL, true, dt);
                UpdateSlashArc(ref _slashArcTimeR, _slashArcR, false, dt);
            }

            // v50: anatomical left (blue) is screen-left in the rear runner view and screen-right in the front showcase.
            float restL = FrontShowcase ? -RestLeft : BackRest;
            float restR = FrontShowcase ? -RestRight : -BackRest;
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
                leftAngle = Mathf.Lerp(restL, FrontShowcase ? -SwingLeft : BackSwing, p);
                pulseL = p;
            }
            if (_atkR >= 0f)
            {
                float u = Mathf.Clamp01(_atkR / AttackDuration);
                float p = u < 0.38f ? Mathf.SmoothStep(0f, 1f, u / 0.38f) : 1f - Mathf.SmoothStep(0f, 1f, (u - 0.38f) / 0.62f);
                rightAngle = Mathf.Lerp(restR, FrontShowcase ? -SwingRight : -BackSwing, p);
                pulseR = p;
            }
            ApplyAngles(leftAngle, rightAngle);
            ApplyBladeSorting();
            // 朝 +Z 前方送出时的透视压缩：在 2D Sprite 上用 Y 向缩短（X 不变）近似。
            if (_bladeL != null) _bladeL.transform.localScale = new Vector3(BladeScale, BladeScale * Mathf.Lerp(1f, 0.62f, pulseL), 1f);
            if (_bladeR != null) _bladeR.transform.localScale = new Vector3(BladeScale, BladeScale * Mathf.Lerp(1f, 0.62f, pulseR), 1f);
            bool winterFront = FrontShowcase && _winterLook;
            float handY = FrontShowcase ? (winterFront ? WinterFrontHandY : HandOffsetY) : HandOffsetYBack;
            float blueX = FrontShowcase ? (winterFront ? WinterFrontBlueX : HandOffsetXRight) : -HandOffsetXBackLeft;
            float redX = FrontShowcase ? (winterFront ? WinterFrontRedX : -HandOffsetXLeft) : HandOffsetXBackRight;
            if (_bladeL != null) _bladeL.transform.localPosition = new Vector3(blueX, handY, 0f);
            if (_bladeR != null) _bladeR.transform.localPosition = new Vector3(redX, handY, 0f);

            // sprite + procedural bounce
            float bob = 0f;
            string prefix = FrontShowcase ? "fish_" : "fish_back_";
            if (!winterFront && _atkL >= 0f && _atkL < 0.17f)
            {
                SetBodySprite(prefix + "swing_blue");
            }
            else if (!winterFront && _atkR >= 0f && _atkR < 0.17f)
            {
                SetBodySprite(prefix + "swing_red");
            }
            else if (FrontShowcase)
            {
                // Menu display pose: faces the player and idles (no running towards camera).
                SetBodySprite(winterFront ? "fish_winter_idle_0" : (_animTime % 4.1f > 3.92f ? "fish_idle_1" : "fish_idle_0"));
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
                        bob = Mathf.Abs(Mathf.Sin(_animTime * DeepFish3DModel.RunPhaseSpeed)) * 0.045f;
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

            if (use3D)
            {
                // Chart/gameplay pages are 3D-only: never show the old sprite body or cast while the model/preload is
                // settling. The GLB is prewarmed at app start, and shared-import instantiation is synchronous.
                if (_body.enabled) _body.enabled = false;
                if (_bladeL != null && _bladeL.gameObject.activeSelf) _bladeL.gameObject.SetActive(false);
                if (_bladeR != null && _bladeR.gameObject.activeSelf) _bladeR.gameObject.SetActive(false);
                if (_slashArcL != null && _slashArcL.gameObject.activeSelf) _slashArcL.gameObject.SetActive(false);
                if (_slashArcR != null && _slashArcR.gameObject.activeSelf) _slashArcR.gameObject.SetActive(false);
                if (_model3d != null && _model3d.Ready)
                {
                    _model3d.SetOutfit(GameApp.Instance != null ? GameApp.Instance.SkinId : "whale_default");
                    _model3d.Sync(_mode, false, AnimSpeed);
                    EnsureSwords3D();
                    if (!_logged3DBounds)
                    {
                        _logged3DBounds = true;
                        Bounds mb = new Bounds();
                        bool first = true;
                        foreach (var mr in _model3d.GetComponentsInChildren<Renderer>(true))
                        {
                            if (first) { mb = mr.bounds; first = false; } else mb.Encapsulate(mr.bounds);
                        }
                        Debug.Log("[LumenLeap] v36 avatarBounds sprite=" + _body.bounds.size.x.ToString("0.00") + "x" + _body.bounds.size.y.ToString("0.00") +
                                  " spriteCenter=" + _body.bounds.center + " model=" + mb.size.x.ToString("0.00") + "x" + mb.size.y.ToString("0.00") + "x" + mb.size.z.ToString("0.00") +
                                  " modelCenter=" + mb.center + " modelMinY=" + mb.min.y.ToString("0.000") + " modelMaxY=" + mb.max.y.ToString("0.000"));
                    }
                }
            }
            else
            {
                // Main-menu cover, or the visible gameplay fallback when the 3D model failed.
                if (!_body.enabled) _body.enabled = true;
                if (_bladeL != null && !_bladeL.gameObject.activeSelf) _bladeL.gameObject.SetActive(true);
                if (_bladeR != null && !_bladeR.gameObject.activeSelf) _bladeR.gameObject.SetActive(true);
                if (_swordL != null) _swordL.gameObject.SetActive(false);
                if (_swordR != null) _swordR.gameObject.SetActive(false);
                if (_model3d != null && _model3d.gameObject.activeSelf) _model3d.gameObject.SetActive(false);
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

        private void EnsureModel3D()
        {
            if (_model3d != null) return;
            var modelGo = new GameObject("DeepFish3DModel");
            modelGo.transform.SetParent(transform, false);
            _model3d = modelGo.AddComponent<DeepFish3DModel>();
        }

        private void EnsureSwords3D()
        {
            bool winter = GameApp.Instance != null && GameApp.Instance.SkinId == "whale_winter";
            if (_swordL != null && _swordWinterStyle != winter)
            {
                Destroy(_swordL.gameObject); Destroy(_swordR.gameObject);
                if (_winterSlashL != null) Destroy(_winterSlashL.gameObject);
                if (_winterSlashR != null) Destroy(_winterSlashR.gameObject);
                _swordL = _swordR = null; _winterSlashL = _winterSlashR = null;
            }
            if (_swordL != null) return;
            _swordWinterStyle = winter;
            Color leftTint = winter ? new Color(0.22f, 0.68f, 1f) : new Color(0.30f, 0.90f, 1f);
            Color rightTint = winter ? new Color(1f, 0.26f, 0.36f) : new Color(1f, 0.28f, 0.42f);
            _swordL = Sword3D.Create(transform, "BladeBlue3D", leftTint, winter);
            _swordR = Sword3D.Create(transform, "BladeRed3D", rightTint, winter);
            if (winter)
            {
                _winterSlashL = WinterSlashFx.Create(transform, "WinterSlashBlue", true, false);
                _winterSlashR = WinterSlashFx.Create(transform, "WinterSlashRed", false, true);
            }
            if (_atkL >= 0f) _swordL.BeginSlash();
            if (_atkR >= 0f) _swordR.BeginSlash();
            if (_atkL >= 0f && _winterSlashL != null) _winterSlashL.Begin();
            if (_atkR >= 0f && _winterSlashR != null) _winterSlashR.Begin();
            Debug.Log("[LumenLeap] v36 sword3D created length=" + Sword3D.BladeLength + " winter=" + winter);
        }

        /// <summary>
        /// v36: after legacy Animation evaluates, apply the procedural run cycle, then drive both real 3D swords.
        /// The old 2D sprites are never visible in chart gameplay; the main-menu cover keeps its 2D illustration.
        /// </summary>
        private void LateUpdate()
        {
            if (FrontShowcase || _model3d == null || !_model3d.Ready) return;
            if (_model3d.HandLeft == null || _model3d.HandRight == null) return;
            float driveL, driveR;
            bool trailL, trailR;
            Vector3 dirL = HandSwingDirection(true, _atkL, out driveL, out trailL);
            Vector3 dirR = HandSwingDirection(false, _atkR, out driveR, out trailR);
            _model3d.ApplyProceduralPose(_mode, _animTime, dirL, dirR);
            EnsureSwords3D();
            UpdateSword3D(_swordL, _model3d.HandLeft, _model3d.ArmLeft, true, driveL, trailL);
            UpdateSword3D(_swordR, _model3d.HandRight, _model3d.ArmRight, false, driveR, trailR);
            // v53: the crescent/punch effect now rides the actual blade tip (after the arm and sword transforms settle).
            if (_winterSlashL != null) _winterSlashL.Tick(Time.deltaTime * AnimSpeed, _swordL != null ? _swordL.TipWorldPosition : _model3d.HandLeft.position);
            if (_winterSlashR != null) _winterSlashR.Tick(Time.deltaTime * AnimSpeed, _swordR != null ? _swordR.TipWorldPosition : _model3d.HandRight.position);
            if (!_loggedHandAttach)
            {
                _loggedHandAttach = true;
                Debug.Log("[LumenLeap] v36 swordGrips blue=" + _model3d.HandLeft.name + " red=" + _model3d.HandRight.name +
                          " blueLocal=" + _swordL.transform.localPosition.x.ToString("0.000") + "," + _swordL.transform.localPosition.y.ToString("0.000") +
                          "," + _swordL.transform.localPosition.z.ToString("0.000") +
                          " rotation=" + _swordL.transform.localEulerAngles.z.ToString("0.0") + " " + _model3d.DevHandsProbe());
            }
        }

        /// <summary>v55: one 3D swing for both skins and both hands. Idle still hangs down/back with sword collinear.
        /// On a hit the arm sweeps a half circle in a plane that contains the camera view direction, not a flat
        /// screen-space arc. Its rear-camera projection is a near-straight diagonal: left blue upper-RIGHT -> lower-LEFT;
        /// right red upper-LEFT -> lower-RIGHT. The mid-sweep tips toward the rear camera (-camera.forward), so the
        /// cut crosses in front of the silhouette instead of disappearing behind the hat. The depth change is real
        /// 3D sweep motion, not a 2D icon rotating around the head.</summary>
        private Vector3 HandSwingDirection(bool left, float atk, out float drive, out bool slashTrail)
        {
            // z<0 is the camera side of the rear-view runner, so the overhead windup and chop read in front of hair/hat.
            const float idleZ = -0.25f;
            float idleAngle = left ? 232f : -52f;
            drive = 0f;
            slashTrail = false;
            float z = idleZ;
            float a = idleAngle * Mathf.Deg2Rad;
            Vector3 idleDir = new Vector3(Mathf.Cos(a), Mathf.Sin(a), z).normalized;
            if (atk < 0f) return idleDir;

            // Camera-plane diagonal copied into world space. cam.up/cam.forward include the rear camera's pitch,
            // so this is a true 3D direction, not the old world-XY angle sweep.
            Vector3 camRight = Vector3.right, camUp = Vector3.up, camForward = Vector3.forward;
            Camera cam = Camera.main;
            if (cam != null)
            {
                camRight = cam.transform.right; camUp = cam.transform.up; camForward = cam.transform.forward;
            }
            // Same diagonal for both skins; right hand is the mirror across the camera's vertical axis.
            Vector3 upRight = (camRight * (left ? 0.70f : -0.70f) + camUp * 0.714f).normalized;
            float u = Mathf.Clamp01(atk / AttackDuration);
            const float raiseHold = 0.10f, chopEnd = 0.52f, followEnd = 0.62f;
            drive = Mathf.Sin(Mathf.Clamp01((u - 0.08f) / 0.58f) * Mathf.PI);
            slashTrail = u > 0.11f && u < 0.69f;
            if (u <= raiseHold) return upRight;
            if (u < chopEnd)
            {
                // Sweep angle around the camera view ray. From the rear camera the cos(theta) movement is the
                // straight diagonal; sin(theta) only changes depth toward the near side (-forward), keeping it visible.
                float t = Mathf.InverseLerp(raiseHold, chopEnd, u);
                float e = Mathf.SmoothStep(0f, 1f, t);
                float theta = Mathf.PI * e;
                return (upRight * Mathf.Cos(theta) - camForward * Mathf.Sin(theta)).normalized;
            }
            if (u < followEnd) return -upRight;
            // Short recovery: lower-left/lower-right back to the down/back idle only ~19° apart.
            float recover = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(followEnd, 1f, u));
            return Vector3.Slerp(-upRight, idleDir, recover).normalized;
        }

        private void UpdateSword3D(Sword3D sword, Transform hand, Transform arm, bool left, float drive, bool slashTrail)
        {
            if (sword == null || hand == null) return;
            // Keep the hilt on the hand bone; point the blade exactly along the actual arm chain so sword + arm are collinear.
            Vector3 local = transform.InverseTransformPoint(hand.position);
            sword.transform.localPosition = local;
            Vector3 armWorld = arm != null ? (hand.position - arm.position).normalized : sword.transform.up;
            sword.transform.rotation = Quaternion.FromToRotation(Vector3.up, armWorld);
            sword.transform.localScale = Vector3.one * (1f + 0.055f * drive);
            sword.SetEnergy(drive);
            sword.SetTrail(slashTrail);
        }

        public string DevV36Probe()
        {
            if (_model3d == null) return "no3D body2D=" + _body.enabled + " sword=" + (_swordL != null);
            string s = "body2D=" + _body.enabled + " modelReady=" + _model3d.Ready + " sword=" + (_swordL != null) + " " + _model3d.DevRunProbe();
            if (_swordL != null) s += " blueSwordRot=" + _swordL.transform.localEulerAngles.z.ToString("0.0") + " blueTrail=" + _swordL.TrailEmitting;
            if (_swordR != null) s += " redSwordRot=" + _swordR.transform.localEulerAngles.z.ToString("0.0") + " redTrail=" + _swordR.TrailEmitting;
            return s;
        }

        public string DevV48WinterProbe()
        {
            return "skin=" + (GameApp.Instance != null ? GameApp.Instance.SkinId : "?") +
                   " modelReady=" + (_model3d != null && _model3d.Ready) +
                   " winterOutfit=" + (_model3d != null && _model3d.WinterOutfit) +
                   " winterParts=" + (_model3d != null ? _model3d.WinterPartCount : -1) +
                   " swordWinter=" + (_swordL != null && _swordL.IsWinterStyle) +
                   " tints=" + (_swordL != null ? ColorUtility.ToHtmlStringRGB(_swordL.Tint) : "?") + "/" + (_swordR != null ? ColorUtility.ToHtmlStringRGB(_swordR.Tint) : "?") +
                   " slashFx=" + (_winterSlashL != null) + "/" + (_winterSlashR != null) +
                   " slashActive=" + (_winterSlashL != null && _winterSlashL.Active) + "/" + (_winterSlashR != null && _winterSlashR.Active) +
                   " slashWarm=" + (_winterSlashL != null && _winterSlashL.Warm) + "/" + (_winterSlashR != null && _winterSlashR.Warm) +
                   " pose=" + (_model3d != null ? _model3d.DevV53PoseProbe() : "no-model") +
                   " lastPose=" + (_model3d != null ? _model3d.LastArmPoseDebug : "no-model") +
                   " swordUpL=" + (_swordL != null ? _swordL.transform.up.ToString("0.00") : "?") +
                   " swordUpR=" + (_swordR != null ? _swordR.transform.up.ToString("0.00") : "?") +
                   " tipL=" + (_swordL != null ? _swordL.TipWorldPosition.ToString("0.00") : "?") +
                   " tipR=" + (_swordR != null ? _swordR.TipWorldPosition.ToString("0.00") : "?") +
                   " fxAnchorL=" + (_winterSlashL != null ? _winterSlashL.AnchorWorld.ToString("0.00") : "?") +
                   " fxAnchorR=" + (_winterSlashR != null ? _winterSlashR.AnchorWorld.ToString("0.00") : "?");
        }
        public string DevV48WinterBounds() { return _model3d != null ? _model3d.DevWinterMeshProbe() : "no-model"; }
        public string DevV55SwingProbe()
        {
            Camera cam = Camera.main;
            if (cam == null || _swordL == null || _swordR == null) return "no-camera-or-sword";
            Vector3 vl = cam.WorldToViewportPoint(_swordL.TipWorldPosition);
            Vector3 vr = cam.WorldToViewportPoint(_swordR.TipWorldPosition);
            Vector3 al = cam.WorldToViewportPoint(_model3d.ArmLeft.position);
            return "tipLVp=" + vl.x.ToString("0.00000") + "," + vl.y.ToString("0.00000") +
                   " tipRVp=" + vr.x.ToString("0.00000") + "," + vr.y.ToString("0.00000") +
                   " armLVp=" + al.x.ToString("0.00000") + "," + al.y.ToString("0.00000") +
                   " armL=" + _swordL.transform.up.ToString("0.000") + " armR=" + _swordR.transform.up.ToString("0.000") +
                   " fxAxisL=" + (_winterSlashL != null ? _winterSlashL.StreakAxisWorld.ToString("0.000") : "?") +
                   " fxAxisR=" + (_winterSlashR != null ? _winterSlashR.StreakAxisWorld.ToString("0.000") : "?");
        }
        public string DevV50ShowcaseProbe()
        {
            return "front=" + FrontShowcase + " winterLook=" + _winterLook + " sprite=" + (_body != null && _body.sprite != null ? _body.sprite.name : "null") +
                   " blue=" + (_bladeL != null ? _bladeL.transform.localPosition.x.ToString("0.000") + "," + _bladeL.transform.localPosition.y.ToString("0.000") : "null") +
                   " red=" + (_bladeR != null ? _bladeR.transform.localPosition.x.ToString("0.000") + "," + _bladeR.transform.localPosition.y.ToString("0.000") : "null") +
                   " blueArt=" + (_bladeL != null && _bladeL.sprite != null ? _bladeL.sprite.name : "null") +
                   " redArt=" + (_bladeR != null && _bladeR.sprite != null ? _bladeR.sprite.name : "null") +
                   " rotB=" + (_bladeL != null ? _bladeL.transform.localEulerAngles.z.ToString("0.0") : "?") +
                   " rotR=" + (_bladeR != null ? _bladeR.transform.localEulerAngles.z.ToString("0.0") : "?");
        }

        /// <summary>v53 QA: pin attack timelines at normalized [0..1] while Time.timeScale=0 for deterministic stills.
        /// A negative phase restores idle and clears slash/trail state.</summary>
        public void DevV53SetAttackPhase(float leftPhase, float rightPhase)
        {
            if (!FrontShowcase && _model3d != null && _model3d.Ready) EnsureSwords3D();
            _atkL = leftPhase < 0f ? -1f : Mathf.Clamp01(leftPhase) * AttackDuration;
            _atkR = rightPhase < 0f ? -1f : Mathf.Clamp01(rightPhase) * AttackDuration;
            if (leftPhase >= 0f) { if (_swordL != null) _swordL.BeginSlash(); if (_winterSlashL != null) _winterSlashL.DevV53SetPhase(leftPhase); }
            else { if (_swordL != null) _swordL.ResetSlash(); if (_winterSlashL != null) _winterSlashL.ResetFx(); }
            if (rightPhase >= 0f) { if (_swordR != null) _swordR.BeginSlash(); if (_winterSlashR != null) _winterSlashR.DevV53SetPhase(rightPhase); }
            else { if (_swordR != null) _swordR.ResetSlash(); if (_winterSlashR != null) _winterSlashR.ResetFx(); }
        }

        private void OnDestroy()
        {
            if (_glowMatL != null) Destroy(_glowMatL);
            if (_glowMatR != null) Destroy(_glowMatR);
            if (_bladeSpriteL != null) Destroy(_bladeSpriteL);
            if (_bladeSpriteR != null) Destroy(_bladeSpriteR);
            if (_winterBladeSpriteL != null) Destroy(_winterBladeSpriteL);
            if (_winterBladeSpriteR != null) Destroy(_winterBladeSpriteR);
        }
    }
}
