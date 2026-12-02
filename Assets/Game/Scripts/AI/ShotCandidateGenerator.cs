using System;
using System.Collections.Generic;
using UnityEngine;
using Game.Billiards.Core;
using Game.Billiards.Match;
using Game.Billiards.Physics;

namespace Game.Billiards.AI
{
    public static class ShotCandidateGenerator
    {
        public const float BALL_RADIUS = 0.02855f;
        public const float BALL_DIAMETER = 2f * BALL_RADIUS; // 0.0571m
        private const float MAX_LAUNCH_SPEED = 1.0f / 0.17f; // ~5.882 m/s (MaxShotImpulse / BallMass)
        private const float ROLLING_DECEL = 0.015f * 9.81f;  // ~0.14715 m/s^2 (DefaultPhysicsConfig.RollingResistance * g)
        private const float BALL_RESTITUTION_TRANSFER = 0.975f; // 0.5 * (1 + 0.95)
        private const float MAX_CONTACT_OFFSET = 0.6f;

        /// <summary>
        /// Tính lực bắn tối ưu (0..1) theo năng lượng vật lý thực tế của bàn bida:
        /// - Đủ vận tốc cho bi mục tiêu đi hết quãng đường tới lỗ và rơi êm vào lòng lỗ (không dừng hụt sát miệng lỗ).
        /// - Bù đúng cos(góc cắt) cho cả bi gần lỗ lẫn bi xa.
        /// - Bù hao tốc do ma sát trượt pha đầu (sliding -> rolling), xoáy trô/cù-lê và offsetSpeedLoss của ShotExecutor.
        /// </summary>
        public static float ComputeRequiredPotPower(
            float distCueToGhost,
            float distTargetToPocket,
            float cutCos,
            Vector2 spin,
            float minPower = 0.18f,
            float maxPower = 0.78f)
        {
            float arriveSpeed = (distTargetToPocket < 0.25f)
                ? 0.48f
                : Mathf.Lerp(0.56f, 0.80f, Mathf.Clamp01((distTargetToPocket - 0.25f) / 1.35f));

            // Vận tốc bi mục tiêu cần nhận ngay sau va chạm
            float vTargetNeeded = Mathf.Sqrt(arriveSpeed * arriveSpeed + 2f * ROLLING_DECEL * Mathf.Max(0f, distTargetToPocket));

            // Quy ngược vận tốc bi cái ngay trước điểm chạm theo đúng góc cắt
            float effectiveCos = Mathf.Clamp(cutCos, 0.28f, 1f);
            float vCueAtHit = vTargetNeeded / (BALL_RESTITUTION_TRANSFER * effectiveCos);

            // Hao tốc trong pha trượt đầu tiên (center ball -> 5/7 v0; backspin kéo hãm mạnh hơn; topspin giữ tốc tốt hơn)
            Vector2 clampedSpin = Vector2.ClampMagnitude(spin, 1f);
            float by = clampedSpin.y * MAX_CONTACT_OFFSET;
            float pureRollRatio = Mathf.Clamp((5f + 5f * by) / 7f, 0.44f, 0.98f);
            float slideFactor = Mathf.Clamp01(distCueToGhost / 0.55f);
            float speedRetention = Mathf.Lerp(1f, pureRollRatio, slideFactor * 0.85f);

            float vCueBeforeSlide = vCueAtHit / Mathf.Max(0.42f, speedRetention);
            float vLaunchNeeded = Mathf.Sqrt(vCueBeforeSlide * vCueBeforeSlide + 2f * ROLLING_DECEL * Mathf.Max(0f, distCueToGhost));

            // Bù hao tốc do đánh lệch tâm trong ShotExecutor (launchVelocity /= 1 + b^2)
            float bSqr = (clampedSpin * MAX_CONTACT_OFFSET).sqrMagnitude;
            vLaunchNeeded *= (1f + bSqr);

            // Hệ số an toàn 1.12x để tránh trường hợp bi dừng mấp mé miệng lỗ
            float power = (vLaunchNeeded * 1.12f) / MAX_LAUNCH_SPEED;
            return Mathf.Clamp(power, minPower, maxPower);
        }

        public static List<ShotCandidate> GenerateAllPotCandidates(
            Vector3 cueBallPos, 
            MatchState state, 
            BallManager ballManager, 
            TableWrapper tableWrapper, 
            AIDifficultyProfile profile)
        {
            List<ShotCandidate> candidates = new List<ShotCandidate>();
            if (state == null || ballManager == null) return candidates;

            List<int> targetBalls = TableStateAnalyzer.GetLegalTargetBalls(state, ballManager);
            Vector3[] pockets = TableStateAnalyzer.GetPocketPositions(tableWrapper);

            float maxAngle = (profile != null) ? profile.maxCutAngleDegrees : 65f;

            for (int t = 0; t < targetBalls.Count; t++)
            {
                int ballNum = targetBalls[t];
                var ball = ballManager.GetBall(ballNum);
                if (ball == null) continue;

                Vector3 targetPos = ball.transform.position;

                for (int p = 0; p < pockets.Length; p++)
                {
                    Vector3 pocketPos = pockets[p];
                    var candidate = EvaluatePotPair(cueBallPos, targetPos, pocketPos, ballNum, p, ballManager, tableWrapper, maxAngle, profile, state);
                    if (candidate != null)
                    {
                        candidates.Add(candidate);

                        // Hard AI: Sinh thêm các biến thể điều bi cái (Follow - ép tới / Draw - kéo về)
                        // Giúp AI chủ động chọn spin và lực để điều bi cái vào vị trí tối ưu cho bi tiếp theo
                        if (profile != null && profile.difficulty == AIDifficulty.Hard && profile.usePositionPlay && candidate.potFeasibility >= 0.20f)
                        {
                            float cutCos = Mathf.Cos(candidate.cutAngleDegrees * Mathf.Deg2Rad);

                            // 1. Biến thể Follow (Cu-lê / Topspin): Bi cái cuộn tới trước sau va chạm
                            ShotCandidate followCandidate = candidate.Clone();
                            followCandidate.estimatedSpin = new Vector2(0f, 0.50f);
                            followCandidate.estimatedPower01 = ComputeRequiredPotPower(
                                candidate.cueToGhostDistance, candidate.targetToPocketDistance, cutCos,
                                followCandidate.estimatedSpin, 0.20f, 0.78f);
                            followCandidate.cueBallPositionScore = PositionPlayPredictor.EvaluatePositionQuality(followCandidate, state, ballManager, tableWrapper);
                            candidates.Add(followCandidate);

                            // 2. Biến thể Draw (Trô / Backspin): Bi cái giật lùi về sau va chạm
                            ShotCandidate drawCandidate = candidate.Clone();
                            drawCandidate.estimatedSpin = new Vector2(0f, -0.65f);
                            drawCandidate.estimatedPower01 = ComputeRequiredPotPower(
                                candidate.cueToGhostDistance, candidate.targetToPocketDistance, cutCos,
                                drawCandidate.estimatedSpin, 0.24f, 0.80f);
                            drawCandidate.cueBallPositionScore = PositionPlayPredictor.EvaluatePositionQuality(drawCandidate, state, ballManager, tableWrapper);
                            candidates.Add(drawCandidate);
                        }
                    }
                }
            }

            return candidates;
        }

        public static ShotCandidate EvaluatePotPair(
            Vector3 cuePos, 
            Vector3 targetPos, 
            Vector3 pocketPos, 
            int targetBallNum, 
            int pocketId, 
            BallManager ballManager, 
            TableWrapper table, 
            float maxCutAngle,
            AIDifficultyProfile profile = null,
            MatchState state = null)
        {
            Vector3 targetToPocket = new Vector3(pocketPos.x - targetPos.x, 0f, pocketPos.z - targetPos.z);
            float distTargetToPocket = targetToPocket.magnitude;
            if (distTargetToPocket < 0.01f) return null;

            Vector3 targetDir = targetToPocket.normalized;

            // Kiểm tra góc vào miệng lỗ: nếu góc quá chéo so với miệng lỗ, bi sẽ bị má lỗ (facing jaws) chặn lại
            if (!TableStateAnalyzer.IsPocketAngleAcceptable(pocketId, targetDir))
            {
                return null;
            }

            // 1. Tính toán vị trí Ghost-ball: lùi lại đúng 1 đường kính bi theo hướng ngược với lỗ
            Vector3 ghostPos = targetPos - targetDir * BALL_DIAMETER;

            // Kiểm tra ghostPos có nằm trong mặt bàn không
            if (table != null && !table.IsInsidePlayArea(ghostPos, -0.02f))
            {
                return null;
            }

            // 2. Hướng ngắm từ Bi Cái tới Ghost Ball
            Vector3 cueToGhost = new Vector3(ghostPos.x - cuePos.x, 0f, ghostPos.z - cuePos.z);
            float distCueToGhost = cueToGhost.magnitude;
            if (distCueToGhost < 0.01f) return null;

            Vector3 aimDir = cueToGhost.normalized;

            // 3. Tính góc cắt (Cut Angle)
            float dot = Vector3.Dot(aimDir, targetDir);
            if (dot <= 0.05f) // Góc quá lớn (> 87 độ) hoặc đập ngược lại
            {
                return null;
            }

            float cutAngleDeg = Mathf.Acos(Mathf.Clamp(dot, -1f, 1f)) * Mathf.Rad2Deg;
            if (cutAngleDeg > maxCutAngle)
            {
                return null;
            }

            // 4. Kiểm tra độ thông thoáng (Clearance) của 2 hành lang:
            // Hành lang 1: Cue -> Ghost
            int[] ignoredCuePath = new int[] { 0, targetBallNum };
            float cueClearance = PathClearanceChecker.CalculateClearanceScore(cuePos, ghostPos, ignoredCuePath, ballManager);
            if (cueClearance <= 0f)
            {
                return null; // Bị bi khác chặn đường ngắm
            }

            // Hành lang 2: Target -> Pocket
            int[] ignoredTargetPath = new int[] { targetBallNum };
            float targetClearance = PathClearanceChecker.CalculateClearanceScore(targetPos, pocketPos, ignoredTargetPath, ballManager);
            if (targetClearance <= 0f)
            {
                return null; // Bị bi khác chặn đường vào lỗ
            }

            // 5. Tính toán các thành phần điểm hình học - ĐẶC BIỆT ƯU TIÊN BI GẦN LỖ:
            // Điểm khoảng cách từ bi mục tiêu tới lỗ (Pocket Proximity Score):
            // Bi mớm lỗ (< 22cm) điểm tuyệt đối 1.0; bi gần lỗ (< 45cm) điểm 0.85 - 0.95
            float pocketDistScore = Mathf.Clamp01(1f - (distTargetToPocket / 1.35f));
            if (distTargetToPocket < 0.22f)
            {
                pocketDistScore = 1.0f; // Bi mớm lỗ (Hanger duck)
            }
            else if (distTargetToPocket < 0.45f)
            {
                pocketDistScore = Mathf.Lerp(0.85f, 1.0f, (0.45f - distTargetToPocket) / 0.23f);
            }

            // Điểm khoảng cách từ bi cái tới ghost ball
            float cueDistScore = Mathf.Clamp01(1f - (distCueToGhost / 2.0f));

            // Điểm khoảng cách tổng hợp: khoảng cách bi-tới-lỗ chiếm tới 75%
            float distanceScore = (pocketDistScore * 0.75f) + (cueDistScore * 0.25f);

            // Điểm góc cắt: Bi ở sát lỗ có dung sai góc tiếp nhận lớn hơn rất nhiều so với bi xa
            float cutAngleTolerance = (distTargetToPocket < 0.30f) ? 80f : 65f;
            float angleScore = Mathf.Clamp01(1f - (cutAngleDeg / cutAngleTolerance));

            float clearanceScore = (cueClearance * 0.5f) + (targetClearance * 0.5f);

            // Nguy cơ rơi bi cái (Scratch Risk): đường văng của bi cái sau va chạm theo tiếp tuyến 90 độ
            Vector3 cueTangentDir = Vector3.Cross(Vector3.up, targetDir);
            if (Vector3.Dot(cueTangentDir, aimDir) < 0f)
            {
                cueTangentDir = -cueTangentDir;
            }

            float foulRisk = EvaluateScratchRisk(ghostPos, cueTangentDir, table);

            // Tự động tính Ép-phê (Smart Spin) TRƯỚC khi tính lực để lực bắn bù chính xác hao tốc do xoáy trô/lệch tâm
            Vector2 smartSpin = Vector2.zero;
            if (profile != null && profile.allowSmartSpin)
            {
                // Cú đánh gần như thẳng (< 18 độ): Bi cái dễ trôi theo bi mục tiêu vào cùng một lỗ
                if (cutAngleDeg < 18f && distCueToGhost < 1.0f)
                {
                    smartSpin = new Vector2(0f, -0.45f); // Trô nhẹ giữ bi cái lại
                }
                else if (foulRisk > 0.35f)
                {
                    smartSpin = new Vector2(0f, -0.55f); // Trô mạnh hãm đà văng vào lỗ
                }
            }

            // 6. Tính lực đánh (Power 0..1) theo năng lượng vật lý thực tế (đủ lực vào lỗ ở mọi góc cắt & có bù xoáy)
            float estimatedPower = ComputeRequiredPotPower(
                distCueToGhost,
                distTargetToPocket,
                dot,
                smartSpin,
                minPower: (distTargetToPocket < 0.25f && cutAngleDeg < 30f) ? 0.17f : 0.20f,
                maxPower: 0.78f);

            // Khả thi ăn bi (Pot Feasibility):
            // Bi gần lỗ (pocketDistScore cao) + góc không quá gắt + thoáng -> Khả thi ăn cực cao
            float potFeasibility = Mathf.Clamp01(pocketDistScore * 0.45f + angleScore * 0.30f + clearanceScore * 0.25f);

            // Thưởng lớn cho bi mớm miệng lỗ (Hanger bonus): gần như 100% ăn bi!
            if (distTargetToPocket < 0.25f && targetClearance > 0.8f)
            {
                potFeasibility = Mathf.Max(potFeasibility, 0.96f);
            }

            ShotCandidate candidate = new ShotCandidate
            {
                shotType = AIShotType.DirectPot,
                targetBallNumber = targetBallNum,
                targetPocketId = pocketId,
                targetPocketPosition = pocketPos,
                ghostBallPosition = ghostPos,
                targetBallPosition = targetPos,
                cueBallPosition = cuePos,
                aimDirection = aimDir,
                cutAngleDegrees = cutAngleDeg,
                cueToGhostDistance = distCueToGhost,
                targetToPocketDistance = distTargetToPocket,
                estimatedPower01 = estimatedPower,
                estimatedSpin = smartSpin,
                isSafety = false,
                isLegalBreak = false,
                potFeasibility = potFeasibility,
                angleScore = angleScore,
                distanceScore = distanceScore,
                clearanceScore = clearanceScore,
                cueBallPositionScore = 0.5f,
                safetyScore = 0f,
                foulRisk = foulRisk
            };

            // Dự đoán thế bi tiếp theo (Position Play) cho cấp độ Khó
            if (profile != null && profile.usePositionPlay && state != null)
            {
                candidate.cueBallPositionScore = PositionPlayPredictor.EvaluatePositionQuality(candidate, state, ballManager, table);
            }

            return candidate;
        }

        public static List<ShotCandidate> GenerateComboCandidates(
            Vector3 cuePos, 
            MatchState state, 
            BallManager ballManager, 
            TableWrapper tableWrapper, 
            AIDifficultyProfile profile)
        {
            List<ShotCandidate> combos = new List<ShotCandidate>();
            if (state == null || ballManager == null || profile == null || !profile.allowComboShots) 
                return combos;

            List<int> legalFirstBalls = TableStateAnalyzer.GetLegalTargetBalls(state, ballManager);
            Vector3[] pockets = TableStateAnalyzer.GetPocketPositions(tableWrapper);

            // Danh sách bi thứ 2 (bi B) có thể rơi vào lỗ:
            List<int> eligibleSecondBalls = new List<int>();
            if (state.tableOpen || state.CurrentShooterGroup == PlayerGroup.Open)
            {
                for (int b = 1; b <= 15; b++) if (b != 8) eligibleSecondBalls.Add(b);
            }
            else
            {
                int start = (state.CurrentShooterGroup == PlayerGroup.Solids) ? 1 : 9;
                for (int b = start; b <= start + 6; b++) eligibleSecondBalls.Add(b);
                if (legalFirstBalls.Count == 1 && legalFirstBalls[0] == 8)
                {
                    eligibleSecondBalls.Add(8);
                }
            }

            for (int i = 0; i < legalFirstBalls.Count; i++)
            {
                int ballA = legalFirstBalls[i];
                var bA = ballManager.GetBall(ballA);
                if (bA == null || bA.IsPocketed || !bA.gameObject.activeInHierarchy) continue;
                Vector3 posA = bA.transform.position;

                for (int j = 0; j < eligibleSecondBalls.Count; j++)
                {
                    int ballB = eligibleSecondBalls[j];
                    if (ballB == ballA) continue;
                    var bB = ballManager.GetBall(ballB);
                    if (bB == null || bB.IsPocketed || !bB.gameObject.activeInHierarchy) continue;
                    Vector3 posB = bB.transform.position;

                    float distAB = Vector2.Distance(new Vector2(posA.x, posA.z), new Vector2(posB.x, posB.z));
                    if (distAB > 1.2f || distAB < BALL_DIAMETER * 0.95f) continue;

                    for (int p = 0; p < pockets.Length; p++)
                    {
                        Vector3 pocketPos = pockets[p];
                        Vector3 toPocket = (pocketPos - posB);
                        toPocket.y = 0f;
                        float distBToPocket = toPocket.magnitude;
                        if (distBToPocket < 0.05f) continue;
                        Vector3 dirBToPocket = toPocket.normalized;
                        if (!TableStateAnalyzer.IsPocketAngleAcceptable(p, dirBToPocket))
                            continue;

                        Vector3 ghostB = posB - dirBToPocket * BALL_DIAMETER;
                        
                        if (!PathClearanceChecker.IsSegmentClear(posB, pocketPos, PathClearanceChecker.MIN_CLEARANCE_RADIUS, new int[] { ballB }, ballManager, out _))
                            continue;

                        Vector3 toGhostB = (ghostB - posA);
                        toGhostB.y = 0f;
                        float distAToGhostB = toGhostB.magnitude;
                        if (distAToGhostB < 0.05f) continue;
                        Vector3 dirAToGhostB = toGhostB.normalized;

                        float dotAB = Vector3.Dot(dirAToGhostB, dirBToPocket);
                        if (dotAB < 0.70f) continue; // Góc cắt A->B không quá 45 độ

                        if (!PathClearanceChecker.IsSegmentClear(posA, ghostB, PathClearanceChecker.MIN_CLEARANCE_RADIUS, new int[] { ballA, ballB }, ballManager, out _))
                            continue;

                        Vector3 ghostA = posA - dirAToGhostB * BALL_DIAMETER;

                        Vector3 toGhostA = (ghostA - cuePos);
                        toGhostA.y = 0f;
                        float distCueToGhostA = toGhostA.magnitude;
                        if (distCueToGhostA < 0.05f) continue;
                        Vector3 aimDir = toGhostA.normalized;

                        float dotCueA = Vector3.Dot(aimDir, dirAToGhostB);
                        if (dotCueA < 0.70f) continue; // Góc cắt Cue->A không quá 45 độ

                        if (!PathClearanceChecker.IsSegmentClear(cuePos, ghostA, PathClearanceChecker.MIN_CLEARANCE_RADIUS, new int[] { 0, ballA }, ballManager, out _))
                            continue;

                        float totalDist = distCueToGhostA + distAToGhostB + distBToPocket;
                        // Tính lực đánh Combo theo năng lượng vật lý qua 2 lần truyền xung lực (Cue->A và A->B)
                        float combinedCos = Mathf.Clamp(dotCueA * dotAB * BALL_RESTITUTION_TRANSFER, 0.32f, 1f);
                        float power = ComputeRequiredPotPower(
                            distCueToGhostA + distAToGhostB * 0.5f,
                            distAToGhostB * 0.5f + distBToPocket,
                            combinedCos,
                            Vector2.zero,
                            0.30f,
                            0.78f);

                        float angleScore = (dotAB + dotCueA) * 0.5f;
                        float distScore = Mathf.Clamp01(1f - totalDist / 2.8f);
                        float comboFeasibility = angleScore * 0.6f + distScore * 0.4f;

                        var comboCandidate = new ShotCandidate
                        {
                            shotType = AIShotType.Combination,
                            targetBallNumber = ballB,
                            intermediateBallNumber = ballA,
                            targetPocketId = p,
                            targetPocketPosition = pocketPos,
                            targetBallPosition = posB,
                            ghostBallPosition = ghostA,
                            cueBallPosition = cuePos,
                            aimDirection = aimDir,
                            cutAngleDegrees = Mathf.Acos(Mathf.Clamp(dotCueA, -1f, 1f)) * Mathf.Rad2Deg,
                            cueToGhostDistance = distCueToGhostA,
                            targetToPocketDistance = distBToPocket,
                            estimatedPower01 = power,
                            estimatedSpin = Vector2.zero,
                            isSafety = false,
                            isLegalBreak = false,
                            potFeasibility = comboFeasibility * 0.85f,
                            angleScore = angleScore,
                            distanceScore = distScore,
                            clearanceScore = 0.8f,
                            cueBallPositionScore = 0.5f,
                            safetyScore = 0f,
                            foulRisk = 0.05f,
                            finalUtilityScore = comboFeasibility * 0.75f
                        };

                        if (profile.usePositionPlay && state != null)
                        {
                            comboCandidate.cueBallPositionScore = PositionPlayPredictor.EvaluatePositionQuality(comboCandidate, state, ballManager, tableWrapper);
                        }

                        combos.Add(comboCandidate);
                    }
                }
            }

            return combos;
        }

        private struct BankRailSegment
        {
            public bool isXAxis;
            public float railCoord;
            public float minOther;
            public float maxOther;
            public Vector3 normal;
        }

        /// <summary>
        /// Giải chính xác tọa độ tâm bi chạm băng (bouncePoint) cho cú Bank Shot / Kick Shot
        /// dựa trên mặt phẳng tâm bi (railFaceCoord ± R) và mô hình xung lực nảy băng thực tế
        /// (BallController.ComputeCushionBounceImpulseStatic) thay vì ảnh gương lý tưởng 1:1.
        /// </summary>
        public static bool SolveCushionBouncePoint(
            Vector3 startPos,
            Vector3 endPos,
            bool isXAxis,
            float railFaceCoord,
            Vector3 railNormal,
            float minOther,
            float maxOther,
            PhysicsConfig config,
            float approxArrivalSpeed,
            out Vector3 bouncePoint)
        {
            bouncePoint = Vector3.zero;
            float normalSign = isXAxis ? railNormal.x : railNormal.z;
            float railCenterCoord = railFaceCoord + normalSign * BALL_RADIUS;

            float d1 = isXAxis ? (startPos.x - railCenterCoord) * railNormal.x : (startPos.z - railCenterCoord) * railNormal.z;
            float d2 = isXAxis ? (endPos.x - railCenterCoord) * railNormal.x : (endPos.z - railCenterCoord) * railNormal.z;
            if (d1 < 0.008f || d2 < 0.01f)
                return false;

            float sOther = isXAxis ? startPos.z : startPos.x;
            float eOther = isXAxis ? endPos.z : endPos.x;

            // Tỉ lệ mở rộng góc phản xạ thực tế do e_cushion ≈ 0.56 < 1 (tan_out / tan_in ≈ 1.48)
            const float angleRatio = 1.48f;
            float weight = d1 / (d1 + angleRatio * d2);
            float hitOther = Mathf.Lerp(sOther, eOther, weight);

            if (config != null)
            {
                float r = config.BallRadius;
                float m = config.BallMass;
                float speed = Mathf.Max(0.45f, approxArrivalSpeed);
                float lastErr = 0f;

                for (int iter = 0; iter < 4; iter++)
                {
                    Vector3 bp = isXAxis
                        ? new Vector3(railCenterCoord, startPos.y, hitOther)
                        : new Vector3(hitOther, startPos.y, railCenterCoord);

                    Vector3 inVec = bp - startPos;
                    inVec.y = 0f;
                    if (inVec.sqrMagnitude < 1e-6f) return false;
                    Vector3 inDir = inVec.normalized;
                    if (Vector3.Dot(inDir, -railNormal) < 0.20f) return false;

                    Vector3 vIn = inDir * speed;
                    Vector3 wIn = new Vector3(vIn.z / r, 0f, -vIn.x / r);
                    if (!BallController.ComputeCushionBounceImpulseStatic(config, m, vIn, wIn, railNormal, false, out Vector3 vOut, out _))
                        return false;

                    float vOutNorm = Vector3.Dot(vOut, railNormal);
                    if (vOutNorm < 0.05f) return false;

                    float tTravel = d2 / vOutNorm;
                    float predOther = hitOther + (isXAxis ? vOut.z : vOut.x) * tTravel;
                    lastErr = eOther - predOther;
                    if (Mathf.Abs(lastErr) < 0.002f)
                        break;

                    hitOther += lastErr * weight;
                }

                if (Mathf.Abs(lastErr) > 0.028f)
                    return false;
            }

            if (hitOther < minOther || hitOther > maxOther)
                return false;

            bouncePoint = isXAxis
                ? new Vector3(railCenterCoord, startPos.y, hitOther)
                : new Vector3(hitOther, startPos.y, railCenterCoord);
            return true;
        }

        public static List<ShotCandidate> GenerateBankCandidates(
            Vector3 cuePos, 
            MatchState state, 
            BallManager ballManager, 
            TableWrapper tableWrapper, 
            AIDifficultyProfile profile)
        {
            List<ShotCandidate> bankCandidates = new List<ShotCandidate>();
            if (state == null || ballManager == null || profile == null || !profile.allowBankShots) 
                return bankCandidates;

            List<int> legalTargets = TableStateAnalyzer.GetLegalTargetBalls(state, ballManager);
            if (legalTargets.Count == 0) return bankCandidates;

            Vector3[] pockets = TableStateAnalyzer.GetPocketPositions(tableWrapper);
            PhysicsConfig physConfig = ballManager.PhysicsConfig;

            float footX = TableWrapper.FootCushionX;
            float headX = TableWrapper.HeadCushionX;
            float sideZ = TableWrapper.CushionHalfWidth;

            // 4 băng phẳng (tránh các miệng lỗ góc và lỗ giữa)
            BankRailSegment[] rails = new BankRailSegment[]
            {
                // Băng ngắn Foot (-X)
                new BankRailSegment { isXAxis = true, railCoord = footX, minOther = -0.41f, maxOther = 0.41f, normal = Vector3.right },
                // Băng ngắn Head (+X)
                new BankRailSegment { isXAxis = true, railCoord = headX, minOther = -0.41f, maxOther = 0.41f, normal = Vector3.left },
                // Băng dài Side (+Z), tránh lỗ giữa tại X in [-0.09, 0.09]
                new BankRailSegment { isXAxis = false, railCoord = sideZ, minOther = 0.09f, maxOther = 0.96f, normal = Vector3.back },
                new BankRailSegment { isXAxis = false, railCoord = sideZ, minOther = -0.96f, maxOther = -0.09f, normal = Vector3.back },
                // Băng dài Side (-Z)
                new BankRailSegment { isXAxis = false, railCoord = -sideZ, minOther = 0.09f, maxOther = 0.96f, normal = Vector3.forward },
                new BankRailSegment { isXAxis = false, railCoord = -sideZ, minOther = -0.96f, maxOther = -0.09f, normal = Vector3.forward },
            };

            for (int t = 0; t < legalTargets.Count; t++)
            {
                int ballNum = legalTargets[t];
                var ball = ballManager.GetBall(ballNum);
                if (ball == null || ball.IsPocketed || !ball.gameObject.activeInHierarchy) continue;

                Vector3 targetPos = ball.transform.position;

                for (int r = 0; r < rails.Length; r++)
                {
                    BankRailSegment rail = rails[r];

                    // Khoảng cách dương từ mặt băng tới bi mục tiêu (hướng vào trong bàn theo rail.normal)
                    float distToRail = rail.isXAxis
                        ? (targetPos.x - rail.railCoord) * rail.normal.x
                        : (targetPos.z - rail.railCoord) * rail.normal.z;

                    if (distToRail < BALL_RADIUS + 0.01f || distToRail > 1.25f) continue;

                    for (int p = 0; p < pockets.Length; p++)
                    {
                        Vector3 pocketPos = pockets[p];

                        // Lỗ đích phải nằm đối diện băng (trong lòng bàn theo rail.normal)
                        float pocketDistFromRail = rail.isXAxis
                            ? (pocketPos.x - rail.railCoord) * rail.normal.x
                            : (pocketPos.z - rail.railCoord) * rail.normal.z;
                        if (pocketDistFromRail < 0.25f)
                            continue;

                        if (!SolveCushionBouncePoint(
                            targetPos, pocketPos, rail.isXAxis, rail.railCoord, rail.normal,
                            rail.minOther, rail.maxOther, physConfig, 1.35f, out Vector3 bouncePoint))
                        {
                            continue;
                        }

                        // 1. Kiểm tra góc tới băng của bi mục tiêu:
                        Vector3 dirTargetToBounce = (bouncePoint - targetPos);
                        dirTargetToBounce.y = 0f;
                        if (dirTargetToBounce.sqrMagnitude < 1e-6f) continue;
                        dirTargetToBounce.Normalize();
                        float dotRailIncidence = Vector3.Dot(dirTargetToBounce, -rail.normal);
                        if (dotRailIncidence < 0.35f) continue; // Tránh góc đập quá nông vào băng

                        // 2. Kiểm tra góc dội từ điểm nảy trên băng vào miệng lỗ:
                        Vector3 dirBounceToPocket = (pocketPos - bouncePoint);
                        dirBounceToPocket.y = 0f;
                        if (dirBounceToPocket.sqrMagnitude < 1e-6f) continue;
                        dirBounceToPocket.Normalize();
                        if (!TableStateAnalyzer.IsPocketAngleAcceptable(p, dirBounceToPocket))
                            continue;

                        // 3. Tính toán vị trí Ghost Ball của bi mục tiêu
                        Vector3 ghostPos = targetPos - dirTargetToBounce * BALL_DIAMETER;
                        if (tableWrapper != null && !tableWrapper.IsInsidePlayArea(ghostPos, -0.02f))
                            continue;

                        // 4. Hướng ngắm từ Bi Cái tới Ghost Ball
                        Vector3 cueToGhost = ghostPos - cuePos;
                        cueToGhost.y = 0f;
                        float distCueToGhost = cueToGhost.magnitude;
                        if (distCueToGhost < 0.05f) continue;
                        Vector3 aimDir = cueToGhost.normalized;

                        // 5. Kiểm tra góc cắt (Cut Angle): Cú đánh băng đòi hỏi góc cắt dày (dưới 52 độ)
                        float dotCut = Vector3.Dot(aimDir, dirTargetToBounce);
                        if (dotCut < 0.62f) continue;

                        float cutAngleDeg = Mathf.Acos(Mathf.Clamp(dotCut, -1f, 1f)) * Mathf.Rad2Deg;

                        // 6. Kiểm tra độ thông thoáng của cả 3 hành lang
                        float c1 = PathClearanceChecker.CalculateClearanceScore(cuePos, ghostPos, new int[] { 0, ballNum }, ballManager);
                        if (c1 <= 0f) continue;

                        float c2 = PathClearanceChecker.CalculateClearanceScore(targetPos, bouncePoint, new int[] { ballNum }, ballManager);
                        if (c2 <= 0f) continue;

                        float c3 = PathClearanceChecker.CalculateClearanceScore(bouncePoint, pocketPos, new int[] { ballNum }, ballManager);
                        if (c3 <= 0f) continue;

                        float distTargetToBounce = Vector3.Distance(targetPos, bouncePoint);
                        float distBounceToPocket = Vector3.Distance(bouncePoint, pocketPos);
                        float totalDist = distCueToGhost + distTargetToBounce + distBounceToPocket;
                        if (totalDist > 3.2f) continue;

                        // Tính lực đánh Bank Shot bù đúng tổn hao bật băng (v_after / v_before ≈ 0.62)
                        float equivalentTargetDist = distTargetToBounce + distBounceToPocket * 2.2f;
                        float power = ComputeRequiredPotPower(
                            distCueToGhost,
                            equivalentTargetDist,
                            dotCut,
                            Vector2.zero,
                            0.36f,
                            0.78f);

                        // Giải lại điểm chạm băng lần cuối với vận tốc chạm băng thực tế từ power vừa tính
                        if (physConfig != null)
                        {
                            float estTargetArrival = Mathf.Clamp(power * MAX_LAUNCH_SPEED * 0.72f * dotCut, 0.7f, 2.6f);
                            if (SolveCushionBouncePoint(
                                targetPos, pocketPos, rail.isXAxis, rail.railCoord, rail.normal,
                                rail.minOther, rail.maxOther, physConfig, estTargetArrival, out Vector3 refinedBounce))
                            {
                                Vector3 refDirToBounce = (refinedBounce - targetPos);
                                refDirToBounce.y = 0f;
                                if (refDirToBounce.sqrMagnitude > 1e-6f)
                                {
                                    refDirToBounce.Normalize();
                                    Vector3 refGhost = targetPos - refDirToBounce * BALL_DIAMETER;
                                    Vector3 refCueToGhost = refGhost - cuePos;
                                    refCueToGhost.y = 0f;
                                    if (refCueToGhost.sqrMagnitude > 0.0025f &&
                                        (tableWrapper == null || tableWrapper.IsInsidePlayArea(refGhost, -0.02f)))
                                    {
                                        Vector3 refAim = refCueToGhost.normalized;
                                        float refDot = Vector3.Dot(refAim, refDirToBounce);
                                        if (refDot >= 0.60f &&
                                            PathClearanceChecker.CalculateClearanceScore(cuePos, refGhost, new int[] { 0, ballNum }, ballManager) > 0f &&
                                            PathClearanceChecker.CalculateClearanceScore(targetPos, refinedBounce, new int[] { ballNum }, ballManager) > 0f &&
                                            PathClearanceChecker.CalculateClearanceScore(refinedBounce, pocketPos, new int[] { ballNum }, ballManager) > 0f)
                                        {
                                            bouncePoint = refinedBounce;
                                            ghostPos = refGhost;
                                            aimDir = refAim;
                                            dotCut = refDot;
                                            cutAngleDeg = Mathf.Acos(Mathf.Clamp(dotCut, -1f, 1f)) * Mathf.Rad2Deg;
                                        }
                                    }
                                }
                            }
                        }

                        float angleScore = Mathf.Clamp01((dotCut - 0.5f) / 0.5f);
                        float distScore = Mathf.Clamp01(1f - totalDist / 3.0f);
                        float clearanceScore = (c1 * 0.4f + c2 * 0.3f + c3 * 0.3f);
                        // Hệ số 0.68f để luôn ưu tiên Direct Pot nếu có cơ hội ăn thẳng
                        float bankFeasibility = (angleScore * 0.50f + clearanceScore * 0.30f + distScore * 0.20f) * 0.68f;

                        ShotCandidate candidate = new ShotCandidate
                        {
                            shotType = AIShotType.Bank,
                            targetBallNumber = ballNum,
                            targetPocketId = p,
                            targetPocketPosition = pocketPos,
                            ghostBallPosition = ghostPos,
                            targetBallPosition = targetPos,
                            cueBallPosition = cuePos,
                            aimDirection = aimDir,
                            cutAngleDegrees = cutAngleDeg,
                            cueToGhostDistance = distCueToGhost,
                            targetToPocketDistance = distTargetToBounce + distBounceToPocket,
                            estimatedPower01 = power,
                            estimatedSpin = Vector2.zero,
                            isSafety = false,
                            isLegalBreak = false,
                            potFeasibility = bankFeasibility,
                            angleScore = angleScore,
                            distanceScore = distScore,
                            clearanceScore = clearanceScore,
                            cueBallPositionScore = 0.5f,
                            safetyScore = 0f,
                            foulRisk = 0.05f,
                            finalUtilityScore = bankFeasibility * 0.70f
                        };

                        if (profile.usePositionPlay && state != null)
                        {
                            candidate.cueBallPositionScore = PositionPlayPredictor.EvaluatePositionQuality(candidate, state, ballManager, tableWrapper);
                        }

                        bankCandidates.Add(candidate);
                    }
                }
            }

            return bankCandidates;
        }

        private static float EvaluateScratchRisk(Vector3 fromPos, Vector3 tangentDir, TableWrapper table)
        {
            if (table == null) return 0f;
            Vector3[] pockets = TableStateAnalyzer.GetPocketPositions(table);

            float highestRisk = 0f;
            for (int i = 0; i < pockets.Length; i++)
            {
                Vector3 toPocket = pockets[i] - fromPos;
                toPocket.y = 0f;
                float dist = toPocket.magnitude;
                if (dist > 0.1f)
                {
                    float alignment = Vector3.Dot(tangentDir, toPocket.normalized);
                    if (alignment > 0.85f && dist < 0.6f) // Hướng thẳng vào lỗ gần
                    {
                        float risk = alignment * (1f - (dist / 0.6f));
                        if (risk > highestRisk) highestRisk = risk;
                    }
                }
            }

            return Mathf.Clamp01(highestRisk);
        }
    }
}
