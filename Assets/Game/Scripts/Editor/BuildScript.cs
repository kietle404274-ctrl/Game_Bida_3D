#if UNITY_EDITOR
using System;
using System.IO;
using UnityEngine;
using UnityEditor;
using UnityEditor.Build.Reporting;

namespace Game.Billiards.Editor
{
    [InitializeOnLoad]
    public static class BuildScript
    {
        private static readonly string[] Scenes = new string[]
        {
            "Assets/Game/Scenes/Boot.unity",
            "Assets/Game/Scenes/Lobby.unity",
            "Assets/Game/Scenes/Gameplay.unity"
        };

        private const string BuildOutputFolder = @"D:\TAI_LIEU_HOC_TAP\DoAnTotNghiep\Game_Build";
        private const string DefenseBuildOutputFolder = @"D:\TAI_LIEU_HOC_TAP\DoAnTotNghiep\Game_Build_Baove_Demo";
        private const string DefenseAppIdRealtime = "b0df9638-61ad-4257-8a38-d5e403ab5821";
        private const string DefenseAppIdVoice = "4101c63f-bcf0-4edd-b873-25920d08757e";
        private const string ExecutableName = "Cue_Clash_3D.exe";

        static BuildScript()
        {
            EditorApplication.delayCall += RepairBallMaterialsInProjectAndActiveScene;
            EditorApplication.delayCall += CheckAndRunBuild;
            EditorApplication.update += CheckAndRunBuild;
        }

        private static void CheckAndRunBuild()
        {
            string reloadFlag = Path.Combine(Directory.GetCurrentDirectory(), "Temp", "reload_clean_scene.flag");
            if (File.Exists(reloadFlag))
            {
                try { File.Delete(reloadFlag); } catch { }
                Debug.Log("[BuildScript] Đang nạp lại Gameplay.unity sạch từ đĩa...");
                UnityEditor.SceneManagement.EditorSceneManager.OpenScene("Assets/Game/Scenes/Gameplay.unity", UnityEditor.SceneManagement.OpenSceneMode.Single);
                RepairBallMaterialsInProjectAndActiveScene();
            }

            string refreshFlag = Path.Combine(Directory.GetCurrentDirectory(), "Temp", "trigger_refresh.flag");
            if (File.Exists(refreshFlag))
            {
                try { File.Delete(refreshFlag); } catch { }
                Debug.Log("[BuildScript] Đang làm mới AssetDatabase và yêu cầu biên dịch lại script...");
                AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
                RepairBallMaterialsInProjectAndActiveScene();
                UnityEditor.Compilation.CompilationPipeline.RequestScriptCompilation();
                return;
            }

            string flagPath = Path.Combine(Directory.GetCurrentDirectory(), "Temp", "trigger_build.flag");
            string defenseFlagPath = Path.Combine(Directory.GetCurrentDirectory(), "Temp", "trigger_build_defense.flag");
            bool isDefenseBuild = File.Exists(defenseFlagPath);
            if (!File.Exists(flagPath) && !isDefenseBuild) return;

            if (Application.isPlaying || EditorApplication.isPlaying || EditorApplication.isPlayingOrWillChangePlaymode || BuildPipeline.isBuildingPlayer)
            {
                if (EditorApplication.isPlaying)
                {
                    EditorApplication.isPlaying = false;
                }
                UnityEditorInternal.InternalEditorUtility.RepaintAllViews();
                EditorApplication.QueuePlayerLoopUpdate();
                return;
            }

            if (EditorApplication.isCompiling || EditorApplication.isUpdating)
            {
                return;
            }

            // Làm mới tài sản trước khi đóng gói; nếu phát sinh biên dịch mới thì giữ lại flag để đợi Domain Reload xong
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            if (EditorApplication.isCompiling || EditorApplication.isUpdating)
            {
                return;
            }

            string activeFlag = isDefenseBuild ? defenseFlagPath : flagPath;
            string targetDir = isDefenseBuild ? DefenseBuildOutputFolder : BuildOutputFolder;
            try
            {
                string custom = File.ReadAllText(activeFlag).Trim();
                if (!string.IsNullOrEmpty(custom))
                {
                    targetDir = custom;
                }
            }
            catch { }

            try
            {
                File.Delete(activeFlag);
            }
            catch { }

            try
            {
                RepairBallMaterialsInProjectAndActiveScene();
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[BuildScript] RepairBallMaterials warning: " + ex.Message);
            }

            // Thực hiện build
            if (isDefenseBuild)
            {
                BuildDefenseDemoToPath(targetDir);
            }
            else
            {
                BuildToCustomPath(targetDir);
            }
        }

        [MenuItem("Tools/Game/Repair Ball Materials (Fix Pink Balls)")]
        public static void RepairBallMaterialsInProjectAndActiveScene()
        {
            Material ballMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/AK Studio Art/The Billiards Room/Materials/Balls Billiard.mat");
            Texture2D ballTex = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/AK Studio Art/The Billiards Room/Models/Balls Billiard/Balls Billiard.png");
            if (ballMat == null)
            {
                Debug.LogWarning("[BuildScript] Không tìm thấy Balls Billiard.mat!");
                return;
            }

            if (ballTex != null)
            {
                if (ballMat.HasProperty("_BaseColorMap")) ballMat.SetTexture("_BaseColorMap", ballTex);
                if (ballMat.HasProperty("_MainTex")) ballMat.SetTexture("_MainTex", ballTex);
                EditorUtility.SetDirty(ballMat);
            }

            for (int i = 0; i <= 15; i++)
            {
                string prefabPath = $"Assets/Game/Prefabs/Balls/GameBall_{i:D2}.prefab";
                GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
                if (prefab != null)
                {
                    var mr = prefab.GetComponentInChildren<MeshRenderer>(true);
                    if (mr != null && mr.sharedMaterial != ballMat)
                    {
                        mr.sharedMaterial = ballMat;
                        EditorUtility.SetDirty(prefab);
                        PrefabUtility.SavePrefabAsset(prefab);
                    }
                }
            }

            var sceneBalls = UnityEngine.Object.FindObjectsOfType<Game.Billiards.Physics.BallController>(true);
            foreach (var b in sceneBalls)
            {
                if (b == null) continue;
                var mr = b.GetComponent<MeshRenderer>();
                if (mr != null && mr.sharedMaterial != ballMat)
                {
                    mr.sharedMaterial = ballMat;
                    if (!Application.isPlaying)
                    {
                        EditorUtility.SetDirty(mr);
                    }
                }
            }

            if (!Application.isPlaying)
            {
                SyncBrandingAndAppIcon();
                SyncSkillVfxTextures();
                OptimizeProjectTexturesAndAudio();
                SyncAudioLibraryAssets();
                CleanBurstDebugDirs(BuildOutputFolder);
                SyncDocumentationToTaiLieu();
                AssetDatabase.SaveAssets();
            }
            SceneView.RepaintAll();
            Debug.Log("<color=green>[BuildScript] Đã gán lại vật liệu HDRP Balls Billiard.mat cho toàn bộ 16 bi!</color>");
        }

        private static void SyncDocumentationToTaiLieu()
        {
            // Tài liệu tại D:\TAI_LIEU_HOC_TAP\DoAnTotNghiep\TaiLieu đã được quản lý trực tiếp, không ghi đè từ Temp.
        }

        private static void SyncSkillVfxTextures()
        {
            string[] gwTexPaths =
            {
                "Assets/Resources/Textures/Skills/gw_base_abyss_and_nebula.png",
                "Assets/Resources/Textures/Skills/gw_inner_photon_swirl.png",
                "Assets/Resources/Textures/Skills/gw_runic_outer_rim.png",
                "Assets/Resources/Textures/Skills/gw_ball_warp_ripple.png",
                "Assets/Resources/Textures/Skills/od_railgun_plasma_halo.png",
                "Assets/Resources/Textures/Skills/od_contact_flash.png",
                "Assets/Resources/Textures/Skills/sn_ion_reactor_base.png",
                "Assets/Resources/Textures/Skills/sn_orbital_reticle_38cm.png",
                "Assets/Resources/Textures/Skills/sn_geodesic_hex_dome.png",
                "Assets/Resources/Textures/Skills/sn_solar_panel_wing.png",
                "Assets/Resources/Textures/Skills/sn_felt_shockwave_rings.png"
            };
            var allSkillPaths = new System.Collections.Generic.List<string>(gwTexPaths);
            for (int i = 1; i <= 12; i++)
            {
                allSkillPaths.Add($"Assets/Resources/Skills/SkillIcon_{i:00}.png");
                allSkillPaths.Add($"Assets/Resources/Skills/SkillCard_{i:00}.png");
            }
            allSkillPaths.Add("Assets/Resources/Skills/SkillCard_Back.png");
            foreach (string p in allSkillPaths)
            {
                string full = Path.Combine(Directory.GetCurrentDirectory(), p);
                if (!File.Exists(full)) continue;
                AssetDatabase.ImportAsset(p, ImportAssetOptions.ForceSynchronousImport);
                TextureImporter ti = AssetImporter.GetAtPath(p) as TextureImporter;
                if (ti != null)
                {
                    bool dirty = false;
                    TextureWrapMode targetWrap = p.EndsWith("sn_geodesic_hex_dome.png", StringComparison.OrdinalIgnoreCase)
                        ? TextureWrapMode.Repeat
                        : TextureWrapMode.Clamp;
                    bool isSmallHudIcon = p.IndexOf("/SkillIcon_", StringComparison.OrdinalIgnoreCase) >= 0;
                    if (!ti.alphaIsTransparency) { ti.alphaIsTransparency = true; dirty = true; }
                    if (ti.isReadable) { ti.isReadable = false; dirty = true; }
                    if (ti.mipmapEnabled) { ti.mipmapEnabled = false; dirty = true; }
                    if (ti.wrapMode != targetWrap) { ti.wrapMode = targetWrap; dirty = true; }
                    if (ti.filterMode != FilterMode.Bilinear) { ti.filterMode = FilterMode.Bilinear; dirty = true; }
                    if (ti.anisoLevel < 8) { ti.anisoLevel = 8; dirty = true; }
                    if (isSmallHudIcon)
                    {
                        if (ti.maxTextureSize != 256) { ti.maxTextureSize = 256; dirty = true; }
                    }
                    else
                    {
                        if (ti.maxTextureSize < 1024) { ti.maxTextureSize = 1024; dirty = true; }
                    }
                    if (ti.textureCompression != TextureImporterCompression.CompressedHQ)
                    {
                        ti.textureCompression = TextureImporterCompression.CompressedHQ;
                        dirty = true;
                    }
                    if (dirty) ti.SaveAndReimport();
                }
            }
        }

        [MenuItem("Tools/Game/Optimize Project Textures & Audio (Reduce RAM & Build Size)")]
        public static void OptimizeProjectTexturesAndAudio()
        {
            int texCount = 0;
            int audioCount = 0;

            // 1. Tối ưu toàn bộ Texture trong Assets/Resources và Assets/Game (trừ AppIcon.png cần isReadable cho PlayerSettings)
            string[] uiTexGuids = AssetDatabase.FindAssets("t:Texture2D", new[] { "Assets/Resources", "Assets/Game" });
            foreach (string guid in uiTexGuids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (string.IsNullOrEmpty(path)
                    || path.EndsWith("AppIcon.png", StringComparison.OrdinalIgnoreCase)
                    || path.EndsWith("brand_logo_vi.png", StringComparison.OrdinalIgnoreCase)
                    || path.EndsWith("brand_logo_intl.png", StringComparison.OrdinalIgnoreCase)
                    || path.EndsWith("age_badge_12plus.png", StringComparison.OrdinalIgnoreCase)
                    || path.EndsWith("qr_vcb_donate.png", StringComparison.OrdinalIgnoreCase))
                    continue;

                TextureImporter ti = AssetImporter.GetAtPath(path) as TextureImporter;
                if (ti == null) continue;

                bool dirty = false;
                if (ti.isReadable) { ti.isReadable = false; dirty = true; }
                if (path.Contains("/Emojis/") || path.Contains("/Skills/") || path.Contains("/TableThemes/Previews/"))
                {
                    if (ti.mipmapEnabled) { ti.mipmapEnabled = false; dirty = true; }
                }
                if (path.Contains("/TableThemes/Previews/"))
                {
                    if (ti.maxTextureSize > 512) { ti.maxTextureSize = 512; dirty = true; }
                    var st = ti.GetPlatformTextureSettings("Standalone");
                    if (st != null && st.overridden && st.maxTextureSize > 512)
                    {
                        st.maxTextureSize = 512;
                        ti.SetPlatformTextureSettings(st);
                        dirty = true;
                    }
                }
                if (path.IndexOf("/SkillIcon_", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    if (ti.maxTextureSize > 256) { ti.maxTextureSize = 256; dirty = true; }
                    var st = ti.GetPlatformTextureSettings("Standalone");
                    if (st != null && st.overridden && st.maxTextureSize > 256)
                    {
                        st.maxTextureSize = 256;
                        ti.SetPlatformTextureSettings(st);
                        dirty = true;
                    }
                }
                if (ti.textureCompression != TextureImporterCompression.CompressedHQ)
                {
                    ti.textureCompression = TextureImporterCompression.CompressedHQ;
                    dirty = true;
                }
                if (dirty)
                {
                    ti.SaveAndReimport();
                    texCount++;
                }
            }

            // 2. Tối ưu Texture môi trường phòng Bida (giữ nguyên 2048px CompressedHQ cho Bàn Bida & 16 Bi, hạ xuống 1024px Crunch cho đồ trang trí xa)
            string[] roomTexGuids = AssetDatabase.FindAssets("t:Texture2D", new[] { "Assets/AK Studio Art/The Billiards Room" });
            foreach (string guid in roomTexGuids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (string.IsNullOrEmpty(path)) continue;

                TextureImporter ti = AssetImporter.GetAtPath(path) as TextureImporter;
                if (ti == null) continue;

                bool isCoreTableOrBalls = path.IndexOf("Billiard Pool", StringComparison.OrdinalIgnoreCase) >= 0
                                       || path.IndexOf("Balls Billiard", StringComparison.OrdinalIgnoreCase) >= 0
                                       || path.IndexOf("Cue", StringComparison.OrdinalIgnoreCase) >= 0;

                bool dirty = false;
                if (ti.isReadable) { ti.isReadable = false; dirty = true; }

                if (isCoreTableOrBalls)
                {
                    if (ti.maxTextureSize != 2048) { ti.maxTextureSize = 2048; dirty = true; }
                    if (ti.crunchedCompression) { ti.crunchedCompression = false; dirty = true; }
                    if (ti.textureCompression != TextureImporterCompression.CompressedHQ)
                    {
                        ti.textureCompression = TextureImporterCompression.CompressedHQ;
                        dirty = true;
                    }
                }
                else
                {
                    if (ti.maxTextureSize > 1024) { ti.maxTextureSize = 1024; dirty = true; }
                    if (ti.textureCompression != TextureImporterCompression.Compressed)
                    {
                        ti.textureCompression = TextureImporterCompression.Compressed;
                        dirty = true;
                    }
                    if (!ti.crunchedCompression) { ti.crunchedCompression = true; dirty = true; }
                    if (ti.compressionQuality != 75) { ti.compressionQuality = 75; dirty = true; }

                    var standaloneSettings = ti.GetPlatformTextureSettings("Standalone");
                    if (standaloneSettings != null && standaloneSettings.overridden)
                    {
                        bool stDirty = false;
                        if (standaloneSettings.maxTextureSize > 1024) { standaloneSettings.maxTextureSize = 1024; stDirty = true; }
                        if (!standaloneSettings.crunchedCompression) { standaloneSettings.crunchedCompression = true; stDirty = true; }
                        if (standaloneSettings.compressionQuality != 75) { standaloneSettings.compressionQuality = 75; stDirty = true; }
                        if (stDirty)
                        {
                            ti.SetPlatformTextureSettings(standaloneSettings);
                            dirty = true;
                        }
                    }
                }

                if (dirty)
                {
                    ti.SaveAndReimport();
                    texCount++;
                }
            }

            // 3. Tối ưu AudioClip trong Assets/Resources/Audio và Assets/Game/Audio (Load In Background + Vorbis để không khựng Main Thread)
            string[] audioGuids = AssetDatabase.FindAssets("t:AudioClip", new[] { "Assets/Resources", "Assets/Game" });
            foreach (string guid in audioGuids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (string.IsNullOrEmpty(path)) continue;

                AudioImporter ai = AssetImporter.GetAtPath(path) as AudioImporter;
                if (ai == null) continue;

                bool isSeamlessScheduledClip = path.IndexOf("sfx_oracle_sight_", StringComparison.OrdinalIgnoreCase) >= 0
                                            || path.IndexOf("_loop.", StringComparison.OrdinalIgnoreCase) >= 0;

                bool dirty = false;
                bool targetLoadInBg = !isSeamlessScheduledClip;
                if (ai.loadInBackground != targetLoadInBg) { ai.loadInBackground = targetLoadInBg; dirty = true; }

                AudioImporterSampleSettings settings = ai.defaultSampleSettings;
                string fullPath = Path.Combine(Directory.GetCurrentDirectory(), path);
                long fileBytes = File.Exists(fullPath) ? new FileInfo(fullPath).Length : 0;

                if (isSeamlessScheduledClip)
                {
                    if (settings.loadType != AudioClipLoadType.DecompressOnLoad)
                    {
                        settings.loadType = AudioClipLoadType.DecompressOnLoad;
                        dirty = true;
                    }
                    if (settings.compressionFormat != AudioCompressionFormat.PCM)
                    {
                        settings.compressionFormat = AudioCompressionFormat.PCM;
                        dirty = true;
                    }
                }
                else
                {
                    AudioClipLoadType targetLoadType = fileBytes > 1500 * 1024
                        ? AudioClipLoadType.Streaming
                        : (fileBytes > 200 * 1024 ? AudioClipLoadType.CompressedInMemory : AudioClipLoadType.DecompressOnLoad);

                    if (settings.loadType != targetLoadType) { settings.loadType = targetLoadType; dirty = true; }
                    if (settings.compressionFormat != AudioCompressionFormat.Vorbis)
                    {
                        settings.compressionFormat = AudioCompressionFormat.Vorbis;
                        dirty = true;
                    }
                    if (Mathf.Abs(settings.quality - 0.75f) > 0.05f)
                    {
                        settings.quality = 0.75f;
                        dirty = true;
                    }
                }

                if (dirty)
                {
                    ai.defaultSampleSettings = settings;
                    ai.SaveAndReimport();
                    audioCount++;
                }
            }

            if (texCount > 0 || audioCount > 0)
            {
                Debug.Log($"<color=cyan>[BuildScript] Đã tối ưu {texCount} Texture và {audioCount} AudioClip!</color>");
            }
        }

        private static void CleanBurstDebugDirs(string dir)
        {
            if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir)) return;
            try
            {
                foreach (string subDir in Directory.GetDirectories(dir, "*_BurstDebugInformation_DoNotShip"))
                {
                    try { Directory.Delete(subDir, true); } catch { }
                }
                foreach (string subDir in Directory.GetDirectories(dir, "*_BackUpThisFolder_ButDontShipItWithYourGame"))
                {
                    try { Directory.Delete(subDir, true); } catch { }
                }
                foreach (string lnkFile in Directory.GetFiles(dir, "*.lnk"))
                {
                    try { File.Delete(lnkFile); } catch { }
                }
                string oldCreditsFile = Path.Combine(dir, "CREDITS_AND_LICENSES.txt");
                if (File.Exists(oldCreditsFile))
                {
                    try { File.Delete(oldCreditsFile); } catch { }
                }
            }
            catch { }
        }

        private static void ConfigureScriptingBackendForSecurity()
        {
            bool hasIl2CppEngine = HasUnityWindowsIl2CppPlaybackEngine();
            bool hasMsvcAndSdk = HasMsvcCompilerAndWindowsSdk();

            if (hasIl2CppEngine && hasMsvcAndSdk)
            {
                if (PlayerSettings.GetScriptingBackend(BuildTargetGroup.Standalone) != ScriptingImplementation.IL2CPP)
                {
                    PlayerSettings.SetScriptingBackend(BuildTargetGroup.Standalone, ScriptingImplementation.IL2CPP);
                }
                PlayerSettings.SetIl2CppCompilerConfiguration(BuildTargetGroup.Standalone, Il2CppCompilerConfiguration.Master);
                PlayerSettings.SetManagedStrippingLevel(BuildTargetGroup.Standalone, ManagedStrippingLevel.Low);
                Debug.Log("<color=cyan>[BuildScript] Đã tự động kích hoạt IL2CPP (Master + Stripping Low an toàn cho HDRP) để tối ưu tốc độ & chống dịch ngược mã nguồn!</color>");
            }
            else
            {
                if (PlayerSettings.GetScriptingBackend(BuildTargetGroup.Standalone) != ScriptingImplementation.Mono2x)
                {
                    PlayerSettings.SetScriptingBackend(BuildTargetGroup.Standalone, ScriptingImplementation.Mono2x);
                }
                Debug.Log($"[BuildScript] Chế độ Mono tạm thời (IL2CPP module={hasIl2CppEngine}, MSVC+WinSDK={hasMsvcAndSdk}). Cài 'Desktop development with C++' trong Visual Studio Installer để tự động xuất IL2CPP Master.");
            }
        }

        private static bool HasUnityWindowsIl2CppPlaybackEngine()
        {
            try
            {
                string editorDir = Path.GetDirectoryName(EditorApplication.applicationPath);
                if (string.IsNullOrEmpty(editorDir)) return false;
                string il2cppVar = Path.Combine(editorDir, "Data", "PlaybackEngines", "windowsstandalonesupport", "Variations", "win64_player_nondevelopment_il2cpp");
                return Directory.Exists(il2cppVar);
            }
            catch
            {
                return false;
            }
        }

        private static bool HasMsvcCompilerAndWindowsSdk()
        {
            try
            {
                string kitsInclude = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "Windows Kits", "10", "Include");
                if (!Directory.Exists(kitsInclude) || Directory.GetDirectories(kitsInclude).Length == 0)
                {
                    return false;
                }

                string[] vsRoots =
                {
                    Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Microsoft Visual Studio"),
                    Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "Microsoft Visual Studio"),
                    @"D:\App\Visual Studio 2022"
                };

                foreach (string root in vsRoots)
                {
                    if (string.IsNullOrEmpty(root) || !Directory.Exists(root)) continue;
                    string directMsvc = Path.Combine(root, "VC", "Tools", "MSVC");
                    if (Directory.Exists(directMsvc) && Directory.GetDirectories(directMsvc).Length > 0) return true;

                    foreach (string yearDir in Directory.GetDirectories(root))
                    {
                        foreach (string editionDir in Directory.GetDirectories(yearDir))
                        {
                            string msvcDir = Path.Combine(editionDir, "VC", "Tools", "MSVC");
                            if (Directory.Exists(msvcDir) && Directory.GetDirectories(msvcDir).Length > 0) return true;
                        }
                    }
                }
            }
            catch { }
            return false;
        }

        private static void SyncBrandingAndAppIcon()
        {
            PlayerSettings.productName = "Cue Clash 3D";
            PlayerSettings.companyName = "CueClashStudio";
            PlayerSettings.bundleVersion = "1.0.0";
            PlayerSettings.SetApplicationIdentifier(BuildTargetGroup.Standalone, "com.CueClashStudio.CueClash3D");
            PlayerSettings.forceSingleInstance = true;
            PlayerSettings.fullScreenMode = FullScreenMode.FullScreenWindow;
            PlayerSettings.resizableWindow = false;
            PlayerSettings.allowFullscreenSwitch = false;

            const string iconPath = "Assets/Game/Textures/Icon/AppIcon.png";
            string fullIconPath = Path.Combine(Directory.GetCurrentDirectory(), iconPath);
            if (!File.Exists(fullIconPath)) return;

            AssetDatabase.ImportAsset(iconPath, ImportAssetOptions.ForceSynchronousImport);
            TextureImporter ti = AssetImporter.GetAtPath(iconPath) as TextureImporter;
            if (ti != null)
            {
                bool dirty = false;
                if (ti.textureType != TextureImporterType.Default) { ti.textureType = TextureImporterType.Default; dirty = true; }
                if (!ti.alphaIsTransparency) { ti.alphaIsTransparency = true; dirty = true; }
                if (!ti.isReadable) { ti.isReadable = true; dirty = true; }
                if (!ti.mipmapEnabled) { ti.mipmapEnabled = true; dirty = true; }
                if (ti.npotScale != TextureImporterNPOTScale.None) { ti.npotScale = TextureImporterNPOTScale.None; dirty = true; }
                if (ti.maxTextureSize < 1024) { ti.maxTextureSize = 1024; dirty = true; }
                if (dirty) ti.SaveAndReimport();
            }

            Texture2D iconTex = AssetDatabase.LoadAssetAtPath<Texture2D>(iconPath);
            if (iconTex != null)
            {
                PlayerSettings.SetIconsForTargetGroup(BuildTargetGroup.Unknown, new Texture2D[] { iconTex });
                int[] sizes = PlayerSettings.GetIconSizesForTargetGroup(BuildTargetGroup.Standalone);
                if (sizes != null && sizes.Length > 0)
                {
                    Texture2D[] standaloneIcons = new Texture2D[sizes.Length];
                    for (int i = 0; i < sizes.Length; i++) standaloneIcons[i] = iconTex;
                    PlayerSettings.SetIconsForTargetGroup(BuildTargetGroup.Standalone, standaloneIcons);
                }
            }
        }

        private static void SyncAudioLibraryAssets()
        {
            string[] libPaths = new[]
            {
                "Assets/Resources/DefaultAudioLibrary.asset",
                "Assets/Game/Configs/DefaultAudioLibrary.asset"
            };

            AssetDatabase.ImportAsset("Assets/Game/Audio/Tieng_Vo_Tay_1.mp3", ImportAssetOptions.ForceSynchronousImport);
            AssetDatabase.ImportAsset("Assets/Game/Audio/Tieng_Thua_Game.mp3", ImportAssetOptions.ForceSynchronousImport);
            AssetDatabase.ImportAsset("Assets/Game/Audio/Nhac_nen_3.mp3", ImportAssetOptions.ForceSynchronousImport);
            AssetDatabase.ImportAsset("Assets/Game/Audio/Nhac_nen_4.mp3", ImportAssetOptions.ForceSynchronousImport);
            AssetDatabase.ImportAsset("Assets/Game/Audio/Nhac_nen_5.mp3", ImportAssetOptions.ForceSynchronousImport);

            AudioClip bgm1 = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Game/Audio/Nhac_nen.mp3");
            AudioClip bgm2 = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Game/Audio/Nhac_nen_2.mp3");
            AudioClip bgm3 = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Game/Audio/Nhac_nen_3.mp3");
            AudioClip bgm4 = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Game/Audio/Nhac_nen_4.mp3");
            AudioClip bgm5 = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Game/Audio/Nhac_nen_5.mp3");
            AudioClip foul = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Game/Audio/Tieng_That_Vong.mp3");
            AudioClip rackWin = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Game/Audio/Tieng_Vo_Tay_1.mp3");
            AudioClip rackLose = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Game/Audio/Tieng_Thua_Game.mp3");
            AudioClip timerTick = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Game/Audio/Tieng_Dong_Ho.mp3");
            AudioClip matchWin = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Game/Audio/Tieng_Win.mp3");
            AudioClip matchLose = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Game/Audio/Tieng_Thua.mp3");

            foreach (string path in libPaths)
            {
                var lib = AssetDatabase.LoadAssetAtPath<Game.Billiards.Audio.AudioLibrary>(path);
                if (lib == null) continue;

                SerializedObject so = new SerializedObject(lib);
                bool changed = false;
                changed |= AssignClipProp(so, "backgroundMusicClip", bgm1);
                changed |= AssignClipProp(so, "backgroundMusicClip2", bgm2);
                changed |= AssignClipProp(so, "backgroundMusicClip3", bgm3);
                changed |= AssignClipProp(so, "backgroundMusicClip4", bgm4);
                changed |= AssignClipProp(so, "backgroundMusicClip5", bgm5);
                changed |= AssignClipProp(so, "foulClip", foul);
                changed |= AssignClipProp(so, "rackWinClip", rackWin);
                changed |= AssignClipProp(so, "rackLoseClip", rackLose);
                changed |= AssignClipProp(so, "timerTickClip", timerTick);
                changed |= AssignClipProp(so, "matchWinClip", matchWin);
                changed |= AssignClipProp(so, "matchLoseClip", matchLose);

                if (changed)
                {
                    so.ApplyModifiedPropertiesWithoutUndo();
                    EditorUtility.SetDirty(lib);
                }
            }
        }

        private static bool AssignClipProp(SerializedObject so, string propName, AudioClip clip)
        {
            if (clip == null) return false;
            SerializedProperty prop = so.FindProperty(propName);
            if (prop != null && prop.objectReferenceValue != clip)
            {
                prop.objectReferenceValue = clip;
                return true;
            }
            return false;
        }

        [MenuItem("Tools/Game/Build Windows Standalone Player (x64)")]
        public static void BuildWindowsStandalone()
        {
            BuildToCustomPath(BuildOutputFolder);
        }

        [MenuItem("Tools/Game/Build Defense Demo (Bao Ve Do An)")]
        public static void BuildDefenseDemo()
        {
            BuildDefenseDemoToPath(DefenseBuildOutputFolder);
        }

        public static void BuildDefenseDemoToPath(string outputDirectory)
        {
            const string settingsPath = "Assets/Photon/PhotonUnityNetworking/Resources/PhotonServerSettings.asset";
            var photonSettings = AssetDatabase.LoadAssetAtPath<Photon.Pun.ServerSettings>(settingsPath);
            if (photonSettings == null || photonSettings.AppSettings == null)
            {
                Debug.LogError("[BuildScript] Không tìm thấy PhotonServerSettings.asset để chuyển AppId Bảo Vệ!");
                return;
            }

            string origRealtime = photonSettings.AppSettings.AppIdRealtime;
            string origVoice = photonSettings.AppSettings.AppIdVoice;
            try
            {
                photonSettings.AppSettings.AppIdRealtime = DefenseAppIdRealtime;
                photonSettings.AppSettings.AppIdVoice = DefenseAppIdVoice;
                EditorUtility.SetDirty(photonSettings);
                AssetDatabase.SaveAssets();
                AssetDatabase.ImportAsset(settingsPath, ImportAssetOptions.ForceSynchronousImport);
                Debug.Log($"<color=yellow>[BuildScript] Đã chuyển tạm sang AppId Bảo Vệ Đồ Án (PUN={DefenseAppIdRealtime}, Voice={DefenseAppIdVoice}) -> Build vào: {outputDirectory}</color>");

                BuildToCustomPath(outputDirectory);
            }
            finally
            {
                // BuildPipeline.BuildPlayer gọi Resources.UnloadUnusedAssets() nên phải nạp lại asset trước khi khôi phục
                var reloaded = AssetDatabase.LoadAssetAtPath<Photon.Pun.ServerSettings>(settingsPath);
                if (reloaded != null && reloaded.AppSettings != null)
                {
                    reloaded.AppSettings.AppIdRealtime = origRealtime;
                    reloaded.AppSettings.AppIdVoice = origVoice;
                    EditorUtility.SetDirty(reloaded);
                    AssetDatabase.SaveAssets();
                    AssetDatabase.ImportAsset(settingsPath, ImportAssetOptions.ForceSynchronousImport);
                    Debug.Log($"<color=green>[BuildScript] Đã khôi phục PhotonServerSettings.asset về cặp AppId Public (itch.io): PUN={origRealtime}, Voice={origVoice}</color>");
                }
            }
        }

        public static void BuildToCustomPath(string outputDirectory)
        {
            Debug.Log($"<color=cyan>====== BẮT ĐẦU XÂY DỰNG BẢN WINDOWS STANDALONE 64-BIT VÀO: {outputDirectory} ======</color>");

            string statusFilePath = Path.Combine(outputDirectory, "build_status.txt");
            string localStatusPath = Path.Combine(Directory.GetCurrentDirectory(), "Temp", "build_status.txt");
            Action<string> writeStatus = (msg) =>
            {
                try { File.WriteAllText(statusFilePath, msg); } catch { }
                try { File.WriteAllText(localStatusPath, msg); } catch { }
            };

            try
            {
                if (!Directory.Exists(outputDirectory))
                {
                    Directory.CreateDirectory(outputDirectory);
                    Debug.Log($"[BuildScript] Đã tạo thư mục xuất bản: {outputDirectory}");
                }

                string fullExecutablePath = Path.Combine(outputDirectory, ExecutableName);

                // Đóng các tiến trình game đang chạy (nếu có) để tránh khóa file khi build
                try
                {
                    string[] procNames = { "Game_Bida_3D", "Co_Thu_Dai_Chien", "Cue_Clash_3D" };
                    foreach (string pName in procNames)
                    {
                        var runningProcs = System.Diagnostics.Process.GetProcessesByName(pName);
                        if (runningProcs != null && runningProcs.Length > 0)
                        {
                            foreach (var proc in runningProcs)
                            {
                                try
                                {
                                    proc.Kill();
                                    proc.WaitForExit(3000);
                                }
                                catch { }
                            }
                            System.Threading.Thread.Sleep(500);
                        }
                    }
                }
                catch { }

                // Dọn file exe và thư mục _Data của các tên cũ (Game_Bida_3D, Co_Thu_Dai_Chien) nếu còn tồn tại
                try
                {
                    string[] legacyNames = { "Game_Bida_3D", "Co_Thu_Dai_Chien" };
                    foreach (string legacy in legacyNames)
                    {
                        string oldExe = Path.Combine(outputDirectory, legacy + ".exe");
                        if (File.Exists(oldExe)) File.Delete(oldExe);
                        string oldData = Path.Combine(outputDirectory, legacy + "_Data");
                        if (Directory.Exists(oldData)) Directory.Delete(oldData, true);
                    }
                }
                catch { }

                // Xóa file exe cũ nếu có để đảm bảo Unity tạo file mới với timestamp cập nhật chính xác
                if (File.Exists(fullExecutablePath))
                {
                    try
                    {
                        File.Delete(fullExecutablePath);
                    }
                    catch (Exception delEx)
                    {
                        writeStatus("FAILED: Cannot delete locked exe: " + delEx.Message);
                        return;
                    }
                }

                // Kiểm tra danh sách scene
                string projectRoot = Path.GetDirectoryName(Application.dataPath);
                foreach (var scenePath in Scenes)
                {
                    if (!File.Exists(Path.Combine(projectRoot, scenePath)))
                    {
                        string err = $"Thiếu scene bắt buộc: {scenePath}";
                        Debug.LogError($"[BuildScript] {err}");
                        writeStatus("FAILED: " + err);
                        return;
                    }
                }

                // Đảm bảo cấu hình PhotonServerSettings luôn có AppIdRealtime và AppIdVoice hợp lệ trước khi đóng gói
                var photonSettings = AssetDatabase.LoadAssetAtPath<Photon.Pun.ServerSettings>("Assets/Photon/PhotonUnityNetworking/Resources/PhotonServerSettings.asset");
                if (photonSettings == null || photonSettings.AppSettings == null || string.IsNullOrWhiteSpace(photonSettings.AppSettings.AppIdRealtime))
                {
                    string err = "PhotonServerSettings.asset bị thiếu AppIdRealtime! Hủy build để tránh lỗi kết nối Online.";
                    Debug.LogError($"[BuildScript] {err}");
                    writeStatus("FAILED: " + err);
                    return;
                }
                if (string.IsNullOrWhiteSpace(photonSettings.AppSettings.AppIdVoice))
                {
                    string err = "PhotonServerSettings.asset bị thiếu AppIdVoice! Hủy build để tránh lỗi Mic/Loa Photon Voice 2.";
                    Debug.LogError($"[BuildScript] {err}");
                    writeStatus("FAILED: " + err);
                    return;
                }

                ConfigureScriptingBackendForSecurity();

                // Nếu chuyển đổi giữa Mono <-> IL2CPP, dọn sạch thư mục build cũ để Unity không báo lỗi lẫn backend
                try
                {
                    bool isIl2CppNow = PlayerSettings.GetScriptingBackend(BuildTargetGroup.Standalone) == ScriptingImplementation.IL2CPP;
                    string monoDir = Path.Combine(outputDirectory, "MonoBleedingEdge");
                    string il2cppDll = Path.Combine(outputDirectory, "GameAssembly.dll");
                    string dataDir = Path.Combine(outputDirectory, $"{ExecutableName}_Data");
                    if ((isIl2CppNow && Directory.Exists(monoDir)) || (!isIl2CppNow && File.Exists(il2cppDll)))
                    {
                        if (Directory.Exists(monoDir)) Directory.Delete(monoDir, true);
                        if (File.Exists(il2cppDll)) File.Delete(il2cppDll);
                        if (Directory.Exists(dataDir)) Directory.Delete(dataDir, true);
                        Debug.Log("[BuildScript] Đã dọn sạch dữ liệu backend cũ trước khi chuyển sang " + (isIl2CppNow ? "IL2CPP" : "Mono") + ".");
                    }
                }
                catch (Exception cleanEx)
                {
                    Debug.LogWarning("[BuildScript] Cảnh báo khi dọn backend cũ: " + cleanEx.Message);
                }

                BuildPlayerOptions buildPlayerOptions = new BuildPlayerOptions
                {
                    scenes = Scenes,
                    locationPathName = fullExecutablePath,
                    target = BuildTarget.StandaloneWindows64,
                    options = BuildOptions.CompressWithLz4HC
                };

                var capturedLogs = new System.Collections.Generic.List<string>();
                Application.LogCallback logHandler = (condition, stackTrace, type) =>
                {
                    if (type == LogType.Error || type == LogType.Exception || type == LogType.Warning)
                    {
                        capturedLogs.Add($"[{type}] {condition}");
                    }
                };

                Debug.Log($"[BuildScript] Đang đóng gói {Scenes.Length} scene vào {fullExecutablePath}...");
                writeStatus("BUILDING...");

                Application.logMessageReceived += logHandler;
                BuildReport report;
                try
                {
                    report = BuildPipeline.BuildPlayer(buildPlayerOptions);
                }
                finally
                {
                    Application.logMessageReceived -= logHandler;
                }
                BuildSummary summary = report.summary;

                if (summary.result == BuildResult.Succeeded)
                {
                    // Dọn thư mục BurstDebugInformation_DoNotShip, tệp thừa và xóa build_status.txt trong thư mục phát hành để sẵn sàng nén gửi người chơi
                    try
                    {
                        CleanBurstDebugDirs(outputDirectory);
                        if (File.Exists(statusFilePath)) File.Delete(statusFilePath);
                    }
                    catch { }

                    string info = $"SUCCESS: File={fullExecutablePath}, Size={summary.totalSize / (1024 * 1024):F2}MB, Duration={summary.totalTime.TotalSeconds:F1}s";
                    Debug.Log($"<color=green>✓ XÂY DỰNG THÀNH CÔNG! {info}</color>");
                    try { File.WriteAllText(localStatusPath, info); } catch { }
                }
                else
                {
                    var sb = new System.Text.StringBuilder();
                    sb.Append($"FAILED ({summary.result}): Errors={summary.totalErrors}, Warnings={summary.totalWarnings}, isPlaying={Application.isPlaying}/{EditorApplication.isPlaying}");
                    foreach (var cl in capturedLogs)
                    {
                        sb.Append(" || ").Append(cl);
                    }
                    if (report.steps != null)
                    {
                        foreach (var step in report.steps)
                        {
                            if (step.messages != null)
                            {
                                foreach (var msg in step.messages)
                                {
                                    if (msg.type == LogType.Error || msg.type == LogType.Exception || msg.type == LogType.Warning)
                                    {
                                        sb.Append(" | ").Append(msg.content);
                                    }
                                }
                            }
                        }
                    }
                    string err = sb.ToString();
                    Debug.LogError($"<color=red>✗ XÂY DỰNG THẤT BẠI! {err}</color>");
                    writeStatus(err);
                }
            }
            catch (Exception ex)
            {
                Debug.LogException(ex);
                writeStatus("EXCEPTION: " + ex.Message);
            }
        }
    }
}
#endif
