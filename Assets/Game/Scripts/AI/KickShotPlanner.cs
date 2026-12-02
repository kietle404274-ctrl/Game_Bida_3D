using System;
using System.Collections.Generic;
using UnityEngine;
using Game.Billiards.Core;
using Game.Billiards.Match;
using Game.Billiards.Physics;

namespace Game.Billiards.AI
{
    /// <summary>
    /// Thuật toán giải vây khi bị giấu bi (Snookered):
    /// Sử dụng phương pháp phản xạ ảnh gương (Mirror Method) qua 4 thành băng để tính toán
    /// đường đánh 1 băng chạm bi mục tiêu hợp lệ, đảm bảo không phạm luật No-Ball-Contact.
    /// </summary>
    public static class KickShotPlanner
    {
        private struct RailSegment
        {
            public bool isXAxis; // true: băng ngắn (X cố định), false: băng dài (Z cố định)
            public float railCoord; // Tọa độ X hoặc Z của mép mũi băng
            public float minOther;
            public float maxOther;
            public Vector3 normal;
        }

        public static ShotCandidate FindBestKickShot(
            Vector3 cuePos, 
            MatchState state, 
            BallManager ballManager, 
            TableWrapper tableWrapper, 
            AIDifficultyProfile profile)
        {
            if (state == null || ballManager == null || tableWrapper == null) return null;

            List<int> legalTargets = TableStateAnalyzer.GetLegalTargetBalls(state, ballManager);
            if (legalTargets.Count == 0) return null;

            float footX = TableWrapper.FootCushionX;
            float headX = TableWrapper.HeadCushionX;
            float sideZ = TableWrapper.CushionHalfWidth;
            PhysicsConfig physConfig = ballManager.PhysicsConfig;

            // Định nghĩa 4 đoạn băng phẳng an toàn (tránh các miệng lỗ góc và lỗ giữa)
            RailSegment[] rails = new RailSegment[]
            {
                // Băng ngắn Foot (-X)
                new RailSegment { isXAxis = true, railCoord = footX, minOther = -0.41f, maxOther = 0.41f, normal = Vector3.right },
                // Băng ngắn Head (+X)
                new RailSegment { isXAxis = true, railCoord = headX, minOther = -0.41f, maxOther = 0.41f, normal = Vector3.left },
                // Băng dài Side (+Z), tránh lỗ giữa tại X in [-0.09, 0.09]
                new RailSegment { isXAxis = false, railCoord = sideZ, minOther = 0.09f, maxOther = 0.96f, normal = Vector3.back },
                new RailSegment { isXAxis = false, railCoord = sideZ, minOther = -0.96f, maxOther = -0.09f, normal = Vector3.back },
                // Băng dài Side (-Z)
                new RailSegment { isXAxis = false, railCoord = -sideZ, minOther = 0.09f, maxOther = 0.96f, normal = Vector3.forward },
                new RailSegment { isXAxis = false, railCoord = -sideZ, minOther = -0.96f, maxOther = -0.09f, normal = Vector3.forward },
            };

            ShotCandidate bestKick = null;
            float bestKickScore = -1f;

            for (int t = 0; t < legalTargets.Count; t++)
            {
                int ballNum = legalTargets[t];
                var ball = ballManager.GetBall(ballNum);
                if (ball == null) continue;

                Vector3 targetPos = ball.transform.position;

                for (int r = 0; r < rails.Length; r++)
                {
                    RailSegment rail = rails[r];

                    // Giải chính xác điểm tâm bi chạm băng (trừ bán kính R và dùng mô hình xung lực bật băng thực tế)
                    if (!ShotCandidateGenerator.SolveCushionBouncePoint(
                        cuePos, targetPos, rail.isXAxis, rail.railCoord, rail.normal,
                        rail.minOther, rail.maxOther, physConfig, 1.85f, out Vector3 bouncePoint))
                    {
                        continue;
                    }

                    // Kiểm tra góc tới băng không quá nông (> 16 độ so với mặt băng)
                    Vector3 inVec = bouncePoint - cuePos;
                    inVec.y = 0f;
                    if (inVec.sqrMagnitude < 1e-6f) continue;
                    Vector3 inDir = inVec.normalized;
                    if (Vector3.Dot(inDir, -rail.normal) < 0.28f) continue;

                    // Kiểm tra độ thông thoáng của 2 đoạn đường:
                    // Đoạn 1: Cue -> Băng (loại trừ bi cái)
                    int[] ignoredSegment1 = new int[] { 0 };
                    float clearance1 = PathClearanceChecker.CalculateClearanceScore(cuePos, bouncePoint, ignoredSegment1, ballManager);
                    if (clearance1 <= 0f) continue;

                    // Đoạn 2: Băng -> Target (loại trừ bi cái và bi mục tiêu)
                    int[] ignoredSegment2 = new int[] { 0, ballNum };
                    float clearance2 = PathClearanceChecker.CalculateClearanceScore(bouncePoint, targetPos, ignoredSegment2, ballManager);
                    if (clearance2 <= 0f) continue;

                    float dist1 = Vector3.Distance(cuePos, bouncePoint);
                    float dist2 = Vector3.Distance(bouncePoint, targetPos);
                    float totalDist = dist1 + dist2;

                    // Lực đánh Kick Shot đủ mạnh để sau khi bật băng (mất ~40% năng lượng) vẫn chạm chắc bi mục tiêu
                    float power = Mathf.Clamp(0.28f + dist1 * 0.14f + dist2 * 0.24f, 0.30f, 0.66f);

                    // Tinh chỉnh lại điểm chạm băng theo đúng vận tốc chạm băng thực tế của power vừa tính
                    if (physConfig != null)
                    {
                        float estArrivalSpeed = Mathf.Clamp(power * (1.0f / 0.17f) * 0.72f, 0.8f, 3.0f);
                        if (ShotCandidateGenerator.SolveCushionBouncePoint(
                            cuePos, targetPos, rail.isXAxis, rail.railCoord, rail.normal,
                            rail.minOther, rail.maxOther, physConfig, estArrivalSpeed, out Vector3 refinedBounce))
                        {
                            Vector3 refIn = refinedBounce - cuePos;
                            refIn.y = 0f;
                            if (refIn.sqrMagnitude > 1e-6f &&
                                PathClearanceChecker.CalculateClearanceScore(cuePos, refinedBounce, ignoredSegment1, ballManager) > 0f &&
                                PathClearanceChecker.CalculateClearanceScore(refinedBounce, targetPos, ignoredSegment2, ballManager) > 0f)
                            {
                                bouncePoint = refinedBounce;
                                inDir = refIn.normalized;
                                dist1 = Vector3.Distance(cuePos, bouncePoint);
                                dist2 = Vector3.Distance(bouncePoint, targetPos);
                                totalDist = dist1 + dist2;
                            }
                        }
                    }

                    float kickScore = (clearance1 * 0.5f + clearance2 * 0.5f) * (1f - Mathf.Clamp01(totalDist / 3.0f));

                    if (kickScore > bestKickScore)
                    {
                        bestKickScore = kickScore;
                        bestKick = new ShotCandidate
                        {
                            shotType = AIShotType.Kick,
                            targetBallNumber = ballNum,
                            targetPocketId = -1,
                            targetBallPosition = targetPos,
                            cueBallPosition = cuePos,
                            ghostBallPosition = bouncePoint,
                            aimDirection = inDir,
                            cutAngleDegrees = 0f,
                            cueToGhostDistance = dist1,
                            targetToPocketDistance = dist2,
                            estimatedPower01 = power,
                            estimatedSpin = Vector2.zero,
                            isSafety = false,
                            isLegalBreak = false,
                            potFeasibility = 0.05f,
                            angleScore = 0.8f,
                            distanceScore = Mathf.Clamp01(1f - totalDist / 2.5f),
                            clearanceScore = (clearance1 + clearance2) * 0.5f,
                            safetyScore = 0.6f,
                            foulRisk = 0.05f,
                            finalUtilityScore = 0.65f * kickScore
                        };
                    }
                }
            }

            return bestKick;
        }
    }
}
