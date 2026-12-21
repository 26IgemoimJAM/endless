using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace Endless.Game
{
    /// <summary>
    /// "나머지 10%": the endless loading-bar game, ported from the web prototype
    /// (endless-webprototype2/game.js) into a 3D neon space. One loading bar zooms into its
    /// remaining interval, and a run of mini-games (see EndlessGame.Stages.cs) takes turns while
    /// the pace rises; a small pictogram character leaps from one to the next. Drawing goes through <see cref="NeonCanvas"/>, so the layout code keeps the
    /// prototype's canvas units (1000 x 620 design, origin at the centre, y down).
    /// </summary>
    public partial class EndlessGame : MonoBehaviour
    {
        [SerializeField] Material neonMaterial;
        [Tooltip("Start the game by itself (for testing the game scene without the intro).")]
        [SerializeField] bool playOnStart;
        [Header("View")]
        [SerializeField] float fieldOfView = 30f;
        [Tooltip("Camera pitch / yaw around the play plane (degrees) so the bar's depth reads.")]
        [SerializeField] float cameraTilt = 9f, cameraTurn = -12f;

        // Palette (sRGB hex from the prototype, converted to linear for the unlit shader).
        static readonly Color Green = Hex(0x40ff70), Mint = Hex(0xa1ffc0), Dark = Hex(0x062815),
            Side = Hex(0x00873a), TimerBack = Hex(0x09371d), Black = new Color(0f, 0f, 0f, 1f),
            Paper = Hex(0xeaffef), Coral = Hex(0xff806c);
        static readonly Color AlignGlow = new Color(Hex(0x7eff9c).r, Hex(0x7eff9c).g, Hex(0x7eff9c).b, .035f); // 8 % in sRGB blending reads ~3.5 % in linear
        static Color Glow(Color c, float k) => new Color(c.r * k, c.g * k, c.b * k, c.a);
        static float Clamp(float x, float a = 0f, float b = 1f) => Mathf.Clamp(x, a, b);
        const float Tau = 2f * Mathf.PI;

        // Runtime objects.
        Camera cam;
        Volume volume;
        ChromaticAberration chroma;
        LensDistortion lens;
        Image flashImage, crtLine;
        Canvas flashCanvas;
        MeshRenderer neonRenderer;
        NeonCanvas cv;
        Synth synth;
        readonly Tweens tw = new Tweens();
        public Synth Synth => synth;
        public bool IsRunning => cam != null && cam.enabled;

        /// <summary>
        /// Set by the intro. When present, losing powers the screen off like a CRT and then calls
        /// this (the view is black at that point) instead of showing the retry icon.
        /// </summary>
        public System.Action GameOver;
        bool RebootOnFail => GameOver != null;
        float crtX = 1f, crtY = 1f;

        // Screen metrics (pixels per canvas unit).
        float w, h, scale, unit;

        // Game state (names follow game.js).
        class Fx { public float fill, depth, open, vertical, detail, separation, dive, loss, impact, hammerTurn; }
        Fx fx = new Fx();
        string mode = "idle";
        Stage stage, destination; // stage is null until the first bar has been entered
        int round;
        float bpm = 96f, rate = 1f, time, elapsed, limit;
        bool Playing => stage != null && mode == stage.id;
        readonly float[] kicks = new float[7];
        readonly object[] kickTags = { new object(), new object(), new object(), new object(), new object(), new object(), new object() };
        readonly object fallTag = new object(), popTag = new object();

        void State(string name) => mode = name;

        // ------------------------------------------------------------------ setup

        void Awake()
        {
            synth = gameObject.AddComponent<Synth>();
            cv = new NeonCanvas();

            var draw = new GameObject("Neon Mesh", typeof(MeshFilter), typeof(MeshRenderer));
            draw.transform.SetParent(transform, false);
            draw.GetComponent<MeshFilter>().sharedMesh = cv.Mesh;
            var mr = neonRenderer = draw.GetComponent<MeshRenderer>();
            mr.sharedMaterial = neonMaterial;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            transform.localScale = Vector3.one * .01f; // 1 canvas unit = 1 cm

            BuildCamera();
            BuildVolume();
            BuildFlash();
            BuildMusic();
            BuildFonts();
            BuildStages();
            SetActiveView(false);
        }

        void Start()
        {
            if (playOnStart)
            {
                SetActiveView(true);
                Restart();
            }
        }

        void BuildCamera()
        {
            var go = new GameObject("Game Camera");
            cam = go.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Color.black;
            cam.fieldOfView = fieldOfView;
            cam.nearClipPlane = 1f;
            cam.farClipPlane = 60f;
            cam.depth = 10f;
            cam.allowHDR = true;
            var data = go.AddComponent<UniversalAdditionalCameraData>();
            data.renderPostProcessing = true;
            data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
        }

        void BuildVolume()
        {
            var go = new GameObject("Game Volume");
            go.transform.SetParent(transform, false);
            volume = go.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 10f;
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            bloom = profile.Add<Bloom>(true);
            bloom.intensity.Override(.85f);
            bloom.threshold.Override(.85f);
            bloom.scatter.Override(.55f);
            profile.Add<Tonemapping>(true).mode.Override(TonemappingMode.None);
            var vignette = profile.Add<Vignette>(true);
            vignette.intensity.Override(.32f);
            vignette.smoothness.Override(.5f);
            chroma = profile.Add<ChromaticAberration>(true);
            chroma.intensity.Override(.08f);
            lens = profile.Add<LensDistortion>(true);
            lens.intensity.Override(0f);
            var grain = profile.Add<FilmGrain>(true);
            grain.intensity.Override(.12f);
            volume.sharedProfile = profile;
        }

        void BuildFlash()
        {
            var go = new GameObject("Game Flash", typeof(RectTransform), typeof(Canvas));
            go.transform.SetParent(transform, false);
            var canvas = flashCanvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 50;
            var img = new GameObject("Flash", typeof(RectTransform), typeof(Image));
            img.transform.SetParent(go.transform, false);
            var rt = (RectTransform)img.transform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            flashImage = img.GetComponent<Image>();
            flashImage.raycastTarget = false;
            flashImage.color = new Color(.85f, 1f, .9f, 0f);

            // The bright scan line a CRT leaves as it switches off.
            var line = new GameObject("CRT Line", typeof(RectTransform), typeof(Image));
            line.transform.SetParent(go.transform, false);
            crtLine = line.GetComponent<Image>();
            crtLine.raycastTarget = false;
            crtLine.color = new Color(.9f, 1f, .92f, 1f);
            crtLine.enabled = false;
        }

        void SetActiveView(bool on)
        {
            cam.enabled = on;
            volume.enabled = on;
            flashCanvas.enabled = on;
            neonRenderer.enabled = on;
        }

        // ------------------------------------------------------------------ loop

        void Update()
        {
            if (!IsRunning || cv == null) return; // cv is lost if scripts reload during play
            float dt = Mathf.Min(Time.deltaTime, 1f / 20f);
            Measure();
            MenuInput();
            if (menuOpen) dt = 0f;
            else
            {
                time += dt;
                UpdateBeat();
                HandleInput();
                tw.Tick(dt);
                Step(dt);
                UpdateGroove(dt);
            }
            UpdateCursor();
            UpdateCamera(dt);
            cv.Begin();
            Draw(dt);
            DrawMenu();
            cv.End();
            BindFonts();
            neonRenderer.transform.localScale = new Vector3(Mathf.Max(crtX, .0001f), Mathf.Max(crtY, .0001f), 1f);
            UpdateCrtLine();
        }

        MaterialPropertyBlock fontBlock;

        void BuildFonts()
        {
            // A browser has no installed fonts to offer, so the menu ships its own: Noto Sans KR Bold, cut down to
            // the characters the game draws (Resources/EndlessFont.ttf). The big digits keep Arial where there is one.
            var shipped = Resources.Load<Font>("EndlessFont");
            cv.AddFont(shipped, 48, FontStyle.Normal, "게임 선택");
#if UNITY_WEBGL && !UNITY_EDITOR
            cv.AddFont(shipped, 180, FontStyle.Normal, "0123456789.%\u2026");
#else
            cv.AddFont(Font.CreateDynamicFontFromOSFont(new[] { "Arial", "Segoe UI" }, 180), 180, FontStyle.Bold, "0123456789.%\u2026");
#endif
            fontBlock = new MaterialPropertyBlock();
        }

        // A dynamic font can move to a new texture whenever it meets a new character.
        void BindFonts()
        {
            if (cv.FontTexture(0) == null || cv.FontTexture(1) == null) return;
            fontBlock.SetTexture("_FontA", cv.FontTexture(0));
            fontBlock.SetTexture("_FontB", cv.FontTexture(1));
            neonRenderer.SetPropertyBlock(fontBlock);
        }

        /// <summary>The maze turns the view with the mouse, so it holds the cursor while it is played.</summary>
        void UpdateCursor()
        {
            // On a phone there is no cursor: the view turns with a finger instead (see MazeGame.Move).
            bool hold = IsRunning && !menuOpen && Playing && mini is MazeGame && Application.isFocused && !Application.isMobilePlatform;
#if UNITY_EDITOR
            hold &= !DebugIgnoreMouse;
#endif
            if (hold == cursorHeld && (!hold || Cursor.lockState == CursorLockMode.Locked)) return;
            cursorHeld = hold;
            Cursor.lockState = hold ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !hold;
        }
        bool cursorHeld;
        void OnDisable() { if (cursorHeld) { cursorHeld = false; Cursor.lockState = CursorLockMode.None; Cursor.visible = true; } }

        void UpdateCrtLine()
        {
            bool on = mode == "off" && crtY < .999f && crtX > .001f;
            crtLine.enabled = on;
            if (!on) return;
            float a = Mathf.Clamp01((1f - crtY) * 1.6f) * Mathf.Clamp01(crtX * 5f);
            crtLine.color = new Color(.9f, 1f, .92f, a);
            crtLine.rectTransform.sizeDelta = new Vector2(Mathf.Max(8f, w * crtX), Mathf.Max(3f, h * .5f * crtY));
        }

        /// <summary>Hides the game view (after <see cref="GameOver"/>, once the intro has taken over).</summary>
        public void Hide()
        {
            tw.KillAll();
            synth.StopAll();
            StopSources();
            State("idle");
            menuOpen = false;
            UpdateCursor();
            SetActiveView(false);
        }

        void Measure()
        {
            w = Screen.width;
            h = Screen.height;
            scale = Mathf.Min(w / 1000f, h / 620f);
            unit = Mathf.Min(w / 1000f, h / 680f);
        }

        float shake, cameraBlend = 1f;

        void UpdateCamera(float dt)
        {
            // Distance at which one canvas unit (1 cm) spans `scale` pixels on the play plane.
            float d = h * .01f / (2f * Mathf.Tan(fieldOfView * .5f * Mathf.Deg2Rad) * scale);
            // A slow drift on the beat keeps the 3D bar alive; it also tilts with the dive.
            float sway = Mathf.Sin(time * .7f) * 1.2f;
            // The 3D games bring their own perspective, so look straight at them.
            float flat = FlatView(), blend = cameraBlend * (1f - flat);
            var rot = Quaternion.Euler(cameraTilt * blend + sway * .4f * blend, (cameraTurn + sway) * blend, 0f);
            var pos = transform.position + rot * new Vector3(0f, 0f, -d * (1f - .06f * (1f - flat) * Mathf.Sin(Mathf.PI * fx.dive)));
            if (shake > 0f)
                pos += (Vector3)(Random.insideUnitCircle * shake * .06f);
            cam.fieldOfView = fieldOfView;
            cam.transform.SetPositionAndRotation(pos, rot);
        }

        // ------------------------------------------------------------------ input

        struct Drag { public float x, y, pull, stretch, offset; }
        Drag? drag;
        int hover = -1;
        Vector2 lastPointer;

        /// <summary>The pointer held down in the running mini-game.</summary>
        class Contact { public float x, y; }
        Contact contact;
        /// <summary>Keys pressed since the mini-game began.</summary>
        readonly HashSet<KeyCode> held = new HashSet<KeyCode>();
        static readonly KeyCode[] controlKeys =
        {
            KeyCode.Space, KeyCode.Return, KeyCode.LeftArrow, KeyCode.RightArrow, KeyCode.UpArrow, KeyCode.DownArrow,
            KeyCode.A, KeyCode.D, KeyCode.W, KeyCode.S, KeyCode.R, KeyCode.E,
        };
        static readonly KeyCode[] arrowKeys = { KeyCode.LeftArrow, KeyCode.UpArrow, KeyCode.DownArrow, KeyCode.RightArrow };

        bool IsDown(KeyCode a, KeyCode b) => held.Contains(a) || held.Contains(b);
        static bool Accept(KeyCode k) => k == KeyCode.Space || k == KeyCode.Return;
        float Horizontal() => (IsDown(KeyCode.D, KeyCode.RightArrow) ? 1f : 0f) - (IsDown(KeyCode.A, KeyCode.LeftArrow) ? 1f : 0f);
        float Vertical() => (IsDown(KeyCode.S, KeyCode.DownArrow) ? 1f : 0f) - (IsDown(KeyCode.W, KeyCode.UpArrow) ? 1f : 0f);

        void ClearControls()
        {
            held.Clear();
            contact = null;
        }

        bool MiniActive => mini != null && Playing;

        Vector2 Pointer()
        {
            var ray = cam.ScreenPointToRay(Input.mousePosition);
            var plane = new Plane(-transform.forward, transform.position);
            if (!plane.Raycast(ray, out float enter)) return lastPointer;
            var local = transform.InverseTransformPoint(ray.GetPoint(enter));
            return new Vector2(local.x, -local.y);
        }

        void HandleInput()
        {
            if (Input.GetKeyDown(KeyCode.M))
            {
                synth.Muted = !synth.Muted;
                if (HasBgm) MixMusic();
                synth.Note(660f);
            }
            if (mode == "burst" || mode == "idle" || mode == EndingId || menuUsed) return;
#if UNITY_EDITOR
            if (DebugIgnoreMouse) return;
#endif
            foreach (var k in controlKeys) if (Input.GetKeyUp(k)) held.Remove(k);

            var p = Pointer();
            if (Input.GetMouseButtonDown(0)) PointerDown(p);
            if (p != lastPointer || drag != null || contact != null) Move(p);
            if (Input.GetMouseButtonUp(0))
            {
                Move(p);
                Release();
            }
            lastPointer = p;
            foreach (var k in controlKeys) if (Input.GetKeyDown(k)) KeyDown(k);
        }

        void KeyDown(KeyCode k)
        {
            if (MiniActive)
            {
                held.Add(k);
                mini.Key(k);
                return;
            }
            if (mode == "arrows")
            {
                int i = System.Array.IndexOf(arrowKeys, k);
                if (i != -1) { PressArrow(i); return; }
            }
            if (!Accept(k)) return;
            if (mode == "ready") Enter();
            else if (mode == "drop") Drop();
            else if (mode == "over") Retry();
        }

        void PointerDown(Vector2 p)
        {
            if (MiniActive)
            {
                contact = new Contact { x = p.x, y = p.y };
                mini.Down(p.x, p.y);
                return;
            }
            if (mode == "over") Retry();
            else if (mode == "ready") Enter();
            else if (mode == "pull")
            {
                if (!NearCord(p.x, p.y)) return;
                tw.Kill(cord);
                cord.gripTime = time;
                drag = new Drag { x = p.x, y = p.y, pull = pull, stretch = cord.stretch, offset = cord.y };
                synth.Note(270f);
            }
            else if (mode == "drop") Drop();
            else if (mode == "arrows")
            {
                int i = KeyAt(p.x, p.y);
                if (i != -1) PressArrow(i);
            }
            else if (mode == "lights")
            {
                int i = LampIndex(p.x);
                if (i == -1) return;
                lampStart = -342f + lampTarget * 102f;
                lampTarget = i;
                lampTime = time;
                Toggle(i);
                Burst(i * 102 - 342, -103, 13);
                synth.Note(330f * Mathf.Pow(2f, i / 7f), .3f, .09f);
                Press(i * 102 - 342, -103f);
                for (int j = Mathf.Max(0, i - 1); j <= Mathf.Min(6, i + 1); j++)
                {
                    int k = j;
                    tw.Kill(kickTags[k]);
                    tw.Run(kickTags[k], .48f / rate, Ease.Power2Out, v => kicks[k] = 1f - v,
                        delay: Mathf.Abs(k - i) * .08f / rate);
                }
                if (bulbs.TrueForAll(b => b)) Finish();
            }
        }

        void Move(Vector2 p)
        {
            if (MiniActive && contact != null)
            {
                contact.x = p.x;
                contact.y = p.y;
                mini.Move(p.x, p.y);
                return;
            }
            hover = LampIndex(p.x);
            if (mode != "pull" || drag == null) return;
            var d = drag.Value;
            float before = pull;
            float dx = p.x - d.x;
            float free = TakeUp * (1f - d.stretch);
            cord.stretch = Clamp(d.stretch + dx / TakeUp);
            cord.y = Clamp(p.y - d.y + d.offset, -23f, 23f);
            // Only the displacement after the slack is gone can move the fill.
            pull = Clamp(d.pull + Mathf.Max(0f, dx - free) / 790f, d.pull, .9f);
            fx.fill = pull;
            if (Mathf.FloorToInt(before * 24f) != Mathf.FloorToInt(pull * 24f)) synth.Note(140f + pull * 500f, .08f);
            if (pull >= .9f) Finish();
        }

        void Release()
        {
            if (contact != null)
            {
                if (MiniActive) mini.Up();
                contact = null;
            }
            if (drag == null) return;
            drag = null;
            tw.To(cord, () => cord.stretch, v => cord.stretch = v, 0f, .46f, Ease.ElasticOut(1f, .5f));
            tw.To(cord, () => cord.y, v => cord.y = v, 0f, .46f, Ease.ElasticOut(1f, .5f));
        }

        void OnApplicationFocus(bool focus)
        {
            if (!focus) ClearControls();
#if !UNITY_EDITOR
            // Like the prototype's visibilitychange: pause while the window is hidden.
            Time.timeScale = focus ? 1f : 0f;
            AudioListener.pause = !focus;
#endif
        }

        // ------------------------------------------------------------------ flow

        /// <summary>Back to the first loading bar, with nothing left over from the last run.</summary>
        void ResetRun()
        {
            tw.KillAll();
            fx = new Fx();
            for (int i = 0; i < kicks.Length; i++) kicks[i] = 0f;
            stage = null;
            destination = stages[FirstStage];
            bridge = null;
            mini = null;
            heroSpot = null;
            round = 0;
            elapsed = limit = time = 0f;
            bpm = 96f;
            rate = 1f;
            drag = null;
            hover = -1;
            menuOpen = false;
            ClearControls();
            sparks.Clear();
            shards.Clear();
            ResetEnding();
            ResetGroove();
        }

        void Restart()
        {
            ResetRun();
            match = popZ = shake = 0f;
            extrude = cameraBlend = crtX = crtY = 1f;
            flashImage.color = new Color(1f, 1f, 1f, 0f);
            chroma.intensity.value = .08f;
            lens.intensity.value = 0f;
            State("load");
            if (HasBgm && !music.isPlaying) StartMusic(0f);
            tw.To(fx, () => fx.fill, v => fx.fill = v, .9f, 2.4f, Ease.Power1InOut, done: () => State("ready"));
        }

        // Only the visible interval changes. The right cap always marks the same endpoint.
        void Enter()
        {
            State("enter");
            synth.Note(85f, .75f, .18f, 644f);
            destination = stages[FirstStage];
            var tl = new Sequence(tw, fx);
            tl.To(() => fx.depth, v => fx.depth = v, 1f, .5f, Ease.Power2Out)
              .Call(() => synth.Note(120f, .95f, .11f, 1240f))
              .To(() => fx.dive, v => fx.dive = v, 1f, 1.42f, Ease.Power2InOut)
              .Call(() =>
              {
                  Prepare(destination);
                  tw.To(fx, () => fx.detail, v => fx.detail = v, 1f, .52f, Ease.Power2Out, done: PlayStage);
              });
        }

        void Prepare(Stage game, Mini prepared = null)
        {
            stage = game;
            State("opening");
            elapsed = 0f;
            heroSpot = null;
            ClearControls();
            fx.vertical = game.upright ? 1f : 0f;
            fx.open = 1f;
            fx.fill = game.fill;
            fx.depth = fx.dive = fx.separation = fx.detail = fx.impact = fx.hammerTurn = 0f;
            mini = prepared ?? game.create?.Invoke();
            drag = null;
            pull = .16f;
            placed = 0;
            sway = default;
            fall = 0f;
            block = -2f;
            aligned = false;
            for (int i = 0; i < kicks.Length; i++)
            {
                tw.Kill(kickTags[i]);
                kicks[i] = 0f;
            }
            tw.Kill(cord);
            cord.stretch = cord.y = 0f;
            cord.gripTime = -1f;
            game.setup?.Invoke();
        }

        void PlayStage()
        {
            bpm = 96f + 20f * Mathf.Log(round + 1, 2f);
            rate = bpm / 96f;
            limit = stage.limit / Mathf.Sqrt(rate);
            State(stage.id);
        }

        /// <summary>A menu switch replaces the current attempt, even mid-drop or mid-transition.</summary>
        void SelectStage(Stage game)
        {
            tw.Kill(fx);
            tw.Kill(fallTag);
            bridge = null;
            destination = game;
            hover = -1;
            sparks.Clear();
            limit = 0f;
            fx.loss = 0f;
            Prepare(game);
            if (HasBgm && !music.isPlaying) StartMusic(OpeningBeat);
            tw.To(fx, () => fx.detail, v => fx.detail = v, 1f, game.selectSeconds, Ease.Power2Out, done: PlayStage);
        }

        void Fail()
        {
            State("lost");
            drag = null;
            ClearControls();
            synth.Note(247f, .64f, .13f, 42f, 0f, Wave.Triangle);
            shake = .5f;
            tw.To(popTag, () => shake, v => shake = v, 0f, .4f, Ease.Power2Out);
            tw.To(fx, () => fx.loss, v => fx.loss = v, 1f, .48f, Ease.Power2Out,
                done: () => { if (RebootOnFail) tw.Call(popTag, .55f, PowerOff); else State("over"); });
        }

        // Old-monitor switch-off: the picture collapses into a bright line, then a dot, then black.
        void PowerOff()
        {
            State("off");
            StopMusic(.4f);
            synth.Note(1400f, .22f, .05f, 90f, 0f, Wave.Triangle);
            synth.Note(55f, .35f, .12f, 30f);
            tw.Kill(fx);
            tw.To(popTag, () => cameraBlend, v => cameraBlend = v, 0f, .14f, Ease.Power2Out);
            tw.FromTo(popTag, v => flashImage.color = new Color(.85f, 1f, .9f, v), 0f, .18f, .1f, Ease.Power2In);
            tw.FromTo(popTag, v => crtY = v, 1f, .006f, .16f, Ease.Power3Out);
            tw.FromTo(popTag, v => flashImage.color = new Color(.85f, 1f, .9f, v), .18f, 0f, .2f, Ease.Power2Out, .1f);
            tw.FromTo(popTag, v => crtX = v, 1f, 0f, .24f, Ease.Power2In, .2f);
            tw.Call(popTag, .75f, () => GameOver?.Invoke());
        }

        void Retry()
        {
            State("retry");
            const float t = .45f;
            tw.To(fx, () => fx.loss, v => fx.loss = v, 0f, t, Ease.Power2InOut);
            tw.To(fx, () => fx.detail, v => fx.detail = v, 0f, t, Ease.Power2InOut);
            tw.To(fx, () => fx.fill, v => fx.fill = v, 0f, t, Ease.Power2InOut);
            tw.To(fx, () => fx.open, v => fx.open = v, 0f, t, Ease.Power2InOut);
            tw.To(fx, () => fx.hammerTurn, v => fx.hammerTurn = v, 1f, t, Ease.Power2InOut);
            tw.To(fx, () => fx.vertical, v => fx.vertical = v, 0f, t, Ease.Power2InOut, done: Restart);
        }

#if UNITY_EDITOR
        // Editor-only hooks for scripted play-testing (pointer coordinates are canvas units).
        [System.NonSerialized] public bool DebugIgnoreMouse, DebugNoTimeLimit, DebugAutoDrop;
        public string DebugMode => mode;
        public float DebugBridge => bridge?.at ?? -1f;
        public object DebugMini => mini;
        public void DebugStage(string id) => SelectStage(stages[id]);
        public void DebugFinish() => Finish();
        public void DebugMenu(bool open) => SetMenu(open);

        public void DebugPointer(string kind, Vector2 p)
        {
            if (kind == "down") PointerDown(p);
            else if (kind == "move") Move(p);
            else { Move(p); Release(); }
        }

        public void DebugKey(KeyCode k, bool down)
        {
            if (down) KeyDown(k);
            else held.Remove(k);
        }
#endif

        void Step(float dt)
        {
            UpdateShards(dt);
            if (bridge != null)
            {
                if (mode == EndingId) { UpdateEnding(dt); return; }
                AdvanceBridge();
                if (mode != EndingId) PlayNotes();
                return;
            }
            if (stage != null && mode != "lost" && mode != "over" && mode != "retry" && mode != "off" && mode != "idle") PlayNotes();
            if (Playing || mode == "fall")
            {
                if (!MiniActive || !mini.ClockStopped) elapsed += dt;
#if UNITY_EDITOR
                if (DebugNoTimeLimit && limit > 0f) elapsed = Mathf.Min(elapsed, limit * .4f);
#endif
                if (limit > 0f && elapsed >= limit) { Fail(); return; }
            }
            if (MiniActive) mini.Update(dt);
            if (mode == "drop")
            {
                // The block swings between -2 and 4 and is over its place right on the beat.
                if (!sway.On) sway.Begin(HeardBeats);
                float target = pieces[placed].x, side = sway.At(HeardBeats);
                float pos = target + side * (side < 0f ? target + 2f : 4f - target);
                aligned = InTime(sway);
                block = aligned ? target : pos;
#if UNITY_EDITOR
                if (DebugAutoDrop && aligned) Drop();
#endif
            }
        }
    }
}
