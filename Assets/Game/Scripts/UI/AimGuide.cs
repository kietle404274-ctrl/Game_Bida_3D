using System;
using System.Collections.Generic;
using UnityEngine;
using Game.Billiards.Core;
using Game.Billiards.Input;
using Game.Billiards.Match;
using Game.Billiards.Physics;
using CameraDirector = Game.Billiards.Camera.CameraDirector;

namespace Game.Billiards.UI
{
    /// <summary>
    /// Thước ngắm: khi người chơi đang ngắm, vẽ đường đi của bi cái tới điểm va chạm đầu tiên,
    /// vòng tròn bi cái tại điểm chạm, hướng bi mục tiêu bị đánh đi và hướng bi cái lệch sau va chạm.
    /// Bật/tắt qua GameSession.AimGuideEnabled (cài đặt trước trận ở Lobby).
    /// </summary>
    public class AimGuide : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private BallManager ballManager;
        [SerializeField] private CameraDirector cameraDirector;
        [SerializeField] private PlayerInputController inputController;

        [Header("Style")]
        [SerializeField] private float lineWidth = 0.0068f;
        [SerializeField] private float maxDistance = 6f;
        [SerializeField] private float targetLineLength = 0.35f;
        [SerializeField] private float deflectLineLength = 0.28f;

        private LineRenderer pathLine;
        private LineRenderer ringLine;
        private LineRenderer targetLine;
        private LineRenderer deflectLine;

        // Lớp viền tối chống chìm (Dual-Layer Contrast Underlay) nằm ngay dưới 4 tia chính
        private LineRenderer pathOutline;
        private LineRenderer ringOutline;
        private LineRenderer targetOutline;
        private LineRenderer deflectOutline;

        private Material unifiedAimMat;
        private Material outlineMat;
        private TableTheme appliedTheme = (TableTheme)(-1);

        private const int RingSegments = 40;
        private const float OutlineWidthMultiplier = 1.95f;
        private const float OutlineYOffset = -0.0005f;
        private readonly RaycastHit[] sphereCastHits = new RaycastHit[24];

        // ---- Móc cho chế độ Tuyệt Kỹ ----
        /// <summary>Mắt Thần Tiên Tri: hiện đường bật 5 băng và kéo dài đường bi mục tiêu (bật cả khi tắt thước ngắm).</summary>
        public static bool OracleActive;
        /// <summary>Cú Đánh Siêu Thanh: kéo dài +65% đường dự đoán sau va chạm và hướng bật băng.</summary>
        public static bool OverdriveActive;
        /// <summary>Khoảng cách từ tâm bi cái tới tâm bi chạm ảo (Ghost Ball) để đồng bộ chiều dài Mũi Tên Neon Rỗng Siêu Thanh (Phiên Bản 1).</summary>
        public static float OverdriveHitDistance = 0.45f;
        /// <summary>Bi mục tiêu đang bị ngắm trúng khi bật Cú Đánh Siêu Thanh (để dựng Quầng Lửa Bốc Cao quanh bi mục tiêu như Phiên Bản 1).</summary>
        public static BallController OverdriveTargetBall { get; private set; }
        /// <summary>Tọa độ điểm chạm ảo (Ghost Ball) hiện tại khi bật Cú Đánh Siêu Thanh.</summary>
        public static Vector3 OverdriveGhostPos { get; private set; }
        private bool overdriveStyleApplied;
        /// <summary>Phanh Từ Trường: ẩn tia lệch bi cái và hiển thị Thước Ngắm Khóa Điểm Dừng (Double-Octagon Brake Lock Reticle).</summary>
        public static bool MagneticAnchorActive;
        /// <summary>Xung Kích Nổ Khuôn (#09): hiển thị Vòm Nổ Dự Đoán Tổ Ong Lục Giác 3D bán kính 38cm &amp; Mũi Tên Phản Lực Hất Văng (>>>).</summary>
        public static bool ShockwaveNovaActive;
        private bool shockwaveStyleApplied;
        /// <summary>Bi Cái Bóng Ma (#05 - U Minh Linh Hồn): hiển thị Tia Ngắm Linh Hồn Xanh Ngọc + 2 Vòng Xoáy Xuyên Thấu Tím-Xanh &amp; Mũi Tên Kép (>>>).</summary>
        public static bool PhantomCueActive;
        private bool phantomStyleApplied;
        /// <summary>Màn Sương Ảo Ảnh: ẩn hoàn toàn thước ngắm của người chơi tại máy này.</summary>
        public static bool ForceHidden;
        /// <summary>Bi Cái Bóng Ma: các bi bi cái sẽ đi xuyên qua (thước ngắm bỏ qua).</summary>
        public static Func<BallController, bool> IgnoreBallPredicate;

        // ---- Thông số Telemetry thời gian thực của Mắt Thần Tiên Tri cho HUD ----
        public static int OracleTargetBallNumber;
        public static int OracleTotalBounces;
        public static bool OracleTargetPocketed;

        // ---- Cụm LineRenderer cho Phanh Từ Trường (Double-Octagon Brake Lock Reticle) ----
        private LineRenderer brakeOctOuter;
        private LineRenderer brakeOctInner;
        private LineRenderer[] brakeClamps;
        private LineRenderer brakeCrossH;
        private LineRenderer brakeCrossV;
        private LineRenderer brakeTargetArrow;
        private Material brakeGlowMat;

        public void Initialize(BallManager bMgr, CameraDirector camDir, PlayerInputController inputCtrl)
        {
            ballManager = bMgr;
            cameraDirector = camDir;
            inputController = inputCtrl;
        }

        private void Awake()
        {
            TableTheme initialTheme = TableThemeApplier.ResolveActiveMatchTableTheme();
            Color aimColor = TableThemeApplier.GetAimGuideColorForTheme(initialTheme);
            Color shadowColor = new Color(0.03f, 0.04f, 0.07f, 0.78f);

            unifiedAimMat = CreateMaterial(aimColor);
            outlineMat = CreateMaterial(shadowColor);

            float outlineWidth = lineWidth * OutlineWidthMultiplier;
            pathOutline = CreateLine("AimGuide_Path_Outline", outlineMat, shadowColor, outlineWidth, 2, false, -1);
            ringOutline = CreateLine("AimGuide_Ring_Outline", outlineMat, shadowColor, outlineWidth, RingSegments, true, -1);
            targetOutline = CreateLine("AimGuide_TargetDir_Outline", outlineMat, shadowColor, outlineWidth, 2, false, -1);
            deflectOutline = CreateLine("AimGuide_CueDeflect_Outline", outlineMat, shadowColor, outlineWidth, 2, false, -1);

            pathLine = CreateLine("AimGuide_Path", unifiedAimMat, aimColor, lineWidth, 2, false, 1);
            ringLine = CreateLine("AimGuide_Ring", unifiedAimMat, aimColor, lineWidth, RingSegments, true, 1);
            targetLine = CreateLine("AimGuide_TargetDir", unifiedAimMat, aimColor, lineWidth, 2, false, 1);
            deflectLine = CreateLine("AimGuide_CueDeflect", unifiedAimMat, aimColor, lineWidth, 2, false, 1);

            appliedTheme = initialTheme;
            SetAllVisible(false);
        }

        private void OnDestroy()
        {
            if (unifiedAimMat != null) Destroy(unifiedAimMat);
            if (outlineMat != null) Destroy(outlineMat);
            if (brakeGlowMat != null) Destroy(brakeGlowMat);
            if (novaLineMat != null) Destroy(novaLineMat);
            if (phantomLineMat != null) Destroy(phantomLineMat);
            if (phantomMistBeamMat != null) Destroy(phantomMistBeamMat);
            if (oracleTintMat != null) Destroy(oracleTintMat);
            if (oracleGlowMat != null) Destroy(oracleGlowMat);
            if (oracleGlowTex != null) Destroy(oracleGlowTex);
        }

        private void OnDisable()
        {
            SetAllVisible(false);
        }

        private Material CreateMaterial(Color color)
        {
            Shader shader = Shader.Find("HDRP/Unlit");
            if (shader == null) shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader == null) shader = Shader.Find("Sprites/Default");
            if (shader == null) shader = Shader.Find("Unlit/Color");

            var mat = new Material(shader);
            ApplyColorToMaterial(mat, color);
            if (mat.HasProperty("_CullMode")) mat.SetFloat("_CullMode", 0f);
            if (mat.HasProperty("_Cull")) mat.SetFloat("_Cull", 0f);
            return mat;
        }

        private static void ApplyColorToMaterial(Material mat, Color color)
        {
            if (mat == null) return;
            if (mat.HasProperty("_UnlitColor")) mat.SetColor("_UnlitColor", color);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);
            if (mat.HasProperty("_EmissiveColor"))
            {
                // Chỉ phát sáng nhẹ cho tia chính (alpha == 1), tắt phát sáng cho lớp viền tối
                float emissiveMul = color.a >= 0.95f ? 1.6f : 0f;
                mat.SetColor("_EmissiveColor", color * emissiveMul);
            }
        }

        private void SyncThemePaletteIfNeeded()
        {
            if (overdriveStyleApplied != OverdriveActive)
            {
                overdriveStyleApplied = OverdriveActive;
                if (OverdriveActive)
                {
                    // Bảng màu Cú Đánh Siêu Thanh — Phiên Bản 1 (Lốc Xoáy Lửa Vàng-Cam #FF9818 & Mũi Tên Neon Rỗng #FFE066)
                    ApplyColorToMaterial(unifiedAimMat, Color.white);
                    ApplyColorToMaterial(outlineMat, new Color(1.0f, 0.42f, 0.04f, 0.88f));

                    SetLineVertexColor(pathLine, new Color(1.0f, 0.96f, 0.78f, 1f));
                    SetLineVertexColor(pathOutline, new Color(1.0f, 0.45f, 0.06f, 0.86f));

                    SetLineVertexColor(ringLine, new Color(1.0f, 0.88f, 0.36f, 1f));
                    SetLineVertexColor(ringOutline, new Color(1.0f, 0.42f, 0.04f, 0.90f));

                    SetLineVertexColor(targetLine, new Color(1.0f, 0.90f, 0.38f, 1f));
                    SetLineVertexColor(targetOutline, new Color(1.0f, 0.40f, 0.04f, 0.88f));

                    SetLineVertexColor(deflectLine, new Color(1.0f, 0.78f, 0.28f, 0.95f));
                    SetLineVertexColor(deflectOutline, new Color(0.95f, 0.36f, 0.04f, 0.78f));
                    return;
                }
                else
                {
                    Color shadowColor = new Color(0.03f, 0.04f, 0.07f, 0.78f);
                    ApplyColorToMaterial(outlineMat, shadowColor);
                    SetLineVertexColor(pathOutline, shadowColor);
                    SetLineVertexColor(ringOutline, shadowColor);
                    SetLineVertexColor(targetOutline, shadowColor);
                    SetLineVertexColor(deflectOutline, shadowColor);
                    appliedTheme = (TableTheme)(-1);
                }
            }

            if (OverdriveActive) return;

            if (shockwaveStyleApplied != ShockwaveNovaActive)
            {
                shockwaveStyleApplied = ShockwaveNovaActive;
                if (ShockwaveNovaActive)
                {
                    // Bảng màu Khoa Học Viễn Tưởng — Pháo Ion Quỹ Đạo (Ion Cyan #00D8FF + Cam Chiến Thuật #FF6B00 + Lõi Bạch Kim)
                    ApplyColorToMaterial(unifiedAimMat, Color.white);
                    ApplyColorToMaterial(outlineMat, new Color(0.0f, 0.85f, 1.0f, 0.88f));

                    SetLineVertexColor(pathLine, new Color(0.96f, 0.99f, 1.0f, 1f));
                    SetLineVertexColor(pathOutline, new Color(0.0f, 0.84f, 1.0f, 0.88f));

                    SetLineVertexColor(ringLine, new Color(0.35f, 0.96f, 1.0f, 1f));
                    SetLineVertexColor(ringOutline, new Color(1.0f, 0.42f, 0.0f, 0.92f));

                    SetLineVertexColor(targetLine, new Color(1.0f, 0.82f, 0.28f, 1f));
                    SetLineVertexColor(targetOutline, new Color(1.0f, 0.42f, 0.0f, 0.88f));

                    SetLineVertexColor(deflectLine, new Color(0.52f, 0.96f, 1.0f, 0.95f));
                    SetLineVertexColor(deflectOutline, new Color(0.0f, 0.72f, 1.0f, 0.78f));
                    return;
                }
                else
                {
                    Color shadowColor = new Color(0.03f, 0.04f, 0.07f, 0.78f);
                    ApplyColorToMaterial(outlineMat, shadowColor);
                    SetLineVertexColor(pathOutline, shadowColor);
                    SetLineVertexColor(ringOutline, shadowColor);
                    SetLineVertexColor(targetOutline, shadowColor);
                    SetLineVertexColor(deflectOutline, shadowColor);
                    appliedTheme = (TableTheme)(-1);
                }
            }

            if (ShockwaveNovaActive) return;

            if (phantomStyleApplied != PhantomCueActive)
            {
                phantomStyleApplied = PhantomCueActive;
                if (PhantomCueActive)
                {
                    // Bảng màu U Minh Linh Hồn (Spectral Wraith — Phương Án 1: Ectoplasm Mint #40FFD0 + Ghostly Ice Blue #66CCFF + Phantom Violet #A86BFF)
                    ApplyColorToMaterial(unifiedAimMat, Color.white);
                    ApplyColorToMaterial(outlineMat, new Color(0.25f, 1.0f, 0.82f, 0.90f));

                    SetLineVertexColor(pathLine, new Color(0.90f, 1.0f, 0.97f, 1f));
                    SetLineVertexColor(pathOutline, new Color(0.25f, 1.0f, 0.82f, 0.90f));

                    SetLineVertexColor(ringLine, new Color(0.35f, 1.0f, 0.85f, 1f));
                    SetLineVertexColor(ringOutline, new Color(0.68f, 0.42f, 1.0f, 0.88f));

                    SetLineVertexColor(targetLine, new Color(0.40f, 1.0f, 0.85f, 1f));
                    SetLineVertexColor(targetOutline, new Color(0.20f, 0.85f, 0.72f, 0.85f));

                    SetLineVertexColor(deflectLine, new Color(0.48f, 0.92f, 1.0f, 0.94f));
                    SetLineVertexColor(deflectOutline, new Color(0.55f, 0.38f, 0.96f, 0.80f));
                    return;
                }
                else
                {
                    Color shadowColor = new Color(0.03f, 0.04f, 0.07f, 0.78f);
                    ApplyColorToMaterial(outlineMat, shadowColor);
                    SetLineVertexColor(pathOutline, shadowColor);
                    SetLineVertexColor(ringOutline, shadowColor);
                    SetLineVertexColor(targetOutline, shadowColor);
                    SetLineVertexColor(deflectOutline, shadowColor);
                    appliedTheme = (TableTheme)(-1);
                }
            }

            if (PhantomCueActive) return;

            TableTheme activeTheme = TableThemeApplier.ResolveActiveMatchTableTheme();
            if (activeTheme == appliedTheme) return;

            appliedTheme = activeTheme;
            Color aimColor = TableThemeApplier.GetAimGuideColorForTheme(activeTheme);
            ApplyColorToMaterial(unifiedAimMat, aimColor);
            SetLineVertexColor(pathLine, aimColor);
            SetLineVertexColor(ringLine, aimColor);
            SetLineVertexColor(targetLine, aimColor);
            SetLineVertexColor(deflectLine, aimColor);
        }

        private static void SetLineVertexColor(LineRenderer lr, Color color)
        {
            if (lr == null) return;
            lr.startColor = color;
            lr.endColor = color;
        }

        private LineRenderer CreateLine(string lineName, Material mat, Color vertexColor, float width, int positions, bool loop, int sortingOrder)
        {
            var go = new GameObject(lineName);
            go.transform.SetParent(transform, false);
            var lr = go.AddComponent<LineRenderer>();
            lr.sharedMaterial = mat;
            lr.useWorldSpace = true;
            lr.loop = loop;
            lr.positionCount = positions;
            lr.startWidth = width;
            lr.endWidth = width;
            lr.startColor = vertexColor;
            lr.endColor = vertexColor;
            lr.sortingOrder = sortingOrder;
            lr.numCapVertices = 2;
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lr.receiveShadows = false;
            lr.alignment = LineAlignment.View;
            return lr;
        }

        private void SetAllVisible(bool visible)
        {
            if (pathLine != null) pathLine.enabled = visible;
            if (ringLine != null) ringLine.enabled = visible;
            if (targetLine != null) targetLine.enabled = visible;
            if (deflectLine != null) deflectLine.enabled = visible;

            if (pathOutline != null) pathOutline.enabled = visible;
            if (ringOutline != null) ringOutline.enabled = visible;
            if (targetOutline != null) targetOutline.enabled = visible;
            if (deflectOutline != null) deflectOutline.enabled = visible;
            if (!visible)
            {
                OverdriveTargetBall = null;
                DisableOracleLines();
                DisableBrakeLockReticle();
                DisableShockwaveNovaPreview();
                DisablePhantomWraithPreview();
            }
        }

        private static void SetSegmentWithOutline(LineRenderer mainLine, LineRenderer outlineLine, Vector3 p0, Vector3 p1, float drawY)
        {
            mainLine.positionCount = 2;
            mainLine.SetPosition(0, Flat(p0, drawY));
            mainLine.SetPosition(1, Flat(p1, drawY));
            mainLine.enabled = true;

            if (outlineLine != null)
            {
                float outY = drawY + OutlineYOffset;
                outlineLine.positionCount = 2;
                outlineLine.SetPosition(0, Flat(p0, outY));
                outlineLine.SetPosition(1, Flat(p1, outY));
                outlineLine.enabled = true;
            }
        }

        private static void DisableLineWithOutline(LineRenderer mainLine, LineRenderer outlineLine)
        {
            if (mainLine != null) mainLine.enabled = false;
            if (outlineLine != null) outlineLine.enabled = false;
        }

        private bool ShouldShow()
        {
            // Mắt Thần Tiên Tri (OracleActive) nhìn xuyên qua Màn Sương Ảo Ảnh (ForceHidden)
            if (ForceHidden && !OracleActive) return false;
            bool aimEnabled = GameSession.IsSkillModeMatch || GameSession.AimGuideEnabled;
            if (!aimEnabled && !OracleActive) return false;
            if (ballManager == null || cameraDirector == null || inputController == null) return false;
            if (!inputController.IsAimingAllowed) return false;
            if (HudModalState.IsModalOpen) return false;

            var cueBall = ballManager.CueBall;
            return cueBall != null && !cueBall.IsPocketed && cueBall.gameObject.activeInHierarchy;
        }

        // Cập nhật sau cùng trong frame để bám đúng hướng ngắm và vị trí bi hiện tại
        private void LateUpdate()
        {
            if (!ShouldShow())
            {
                SetAllVisible(false);
                return;
            }

            SyncThemePaletteIfNeeded();

            var cueBall = ballManager.CueBall;
            float radius = (ballManager.PhysicsConfig != null) ? ballManager.PhysicsConfig.BallRadius : 0.02855f;

            Vector3 origin = cueBall.transform.position;
            Vector3 dir = cameraDirector.AimDirection;
            dir.y = 0f;
            if (dir.sqrMagnitude < 0.0001f)
            {
                SetAllVisible(false);
                return;
            }
            dir.Normalize();

            // Đường vẽ nằm sát mặt nỉ (thấp hơn tâm bi) để trông như vạch kẻ trên bàn
            float drawY = origin.y - radius + 0.003f;

            // Cú nhảy bi: bi bay qua mọi vật cản, nên chỉ vẽ đường bay và vòng tròn tại điểm chạm nỉ dự kiến (giới hạn trong lòng bàn)
            var elevation = CueElevationSelector.Instance;
            if (elevation != null && ballManager.PhysicsConfig != null &&
                CueElevationSelector.PredictJump(ballManager.PhysicsConfig, elevation.CurrentAngleDeg,
                    inputController.CurrentPower01, inputController.CueContact01, out float jumpHeight, out float jumpRange))
            {
                Vector3 landing = ClampRayEndToTable(origin, dir, jumpRange, radius);
                SetSegmentWithOutline(pathLine, pathOutline, origin, landing, drawY);
                DrawRing(landing, radius, drawY);
                DisableLineWithOutline(targetLine, targetOutline);
                DisableLineWithOutline(deflectLine, deflectOutline);
                DisableOracleLines();
                DisableBrakeLockReticle();
                DisableShockwaveNovaPreview();
                DisablePhantomWraithPreview();
                return;
            }

            // Mắt Thần Tiên Tri: vẽ toàn bộ chuỗi bật băng (tối đa 5 băng) của bi cái và bi mục tiêu
            if (OracleActive)
            {
                DisableBrakeLockReticle();
                DisableShockwaveNovaPreview();
                DisablePhantomWraithPreview();
                DrawOracle(origin, dir, radius, cueBall, drawY);
                return;
            }
            DisableOracleLines();

            float hitDistance = maxDistance;
            BallController targetBall = null;
            Vector3 hitNormal = Vector3.zero;
            bool isPocketFacing = false;
            bool hitSomething = FindFirstHit(origin, dir, radius, cueBall, out hitDistance, out targetBall, out hitNormal, out isPocketFacing);
            if (!hitSomething)
            {
                Vector3 clampedMiss = ClampRayEndToTable(origin, dir, maxDistance, radius);
                hitDistance = Vector3.Distance(new Vector3(origin.x, 0f, origin.z), new Vector3(clampedMiss.x, 0f, clampedMiss.z));
            }
            OverdriveHitDistance = hitDistance;
            Vector3 ghost = origin + dir * hitDistance;
            OverdriveGhostPos = ghost;
            OverdriveTargetBall = OverdriveActive ? targetBall : null;

            // 1. Đường đi của bi cái:
            // Khi bật Cú Đánh Siêu Thanh (OverdriveActive = true), ẩn hoàn toàn đường kẻ thẳng ở giữa (pathLine/pathOutline)
            // để chỉ hiển thị 3 Mũi Tên Neon Rỗng Viền Kép (> > >) rời nhau trên thảm nỉ giống hệt 100% ảnh mẫu Phiên Bản 1!
            if (OverdriveActive)
            {
                DisableLineWithOutline(pathLine, pathOutline);
            }
            else
            {
                SetSegmentWithOutline(pathLine, pathOutline, origin, ghost, drawY);
            }

            if (!hitSomething)
            {
                DisableLineWithOutline(ringLine, ringOutline);
                DisableLineWithOutline(targetLine, targetOutline);
                DisableLineWithOutline(deflectLine, deflectOutline);
                DisableOracleLines();
                DisableBrakeLockReticle();
                DisableShockwaveNovaPreview();
                DisablePhantomWraithPreview();
                return;
            }

            // 2. Vòng tròn bi cái tại điểm va chạm (ẩn vòng tròn trắng mặc định nếu đã có Quầng Lửa Bi Mục Tiêu của Overdrive Phiên Bản 1)
            if (OverdriveActive && targetBall != null)
            {
                DisableLineWithOutline(ringLine, ringOutline);
            }
            else
            {
                DrawRing(ghost, radius, drawY);
            }

            if (ShockwaveNovaActive)
            {
                DrawShockwaveNovaPreview(origin, ghost, dir, cueBall, targetBall, radius, drawY);
            }
            else
            {
                DisableShockwaveNovaPreview();
            }

            if (PhantomCueActive)
            {
                DrawPhantomWraithPreview(origin, ghost, dir, cueBall, targetBall, radius, drawY);
            }
            else
            {
                DisablePhantomWraithPreview();
            }

            if (targetBall != null)
            {
                // 3. Hướng bi mục tiêu bị đánh đi: từ tâm bi cái (tại điểm chạm) qua tâm bi mục tiêu (giới hạn tại băng/lỗ bàn)
                float lengthScale = OverdriveActive ? 1.65f : 1f;
                Vector3 targetCenter = targetBall.transform.position;
                Vector3 targetDir = new Vector3(targetCenter.x - ghost.x, 0f, targetCenter.z - ghost.z);
                if (targetDir.sqrMagnitude > 0.000001f)
                {
                    targetDir.Normalize();
                    Vector3 targetEnd = ClampRayEndToTable(targetCenter, targetDir, targetLineLength * lengthScale, radius);
                    SetSegmentWithOutline(targetLine, targetOutline, targetCenter, targetEnd, drawY);

                    if (MagneticAnchorActive && !Game.Billiards.Skills.SkillMatchController.AnchorManualBrakeMode)
                    {
                        // Phanh Từ Trường: bi cái dừng đứng ngay tại điểm chạm -> tắt hoàn toàn tia lệch bi cái
                        // và hiển thị Thước Ngắm Khóa Điểm Dừng (Double-Octagon Brake Lock Reticle + 4 ngàm kẹp bạc + mũi tên hướng bi mục tiêu)
                        DisableLineWithOutline(deflectLine, deflectOutline);
                        DrawBrakeLockReticle(ghost, targetCenter, targetEnd, targetDir, radius, drawY);
                    }
                    else
                    {
                        DisableBrakeLockReticle();
                        // 4. Hướng bi cái lệch sau va chạm (tiếp tuyến, vuông góc hướng bi mục tiêu, giới hạn trong lòng bàn)
                        Vector3 tangent = dir - targetDir * Vector3.Dot(dir, targetDir);
                        float mag = tangent.magnitude;
                        if (mag > 0.05f)
                        {
                            tangent /= mag;
                            float len = deflectLineLength * lengthScale * Mathf.Clamp01(mag);
                            Vector3 deflectEnd = ClampRayEndToTable(ghost, tangent, len, radius);
                            SetSegmentWithOutline(deflectLine, deflectOutline, ghost, deflectEnd, drawY);
                        }
                        else
                        {
                            DisableLineWithOutline(deflectLine, deflectOutline);
                        }
                    }
                }
                else
                {
                    DisableLineWithOutline(targetLine, targetOutline);
                    DisableLineWithOutline(deflectLine, deflectOutline);
                    DisableBrakeLockReticle();
                }
            }
            else
            {
                DisableBrakeLockReticle();
                // Chạm băng (A-băng / Kick shot): giải chính xác hướng bật băng theo mô hình xung lực vật lý thực tế
                // (có xét tốc độ chạm, độ cao mũi băng CushionNoseHeight, ma sát Coulomb tại băng và xoáy ép-phê / cu-lê / trô)
                DisableLineWithOutline(targetLine, targetOutline);
                Vector3 n = new Vector3(hitNormal.x, 0f, hitNormal.z);
                if (n.sqrMagnitude > 0.0001f)
                {
                    n.Normalize();
                    Vector3 bounceDir = BallController.PredictCushionBounceDirection(
                        ballManager.PhysicsConfig,
                        dir,
                        hitDistance,
                        inputController.CurrentPower01,
                        inputController.CueContact01,
                        n,
                        isPocketFacing);
                    float cushionRayLen = Mathf.Max(deflectLineLength + 0.25f, 0.55f) * (OverdriveActive ? 1.65f : 1f);
                    Vector3 bounceEnd = ClampRayEndToTable(ghost, bounceDir, cushionRayLen, radius);
                    SetSegmentWithOutline(deflectLine, deflectOutline, ghost, bounceEnd, drawY);
                }
                else
                {
                    DisableLineWithOutline(deflectLine, deflectOutline);
                }
            }
        }

        /// <summary>
        /// Giới hạn độ dài tia dự đoán (bi mục tiêu, tia lệch tiếp tuyến, tia bật băng) không bao giờ vượt ra ngoài thành băng hoặc miệng lỗ.
        /// </summary>
        private Vector3 ClampRayEndToTable(Vector3 start, Vector3 dir, float desiredLen, float radius)
        {
            if (desiredLen <= 0.001f) return start;
            float maxLen = desiredLen;

            // 1. Kiểm tra va chạm với thành băng / má lỗ bằng SphereCastNonAlloc (Zero-GC)
            int hitCount = UnityEngine.Physics.SphereCastNonAlloc(start, radius * 0.92f, dir, sphereCastHits, maxLen,
                ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < hitCount; i++)
            {
                var h = sphereCastHits[i];
                if (h.collider == null || h.distance <= 0.002f || h.distance >= maxLen) continue;
                if (h.collider.GetComponentInParent<BallController>() != null) continue;
                if (!BallController.TryResolveCushionPlanarNormal(h.collider, h.normal, out Vector3 planarNormal, out _))
                    continue;
                if (Vector3.Dot(dir, planarNormal) >= -0.02f)
                    continue;
                maxLen = h.distance;
            }

            // 2. Kẹp cứng theo hình chữ nhật biên lòng bàn (phòng trường hợp tia đi thẳng vào họng lỗ không vướng mũi băng)
            float minX = TableWrapper.FootCushionX - radius * 0.25f;
            float maxX = TableWrapper.HeadCushionX + radius * 0.25f;
            float minZ = -TableWrapper.CushionHalfWidth - radius * 0.25f;
            float maxZ = TableWrapper.CushionHalfWidth + radius * 0.25f;

            if (Mathf.Abs(dir.x) > 0.0001f)
            {
                float tx = dir.x > 0f ? (maxX - start.x) / dir.x : (minX - start.x) / dir.x;
                if (tx >= 0f && tx < maxLen) maxLen = tx;
            }
            if (Mathf.Abs(dir.z) > 0.0001f)
            {
                float tz = dir.z > 0f ? (maxZ - start.z) / dir.z : (minZ - start.z) / dir.z;
                if (tz >= 0f && tz < maxLen) maxLen = tz;
            }

            return start + dir * Mathf.Max(0f, maxLen);
        }

        // =====================================================================
        // Phanh Từ Trường (#06): Thước Ngắm Khóa Điểm Dừng (Double-Octagon Brake Lock Reticle)
        // =====================================================================

        private void EnsureBrakeLockLines()
        {
            if (brakeOctOuter != null) return;
            Shader s = Shader.Find("Sprites/Default");
            if (s == null) s = Shader.Find("Unlit/Color");
            brakeGlowMat = new Material(s);
            if (brakeGlowMat.HasProperty("_Color")) brakeGlowMat.SetColor("_Color", Color.white);

            Color crimsonOuter = new Color(1f, 0.16f, 0.34f, 0.96f);
            Color crimsonInner = new Color(1f, 0.36f, 0.52f, 0.88f);
            Color silverClamp = new Color(0.90f, 0.96f, 1f, 0.98f);

            brakeOctOuter = CreateLine("AimGuide_BrakeOctOuter", brakeGlowMat, crimsonOuter, lineWidth * 1.15f, 8, true, 3);
            brakeOctInner = CreateLine("AimGuide_BrakeOctInner", brakeGlowMat, crimsonInner, lineWidth * 0.85f, 8, true, 3);

            brakeClamps = new LineRenderer[4];
            for (int i = 0; i < 4; i++)
            {
                brakeClamps[i] = CreateLine("AimGuide_BrakeClamp_" + i, brakeGlowMat, silverClamp, lineWidth * 1.35f, 4, false, 4);
            }

            brakeCrossH = CreateLine("AimGuide_BrakeCrossH", brakeGlowMat, crimsonOuter, lineWidth * 0.85f, 2, false, 4);
            brakeCrossV = CreateLine("AimGuide_BrakeCrossV", brakeGlowMat, crimsonOuter, lineWidth * 0.85f, 2, false, 4);
            brakeTargetArrow = CreateLine("AimGuide_BrakeTargetArrow", brakeGlowMat, silverClamp, lineWidth * 1.15f, 3, false, 4);
            DisableBrakeLockReticle();
        }

        private void DisableBrakeLockReticle()
        {
            if (brakeOctOuter == null) return;
            brakeOctOuter.enabled = false;
            if (brakeOctInner != null) brakeOctInner.enabled = false;
            if (brakeClamps != null)
            {
                for (int i = 0; i < brakeClamps.Length; i++)
                    if (brakeClamps[i] != null) brakeClamps[i].enabled = false;
            }
            if (brakeCrossH != null) brakeCrossH.enabled = false;
            if (brakeCrossV != null) brakeCrossV.enabled = false;
            if (brakeTargetArrow != null) brakeTargetArrow.enabled = false;
        }

        private void DrawBrakeLockReticle(Vector3 ghostPos, Vector3 targetCenter, Vector3 targetEnd, Vector3 targetDir, float radius, float drawY)
        {
            EnsureBrakeLockLines();
            float y = drawY + 0.0008f;
            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * 8.5f);

            // Vẽ Bát Giác Đỏ Crimson Kép (Double Octagon STOP Reticle) bao quanh vị trí khóa điểm dừng (ghostPos)
            float rOuter = radius * Mathf.Lerp(1.38f, 1.48f, pulse);
            float rInner = radius * 1.14f;
            for (int i = 0; i < 8; i++)
            {
                float a = (i * 45f + 22.5f) * Mathf.Deg2Rad;
                float c = Mathf.Cos(a);
                float s = Mathf.Sin(a);
                brakeOctOuter.SetPosition(i, new Vector3(ghostPos.x + c * rOuter, y, ghostPos.z + s * rOuter));
                brakeOctInner.SetPosition(i, new Vector3(ghostPos.x + c * rInner, y, ghostPos.z + s * rInner));
            }
            Color crimOut = Color.Lerp(new Color(1f, 0.14f, 0.30f, 0.95f), new Color(1f, 0.42f, 0.56f, 1f), pulse);
            SetLineVertexColor(brakeOctOuter, crimOut);
            brakeOctOuter.enabled = true;
            brakeOctInner.enabled = true;

            // Vẽ 4 Ngàm Kẹp Thủy Lực Bạc-Titanium [ ] ở 4 góc 0° / 90° / 180° / 270°
            float clampDist = radius * Mathf.Lerp(1.62f, 1.48f, pulse);
            float bracketHalfSpan = radius * 0.44f;
            float bracketHook = radius * 0.22f;
            for (int i = 0; i < 4; i++)
            {
                float ang = (i * 90f) * Mathf.Deg2Rad;
                Vector3 radial = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang));
                Vector3 tang = new Vector3(-radial.z, 0f, radial.x);
                Vector3 mid = ghostPos + radial * clampDist;
                Vector3 c1 = mid - tang * bracketHalfSpan;
                Vector3 c2 = mid + tang * bracketHalfSpan;
                Vector3 h1 = c1 - radial * bracketHook;
                Vector3 h2 = c2 - radial * bracketHook;
                var lr = brakeClamps[i];
                lr.positionCount = 4;
                lr.SetPosition(0, new Vector3(h1.x, y + 0.0004f, h1.z));
                lr.SetPosition(1, new Vector3(c1.x, y + 0.0004f, c1.z));
                lr.SetPosition(2, new Vector3(c2.x, y + 0.0004f, c2.z));
                lr.SetPosition(3, new Vector3(h2.x, y + 0.0004f, h2.z));
                lr.enabled = true;
            }

            // Tâm chữ thập (+) chính giữa điểm dừng
            float crossR = radius * 0.52f;
            brakeCrossH.SetPosition(0, new Vector3(ghostPos.x - crossR, y, ghostPos.z));
            brakeCrossH.SetPosition(1, new Vector3(ghostPos.x + crossR, y, ghostPos.z));
            brakeCrossH.enabled = true;

            brakeCrossV.SetPosition(0, new Vector3(ghostPos.x, y, ghostPos.z - crossR));
            brakeCrossV.SetPosition(1, new Vector3(ghostPos.x, y, ghostPos.z + crossR));
            brakeCrossV.enabled = true;

            // Mũi tên hướng đi của bi mục tiêu (--->)
            Vector3 perp = new Vector3(-targetDir.z, 0f, targetDir.x);
            float arrowLen = radius * 0.72f;
            float arrowWing = radius * 0.45f;
            Vector3 w1 = targetEnd - targetDir * arrowLen + perp * arrowWing;
            Vector3 w2 = targetEnd - targetDir * arrowLen - perp * arrowWing;
            brakeTargetArrow.SetPosition(0, new Vector3(w1.x, y, w1.z));
            brakeTargetArrow.SetPosition(1, new Vector3(targetEnd.x, y, targetEnd.z));
            brakeTargetArrow.SetPosition(2, new Vector3(w2.x, y, w2.z));
            brakeTargetArrow.enabled = true;
        }

        // =====================================================================
        // Xung Kích Nổ Khuôn (#09): Vòm Nổ Dự Đoán Tổ Ong Lục Giác 3D Bán Kính 38cm & Mũi Tên Phản Lực Hất Văng (>>>)
        // (Khớp 100% Hình 2: Sci-Fi Orbital Ion Aiming Line & 38cm Geodesic Preview Dome)
        // =====================================================================

        private const float NovaPreviewRadius = 0.38f;
        private const float NovaPreviewDomeHeightScale = 0.56f;
        private const int NovaAimChevronPool = 4;
        private const int MaxNovaTargetLocks = 15;
        private const int ChevronsPerTargetBall = 3;

        private Material novaLineMat;
        private GameObject novaPreviewRoot;
        private GameObject novaReticleQuad;
        private MeshRenderer novaReticleMr;
        private MaterialPropertyBlock novaReticleProps;

        private GameObject novaDomeGroup;
        private MeshRenderer novaDomeMeshMr;
        private MaterialPropertyBlock novaDomeProps;
        private Transform novaScanRingA;
        private Transform novaScanRingB;
        private LineRenderer novaOrbitalBeamGlow;
        private LineRenderer novaOrbitalBeamCore;
        private LineRenderer novaApexLensRing;

        private LineRenderer[] novaAimChevrons;
        private LineRenderer[] novaBallLockRings;
        private LineRenderer[] novaBallVectorLines;
        private LineRenderer[,] novaBallKnockChevrons;
        private LineRenderer novaEightWarnTri;
        private LineRenderer novaEightWarnExclaim;
        private LineRenderer novaEightWarnDot;

        private void EnsureShockwaveNovaPreview()
        {
            if (novaPreviewRoot != null) return;

            Shader s = Shader.Find("Sprites/Default");
            if (s == null) s = Shader.Find("Unlit/Color");
            novaLineMat = new Material(s);
            if (novaLineMat.HasProperty("_Color")) novaLineMat.SetColor("_Color", Color.white);

            Color ionCyan = new Color(0.00f, 0.86f, 1.00f, 0.92f);
            Color hazardOrange = new Color(1.00f, 0.42f, 0.00f, 0.94f);
            Color whitePlatinum = new Color(0.95f, 0.99f, 1.00f, 0.98f);

            novaPreviewRoot = new GameObject("AimGuide_ShockwaveNova3D_Root");
            novaPreviewRoot.transform.SetParent(transform, false);

            // 1. Đĩa Khóa Quỹ Đạo 38cm trên mặt nỉ (sn_orbital_reticle_38cm.png: có vạch chia 360° + nhãn độ + 4 cung Cam Chiến Thuật)
            novaReticleQuad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            novaReticleQuad.name = "AimGuide_NovaOrbitalReticle38cm";
            var rqCol = novaReticleQuad.GetComponent<Collider>();
            if (rqCol != null) Destroy(rqCol);
            novaReticleQuad.transform.SetParent(novaPreviewRoot.transform, false);
            float reticleQuadScale = (NovaPreviewRadius / 0.82f) * 2f; // R_ring(0.82) = 0.38m
            novaReticleQuad.transform.localScale = new Vector3(reticleQuadScale, reticleQuadScale, 1f);
            novaReticleMr = novaReticleQuad.GetComponent<MeshRenderer>();
            if (novaReticleMr != null)
            {
                novaReticleMr.sharedMaterial = Game.Billiards.Skills.SkillFx.GetSciFiOrbitalReticleMaterial();
                novaReticleMr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                novaReticleMr.receiveShadows = false;
                novaReticleMr.sortingOrder = 2;
            }

            // 2. Vòm Nổ Dự Đoán Tổ Ong Lục Giác 3D (Geodesic Hexagonal Preview Dome R = 0.38m)
            novaDomeGroup = new GameObject("AimGuide_NovaGeodesicDome3D");
            novaDomeGroup.transform.SetParent(novaPreviewRoot.transform, false);
            novaDomeGroup.transform.localScale = new Vector3(NovaPreviewRadius, NovaPreviewRadius, NovaPreviewRadius);

            var domeMeshGo = Game.Billiards.Skills.SkillFx.BuildSciFiGeodesicDomeMesh(
                "NovaPreviewHexMesh", novaDomeGroup.transform, 1f, NovaPreviewDomeHeightScale, 28, 10, false);
            novaDomeMeshMr = domeMeshGo.GetComponent<MeshRenderer>();
            if (novaDomeMeshMr != null) novaDomeMeshMr.sortingOrder = 4;

            Game.Billiards.Skills.SkillFx.BuildSciFiGeodesicWireframeOverlay(
                "NovaPreviewHexWireframe", novaDomeGroup.transform, 1.003f, NovaPreviewDomeHeightScale,
                new Color(0.0f, 0.86f, 1.0f, 0.72f),
                new Color(1.0f, 0.44f, 0.02f, 0.86f),
                new Color(0.94f, 0.99f, 1.0f, 0.88f));

            // 2 Vòng Sóng Quét Radar Ngang (Horizontal Radar Scan Rings) trượt dọc vòm 3D
            var srA = Game.Billiards.Skills.SkillFx.NewCircle("NovaDomeScanRingA", novaDomeGroup.transform, whitePlatinum, 1f, 0.0042f, 48);
            novaScanRingA = srA.transform;
            var srB = Game.Billiards.Skills.SkillFx.NewCircle("NovaDomeScanRingB", novaDomeGroup.transform, hazardOrange, 1f, 0.0048f, 48);
            novaScanRingB = srB.transform;

            // Tia Laser Định Vị Quỹ Đạo thẳng đứng từ bầu trời xuyên qua đỉnh vòm xuống tâm Bi Ảo (Ghost Ball)
            novaOrbitalBeamGlow = CreateLine("AimGuide_NovaOrbitalBeamGlow", novaLineMat, new Color(0f, 0.86f, 1f, 0.38f), lineWidth * 3.4f, 2, false, 5);
            novaOrbitalBeamCore = CreateLine("AimGuide_NovaOrbitalBeamCore", novaLineMat, whitePlatinum, lineWidth * 0.95f, 2, false, 6);
            novaApexLensRing = CreateLine("AimGuide_NovaApexLensRing", novaLineMat, hazardOrange, lineWidth * 0.90f, 24, true, 6);

            // 3. Các mũi tên xung năng lượng (>>>) chạy dọc đường ngắm vào tâm Bi Ảo
            novaAimChevrons = new LineRenderer[NovaAimChevronPool];
            for (int i = 0; i < NovaAimChevronPool; i++)
            {
                novaAimChevrons[i] = CreateLine("AimGuide_NovaAimChevron_" + i, novaLineMat, ionCyan, lineWidth * 0.95f, 3, false, 4);
            }

            // 4. Khung khóa mục tiêu & Mũi tên phản lực 3 tầng (>>>) cho từng viên bi nằm trong bán kính 38cm
            novaBallLockRings = new LineRenderer[MaxNovaTargetLocks];
            novaBallVectorLines = new LineRenderer[MaxNovaTargetLocks];
            novaBallKnockChevrons = new LineRenderer[MaxNovaTargetLocks, ChevronsPerTargetBall];
            for (int i = 0; i < MaxNovaTargetLocks; i++)
            {
                novaBallLockRings[i] = CreateLine("AimGuide_NovaBallLock_" + i, novaLineMat, hazardOrange, lineWidth * 0.92f, 8, true, 5);
                novaBallVectorLines[i] = CreateLine("AimGuide_NovaBallVec_" + i, novaLineMat, hazardOrange, lineWidth * 0.85f, 2, false, 5);
                for (int c = 0; c < ChevronsPerTargetBall; c++)
                {
                    novaBallKnockChevrons[i, c] = CreateLine($"AimGuide_NovaBallKnock_{i}_{c}", novaLineMat, whitePlatinum, lineWidth * 1.05f, 3, false, 6);
                }
            }

            // 5. Biểu tượng Tam Giác Cảnh Báo Đỏ (!) lơ lửng trên đầu Bi Số 8 nếu Bi 8 nằm trong vùng nổ 38cm
            Color crimsonDanger = new Color(1.0f, 0.16f, 0.28f, 0.98f);
            novaEightWarnTri = CreateLine("AimGuide_Nova8BallWarnTri", novaLineMat, crimsonDanger, lineWidth * 1.15f, 3, true, 7);
            novaEightWarnExclaim = CreateLine("AimGuide_Nova8BallWarnBar", novaLineMat, Color.white, lineWidth * 1.10f, 2, false, 8);
            novaEightWarnDot = CreateLine("AimGuide_Nova8BallWarnDot", novaLineMat, Color.white, lineWidth * 1.20f, 4, true, 8);

            DisableShockwaveNovaPreview();
        }

        private void DisableShockwaveNovaPreview()
        {
            if (novaPreviewRoot == null) return;
            if (novaPreviewRoot.activeSelf) novaPreviewRoot.SetActive(false);
            if (novaOrbitalBeamGlow != null) novaOrbitalBeamGlow.enabled = false;
            if (novaOrbitalBeamCore != null) novaOrbitalBeamCore.enabled = false;
            if (novaApexLensRing != null) novaApexLensRing.enabled = false;
            if (novaAimChevrons != null)
            {
                for (int i = 0; i < novaAimChevrons.Length; i++)
                    if (novaAimChevrons[i] != null) novaAimChevrons[i].enabled = false;
            }
            if (novaBallLockRings != null)
            {
                for (int i = 0; i < MaxNovaTargetLocks; i++)
                {
                    if (novaBallLockRings[i] != null) novaBallLockRings[i].enabled = false;
                    if (novaBallVectorLines[i] != null) novaBallVectorLines[i].enabled = false;
                    for (int c = 0; c < ChevronsPerTargetBall; c++)
                        if (novaBallKnockChevrons[i, c] != null) novaBallKnockChevrons[i, c].enabled = false;
                }
            }
            if (novaEightWarnTri != null) novaEightWarnTri.enabled = false;
            if (novaEightWarnExclaim != null) novaEightWarnExclaim.enabled = false;
            if (novaEightWarnDot != null) novaEightWarnDot.enabled = false;
        }

        private void DrawShockwaveNovaPreview(Vector3 origin, Vector3 ghostPos, Vector3 aimDir, BallController cueBall, BallController primaryTarget, float ballRadius, float drawY)
        {
            EnsureShockwaveNovaPreview();
            if (!novaPreviewRoot.activeSelf) novaPreviewRoot.SetActive(true);

            float t = Time.time;
            float pulse = 0.5f + 0.5f * Mathf.Sin(t * 6.5f);
            float baseClothY = drawY + 0.0005f;

            // 1. Cập nhật Đĩa Khóa Quỹ Đạo 38cm trên mặt nỉ
            if (novaReticleQuad != null)
            {
                novaReticleQuad.transform.position = new Vector3(ghostPos.x, baseClothY, ghostPos.z);
                novaReticleQuad.transform.rotation = Quaternion.Euler(90f, t * 14f, 0f);
                if (novaReticleMr != null)
                {
                    if (novaReticleProps == null) novaReticleProps = new MaterialPropertyBlock();
                    novaReticleMr.GetPropertyBlock(novaReticleProps);
                    float retAlpha = Mathf.Lerp(0.84f, 0.98f, pulse);
                    novaReticleProps.SetColor("_Color", new Color(1f, 1f, 1f, retAlpha));
                    novaReticleMr.SetPropertyBlock(novaReticleProps);
                }
            }

            // 2. Cập nhật Vòm Nổ Dự Đoán Tổ Ong Lục Giác 3D (R = 0.38m) + 2 Vòng Quét Radar
            if (novaDomeGroup != null)
            {
                novaDomeGroup.transform.position = new Vector3(ghostPos.x, baseClothY + 0.0006f, ghostPos.z);
                novaDomeGroup.transform.rotation = Quaternion.Euler(0f, -t * 18f, 0f);
                if (novaDomeMeshMr != null)
                {
                    if (novaDomeProps == null) novaDomeProps = new MaterialPropertyBlock();
                    novaDomeMeshMr.GetPropertyBlock(novaDomeProps);
                    float domeAlpha = Mathf.Lerp(0.66f, 0.86f, pulse);
                    novaDomeProps.SetColor("_Color", new Color(1f, 1f, 1f, domeAlpha));
                    novaDomeMeshMr.SetPropertyBlock(novaDomeProps);
                }

                if (novaScanRingA != null)
                {
                    float sweepA = (t * 0.65f) % 1f;
                    float latA = Mathf.Lerp(0.84f, 0.08f, sweepA) * Mathf.PI * 0.5f;
                    float rLatA = Mathf.Cos(latA);
                    float yLatA = Mathf.Sin(latA) * NovaPreviewDomeHeightScale;
                    novaScanRingA.localPosition = new Vector3(0f, yLatA, 0f);
                    novaScanRingA.localScale = new Vector3(rLatA, rLatA, 1f);
                }
                if (novaScanRingB != null)
                {
                    float sweepB = (t * 0.65f + 0.5f) % 1f;
                    float latB = Mathf.Lerp(0.84f, 0.08f, sweepB) * Mathf.PI * 0.5f;
                    float rLatB = Mathf.Cos(latB);
                    float yLatB = Mathf.Sin(latB) * NovaPreviewDomeHeightScale;
                    novaScanRingB.localPosition = new Vector3(0f, yLatB, 0f);
                    novaScanRingB.localScale = new Vector3(rLatB, rLatB, 1f);
                }
            }

            // Tia Laser Định Vị Quỹ Đạo thẳng đứng từ đỉnh vòm xuống tâm Bi Ảo (Ghost Ball)
            float domeApexY = baseClothY + NovaPreviewRadius * NovaPreviewDomeHeightScale;
            float beamTopY = domeApexY + 0.14f;
            if (novaOrbitalBeamGlow != null)
            {
                novaOrbitalBeamGlow.positionCount = 2;
                novaOrbitalBeamGlow.SetPosition(0, new Vector3(ghostPos.x, baseClothY + 0.002f, ghostPos.z));
                novaOrbitalBeamGlow.SetPosition(1, new Vector3(ghostPos.x, beamTopY, ghostPos.z));
                novaOrbitalBeamGlow.enabled = true;
            }
            if (novaOrbitalBeamCore != null)
            {
                novaOrbitalBeamCore.positionCount = 2;
                novaOrbitalBeamCore.SetPosition(0, new Vector3(ghostPos.x, baseClothY + 0.002f, ghostPos.z));
                novaOrbitalBeamCore.SetPosition(1, new Vector3(ghostPos.x, beamTopY, ghostPos.z));
                novaOrbitalBeamCore.enabled = true;
            }
            if (novaApexLensRing != null)
            {
                DrawCircle(novaApexLensRing, null, ghostPos, 0.036f + 0.004f * pulse, domeApexY);
            }

            // 3. Mũi tên năng lượng (>>>) chạy dọc đường ngắm vào tâm Bi Ảo
            float aimLen = Vector3.Distance(new Vector3(origin.x, 0f, origin.z), new Vector3(ghostPos.x, 0f, ghostPos.z));
            Vector3 aimPerp = new Vector3(-aimDir.z, 0f, aimDir.x);
            float chevWing = ballRadius * 0.42f;
            float aimScroll = (t * 1.85f) % 1f;
            for (int i = 0; i < NovaAimChevronPool; i++)
            {
                var lr = novaAimChevrons[i];
                if (lr == null) continue;
                if (aimLen < 0.12f)
                {
                    lr.enabled = false;
                    continue;
                }
                float u = ((i + aimScroll) / NovaAimChevronPool) % 1f;
                float d = Mathf.Lerp(0.05f, Mathf.Max(0.06f, aimLen - 0.045f), u);
                Vector3 pos = origin + aimDir * d;
                Vector3 p0 = pos - aimDir * (chevWing * 0.85f) + aimPerp * chevWing;
                Vector3 p1 = pos + aimDir * (chevWing * 0.45f);
                Vector3 p2 = pos - aimDir * (chevWing * 0.85f) - aimPerp * chevWing;
                float cAlpha = Mathf.Sin(u * Mathf.PI) * 0.92f;
                Color cCol = Color.Lerp(new Color(0f, 0.86f, 1f, cAlpha), new Color(1f, 0.98f, 1f, cAlpha), 0.45f);
                SetLineVertexColor(lr, cCol);
                lr.positionCount = 3;
                lr.SetPosition(0, new Vector3(p0.x, drawY + 0.0012f, p0.z));
                lr.SetPosition(1, new Vector3(p1.x, drawY + 0.0012f, p1.z));
                lr.SetPosition(2, new Vector3(p2.x, drawY + 0.0012f, p2.z));
                lr.enabled = true;
            }

            // 4. Quét tất cả bi mục tiêu nằm trong bán kính nổ 38cm (NovaPreviewRadius = 0.38m) quanh Ghost Ball
            int lockCount = 0;
            bool eightBallInDanger = false;
            Vector3 eightBallPos = Vector3.zero;
            var allBalls = ballManager != null ? ballManager.AllBalls : null;

            if (allBalls != null)
            {
                for (int i = 0; i < allBalls.Length && lockCount < MaxNovaTargetLocks; i++)
                {
                    var b = allBalls[i];
                    if (b == null || b == cueBall || b.IsPocketed || !b.gameObject.activeInHierarchy) continue;

                    Vector3 bPos = b.transform.position;
                    Vector3 dVec = new Vector3(bPos.x - ghostPos.x, 0f, bPos.z - ghostPos.z);
                    float dist = dVec.magnitude;
                    bool isPrimary = (b == primaryTarget);
                    if (!isPrimary && (dist > NovaPreviewRadius || dist < 0.001f)) continue;

                    Vector3 knockDir = dist > 0.0001f ? (dVec / dist) : aimDir;
                    Vector3 knockPerp = new Vector3(-knockDir.z, 0f, knockDir.x);
                    float normStrength = isPrimary ? 1f : Mathf.Clamp01(1f - dist / NovaPreviewRadius);
                    bool isEight = b.IsEightBall;

                    Color lockCol;
                    Color chevronCol;
                    if (isEight)
                    {
                        eightBallInDanger = true;
                        eightBallPos = bPos;
                        float dangerFlash = 0.5f + 0.5f * Mathf.Sin(t * 16f);
                        lockCol = Color.Lerp(new Color(1f, 0.10f, 0.22f, 0.98f), new Color(1f, 0.45f, 0.15f, 1f), dangerFlash);
                        chevronCol = Color.Lerp(new Color(1f, 0.18f, 0.28f, 1f), Color.white, 0.35f * dangerFlash);
                    }
                    else if (isPrimary)
                    {
                        lockCol = new Color(1.0f, 0.52f, 0.05f, 0.96f);
                        chevronCol = new Color(1.0f, 0.86f, 0.32f, 0.98f);
                    }
                    else
                    {
                        lockCol = Color.Lerp(new Color(0.0f, 0.84f, 1.0f, 0.88f), new Color(1.0f, 0.48f, 0.04f, 0.95f), normStrength * 0.65f);
                        chevronCol = Color.Lerp(new Color(0.35f, 0.96f, 1.0f, 0.95f), new Color(1.0f, 0.65f, 0.15f, 0.98f), normStrength);
                    }

                    // Vòng bát giác khóa mục tiêu dưới chân bi
                    var ringLr = novaBallLockRings[lockCount];
                    float lockR = ballRadius * (isEight ? Mathf.Lerp(1.28f, 1.44f, pulse) : 1.24f);
                    float lockY = drawY + 0.0014f;
                    SetLineVertexColor(ringLr, lockCol);
                    ringLr.positionCount = 8;
                    for (int k = 0; k < 8; k++)
                    {
                        float a = (k * 45f + 22.5f + t * (isEight ? -90f : 40f)) * Mathf.Deg2Rad;
                        ringLr.SetPosition(k, new Vector3(bPos.x + Mathf.Cos(a) * lockR, lockY, bPos.z + Mathf.Sin(a) * lockR));
                    }
                    ringLr.enabled = true;

                    // Tia vector hướng văng & 3 mũi tên phản lực (>>>)
                    float vecLen = Mathf.Lerp(0.095f, 0.225f, Mathf.Pow(normStrength, 0.72f));
                    Vector3 vecStart = bPos + knockDir * (ballRadius * 1.18f);
                    Vector3 vecEnd = ClampRayEndToTable(vecStart, knockDir, vecLen, ballRadius * 0.5f);
                    float actualVecLen = Vector3.Distance(new Vector3(vecStart.x, 0f, vecStart.z), new Vector3(vecEnd.x, 0f, vecEnd.z));

                    var vecLr = novaBallVectorLines[lockCount];
                    SetLineVertexColor(vecLr, new Color(lockCol.r, lockCol.g, lockCol.b, 0.78f));
                    vecLr.positionCount = 2;
                    vecLr.SetPosition(0, new Vector3(vecStart.x, lockY, vecStart.z));
                    vecLr.SetPosition(1, new Vector3(vecEnd.x, lockY, vecEnd.z));
                    vecLr.enabled = actualVecLen > 0.02f;

                    float wSize = ballRadius * 0.38f;
                    float scroll = (t * 2.4f) % 1f;
                    for (int c = 0; c < ChevronsPerTargetBall; c++)
                    {
                        var cLr = novaBallKnockChevrons[lockCount, c];
                        if (actualVecLen < 0.035f)
                        {
                            cLr.enabled = false;
                            continue;
                        }
                        float u = ((c + scroll) / ChevronsPerTargetBall) % 1f;
                        Vector3 cPos = vecStart + knockDir * (actualVecLen * Mathf.Lerp(0.18f, 0.96f, u));
                        Vector3 cp0 = cPos - knockDir * (wSize * 0.80f) + knockPerp * wSize;
                        Vector3 cp1 = cPos + knockDir * (wSize * 0.45f);
                        Vector3 cp2 = cPos - knockDir * (wSize * 0.80f) - knockPerp * wSize;
                        float alphaC = Mathf.Lerp(0.45f, 1.0f, Mathf.Sin(u * Mathf.PI));
                        SetLineVertexColor(cLr, new Color(chevronCol.r, chevronCol.g, chevronCol.b, alphaC));
                        cLr.positionCount = 3;
                        cLr.SetPosition(0, new Vector3(cp0.x, lockY + 0.0005f, cp0.z));
                        cLr.SetPosition(1, new Vector3(cp1.x, lockY + 0.0005f, cp1.z));
                        cLr.SetPosition(2, new Vector3(cp2.x, lockY + 0.0005f, cp2.z));
                        cLr.enabled = true;
                    }

                    lockCount++;
                }
            }

            for (int i = lockCount; i < MaxNovaTargetLocks; i++)
            {
                if (novaBallLockRings[i] != null) novaBallLockRings[i].enabled = false;
                if (novaBallVectorLines[i] != null) novaBallVectorLines[i].enabled = false;
                for (int c = 0; c < ChevronsPerTargetBall; c++)
                    if (novaBallKnockChevrons[i, c] != null) novaBallKnockChevrons[i, c].enabled = false;
            }

            // 5. Hiển thị Tam Giác Cảnh Báo Đỏ (!) lơ lửng trên Bi Số 8 nếu Bi 8 nằm trong vùng nổ 38cm
            if (eightBallInDanger && novaEightWarnTri != null)
            {
                Vector3 camRight = Vector3.right;
                var cam = UnityEngine.Camera.main;
                if (cam != null)
                {
                    camRight = cam.transform.right;
                    camRight.y = 0f;
                    if (camRight.sqrMagnitude > 0.001f) camRight.Normalize();
                    else camRight = Vector3.right;
                }
                float bobY = drawY + ballRadius * 2.4f + 0.028f + 0.005f * Mathf.Sin(t * 10f);
                Vector3 triCenter = new Vector3(eightBallPos.x, bobY, eightBallPos.z);
                float triH = 0.032f;
                float triHalfW = 0.020f;

                novaEightWarnTri.positionCount = 3;
                novaEightWarnTri.SetPosition(0, triCenter + Vector3.up * (triH * 0.62f));
                novaEightWarnTri.SetPosition(1, triCenter - Vector3.up * (triH * 0.38f) + camRight * triHalfW);
                novaEightWarnTri.SetPosition(2, triCenter - Vector3.up * (triH * 0.38f) - camRight * triHalfW);
                novaEightWarnTri.enabled = true;

                novaEightWarnExclaim.positionCount = 2;
                novaEightWarnExclaim.SetPosition(0, triCenter + Vector3.up * (triH * 0.26f));
                novaEightWarnExclaim.SetPosition(1, triCenter - Vector3.up * (triH * 0.08f));
                novaEightWarnExclaim.enabled = true;

                float dotR = 0.0025f;
                Vector3 dotC = triCenter - Vector3.up * (triH * 0.22f);
                novaEightWarnDot.positionCount = 4;
                novaEightWarnDot.SetPosition(0, dotC + Vector3.up * dotR);
                novaEightWarnDot.SetPosition(1, dotC + camRight * dotR);
                novaEightWarnDot.SetPosition(2, dotC - Vector3.up * dotR);
                novaEightWarnDot.SetPosition(3, dotC - camRight * dotR);
                novaEightWarnDot.enabled = true;
            }
            else
            {
                if (novaEightWarnTri != null) novaEightWarnTri.enabled = false;
                if (novaEightWarnExclaim != null) novaEightWarnExclaim.enabled = false;
                if (novaEightWarnDot != null) novaEightWarnDot.enabled = false;
            }
        }

        // =====================================================================
        // Bi Cái Bóng Ma (#05): Tia Ngắm U Minh Linh Hồn & 2 Vòng Xoáy Xuyên Thấu Tím-Xanh + Mũi Tên Kép (>>>)
        // (Khớp 100% Panel 1: 1. SPECTRAL WRAITH - U MINH LINH HỒN)
        // =====================================================================

        private const int PhantomVortexCount = 2;
        private const int PhantomChevronCount = 6; // 3 cụm x 2 mũi tên kép (>>)
        private Material phantomLineMat;
        private Material phantomMistBeamMat;
        private GameObject phantomPreviewRoot;
        private LineRenderer phantomMistAuraBeam;
        private LineRenderer phantomMistNeonBeam;
        private Transform[] phantomVortexQuads;
        private LineRenderer[] phantomVortexInnerRings;
        private LineRenderer[] phantomChevrons;
        private LineRenderer phantomTargetHaloRing;
        private LineRenderer phantomTargetInnerRing;

        private void EnsurePhantomWraithPreview()
        {
            if (phantomPreviewRoot != null) return;

            Shader s = Shader.Find("Sprites/Default");
            if (s == null) s = Shader.Find("Unlit/Color");
            phantomLineMat = new Material(s);
            if (phantomLineMat.HasProperty("_Color")) phantomLineMat.SetColor("_Color", Color.white);

            if (oracleGlowTex == null) oracleGlowTex = CreateOracleGlowTexture();
            phantomMistBeamMat = new Material(s)
            {
                mainTexture = oracleGlowTex
            };
            if (phantomMistBeamMat.HasProperty("_Color")) phantomMistBeamMat.SetColor("_Color", Color.white);

            Color ectoMint = new Color(0.25f, 1.00f, 0.82f, 1f);      // #40FFD0
            Color ghostIce = new Color(0.45f, 0.88f, 1.00f, 1f);      // #73E0FF
            Color phantomViolet = new Color(0.72f, 0.46f, 1.00f, 1f); // #B875FF
            Color whiteSpirit = new Color(0.92f, 1.00f, 0.98f, 1f);

            phantomPreviewRoot = new GameObject("AimGuide_PhantomWraith3D_Root");
            phantomPreviewRoot.transform.SetParent(transform, false);

            // 1. Hào quang khói linh hồn xanh ngọc dọc tia ngắm (2 lớp Glow mềm)
            phantomMistAuraBeam = CreateLine("AimGuide_PhantomMistAura", phantomMistBeamMat, new Color(ectoMint.r, ectoMint.g, ectoMint.b, 0.42f), lineWidth * 5.8f, 2, false, 0);
            phantomMistAuraBeam.transform.SetParent(phantomPreviewRoot.transform, false);
            phantomMistAuraBeam.textureMode = LineTextureMode.Stretch;
            phantomMistAuraBeam.numCapVertices = 4;

            phantomMistNeonBeam = CreateLine("AimGuide_PhantomMistNeon", phantomMistBeamMat, new Color(ghostIce.r, ghostIce.g, ghostIce.b, 0.72f), lineWidth * 2.6f, 2, false, 1);
            phantomMistNeonBeam.transform.SetParent(phantomPreviewRoot.transform, false);
            phantomMistNeonBeam.textureMode = LineTextureMode.Stretch;
            phantomMistNeonBeam.numCapVertices = 4;

            // 2. Hai Vòng Xoáy Xuyên Thấu Linh Hồn Tím-Xanh (pc_spectral_vortex_ring.png) nằm trên hành lang tia ngắm
            phantomVortexQuads = new Transform[PhantomVortexCount];
            phantomVortexInnerRings = new LineRenderer[PhantomVortexCount];
            Material vortexMat = Game.Billiards.Skills.SkillFx.GetPhantomSpectralVortexMaterial();

            for (int i = 0; i < PhantomVortexCount; i++)
            {
                var vQuad = GameObject.CreatePrimitive(PrimitiveType.Quad);
                vQuad.name = "AimGuide_PhantomVortexQuad_" + i;
                var col = vQuad.GetComponent<Collider>();
                if (col != null) Destroy(col);
                vQuad.transform.SetParent(phantomPreviewRoot.transform, false);
                vQuad.transform.localScale = new Vector3(0.118f, 0.118f, 1f);
                var mr = vQuad.GetComponent<MeshRenderer>();
                if (mr != null)
                {
                    mr.sharedMaterial = vortexMat;
                    mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    mr.receiveShadows = false;
                    mr.sortingOrder = 4;
                }
                phantomVortexQuads[i] = vQuad.transform;

                phantomVortexInnerRings[i] = CreateLine("AimGuide_PhantomVortexInner_" + i, phantomLineMat, phantomViolet, lineWidth * 0.82f, 28, true, 5);
                phantomVortexInnerRings[i].transform.SetParent(phantomPreviewRoot.transform, false);
            }

            // 3. Sáu Mũi Tên Linh Hồn (3 cụm x 2 mũi tên kép >>) dọc tia ngắm
            phantomChevrons = new LineRenderer[PhantomChevronCount];
            for (int i = 0; i < PhantomChevronCount; i++)
            {
                Color cCol = (i % 2 == 0) ? whiteSpirit : ectoMint;
                phantomChevrons[i] = CreateLine("AimGuide_PhantomChevron_" + i, phantomLineMat, cCol, lineWidth * 1.05f, 3, false, 6);
                phantomChevrons[i].transform.SetParent(phantomPreviewRoot.transform, false);
            }

            // 4. Vòng Khóa Linh Hồn Xanh Ngọc dưới chân Bi Mục Tiêu (#3 trong hình mẫu)
            phantomTargetHaloRing = CreateLine("AimGuide_PhantomTargetHalo", phantomLineMat, ectoMint, lineWidth * 1.15f, 36, true, 5);
            phantomTargetHaloRing.transform.SetParent(phantomPreviewRoot.transform, false);

            phantomTargetInnerRing = CreateLine("AimGuide_PhantomTargetInner", phantomLineMat, whiteSpirit, lineWidth * 0.68f, 32, true, 6);
            phantomTargetInnerRing.transform.SetParent(phantomPreviewRoot.transform, false);

            DisablePhantomWraithPreview();
        }

        private void DisablePhantomWraithPreview()
        {
            if (phantomMistAuraBeam != null)
            {
                phantomMistAuraBeam.enabled = false;
                phantomMistAuraBeam.positionCount = 0;
            }
            if (phantomMistNeonBeam != null)
            {
                phantomMistNeonBeam.enabled = false;
                phantomMistNeonBeam.positionCount = 0;
            }
            if (phantomPreviewRoot != null && phantomPreviewRoot.activeSelf)
            {
                phantomPreviewRoot.SetActive(false);
            }
        }

        private void DrawPhantomWraithPreview(Vector3 origin, Vector3 ghostPos, Vector3 dir, BallController cueBall, BallController targetBall, float ballRadius, float drawY)
        {
            EnsurePhantomWraithPreview();
            if (!phantomPreviewRoot.activeSelf) phantomPreviewRoot.SetActive(true);

            float t = Time.time;
            float rayLen = Vector3.Distance(new Vector3(origin.x, 0f, origin.z), new Vector3(ghostPos.x, 0f, ghostPos.z));
            Vector3 perp = new Vector3(-dir.z, 0f, dir.x);

            Color ectoMint = new Color(0.25f, 1.00f, 0.82f, 1f);
            Color ghostIce = new Color(0.45f, 0.88f, 1.00f, 1f);
            Color phantomViolet = new Color(0.74f, 0.48f, 1.00f, 1f);
            Color whiteSpirit = new Color(0.92f, 1.00f, 0.98f, 1f);

            // 1. Cập nhật dải hào quang khói linh hồn dọc tia ngắm
            float pulseBeam = 0.82f + 0.18f * Mathf.Sin(t * 6.5f);
            if (phantomMistAuraBeam != null)
            {
                phantomMistAuraBeam.positionCount = 2;
                phantomMistAuraBeam.SetPosition(0, new Vector3(origin.x, drawY - 0.0002f, origin.z));
                phantomMistAuraBeam.SetPosition(1, new Vector3(ghostPos.x, drawY - 0.0002f, ghostPos.z));
                SetLineVertexColor(phantomMistAuraBeam, new Color(ectoMint.r, ectoMint.g, ectoMint.b, 0.46f * pulseBeam));
                phantomMistAuraBeam.enabled = rayLen > 0.04f;
            }
            if (phantomMistNeonBeam != null)
            {
                phantomMistNeonBeam.positionCount = 2;
                phantomMistNeonBeam.SetPosition(0, new Vector3(origin.x, drawY + 0.0002f, origin.z));
                phantomMistNeonBeam.SetPosition(1, new Vector3(ghostPos.x, drawY + 0.0002f, ghostPos.z));
                SetLineVertexColor(phantomMistNeonBeam, new Color(ghostIce.r, ghostIce.g, ghostIce.b, 0.78f * pulseBeam));
                phantomMistNeonBeam.enabled = rayLen > 0.04f;
            }

            // 2. Xác định vị trí 2 Vòng Xoáy Xuyên Thấu Tím-Xanh dọc hành lang tia ngắm:
            // Nếu có bi đối thủ bị pha ma nằm gần hành lang tia ngắm (perpDist < 0.22m), ưu tiên đặt vòng xoáy tại điểm chiếu của bi đó trên tia ngắm;
            // nếu không, đặt cố định ở 30% và 64% chiều dài tia ngắm (khớp 100% bố cục 2 vòng xoáy trong Panel 1!).
            float vDist0 = rayLen * 0.30f;
            float vDist1 = rayLen * 0.64f;

            var allBalls = ballManager != null ? ballManager.AllBalls : null;
            if (allBalls != null && IgnoreBallPredicate != null && rayLen > 0.14f)
            {
                float found0 = -1f;
                float found1 = -1f;
                for (int i = 0; i < allBalls.Length; i++)
                {
                    var b = allBalls[i];
                    if (b == null || b == cueBall || b.IsPocketed || !b.gameObject.activeInHierarchy) continue;
                    if (!IgnoreBallPredicate(b)) continue;

                    Vector3 toB = new Vector3(b.transform.position.x - origin.x, 0f, b.transform.position.z - origin.z);
                    float proj = Vector3.Dot(toB, dir);
                    if (proj <= ballRadius * 1.4f || proj >= rayLen - ballRadius * 1.2f) continue;
                    float perpDist = Mathf.Sqrt(Mathf.Max(0f, toB.sqrMagnitude - proj * proj));
                    if (perpDist <= 0.24f)
                    {
                        if (found0 < 0f || proj < found0)
                        {
                            found1 = found0;
                            found0 = proj;
                        }
                        else if (found1 < 0f || proj < found1)
                        {
                            found1 = proj;
                        }
                    }
                }
                if (found0 > 0f && found1 > 0f && Mathf.Abs(found1 - found0) > 0.075f)
                {
                    vDist0 = found0;
                    vDist1 = found1;
                }
                else if (found0 > 0f)
                {
                    if (found0 < rayLen * 0.5f)
                    {
                        vDist0 = found0;
                        vDist1 = Mathf.Lerp(found0, rayLen, 0.58f);
                    }
                    else
                    {
                        vDist0 = found0 * 0.45f;
                        vDist1 = found0;
                    }
                }
            }

            float[] vortexDists = { vDist0, vDist1 };
            bool showVortex = rayLen > 0.16f;
            for (int v = 0; v < PhantomVortexCount; v++)
            {
                var vQuad = phantomVortexQuads[v];
                var vRing = phantomVortexInnerRings[v];
                if (vQuad == null || vRing == null) continue;

                if (!showVortex)
                {
                    vQuad.gameObject.SetActive(false);
                    vRing.enabled = false;
                    continue;
                }

                Vector3 vCenter = origin + dir * vortexDists[v];
                float spinDir = (v == 0) ? 1f : -1f;
                float scalePulse = 0.112f + 0.008f * Mathf.Sin(t * 5.2f + v * 1.8f);

                vQuad.gameObject.SetActive(true);
                vQuad.position = new Vector3(vCenter.x, drawY + 0.0012f, vCenter.z);
                vQuad.rotation = Quaternion.Euler(90f, spinDir * t * 125f, 0f);
                vQuad.localScale = new Vector3(scalePulse, scalePulse, 1f);

                // Vòng tròn mảnh Tím-Xanh đồng tâm bên trong vòng xoáy
                int segs = 28;
                float innerR = scalePulse * 0.34f;
                vRing.positionCount = segs;
                for (int k = 0; k < segs; k++)
                {
                    float a = (k / (float)segs) * Mathf.PI * 2f;
                    vRing.SetPosition(k, new Vector3(vCenter.x + Mathf.Cos(a) * innerR, drawY + 0.0016f, vCenter.z + Mathf.Sin(a) * innerR));
                }
                Color rc = Color.Lerp(phantomViolet, ectoMint, 0.5f + 0.5f * Mathf.Sin(t * 6f + v));
                rc.a = 0.88f;
                SetLineVertexColor(vRing, rc);
                vRing.enabled = true;
            }

            // 3. Cập nhật 3 Cụm Mũi Tên Kép Linh Hồn (>>>) tại Vòng Xoáy 1, Vòng Xoáy 2 và ngay trước Bi Mục Tiêu (khớp 100% Panel 1!)
            float[] groupBaseDists =
            {
                Mathf.Max(0.055f, vDist0 - 0.018f),
                Mathf.Max(0.095f, vDist1 - 0.018f),
                Mathf.Max(0.125f, rayLen - ballRadius * 1.35f)
            };
            float chevWing = ballRadius * 0.56f;
            float chevBack = ballRadius * 0.46f;
            float slideOffset = Mathf.Repeat(t * 0.85f, 1f) * 0.016f;

            for (int g = 0; g < 3; g++)
            {
                for (int sub = 0; sub < 2; sub++)
                {
                    int idx = g * 2 + sub;
                    var cLr = phantomChevrons[idx];
                    if (cLr == null) continue;

                    if (rayLen < 0.14f)
                    {
                        cLr.enabled = false;
                        continue;
                    }

                    float d = Mathf.Clamp(groupBaseDists[g] + sub * 0.022f + slideOffset, 0.045f, rayLen - 0.015f);
                    Vector3 tip = origin + dir * d;
                    Vector3 wL = tip - dir * chevBack + perp * chevWing;
                    Vector3 wR = tip - dir * chevBack - perp * chevWing;

                    float yChev = drawY + 0.0020f;
                    cLr.positionCount = 3;
                    cLr.SetPosition(0, new Vector3(wL.x, yChev, wL.z));
                    cLr.SetPosition(1, new Vector3(tip.x, yChev, tip.z));
                    cLr.SetPosition(2, new Vector3(wR.x, yChev, wR.z));

                    Color cCol = (sub == 1) ? whiteSpirit : ectoMint;
                    cCol.a = (sub == 1) ? 0.98f : 0.82f;
                    SetLineVertexColor(cLr, cCol);
                    cLr.enabled = true;
                }
            }

            // 4. Vòng Khóa Linh Hồn Xanh Ngọc dưới chân Bi Mục Tiêu (#3 Đỏ trong Panel 1)
            if (targetBall != null && phantomTargetHaloRing != null && phantomTargetInnerRing != null)
            {
                Vector3 tPos = targetBall.transform.position;
                float rOuter = ballRadius * (1.62f + 0.06f * Mathf.Sin(t * 7f));
                float rInner = ballRadius * 1.24f;
                int segs = 36;
                phantomTargetHaloRing.positionCount = segs;
                phantomTargetInnerRing.positionCount = 32;

                for (int k = 0; k < segs; k++)
                {
                    float a = (k / (float)segs) * Mathf.PI * 2f;
                    phantomTargetHaloRing.SetPosition(k, new Vector3(tPos.x + Mathf.Cos(a) * rOuter, drawY + 0.0014f, tPos.z + Mathf.Sin(a) * rOuter));
                }
                for (int k = 0; k < 32; k++)
                {
                    float a = (k / 32f) * Mathf.PI * 2f;
                    phantomTargetInnerRing.SetPosition(k, new Vector3(tPos.x + Mathf.Cos(a) * rInner, drawY + 0.0018f, tPos.z + Mathf.Sin(a) * rInner));
                }

                SetLineVertexColor(phantomTargetHaloRing, new Color(ectoMint.r, ectoMint.g, ectoMint.b, 0.92f));
                SetLineVertexColor(phantomTargetInnerRing, new Color(whiteSpirit.r, whiteSpirit.g, whiteSpirit.b, 0.78f));
                phantomTargetHaloRing.enabled = true;
                phantomTargetInnerRing.enabled = true;
            }
            else
            {
                if (phantomTargetHaloRing != null) phantomTargetHaloRing.enabled = false;
                if (phantomTargetInnerRing != null) phantomTargetInnerRing.enabled = false;
            }
        }

        // =====================================================================
        // Mắt Thần Tiên Tri (#07): Chuỗi bật băng 5 băng chuẩn vật lý + Tia Laser 2 phổ màu + Khóa Lỗ Hoàng Kim
        // =====================================================================

        private enum OraclePocketStyle { Locked, NearMiss, Scratch }

        private sealed class OraclePocketRig
        {
            public LineRenderer ring, ringOut, ring2, crossH, crossV, arc, pillarGlow, pillarCore;
            public LineRenderer[] brackets;
            public GameObject runeQuad;
            public MaterialPropertyBlock runeProps;
        }

        private const int OracleMaxCushions = 5;
        private const int OracleSegmentPool = 4;
        private const int OracleMarkerPool = 12;
        private const int OracleChevronPool = 6;
        private Material oracleTintMat;
        private LineRenderer[] oracleSegs, oracleSegOuts, oracleMarks, oracleMarkInners, oracleBounceArcs, oracleChevrons;
        private OraclePocketRig oracleTargetRig;
        private OraclePocketRig oracleScratchRig;
        private LineRenderer oracleContactDiamond, oracleGhost2, oracleGhost2Out;
        private readonly List<Vector3> oracleCuePts = new List<Vector3>(8);
        private readonly List<Vector3> oracleCueBounces = new List<Vector3>(8);
        private readonly List<Vector3> oracleTgtPts = new List<Vector3>(8);
        private readonly List<Vector3> oracleTgtBounces = new List<Vector3>(8);
        private BallController secondaryIgnoreBall;
        private bool suppressIgnorePredicate;

        // ---- Tia Laser 3 lớp (Aura mềm + Neon giữa + Lõi trắng) & Pháp Trận Khóa Lỗ nổi trên thành băng ----
        private const float OracleRailElevation = 0.064f;
        private Material oracleGlowMat;
        private Texture2D oracleGlowTex;
        private LineRenderer[] oracleSegAuras;

        // ---- Chạy thử cú đánh từng bước (giống engine) cho Mắt Thần ----
        private readonly EightBallPocketPredictor.OracleSimResult oracleSim = new EightBallPocketPredictor.OracleSimResult();
        private readonly EightBallPocketPredictor.OracleSimResult oracleSimSide = new EightBallPocketPredictor.OracleSimResult();
        private Vector3 oracleKeyDir;
        private float oracleKeyPower = -1f, oracleKeyElev, oracleKeyBalls;
        private Vector2 oracleKeyContact;
        private int oracleKeyFrame = -100;
        private bool oracleCertain, oracleNearMiss, oracleSimOk;
        private const float OracleSafetyAngleDeg = 0.25f;
        private const float OracleSafetyPowerDelta = 0.03f;
        private const float OracleSafetyCaptureScale = 0.92f;

        /// <summary>Thiên Nhãn (góc nhìn từ trên xuống) đang bật: phóng to tia & dấu để nhìn rõ từ trên cao.</summary>
        public static bool OracleOverheadActive;
        /// <summary>Vị trí tâm ngắm ảo trên mặt bàn ở chế độ Thiên Nhãn.</summary>
        public static Vector3 OracleReticlePos;
        private LineRenderer oracleReticleRing, oracleReticleRing2;
        private LineRenderer[] oracleReticleTicks;

        private void DrawOracleReticle(float drawY)
        {
            if (oracleReticleRing == null) return;
            if (!OracleOverheadActive)
            {
                oracleReticleRing.enabled = false;
                oracleReticleRing2.enabled = false;
                for (int i = 0; i < oracleReticleTicks.Length; i++) oracleReticleTicks[i].enabled = false;
                return;
            }
            float t = Time.time;
            float pulse = 0.5f + 0.5f * Mathf.Sin(t * 6f);
            Vector3 c = OracleReticlePos;
            float y = drawY + 0.0015f;
            Color col = new Color(0.20f, 1f, 0.78f, 0.95f);
            float r = 0.034f + 0.004f * pulse;
            SetLineVertexColor(oracleReticleRing, col);
            DrawCircle(oracleReticleRing, null, c, r, y);
            DrawArc(oracleReticleRing2, c, r * 0.45f, y, -t * 3f, Mathf.PI * 1.4f, new Color(1f, 1f, 1f, 0.9f));
            for (int i = 0; i < oracleReticleTicks.Length; i++)
            {
                float a = i * Mathf.PI * 0.5f + t * 0.8f;
                Vector3 dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                var lr = oracleReticleTicks[i];
                lr.positionCount = 2;
                SetLineVertexColor(lr, col);
                lr.SetPosition(0, new Vector3(c.x + dir.x * r * 1.25f, y, c.z + dir.z * r * 1.25f));
                lr.SetPosition(1, new Vector3(c.x + dir.x * r * 1.9f, y, c.z + dir.z * r * 1.9f));
                lr.enabled = true;
            }
        }
        /// <summary>Hướng ngắm hiện tại của Mắt Thần (cho đồng tử biểu tượng Mắt Thần liếc theo).</summary>
        public static Vector3 OracleAimDir = Vector3.forward;
        /// <summary>Đường bi mục tiêu vào lỗ nhưng sát mép (không đủ chắc chắn).</summary>
        public static bool OracleNearMiss;

        // ---- Ảnh chụp dự đoán cuối cùng (cho công cụ đo sai số [OracleVerify]) ----
        public static bool OracleSnapshotValid;
        public static Vector3 OracleSnapCueFinal, OracleSnapTgtFinal;
        public static int OracleSnapTgtBall = -1, OracleSnapTgtPocket = -1, OracleSnapCuePocket = -1;
        public static float OracleSnapPower;
        public static readonly List<Vector3> OracleSnapCueBounces = new List<Vector3>(12);
        public static readonly List<Vector3> OracleSnapTgtBounces = new List<Vector3>(12);

        private float ComputeBallsKey()
        {
            float k = 0f;
            var balls = ballManager != null ? ballManager.AllBalls : null;
            if (balls == null) return 0f;
            for (int i = 0; i < balls.Length; i++)
            {
                var b = balls[i];
                if (b == null || b.IsPocketed) continue;
                Vector3 p = b.transform.position;
                k += (p.x * 31.7f + p.z * 17.3f) * (i + 1);
            }
            return k;
        }

        private void RunOracleSimIfNeeded(Vector3 dir)
        {
            float power = inputController.CurrentPower01;
            Vector2 contact = inputController.CueContact01;
            var elevSel = CueElevationSelector.Instance;
            float elev = elevSel != null ? elevSel.CurrentAngleDeg : 0f;
            float ballsKey = ComputeBallsKey();

            bool same = Vector3.Dot(dir, oracleKeyDir) > 0.9999999f
                        && Mathf.Abs(power - oracleKeyPower) < 1e-4f
                        && (contact - oracleKeyContact).sqrMagnitude < 1e-8f
                        && Mathf.Abs(elev - oracleKeyElev) < 0.01f
                        && Mathf.Abs(ballsKey - oracleKeyBalls) < 1e-4f
                        && Time.frameCount - oracleKeyFrame < 30; // làm mới định kỳ (tường skill / phong ấn thay đổi)
            if (same) return;

            oracleKeyDir = dir; oracleKeyPower = power; oracleKeyContact = contact;
            oracleKeyElev = elev; oracleKeyBalls = ballsKey; oracleKeyFrame = Time.frameCount;

            var cfg = ballManager.PhysicsConfig;
            oracleSimOk = EightBallPocketPredictor.SimulateOracleShot(dir, power, contact, elev, ballManager, cfg, IgnoreBallPredicate, oracleSim);
            oracleCertain = false;
            oracleNearMiss = false;

            // Lớp an toàn chặt chẽ: thử 4 biến thể (lệch góc ±0.25° và lệch lực ±3%) với bán kính bắt bi thu chặt 92%.
            // Chỉ khi cả 4 lần đều đưa đúng bi mục tiêu vào sâu trong cùng 1 lỗ mới báo "Chắc chắn vào" (Xanh Lá – Vàng).
            if (oracleSimOk && oracleSim.TgtPocketId >= 0)
            {
                int pid = oracleSim.TgtPocketId;
                int tgt = oracleSim.TargetBallNumber;
                bool ok = true;

                // 1. Kiểm tra sai lệch góc ngắm ±0.25°
                for (int s = -1; s <= 1 && ok; s += 2)
                {
                    Vector3 d2 = Quaternion.Euler(0f, s * OracleSafetyAngleDeg, 0f) * dir;
                    if (!EightBallPocketPredictor.SimulateOracleShot(d2, power, contact, elev, ballManager, cfg, IgnoreBallPredicate, oracleSimSide, OracleSafetyCaptureScale)
                        || oracleSimSide.TargetBallNumber != tgt || oracleSimSide.TgtPocketId != pid)
                    {
                        ok = false;
                    }
                }

                // 2. Kiểm tra sai lệch lực bắn ±3%
                for (int s = -1; s <= 1 && ok; s += 2)
                {
                    float p2 = Mathf.Clamp(power + s * OracleSafetyPowerDelta, 0.05f, 1f);
                    if (!EightBallPocketPredictor.SimulateOracleShot(dir, p2, contact, elev, ballManager, cfg, IgnoreBallPredicate, oracleSimSide, OracleSafetyCaptureScale)
                        || oracleSimSide.TargetBallNumber != tgt || oracleSimSide.TgtPocketId != pid)
                    {
                        ok = false;
                    }
                }

                oracleCertain = ok;
                oracleNearMiss = !ok;
            }

            OracleSnapshotValid = oracleSimOk;
            OracleSnapCueFinal = oracleSim.CueFinalPos;
            OracleSnapTgtFinal = oracleSim.TgtFinalPos;
            OracleSnapTgtBall = oracleSim.TargetBallNumber;
            OracleSnapTgtPocket = oracleSim.TgtPocketId;
            OracleSnapCuePocket = oracleSim.CuePocketId;
            OracleSnapPower = power;
            OracleSnapCueBounces.Clear();
            OracleSnapCueBounces.AddRange(oracleSim.CueBounces);
            OracleSnapTgtBounces.Clear();
            OracleSnapTgtBounces.AddRange(oracleSim.TgtBounces);
        }

        private void DrawOracle(Vector3 origin, Vector3 dir, float radius, BallController cueBall, float drawY)
        {
            EnsureOracleLines();
            DisableLineWithOutline(pathLine, pathOutline);
            DisableLineWithOutline(targetLine, targetOutline);
            DisableLineWithOutline(deflectLine, deflectOutline);
            DisableLineWithOutline(ringLine, ringOutline);

            OracleAimDir = dir;
            RunOracleSimIfNeeded(dir);
            DrawOracleReticle(drawY);

            int seg = 0, mark = 0, arcIdx = 0;
            float ws = OracleOverheadActive ? 1.8f : 1f;
            bool targetPocketShown = false;
            bool scratchPocketShown = false;

            DisableLineWithOutline(oracleGhost2, oracleGhost2Out);
            if (oracleContactDiamond != null) oracleContactDiamond.enabled = false;
            for (int i = 0; i < OracleChevronPool; i++)
                if (oracleChevrons[i] != null) oracleChevrons[i].enabled = false;

            if (!oracleSimOk || oracleSim.CuePts.Count < 2)
            {
                OracleTargetBallNumber = 0;
                OracleTotalBounces = 0;
                OracleTargetPocketed = false;
                OracleNearMiss = false;
                DisableOraclePocketBullseye();
                FinishOracleDisable(seg, mark, arcIdx);
                return;
            }

            // Phổ màu 1: Tia Bi Cái (Xanh Ngọc Lục Bảo). Đoạn sau va chạm vẽ mờ hơn.
            Color cueNeon = new Color(0.05f, 0.96f, 0.80f, 1f);
            Color cueAura = new Color(0.02f, 0.85f, 0.70f, 0.24f);
            int pre = Mathf.Clamp(oracleSim.CuePreContactCount, 1, oracleSim.CuePts.Count);
            seg = DrawStyledChain(oracleSim.CuePts, 0, pre, seg, drawY, cueNeon, cueAura, ws);
            if (pre < oracleSim.CuePts.Count)
            {
                Color postNeon = new Color(0.05f, 0.96f, 0.80f, 0.55f);
                Color postAura = new Color(0.02f, 0.85f, 0.70f, 0.12f);
                seg = DrawStyledChain(oracleSim.CuePts, pre - 1, oracleSim.CuePts.Count, seg, drawY, postNeon, postAura, ws * 0.7f);
            }
            mark = DrawDiamondMarkers(oracleSim.CuePts, oracleSim.CueBounces, mark, ref arcIdx, radius * ws, drawY, cueNeon, new Color(0.85f, 1f, 0.96f, 1f));

            bool hasTarget = oracleSim.TargetBallNumber >= 0 && oracleSim.TgtPts.Count >= 2;
            if (hasTarget)
            {
                // Vòng Bi Ảo + Thoi Kim Cương Hoàng Kim tại điểm chạm thực tế
                DrawRing(oracleSim.GhostPos, radius, drawY);
                DrawDiamondAt(oracleContactDiamond, oracleSim.GhostPos, radius * 0.48f, drawY + 0.0006f, new Color(1f, 0.88f, 0.32f, 0.98f));

                bool locked = oracleCertain;
                bool near = oracleNearMiss;
                float lockPulse = 0.5f + 0.5f * Mathf.Sin(Time.time * 10f);
                Color tgtNeon = locked
                    ? Color.Lerp(new Color(1f, 0.84f, 0.14f, 1f), new Color(0.12f, 0.98f, 0.44f, 1f), lockPulse * 0.45f)
                    : near ? new Color(1f, 0.52f, 0.06f, 1f) : new Color(1f, 0.70f, 0.18f, 1f);
                Color tgtAura = locked ? new Color(0.28f, 0.96f, 0.46f, 0.34f) : new Color(1f, 0.52f, 0.06f, 0.24f);
                float tgtWidthMul = (locked ? 1.28f : 1f) * ws;

                seg = DrawStyledChain(oracleSim.TgtPts, 0, oracleSim.TgtPts.Count, seg, drawY, tgtNeon, tgtAura, tgtWidthMul);
                mark = DrawDiamondMarkers(oracleSim.TgtPts, oracleSim.TgtBounces, mark, ref arcIdx, radius * ws, drawY, tgtNeon, new Color(1f, 0.97f, 0.80f, 1f));
                DrawTargetChevrons(oracleSim.TgtPts, radius * ws, drawY + 0.0012f, Color.Lerp(tgtNeon, Color.white, 0.45f), locked);

                if (oracleSim.TgtPocketId >= 0)
                {
                    // Nếu bi cái cũng chết vào ĐÚNG cùng 1 lỗ này -> nhường cho Pháp Trận Đỏ cảnh báo nguy hiểm để không bị che!
                    bool samePocketScratch = oracleSim.CuePocketId == oracleSim.TgtPocketId;
                    if (!samePocketScratch)
                    {
                        Vector3 rayEnd = oracleSim.TgtPts[oracleSim.TgtPts.Count - 1];
                        if (locked)
                        {
                            // Trạng thái 1 — CHẮC CHẮN VÀO: Xanh Lá Ngọc thuần (#1EFF70) <-> Vàng Hoàng Kim (#FFDB28)
                            Color ringCol = Color.Lerp(new Color(1f, 0.86f, 0.16f, 1f), new Color(0.12f, 0.98f, 0.44f, 1f), lockPulse);
                            DrawOraclePocketBullseye(oracleTargetRig, oracleSim.TgtPocketPos, drawY, ringCol, new Color(1f, 0.96f, 0.64f, 0.98f), rayEnd, OraclePocketStyle.Locked);
                        }
                        else
                        {
                            // Trạng thái 2 — SUÝT VÀO / MỎNG MÉP: Cam Hổ Phách thuần (#FF880E) + Vàng Cam (KHÔNG pha xanh!)
                            DrawOraclePocketBullseye(oracleTargetRig, oracleSim.TgtPocketPos, drawY, new Color(1f, 0.54f, 0.06f, 0.96f), new Color(1f, 0.82f, 0.28f, 0.92f), rayEnd, OraclePocketStyle.NearMiss);
                        }
                        targetPocketShown = true;
                    }
                }
                else
                {
                    Vector3 ringAt = oracleSim.TargetHitOtherBall ? oracleSim.TargetSecondContactPos : oracleSim.TgtFinalPos;
                    DrawCircle(oracleGhost2, oracleGhost2Out, ringAt, radius, drawY);
                }
            }

            if (oracleSim.CuePocketId >= 0)
            {
                // Trạng thái 3 — CẢNH BÁO CHẾT BI CÁI (Scratch Warning - Đỏ Tươi #FF0F0A):
                // LUÔN hiển thị đồng thời kể cả khi bi mục tiêu cũng vào lỗ (khác lỗ hoặc trùng lỗ)!
                DrawOraclePocketBullseye(oracleScratchRig, oracleSim.CuePocketPos, drawY, new Color(1.0f, 0.06f, 0.04f, 1.0f), new Color(1.0f, 0.25f, 0.08f, 0.96f),
                    oracleSim.CuePts[oracleSim.CuePts.Count - 1], OraclePocketStyle.Scratch);
                scratchPocketShown = true;
            }

            OracleTargetBallNumber = hasTarget ? oracleSim.TargetBallNumber : 0;
            OracleTotalBounces = oracleSim.CueBounces.Count + oracleSim.TgtBounces.Count;
            OracleTargetPocketed = hasTarget && oracleCertain;
            OracleNearMiss = hasTarget && oracleNearMiss;

            if (!targetPocketShown) DisableOraclePocketRig(oracleTargetRig);
            if (!scratchPocketShown) DisableOraclePocketRig(oracleScratchRig);
            FinishOracleDisable(seg, mark, arcIdx);
        }

        private void FinishOracleDisable(int seg, int mark, int arcIdx)
        {
            for (int i = seg; i < OracleSegmentPool; i++)
            {
                DisableLineWithOutline(oracleSegs[i], oracleSegOuts[i]);
                if (oracleSegAuras[i] != null) oracleSegAuras[i].enabled = false;
            }
            for (int i = mark; i < OracleMarkerPool; i++)
            {
                if (oracleMarks[i] != null) oracleMarks[i].enabled = false;
                if (oracleMarkInners[i] != null) oracleMarkInners[i].enabled = false;
            }
            for (int i = arcIdx; i < OracleMarkerPool; i++)
            {
                if (oracleBounceArcs[i] != null) oracleBounceArcs[i].enabled = false;
            }
        }

        // ---------------- Kết xuất ----------------

        /// <summary>Vẽ 1 đường gấp khúc (pts[from..to-1]) bằng 3 lớp: Aura mềm + Neon giữa + Lõi trắng.</summary>
        private int DrawStyledChain(List<Vector3> pts, int from, int to, int seg, float drawY, Color neonCol, Color auraCol, float widthMul)
        {
            int n = Mathf.Min(to, pts.Count) - Mathf.Max(0, from);
            if (n < 2 || seg >= OracleSegmentPool) return seg;
            from = Mathf.Max(0, from);

            float flicker = 0.93f + 0.07f * Mathf.Sin(Time.time * 17f);
            Color coreCol = Color.Lerp(neonCol, Color.white, 0.72f);
            coreCol.a = neonCol.a;
            Color midCol = new Color(neonCol.r, neonCol.g, neonCol.b, 0.88f * neonCol.a * flicker);
            Color aura = new Color(auraCol.r, auraCol.g, auraCol.b, auraCol.a * flicker);

            var coreLr = oracleSegs[seg];
            var midLr = oracleSegOuts[seg];
            var auraLr = oracleSegAuras[seg];
            coreLr.startWidth = coreLr.endWidth = lineWidth * 0.78f * widthMul;
            midLr.startWidth = midLr.endWidth = lineWidth * 2.1f * widthMul;
            auraLr.startWidth = auraLr.endWidth = lineWidth * 4.8f * widthMul;
            SetLineVertexColor(coreLr, coreCol);
            SetLineVertexColor(midLr, midCol);
            SetLineVertexColor(auraLr, aura);

            SetPolyline(coreLr, pts, from, n, drawY + 0.0007f);
            SetPolyline(midLr, pts, from, n, drawY + 0.0003f);
            SetPolyline(auraLr, pts, from, n, drawY - 0.0002f);
            return seg + 1;
        }

        private static void SetPolyline(LineRenderer lr, List<Vector3> pts, int from, int n, float y)
        {
            lr.positionCount = n;
            for (int i = 0; i < n; i++) lr.SetPosition(i, Flat(pts[from + i], y));
            lr.enabled = true;
        }

        private int DrawDiamondMarkers(List<Vector3> pts, List<Vector3> bounces, int mark, ref int arcIdx, float radius, float drawY, Color outerCol, Color innerCol)
        {
            for (int i = 0; i < bounces.Count && mark < OracleMarkerPool; i++, mark++)
            {
                Vector3 c = bounces[i];
                float spin = 1f + 0.12f * Mathf.Sin(Time.time * 6f + i);
                DrawDiamondAt(oracleMarks[mark], c, radius * 0.62f * spin, drawY + 0.0009f, outerCol);
                DrawDiamondAt(oracleMarkInners[mark], c, radius * 0.30f, drawY + 0.0012f, innerCol);

                // Tìm điểm bật băng trong đường gấp khúc để vẽ cung góc phản xạ
                int k = -1;
                for (int p = 1; p < pts.Count - 1; p++)
                {
                    if ((pts[p] - c).sqrMagnitude < 1e-8f) { k = p; break; }
                }
                if (k < 1 || arcIdx >= OracleMarkerPool) continue;

                Vector3 inDir = pts[k - 1] - c;
                Vector3 outDir = pts[k + 1] - c;
                inDir.y = 0f;
                outDir.y = 0f;
                if (inDir.sqrMagnitude < 1e-5f || outDir.sqrMagnitude < 1e-5f) continue;
                inDir.Normalize();
                outDir.Normalize();
                var arcLr = oracleBounceArcs[arcIdx++];
                const int arcSegs = 10;
                arcLr.positionCount = arcSegs;
                arcLr.loop = false;
                float arcR = radius * 0.92f;
                SetLineVertexColor(arcLr, new Color(outerCol.r, outerCol.g, outerCol.b, 0.72f));
                for (int s = 0; s < arcSegs; s++)
                {
                    float t = s / (float)(arcSegs - 1);
                    Vector3 dirLerp = Vector3.Slerp(inDir, outDir, t);
                    dirLerp.y = 0f;
                    if (dirLerp.sqrMagnitude > 1e-5f) dirLerp.Normalize();
                    arcLr.SetPosition(s, new Vector3(c.x + dirLerp.x * arcR, drawY + 0.0004f, c.z + dirLerp.z * arcR));
                }
                arcLr.enabled = true;
            }
            return mark;
        }

        private void DrawDiamondAt(LineRenderer lr, Vector3 center, float r, float y, Color col)
        {
            if (lr == null) return;
            lr.positionCount = 4;
            lr.loop = true;
            SetLineVertexColor(lr, col);
            lr.SetPosition(0, new Vector3(center.x, y, center.z + r));
            lr.SetPosition(1, new Vector3(center.x + r, y, center.z));
            lr.SetPosition(2, new Vector3(center.x, y, center.z - r));
            lr.SetPosition(3, new Vector3(center.x - r, y, center.z));
            lr.enabled = true;
        }

        private void DrawTargetChevrons(List<Vector3> pts, float radius, float y, Color col, bool locked)
        {
            if (pts == null || pts.Count < 2) return;
            float totalLen = 0f;
            for (int i = 0; i < pts.Count - 1; i++)
                totalLen += Vector3.Distance(pts[i], pts[i + 1]);
            if (totalLen < 0.08f) return;

            int count = Mathf.Min(OracleChevronPool, Mathf.Max(2, Mathf.FloorToInt(totalLen / 0.24f)));
            float scroll = (Time.time * (locked ? 2.2f : 1.35f)) % 1f;
            float wing = radius * (locked ? 0.46f : 0.36f);

            for (int c = 0; c < count; c++)
            {
                float u = ((c + scroll) / count) % 1f;
                float targetDist = Mathf.Lerp(0.05f, totalLen - 0.04f, u);
                float acc = 0f;
                for (int i = 0; i < pts.Count - 1; i++)
                {
                    float segLen = Vector3.Distance(pts[i], pts[i + 1]);
                    if (acc + segLen >= targetDist || i == pts.Count - 2)
                    {
                        float localT = segLen > 1e-4f ? Mathf.Clamp01((targetDist - acc) / segLen) : 0.5f;
                        Vector3 pos = Vector3.Lerp(pts[i], pts[i + 1], localT);
                        Vector3 d = (pts[i + 1] - pts[i]);
                        d.y = 0f;
                        if (d.sqrMagnitude < 1e-6f) break;
                        d.Normalize();
                        Vector3 perp = new Vector3(-d.z, 0f, d.x);

                        var lr = oracleChevrons[c];
                        lr.positionCount = 3;
                        lr.loop = false;
                        SetLineVertexColor(lr, col);
                        Vector3 p0 = pos - d * (wing * 0.85f) + perp * wing;
                        Vector3 p1 = pos + d * (wing * 0.45f);
                        Vector3 p2 = pos - d * (wing * 0.85f) - perp * wing;
                        lr.SetPosition(0, new Vector3(p0.x, y, p0.z));
                        lr.SetPosition(1, new Vector3(p1.x, y, p1.z));
                        lr.SetPosition(2, new Vector3(p2.x, y, p2.z));
                        lr.enabled = true;
                        break;
                    }
                    acc += segLen;
                }
            }
        }

        /// <summary>
        /// Pháp Trận Khóa Lỗ 3D nổi TRÊN MẶT THÀNH BĂNG (drawY + 0.064m) với 3 sắc thái tách biệt rõ ràng:
        /// - Locked: Xanh Lá Ngọc &amp; Vàng Hoàng Kim (chắc chắn vào lỗ).
        /// - NearMiss: Cam Hổ Phách &amp; Vàng Cam thuần (mỏng mép, dễ trượt).
        /// - Scratch: Đỏ Tươi #FF0F0A nhịp đập gấp (cảnh báo chết bi cái).
        /// </summary>
        private void DrawOraclePocketBullseye(OraclePocketRig rig, Vector3 center, float drawY, Color mainCol, Color innerCol, Vector3 rayEnd, OraclePocketStyle style)
        {
            if (rig == null) return;
            bool isScratchWarning = style == OraclePocketStyle.Scratch;
            bool isNearMiss = style == OraclePocketStyle.NearMiss;
            float t = Time.time;
            float pulseSpeed = isScratchWarning ? 15f : (isNearMiss ? 4.5f : 9f);
            float pulse = 0.5f + 0.5f * Mathf.Sin(t * pulseSpeed);
            float y = drawY + OracleRailElevation + (isScratchWarning ? 0.002f : 0f);
            float outerR = Mathf.Lerp(0.074f, 0.082f, pulse);
            float innerR = 0.050f;

            SetLineVertexColor(rig.ring, mainCol);
            SetLineVertexColor(rig.ringOut, innerCol);
            DrawCircle(rig.ring, null, center, outerR, y);
            DrawCircle(rig.ringOut, null, center, innerR, y + 0.0004f);

            if (rig.crossH != null && rig.crossV != null)
            {
                float crossR = outerR * 1.22f;
                float a0 = t * (isScratchWarning ? 1.15f : 0.6f);
                Vector3 ax = new Vector3(Mathf.Cos(a0), 0f, Mathf.Sin(a0)) * crossR;
                Vector3 az = new Vector3(-ax.z, 0f, ax.x);
                Color crossCol = isScratchWarning ? mainCol : innerCol;
                SetLineVertexColor(rig.crossH, crossCol);
                SetLineVertexColor(rig.crossV, crossCol);
                rig.crossH.positionCount = 2;
                rig.crossH.SetPosition(0, new Vector3(center.x - ax.x, y + 0.0006f, center.z - ax.z));
                rig.crossH.SetPosition(1, new Vector3(center.x + ax.x, y + 0.0006f, center.z + ax.z));
                rig.crossH.enabled = true;
                rig.crossV.positionCount = 2;
                rig.crossV.SetPosition(0, new Vector3(center.x - az.x, y + 0.0006f, center.z - az.z));
                rig.crossV.SetPosition(1, new Vector3(center.x + az.x, y + 0.0006f, center.z + az.z));
                rig.crossV.enabled = true;
            }

            // Cung hào quang ngoài (xoay xuôi) và cung trong (xoay ngược)
            DrawArc(rig.arc, center, outerR * 1.30f, y, t * 2.4f, Mathf.PI * 1.25f, mainCol);
            DrawArc(rig.ring2, center, innerR * 1.28f, y + 0.0003f, -t * 3.2f, Mathf.PI * 0.85f, innerCol);

            // 4 ngàm khóa tâm co giãn chỉ thẳng vào tâm lỗ
            if (rig.brackets != null)
            {
                float br = outerR * 1.55f + 0.012f * pulse;
                float wing = 0.016f;
                Color bracketCol = isScratchWarning
                    ? new Color(1.0f, 0.14f, 0.06f, 1.0f)
                    : Color.Lerp(mainCol, Color.white, 0.25f);
                for (int i = 0; i < rig.brackets.Length; i++)
                {
                    var lr = rig.brackets[i];
                    if (lr == null) continue;
                    float a = i * Mathf.PI * 0.5f + Mathf.PI * 0.25f + t * 0.6f;
                    Vector3 radial = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                    Vector3 perp = new Vector3(-radial.z, 0f, radial.x);
                    Vector3 tip = center + radial * br;
                    Vector3 p0 = tip + radial * wing + perp * wing;
                    Vector3 p2 = tip + radial * wing - perp * wing;
                    lr.positionCount = 3;
                    lr.loop = false;
                    SetLineVertexColor(lr, bracketCol);
                    lr.SetPosition(0, new Vector3(p0.x, y + 0.0008f, p0.z));
                    lr.SetPosition(1, new Vector3(tip.x, y + 0.0008f, tip.z));
                    lr.SetPosition(2, new Vector3(p2.x, y + 0.0008f, p2.z));
                    lr.enabled = true;
                }
            }

            // Cột sáng nối điểm cuối tia dưới mặt nỉ lên tâm Pháp Trận trên thành băng
            Vector3 low = new Vector3(rayEnd.x, drawY + 0.001f, rayEnd.z);
            Vector3 high = new Vector3(center.x, y, center.z);
            if (rig.pillarGlow != null)
            {
                rig.pillarGlow.positionCount = 2;
                rig.pillarGlow.startWidth = lineWidth * 3.6f;
                rig.pillarGlow.endWidth = lineWidth * 6.0f;
                rig.pillarGlow.startColor = new Color(mainCol.r, mainCol.g, mainCol.b, isScratchWarning ? 0.28f : 0.15f);
                rig.pillarGlow.endColor = new Color(mainCol.r, mainCol.g, mainCol.b, (isScratchWarning ? 0.62f : 0.42f) + 0.2f * pulse);
                rig.pillarGlow.SetPosition(0, low);
                rig.pillarGlow.SetPosition(1, high);
                rig.pillarGlow.enabled = true;
            }
            if (rig.pillarCore != null)
            {
                rig.pillarCore.positionCount = 2;
                rig.pillarCore.startWidth = lineWidth * 0.6f;
                rig.pillarCore.endWidth = lineWidth * 1.0f;
                rig.pillarCore.startColor = isScratchWarning ? new Color(1f, 0.22f, 0.10f, 0.55f) : new Color(1f, 1f, 1f, 0.35f);
                rig.pillarCore.endColor = isScratchWarning ? new Color(1f, 0.12f, 0.06f, 0.98f) : new Color(1f, 1f, 0.92f, 0.95f);
                rig.pillarCore.SetPosition(0, low);
                rig.pillarCore.SetPosition(1, high);
                rig.pillarCore.enabled = true;
            }

            // Đĩa Pháp Trận Cổ Ngữ xoay trên mặt thành băng (3 texture riêng biệt: Xanh Lá–Vàng / Cam Hổ Phách / Đỏ Tươi)
            if (rig.runeQuad != null)
            {
                float s = 0.20f + 0.012f * pulse;
                rig.runeQuad.transform.position = new Vector3(center.x, y - 0.0004f, center.z);
                rig.runeQuad.transform.rotation = Quaternion.Euler(90f, t * (isScratchWarning ? -65f : (isNearMiss ? 26f : 40f)), 0f);
                rig.runeQuad.transform.localScale = new Vector3(s, s, 1f);
                var mr = rig.runeQuad.GetComponent<MeshRenderer>();
                if (mr != null)
                {
                    Material targetMat = isScratchWarning
                        ? Skills.SkillFx.GetOracleScratchRuneCircleMaterial()
                        : (isNearMiss
                            ? Skills.SkillFx.GetOracleNearMissRuneCircleMaterial()
                            : Skills.SkillFx.GetOracleRuneCircleMaterial());
                    if (mr.sharedMaterial != targetMat) mr.sharedMaterial = targetMat;

                    if (rig.runeProps == null) rig.runeProps = new MaterialPropertyBlock();
                    mr.GetPropertyBlock(rig.runeProps);
                    Color runeTint = isScratchWarning
                        ? new Color(1.0f, 0.12f, 0.08f, 0.96f)
                        : (isNearMiss
                            ? new Color(1.0f, 0.78f, 0.36f, 0.92f)
                            : new Color(Mathf.Lerp(mainCol.r, 1f, 0.25f), Mathf.Lerp(mainCol.g, 1f, 0.25f), Mathf.Lerp(mainCol.b, 1f, 0.18f), 0.94f));
                    rig.runeProps.SetColor("_Color", runeTint);
                    mr.SetPropertyBlock(rig.runeProps);
                }
                if (!rig.runeQuad.activeSelf) rig.runeQuad.SetActive(true);
            }
        }

        private static void DrawArc(LineRenderer lr, Vector3 center, float r, float y, float startAngle, float sweep, Color col)
        {
            if (lr == null) return;
            const int arcPts = 18;
            lr.positionCount = arcPts;
            lr.loop = false;
            SetLineVertexColor(lr, col);
            for (int i = 0; i < arcPts; i++)
            {
                float a = startAngle + (i / (float)(arcPts - 1)) * sweep;
                lr.SetPosition(i, new Vector3(center.x + Mathf.Cos(a) * r, y, center.z + Mathf.Sin(a) * r));
            }
            lr.enabled = true;
        }

        private static void DisableOraclePocketRig(OraclePocketRig rig)
        {
            if (rig == null) return;
            DisableLineWithOutline(rig.ring, rig.ringOut);
            if (rig.crossH != null) rig.crossH.enabled = false;
            if (rig.crossV != null) rig.crossV.enabled = false;
            if (rig.arc != null) rig.arc.enabled = false;
            if (rig.ring2 != null) rig.ring2.enabled = false;
            if (rig.pillarGlow != null) rig.pillarGlow.enabled = false;
            if (rig.pillarCore != null) rig.pillarCore.enabled = false;
            if (rig.brackets != null)
            {
                for (int i = 0; i < rig.brackets.Length; i++)
                    if (rig.brackets[i] != null) rig.brackets[i].enabled = false;
            }
            if (rig.runeQuad != null && rig.runeQuad.activeSelf) rig.runeQuad.SetActive(false);
        }

        private void DisableOraclePocketBullseye()
        {
            DisableOraclePocketRig(oracleTargetRig);
            DisableOraclePocketRig(oracleScratchRig);
        }

        private OraclePocketRig CreateOraclePocketRig(string prefix, Color aimColor, int orderOffset)
        {
            var rig = new OraclePocketRig
            {
                ringOut = CreateLine(prefix + "_Inner", oracleTintMat, Color.white, lineWidth * 1.1f, 28, true, 6 + orderOffset),
                ring = CreateLine(prefix + "_Outer", oracleTintMat, aimColor, lineWidth * 1.65f, 28, true, 6 + orderOffset),
                ring2 = CreateLine(prefix + "_Arc2", oracleTintMat, Color.white, lineWidth * 1.0f, 18, false, 6 + orderOffset),
                crossH = CreateLine(prefix + "_CrossH", oracleTintMat, Color.white, lineWidth * 0.75f, 2, false, 6 + orderOffset),
                crossV = CreateLine(prefix + "_CrossV", oracleTintMat, Color.white, lineWidth * 0.75f, 2, false, 6 + orderOffset),
                arc = CreateLine(prefix + "_Arc", oracleTintMat, aimColor, lineWidth * 1.3f, 18, false, 6 + orderOffset),
                brackets = new LineRenderer[4],
                pillarGlow = CreateLine(prefix + "_PillarGlow", oracleGlowMat, aimColor, lineWidth * 4f, 2, false, 5 + orderOffset),
                pillarCore = CreateLine(prefix + "_PillarCore", oracleTintMat, Color.white, lineWidth, 2, false, 6 + orderOffset)
            };
            rig.pillarGlow.textureMode = LineTextureMode.Stretch;
            for (int i = 0; i < 4; i++)
            {
                rig.brackets[i] = CreateLine(prefix + "_Bracket_" + i, oracleTintMat, Color.white, lineWidth * 1.2f, 3, false, 6 + orderOffset);
            }

            rig.runeQuad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            rig.runeQuad.name = prefix + "_RuneCircle";
            var col = rig.runeQuad.GetComponent<Collider>();
            if (col != null) Destroy(col);
            rig.runeQuad.transform.SetParent(transform, false);
            var rmr = rig.runeQuad.GetComponent<MeshRenderer>();
            if (rmr != null)
            {
                rmr.sharedMaterial = Game.Billiards.Skills.SkillFx.GetOracleRuneCircleMaterial();
                rmr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                rmr.receiveShadows = false;
                rmr.sortingOrder = 4 + orderOffset;
            }
            rig.runeQuad.SetActive(false);
            return rig;
        }

        private void DrawCircle(LineRenderer lr, LineRenderer outline, Vector3 center, float r, float y)
        {
            if (lr == null) return;
            const int segs = 28;
            lr.positionCount = segs;
            lr.loop = true;
            if (outline != null) { outline.positionCount = segs; outline.loop = true; }
            for (int i = 0; i < segs; i++)
            {
                float a = i / (float)segs * Mathf.PI * 2f;
                Vector3 p = new Vector3(center.x + Mathf.Cos(a) * r, y, center.z + Mathf.Sin(a) * r);
                lr.SetPosition(i, p);
                if (outline != null) outline.SetPosition(i, new Vector3(p.x, y + OutlineYOffset, p.z));
            }
            lr.enabled = true;
            if (outline != null) outline.enabled = true;
        }

        /// <summary>Texture mềm (Gaussian theo bề ngang tia) cho lớp hào quang & neon của tia Mắt Thần.</summary>
        private static Texture2D CreateOracleGlowTexture()
        {
            const int w = 4, h = 64;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                name = "OracleBeamGlowTex",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            var px = new Color32[w * h];
            for (int y = 0; y < h; y++)
            {
                float v = (y / (float)(h - 1)) * 2f - 1f;
                float a = Mathf.Exp(-v * v * 4.2f);
                a = Mathf.Clamp01((a - 0.02f) / 0.98f);
                byte ab = (byte)Mathf.RoundToInt(a * 255f);
                for (int x = 0; x < w; x++) px[y * w + x] = new Color32(255, 255, 255, ab);
            }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            return tex;
        }

        private void EnsureOracleLines()
        {
            if (oracleSegs != null) return;
            Shader s = Shader.Find("Sprites/Default");
            if (s == null) s = Shader.Find("Unlit/Color");
            oracleTintMat = new Material(s);
            if (oracleTintMat.HasProperty("_Color")) oracleTintMat.SetColor("_Color", Color.white);

            oracleGlowTex = CreateOracleGlowTexture();
            oracleGlowMat = new Material(s);
            oracleGlowMat.mainTexture = oracleGlowTex;
            if (oracleGlowMat.HasProperty("_Color")) oracleGlowMat.SetColor("_Color", Color.white);

            Color aimColor = TableThemeApplier.GetAimGuideColorForTheme(appliedTheme);
            Color shadowColor = new Color(0.03f, 0.04f, 0.07f, 0.78f);
            float ow = lineWidth * OutlineWidthMultiplier;
            oracleSegs = new LineRenderer[OracleSegmentPool];
            oracleSegOuts = new LineRenderer[OracleSegmentPool];
            oracleSegAuras = new LineRenderer[OracleSegmentPool];
            for (int i = 0; i < OracleSegmentPool; i++)
            {
                oracleSegAuras[i] = CreateLine("AimGuide_Oracle_Aura_" + i, oracleGlowMat, aimColor, lineWidth * 4.8f, 2, false, 1);
                oracleSegAuras[i].textureMode = LineTextureMode.Stretch;
                oracleSegAuras[i].numCapVertices = 4;
                oracleSegOuts[i] = CreateLine("AimGuide_Oracle_Neon_" + i, oracleGlowMat, aimColor, lineWidth * 2.1f, 2, false, 2);
                oracleSegOuts[i].textureMode = LineTextureMode.Stretch;
                oracleSegOuts[i].numCapVertices = 4;
                oracleSegs[i] = CreateLine("AimGuide_Oracle_Core_" + i, oracleTintMat, Color.white, lineWidth * 0.78f, 2, false, 3);
                oracleSegs[i].numCornerVertices = 3;
                oracleSegOuts[i].numCornerVertices = 3;
                oracleSegAuras[i].numCornerVertices = 3;
            }
            oracleMarks = new LineRenderer[OracleMarkerPool];
            oracleMarkInners = new LineRenderer[OracleMarkerPool];
            oracleBounceArcs = new LineRenderer[OracleMarkerPool];
            for (int i = 0; i < OracleMarkerPool; i++)
            {
                oracleMarks[i] = CreateLine("AimGuide_OracleDiamond_" + i, oracleTintMat, aimColor, lineWidth * 0.9f, 4, true, 4);
                oracleMarkInners[i] = CreateLine("AimGuide_OracleDiamondIn_" + i, oracleTintMat, Color.white, lineWidth * 0.65f, 4, true, 5);
                oracleBounceArcs[i] = CreateLine("AimGuide_OracleBounceArc_" + i, oracleTintMat, aimColor, lineWidth * 0.65f, 10, false, 3);
            }
            oracleChevrons = new LineRenderer[OracleChevronPool];
            for (int i = 0; i < OracleChevronPool; i++)
            {
                oracleChevrons[i] = CreateLine("AimGuide_OracleChevron_" + i, oracleTintMat, Color.white, lineWidth * 0.85f, 3, false, 4);
            }
            oracleContactDiamond = CreateLine("AimGuide_OracleContactDiamond", oracleTintMat, new Color(1f, 0.88f, 0.32f, 1f), lineWidth * 0.95f, 4, true, 4);
            oracleTargetRig = CreateOraclePocketRig("AimGuide_OraclePocket", aimColor, 0);
            oracleScratchRig = CreateOraclePocketRig("AimGuide_OracleScratch", new Color(1.0f, 0.06f, 0.04f, 1f), 2);

            oracleReticleRing = CreateLine("AimGuide_OracleReticle_Ring", oracleTintMat, Color.white, lineWidth * 1.6f, 28, true, 7);
            oracleReticleRing2 = CreateLine("AimGuide_OracleReticle_Arc", oracleTintMat, Color.white, lineWidth * 1.1f, 18, false, 7);
            oracleReticleTicks = new LineRenderer[4];
            for (int i = 0; i < 4; i++)
            {
                oracleReticleTicks[i] = CreateLine("AimGuide_OracleReticle_Tick_" + i, oracleTintMat, Color.white, lineWidth * 1.6f, 2, false, 7);
            }

            oracleGhost2Out = CreateLine("AimGuide_OracleGhost2_Outline", outlineMat, shadowColor, ow, 28, true, -1);
            oracleGhost2 = CreateLine("AimGuide_OracleGhost2", oracleTintMat, new Color(1f, 0.82f, 0.32f, 0.95f), lineWidth, 28, true, 2);
            DisableOracleLines();
        }

        private void DisableOracleLines()
        {
            OracleTargetBallNumber = 0;
            OracleTotalBounces = 0;
            OracleTargetPocketed = false;
            if (oracleSegs == null) return;
            for (int i = 0; i < oracleSegs.Length; i++)
            {
                DisableLineWithOutline(oracleSegs[i], oracleSegOuts[i]);
                if (oracleSegAuras != null && oracleSegAuras[i] != null) oracleSegAuras[i].enabled = false;
            }
            for (int i = 0; i < oracleMarks.Length; i++)
            {
                if (oracleMarks[i] != null) oracleMarks[i].enabled = false;
                if (oracleMarkInners[i] != null) oracleMarkInners[i].enabled = false;
                if (oracleBounceArcs[i] != null) oracleBounceArcs[i].enabled = false;
            }
            if (oracleChevrons != null)
            {
                for (int i = 0; i < oracleChevrons.Length; i++)
                    if (oracleChevrons[i] != null) oracleChevrons[i].enabled = false;
            }
            if (oracleContactDiamond != null) oracleContactDiamond.enabled = false;
            DisableOraclePocketBullseye();
            DisableLineWithOutline(oracleGhost2, oracleGhost2Out);
            if (oracleReticleRing != null)
            {
                oracleReticleRing.enabled = false;
                oracleReticleRing2.enabled = false;
                for (int i = 0; i < oracleReticleTicks.Length; i++) oracleReticleTicks[i].enabled = false;
            }
        }

        /// <summary>
        /// Tính giao điểm đầu tiên dọc hướng ngắm:
        /// - Với các bi mục tiêu trên bàn: giải giao điểm hình học phẳng XZ chính xác với khoảng cách tâm đúng bằng 2R
        ///   (không dùng bán kính thu nhỏ 0.98R để tránh lệch góc cắt và tránh bỏ sót các góc cắt mỏng 82°-90°).
        /// - Với thành băng bàn: quét SphereCastNonAlloc với bán kính thực 1.0R và chuẩn hóa pháp tuyến phẳng (TryResolveCushionPlanarNormal).
        /// Trả về vật cản nào có khoảng cách gần hơn.
        /// </summary>
        private bool FindFirstHit(Vector3 origin, Vector3 dir, float radius, BallController cueBall,
            out float distance, out BallController targetBall, out Vector3 normal, out bool isPocketFacing)
        {
            distance = 0f;
            targetBall = null;
            normal = Vector3.zero;
            isPocketFacing = false;

            // 1. Tìm giao điểm chính xác với các quả bi mục tiêu (khoảng cách tâm đúng bằng 2R trên mặt phẳng XZ)
            float bestBallDist = float.MaxValue;
            BallController bestBall = null;
            float twoR = radius * 2f;
            float twoRSq = twoR * twoR;

            var allBalls = ballManager != null ? ballManager.AllBalls : null;
            if (allBalls != null)
            {
                for (int i = 0; i < allBalls.Length; i++)
                {
                    var b = allBalls[i];
                    if (b == null || b == cueBall || b == secondaryIgnoreBall || b.IsPocketed || !b.gameObject.activeInHierarchy)
                        continue;
                    if (!suppressIgnorePredicate && IgnoreBallPredicate != null && IgnoreBallPredicate(b))
                        continue;

                    Vector3 bPos = b.transform.position;
                    Vector3 toBall = new Vector3(bPos.x - origin.x, 0f, bPos.z - origin.z);
                    float proj = Vector3.Dot(toBall, dir);
                    if (proj <= 0f)
                        continue;

                    float perpSq = toBall.sqrMagnitude - proj * proj;
                    if (perpSq >= twoRSq)
                        continue;

                    float hitDist = proj - Mathf.Sqrt(Mathf.Max(0f, twoRSq - perpSq));
                    if (hitDist >= 0f && hitDist < bestBallDist && hitDist <= maxDistance)
                    {
                        bestBallDist = hitDist;
                        bestBall = b;
                    }
                }
            }

            // 2. Tìm giao điểm đầu tiên với thành băng bàn (bỏ qua các bi, trigger lỗ và mặt nỉ) — Zero-GC với SphereCastNonAlloc
            // Dùng đúng bán kính thực radius (1.0R) và lọc pháp tuyến phẳng chuẩn giống hệt HandleCushionCollisionResponse
            float bestCushionDist = float.MaxValue;
            Vector3 bestCushionNormal = Vector3.zero;
            bool bestIsPocketFacing = false;

            int hitCount = UnityEngine.Physics.SphereCastNonAlloc(origin, radius, dir, sphereCastHits, maxDistance,
                ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < hitCount; i++)
            {
                var h = sphereCastHits[i];
                if (h.collider == null) continue;
                if (h.distance <= 0.0001f || h.distance >= bestCushionDist) continue;

                // Đã giải giao điểm chính xác 2R cho bi ở bước 1 nên bỏ qua collider của bi tại đây
                if (h.collider.GetComponentInParent<BallController>() != null) continue;

                // Chuẩn hóa pháp tuyến mặt phẳng của băng thẳng / má lỗ và loại bỏ mặt cắt đầu hồi (end-cap)
                if (!BallController.TryResolveCushionPlanarNormal(h.collider, h.normal, out Vector3 planarNormal, out bool pocketFacing))
                    continue;

                // Chỉ nhận va chạm khi tia ngắm thực sự lao vào bề mặt băng (hướng ngược pháp tuyến: dot < -0.02f)
                if (Vector3.Dot(dir, planarNormal) >= -0.02f)
                    continue;

                bestCushionDist = h.distance;
                bestCushionNormal = planarNormal;
                bestIsPocketFacing = pocketFacing;
            }

            // 3. Chọn vật cản gần hơn giữa Bi mục tiêu và Băng bàn
            if (bestBall != null && bestBallDist <= bestCushionDist)
            {
                distance = bestBallDist;
                targetBall = bestBall;
                Vector3 ghost = origin + dir * bestBallDist;
                Vector3 targetCenter = bestBall.transform.position;
                Vector3 n = new Vector3(ghost.x - targetCenter.x, 0f, ghost.z - targetCenter.z);
                normal = n.sqrMagnitude > 1e-10f ? n.normalized : -dir;
                isPocketFacing = false;
                return true;
            }

            if (bestCushionDist <= maxDistance)
            {
                distance = bestCushionDist;
                targetBall = null;
                normal = bestCushionNormal;
                isPocketFacing = bestIsPocketFacing;
                return true;
            }

            return false;
        }

        private void DrawRing(Vector3 center, float radius, float y)
        {
            int segs = OverdriveActive ? 6 : RingSegments;
            float rUse = OverdriveActive ? radius * 1.08f : radius;
            float baseAngle = 0f;
            if (OverdriveActive && cameraDirector != null)
            {
                Vector3 aim = cameraDirector.AimDirection;
                baseAngle = Mathf.Atan2(aim.z, aim.x);
            }

            ringLine.positionCount = segs;
            float outY = y + OutlineYOffset;
            if (ringOutline != null) ringOutline.positionCount = segs;

            for (int i = 0; i < segs; i++)
            {
                float a = baseAngle + (i / (float)segs) * Mathf.PI * 2f;
                float px = center.x + Mathf.Cos(a) * rUse;
                float pz = center.z + Mathf.Sin(a) * rUse;
                ringLine.SetPosition(i, new Vector3(px, y, pz));
                if (ringOutline != null)
                {
                    ringOutline.SetPosition(i, new Vector3(px, outY, pz));
                }
            }
            ringLine.enabled = true;
            if (ringOutline != null) ringOutline.enabled = true;
        }

        private static Vector3 Flat(Vector3 p, float y)
        {
            return new Vector3(p.x, y, p.z);
        }
    }
}
