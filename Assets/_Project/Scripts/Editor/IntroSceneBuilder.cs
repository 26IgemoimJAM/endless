using System.Collections.Generic;
using System.IO;
using Endless.Intro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace Endless.EditorTools
{
    /// <summary>
    /// Builds Assets/_Project/Scenes/Intro.unity from scratch: a daylit room with a desk,
    /// monitor and keyboard, and the intro director that pushes in on the monitor.
    /// Re-run from the menu after changing anything here.
    /// </summary>
    public static class IntroSceneBuilder
    {
        const string Root = "Assets/_Project";
        const string ScenePath = Root + "/Scenes/Intro.unity";
        const string MatDir = Root + "/Materials/Intro";
        const string GenDir = Root + "/Art/Generated";
        const string PH = Root + "/Art/PolyHaven";

        // Room extents (meters). The window is in the +Z wall, the desk against the -X wall.
        const float RoomMinX = -2.6f, RoomMaxX = 2.6f, RoomMinZ = -2.2f, RoomMaxZ = 3.6f, RoomH = 2.7f;

        // Desk.
        const float DeskTop = 0.75f, DeskDepth = 0.7f, DeskWidth = 1.5f, DeskZ = 0.8f;
        static float DeskFrontX => RoomMinX + DeskDepth;

        // Monitor (27", 16:9) and its screen canvas.
        const float MonW = 0.615f, MonH = 0.358f, MonD = 0.022f;
        public const int ScreenPxW = 1600, ScreenPxH = 900;
        const float ScreenScale = 0.6f / ScreenPxW; // 1600 x 900 px -> 0.600 x 0.3375 m
        public const float FillFactor = 0.97f;      // must match IntroDirector.fillFactor

        [MenuItem("Endless/Build Intro Scene")]
        public static void Build()
        {
            EnsureFolders();
            ConfigureTextures();
            ConfigureModels();
            ClearGeneratedBoxes();

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            SetupLighting();
            BuildRoom();
            BuildDesk(out var screenCanvas, out var screenView);
            MarkStatic(GameObject.Find("Room").transform, 1f);
            MarkStatic(GameObject.Find("Desk Setup").transform, DeskLightmapScale);
            BuildProbes();

            // Seated-ish eye height, ~1.5 m back and a touch to the right of the monitor.
            var cam = BuildCamera(new Vector3(-0.85f, 1.27f, 1.08f), screenCanvas.position);
            var volume = BuildPostProcessing(cam, Vector3.Distance(cam.transform.position, screenCanvas.position), out var dofVolume);
            BuildUiAndDirector(cam, screenCanvas, screenView, volume, dofVolume);

            EditorSceneManager.SaveScene(scene, ScenePath);
            AddToBuildSettings(ScenePath);
            Debug.Log("[IntroSceneBuilder] Built " + ScenePath + ", baking lighting...");
            BakeLighting();
        }

        // ------------------------------------------------------------------ baked GI

        // The camera spends the whole intro close to the desk: give it denser lightmaps.
        const float DeskLightmapScale = 4f;
        // Below this size (m) an object is lit by light probes rather than its own lightmap.
        const float ProbeLitSize = 0.2f;

        /// <summary>Bakes lightmaps, light probes and the reflection probe of the open intro scene.</summary>
        [MenuItem("Endless/Bake Intro Lighting")]
        public static void BakeLighting()
        {
            var scene = EditorSceneManager.GetActiveScene();
            if (scene.path != ScenePath)
                scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            Lightmapping.lightingSettings = LightingAsset();
            var started = System.DateTime.Now;
            void Done()
            {
                Lightmapping.bakeCompleted -= Done;
                EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());
                Debug.Log($"[IntroSceneBuilder] Lighting baked in {(System.DateTime.Now - started).TotalSeconds:0}s");
            }
            Lightmapping.bakeCompleted += Done;
            if (!Lightmapping.BakeAsync())
            {
                Lightmapping.bakeCompleted -= Done;
                Debug.LogError("[IntroSceneBuilder] Could not start the lighting bake");
            }
        }

        static LightingSettings LightingAsset()
        {
            string path = $"{MatDir}/IntroLighting.lighting";
            var ls = Load<LightingSettings>(path);
            if (ls == null)
            {
                ls = new LightingSettings { name = "IntroLighting" };
                AssetDatabase.CreateAsset(ls, path);
            }
            ls.bakedGI = true;
            ls.realtimeGI = false;
            ls.mixedBakeMode = MixedLightingMode.Shadowmask;
            ls.lightmapper = LightingSettings.Lightmapper.ProgressiveGPU;
            ls.lightmapResolution = 40f;
            ls.lightmapPadding = 4;
            ls.lightmapMaxSize = 2048;
            ls.directSampleCount = 64;
            ls.indirectSampleCount = 1024;
            ls.environmentSampleCount = 1024;
            ls.maxBounces = 4;
            ls.indirectScale = 1.25f;
            ls.ao = true;
            ls.aoMaxDistance = 0.5f;
            ls.aoExponentIndirect = 1f;
            ls.aoExponentDirect = 0f;
            ls.directionalityMode = LightmapsMode.CombinedDirectional;
            ls.lightmapCompression = LightmapCompression.HighQuality;
            ls.filteringMode = LightingSettings.FilterMode.Auto;
            EditorUtility.SetDirty(ls);
            return ls;
        }

        /// <summary>Generate lightmap UVs for every Poly Haven model.</summary>
        static void ConfigureModels()
        {
            foreach (var guid in AssetDatabase.FindAssets("t:Model", new[] { $"{PH}/Models" }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                if (!(AssetImporter.GetAtPath(path) is ModelImporter mi) || mi.generateSecondaryUV) continue;
                mi.generateSecondaryUV = true;
                mi.SaveAndReimport();
            }
        }

        static void ClearGeneratedBoxes()
        {
            boxCache.Clear();
            foreach (var guid in AssetDatabase.FindAssets("Box_ t:Mesh", new[] { GenDir }))
                AssetDatabase.DeleteAsset(AssetDatabase.GUIDToAssetPath(guid));
        }

        static void MarkStatic(Transform root, float lightmapScale)
        {
            const StaticEditorFlags flags = StaticEditorFlags.ContributeGI | StaticEditorFlags.BatchingStatic |
                                            StaticEditorFlags.ReflectionProbeStatic | StaticEditorFlags.OccluderStatic |
                                            StaticEditorFlags.OccludeeStatic;
            foreach (var r in root.GetComponentsInChildren<MeshRenderer>())
            {
                GameObjectUtility.SetStaticEditorFlags(r.gameObject, flags);
                var mesh = r.GetComponent<MeshFilter>()?.sharedMesh;
                bool small = r.bounds.size.magnitude < ProbeLitSize;
                bool foliage = r.name.Contains("plant");
                bool hasUv2 = mesh != null && mesh.uv2 != null && mesh.uv2.Length > 0;
                if (small || foliage || !hasUv2)
                {
                    // Tiny or leafy parts would get only a few blotchy texels: light them by probes.
                    r.receiveGI = ReceiveGI.LightProbes;
                    r.lightProbeUsage = LightProbeUsage.BlendProbes;
                }
                else
                {
                    r.receiveGI = ReceiveGI.Lightmaps;
                    var so = new SerializedObject(r);
                    so.FindProperty("m_ScaleInLightmap").floatValue = lightmapScale;
                    so.ApplyModifiedPropertiesWithoutUndo();
                }
            }
        }

        static void BuildProbes()
        {
            var positions = new List<Vector3>();
            // Coarse grid through the room.
            for (float x = RoomMinX + 0.3f; x <= RoomMaxX - 0.2f; x += 0.8f)
            for (float z = RoomMinZ + 0.3f; z <= RoomMaxZ - 0.2f; z += 0.8f)
                foreach (float y in new[] { 0.25f, 1.1f, 1.9f, 2.5f })
                    positions.Add(new Vector3(x, y, z));
            // Dense grid over the desk, where the probe-lit props sit.
            for (float x = RoomMinX + 0.08f; x <= DeskFrontX + 0.15f; x += 0.15f)
            for (float z = DeskZ - DeskWidth / 2f; z <= DeskZ + DeskWidth / 2f + 0.01f; z += 0.15f)
                foreach (float y in new[] { DeskTop + 0.03f, DeskTop + 0.15f, DeskTop + 0.4f })
                    positions.Add(new Vector3(x, y, z));
            var group = new GameObject("Light Probes").AddComponent<LightProbeGroup>();
            group.probePositions = positions.ToArray();

            // One baked reflection probe in front of the desk, box-projected onto the room.
            var probe = new GameObject("Reflection Probe").AddComponent<ReflectionProbe>();
            var at = new Vector3(DeskFrontX + 0.35f, 1.15f, DeskZ);
            probe.transform.position = at;
            var roomCenter = new Vector3((RoomMinX + RoomMaxX) / 2f, RoomH / 2f, (RoomMinZ + RoomMaxZ) / 2f);
            probe.center = roomCenter - at;
            probe.size = new Vector3(RoomMaxX - RoomMinX, RoomH, RoomMaxZ - RoomMinZ);
            probe.mode = ReflectionProbeMode.Baked;
            probe.boxProjection = true;
            // No blending toward the sky near the box edges: the room is closed, and the desk sits
            // right against a wall, where the sky would wash dark objects out to grey.
            probe.blendDistance = 0f;
            probe.resolution = 256;
            probe.hdr = true;
        }

        // ------------------------------------------------------------------ assets

        static void EnsureFolders()
        {
            foreach (var d in new[] { MatDir, GenDir })
                if (!AssetDatabase.IsValidFolder(d))
                {
                    Directory.CreateDirectory(d);
                    AssetDatabase.Refresh();
                }
        }

        static void ConfigureTextures()
        {
            foreach (var guid in AssetDatabase.FindAssets("t:Texture", new[] { PH }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                if (!(AssetImporter.GetAtPath(path) is TextureImporter ti)) continue;
                bool changed = false;
                string f = Path.GetFileName(path).ToLowerInvariant();
                bool isNormal = f.Contains("nor_gl");
                bool isLinear = f.Contains("rough") || f.Contains("metal");
                if (isNormal && ti.textureType != TextureImporterType.NormalMap) { ti.textureType = TextureImporterType.NormalMap; changed = true; }
                if (isLinear && ti.sRGBTexture) { ti.sRGBTexture = false; changed = true; }
                if (ti.maxTextureSize != 2048) { ti.maxTextureSize = 2048; changed = true; }
                if (changed) ti.SaveAndReimport();
            }
        }

        static Material Lit(string name, Color color, Texture albedo = null, Texture normal = null,
            float smoothness = 0.4f, float metallic = 0f, Vector2? tiling = null, float normalScale = 1f)
        {
            string path = $"{MatDir}/{name}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.SetColor("_BaseColor", color);
            mat.SetTexture("_BaseMap", albedo);
            mat.SetTexture("_BumpMap", normal);
            mat.SetFloat("_BumpScale", normalScale);
            if (normal != null) mat.EnableKeyword("_NORMALMAP"); else mat.DisableKeyword("_NORMALMAP");
            mat.SetFloat("_Smoothness", smoothness);
            mat.SetFloat("_Metallic", metallic);
            var t = tiling ?? Vector2.one;
            mat.SetTextureScale("_BaseMap", t);
            mat.mainTextureScale = t;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static T Load<T>(string path) where T : Object => AssetDatabase.LoadAssetAtPath<T>(path);

        static Texture FindTex(string folder, string contains)
        {
            foreach (var guid in AssetDatabase.FindAssets("t:Texture", new[] { folder }))
            {
                var p = AssetDatabase.GUIDToAssetPath(guid);
                if (Path.GetFileName(p).Contains(contains)) return Load<Texture>(p);
            }
            return null;
        }

        static Material ModelMat(string model, float smoothness)
        {
            string dir = $"{PH}/Models/{model}";
            return Lit(model, Color.white, FindTex(dir, "_diff_"), FindTex(dir, "_nor_gl_"), smoothness);
        }

        // ------------------------------------------------------------------ lighting

        static void SetupLighting()
        {
            var hdri = Load<Texture>($"{PH}/Textures/HDRI/kloofendal_48d_partly_cloudy_puresky_2k.hdr");
            string skyPath = $"{MatDir}/Sky.mat";
            var sky = Load<Material>(skyPath);
            if (sky == null)
            {
                sky = new Material(Shader.Find("Skybox/Panoramic"));
                AssetDatabase.CreateAsset(sky, skyPath);
            }
            sky.SetTexture("_MainTex", hdri);
            sky.SetFloat("_Exposure", 1.1f);
            sky.SetFloat("_Rotation", 40f);
            RenderSettings.skybox = sky;
            RenderSettings.ambientMode = AmbientMode.Skybox;
            RenderSettings.ambientIntensity = 1.6f;   // sky light through the window, baked
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Skybox;

            // Afternoon sun shining in through the window in the far (+Z) wall. Mixed: direct light
            // (and its highlights) stays realtime, its shadows and every bounce are baked.
            // The sky seen through the window is the other light source; its bounces are baked too.
            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1f, 0.94f, 0.84f);
            sun.intensity = 2.6f;
            sun.lightmapBakeType = LightmapBakeType.Mixed;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 1f;
            sun.shadowAngle = 1.2f;   // soft baked penumbra
            sun.bounceIntensity = 1f;
            sun.transform.rotation = Quaternion.Euler(28f, 200f, 0f);
            RenderSettings.sun = sun;
            // Static shadows always come from the soft baked shadowmask.
            QualitySettings.shadowmaskMode = ShadowmaskMode.Shadowmask;
        }

        // ------------------------------------------------------------------ room

        static void BuildRoom()
        {
            var room = new GameObject("Room").transform;
            var wallTex = FindTex($"{PH}/Textures/plastered_wall", "_diff_");
            var wallNor = FindTex($"{PH}/Textures/plastered_wall", "_nor_gl_");
            var floorTex = FindTex($"{PH}/Textures/laminate_floor_02", "_diff_");
            var floorNor = FindTex($"{PH}/Textures/laminate_floor_02", "_nor_gl_");

            float w = RoomMaxX - RoomMinX, d = RoomMaxZ - RoomMinZ, cx = (RoomMinX + RoomMaxX) / 2f, cz = (RoomMinZ + RoomMaxZ) / 2f;
            var wall = Lit("Wall", new Color(0.93f, 0.91f, 0.87f), wallTex, wallNor, 0.15f, 0f, new Vector2(2.5f, 1.3f), 0.6f);
            var wallSide = Lit("WallSide", new Color(0.93f, 0.91f, 0.87f), wallTex, wallNor, 0.15f, 0f, new Vector2(3f, 1.3f), 0.6f);
            var floor = Lit("Floor", Color.white, floorTex, floorNor, 0.45f, 0f, new Vector2(2.6f, 2.9f));
            var ceiling = Lit("Ceiling", new Color(0.95f, 0.95f, 0.94f), null, null, 0.1f);
            var trim = Lit("WindowFrame", new Color(0.96f, 0.96f, 0.95f), null, null, 0.5f);

            // Shells overlap at the corners so no sunlight leaks through the seams.
            const float o = 0.4f;
            Box(room, "Floor", new Vector3(cx, -0.1f, cz), new Vector3(w + o, 0.2f, d + o), floor);
            Box(room, "Ceiling", new Vector3(cx, RoomH + 0.1f, cz), new Vector3(w + o, 0.2f, d + o), ceiling);
            Box(room, "Wall Back", new Vector3(cx, RoomH / 2, RoomMinZ - 0.1f), new Vector3(w + o, RoomH + o, 0.2f), wall);
            Box(room, "Wall Left", new Vector3(RoomMinX - 0.1f, RoomH / 2, cz), new Vector3(0.2f, RoomH + o, d + o), wallSide);
            Box(room, "Wall Right", new Vector3(RoomMaxX + 0.1f, RoomH / 2, cz), new Vector3(0.2f, RoomH + o, d + o), wallSide);

            // Far wall with a large window opening.
            float wx0 = -1.5f, wx1 = 1.3f, wy0 = 0.75f, wy1 = 2.35f, z = RoomMaxZ + 0.1f;
            Box(room, "Wall Front L", new Vector3((RoomMinX + wx0) / 2, RoomH / 2, z), new Vector3(wx0 - RoomMinX, RoomH, 0.2f), wall);
            Box(room, "Wall Front R", new Vector3((wx1 + RoomMaxX) / 2, RoomH / 2, z), new Vector3(RoomMaxX - wx1, RoomH, 0.2f), wall);
            Box(room, "Wall Front Bottom", new Vector3((wx0 + wx1) / 2, wy0 / 2, z), new Vector3(wx1 - wx0, wy0, 0.2f), wall);
            Box(room, "Wall Front Top", new Vector3((wx0 + wx1) / 2, (wy1 + RoomH) / 2, z), new Vector3(wx1 - wx0, RoomH - wy1, 0.2f), wall);
            var win = new GameObject("Window").transform;
            win.SetParent(room);
            float ft = 0.05f, fz = RoomMaxZ + 0.02f;
            Box(win, "Frame L", new Vector3(wx0 + ft / 2, (wy0 + wy1) / 2, fz), new Vector3(ft, wy1 - wy0, 0.12f), trim);
            Box(win, "Frame R", new Vector3(wx1 - ft / 2, (wy0 + wy1) / 2, fz), new Vector3(ft, wy1 - wy0, 0.12f), trim);
            Box(win, "Frame Top", new Vector3((wx0 + wx1) / 2, wy1 - ft / 2, fz), new Vector3(wx1 - wx0, ft, 0.12f), trim);
            Box(win, "Sill", new Vector3((wx0 + wx1) / 2, wy0 + ft / 2, fz - 0.05f), new Vector3(wx1 - wx0 + 0.1f, ft, 0.22f), trim);
            Box(win, "Mullion", new Vector3((wx0 + wx1) / 2, (wy0 + wy1) / 2, fz), new Vector3(0.04f, wy1 - wy0, 0.08f), trim);

            // Skirting boards.
            Box(room, "Skirting Back", new Vector3(cx, 0.04f, RoomMinZ + 0.01f), new Vector3(w, 0.08f, 0.02f), trim);
            Box(room, "Skirting Left", new Vector3(RoomMinX + 0.01f, 0.04f, cz), new Vector3(0.02f, 0.08f, d), trim);
            Box(room, "Skirting Right", new Vector3(RoomMaxX - 0.01f, 0.04f, cz), new Vector3(0.02f, 0.08f, d), trim);

            // Furniture (Poly Haven, CC0).
            Place(room, "sofa_02", new Vector3(0.4f, 0f, RoomMinZ + 0.45f), 0f, 0.25f);
            Place(room, "modern_coffee_table_01", new Vector3(0.4f, 0f, -0.75f), 0f, 0.55f);
            Place(room, "side_table_01", new Vector3(1.75f, 0f, RoomMinZ + 0.4f), 0f, 0.35f);
            Place(room, "wooden_display_shelves_01", new Vector3(RoomMinX + 0.2f, 0f, 2.55f), 90f, 0.35f);
            Place(room, "wooden_display_shelves_01", new Vector3(RoomMaxX - 0.2f, 0f, 1.2f), -90f, 0.35f);
            Place(room, "modern_ceiling_lamp_01", new Vector3(0f, RoomH - 1.17f, 0.6f), 0f, 0.5f);
        }

        // ------------------------------------------------------------------ desk setup

        static void BuildDesk(out RectTransform screen, out LoadingScreenView view)
        {
            var desk = new GameObject("Desk Setup").transform;
            var oak = Lit("DeskOak", Color.white,
                FindTex($"{PH}/Textures/oak_veneer_01", "_diff_"),
                FindTex($"{PH}/Textures/oak_veneer_01", "_nor_gl_"), 0.45f, 0f, new Vector2(1.2f, 0.6f));
            var steel = Lit("DeskSteel", new Color(0.06f, 0.06f, 0.065f), null, null, 0.45f, 0.9f);

            // Top (long side along Z) on a black steel sled frame.
            float cx = RoomMinX + DeskDepth / 2f;
            Box(desk, "Desk Top", new Vector3(cx, DeskTop - 0.015f, DeskZ), new Vector3(DeskDepth, 0.03f, DeskWidth), oak);
            foreach (float s in new[] { -1f, 1f })
            {
                float z = DeskZ + s * (DeskWidth / 2f - 0.08f);
                Box(desk, "Leg Front", new Vector3(DeskFrontX - 0.06f, (DeskTop - 0.03f) / 2f, z), new Vector3(0.04f, DeskTop - 0.03f, 0.04f), steel);
                Box(desk, "Leg Back", new Vector3(RoomMinX + 0.06f, (DeskTop - 0.03f) / 2f, z), new Vector3(0.04f, DeskTop - 0.03f, 0.04f), steel);
                Box(desk, "Foot", new Vector3(cx, 0.015f, z), new Vector3(DeskDepth - 0.04f, 0.03f, 0.05f), steel);
                Box(desk, "Rail", new Vector3(cx, DeskTop - 0.06f, z), new Vector3(DeskDepth - 0.04f, 0.04f, 0.04f), steel);
            }
            Box(desk, "Back Rail", new Vector3(RoomMinX + 0.06f, DeskTop - 0.06f, DeskZ), new Vector3(0.04f, 0.04f, DeskWidth - 0.16f), steel);

            // Everything on the desk faces +X (toward the room); local +X runs along world +Z.
            var facing = Quaternion.Euler(0f, -90f, 0f);
            screen = BuildMonitor(desk, new Vector3(RoomMinX + 0.27f, DeskTop, DeskZ), facing, out view);
            BuildKeyboard(desk, new Vector3(DeskFrontX - 0.2f, DeskTop, DeskZ - 0.02f), facing);
            BuildMouse(desk, new Vector3(DeskFrontX - 0.2f, DeskTop, DeskZ + 0.33f), facing);

            // Props (Poly Haven, CC0).
            Place(desk, "industrial_pipe_lamp", new Vector3(RoomMinX + 0.2f, DeskTop, DeskZ - 0.58f), 60f, 0.5f);
            Place(desk, "potted_plant_04", new Vector3(RoomMinX + 0.18f, DeskTop, DeskZ + 0.6f), 0f, 0.3f);
            float a4Top = PlacePart(desk, "office_notepads", "office_notepads_a4_stack", new Vector3(DeskFrontX - 0.27f, DeskTop, DeskZ - 0.42f), -84f, 0.2f);
            PlacePart(desk, "stationery_supplies", "stationery_supplies_pen_blue", new Vector3(DeskFrontX - 0.25f, a4Top, DeskZ - 0.38f), 115f, 0.5f);
            PlacePart(desk, "office_notepads", "office_notepads_sticky_stack", new Vector3(DeskFrontX - 0.1f, DeskTop, DeskZ - 0.62f), 12f, 0.2f);
            PlacePart(desk, "office_notepads", "office_notepads_yellow_pad", new Vector3(RoomMinX + 0.2f, DeskTop, DeskZ - 0.31f), -95f, 0.2f);
            PlacePart(desk, "stationery_supplies", "stationery_supplies_pencilcup", new Vector3(RoomMinX + 0.16f, DeskTop, DeskZ + 0.36f), 0f, 0.3f);
        }

        /// <summary>
        /// Places one named part of a Poly Haven multi-object model (they ship as showcase layouts)
        /// so its footprint is centred on pos.xz and it rests on pos.y. Returns the part's top height.
        /// </summary>
        static float PlacePart(Transform parent, string model, string part, Vector3 pos, float yaw, float smoothness)
        {
            var go = Place(parent, model, Vector3.zero, 0f, smoothness);
            Transform keep = null;
            foreach (var t in go.GetComponentsInChildren<Transform>())
                if (t.name == part) keep = t;
            if (keep == null)
            {
                Debug.LogWarning($"[IntroSceneBuilder] {model} has no part {part}");
                Object.DestroyImmediate(go);
                return pos.y;
            }
            PrefabUtility.UnpackPrefabInstance(go, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            keep.SetParent(parent, true);
            Object.DestroyImmediate(go);

            keep.rotation = Quaternion.Euler(0f, yaw, 0f) * keep.rotation;
            var b = keep.GetComponent<Renderer>().bounds;
            keep.position += new Vector3(pos.x - b.center.x, pos.y - b.min.y, pos.z - b.center.z);
            return pos.y + b.size.y;
        }

        static RectTransform BuildMonitor(Transform parent, Vector3 standBase, Quaternion facing, out LoadingScreenView view)
        {
            var mon = new GameObject("Monitor").transform;
            mon.SetParent(parent);
            mon.SetPositionAndRotation(standBase, facing);

            var plastic = Lit("MonitorBody", new Color(0.035f, 0.035f, 0.038f), null, null, 0.35f, 0.2f);
            var glass = Lit("MonitorGlass", new Color(0.004f, 0.004f, 0.005f), null, null, 0.92f);
            var alu = Lit("MonitorStand", new Color(0.32f, 0.32f, 0.34f), null, null, 0.6f, 0.95f);

            // Stand: flat base, neck; panel center ~0.29 m above the desk.
            const float panelY = 0.29f;
            LocalBox(mon, "Base", new Vector3(0f, 0.006f, 0.07f), new Vector3(0.26f, 0.012f, 0.2f), alu);
            LocalBox(mon, "Neck", new Vector3(0f, 0.16f, 0.1f), new Vector3(0.06f, 0.3f, 0.022f), alu);
            LocalBox(mon, "Back Housing", new Vector3(0f, panelY - 0.01f, MonD / 2f + 0.012f), new Vector3(0.42f, 0.24f, 0.026f), plastic);

            var panel = new GameObject("Panel", typeof(MeshFilter), typeof(MeshRenderer)).transform;
            panel.SetParent(mon, false);
            panel.localPosition = new Vector3(0f, panelY, 0f);
            panel.localRotation = Quaternion.Euler(4f, 0f, 0f); // top tilted slightly back
            var mesh = SlabMesh("MonitorPanel", MonW, MonH, MonD, 0.005f);
            panel.GetComponent<MeshFilter>().sharedMesh = mesh;
            panel.GetComponent<MeshRenderer>().sharedMaterials = new[] { plastic, glass };

            // World-space screen just in front of the glass (viewer looks along +Z).
            var canvasGo = new GameObject("Screen Canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            canvasGo.transform.SetParent(panel, false);
            canvasGo.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
            var screen = (RectTransform)canvasGo.transform;
            screen.sizeDelta = new Vector2(ScreenPxW, ScreenPxH);
            screen.localScale = Vector3.one * ScreenScale;
            screen.localPosition = new Vector3(0f, 0.0055f, -MonD / 2f - 0.0004f);
            screen.localRotation = Quaternion.identity;
            canvasGo.GetComponent<CanvasScaler>().dynamicPixelsPerUnit = 3f;
            view = BuildLoadingUi(screen);
            return screen;
        }

        static void BuildKeyboard(Transform parent, Vector3 pos, Quaternion facing)
        {
            var kb = new GameObject("Keyboard").transform;
            kb.SetParent(parent);
            kb.SetPositionAndRotation(pos, facing);

            var caseMat = Lit("KeyboardCase", new Color(0.13f, 0.13f, 0.14f), null, null, 0.55f, 0.85f);
            var plate = Lit("KeyboardPlate", new Color(0.05f, 0.05f, 0.055f), null, null, 0.3f);
            var keyMat = Lit("KeyCaps", new Color(0.075f, 0.075f, 0.08f), null, null, 0.38f);

            const float u = 0.019f, baseH = 0.016f;
            float width = 15 * u + 0.022f, depth = 6 * u + 0.016f;
            // Case lies flat: slab built in XY, rotated so its "front" faces up.
            var body = new GameObject("Case", typeof(MeshFilter), typeof(MeshRenderer)).transform;
            body.SetParent(kb, false);
            body.localPosition = new Vector3(0f, baseH / 2f, 0f);
            body.localRotation = Quaternion.Euler(90f, 0f, 0f);
            body.GetComponent<MeshFilter>().sharedMesh = SlabMesh("KeyboardCase", width, depth, baseH, 0.006f);
            body.GetComponent<MeshRenderer>().sharedMaterials = new[] { caseMat, plate };

            // Key caps combined into one mesh (75% layout, rows from the far edge).
            float[][] rows =
            {
                new[] { 1f, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1 },
                new[] { 1f, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 2 },
                new[] { 1.5f, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1.5f },
                new[] { 1.75f, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 2.25f },
                new[] { 2.25f, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1.75f, 1 },
                new[] { 1.25f, 1.25f, 1.25f, 6.25f, 1, 1, 1, 1, 1 },
            };
            var cube = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
            var parts = new List<CombineInstance>();
            for (int r = 0; r < rows.Length; r++)
            {
                float z = (2.5f - r) * u;
                float x = -7.5f * u;
                foreach (float w in rows[r])
                {
                    float kx = x + w * u / 2f;
                    float h = r == 0 ? 0.006f : 0.008f;
                    var m = Matrix4x4.TRS(new Vector3(kx, baseH + h / 2f - 0.001f, z), Quaternion.identity,
                        new Vector3(w * u - 0.0028f, h, u - 0.0028f));
                    parts.Add(new CombineInstance { mesh = cube, transform = m });
                    x += w * u;
                }
            }
            var keysMesh = SaveMesh("KeyCaps", m2 => m2.CombineMeshes(parts.ToArray(), true, true));
            var keys = new GameObject("Keys", typeof(MeshFilter), typeof(MeshRenderer));
            keys.transform.SetParent(kb, false);
            keys.GetComponent<MeshFilter>().sharedMesh = keysMesh;
            keys.GetComponent<MeshRenderer>().sharedMaterial = keyMat;
        }

        static void BuildMouse(Transform parent, Vector3 pos, Quaternion facing)
        {
            var root = new GameObject("Mouse").transform;
            root.SetParent(parent);
            root.SetPositionAndRotation(pos, facing);
            var pad = Lit("MousePad", new Color(0.03f, 0.03f, 0.035f), null, null, 0.08f);
            var shell = Lit("MouseShell", new Color(0.06f, 0.06f, 0.065f), null, null, 0.5f);
            LocalBox(root, "Pad", new Vector3(0f, 0.0015f, 0.02f), new Vector3(0.28f, 0.003f, 0.24f), pad);
            var mouse = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            mouse.name = "Mouse Body";
            Object.DestroyImmediate(mouse.GetComponent<Collider>());
            mouse.transform.SetParent(root, false);
            mouse.transform.localPosition = new Vector3(0f, 0.012f, 0.03f);
            mouse.transform.localRotation = Quaternion.Euler(0f, -8f, 0f);
            mouse.transform.localScale = new Vector3(0.062f, 0.036f, 0.11f);
            mouse.GetComponent<Renderer>().sharedMaterial = shell;
        }

        static Mesh SlabMesh(string name, float w, float h, float d, float radius)
            => SaveMesh(name, m => PhoneMesh.Fill(m, w, h, d, radius));

        static Mesh SaveMesh(string name, System.Action<Mesh> fill)
        {
            string path = $"{GenDir}/{name}.asset";
            var mesh = Load<Mesh>(path);
            if (mesh == null)
            {
                mesh = new Mesh { name = name };
                AssetDatabase.CreateAsset(mesh, path);
            }
            mesh.Clear();
            fill(mesh);
            mesh.name = name;
            Unwrapping.GenerateSecondaryUVSet(mesh);   // lightmap UVs
            EditorUtility.SetDirty(mesh);
            return mesh;
        }

        static readonly Dictionary<string, Mesh> boxCache = new Dictionary<string, Mesh>();

        /// <summary>
        /// A cube with its size baked into the vertices (UV0 stays 0..1 per face, so tiled materials
        /// look as before) and proper lightmap UVs: a scaled primitive cube would give a thin wall's
        /// edges as many lightmap texels as its faces.
        /// </summary>
        static Mesh BoxMesh(Vector3 size)
        {
            string key = string.Format(System.Globalization.CultureInfo.InvariantCulture,
                "Box_{0:0.####}x{1:0.####}x{2:0.####}", size.x, size.y, size.z);
            if (boxCache.TryGetValue(key, out var cached) && cached != null) return cached;
            var cube = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
            var mesh = SaveMesh(key, m =>
            {
                var v = cube.vertices;
                for (int i = 0; i < v.Length; i++) v[i] = Vector3.Scale(v[i], size);
                m.vertices = v;
                m.normals = cube.normals;
                m.uv = cube.uv;
                m.triangles = cube.triangles;
                m.RecalculateTangents();
                m.RecalculateBounds();
            });
            boxCache[key] = mesh;
            return mesh;
        }

        static GameObject MakeBox(Transform parent, string name, Vector3 size, Material mat)
        {
            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(parent, false);
            go.GetComponent<MeshFilter>().sharedMesh = BoxMesh(size);
            go.GetComponent<MeshRenderer>().sharedMaterial = mat;
            return go;
        }

        static void LocalBox(Transform parent, string name, Vector3 localPos, Vector3 size, Material mat)
            => MakeBox(parent, name, size, mat).transform.localPosition = localPos;

        static void Box(Transform parent, string name, Vector3 pos, Vector3 size, Material mat)
            => MakeBox(parent, name, size, mat).transform.position = pos;

        static GameObject Place(Transform parent, string model, Vector3 pos, float yaw, float smoothness)
        {
            var prefab = Load<GameObject>($"{PH}/Models/{model}/{model}_2k.fbx")
                         ?? Load<GameObject>($"{PH}/Models/{model}/{model}_1k.fbx");
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            go.transform.SetParent(parent);
            go.transform.position = pos;
            go.transform.rotation = Quaternion.Euler(0f, yaw, 0f) * go.transform.rotation;
            var mat = ModelMat(model, smoothness);
            foreach (var r in go.GetComponentsInChildren<Renderer>())
            {
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++) mats[i] = mat;
                r.sharedMaterials = mats;
            }
            return go;
        }

        /// <summary>Black screen, green bar, label. Layout is relative to the 1600x900 screen frame.</summary>
        static LoadingScreenView BuildLoadingUi(RectTransform parent)
        {
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var green = new Color(0.22f, 1f, 0.36f);

            var bg = UiRect("Background", parent, Vector2.zero, Vector2.one);
            bg.gameObject.AddComponent<Image>().color = Color.black;

            var loading = UiRect("Loading", bg, Vector2.zero, Vector2.one);
            var frame = UiRect("Bar Frame", loading, new Vector2(0.25f, 0.475f), new Vector2(0.75f, 0.525f));
            frame.gameObject.AddComponent<Image>().color = new Color(green.r, green.g, green.b, 0.55f);
            var inner = UiRect("Bar Inner", frame, Vector2.zero, Vector2.one);
            inner.offsetMin = new Vector2(6f, 6f);
            inner.offsetMax = new Vector2(-6f, -6f);
            inner.gameObject.AddComponent<Image>().color = Color.black;
            var fillArea = UiRect("Fill Area", inner, Vector2.zero, Vector2.one);
            fillArea.offsetMin = new Vector2(4f, 4f);
            fillArea.offsetMax = new Vector2(-4f, -4f);
            var fill = UiRect("Fill", fillArea, Vector2.zero, new Vector2(0f, 1f));
            fill.gameObject.AddComponent<Image>().color = green;

            var labelRt = UiRect("Label", loading, new Vector2(0.25f, 0.39f), new Vector2(0.75f, 0.46f));
            var label = labelRt.gameObject.AddComponent<Text>();
            label.font = font;
            label.fontSize = 34;
            label.alignment = TextAnchor.MiddleLeft;
            label.color = green;
            label.text = "LOADING 0%_";

            // Reboot screen, shown after a game over.
            var reboot = UiRect("Reboot", bg, Vector2.zero, Vector2.one);
            var titleRt = UiRect("Title", reboot, new Vector2(0.08f, 0.74f), new Vector2(0.92f, 0.86f));
            var title = titleRt.gameObject.AddComponent<Text>();
            title.font = font;
            title.fontSize = 64;
            title.alignment = TextAnchor.MiddleLeft;
            title.color = green;
            title.text = "REBOOTING";
            var logRt = UiRect("Log", reboot, new Vector2(0.08f, 0.3f), new Vector2(0.92f, 0.7f));
            var log = logRt.gameObject.AddComponent<Text>();
            log.font = font;
            log.fontSize = 30;
            log.lineSpacing = 1.3f;
            log.alignment = TextAnchor.UpperLeft;
            log.color = new Color(green.r, green.g, green.b, 0.75f);
            var rFrame = UiRect("Bar Frame", reboot, new Vector2(0.08f, 0.16f), new Vector2(0.92f, 0.19f));
            rFrame.gameObject.AddComponent<Image>().color = new Color(green.r, green.g, green.b, 0.35f);
            var rInner = UiRect("Bar Inner", rFrame, Vector2.zero, Vector2.one);
            rInner.offsetMin = new Vector2(4f, 4f);
            rInner.offsetMax = new Vector2(-4f, -4f);
            rInner.gameObject.AddComponent<Image>().color = Color.black;
            var rFill = UiRect("Fill", rInner, Vector2.zero, new Vector2(0f, 1f));
            rFill.gameObject.AddComponent<Image>().color = green;
            reboot.gameObject.SetActive(false);

            var view = bg.gameObject.AddComponent<LoadingScreenView>();
            var so = new SerializedObject(view);
            so.FindProperty("loadingGroup").objectReferenceValue = loading.gameObject;
            so.FindProperty("rebootGroup").objectReferenceValue = reboot.gameObject;
            so.FindProperty("rebootTitle").objectReferenceValue = title;
            so.FindProperty("rebootLog").objectReferenceValue = log;
            so.FindProperty("rebootFill").objectReferenceValue = rFill;
            so.FindProperty("bar").objectReferenceValue = frame;
            so.FindProperty("fill").objectReferenceValue = fill;
            so.FindProperty("percentLabel").objectReferenceValue = label;
            so.ApplyModifiedPropertiesWithoutUndo();
            return view;
        }

        static RectTransform UiRect(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            return rt;
        }

        // ------------------------------------------------------------------ camera + post

        static Camera BuildCamera(Vector3 position, Vector3 lookAt)
        {
            var go = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener));
            go.tag = "MainCamera";
            var cam = go.GetComponent<Camera>();
            cam.nearClipPlane = 0.02f;
            cam.farClipPlane = 50f;
            cam.fieldOfView = 50f;
            go.transform.position = position;
            // Aim just above the screen centre.
            go.transform.rotation = Quaternion.LookRotation((lookAt + Vector3.up * 0.04f - position).normalized, Vector3.up);
            var data = go.AddComponent<UniversalAdditionalCameraData>();
            data.renderPostProcessing = true;
            data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            return cam;
        }

        static Volume BuildPostProcessing(Camera cam, float focus, out Volume dofVolume)
        {
            // Depth of field lives in its own volume: the grade below is faded out during the zoom,
            // and fading a bokeh DOF by weight makes it pop off at the very end.
            string dofPath = $"{MatDir}/IntroDofVolume.asset";
            AssetDatabase.DeleteAsset(dofPath);
            var dofProfile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(dofProfile, dofPath);
            var dof = dofProfile.Add<DepthOfField>(true);
            dof.mode.Override(DepthOfFieldMode.Bokeh);
            dof.focusDistance.Override(focus);
            dof.aperture.Override(4f);
            dof.focalLength.Override(35f);
            dof.bladeCount.Override(6);
            foreach (var c in dofProfile.components) AssetDatabase.AddObjectToAsset(c, dofProfile);
            EditorUtility.SetDirty(dofProfile);
            var dofGo = new GameObject("DOF Volume");
            dofVolume = dofGo.AddComponent<Volume>();
            dofVolume.isGlobal = true;
            dofVolume.sharedProfile = dofProfile;

            string path = $"{MatDir}/IntroVolume.asset";
            AssetDatabase.DeleteAsset(path);
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, path);

            var bloom = profile.Add<Bloom>(true);
            bloom.intensity.Override(0.25f);
            bloom.threshold.Override(1.2f);
            bloom.scatter.Override(0.6f);
            var tone = profile.Add<Tonemapping>(true);
            tone.mode.Override(TonemappingMode.Neutral);
            var color = profile.Add<ColorAdjustments>(true);
            color.postExposure.Override(1.25f);   // interior exposure: the baked room is lit only through the window
            color.contrast.Override(12f);
            color.saturation.Override(8f);
            color.colorFilter.Override(new Color(1f, 0.985f, 0.96f));
            var vignette = profile.Add<Vignette>(true);
            vignette.intensity.Override(0.18f);
            vignette.smoothness.Override(0.45f);
            var grain = profile.Add<FilmGrain>(true);
            grain.intensity.Override(0.08f);
            foreach (var c in profile.components) AssetDatabase.AddObjectToAsset(c, profile);
            EditorUtility.SetDirty(profile);

            var go = new GameObject("Post Volume");
            var volume = go.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.sharedProfile = profile;
            return volume;
        }

        // ------------------------------------------------------------------ UI + director

        static void BuildUiAndDirector(Camera cam, RectTransform screen, LoadingScreenView screenView, Volume volume, Volume dofVolume)
        {
            // Full-screen copy of the monitor screen, shown once the zoom fills the view.
            var overlay = new GameObject("Overlay Canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(CanvasGroup));
            var oc = overlay.GetComponent<Canvas>();
            oc.renderMode = RenderMode.ScreenSpaceOverlay;
            oc.sortingOrder = 10;
            var frame = UiRect("Screen Frame", overlay.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f));
            frame.sizeDelta = new Vector2(ScreenPxW, ScreenPxH);
            frame.gameObject.AddComponent<CoverFit>().overscan = 1f / FillFactor;
            var black = UiRect("Black", overlay.transform, Vector2.zero, Vector2.one);
            black.gameObject.AddComponent<Image>().color = Color.black;
            black.SetAsFirstSibling();
            var overlayView = BuildLoadingUi(frame);

            // Fade from black at the start.
            var fade = new GameObject("Fade Canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasGroup));
            var fc = fade.GetComponent<Canvas>();
            fc.renderMode = RenderMode.ScreenSpaceOverlay;
            fc.sortingOrder = 20;
            var fadeImg = UiRect("Black", fade.transform, Vector2.zero, Vector2.one);
            fadeImg.gameObject.AddComponent<Image>().color = Color.black;
            fade.GetComponent<CanvasGroup>().blocksRaycasts = false;

            var director = new GameObject("Intro Director").AddComponent<IntroDirector>();
            var so = new SerializedObject(director);
            so.FindProperty("cam").objectReferenceValue = cam;
            so.FindProperty("screen").objectReferenceValue = screen;
            so.FindProperty("screenView").objectReferenceValue = screenView;
            so.FindProperty("fillFactor").floatValue = FillFactor;
            so.FindProperty("overlayView").objectReferenceValue = overlayView;
            so.FindProperty("overlayGroup").objectReferenceValue = overlay.GetComponent<CanvasGroup>();
            so.FindProperty("fadeGroup").objectReferenceValue = fade.GetComponent<CanvasGroup>();
            so.FindProperty("postVolume").objectReferenceValue = volume;
            so.FindProperty("dofVolume").objectReferenceValue = dofVolume;
            so.FindProperty("game").objectReferenceValue = GameSceneBuilder.BuildGameRoot(false);
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>Renders the main camera from another viewpoint, without post-processing (for layout checks).</summary>
        public static void SnapshotFrom(string file, Vector3 pos, Vector3 lookAt)
        {
            var cam = Camera.main;
            var p0 = cam.transform.position;
            var r0 = cam.transform.rotation;
            float n0 = cam.nearClipPlane;
            cam.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(lookAt - pos));
            var volumes = Object.FindObjectsByType<Volume>();
            foreach (var v in volumes) v.enabled = false;
            Snapshot(file);
            foreach (var v in volumes) v.enabled = true;
            cam.transform.SetPositionAndRotation(p0, r0);
            cam.nearClipPlane = n0;
        }

        public static void Snapshot(string file, int width = 960, int height = 540)
        {
            var cam = Camera.main;
            var rt = new RenderTexture(width, height, 24);
            cam.targetTexture = rt;
            cam.Render();
            cam.Render();
            cam.targetTexture = null;
            RenderTexture.active = rt;
            var tex = new Texture2D(width, height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            tex.Apply();
            RenderTexture.active = null;
            File.WriteAllBytes(file, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            rt.Release();
        }

        static void AddToBuildSettings(string path)
        {
            var scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            scenes.RemoveAll(s => s.path == path);
            scenes.Insert(0, new EditorBuildSettingsScene(path, true));
            EditorBuildSettings.scenes = scenes.ToArray();
        }
    }
}
