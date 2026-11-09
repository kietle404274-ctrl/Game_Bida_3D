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
        /// <summary>Khoảng cách từ tâm bi cái tới tâm bi chạm ảo (Ghost Ball) để đồng bộ chiều dài Nòng Pháo Điện Từ Siêu Thanh.</summary>
        public static float OverdriveHitDistance = 0.45f;
        private bool overdriveStyleApplied;
        /// <summary>Phanh Từ Trường: ẩn tia lệch bi cái và hiển thị Thước Ngắm Khóa Điểm Dừng (Double-Octagon Brake Lock Reticle).</summary>
        public static bool MagneticAnchorActive;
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
                    // Bảng màu Pháo Điện Từ Siêu Thanh (Hyper-Railgun Plasma — Phương Án 3)
                    ApplyColorToMaterial(unifiedAimMat, Color.white);
                    ApplyColorToMaterial(outlineMat, new Color(1f, 0.22f, 0.42f, 0.88f));

                    SetLineVertexColor(pathLine, new Color(1f, 0.99f, 0.95f, 1f));
                    SetLineVertexColor(pathOutline, new Color(1f, 0.16f, 0.35f, 0.86f));

                    SetLineVertexColor(ringLine, new Color(0.74f, 0.99f, 1f, 1f));
                    SetLineVertexColor(ringOutline, new Color(0f, 0.78f, 1f, 0.90f));

                    SetLineVertexColor(targetLine, new Color(1f, 0.92f, 0.54f, 1f));
                    SetLineVertexColor(targetOutline, new Color(1f, 0.16f, 0.34f, 0.88f));

                    SetLineVertexColor(deflectLine, new Color(0.68f, 0.98f, 1f, 0.95f));
                    SetLineVertexColor(deflectOutline, new Color(0f, 0.68f, 1f, 0.78f));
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
                DisableOracleLines();
                DisableBrakeLockReticle();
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
            if (ForceHidden) return false;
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
                return;
            }

            // Mắt Thần Tiên Tri: vẽ toàn bộ chuỗi bật băng (tối đa 5 băng) của bi cái và bi mục tiêu
            if (OracleActive)
            {
                DisableBrakeLockReticle();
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

            // 1. Đường đi của bi cái
            SetSegmentWithOutline(pathLine, pathOutline, origin, ghost, drawY);

            if (!hitSomething)
            {
                DisableLineWithOutline(ringLine, ringOutline);
                DisableLineWithOutline(targetLine, targetOutline);
                DisableLineWithOutline(deflectLine, deflectOutline);
                DisableOracleLines();
                DisableBrakeLockReticle();
                return;
            }

            // 2. Vòng tròn bi cái tại điểm va chạm
            DrawRing(ghost, radius, drawY);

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
        // Mắt Thần Tiên Tri (#07): Chuỗi bật băng 5 băng chuẩn vật lý + Tia Laser 2 phổ màu + Khóa Lỗ Hoàng Kim
        // =====================================================================

        private const int OracleMaxCushions = 5;
        private const int OracleSegmentPool = 4;
        private const int OracleMarkerPool = 12;
        private const int OracleChevronPool = 6;
        private Material oracleTintMat;
        private LineRenderer[] oracleSegs, oracleSegOuts, oracleMarks, oracleMarkInners, oracleBounceArcs, oracleChevrons;
        private LineRenderer oraclePocketRing, oraclePocketRingOut, oraclePocketCrossH, oraclePocketCrossV, oraclePocketArc;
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
        private LineRenderer oraclePocketRing2, oraclePillarGlow, oraclePillarCore;
        private LineRenderer[] oraclePocketBrackets;
        private GameObject oracleRuneQuad;
        private MaterialPropertyBlock oracleRuneProps;

        // ---- Chạy thử cú đánh từng bước (giống engine) cho Mắt Thần ----
        private readonly EightBallPocketPredictor.OracleSimResult oracleSim = new EightBallPocketPredictor.OracleSimResult();
        private readonly EightBallPocketPredictor.OracleSimResult oracleSimSide = new EightBallPocketPredictor.OracleSimResult();
        private Vector3 oracleKeyDir;
        private float oracleKeyPower = -1f, oracleKeyElev, oracleKeyBalls;
        private Vector2 oracleKeyContact;
        private int oracleKeyFrame = -100;
        private bool oracleCertain, oracleNearMiss, oracleSimOk;
        private const float OracleSafetyAngleDeg = 0.15f;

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

            // Lớp an toàn: chạy thêm 2 lần với hướng cơ lệch ±0.15°, cả 3 lần cùng vào đúng lỗ mới báo "chắc chắn vào"
            if (oracleSimOk && oracleSim.TgtPocketId >= 0)
            {
                int pid = oracleSim.TgtPocketId;
                int tgt = oracleSim.TargetBallNumber;
                bool ok = true;
                for (int s = -1; s <= 1 && ok; s += 2)
                {
                    Vector3 d2 = Quaternion.Euler(0f, s * OracleSafetyAngleDeg, 0f) * dir;
                    if (!EightBallPocketPredictor.SimulateOracleShot(d2, power, contact, elev, ballManager, cfg, IgnoreBallPredicate, oracleSimSide)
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
            bool pocketShown = false;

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
                    ? Color.Lerp(new Color(1f, 0.78f, 0.05f, 1f), new Color(0.20f, 1f, 0.62f, 1f), lockPulse * 0.45f)
                    : near ? new Color(1f, 0.52f, 0.10f, 1f) : new Color(1f, 0.70f, 0.18f, 1f);
                Color tgtAura = locked ? new Color(1f, 0.80f, 0.14f, 0.34f) : new Color(1f, 0.55f, 0.10f, 0.22f);
                float tgtWidthMul = (locked ? 1.28f : 1f) * ws;

                seg = DrawStyledChain(oracleSim.TgtPts, 0, oracleSim.TgtPts.Count, seg, drawY, tgtNeon, tgtAura, tgtWidthMul);
                mark = DrawDiamondMarkers(oracleSim.TgtPts, oracleSim.TgtBounces, mark, ref arcIdx, radius * ws, drawY, tgtNeon, new Color(1f, 0.97f, 0.80f, 1f));
                DrawTargetChevrons(oracleSim.TgtPts, radius * ws, drawY + 0.0012f, Color.Lerp(tgtNeon, Color.white, 0.45f), locked);

                if (oracleSim.TgtPocketId >= 0)
                {
                    Vector3 rayEnd = oracleSim.TgtPts[oracleSim.TgtPts.Count - 1];
                    if (locked)
                    {
                        Color ringCol = Color.Lerp(new Color(1f, 0.86f, 0.22f, 1f), new Color(0.22f, 1f, 0.66f, 1f), lockPulse);
                        DrawOraclePocketBullseye(oracleSim.TgtPocketPos, drawY, ringCol, new Color(1f, 0.97f, 0.72f, 0.96f), rayEnd);
                    }
                    else
                    {
                        // Suýt vào: vào lỗ nhưng sát mép -> pháp trận màu hổ phách cảnh báo
                        DrawOraclePocketBullseye(oracleSim.TgtPocketPos, drawY, new Color(1f, 0.55f, 0.12f, 0.9f), new Color(1f, 0.80f, 0.55f, 0.8f), rayEnd);
                    }
                    pocketShown = true;
                }
                else
                {
                    Vector3 ringAt = oracleSim.TargetHitOtherBall ? oracleSim.TargetSecondContactPos : oracleSim.TgtFinalPos;
                    DrawCircle(oracleGhost2, oracleGhost2Out, ringAt, radius, drawY);
                }
            }

            if (!pocketShown && oracleSim.CuePocketId >= 0)
            {
                // Cảnh báo bi cái chết lỗ (Scratch Warning - Đỏ Tươi #FF0F0A)
                DrawOraclePocketBullseye(oracleSim.CuePocketPos, drawY, new Color(1.0f, 0.06f, 0.04f, 1.0f), new Color(1.0f, 0.25f, 0.08f, 0.96f),
                    oracleSim.CuePts[oracleSim.CuePts.Count - 1], true);
                pocketShown = true;
            }

            OracleTargetBallNumber = hasTarget ? oracleSim.TargetBallNumber : 0;
            OracleTotalBounces = oracleSim.CueBounces.Count + oracleSim.TgtBounces.Count;
            OracleTargetPocketed = hasTarget && oracleCertain;
            OracleNearMiss = hasTarget && oracleNearMiss;

            if (!pocketShown) DisableOraclePocketBullseye();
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
        /// Pháp Trận Khóa Lỗ 3D nổi TRÊN MẶT THÀNH BĂNG (drawY + 0.064m) để không bị thành băng / ốp lỗ che khuất:
        /// đĩa cổ ngữ xoay, 2 vòng hào quang xoay ngược chiều, thập tự, 4 ngàm khóa co giãn và cột sáng nối từ tia dưới mặt nỉ lên.
        /// Khi isScratchWarning = true (bi cái chết lỗ), chuyển sang Pháp Trận Đỏ Tươi Cảnh Báo Nguy Hiểm (#FF0F0A) với nhịp đập gấp.
        /// </summary>
        private void DrawOraclePocketBullseye(Vector3 center, float drawY, Color mainCol, Color innerCol, Vector3 rayEnd, bool isScratchWarning = false)
        {
            float t = Time.time;
            float pulseSpeed = isScratchWarning ? 15f : 9f;
            float pulse = 0.5f + 0.5f * Mathf.Sin(t * pulseSpeed);
            float y = drawY + OracleRailElevation;
            float outerR = Mathf.Lerp(0.074f, 0.082f, pulse);
            float innerR = 0.050f;

            SetLineVertexColor(oraclePocketRing, mainCol);
            SetLineVertexColor(oraclePocketRingOut, innerCol);
            DrawCircle(oraclePocketRing, null, center, outerR, y);
            DrawCircle(oraclePocketRingOut, null, center, innerR, y + 0.0004f);

            if (oraclePocketCrossH != null && oraclePocketCrossV != null)
            {
                float crossR = outerR * 1.22f;
                float a0 = t * (isScratchWarning ? 1.15f : 0.6f);
                Vector3 ax = new Vector3(Mathf.Cos(a0), 0f, Mathf.Sin(a0)) * crossR;
                Vector3 az = new Vector3(-ax.z, 0f, ax.x);
                Color crossCol = isScratchWarning ? mainCol : innerCol;
                SetLineVertexColor(oraclePocketCrossH, crossCol);
                SetLineVertexColor(oraclePocketCrossV, crossCol);
                oraclePocketCrossH.positionCount = 2;
                oraclePocketCrossH.SetPosition(0, new Vector3(center.x - ax.x, y + 0.0006f, center.z - ax.z));
                oraclePocketCrossH.SetPosition(1, new Vector3(center.x + ax.x, y + 0.0006f, center.z + ax.z));
                oraclePocketCrossH.enabled = true;
                oraclePocketCrossV.positionCount = 2;
                oraclePocketCrossV.SetPosition(0, new Vector3(center.x - az.x, y + 0.0006f, center.z - az.z));
                oraclePocketCrossV.SetPosition(1, new Vector3(center.x + az.x, y + 0.0006f, center.z + az.z));
                oraclePocketCrossV.enabled = true;
            }

            // Cung hào quang ngoài (xoay xuôi) và cung trong (xoay ngược)
            DrawArc(oraclePocketArc, center, outerR * 1.30f, y, t * 2.4f, Mathf.PI * 1.25f, mainCol);
            DrawArc(oraclePocketRing2, center, innerR * 1.28f, y + 0.0003f, -t * 3.2f, Mathf.PI * 0.85f, innerCol);

            // 4 ngàm khóa tâm co giãn chỉ thẳng vào tâm lỗ
            if (oraclePocketBrackets != null)
            {
                float br = outerR * 1.55f + 0.012f * pulse;
                float wing = 0.016f;
                Color bracketCol = isScratchWarning
                    ? new Color(1.0f, 0.14f, 0.06f, 1.0f)
                    : Color.Lerp(mainCol, Color.white, 0.25f);
                for (int i = 0; i < oraclePocketBrackets.Length; i++)
                {
                    var lr = oraclePocketBrackets[i];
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
            if (oraclePillarGlow != null)
            {
                oraclePillarGlow.positionCount = 2;
                oraclePillarGlow.startWidth = lineWidth * 3.6f;
                oraclePillarGlow.endWidth = lineWidth * 6.0f;
                oraclePillarGlow.startColor = new Color(mainCol.r, mainCol.g, mainCol.b, isScratchWarning ? 0.28f : 0.15f);
                oraclePillarGlow.endColor = new Color(mainCol.r, mainCol.g, mainCol.b, (isScratchWarning ? 0.62f : 0.42f) + 0.2f * pulse);
                oraclePillarGlow.SetPosition(0, low);
                oraclePillarGlow.SetPosition(1, high);
                oraclePillarGlow.enabled = true;
            }
            if (oraclePillarCore != null)
            {
                oraclePillarCore.positionCount = 2;
                oraclePillarCore.startWidth = lineWidth * 0.6f;
                oraclePillarCore.endWidth = lineWidth * 1.0f;
                oraclePillarCore.startColor = isScratchWarning ? new Color(1f, 0.22f, 0.10f, 0.55f) : new Color(1f, 1f, 1f, 0.35f);
                oraclePillarCore.endColor = isScratchWarning ? new Color(1f, 0.12f, 0.06f, 0.98f) : new Color(1f, 1f, 0.92f, 0.95f);
                oraclePillarCore.SetPosition(0, low);
                oraclePillarCore.SetPosition(1, high);
                oraclePillarCore.enabled = true;
            }

            // Đĩa Pháp Trận Cổ Ngữ xoay trên mặt thành băng
            if (oracleRuneQuad != null)
            {
                float s = 0.20f + 0.012f * pulse;
                oracleRuneQuad.transform.position = new Vector3(center.x, y - 0.0004f, center.z);
                oracleRuneQuad.transform.rotation = Quaternion.Euler(90f, t * (isScratchWarning ? -65f : 40f), 0f);
                oracleRuneQuad.transform.localScale = new Vector3(s, s, 1f);
                var mr = oracleRuneQuad.GetComponent<MeshRenderer>();
                if (mr != null)
                {
                    Material targetMat = isScratchWarning
                        ? Skills.SkillFx.GetOracleScratchRuneCircleMaterial()
                        : Skills.SkillFx.GetOracleRuneCircleMaterial();
                    if (mr.sharedMaterial != targetMat) mr.sharedMaterial = targetMat;

                    if (oracleRuneProps == null) oracleRuneProps = new MaterialPropertyBlock();
                    mr.GetPropertyBlock(oracleRuneProps);
                    Color runeTint = isScratchWarning
                        ? new Color(1.0f, 0.12f, 0.08f, 0.96f)
                        : new Color(Mathf.Lerp(mainCol.r, 1f, 0.3f), Mathf.Lerp(mainCol.g, 1f, 0.3f), Mathf.Lerp(mainCol.b, 1f, 0.3f), 0.92f);
                    oracleRuneProps.SetColor("_Color", runeTint);
                    mr.SetPropertyBlock(oracleRuneProps);
                }
                if (!oracleRuneQuad.activeSelf) oracleRuneQuad.SetActive(true);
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

        private void DisableOraclePocketBullseye()
        {
            DisableLineWithOutline(oraclePocketRing, oraclePocketRingOut);
            if (oraclePocketCrossH != null) oraclePocketCrossH.enabled = false;
            if (oraclePocketCrossV != null) oraclePocketCrossV.enabled = false;
            if (oraclePocketArc != null) oraclePocketArc.enabled = false;
            if (oraclePocketRing2 != null) oraclePocketRing2.enabled = false;
            if (oraclePillarGlow != null) oraclePillarGlow.enabled = false;
            if (oraclePillarCore != null) oraclePillarCore.enabled = false;
            if (oraclePocketBrackets != null)
            {
                for (int i = 0; i < oraclePocketBrackets.Length; i++)
                    if (oraclePocketBrackets[i] != null) oraclePocketBrackets[i].enabled = false;
            }
            if (oracleRuneQuad != null && oracleRuneQuad.activeSelf) oracleRuneQuad.SetActive(false);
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
            oraclePocketRingOut = CreateLine("AimGuide_OraclePocket_Inner", oracleTintMat, Color.white, lineWidth * 1.1f, 28, true, 6);
            oraclePocketRing = CreateLine("AimGuide_OraclePocket_Outer", oracleTintMat, aimColor, lineWidth * 1.65f, 28, true, 6);
            oraclePocketRing2 = CreateLine("AimGuide_OraclePocket_Arc2", oracleTintMat, Color.white, lineWidth * 1.0f, 18, false, 6);
            oraclePocketCrossH = CreateLine("AimGuide_OraclePocket_CrossH", oracleTintMat, Color.white, lineWidth * 0.75f, 2, false, 6);
            oraclePocketCrossV = CreateLine("AimGuide_OraclePocket_CrossV", oracleTintMat, Color.white, lineWidth * 0.75f, 2, false, 6);
            oraclePocketArc = CreateLine("AimGuide_OraclePocket_Arc", oracleTintMat, aimColor, lineWidth * 1.3f, 18, false, 6);
            oraclePocketBrackets = new LineRenderer[4];
            for (int i = 0; i < 4; i++)
            {
                oraclePocketBrackets[i] = CreateLine("AimGuide_OraclePocket_Bracket_" + i, oracleTintMat, Color.white, lineWidth * 1.2f, 3, false, 6);
            }
            oraclePillarGlow = CreateLine("AimGuide_OraclePocket_PillarGlow", oracleGlowMat, aimColor, lineWidth * 4f, 2, false, 5);
            oraclePillarGlow.textureMode = LineTextureMode.Stretch;
            oraclePillarCore = CreateLine("AimGuide_OraclePocket_PillarCore", oracleTintMat, Color.white, lineWidth, 2, false, 6);

            oracleRuneQuad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            oracleRuneQuad.name = "AimGuide_OraclePocket_RuneCircle";
            var col = oracleRuneQuad.GetComponent<Collider>();
            if (col != null) Destroy(col);
            oracleRuneQuad.transform.SetParent(transform, false);
            var rmr = oracleRuneQuad.GetComponent<MeshRenderer>();
            if (rmr != null)
            {
                rmr.sharedMaterial = Game.Billiards.Skills.SkillFx.GetOracleRuneCircleMaterial();
                rmr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                rmr.receiveShadows = false;
                rmr.sortingOrder = 4;
            }
            oracleRuneQuad.SetActive(false);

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
