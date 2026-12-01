using System.Collections.Generic;
using System.IO;
using Bhaptics.SDK2;
using Unity.XR.CoreUtils;
using UnityEditor;
using UnityEditor.Presets;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.Locomotion;
using UnityEngine.XR.Interaction.Toolkit.UI;

namespace ArtemisRover.Editor
{
    /// <summary>
    /// Автоматически создаёт все SO-конфиги, материалы, текстуры, лунный ландшафт,
    /// префабы (ровер с XR Origin и кокпитом, керны, гейзеры, модуль, валуны) и главную сцену,
    /// а также регистрирует её в Build Settings.
    /// </summary>
    public static class ArtemisSceneBuilder
    {
        private const string Root = "Assets/_Project";
        private const string SoDir = Root + "/ScriptableObjects";
        private const string MatDir = Root + "/Materials";
        private const string TexDir = Root + "/Textures";
        private const string PrefabDir = Root + "/Prefabs";
        private const string SceneDir = Root + "/Scenes";
        private const string ModelsDir = Root + "/Models";
        private const string ScenePath = SceneDir + "/ArtemisRover.unity";

        private static Font _font;
        private static Sprite _whiteSprite;

        [MenuItem("Artemis Rover/Build Complete Scene & Assets", priority = 1)]
        public static void BuildAll()
        {
            EnsureFolders();
            LoadSharedUiAssets();

            // 1. ScriptableObjects
            var motionProfile = CreateOrLoadSO<MotionProfileSO>(SoDir + "/MotionProfile_Default.asset");
            var missionConfig = CreateOrLoadSO<MissionConfigSO>(SoDir + "/MissionConfig_Default.asset");

            var coreData = CreateOrLoadSO<AnomalyDataSO>(SoDir + "/Anomaly_CoreSample.asset");
            coreData.type = AnomalyType.CoreSample;
            coreData.displayName = "Лунный керн";
            coreData.description = "Редкий образец реголита со льдом. Требует бурения.";
            coreData.radarColor = new Color(0.2f, 1f, 0.85f);
            coreData.blipSize = 13f;
            coreData.visibleOnRadarBeforeScan = true;
            coreData.drillSeconds = 4.2f;
            EditorUtility.SetDirty(coreData);

            var geyserData = CreateOrLoadSO<AnomalyDataSO>(SoDir + "/Anomaly_CryoGeyser.asset");
            geyserData.type = AnomalyType.CryoGeyser;
            geyserData.displayName = "Крио-гейзер";
            geyserData.description = "Периодический выброс переохлаждённого газа.";
            geyserData.radarColor = new Color(0.45f, 0.78f, 1f);
            geyserData.blipSize = 10f;
            geyserData.visibleOnRadarBeforeScan = true;
            geyserData.hazardRadius = 6.5f;
            geyserData.eruptionInterval = 10f;
            geyserData.warningTime = 2.2f;
            geyserData.eruptionDuration = 2.4f;
            geyserData.launchImpulse = 2600f;
            EditorUtility.SetDirty(geyserData);

            var meteorData = CreateOrLoadSO<AnomalyDataSO>(SoDir + "/Anomaly_MeteorZone.asset");
            meteorData.type = AnomalyType.MeteorZone;
            meteorData.displayName = "Метеоритная зона";
            meteorData.description = "Участок падения микрометеоритов.";
            meteorData.radarColor = new Color(1f, 0.45f, 0.15f);
            meteorData.blipSize = 14f;
            meteorData.visibleOnRadarBeforeScan = true;
            meteorData.zoneRadius = 52f;
            EditorUtility.SetDirty(meteorData);

            // 2. Текстуры и материалы
            var mats = CreateMaterials();

            // 3. Ландшафт
            TerrainData terrainData = CreateLunarTerrain(mats.regolithAlbedo, mats.regolithNormal);

            // 4. Префабы окружения
            GameObject corePrefab = BuildCoreSamplePrefab(coreData, mats);
            GameObject geyserPrefab = BuildCryoGeyserPrefab(geyserData, mats);
            GameObject landerPrefab = BuildLandingModulePrefab(missionConfig, mats);
            GameObject[] boulderPrefabs = BuildBoulderPrefabs(mats);

            // 5. Префаб ровера
            GameObject roverPrefab = BuildRoverPrefab(motionProfile, missionConfig, mats);

            AssetDatabase.SaveAssets();

            // 6. Главная сцена
            BuildMainScene(
                missionConfig,
                meteorData,
                terrainData,
                mats,
                roverPrefab,
                landerPrefab,
                corePrefab,
                geyserPrefab,
                boulderPrefabs);

            // 7. Build Settings
            SetBuildSettings();

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[ArtemisSceneBuilder] Сборка проекта, префабов и сцены ArtemisRover успешно завершена!");
        }

        private static void EnsureFolders()
        {
            string[] dirs = { SoDir, MatDir, TexDir, PrefabDir, SceneDir };
            foreach (string d in dirs)
            {
                if (!Directory.Exists(d)) Directory.CreateDirectory(d);
            }
        }

        private static void LoadSharedUiAssets()
        {
            _font = AssetDatabase.LoadAssetAtPath<Font>(Root + "/Fonts/Roboto-Regular.ttf");
            if (_font == null) _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            // Создаём простой белый спрайт 4x4 для UI Image (fillAmount работает только со спрайтом!)
            string spriteTexPath = TexDir + "/UI_White.png";
            if (!File.Exists(spriteTexPath))
            {
                Texture2D t = new Texture2D(4, 4, TextureFormat.RGBA32, false);
                Color32[] cols = new Color32[16];
                for (int i = 0; i < 16; i++) cols[i] = Color.white;
                t.SetPixels32(cols);
                t.Apply();
                File.WriteAllBytes(spriteTexPath, t.EncodeToPNG());
                Object.DestroyImmediate(t);
                AssetDatabase.ImportAsset(spriteTexPath, ImportAssetOptions.ForceUpdate);
            }
            var imp = AssetImporter.GetAtPath(spriteTexPath) as TextureImporter;
            if (imp != null && imp.textureType != TextureImporterType.Sprite)
            {
                imp.textureType = TextureImporterType.Sprite;
                imp.SaveAndReimport();
            }
            _whiteSprite = AssetDatabase.LoadAssetAtPath<Sprite>(spriteTexPath);
        }

        private static T CreateOrLoadSO<T>(string path) where T : ScriptableObject
        {
            T asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset == null)
            {
                asset = ScriptableObject.CreateInstance<T>();
                AssetDatabase.CreateAsset(asset, path);
            }
            return asset;
        }

        // ------------------------------------------------------------------ Материалы и текстуры

        private struct MatPack
        {
            public Texture2D regolithAlbedo;
            public Texture2D regolithNormal;
            public Material glass;
            public Material screen;
            public Material lightEmit;
            public Material coreEmit;
            public Material iceEmit;
            public Material drillBeam;
            public Material sonarWave;
            public Material extractionBeam;
            public Material particleDust;
            public Material particleIce;
            public Material particleSpark;
            public Material earthMat;
            public Material skybox;
            public Material handGlove;
        }

        private static MatPack CreateMaterials()
        {
            MatPack p = new MatPack();

            // Процедурный реголит (512x512)
            string albPath = TexDir + "/LunarRegolith_Albedo.png";
            string nrmPath = TexDir + "/LunarRegolith_Normal.png";
            GenerateRegolithTextures(albPath, nrmPath);
            p.regolithAlbedo = AssetDatabase.LoadAssetAtPath<Texture2D>(albPath);
            p.regolithNormal = AssetDatabase.LoadAssetAtPath<Texture2D>(nrmPath);

            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
            Shader urpUnlit = Shader.Find("Universal Render Pipeline/Unlit");
            Shader urpPart = Shader.Find("Universal Render Pipeline/Particles/Unlit");

            // Стекло (прозрачное)
            p.glass = CreateMat(MatDir + "/AR_Glass_Transparent.mat", urpLit);
            p.glass.SetFloat("_Surface", 1f); // Transparent
            p.glass.SetFloat("_Blend", 0f);
            p.glass.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            p.glass.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
            p.glass.SetInt("_ZWrite", 0);
            p.glass.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            p.glass.renderQueue = 3000;
            p.glass.SetColor("_BaseColor", new Color(0.55f, 0.80f, 1f, 0.14f));
            p.glass.SetFloat("_Smoothness", 0.92f);
            EditorUtility.SetDirty(p.glass);

            // Экран приборной панели
            p.screen = CreateMat(MatDir + "/AR_Screen.mat", urpLit);
            p.screen.SetColor("_BaseColor", new Color(0.02f, 0.05f, 0.08f, 1f));
            p.screen.EnableKeyword("_EMISSION");
            p.screen.SetColor("_EmissionColor", new Color(0.0f, 0.12f, 0.18f));
            EditorUtility.SetDirty(p.screen);

            // Фары / маяки
            p.lightEmit = CreateMat(MatDir + "/AR_LightEmit.mat", urpLit);
            p.lightEmit.SetColor("_BaseColor", new Color(1f, 0.96f, 0.8f));
            p.lightEmit.EnableKeyword("_EMISSION");
            p.lightEmit.SetColor("_EmissionColor", new Color(1f, 0.92f, 0.65f) * 2.5f);
            EditorUtility.SetDirty(p.lightEmit);

            // Кристалл лунного керна
            p.coreEmit = CreateMat(MatDir + "/AR_CoreEmit.mat", urpLit);
            p.coreEmit.SetColor("_BaseColor", new Color(0.15f, 1f, 0.7f));
            p.coreEmit.SetFloat("_Smoothness", 0.85f);
            p.coreEmit.EnableKeyword("_EMISSION");
            p.coreEmit.SetColor("_EmissionColor", new Color(0.1f, 1.0f, 0.65f) * 2.2f);
            EditorUtility.SetDirty(p.coreEmit);

            // Лёд крио-гейзера
            p.iceEmit = CreateMat(MatDir + "/AR_IceEmit.mat", urpLit);
            p.iceEmit.SetColor("_BaseColor", new Color(0.55f, 0.88f, 1f));
            p.iceEmit.SetFloat("_Smoothness", 0.9f);
            p.iceEmit.EnableKeyword("_EMISSION");
            p.iceEmit.SetColor("_EmissionColor", new Color(0.25f, 0.65f, 1f) * 1.4f);
            EditorUtility.SetDirty(p.iceEmit);

            // Луч бура
            p.drillBeam = CreateTransparentUnlit(MatDir + "/AR_DrillBeam.mat", urpUnlit, new Color(0.2f, 0.95f, 1f, 0.9f));
            // Волна сонара
            p.sonarWave = CreateTransparentUnlit(MatDir + "/AR_SonarWave.mat", urpUnlit, new Color(0.15f, 0.95f, 0.85f, 0.85f));
            // Луч эвакуации
            p.extractionBeam = CreateTransparentUnlit(MatDir + "/AR_ExtractionBeam.mat", urpUnlit, new Color(0.2f, 1f, 0.4f, 0.25f));

            // Частицы
            p.particleDust = CreateMat(MatDir + "/AR_PartDust.mat", urpPart);
            ConfigureParticleMat(p.particleDust, new Color(0.68f, 0.66f, 0.62f, 0.4f));
            p.particleIce = CreateMat(MatDir + "/AR_PartIce.mat", urpPart);
            ConfigureParticleMat(p.particleIce, new Color(0.65f, 0.9f, 1f, 0.65f));
            p.particleSpark = CreateMat(MatDir + "/AR_PartSpark.mat", urpPart);
            ConfigureParticleMat(p.particleSpark, new Color(0.35f, 1f, 0.95f, 0.9f));

            // Земля в небе
            p.earthMat = CreateMat(MatDir + "/AR_Earth.mat", urpLit);
            p.earthMat.SetColor("_BaseColor", new Color(0.2f, 0.5f, 0.95f));
            p.earthMat.EnableKeyword("_EMISSION");
            p.earthMat.SetColor("_EmissionColor", new Color(0.18f, 0.45f, 0.85f) * 1.1f);
            EditorUtility.SetDirty(p.earthMat);

            // Лунный скайбокс (чёрное звёздное небо)
            p.skybox = CreateLunarSkybox();

            // Космические перчатки скафандра для Oculus Hands (URP Lit)
            p.handGlove = CreateMat(MatDir + "/AR_SpaceGlove.mat", urpLit);
            p.handGlove.SetColor("_BaseColor", new Color(0.84f, 0.87f, 0.92f, 1f));
            p.handGlove.SetFloat("_Metallic", 0.08f);
            p.handGlove.SetFloat("_Smoothness", 0.42f);
            EditorUtility.SetDirty(p.handGlove);

            return p;
        }

        private static Material CreateMat(string path, Shader shader)
        {
            Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(shader);
                AssetDatabase.CreateAsset(m, path);
            }
            else if (m.shader != shader)
            {
                m.shader = shader;
            }
            return m;
        }

        private static Material CreateTransparentUnlit(string path, Shader unlit, Color col)
        {
            Material m = CreateMat(path, unlit);
            m.SetFloat("_Surface", 1f);
            m.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            m.SetInt("_DstBlend", (int)BlendMode.One);
            m.SetInt("_ZWrite", 0);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = 3000;
            m.SetColor("_BaseColor", col);
            EditorUtility.SetDirty(m);
            return m;
        }

        private static void ConfigureParticleMat(Material m, Color col)
        {
            m.SetFloat("_Surface", 1f);
            m.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            m.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
            m.SetInt("_ZWrite", 0);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = 3000;
            m.SetColor("_BaseColor", col);
            EditorUtility.SetDirty(m);
        }

        private static Material CreateLunarSkybox()
        {
            Shader sky6 = Shader.Find("Skybox/6 Sided");
            string starTexPath = TexDir + "/LunarStars.png";
            if (!File.Exists(starTexPath))
            {
                int sz = 512;
                Texture2D t = new Texture2D(sz, sz, TextureFormat.RGBA32, false);
                Color32[] px = new Color32[sz * sz];
                Color32 bg = new Color32(2, 3, 7, 255);
                for (int i = 0; i < px.Length; i++) px[i] = bg;
                var rng = new System.Random(1337);
                for (int s = 0; s < 320; s++)
                {
                    int x = rng.Next(1, sz - 1);
                    int y = rng.Next(1, sz - 1);
                    byte v = (byte)rng.Next(140, 255);
                    px[y * sz + x] = new Color32(v, v, (byte)Mathf.Min(255, v + 15), 255);
                }
                t.SetPixels32(px);
                t.Apply();
                File.WriteAllBytes(starTexPath, t.EncodeToPNG());
                Object.DestroyImmediate(t);
                AssetDatabase.ImportAsset(starTexPath, ImportAssetOptions.ForceUpdate);
            }
            Texture2D starTex = AssetDatabase.LoadAssetAtPath<Texture2D>(starTexPath);

            Material sky = CreateMat(MatDir + "/AR_LunarSkybox.mat", sky6);
            string[] faces = { "_FrontTex", "_BackTex", "_LeftTex", "_RightTex", "_UpTex", "_DownTex" };
            foreach (string f in faces) sky.SetTexture(f, starTex);
            sky.SetColor("_Tint", Color.white);
            sky.SetFloat("_Exposure", 1.15f);
            EditorUtility.SetDirty(sky);
            return sky;
        }

        private static void GenerateRegolithTextures(string albPath, string nrmPath)
        {
            int sz = 512;
            {
                Texture2D alb = new Texture2D(sz, sz, TextureFormat.RGBA32, false);
                float[,] h = new float[sz, sz];
                Color32[] cols = new Color32[sz * sz];
                for (int y = 0; y < sz; y++)
                {
                    float v = y / (float)sz;
                    for (int x = 0; x < sz; x++)
                    {
                        float u = x / (float)sz;
                        float n1 = TileableNoise(u, v, 7f, 10f);
                        float n2 = TileableNoise(u, v, 19f, 40f);
                        float n3 = TileableNoise(u, v, 47f, 90f);
                        float val = n1 * 0.5f + n2 * 0.32f + n3 * 0.18f;
                        h[x, y] = val;
                        byte g = (byte)Mathf.Clamp(Mathf.RoundToInt(Mathf.Lerp(82f, 148f, val)), 0, 255);
                        cols[y * sz + x] = new Color32(g, g, (byte)(g - 3), 255);
                    }
                }
                alb.SetPixels32(cols);
                alb.Apply();
                File.WriteAllBytes(albPath, alb.EncodeToPNG());
                Object.DestroyImmediate(alb);

                Texture2D nrm = new Texture2D(sz, sz, TextureFormat.RGBA32, false);
                Color32[] nCols = new Color32[sz * sz];
                for (int y = 0; y < sz; y++)
                {
                    for (int x = 0; x < sz; x++)
                    {
                        float hL = h[(x - 1 + sz) % sz, y];
                        float hR = h[(x + 1) % sz, y];
                        float hD = h[x, (y - 1 + sz) % sz];
                        float hU = h[x, (y + 1) % sz];
                        Vector3 n = new Vector3((hL - hR) * 3.0f, (hD - hU) * 3.0f, 1f).normalized;
                        nCols[y * sz + x] = new Color32(
                            (byte)((n.x * 0.5f + 0.5f) * 255f),
                            (byte)((n.y * 0.5f + 0.5f) * 255f),
                            (byte)((n.z * 0.5f + 0.5f) * 255f), 255);
                    }
                }
                nrm.SetPixels32(nCols);
                nrm.Apply();
                File.WriteAllBytes(nrmPath, nrm.EncodeToPNG());
                Object.DestroyImmediate(nrm);

                AssetDatabase.ImportAsset(albPath, ImportAssetOptions.ForceUpdate);
                AssetDatabase.ImportAsset(nrmPath, ImportAssetOptions.ForceUpdate);
            }

            var impN = AssetImporter.GetAtPath(nrmPath) as TextureImporter;
            if (impN != null && impN.textureType != TextureImporterType.NormalMap)
            {
                impN.textureType = TextureImporterType.NormalMap;
                impN.SaveAndReimport();
            }
        }

        private static float TileableNoise(float u, float v, float scale, float offset)
        {
            float x0 = u * scale + offset, y0 = v * scale + offset;
            float x1 = (u - 1f) * scale + offset, y1 = (v - 1f) * scale + offset;
            return Mathf.PerlinNoise(x0, y0) * (1f - u) * (1f - v)
                 + Mathf.PerlinNoise(x1, y0) * u * (1f - v)
                 + Mathf.PerlinNoise(x0, y1) * (1f - u) * v
                 + Mathf.PerlinNoise(x1, y1) * u * v;
        }

        private static void OverrideModelMaterials(GameObject root, MatPack mats)
        {
            foreach (Renderer r in root.GetComponentsInChildren<Renderer>(true))
            {
                Material[] arr = r.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < arr.Length; i++)
                {
                    if (arr[i] == null) continue;
                    string n = arr[i].name;
                    if (n.StartsWith("AR_Glass")) { arr[i] = mats.glass; changed = true; }
                    else if (n.StartsWith("AR_Screen")) { arr[i] = mats.screen; changed = true; }
                    else if (n.StartsWith("AR_Light")) { arr[i] = mats.lightEmit; changed = true; }
                    else if (n.StartsWith("AR_Core")) { arr[i] = mats.coreEmit; changed = true; }
                    else if (n.StartsWith("AR_Ice")) { arr[i] = mats.iceEmit; changed = true; }
                }
                if (changed) r.sharedMaterials = arr;
            }
        }

        // ------------------------------------------------------------------ Ландшафт

        private static TerrainData CreateLunarTerrain(Texture2D albedo, Texture2D normal)
        {
            string layerPath = SceneDir + "/LunarRegolithLayer.terrainlayer";
            TerrainLayer layer = AssetDatabase.LoadAssetAtPath<TerrainLayer>(layerPath);
            if (layer == null)
            {
                layer = new TerrainLayer();
                AssetDatabase.CreateAsset(layer, layerPath);
            }
            layer.diffuseTexture = albedo;
            layer.normalMapTexture = normal;
            layer.tileSize = new Vector2(18f, 18f);
            layer.metallic = 0f;
            layer.smoothness = 0.08f;
            EditorUtility.SetDirty(layer);

            string tdPath = SceneDir + "/LunarTerrainData.asset";
            TerrainData td = AssetDatabase.LoadAssetAtPath<TerrainData>(tdPath);
            if (td == null)
            {
                td = new TerrainData();
                AssetDatabase.CreateAsset(td, tdPath);
            }

            const int res = 257;
            const float worldSize = 500f;
            const float maxH = 60f;
            td.heightmapResolution = res;
            td.size = new Vector3(worldSize, maxH, worldSize);
            td.terrainLayers = new[] { layer };

            float[,] heights = new float[res, res];

            // Кратеры (x, z в мировых координатах относительно центра (-250..250 -> смещение на 250))
            // Центр сцены (250, 250) — ровная площадка старта и посадочного модуля
            (float cx, float cz, float rad, float depth, float rim)[] craters =
            {
                ( 95f,  110f, 44f, 11f, 3.2f), // глубокий кратер с тенью №1
                (-105f,  85f, 46f, 12f, 3.4f), // глубокий кратер с тенью №2
                (  65f, -110f, 32f, 5.5f, 2.2f),
                ( -80f, -100f, 30f, 5.0f, 2.0f)
            };

            // Трамплины (позиция, направление, длина, ширина, высота)
            (Vector2 pos, Vector2 dir, float len, float wid, float h)[] ramps =
            {
                (new Vector2( 22f,  42f), new Vector2(0.45f, 0.89f).normalized, 14f, 9f, 2.6f),
                (new Vector2(-28f, -40f), new Vector2(-0.55f, -0.83f).normalized, 14f, 9f, 2.6f)
            };

            for (int iz = 0; iz < res; iz++)
            {
                for (int ix = 0; ix < res; ix++)
                {
                    float wx = (ix / (float)(res - 1) - 0.5f) * worldSize;
                    float wz = (iz / (float)(res - 1) - 0.5f) * worldSize;

                    // Базовые лунные холмы + микронеровности
                    float n1 = Mathf.PerlinNoise((wx + 400f) * 0.008f, (wz + 400f) * 0.008f);
                    float n2 = Mathf.PerlinNoise((wx + 120f) * 0.032f, (wz + 120f) * 0.032f);
                    float hMeters = 14f + (n1 - 0.5f) * 8f + (n2 - 0.5f) * 1.4f;

                    // Плоская зона у старта (0, 0)
                    float dOrigin = Mathf.Sqrt(wx * wx + wz * wz);
                    float flatMask = Mathf.SmoothStep(24f, 52f, dOrigin);
                    hMeters = Mathf.Lerp(14f, hMeters, flatMask);

                    // Кратеры
                    for (int c = 0; c < craters.Length; c++)
                    {
                        var cr = craters[c];
                        float dist = Mathf.Sqrt((wx - cr.cx) * (wx - cr.cx) + (wz - cr.cz) * (wz - cr.cz));
                        float rNorm = dist / cr.rad;
                        if (rNorm < 1.35f)
                        {
                            if (rNorm < 0.85f)
                            {
                                float bowl = 1f - (rNorm / 0.85f) * (rNorm / 0.85f);
                                hMeters -= cr.depth * bowl;
                            }
                            float rimDist = Mathf.Abs(rNorm - 0.95f) / 0.35f;
                            if (rimDist < 1f)
                                hMeters += cr.rim * (0.5f + 0.5f * Mathf.Cos(rimDist * Mathf.PI));
                        }
                    }

                    // Трамплины
                    Vector2 p2 = new Vector2(wx, wz);
                    for (int r = 0; r < ramps.Length; r++)
                    {
                        var rm = ramps[r];
                        Vector2 d = p2 - rm.pos;
                        float along = Vector2.Dot(d, rm.dir);
                        float side = Mathf.Abs(d.x * (-rm.dir.y) + d.y * rm.dir.x);
                        if (along > -rm.len * 0.5f && along < rm.len * 0.5f && side < rm.wid * 0.5f)
                        {
                            float tAlong = (along + rm.len * 0.5f) / rm.len;
                            float tSide = 1f - Mathf.Pow(side / (rm.wid * 0.5f), 2f);
                            // Плавный подъём и резкий обрыв
                            float rampProf = tAlong < 0.85f
                                ? Mathf.Pow(tAlong / 0.85f, 1.4f)
                                : Mathf.Lerp(1f, 0f, (tAlong - 0.85f) / 0.15f);
                            hMeters += rm.h * rampProf * tSide;
                        }
                    }

                    // Бортик по краям карты (чтобы не выехать за границу 250 м)
                    float edge = Mathf.Max(Mathf.Abs(wx), Mathf.Abs(wz));
                    if (edge > 215f)
                    {
                        float t = Mathf.Clamp01((edge - 215f) / 30f);
                        hMeters += t * t * 18f;
                    }

                    heights[iz, ix] = Mathf.Clamp01(hMeters / maxH);
                }
            }

            td.SetHeights(0, 0, heights);
            EditorUtility.SetDirty(td);
            return td;
        }

        // ------------------------------------------------------------------ Префабы мира

        private static GameObject BuildCoreSamplePrefab(AnomalyDataSO data, MatPack mats)
        {
            GameObject root = new GameObject("CoreSample");
            GameObject model = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(ModelsDir + "/LunarCore.fbx"), root.transform);
            model.name = "Model";
            OverrideModelMaterials(model, mats);

            Transform crystal = model.transform.Find("CoreCrystal");

            var lightGo = new GameObject("BeaconLight");
            lightGo.transform.SetParent(root.transform, false);
            lightGo.transform.localPosition = new Vector3(0f, 1.4f, 0f);
            Light lt = lightGo.AddComponent<Light>();
            lt.type = LightType.Point;
            lt.range = 10f;
            lt.intensity = 2.0f;
            lt.color = new Color(0.2f, 0.9f, 0.6f);

            var psGo = new GameObject("CollectBurst");
            psGo.transform.SetParent(root.transform, false);
            psGo.transform.localPosition = new Vector3(0f, 0.9f, 0f);
            ParticleSystem ps = ConfigureBurstParticles(psGo, mats.particleSpark, new Color(0.2f, 1f, 0.8f));

            var comp = root.AddComponent<CoreSampleAnomaly>();
            comp.data = data;
            comp.crystalVisual = crystal;
            comp.beaconLight = lt;
            comp.collectBurst = ps;

            string path = PrefabDir + "/CoreSample.prefab";
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
            Object.DestroyImmediate(root);
            return prefab;
        }

        private static GameObject BuildCryoGeyserPrefab(AnomalyDataSO data, MatPack mats)
        {
            GameObject root = new GameObject("CryoGeyser");
            GameObject model = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(ModelsDir + "/CryoGeyser.fbx"), root.transform);
            model.name = "Model";
            OverrideModelMaterials(model, mats);

            var col = root.AddComponent<CapsuleCollider>();
            col.center = new Vector3(0f, 0.6f, 0f);
            col.radius = 2.2f;
            col.height = 1.6f;

            var warnGo = new GameObject("WarningSteam");
            warnGo.transform.SetParent(root.transform, false);
            warnGo.transform.localPosition = new Vector3(0f, 1.15f, 0f);
            ParticleSystem warnPs = ConfigurePlumeParticles(warnGo, mats.particleIce, 3.5f, 16f, 0.4f);

            var eruptGo = new GameObject("EruptionPlume");
            eruptGo.transform.SetParent(root.transform, false);
            eruptGo.transform.localPosition = new Vector3(0f, 1.15f, 0f);
            ParticleSystem eruptPs = ConfigurePlumeParticles(eruptGo, mats.particleIce, 13f, 80f, 0.95f);

            var lightGo = new GameObject("VentLight");
            lightGo.transform.SetParent(root.transform, false);
            lightGo.transform.localPosition = new Vector3(0f, 1.8f, 0f);
            Light lt = lightGo.AddComponent<Light>();
            lt.type = LightType.Point;
            lt.range = 14f;
            lt.enabled = false;

            var comp = root.AddComponent<CryoGeyser>();
            comp.data = data;
            comp.warningSteam = warnPs;
            comp.eruptionPlume = eruptPs;
            comp.ventLight = lt;

            string path = PrefabDir + "/CryoGeyser.prefab";
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
            Object.DestroyImmediate(root);
            return prefab;
        }

        private static GameObject BuildLandingModulePrefab(MissionConfigSO config, MatPack mats)
        {
            GameObject root = new GameObject("LandingModule");
            GameObject model = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(ModelsDir + "/LandingModule.fbx"), root.transform);
            model.name = "Model";
            OverrideModelMaterials(model, mats);

            var bodyCol = root.AddComponent<BoxCollider>();
            bodyCol.center = new Vector3(0f, 2.7f, 0f);
            bodyCol.size = new Vector3(4.2f, 4.5f, 4.2f);

            var padBox = root.AddComponent<BoxCollider>();
            padBox.center = new Vector3(0f, 0.05f, 0f);
            padBox.size = new Vector3(11f, 0.14f, 11f);

            var lightGo = new GameObject("BeaconLight");
            lightGo.transform.SetParent(root.transform, false);
            lightGo.transform.localPosition = new Vector3(0f, 6.8f, 0f);
            Light lt = lightGo.AddComponent<Light>();
            lt.type = LightType.Point;
            lt.range = 35f;
            lt.color = new Color(1f, 0.65f, 0.2f);
            lt.intensity = 2.5f;

            // Световой столб эвакуации
            GameObject beam = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            beam.name = "ExtractionBeam";
            beam.transform.SetParent(root.transform, false);
            beam.transform.localPosition = new Vector3(0f, 35f, 0f);
            beam.transform.localScale = new Vector3(2.2f, 35f, 2.2f);
            Object.DestroyImmediate(beam.GetComponent<Collider>());
            beam.GetComponent<MeshRenderer>().sharedMaterial = mats.extractionBeam;
            beam.SetActive(false);

            // Реактивный шлейф и свет для финальной катсцены старта
            var exhaustGo = new GameObject("LaunchExhaust");
            exhaustGo.transform.SetParent(model.transform, false);
            exhaustGo.transform.localPosition = new Vector3(0f, 0.35f, 0f);
            ParticleSystem exhaustPs = ConfigurePlumeParticles(exhaustGo, mats.particleSpark, 12f, 90f, 1.1f);
            exhaustGo.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            var exMain = exhaustPs.main;
            exMain.startColor = new Color(1f, 0.65f, 0.2f, 0.85f);

            var launchLtGo = new GameObject("LaunchLight");
            launchLtGo.transform.SetParent(model.transform, false);
            launchLtGo.transform.localPosition = new Vector3(0f, 0.8f, 0f);
            Light launchLt = launchLtGo.AddComponent<Light>();
            launchLt.type = LightType.Point;
            launchLt.range = 45f;
            launchLt.intensity = 12f;
            launchLt.color = new Color(1f, 0.72f, 0.3f);
            launchLt.enabled = false;

            var zone = root.AddComponent<LandingPadZone>();
            zone.config = config;
            zone.beaconLight = lt;
            zone.extractionBeam = beam;
            zone.launchRocketVisual = model.transform;
            zone.launchExhaust = exhaustPs;
            zone.launchLight = launchLt;

            string path = PrefabDir + "/LandingModule.prefab";
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
            Object.DestroyImmediate(root);
            return prefab;
        }

        private static GameObject[] BuildBoulderPrefabs(MatPack mats)
        {
            GameObject[] prefabs = new GameObject[3];
            for (int i = 0; i < 3; i++)
            {
                string name = $"Boulder_{i + 1}";
                GameObject root = new GameObject(name);
                GameObject model = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>($"{ModelsDir}/{name}.fbx"), root.transform);
                model.name = "Model";
                OverrideModelMaterials(model, mats);

                var col = root.AddComponent<SphereCollider>();
                col.center = new Vector3(0f, 0.45f, 0f);
                col.radius = 1.05f;

                prefabs[i] = PrefabUtility.SaveAsPrefabAsset(root, $"{PrefabDir}/{name}.prefab");
                Object.DestroyImmediate(root);
            }
            return prefabs;
        }

        // ------------------------------------------------------------------ Префаб ровера

        private static GameObject BuildRoverPrefab(MotionProfileSO motionProfile, MissionConfigSO missionConfig, MatPack mats)
        {
            GameObject root = new GameObject("ArtemisRover");
            root.layer = 2; // Ignore Raycast — колёсная подвеска и тень солнца игнорируют корпус

            var rb = root.AddComponent<Rigidbody>();
            rb.mass = 900f;

            // Коллайдеры корпуса на слое Ignore Raycast (сталкиваются с землёй и валунами, не мешают рейкастам)
            var hullCol = root.AddComponent<BoxCollider>();
            hullCol.center = new Vector3(0f, 0.9f, 0f);
            hullCol.size = new Vector3(2.15f, 0.7f, 3.6f);

            var cabinCol = root.AddComponent<BoxCollider>();
            cabinCol.center = new Vector3(0f, 2.0f, 0.1f);
            cabinCol.size = new Vector3(2.0f, 1.55f, 2.6f);

            var bumperCol = root.AddComponent<BoxCollider>();
            bumperCol.center = new Vector3(0f, 0.72f, 2.05f);
            bumperCol.size = new Vector3(1.75f, 0.45f, 0.8f);

            // Модели шасси и кокпита (развёрнуты на 180° вокруг Y, чтобы нос смотрел в +Z)
            GameObject chassis = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(ModelsDir + "/Rover_Chassis.fbx"), root.transform);
            chassis.name = "Chassis";
            chassis.transform.localPosition = Vector3.zero;
            chassis.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            SetLayerRecursive(chassis, 2);
            OverrideModelMaterials(chassis, mats);

            GameObject cockpit = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(ModelsDir + "/Rover_Cockpit.fbx"), root.transform);
            cockpit.name = "Cockpit";
            cockpit.transform.localPosition = new Vector3(0f, 0.92f, 0f);
            cockpit.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            SetLayerRecursive(cockpit, 2);
            OverrideModelMaterials(cockpit, mats);

            // Колёса (FL, FR, RL, RR)
            GameObject wheelAsset = AssetDatabase.LoadAssetAtPath<GameObject>(ModelsDir + "/Rover_Wheel.fbx");
            Vector3[] anchorOffsets =
            {
                new Vector3(-1.32f, 0.85f,  1.20f),
                new Vector3( 1.32f, 0.85f,  1.20f),
                new Vector3(-1.32f, 0.85f, -1.20f),
                new Vector3( 1.32f, 0.85f, -1.20f)
            };
            string[] wNames = { "FL", "FR", "RL", "RR" };
            Transform[] wheelAnchors = new Transform[4];
            Transform[] wheelVisuals = new Transform[4];

            for (int i = 0; i < 4; i++)
            {
                var anc = new GameObject("WheelAnchor_" + wNames[i]);
                anc.transform.SetParent(root.transform, false);
                anc.transform.localPosition = anchorOffsets[i];
                wheelAnchors[i] = anc.transform;

                var vis = Object.Instantiate(wheelAsset, root.transform);
                vis.name = "WheelVisual_" + wNames[i];
                vis.transform.localPosition = anchorOffsets[i] + Vector3.down * 0.35f;
                SetLayerRecursive(vis, 2);
                OverrideModelMaterials(vis, mats);
                wheelVisuals[i] = vis.transform;
            }

            // Бур
            GameObject drill = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(ModelsDir + "/Drill.fbx"), root.transform);
            drill.name = "PlasmaDrill";
            drill.transform.localPosition = new Vector3(0f, 0.95f, 1.95f);
            drill.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            SetLayerRecursive(drill, 2);
            OverrideModelMaterials(drill, mats);

            Transform drillBit = drill.transform.Find("DrillBit");
            var drillTip = new GameObject("DrillTip");
            drillTip.transform.SetParent(drill.transform, false);
            drillTip.transform.localPosition = new Vector3(0f, -0.78f, -1.10f);

            var beamGo = new GameObject("DrillBeam");
            beamGo.transform.SetParent(root.transform, false);
            LineRenderer drillBeam = beamGo.AddComponent<LineRenderer>();
            drillBeam.startWidth = 0.08f;
            drillBeam.endWidth = 0.03f;
            drillBeam.sharedMaterial = mats.drillBeam;
            drillBeam.enabled = false;

            var sparksGo = new GameObject("DrillSparks");
            sparksGo.transform.SetParent(drillTip.transform, false);
            ParticleSystem drillSparks = ConfigureBurstParticles(sparksGo, mats.particleSpark, new Color(0.25f, 1f, 0.95f), false);

            // Волна сонара
            var sonarGo = new GameObject("SonarRing");
            sonarGo.transform.SetParent(root.transform, false);
            LineRenderer sonarRing = sonarGo.AddComponent<LineRenderer>();
            sonarRing.startWidth = 0.38f;
            sonarRing.endWidth = 0.38f;
            sonarRing.sharedMaterial = mats.sonarWave;
            sonarRing.startColor = new Color(0.2f, 0.95f, 0.85f, 0.9f);
            sonarRing.endColor = new Color(0.2f, 0.95f, 0.85f, 0.9f);
            sonarRing.enabled = false;

            // Фары
            Light[] headlights = new Light[2];
            for (int i = 0; i < 2; i++)
            {
                var hlGo = new GameObject(i == 0 ? "Headlight_L" : "Headlight_R");
                hlGo.transform.SetParent(root.transform, false);
                hlGo.transform.localPosition = new Vector3(i == 0 ? -0.7f : 0.7f, 0.85f, 2.38f);
                hlGo.transform.localRotation = Quaternion.Euler(10f, 0f, 0f);
                Light hl = hlGo.AddComponent<Light>();
                hl.type = LightType.Spot;
                hl.range = 65f;
                hl.spotAngle = 58f;
                hl.intensity = 42f;
                hl.color = new Color(1f, 0.96f, 0.88f);
                hl.enabled = false;
                headlights[i] = hl;
            }

            // Точка посадки пилота и XR Origin внутри кокпита
            var seatAnchor = new GameObject("SeatAnchor");
            seatAnchor.transform.SetParent(root.transform, false);
            seatAnchor.transform.localPosition = new Vector3(0f, 1.32f, -0.32f);

            GameObject xrOriginAsset = AssetDatabase.LoadAssetAtPath<GameObject>(
                "Assets/Samples/XR Interaction Toolkit/3.6.1/Starter Assets/Prefabs/XR Origin (XR Rig).prefab");
            GameObject xrOriginObj = (GameObject)PrefabUtility.InstantiatePrefab(xrOriginAsset, seatAnchor.transform);
            xrOriginObj.name = "XR Origin (XR Rig)";
            xrOriginObj.transform.localPosition = Vector3.zero;
            xrOriginObj.transform.localRotation = Quaternion.identity;

            // Настройка XR Origin под сидячий кокпит
            var xrOriginComp = xrOriginObj.GetComponent<XROrigin>();
            if (xrOriginComp != null)
            {
                xrOriginComp.RequestedTrackingOriginMode = XROrigin.TrackingOriginMode.Device;
                xrOriginComp.CameraYOffset = 0.94f;
            }
            var charCtrl = xrOriginObj.GetComponent<CharacterController>();
            if (charCtrl != null) charCtrl.enabled = false;

            Transform camOffset = xrOriginObj.transform.Find("Camera Offset");
            Camera mainCam = null;
            if (camOffset != null)
            {
                camOffset.localPosition = new Vector3(0f, 0.94f, -0.02f); // уровень глаз в кресле пилота (~2.26м)
                camOffset.gameObject.AddComponent<DesktopCameraLook>();

                Transform camTr = camOffset.Find("Main Camera");
                if (camTr != null)
                {
                    mainCam = camTr.GetComponent<Camera>();
                    if (mainCam != null)
                    {
                        mainCam.nearClipPlane = 0.05f;
                        mainCam.farClipPlane = 1500f;
                        mainCam.clearFlags = CameraClearFlags.Skybox;
                    }
                }

                // Отключаем телепортационные лучи, чтобы левый стик не вызывал телепорт
                DisableChildRay(camOffset, "Left Controller/Teleport Interactor");
                DisableChildRay(camOffset, "Right Controller/Teleport Interactor");
            }

            // Отключаем Locomotion-провайдеры (движение только ровером!)
            Transform loco = xrOriginObj.transform.Find("Locomotion");
            if (loco != null) loco.gameObject.SetActive(false);

            // ---- Компоненты на корне ровера ----
            var input = root.AddComponent<RoverInput>();
            var status = root.AddComponent<RoverStatus>();
            var controller = root.AddComponent<RoverController>();
            var tools = root.AddComponent<RoverTools>();
            var motion = root.AddComponent<FuturiftMotionController>();
            var audio = root.AddComponent<AdaptiveRoverAudio>();

            controller.input = input;
            controller.status = status;
            controller.wheelAnchors = wheelAnchors;
            controller.wheelVisuals = wheelVisuals;
            controller.groundMask = ~((1 << 2) | (1 << 5));

            status.config = missionConfig;
            status.rover = controller;
            status.headlights = headlights;
            status.occlusionMask = ~((1 << 2) | (1 << 5));

            tools.config = missionConfig;
            tools.input = input;
            tools.rover = controller;
            tools.status = status;
            tools.drillTip = drillTip.transform;
            tools.drillBit = drillBit;
            tools.drillBeam = drillBeam;
            tools.drillSparks = drillSparks;
            tools.sonarRing = sonarRing;

            motion.telemetrySource = controller;
            motion.profile = motionProfile;

            audio.rover = controller;
            audio.status = status;
            audio.tools = tools;

            // ---- Подключение VR-рук Oculus Hands к контроллерам ----
            if (camOffset != null)
            {
                SetupControllerHand(camOffset, "Left Controller", "Left Controller Visual",
                    "Assets/Oculus Hands/Prefabs/Left Hand Model.prefab", false, input, mats.handGlove);
                SetupControllerHand(camOffset, "Right Controller", "Right Controller Visual",
                    "Assets/Oculus Hands/Prefabs/Right Hand Model.prefab", true, input, mats.handGlove);
            }

            // ---- Диегетический UI приборной панели (CockpitHUD) ----
            CockpitUIController cockpitUi = BuildCockpitHud(root.transform, mainCam, controller, status, tools, motion, mats);

            // ---- Интерактивный 3D-рычаг передач в кокпите ----
            BuildCockpitGearLever(root.transform, controller, mats);

            // ---- Пространственное меню (MenuCanvas) ----
            MenuUIController menuUi = BuildMenuCanvas(root.transform, mainCam, motion, status);

            // Перенесём ссылки для быстрого поиска из BuildMainScene через временный маркер-компонент? Нет,
            // они все находятся как прямые компоненты на префабе или GetComponentInChildren!
            string path = PrefabDir + "/ArtemisRover.prefab";
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
            Object.DestroyImmediate(root);
            return prefab;
        }

        private static void DisableChildRay(Transform parent, string relPath)
        {
            Transform t = parent.Find(relPath);
            if (t != null) t.gameObject.SetActive(false);
        }

        private static void SetupControllerHand(
            Transform camOffset,
            string controllerName,
            string oldVisualName,
            string handPrefabPath,
            bool isRightHand,
            RoverInput roverInput,
            Material gloveMat)
        {
            Transform ctrl = camOffset.Find(controllerName);
            if (ctrl == null) return;

            Transform oldVis = ctrl.Find(oldVisualName);
            if (oldVis != null) oldVis.gameObject.SetActive(false);

            GameObject handPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(handPrefabPath);
            if (handPrefab == null)
            {
                Debug.LogWarning("[ArtemisSceneBuilder] Не найден префаб руки: " + handPrefabPath);
                return;
            }

            GameObject handInst = (GameObject)PrefabUtility.InstantiatePrefab(handPrefab, ctrl);
            SetLayerRecursive(handInst, 2); // Ignore Raycast

            foreach (SkinnedMeshRenderer smr in handInst.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                smr.updateWhenOffscreen = true;
                if (gloveMat != null) smr.sharedMaterial = gloveMat;
            }

            var handAnim = handInst.AddComponent<VRHandAnimator>();
            handAnim.animator = handInst.GetComponent<Animator>();
            handAnim.controllerTransform = ctrl;
            handAnim.roverInput = roverInput;
            handAnim.isRightHand = isRightHand;
        }

        private static void SetLayerRecursive(GameObject go, int layer)
        {
            go.layer = layer;
            foreach (Transform c in go.transform) SetLayerRecursive(c.gameObject, layer);
        }

        // ------------------------------------------------------------------ Построение UI кокпита

        private static CockpitUIController BuildCockpitHud(
            Transform roverRoot, Camera cam, RoverController rover, RoverStatus status, RoverTools tools, FuturiftMotionController motion, MatPack mats)
        {
            // Физический корпус монитора и опора на торпедо кокпита (чтобы HUD не «висел в воздухе»)
            GameObject hudBacking = GameObject.CreatePrimitive(PrimitiveType.Cube);
            hudBacking.name = "HudBacking";
            hudBacking.transform.SetParent(roverRoot, false);
            hudBacking.transform.localPosition = new Vector3(0f, 2.013f, 0.794f);
            hudBacking.transform.localRotation = Quaternion.Euler(26f, 0f, 0f);
            hudBacking.transform.localScale = new Vector3(0.87f, 0.34f, 0.022f);
            Object.DestroyImmediate(hudBacking.GetComponent<Collider>());
            hudBacking.layer = 2;
            hudBacking.GetComponent<MeshRenderer>().sharedMaterial = mats.screen;

            GameObject hudStand = GameObject.CreatePrimitive(PrimitiveType.Cube);
            hudStand.name = "HudStand";
            hudStand.transform.SetParent(roverRoot, false);
            hudStand.transform.localPosition = new Vector3(0f, 1.92f, 0.80f);
            hudStand.transform.localRotation = Quaternion.Euler(10f, 0f, 0f);
            hudStand.transform.localScale = new Vector3(0.34f, 0.12f, 0.08f);
            Object.DestroyImmediate(hudStand.GetComponent<Collider>());
            hudStand.layer = 2;
            hudStand.GetComponent<MeshRenderer>().sharedMaterial = mats.screen;

            GameObject canvasGo = new GameObject("CockpitHUD");
            canvasGo.transform.SetParent(roverRoot, false);
            // Жёстко закреплён на торпедо перед пилотом
            canvasGo.transform.localPosition = new Vector3(0f, 2.02f, 0.78f);
            canvasGo.transform.localRotation = Quaternion.Euler(26f, 0f, 0f);
            canvasGo.transform.localScale = Vector3.one * 0.00072f;

            Canvas c = canvasGo.AddComponent<Canvas>();
            c.renderMode = RenderMode.WorldSpace;
            c.worldCamera = cam;
            c.sortingOrder = 5;
            var rt = canvasGo.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(1180f, 450f);

            canvasGo.AddComponent<CanvasScaler>();
            canvasGo.AddComponent<TrackedDeviceGraphicRaycaster>(); // кнопки кликабельны VR-лучом и мышью
            canvasGo.AddComponent<DesktopGraphicRaycaster>();

            // Фон панели
            Image bg = canvasGo.AddComponent<Image>();
            bg.sprite = _whiteSprite;
            bg.color = new Color(0.02f, 0.06f, 0.10f, 0.90f);

            var ui = canvasGo.AddComponent<CockpitUIController>();
            ui.rover = rover;
            ui.status = status;
            ui.tools = tools;
            ui.motion = motion;

            // --- Левый блок: РАДАР ---
            RectTransform radarBox = MakePanel(rt, "RadarPanel", new Vector2(-420f, 26f), new Vector2(260f, 340f), new Color(0.04f, 0.11f, 0.17f, 0.95f));
            MakeLabel(radarBox, "RadarTitle", "СЕЙСМО-РАДАР", new Vector2(0f, 145f), new Vector2(240f, 34f), 20, TextAnchor.MiddleCenter, new Color(0.35f, 0.9f, 1f));

            RectTransform radarDisk = MakePanel(radarBox, "RadarDisk", new Vector2(0f, -10f), new Vector2(200f, 200f), new Color(0.01f, 0.16f, 0.2f, 1f));
            RectTransform ringInner = MakePanel(radarDisk, "RingInner", Vector2.zero, new Vector2(110f, 110f), new Color(0.15f, 0.7f, 0.8f, 0.16f));
            ringInner.GetComponent<Image>().raycastTarget = false;

            // Своя метка в центре
            MakePanel(radarDisk, "SelfDot", Vector2.zero, new Vector2(10f, 10f), Color.white);

            // Волна сонара
            RectTransform sweep = MakePanel(radarDisk, "SonarSweep", Vector2.zero, new Vector2(30f, 30f), new Color(0.2f, 1f, 0.9f, 0.25f));
            sweep.gameObject.SetActive(false);

            // Метка посадочного модуля
            RectTransform landerBlip = MakePanel(radarDisk, "LanderBlip", Vector2.zero, new Vector2(16f, 16f), new Color(1f, 0.78f, 0.2f));

            // Шаблон отметки аномалии
            RectTransform blipTpl = MakePanel(radarDisk, "BlipTemplate", Vector2.zero, new Vector2(12f, 12f), Color.cyan);
            Image blipImg = blipTpl.GetComponent<Image>();

            ui.radarContainer = radarDisk;
            ui.radarRadiusPixels = 90f;
            ui.sonarSweepCircle = sweep;
            ui.landerBlip = landerBlip;
            ui.blipPrefab = blipImg;

            // --- Центральный блок: Авиагоризонт, скорость, миссия, бур ---
            RectTransform center = MakePanel(rt, "CenterPanel", new Vector2(0f, 26f), new Vector2(540f, 340f), new Color(0.03f, 0.09f, 0.14f, 0.95f));
            ui.samplesText = MakeLabel(center, "Samples", "ОБРАЗЦЫ: 0 / 4", new Vector2(-135f, 140f), new Vector2(240f, 36f), 22, TextAnchor.MiddleLeft, Color.white);
            ui.timerText = MakeLabel(center, "Timer", "МИССИЯ: 10:00", new Vector2(135f, 140f), new Vector2(240f, 36f), 22, TextAnchor.MiddleRight, new Color(0.95f, 0.9f, 0.4f));

            // Авиагоризонт (без RectMask2D — стабильно рисуется в обоих глазах OpenXR!)
            RectTransform horizonBox = MakePanel(center, "HorizonMask", new Vector2(-135f, 35f), new Vector2(210f, 130f), new Color(0.01f, 0.04f, 0.08f, 1f));
            RectTransform horizonLine = MakePanel(horizonBox, "HorizonLine", Vector2.zero, new Vector2(165f, 4f), new Color(0.25f, 0.95f, 0.55f, 1f));
            MakePanel(horizonBox, "CenterCross", Vector2.zero, new Vector2(26f, 4f), new Color(1f, 0.65f, 0.1f, 1f));
            ui.horizonLine = horizonLine;

            // Спидометр, Буст и Переключатель передач (R / N / D1 / D2)
            ui.speedText = MakeLabel(center, "Speed", "0 км/ч", new Vector2(125f, 84f), new Vector2(240f, 52f), 38, TextAnchor.MiddleCenter, Color.white);
            RectTransform boostBadge = MakePanel(center, "BoostBadge", new Vector2(125f, 44f), new Vector2(170f, 26f), new Color(1f, 0.42f, 0.05f, 1f));
            MakeLabel(boostBadge, "BoostLbl", "BOOST АКТИВЕН", Vector2.zero, new Vector2(170f, 26f), 15, TextAnchor.MiddleCenter, Color.white);
            boostBadge.gameObject.SetActive(false);
            ui.boostBadge = boostBadge.gameObject;

            ui.gearStatusText = MakeLabel(center, "GearStatus", "ПРИВОД: D2 (ВПЕРЁД)", new Vector2(125f, 14f), new Vector2(240f, 24f), 16, TextAnchor.MiddleCenter, new Color(0.35f, 0.92f, 1f));
            Button bGearR = MakeButton(center, "BtnGearR", "R", new Vector2(41f, -18f), new Vector2(52f, 34f), new Color(0.10f, 0.16f, 0.22f));
            Button bGearN = MakeButton(center, "BtnGearN", "N", new Vector2(97f, -18f), new Vector2(52f, 34f), new Color(0.10f, 0.16f, 0.22f));
            Button bGearD1 = MakeButton(center, "BtnGearD1", "D1", new Vector2(153f, -18f), new Vector2(52f, 34f), new Color(0.10f, 0.16f, 0.22f));
            Button bGearD2 = MakeButton(center, "BtnGearD2", "D2", new Vector2(209f, -18f), new Vector2(52f, 34f), new Color(0.14f, 0.72f, 0.92f));
            ui.gearBtnR = bGearR.GetComponent<Image>();
            ui.gearBtnN = bGearN.GetComponent<Image>();
            ui.gearBtnD1 = bGearD1.GetComponent<Image>();
            ui.gearBtnD2 = bGearD2.GetComponent<Image>();
            UnityEditor.Events.UnityEventTools.AddPersistentListener(bGearR.onClick, ui.OnClickGearR);
            UnityEditor.Events.UnityEventTools.AddPersistentListener(bGearN.onClick, ui.OnClickGearN);
            UnityEditor.Events.UnityEventTools.AddPersistentListener(bGearD1.onClick, ui.OnClickGearD1);
            UnityEditor.Events.UnityEventTools.AddPersistentListener(bGearD2.onClick, ui.OnClickGearD2);

            // Баннер предупреждений
            ui.alertBannerText = MakeLabel(center, "AlertBanner", "", new Vector2(0f, -60f), new Vector2(510f, 32f), 19, TextAnchor.MiddleCenter, Color.yellow);

            // Прогресс бурения
            ui.drillHintText = MakeLabel(center, "DrillHint", "СОНАР: [X / E] • БУСТ: [A / SHIFT] • ПРИВОД: [F]", new Vector2(0f, -96f), new Vector2(520f, 30f), 18, TextAnchor.MiddleCenter, new Color(0.75f, 0.9f, 1f));
            ui.drillFill = MakeBar(center, "DrillBar", new Vector2(0f, -132f), new Vector2(460f, 22f), new Color(0.15f, 0.95f, 0.85f));

            // --- Правый блок: Энергия, перегрев, телеметрия Futurift и bHaptics ---
            RectTransform right = MakePanel(rt, "RightPanel", new Vector2(420f, 26f), new Vector2(260f, 340f), new Color(0.04f, 0.11f, 0.17f, 0.95f));
            ui.batteryText = MakeLabel(right, "BatteryTxt", "ЗАРЯД: 100%", new Vector2(0f, 142f), new Vector2(230f, 30f), 19, TextAnchor.MiddleLeft, Color.white);
            ui.batteryFill = MakeBar(right, "BatteryBar", new Vector2(0f, 114f), new Vector2(230f, 20f), new Color(0.2f, 0.95f, 0.45f));
            ui.solarStateText = MakeLabel(right, "SolarTxt", "СОЛНЕЧНАЯ ЗАРЯДКА", new Vector2(0f, 84f), new Vector2(230f, 26f), 15, TextAnchor.MiddleLeft, new Color(1f, 0.85f, 0.35f));

            MakeLabel(right, "HeatLbl", "ТЕМПЕРАТУРА", new Vector2(0f, 50f), new Vector2(230f, 26f), 16, TextAnchor.MiddleLeft, new Color(0.85f, 0.85f, 0.9f));
            ui.heatFill = MakeBar(right, "HeatBar", new Vector2(0f, 26f), new Vector2(230f, 16f), new Color(0.25f, 0.8f, 1f));

            // Компактный отладочный виджет
            RectTransform dbg = MakePanel(right, "DebugBox", new Vector2(0f, -72f), new Vector2(236f, 146f), new Color(0.01f, 0.04f, 0.07f, 0.95f));
            ui.debugTelemetryText = MakeLabel(dbg, "DebugFuturift", "FUTURIFT: ...", new Vector2(0f, 22f), new Vector2(220f, 82f), 16, TextAnchor.UpperLeft, new Color(0.6f, 0.95f, 0.7f));
            ui.debugHapticText = MakeLabel(dbg, "DebugHaptic", "bHaptics: ...", new Vector2(0f, -42f), new Vector2(220f, 40f), 16, TextAnchor.MiddleLeft, new Color(0.75f, 0.85f, 0.95f));

            // --- Нижняя строка быстрых действий в кокпите (Пауза / На колёса / Начать заново) ---
            Button btnCockpitPause = MakeButton(rt, "BtnCockpitPause", "ПАУЗА / МЕНЮ", new Vector2(-340f, -182f), new Vector2(280f, 44f), new Color(0.16f, 0.24f, 0.34f));
            Button btnCockpitRecover = MakeButton(rt, "BtnCockpitRecover", "НА КОЛЁСА [U]", new Vector2(0f, -182f), new Vector2(280f, 44f), new Color(0.55f, 0.36f, 0.12f));
            Button btnCockpitRestart = MakeButton(rt, "BtnCockpitRestart", "НАЧАТЬ ЗАНОВО", new Vector2(340f, -182f), new Vector2(280f, 44f), new Color(0.14f, 0.45f, 0.32f));
            UnityEditor.Events.UnityEventTools.AddPersistentListener(btnCockpitPause.onClick, ui.OnClickPause);
            UnityEditor.Events.UnityEventTools.AddPersistentListener(btnCockpitRecover.onClick, ui.OnClickRecover);
            UnityEditor.Events.UnityEventTools.AddPersistentListener(btnCockpitRestart.onClick, ui.OnClickRestart);

            return ui;
        }

        private static void BuildCockpitGearLever(Transform roverRoot, RoverController rover, MatPack mats)
        {
            GameObject leverRoot = new GameObject("GearLever");
            leverRoot.layer = 5; // UI layer: видима для VR-луча/мыши, игнорируется подвеской и тенью солнца
            leverRoot.transform.SetParent(roverRoot, false);
            // Справа от панели приборов — в прямой видимости и досягаемости
            leverRoot.transform.localPosition = new Vector3(0.49f, 1.90f, 0.42f);
            leverRoot.transform.localRotation = Quaternion.Euler(0f, -14f, 0f);

            // Основание (слот кулисы) + воротник-подставка
            GameObject baseBox = GameObject.CreatePrimitive(PrimitiveType.Cube);
            baseBox.name = "LeverBase";
            baseBox.transform.SetParent(leverRoot.transform, false);
            baseBox.transform.localScale = new Vector3(0.14f, 0.04f, 0.22f);
            Object.DestroyImmediate(baseBox.GetComponent<Collider>());
            baseBox.GetComponent<MeshRenderer>().sharedMaterial = mats.screen;

            GameObject collar = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            collar.name = "LeverCollar";
            collar.transform.SetParent(leverRoot.transform, false);
            collar.transform.localPosition = new Vector3(0f, 0.025f, 0f);
            collar.transform.localScale = new Vector3(0.08f, 0.02f, 0.08f);
            Object.DestroyImmediate(collar.GetComponent<Collider>());
            collar.GetComponent<MeshRenderer>().sharedMaterial = mats.screen;

            // Поворотный узел
            GameObject pivot = new GameObject("LeverPivot");
            pivot.transform.SetParent(leverRoot.transform, false);
            pivot.transform.localPosition = new Vector3(0f, 0.02f, 0f);

            GameObject shaft = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            shaft.name = "LeverShaft";
            shaft.transform.SetParent(pivot.transform, false);
            shaft.transform.localPosition = new Vector3(0f, 0.10f, 0f);
            shaft.transform.localScale = new Vector3(0.022f, 0.10f, 0.022f);
            Object.DestroyImmediate(shaft.GetComponent<Collider>());

            GameObject knob = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            knob.name = "LeverKnob";
            knob.transform.SetParent(pivot.transform, false);
            knob.transform.localPosition = new Vector3(0f, 0.21f, 0f);
            knob.transform.localScale = new Vector3(0.075f, 0.075f, 0.075f);
            Object.DestroyImmediate(knob.GetComponent<Collider>());
            Renderer knobRend = knob.GetComponent<MeshRenderer>();
            knobRend.sharedMaterial = mats.coreEmit;

            BoxCollider hit = leverRoot.AddComponent<BoxCollider>();
            hit.center = new Vector3(0f, 0.13f, 0f);
            hit.size = new Vector3(0.20f, 0.28f, 0.28f);

            var xrSimple = leverRoot.AddComponent<XRSimpleInteractable>();
            var comp = leverRoot.AddComponent<GearLeverInteractable>();
            comp.rover = rover;
            comp.pivotTransform = pivot.transform;
            comp.knobRenderer = knobRend;
            comp.hitCollider = hit;
        }

        // ------------------------------------------------------------------ Построение World Space Меню

        private static MenuUIController BuildMenuCanvas(Transform roverRoot, Camera cam, FuturiftMotionController motion, RoverStatus status)
        {
            GameObject canvasGo = new GameObject("MenuCanvas");
            canvasGo.transform.SetParent(roverRoot, false);
            // Внутри кокпита перед CockpitHUD (чётко виден в обоих глазах VR без перекрытия HUD)
            canvasGo.transform.localPosition = new Vector3(0f, 2.26f, 0.62f);
            canvasGo.transform.localRotation = Quaternion.Euler(4f, 0f, 0f);
            canvasGo.transform.localScale = Vector3.one * 0.00056f;

            Canvas c = canvasGo.AddComponent<Canvas>();
            c.renderMode = RenderMode.WorldSpace;
            c.worldCamera = cam;
            c.sortingOrder = 20;
            RectTransform rootRt = canvasGo.GetComponent<RectTransform>();
            rootRt.sizeDelta = new Vector2(1280f, 820f);

            canvasGo.AddComponent<CanvasScaler>();
            canvasGo.AddComponent<TrackedDeviceGraphicRaycaster>(); // клики VR-лучом и мышью
            canvasGo.AddComponent<DesktopGraphicRaycaster>();

            // Отдельный дочерний корень содержимого — сам MenuCanvas всегда активен, чтобы MenuUIController получал события!
            GameObject contentGo = new GameObject("MenuContentRoot", typeof(RectTransform), typeof(Image));
            contentGo.transform.SetParent(rootRt, false);
            RectTransform contentRt = contentGo.GetComponent<RectTransform>();
            contentRt.anchorMin = Vector2.zero;
            contentRt.anchorMax = Vector2.one;
            contentRt.offsetMin = Vector2.zero;
            contentRt.offsetMax = Vector2.zero;

            Image bg = contentGo.GetComponent<Image>();
            bg.sprite = _whiteSprite;
            bg.color = new Color(0.03f, 0.07f, 0.12f, 0.94f);

            var menu = canvasGo.AddComponent<MenuUIController>();
            menu.motion = motion;
            menu.status = status;
            menu.canvasRoot = contentGo;
            menu.backdropImage = bg;

            // Заголовок
            Text headerLbl = MakeLabel(contentRt, "Header", "ARTEMIS ROVER  •  ЛУННАЯ ЭКСПЕДИЦИЯ VR", new Vector2(0f, 362f), new Vector2(1180f, 56f), 32, TextAnchor.MiddleCenter, new Color(0.35f, 0.92f, 1f));
            menu.headerObject = headerLbl.gameObject;

            // ---- Левая часть: Панели состояний (MainMenu / Pause / Cutscene / Finished) ----
            RectTransform mainP = MakePanel(contentRt, "MainMenuPanel", new Vector2(-280f, -20f), new Vector2(560f, 620f), new Color(0.05f, 0.11f, 0.18f, 0.92f));
            MakeLabel(mainP, "Title", "ГЛАВНОЕ МЕНЮ", new Vector2(0f, 250f), new Vector2(500f, 50f), 30, TextAnchor.MiddleCenter, Color.white);
            MakeLabel(mainP, "Briefing",
                "Соберите 4 лунных керна по радару и вернитесь\nк посадочному модулю до закрытия окна старта.\n\n" +
                "• Правый / Левый триггер (W/S) — газ / тормоз\n" +
                "• Левый стик (A/D) — поворот   • A (Shift) — буст\n" +
                "• Рычаг / Панель / F / 1-4 — скорость R/N/D1/D2\n" +
                "• X (E) — сонар   • B (Space) — бур   • Esc — пауза\n" +
                "• Backspace — рестарт   • U — поставить на колёса",
                new Vector2(0f, 110f), new Vector2(510f, 220f), 18, TextAnchor.MiddleLeft, new Color(0.82f, 0.9f, 0.98f));

            Button btnStart = MakeButton(mainP, "BtnStart", "НАЧАТЬ ЭКСПЕДИЦИЮ", new Vector2(0f, -90f), new Vector2(440f, 76f), new Color(0.12f, 0.58f, 0.35f));
            Button btnQuitMain = MakeButton(mainP, "BtnQuit", "ВЫХОД", new Vector2(0f, -200f), new Vector2(440f, 64f), new Color(0.55f, 0.18f, 0.18f));
            menu.mainMenuPanel = mainP.gameObject;

            // Pause Panel
            RectTransform pauseP = MakePanel(contentRt, "PauseMenuPanel", new Vector2(-280f, -20f), new Vector2(560f, 620f), new Color(0.05f, 0.11f, 0.18f, 0.92f));
            MakeLabel(pauseP, "Title", "ПАУЗА (КАПСУЛА ПРИПАРКОВАНА)", new Vector2(0f, 230f), new Vector2(520f, 50f), 26, TextAnchor.MiddleCenter, new Color(1f, 0.85f, 0.35f));
            Button btnResume = MakeButton(pauseP, "BtnResume", "ПРОДОЛЖИТЬ", new Vector2(0f, 95f), new Vector2(440f, 72f), new Color(0.14f, 0.55f, 0.35f));
            Button btnRestartP = MakeButton(pauseP, "BtnRestart", "НАЧАТЬ ЗАНОВО", new Vector2(0f, -5f), new Vector2(440f, 68f), new Color(0.2f, 0.45f, 0.72f));
            Button btnMenuP = MakeButton(pauseP, "BtnMainMenu", "В ГЛАВНОЕ МЕНЮ", new Vector2(0f, -105f), new Vector2(440f, 68f), new Color(0.35f, 0.38f, 0.45f));
            Button btnQuitP = MakeButton(pauseP, "BtnQuit", "ВЫХОД", new Vector2(0f, -205f), new Vector2(440f, 62f), new Color(0.55f, 0.18f, 0.18f));
            pauseP.gameObject.SetActive(false);
            menu.pauseMenuPanel = pauseP.gameObject;

            // Cutscene Panel (прозрачная нижняя панель — лобовое стекло открыто, виден старт ракеты!)
            RectTransform cutP = MakePanel(contentRt, "CutscenePanel", new Vector2(0f, -230f), new Vector2(1020f, 220f), new Color(0.02f, 0.06f, 0.12f, 0.92f));
            RectTransform cutAccent = MakePanel(cutP, "CutsceneAccent", new Vector2(0f, 106f), new Vector2(1020f, 8f), new Color(0.2f, 0.95f, 0.72f, 1f));
            menu.cutsceneAccentBar = cutAccent.GetComponent<Image>();
            menu.cutsceneHeaderText = MakeLabel(cutP, "CutsceneHeader", "ЭВАКУАЦИЯ...", new Vector2(0f, 68f), new Vector2(960f, 42f), 28, TextAnchor.MiddleCenter, new Color(0.35f, 0.95f, 1f));
            menu.cutsceneSubtitleText = MakeLabel(cutP, "CutsceneSubtitle", "Подготовка...", new Vector2(0f, -4f), new Vector2(960f, 92f), 22, TextAnchor.MiddleCenter, Color.white);
            Button btnSkipCut = MakeButton(cutP, "BtnSkipCutscene", "ПРОПУСТИТЬ >>", new Vector2(390f, -76f), new Vector2(200f, 40f), new Color(0.18f, 0.28f, 0.40f));
            cutP.gameObject.SetActive(false);
            menu.cutscenePanel = cutP.gameObject;

            // Finished Panel
            RectTransform finP = MakePanel(contentRt, "FinishedPanel", new Vector2(0f, -20f), new Vector2(840f, 640f), new Color(0.05f, 0.11f, 0.18f, 0.96f));
            menu.finishedTitleText = MakeLabel(finP, "FinTitle", "МИССИЯ ВЫПОЛНЕНА", new Vector2(0f, 245f), new Vector2(760f, 60f), 38, TextAnchor.MiddleCenter, Color.green);
            menu.finishedDetailsText = MakeLabel(finP, "FinDetails", "Детали...", new Vector2(0f, 105f), new Vector2(760f, 175f), 23, TextAnchor.MiddleCenter, Color.white);
            menu.autoReturnText = MakeLabel(finP, "AutoReturn", "Автовозврат...", new Vector2(0f, -10f), new Vector2(740f, 40f), 20, TextAnchor.MiddleCenter, new Color(0.8f, 0.9f, 1f));
            Button btnRetryF = MakeButton(finP, "BtnRetry", "НАЧАТЬ ЗАНОВО", new Vector2(0f, -85f), new Vector2(480f, 68f), new Color(0.14f, 0.55f, 0.35f));
            Button btnMenuF = MakeButton(finP, "BtnMenu", "В ГЛАВНОЕ МЕНЮ", new Vector2(0f, -170f), new Vector2(480f, 62f), new Color(0.22f, 0.44f, 0.7f));
            Button btnQuitF = MakeButton(finP, "BtnQuitFin", "ВЫХОД", new Vector2(0f, -250f), new Vector2(480f, 58f), new Color(0.55f, 0.18f, 0.18f));
            finP.gameObject.SetActive(false);
            menu.finishedPanel = finP.gameObject;

            // ---- Правая часть: Настройки Futurift V2 + Слайдеры ----
            RectTransform setP = MakePanel(contentRt, "SettingsPanel", new Vector2(300f, -20f), new Vector2(560f, 620f), new Color(0.05f, 0.11f, 0.18f, 0.92f));
            menu.settingsGroup = setP.gameObject;
            MakeLabel(setP, "SetTitle", "НАСТРОЙКИ FUTURIFT V2 И ОБОРУДОВАНИЯ", new Vector2(0f, 256f), new Vector2(520f, 44f), 22, TextAnchor.MiddleCenter, new Color(0.45f, 0.92f, 1f));

            MakeLabel(setP, "IpLbl", "IP-адрес Futurift:", new Vector2(-135f, 195f), new Vector2(230f, 34f), 20, TextAnchor.MiddleLeft, Color.white);
            menu.ipInput = MakeInputField(setP, "IpInput", "127.0.0.1", new Vector2(105f, 195f), new Vector2(260f, 48f));

            MakeLabel(setP, "PortLbl", "UDP-порт:", new Vector2(-135f, 130f), new Vector2(230f, 34f), 20, TextAnchor.MiddleLeft, Color.white);
            menu.portInput = MakeInputField(setP, "PortInput", "6065", new Vector2(105f, 130f), new Vector2(260f, 48f));

            Button btnApplyIp = MakeButton(setP, "BtnApplyFuturift", "ПРИМЕНИТЬ IP/ПОРТ", new Vector2(-125f, 58f), new Vector2(245f, 56f), new Color(0.18f, 0.48f, 0.76f));
            Button btnTestCap = MakeButton(setP, "BtnTestCapsule", "ТЕСТ КАПСУЛЫ", new Vector2(130f, 58f), new Vector2(245f, 56f), new Color(0.82f, 0.44f, 0.1f));

            menu.futuriftStatusText = MakeLabel(setP, "FuturiftStatus", "Капсула: готовность...", new Vector2(0f, -15f), new Vector2(510f, 64f), 17, TextAnchor.MiddleLeft, new Color(0.72f, 0.95f, 0.75f));

            menu.volumeSlider = MakeSliderRow(setP, "VolRow", "Громкость звука", new Vector2(0f, -95f));
            menu.hapticSlider = MakeSliderRow(setP, "HapRow", "Отдача bHaptics", new Vector2(0f, -165f));
            menu.motionSlider = MakeSliderRow(setP, "MotRow", "Мощность Futurift", new Vector2(0f, -235f));

            // Привязка Persistent OnClick (сохраняется в префабе/сцене)
            UnityEditor.Events.UnityEventTools.AddPersistentListener(btnStart.onClick, menu.OnClickStart);
            UnityEditor.Events.UnityEventTools.AddPersistentListener(btnQuitMain.onClick, menu.OnClickQuit);
            UnityEditor.Events.UnityEventTools.AddPersistentListener(btnResume.onClick, menu.OnClickResume);
            UnityEditor.Events.UnityEventTools.AddPersistentListener(btnRestartP.onClick, menu.OnClickRestart);
            UnityEditor.Events.UnityEventTools.AddPersistentListener(btnMenuP.onClick, menu.OnClickMainMenu);
            UnityEditor.Events.UnityEventTools.AddPersistentListener(btnQuitP.onClick, menu.OnClickQuit);
            UnityEditor.Events.UnityEventTools.AddPersistentListener(btnSkipCut.onClick, menu.OnClickSkipCutscene);
            UnityEditor.Events.UnityEventTools.AddPersistentListener(btnRetryF.onClick, menu.OnClickRestart);
            UnityEditor.Events.UnityEventTools.AddPersistentListener(btnMenuF.onClick, menu.OnClickMainMenu);
            UnityEditor.Events.UnityEventTools.AddPersistentListener(btnQuitF.onClick, menu.OnClickQuit);
            UnityEditor.Events.UnityEventTools.AddPersistentListener(btnApplyIp.onClick, menu.OnClickApplyFuturift);
            UnityEditor.Events.UnityEventTools.AddPersistentListener(btnTestCap.onClick, menu.OnClickTestCapsule);

            UnityEditor.Events.UnityEventTools.AddPersistentListener(menu.volumeSlider.onValueChanged, menu.OnVolumeChanged);
            UnityEditor.Events.UnityEventTools.AddPersistentListener(menu.hapticSlider.onValueChanged, menu.OnHapticChanged);
            UnityEditor.Events.UnityEventTools.AddPersistentListener(menu.motionSlider.onValueChanged, menu.OnMotionChanged);

            return menu;
        }

        // ------------------------------------------------------------------ Сборка сцены

        private static void BuildMainScene(
            MissionConfigSO missionConfig,
            AnomalyDataSO meteorData,
            TerrainData terrainData,
            MatPack mats,
            GameObject roverPrefab,
            GameObject landerPrefab,
            GameObject corePrefab,
            GameObject geyserPrefab,
            GameObject[] boulderPrefabs)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // Настройки рендера неба
            RenderSettings.skybox = mats.skybox;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.12f, 0.13f, 0.16f);
            RenderSettings.fog = false;

            // Солнце (низкий лунный угол для длинных контрастных теней в кратерах)
            GameObject sunGo = new GameObject("SunLight");
            Light sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 2.6f;
            sun.color = new Color(1f, 0.98f, 0.94f);
            sun.shadows = LightShadows.Soft;
            sunGo.transform.rotation = Quaternion.Euler(missionConfig.sunElevation, missionConfig.sunAzimuth, 0f);

            // Земля в лунном небе
            GameObject earth = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            earth.name = "EarthInSky";
            earth.transform.position = new Vector3(-280f, 310f, 520f);
            earth.transform.localScale = Vector3.one * 38f;
            Object.DestroyImmediate(earth.GetComponent<Collider>());
            earth.GetComponent<MeshRenderer>().sharedMaterial = mats.earthMat;

            // Global Volume из существующего профиля URP
            var volProfile = AssetDatabase.LoadAssetAtPath<VolumeProfile>("Assets/Settings/SampleSceneProfile.asset");
            if (volProfile != null)
            {
                GameObject volGo = new GameObject("Global Volume");
                var vol = volGo.AddComponent<Volume>();
                vol.isGlobal = true;
                vol.sharedProfile = volProfile;
            }

            // Ландшафт
            GameObject terrainGo = Terrain.CreateTerrainGameObject(terrainData);
            terrainGo.name = "LunarTerrain";
            terrainGo.transform.position = new Vector3(-250f, 0f, -250f);
            Terrain terrain = terrainGo.GetComponent<Terrain>();

            // Посадочный модуль (справа-спереди от старта)
            Vector3 landerPos = SampleTerrainPos(terrain, -24f, 16f);
            GameObject landerObj = (GameObject)PrefabUtility.InstantiatePrefab(landerPrefab);
            landerObj.transform.position = landerPos;
            landerObj.transform.rotation = Quaternion.Euler(0f, 35f, 0f);
            var landingZone = landerObj.GetComponent<LandingPadZone>();

            // Точка спавна ровера и сам ровер
            Vector3 spawnPos = SampleTerrainPos(terrain, 0f, 0f) + Vector3.up * 0.45f;
            GameObject spawnPoint = new GameObject("RoverSpawnPoint");
            spawnPoint.transform.position = spawnPos;
            spawnPoint.transform.rotation = Quaternion.Euler(0f, 20f, 0f);

            GameObject roverObj = (GameObject)PrefabUtility.InstantiatePrefab(roverPrefab);
            roverObj.transform.position = spawnPos;
            roverObj.transform.rotation = spawnPoint.transform.rotation;

            var roverCtrl = roverObj.GetComponent<RoverController>();
            var roverInput = roverObj.GetComponent<RoverInput>();
            var roverStatus = roverObj.GetComponent<RoverStatus>();
            var roverTools = roverObj.GetComponent<RoverTools>();
            var motionCtrl = roverObj.GetComponent<FuturiftMotionController>();
            var cockpitUi = roverObj.GetComponentInChildren<CockpitUIController>(true);
            var menuUi = roverObj.GetComponentInChildren<MenuUIController>(true);
            Transform seatAnchor = roverObj.transform.Find("SeatAnchor");
            Transform xrOrigin = seatAnchor != null ? seatAnchor.Find("XR Origin (XR Rig)") : null;

            roverStatus.sun = sun;
            landingZone.rover = roverCtrl;

            // [bhaptics] prefab
            GameObject bhapticsPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Bhaptics/SDK2/Prefabs/[bhaptics].prefab");
            if (bhapticsPrefab != null)
            {
                PrefabUtility.InstantiatePrefab(bhapticsPrefab);
            }

            // EventSystem с XRUIInputModule (работает и для VR-луча, и для мыши)
            GameObject evGo = new GameObject("EventSystem");
            evGo.AddComponent<EventSystem>();
            var xrUiModule = evGo.AddComponent<XRUIInputModule>();
            Preset uiPreset = AssetDatabase.LoadAssetAtPath<Preset>(
                "Assets/Samples/XR Interaction Toolkit/3.6.1/Starter Assets/Presets/XRI Default XR UI Input Module.preset");
            if (uiPreset != null) uiPreset.ApplyTo(xrUiModule);

            // 4 лунных керна (2 на открытой местности/склонах, 2 в глубоких кратерах с тенью)
            Vector2[] sampleCoords =
            {
                new Vector2( 48f,  75f),
                new Vector2( 95f, 112f),  // в теневом кратере №1
                new Vector2(-104f, 84f),  // в теневом кратере №2
                new Vector2(-62f, -92f)
            };
            CoreSampleAnomaly[] samples = new CoreSampleAnomaly[sampleCoords.Length];
            GameObject samplesParent = new GameObject("CoreSamples");
            for (int i = 0; i < sampleCoords.Length; i++)
            {
                GameObject sObj = (GameObject)PrefabUtility.InstantiatePrefab(corePrefab, samplesParent.transform);
                sObj.name = $"CoreSample_{i + 1}";
                sObj.transform.position = SampleTerrainPos(terrain, sampleCoords[i].x, sampleCoords[i].y);
                samples[i] = sObj.GetComponent<CoreSampleAnomaly>();
            }

            // 5 крио-гейзеров вдоль маршрутов
            Vector2[] geyserCoords =
            {
                new Vector2( 32f,  46f),
                new Vector2( 76f,  95f),
                new Vector2(-42f,  58f),
                new Vector2(-82f,  25f),
                new Vector2(-26f, -66f)
            };
            CryoGeyser[] geysers = new CryoGeyser[geyserCoords.Length];
            GameObject geysersParent = new GameObject("CryoGeysers");
            for (int i = 0; i < geyserCoords.Length; i++)
            {
                GameObject gObj = (GameObject)PrefabUtility.InstantiatePrefab(geyserPrefab, geysersParent.transform);
                gObj.name = $"CryoGeyser_{i + 1}";
                gObj.transform.position = SampleTerrainPos(terrain, geyserCoords[i].x, geyserCoords[i].y);
                geysers[i] = gObj.GetComponent<CryoGeyser>();
                geysers[i].rover = roverCtrl;
            }

            // 2 теневые зоны в глубоких кратерах
            GameObject shadowsParent = new GameObject("ShadowZones");
            CreateShadowZone(shadowsParent.transform, "ShadowZone_EastCrater", SampleTerrainPos(terrain, 95f, 110f), 34f);
            CreateShadowZone(shadowsParent.transform, "ShadowZone_WestCrater", SampleTerrainPos(terrain, -105f, 85f), 35f);

            // 2 метеоритные зоны
            GameObject meteorsParent = new GameObject("MeteorZones");
            MeteorZone[] meteorZones =
            {
                CreateMeteorZone(meteorsParent.transform, "MeteorZone_North", SampleTerrainPos(terrain, 8f, 130f), meteorData, missionConfig, roverCtrl, mats.particleSpark),
                CreateMeteorZone(meteorsParent.transform, "MeteorZone_SouthWest", SampleTerrainPos(terrain, -85f, -72f), meteorData, missionConfig, roverCtrl, mats.particleSpark)
            };

            // 36 валунов (избегая старта, модуля, кернов и гейзеров)
            GameObject rocksParent = new GameObject("Boulders");
            var rng = new System.Random(2026);
            int placed = 0, guard = 0;
            while (placed < 36 && guard < 400)
            {
                guard++;
                float x = (float)(rng.NextDouble() * 320.0 - 160.0);
                float z = (float)(rng.NextDouble() * 320.0 - 160.0);
                Vector2 p = new Vector2(x, z);
                if (p.magnitude < 18f) continue;
                if ((p - new Vector2(-24f, 16f)).magnitude < 16f) continue;
                bool nearSpecial = false;
                foreach (var sc in sampleCoords) if ((p - sc).magnitude < 9f) nearSpecial = true;
                foreach (var gc in geyserCoords) if ((p - gc).magnitude < 8f) nearSpecial = true;
                if (nearSpecial) continue;

                GameObject bObj = (GameObject)PrefabUtility.InstantiatePrefab(boulderPrefabs[placed % boulderPrefabs.Length], rocksParent.transform);
                bObj.transform.position = SampleTerrainPos(terrain, x, z) + Vector3.down * 0.12f;
                bObj.transform.rotation = Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f);
                float scf = (float)(0.85 + rng.NextDouble() * 0.9);
                bObj.transform.localScale = Vector3.one * scf;
                placed++;
            }

            // Менеджеры сцены
            GameObject mgrGo = new GameObject("GameManagers");
            var haptics = mgrGo.AddComponent<LunarHapticManager>();
            var storm = mgrGo.AddComponent<SeismicStormController>();
            var session = mgrGo.AddComponent<ExpeditionSessionManager>();

            haptics.rover = roverCtrl;

            var stormDustGo = new GameObject("StormDustParticles");
            stormDustGo.transform.SetParent(mgrGo.transform, false);
            storm.config = missionConfig;
            storm.rover = roverCtrl;
            storm.dustParticles = ConfigurePlumeParticles(stormDustGo, mats.particleDust, 2.2f, 45f, 1.5f);
            var stormShape = storm.dustParticles.shape;
            stormShape.shapeType = ParticleSystemShapeType.Box;
            stormShape.scale = new Vector3(24f, 4f, 24f);

            session.config = missionConfig;
            session.rover = roverCtrl;
            session.input = roverInput;
            session.status = roverStatus;
            session.tools = roverTools;
            session.motion = motionCtrl;
            session.haptics = haptics;
            session.storm = storm;
            session.landingPad = landingZone;
            session.spawnPoint = spawnPoint.transform;
            session.xrOrigin = xrOrigin;
            session.seatAnchor = seatAnchor;
            session.samples = samples;
            session.geysers = geysers;
            session.meteorZones = meteorZones;

            landingZone.session = session;

            if (cockpitUi != null)
            {
                cockpitUi.haptics = haptics;
                cockpitUi.session = session;
                cockpitUi.landerTransform = landerObj.transform;
            }
            if (menuUi != null)
            {
                menuUi.session = session;
                menuUi.haptics = haptics;
            }

            EditorSceneManager.SaveScene(scene, ScenePath);
        }

        private static Vector3 SampleTerrainPos(Terrain t, float wx, float wz)
        {
            return new Vector3(wx, t.SampleHeight(new Vector3(wx, 0f, wz)) + t.transform.position.y, wz);
        }

        private static void CreateShadowZone(Transform parent, string name, Vector3 pos, float radius)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            var sz = go.AddComponent<ShadowZone>();
            sz.radius = radius;
            sz.height = 14f;
        }

        private static MeteorZone CreateMeteorZone(
            Transform parent, string name, Vector3 pos, AnomalyDataSO data, MissionConfigSO cfg, RoverController rover, Material mat)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;

            var psGo = new GameObject("MeteorStreaks");
            psGo.transform.SetParent(go.transform, false);
            ParticleSystem ps = psGo.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.playOnAwake = false;
            main.startLifetime = 0.7f;
            main.startSpeed = 35f;
            main.startSize = 0.28f;
            main.startColor = new Color(1f, 0.55f, 0.15f);
            var em = ps.emission;
            em.rateOverTime = 18f;
            var sh = ps.shape;
            sh.shapeType = ParticleSystemShapeType.Box;
            sh.scale = new Vector3(26f, 1f, 26f);
            psGo.transform.localRotation = Quaternion.Euler(105f, 0f, 0f);
            var r = ps.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = mat;
            r.renderMode = ParticleSystemRenderMode.Stretch;
            r.lengthScale = 5f;

            var mz = go.AddComponent<MeteorZone>();
            mz.data = data;
            mz.config = cfg;
            mz.rover = rover;
            mz.meteorParticles = ps;
            return mz;
        }

        private static void SetBuildSettings()
        {
            EditorBuildSettings.scenes = new[]
            {
                new EditorBuildSettingsScene(ScenePath, true)
            };
        }

        // ------------------------------------------------------------------ Хелперы частиц и UI

        private static ParticleSystem ConfigureBurstParticles(GameObject go, Material mat, Color col, bool burst = true)
        {
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.playOnAwake = false;
            main.loop = !burst;
            main.startLifetime = burst ? 0.9f : 0.45f;
            main.startSpeed = burst ? 5f : 3.5f;
            main.startSize = 0.16f;
            main.startColor = col;
            var em = ps.emission;
            em.rateOverTime = burst ? 0f : 32f;
            if (burst) em.SetBursts(new[] { new ParticleSystem.Burst(0f, 36) });
            var sh = ps.shape;
            sh.shapeType = ParticleSystemShapeType.Sphere;
            sh.radius = 0.35f;
            ps.GetComponent<ParticleSystemRenderer>().sharedMaterial = mat;
            return ps;
        }

        private static ParticleSystem ConfigurePlumeParticles(GameObject go, Material mat, float speed, float rate, float size)
        {
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.playOnAwake = false;
            main.startLifetime = 1.6f;
            main.startSpeed = speed;
            main.startSize = size;
            var em = ps.emission;
            em.rateOverTime = rate;
            var sh = ps.shape;
            sh.shapeType = ParticleSystemShapeType.Cone;
            sh.angle = 12f;
            sh.radius = 0.55f;
            go.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
            ps.GetComponent<ParticleSystemRenderer>().sharedMaterial = mat;
            return ps;
        }

        private static RectTransform MakePanel(RectTransform parent, string name, Vector2 pos, Vector2 size, Color color)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            Image img = go.GetComponent<Image>();
            img.sprite = _whiteSprite;
            img.color = color;
            return rt;
        }

        private static Text MakeLabel(RectTransform parent, string name, string text, Vector2 pos, Vector2 size, int fontSize, TextAnchor align, Color color)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            Text t = go.GetComponent<Text>();
            t.font = _font;
            t.text = text;
            t.fontSize = fontSize;
            t.alignment = align;
            t.color = color;
            t.raycastTarget = false;
            return t;
        }

        private static Image MakeBar(RectTransform parent, string name, Vector2 pos, Vector2 size, Color fillColor)
        {
            RectTransform bg = MakePanel(parent, name, pos, size, new Color(0.08f, 0.12f, 0.16f, 1f));
            GameObject fillGo = new GameObject("Fill", typeof(RectTransform), typeof(Image));
            fillGo.transform.SetParent(bg, false);
            RectTransform frt = fillGo.GetComponent<RectTransform>();
            frt.anchorMin = Vector2.zero;
            frt.anchorMax = Vector2.one;
            frt.offsetMin = new Vector2(2f, 2f);
            frt.offsetMax = new Vector2(-2f, -2f);
            Image fill = fillGo.GetComponent<Image>();
            fill.sprite = _whiteSprite;
            fill.type = Image.Type.Filled;
            fill.fillMethod = Image.FillMethod.Horizontal;
            fill.fillAmount = 1f;
            fill.color = fillColor;
            fill.raycastTarget = false;
            return fill;
        }

        private static Button MakeButton(RectTransform parent, string name, string label, Vector2 pos, Vector2 size, Color bgColor)
        {
            RectTransform rt = MakePanel(parent, name, pos, size, bgColor);
            Button btn = rt.gameObject.AddComponent<Button>();
            ColorBlock cb = btn.colors;
            cb.normalColor = Color.white;
            cb.highlightedColor = new Color(1.18f, 1.18f, 1.18f, 1f);
            cb.pressedColor = new Color(0.8f, 0.8f, 0.8f, 1f);
            btn.colors = cb;
            MakeLabel(rt, "Text", label, Vector2.zero, size - new Vector2(16f, 8f), 22, TextAnchor.MiddleCenter, Color.white);
            return btn;
        }

        private static InputField MakeInputField(RectTransform parent, string name, string defaultVal, Vector2 pos, Vector2 size)
        {
            RectTransform rt = MakePanel(parent, name, pos, size, new Color(0.08f, 0.15f, 0.24f, 1f));
            Text txt = MakeLabel(rt, "Text", defaultVal, Vector2.zero, size - new Vector2(20f, 8f), 22, TextAnchor.MiddleLeft, Color.white);
            txt.supportRichText = false;
            InputField field = rt.gameObject.AddComponent<InputField>();
            field.textComponent = txt;
            field.text = defaultVal;
            return field;
        }

        private static Slider MakeSliderRow(RectTransform parent, string name, string label, Vector2 pos)
        {
            RectTransform row = MakePanel(parent, name, pos, new Vector2(510f, 52f), new Color(0f, 0f, 0f, 0f));
            MakeLabel(row, "Lbl", label, new Vector2(-135f, 0f), new Vector2(220f, 40f), 19, TextAnchor.MiddleLeft, Color.white);

            GameObject slGo = new GameObject("Slider", typeof(RectTransform), typeof(Slider));
            slGo.transform.SetParent(row, false);
            RectTransform srt = slGo.GetComponent<RectTransform>();
            srt.anchoredPosition = new Vector2(110f, 0f);
            srt.sizeDelta = new Vector2(260f, 32f);

            MakePanel(srt, "Background", Vector2.zero, new Vector2(260f, 10f), new Color(0.14f, 0.2f, 0.28f, 1f));

            GameObject fillArea = new GameObject("Fill Area", typeof(RectTransform));
            fillArea.transform.SetParent(srt, false);
            RectTransform fart = fillArea.GetComponent<RectTransform>();
            fart.anchorMin = new Vector2(0f, 0.35f);
            fart.anchorMax = new Vector2(1f, 0.65f);
            fart.offsetMin = Vector2.zero;
            fart.offsetMax = Vector2.zero;

            RectTransform fill = MakePanel(fart, "Fill", Vector2.zero, Vector2.zero, new Color(0.25f, 0.85f, 0.95f, 1f));
            fill.anchorMin = Vector2.zero;
            fill.anchorMax = Vector2.one;
            fill.offsetMin = Vector2.zero;
            fill.offsetMax = Vector2.zero;

            GameObject handleArea = new GameObject("Handle Slide Area", typeof(RectTransform));
            handleArea.transform.SetParent(srt, false);
            RectTransform hart = handleArea.GetComponent<RectTransform>();
            hart.anchorMin = Vector2.zero;
            hart.anchorMax = Vector2.one;
            hart.offsetMin = new Vector2(10f, 0f);
            hart.offsetMax = new Vector2(-10f, 0f);

            RectTransform handle = MakePanel(hart, "Handle", Vector2.zero, new Vector2(22f, 30f), Color.white);

            Slider sl = slGo.GetComponent<Slider>();
            sl.fillRect = fill;
            sl.handleRect = handle;
            sl.minValue = 0f;
            sl.maxValue = 1f;
            sl.value = 0.8f;
            return sl;
        }
    }
}
