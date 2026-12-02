using UnityEngine;
using Game.Billiards.Core;
using Game.Billiards.Match;

namespace Game.Billiards.Physics
{
    /// <summary>
    /// Bộ giải vật lý tất định tốc độ cao (< 0.2ms) chạy ngay tại thời điểm người chơi vừa Click đánh
    /// để dự đoán chính xác 100% xem Bi số 8 có chắc chắn rơi vào lỗ nào (0..5) trong cú đánh này hay không.
    /// Sử dụng đúng mô hình xung lực TOI 2D, ma sát trượt/lăn và tọa độ băng/má lỗ của BallController & TableWrapper.
    /// </summary>
    public static class EightBallPocketPredictor
    {
        private struct VirtualBall
        {
            public int number;
            public bool active;
            public Vector3 pos;
            public Vector3 prevPos;
            public Vector3 vel;
            public Vector3 prevVel;
            public Vector3 ang;
            public Vector3 prevAng;
            public float rollScale;
            public int lastBallStep;
            public int lastCushionStep;
        }

        public struct GravityWellZone
        {
            public Vector3 Center;
            public float Radius;
        }

        /// <summary>Móc cho SkillMatchController cung cấp danh sách bẫy Hố Đen Trọng Lực đang hoạt động trên bàn.</summary>
        public static System.Action<System.Collections.Generic.List<GravityWellZone>> CollectGravityWells;
        private static readonly System.Collections.Generic.List<GravityWellZone> simGravityWells = new System.Collections.Generic.List<GravityWellZone>(4);

        private struct JawSegment
        {
            public Vector2 p1;
            public Vector2 p2;
            public Vector3 faceNormal; // Hướng từ má lỗ ra ngoài mặt bàn (pháp tuyến phản xạ)
        }

        private static readonly VirtualBall[] simBalls = new VirtualBall[16];
        private static readonly Vector2[] pocketCentersXZ = new Vector2[6];
        private static readonly JawSegment[] jawSegments = new JawSegment[12];
        private static bool jawsInitialized = false;
        private static Vector3 lastPairContact1, lastPairContact2;

        /// <summary>
        /// Mã lỗ (0..5) mà Bi số 8 đã được dự đoán chắc chắn sẽ rơi vào ở cú đánh hiện tại (-1 nếu không có).
        /// </summary>
        public static int ActivePredictedPocketId { get; private set; } = -1;

        public static void ClearPrediction()
        {
            ActivePredictedPocketId = -1;
        }

        private static void EnsureJawsInitialized()
        {
            if (jawsInitialized) return;
            jawsInitialized = true;

            const float a = 0.002f;
            const float aThroat = 0.010f;
            Vector2 shFootPos1 = new Vector2(0f, -a);
            Vector2 shFootPos2 = new Vector2(0f, -aThroat);
            Vector2 shFootNeg1 = new Vector2(0f, a);
            Vector2 shFootNeg2 = new Vector2(0f, aThroat);
            Vector2 shSideFoot1 = new Vector2(a, 0f);
            Vector2 shSideFoot2 = new Vector2(aThroat, 0f);
            Vector2 shSideHead1 = new Vector2(-a, 0f);
            Vector2 shSideHead2 = new Vector2(-aThroat, 0f);

            // 4 lỗ góc (8 má vát)
            jawSegments[0] = CreateJaw(new Vector2(-1.0759f, 0.4467f) + shFootPos1, new Vector2(-1.1329f, 0.4944f) + shFootPos2, new Vector2(-0.642f, -0.767f));
            jawSegments[1] = CreateJaw(new Vector2(-1.0140f, 0.5058f) + shSideFoot1, new Vector2(-1.0635f, 0.5631f) + shSideFoot2, new Vector2(0.757f, 0.654f));

            jawSegments[2] = CreateJaw(new Vector2(-1.0759f, -0.4467f) + shFootNeg1, new Vector2(-1.1329f, -0.4944f) + shFootNeg2, new Vector2(-0.642f, 0.767f));
            jawSegments[3] = CreateJaw(new Vector2(-1.0140f, -0.5058f) + shSideFoot1, new Vector2(-1.0635f, -0.5631f) + shSideFoot2, new Vector2(0.757f, -0.654f));

            jawSegments[4] = CreateJaw(new Vector2(1.0638f, 0.4467f) + shFootPos1, new Vector2(1.1208f, 0.4944f) + shFootPos2, new Vector2(0.642f, -0.767f));
            jawSegments[5] = CreateJaw(new Vector2(1.0020f, 0.5058f) + shSideHead1, new Vector2(1.0515f, 0.5631f) + shSideHead2, new Vector2(-0.757f, 0.654f));

            jawSegments[6] = CreateJaw(new Vector2(1.0638f, -0.4467f) + shFootNeg1, new Vector2(1.1208f, -0.4944f) + shFootNeg2, new Vector2(0.642f, 0.767f));
            jawSegments[7] = CreateJaw(new Vector2(1.0020f, -0.5058f) + shSideHead1, new Vector2(1.0515f, -0.5631f) + shSideHead2, new Vector2(-0.757f, -0.654f));

            // 2 lỗ giữa (4 má lỗ)
            jawSegments[8]  = CreateJaw(new Vector2(-0.0760f,  0.5058f), new Vector2(-0.0575f,  0.5589f), new Vector2(-0.950f,  0.313f));
            jawSegments[9]  = CreateJaw(new Vector2( 0.0640f,  0.5058f), new Vector2( 0.0454f,  0.5589f), new Vector2( 0.950f,  0.313f));
            jawSegments[10] = CreateJaw(new Vector2(-0.0760f, -0.5058f), new Vector2(-0.0575f, -0.5589f), new Vector2(-0.950f, -0.313f));
            jawSegments[11] = CreateJaw(new Vector2( 0.0640f, -0.5058f), new Vector2( 0.0454f, -0.5589f), new Vector2( 0.950f, -0.313f));
        }

        private static JawSegment CreateJaw(Vector2 p1, Vector2 p2, Vector2 normalIntoRail)
        {
            Vector2 tangent = p2 - p1;
            Vector2 tUnit = tangent.sqrMagnitude > 1e-8f ? tangent.normalized : Vector2.right;
            Vector2 normal = new Vector2(-tUnit.y, tUnit.x);
            if (Vector2.Dot(normal, normalIntoRail) < 0f)
            {
                normal = -normal;
            }
            // Pháp tuyến hướng từ mặt má lỗ ra phía bi (ngược với normalIntoRail)
            Vector2 outNormal2D = -normal;
            return new JawSegment
            {
                p1 = p1,
                p2 = p2,
                faceNormal = new Vector3(outNormal2D.x, 0f, outNormal2D.y).normalized
            };
        }

        /// <summary>
        /// Tính toán trước xem cú đánh <paramref name="command"/> có chắc chắn đưa Bi số 8 vào lỗ hay không
        /// (chỉ áp dụng cho các cú đánh trong trận, bỏ qua cú phá bi đầu ván).
        /// </summary>
        public static bool TryPredictEightBallPocket(
            ShotCommand command,
            BallManager ballManager,
            TableWrapper tableWrapper,
            PhysicsConfig config,
            out int predictedPocketId)
        {
            predictedPocketId = -1;
            ActivePredictedPocketId = -1;

            if (ballManager == null || config == null)
                return false;

            if (tableWrapper == null)
                tableWrapper = ballManager.TableWrapper;
            if (tableWrapper == null)
                return false;

            // Bỏ qua cú phá bi đầu trận (theo luật WPA, bi 8 rơi lúc phá bi được đặt lại vào Foot Spot, không kết thúc ván)
            if (IsRackIntact(ballManager))
                return false;

            var cueBall = ballManager.CueBall;
            var eightBall = ballManager.EightBall;
            if (cueBall == null || cueBall.IsPocketed || !cueBall.gameObject.activeInHierarchy)
                return false;
            if (eightBall == null || eightBall.IsPocketed || !eightBall.gameObject.activeInHierarchy)
                return false;

            EnsureJawsInitialized();

            // Lấy tọa độ 6 lỗ từ TableWrapper (hoặc fallback chuẩn bàn 3D nếu thiếu)
            var pockets = tableWrapper.Pockets;
            for (int p = 0; p < 6; p++)
            {
                if (pockets != null && p < pockets.Length && pockets[p] != null)
                {
                    Vector3 pp = pockets[p].PocketPosition;
                    pocketCentersXZ[p] = new Vector2(pp.x, pp.z);
                }
                else
                {
                    pocketCentersXZ[p] = GetDefaultPocketCenterXZ(p);
                }
            }

            // Sao chép trạng thái ban đầu của 16 bi
            var allBalls = ballManager.AllBalls;
            int ballCount = 0;
            int cueIdx = -1;
            int eightIdx = -1;

            for (int i = 0; i < allBalls.Length && ballCount < 16; i++)
            {
                var b = allBalls[i];
                if (b == null || b.IsPocketed || !b.gameObject.activeInHierarchy)
                    continue;

                Vector3 p = b.Rigidbody != null ? b.Rigidbody.position : b.transform.position;
                int idx = ballCount++;
                simBalls[idx] = new VirtualBall
                {
                    number = b.BallNumber,
                    active = true,
                    pos = p,
                    prevPos = p,
                    vel = Vector3.zero,
                    prevVel = Vector3.zero,
                    ang = Vector3.zero,
                    prevAng = Vector3.zero,
                    rollScale = 1f,
                    lastBallStep = -1,
                    lastCushionStep = -1
                };

                if (b.BallNumber == 0) cueIdx = idx;
                else if (b.BallNumber == 8) eightIdx = idx;
            }

            if (cueIdx < 0 || eightIdx < 0)
                return false;

            // Khởi tạo vận tốc & xoáy ban đầu cho bi cái khớp 100% với ShotExecutor.ExecuteShot
            Vector3 shotDir = new Vector3(command.direction.x, 0f, command.direction.z).normalized;
            if (shotDir.sqrMagnitude < 0.001f)
                shotDir = Vector3.forward;

            float shotPower = Mathf.Clamp01(command.power01);
            if (shotPower <= 0.001f)
                return false;

            float m = config.BallMass;
            float R = config.BallRadius;
            float impulseMagnitude = shotPower * config.MaxShotImpulse;
            Vector3 launchVelocity = (shotDir * impulseMagnitude) / m;

            Vector2 contact = Vector2.ClampMagnitude(command.cueContact01, 1f);
            Vector2 bOffset = contact * config.MaxContactOffset;
            launchVelocity /= 1f + config.OffsetSpeedLoss * bOffset.sqrMagnitude;

            Vector3 launchAngular = Vector3.zero;
            if (contact.sqrMagnitude > 0.001f && config.SpinStrength > 0f)
            {
                float v = launchVelocity.magnitude;
                float k = 2.5f * v / R * config.SpinStrength;
                Vector3 horizontalSpinAxis = Vector3.Cross(Vector3.up, shotDir).normalized;
                float topBackSpin = bOffset.y * k;
                float sideSpin = -bOffset.x * k;
                launchAngular = (horizontalSpinAxis * topBackSpin) + (Vector3.up * sideSpin);
            }

            float elevation = Mathf.Clamp(command.cueElevationDeg, 0f, config.MaxCueElevation);
            if (elevation >= config.MinJumpAngle)
            {
                float rad = elevation * Mathf.Deg2Rad;
                launchVelocity *= Mathf.Cos(rad);
            }

            simBalls[cueIdx].vel = launchVelocity;
            simBalls[cueIdx].prevVel = launchVelocity;
            simBalls[cueIdx].ang = launchAngular;
            simBalls[cueIdx].prevAng = launchAngular;

            // Chạy vòng lặp bước thời gian vật lý cố định (dt = 0.01s, tối đa 420 bước = 4.2 giây)
            const float dt = 0.01f;
            const int maxSteps = 420;
            simDt = dt;
            float eBall = Mathf.Clamp(config.BallRestitution, 0.5f, 1f);

            for (int step = 1; step <= maxSteps; step++)
            {
                bool anyMoving = false;

                // 1. PhysicsTick: tương tác ma sát trượt/lăn trên nỉ & suy giảm xoáy (giống hệt BallController.FixedUpdate)
                for (int i = 0; i < ballCount; i++)
                {
                    if (!simBalls[i].active) continue;

                    ApplyClothSpinStep(ref simBalls[i], config, dt);

                    if (simBalls[i].vel.sqrMagnitude > 1e-7f || simBalls[i].ang.sqrMagnitude > 1e-5f)
                    {
                        anyMoving = true;
                    }

                    simBalls[i].prevPos = simBalls[i].pos;
                    simBalls[i].prevVel = simBalls[i].vel;
                    simBalls[i].prevAng = simBalls[i].ang;
                }

                if (!anyMoving)
                    break;

                // 2. Tích phân vị trí bước PhysX (trước khi kiểm tra va chạm)
                for (int i = 0; i < ballCount; i++)
                {
                    if (!simBalls[i].active) continue;
                    simBalls[i].pos += simBalls[i].vel * dt;
                }

                // 3. Giải va chạm bi-bi theo Continuous TOI (khớp với BallController.HandleBallCollisionResponse)
                float triggerRadius = 2f * R + 0.0028f; // SphereCollider contactOffset
                float triggerRadiusSq = triggerRadius * triggerRadius;

                for (int i = 0; i < ballCount; i++)
                {
                    if (!simBalls[i].active) continue;
                    for (int j = i + 1; j < ballCount; j++)
                    {
                        if (!simBalls[j].active) continue;

                        Vector3 diffCurr = simBalls[i].pos - simBalls[j].pos;
                        diffCurr.y = 0f;
                        Vector3 diffPrev = simBalls[i].prevPos - simBalls[j].prevPos;
                        diffPrev.y = 0f;

                        // Kiểm tra xem 2 bi có đi vào vùng chạm trong bước này không
                        if (diffCurr.sqrMagnitude > triggerRadiusSq && diffPrev.sqrMagnitude > triggerRadiusSq)
                            continue;

                        ResolvePairCollision(ref simBalls[i], ref simBalls[j], step, dt, R, eBall, config);
                    }
                }

                // 4. Giải va chạm với 4 cạnh băng thẳng và 12 má lỗ (Cushion & Pocket Facing Bounce)
                for (int i = 0; i < ballCount; i++)
                {
                    if (!simBalls[i].active) continue;
                    if (simBalls[i].vel.sqrMagnitude < 1e-7f) continue;

                    ResolveCushionAndJawCollisions(ref simBalls[i], step, R, config);
                }

                // 5. Kiểm tra rơi xuống 6 lỗ (PocketDetector)
                for (int i = 0; i < ballCount; i++)
                {
                    if (!simBalls[i].active) continue;

                    if (TryCheckPocketCapture(ref simBalls[i], out int pId))
                    {
                        simBalls[i].active = false;
                        simBalls[i].vel = Vector3.zero;
                        simBalls[i].ang = Vector3.zero;

                        if (i == eightIdx)
                        {
                            predictedPocketId = pId;
                            ActivePredictedPocketId = pId;
                            return true;
                        }
                    }
                }
            }

            return false;
        }

        private static void ApplyClothSpinStep(ref VirtualBall b, PhysicsConfig config, float dt)
        {
            Vector3 v = b.vel;
            Vector3 w = b.ang;
            v.y = 0f;

            if (v.sqrMagnitude < 0.0001f && w.sqrMagnitude < 0.0001f)
            {
                b.vel = Vector3.zero;
                b.ang = Vector3.zero;
                return;
            }

            float r = config.BallRadius;
            float m = config.BallMass;
            float inertia = 0.4f * m * r * r;

            Vector3 vSlip = new Vector3(
                v.x + (w.z * r),
                0f,
                v.z - (w.x * r)
            );

            float slipSpeed = vSlip.magnitude;
            float linearSpeed = v.magnitude;

            if (slipSpeed <= 0.015f && linearSpeed < config.RestLinearThreshold)
            {
                b.vel = Vector3.zero;
                b.ang = Vector3.zero;
                return;
            }

            if (slipSpeed > 0.015f)
            {
                float normalForce = m * 9.81f;
                float frictionMagnitude = normalForce * config.ClothFriction;
                if (b.number != 0 && b.rollScale < 0.99f)
                {
                    frictionMagnitude *= b.rollScale;
                }
                float maxStopForce = slipSpeed * m / (dt * 3.5f);
                frictionMagnitude = Mathf.Min(frictionMagnitude, maxStopForce);

                Vector3 frictionDir = -vSlip / slipSpeed;
                Vector3 frictionForce = frictionDir * frictionMagnitude;

                v += (frictionForce / m) * dt;
                Vector3 torque = new Vector3(-r * frictionForce.z, 0f, r * frictionForce.x);
                w += (torque / inertia) * dt;
            }
            else if (linearSpeed >= config.RestLinearThreshold)
            {
                w = new Vector3(v.z / r, w.y, -v.x / r);
                float rScale = b.number == 0 ? simCueRollScale : (b.rollScale > 0f ? b.rollScale : 1f);
                float rollDecel = config.RollingResistance * 9.81f * rScale;
                Vector3 rollResistance = -v.normalized * (m * rollDecel);
                v += (rollResistance / m) * dt;
            }

            if (Mathf.Abs(w.y) > 0.01f)
            {
                float decayStep = config.SpinDecay * dt;
                w.y = Mathf.MoveTowards(w.y, 0f, decayStep);
            }

            if (config.LinearDrag > 0f)
            {
                v *= Mathf.Clamp01(1f - config.LinearDrag * dt);
            }
            if (config.AngularDrag > 0f)
            {
                w *= Mathf.Clamp01(1f - config.AngularDrag * dt);
            }

            v.y = 0f;
            b.vel = v;
            b.ang = w;
        }

        private static void ResolvePairCollision(
            ref VirtualBall b1,
            ref VirtualBall b2,
            int step,
            float dt,
            float R,
            float e,
            PhysicsConfig config)
        {
            if (b1.lastBallStep == step || b2.lastBallStep == step)
                return;

            Vector3 p1 = b1.prevPos;
            Vector3 p2 = b2.prevPos;
            Vector3 v1 = (b1.lastCushionStep == step) ? b1.vel : b1.prevVel;
            Vector3 v2 = (b2.lastCushionStep == step) ? b2.vel : b2.prevVel;
            Vector3 w1 = (b1.lastCushionStep == step) ? b1.ang : b1.prevAng;
            Vector3 w2 = (b2.lastCushionStep == step) ? b2.ang : b2.prevAng;
            v1.y = 0f;
            v2.y = 0f;

            Vector3 d0 = new Vector3(p1.x - p2.x, 0f, p1.z - p2.z);
            Vector3 vRel = v1 - v2;

            float a = vRel.sqrMagnitude;
            if (a < 1e-8f)
                return;

            float b = Vector3.Dot(d0, vRel);
            if (b >= 0f)
                return;

            float twoR = 2f * R;
            float twoRSq = twoR * twoR;
            float c = d0.sqrMagnitude - twoRSq;
            float disc = b * b - a * c;

            float tHit;
            if (disc >= 0f)
            {
                tHit = (-b - Mathf.Sqrt(disc)) / a;
            }
            else
            {
                tHit = -b / a;
            }

            // Phải chạm nhau trong cửa sổ của bước hiện tại
            if (tHit > dt * 1.15f || tHit < -4f * dt)
                return;

            tHit = Mathf.Clamp(tHit, -4f * dt, 4f * dt);

            Vector3 c1 = new Vector3(p1.x + v1.x * tHit, p1.y, p1.z + v1.z * tHit);
            Vector3 c2 = new Vector3(p2.x + v2.x * tHit, p2.y, p2.z + v2.z * tHit);

            Vector3 n = new Vector3(c2.x - c1.x, 0f, c2.z - c1.z);
            if (n.sqrMagnitude < 1e-10f)
                return;
            n.Normalize();

            float vn = Vector3.Dot(v1 - v2, n);
            if (vn <= 0f)
                return;

            // Ghi lại tọa độ 2 tâm bi tại đúng thời điểm chạm (dùng cho Mắt Thần vẽ vòng bi ảo)
            lastPairContact1 = c1;
            lastPairContact2 = c2;

            float impulseScalar = 0.5f * (1f + e) * vn;
            Vector3 impulseVec = n * impulseScalar;

            Vector3 v1Post = v1 - impulseVec;
            Vector3 v2Post = v2 + impulseVec;
            v1Post.y = 0f;
            v2Post.y = 0f;

            Vector3 mid = 0.5f * (c1 + c2);
            float halfSep = R + 0.00025f;
            Vector3 pos1 = new Vector3(mid.x - n.x * halfSep, p1.y, mid.z - n.z * halfSep);
            Vector3 pos2 = new Vector3(mid.x + n.x * halfSep, p2.y, mid.z + n.z * halfSep);

            if (IsNearStraightCushion(pos2, R, out Vector3 cNorm2, out float railCoord2, out bool isXRail2) &&
                Vector3.Dot(v2Post, cNorm2) < -0.015f)
            {
                ClampAndBounceRailBall(
                    ref pos2, ref v2Post, ref w2,
                    ref pos1, ref v1Post,
                    n, cNorm2, railCoord2, isXRail2, R, config);
                b2.lastCushionStep = step;
            }
            else if (IsNearStraightCushion(pos1, R, out Vector3 cNorm1, out float railCoord1, out bool isXRail1) &&
                     Vector3.Dot(v1Post, cNorm1) < -0.015f)
            {
                ClampAndBounceRailBall(
                    ref pos1, ref v1Post, ref w1,
                    ref pos2, ref v2Post,
                    -n, cNorm1, railCoord1, isXRail1, R, config);
                b1.lastCushionStep = step;
            }

            float tRem = Mathf.Clamp(dt - Mathf.Max(0f, tHit), 0f, dt);
            if (tRem > 0f)
            {
                Vector3 next1 = pos1 + v1Post * tRem;
                Vector3 next2 = pos2 + v2Post * tRem;
                float minX = TableWrapper.FootCushionX + R + 0.0005f;
                float maxX = TableWrapper.HeadCushionX - R - 0.0005f;
                float maxZ = TableWrapper.CushionHalfWidth - R - 0.0005f;
                float minSepSq = (2f * R + 0.0002f) * (2f * R + 0.0002f);

                if (next1.x >= minX && next1.x <= maxX && Mathf.Abs(next1.z) <= maxZ &&
                    next2.x >= minX && next2.x <= maxX && Mathf.Abs(next2.z) <= maxZ &&
                    (next2 - next1).sqrMagnitude >= minSepSq)
                {
                    pos1 = next1;
                    pos2 = next2;
                }
            }

            b1.pos = pos1;
            b2.pos = pos2;
            b1.vel = v1Post;
            b2.vel = v2Post;
            b1.ang = w1;
            b2.ang = w2;
            b1.lastBallStep = step;
            b2.lastBallStep = step;
        }

        private static bool IsNearStraightCushion(Vector3 pos, float R, out Vector3 cushionNormal, out float railFaceCoord, out bool isXAxisRail)
        {
            const float margin = 0.0055f;
            float threshold = R + margin;

            if (Mathf.Abs(pos.z) <= TableWrapper.ShortCushionHalfSpanZ - 0.004f)
            {
                if (pos.x - TableWrapper.FootCushionX <= threshold)
                {
                    cushionNormal = Vector3.right;
                    railFaceCoord = TableWrapper.FootCushionX;
                    isXAxisRail = true;
                    return true;
                }
                if (TableWrapper.HeadCushionX - pos.x <= threshold)
                {
                    cushionNormal = Vector3.left;
                    railFaceCoord = TableWrapper.HeadCushionX;
                    isXAxisRail = true;
                    return true;
                }
            }

            if ((pos.x >= -1.008f && pos.x <= -0.078f) || (pos.x >= 0.066f && pos.x <= 0.996f))
            {
                if (TableWrapper.CushionHalfWidth - pos.z <= threshold)
                {
                    cushionNormal = Vector3.back;
                    railFaceCoord = TableWrapper.CushionHalfWidth;
                    isXAxisRail = false;
                    return true;
                }
                if (pos.z - (-TableWrapper.CushionHalfWidth) <= threshold)
                {
                    cushionNormal = Vector3.forward;
                    railFaceCoord = -TableWrapper.CushionHalfWidth;
                    isXAxisRail = false;
                    return true;
                }
            }

            cushionNormal = Vector3.zero;
            railFaceCoord = 0f;
            isXAxisRail = false;
            return false;
        }

        private static void ClampAndBounceRailBall(
            ref Vector3 railPos, ref Vector3 railVel, ref Vector3 railAng,
            ref Vector3 otherPos, ref Vector3 otherVel,
            Vector3 hitNormalToRailBall, Vector3 cushionNormal, float railFaceCoord, bool isXAxisRail, float R, PhysicsConfig config)
        {
            float safeCenterDist = R + 0.0004f;
            if (isXAxisRail)
            {
                float limitX = railFaceCoord + cushionNormal.x * safeCenterDist;
                if ((cushionNormal.x > 0f && railPos.x < limitX) || (cushionNormal.x < 0f && railPos.x > limitX))
                    railPos.x = limitX;
            }
            else
            {
                float limitZ = railFaceCoord + cushionNormal.z * safeCenterDist;
                if ((cushionNormal.z > 0f && railPos.z < limitZ) || (cushionNormal.z < 0f && railPos.z > limitZ))
                    railPos.z = limitZ;
            }

            ComputeCushionBounceImpulse(railVel, railAng, cushionNormal, false, config, out railVel, out railAng);

            float reboundOutSpeed = Vector3.Dot(railVel, cushionNormal);
            if (reboundOutSpeed < 0.08f)
            {
                railVel += cushionNormal * (0.08f - reboundOutSpeed);
                reboundOutSpeed = 0.08f;
            }

            Vector3 railTangent = new Vector3(-cushionNormal.z, 0f, cushionNormal.x);
            float cutSin = Mathf.Abs(Vector3.Dot(hitNormalToRailBall, railTangent));
            if (cutSin >= 0.16f)
            {
                float otherIntoRailBall = Vector3.Dot(otherVel, hitNormalToRailBall);
                if (otherIntoRailBall > 0f)
                    otherVel -= hitNormalToRailBall * otherIntoRailBall;

                const float cushionCompressionTime = 0.0045f;
                otherPos += otherVel * cushionCompressionTime;
                railPos += railVel * cushionCompressionTime;
            }
            else
            {
                float sideSign = Vector3.Dot(hitNormalToRailBall, railTangent) >= 0f ? 1f : -1f;
                railVel += railTangent * (sideSign * reboundOutSpeed * 0.18f);
                otherPos = railPos + cushionNormal * (2f * R + 0.0025f) - railTangent * (sideSign * R * 0.35f);
            }

            Vector3 delta = railPos - otherPos;
            delta.y = 0f;
            float dist = delta.magnitude;
            float minSep = 2f * R + 0.0010f;
            Vector3 sepDir = dist > 1e-5f ? (delta / dist) : -cushionNormal;
            if (dist < minSep)
                otherPos = railPos - sepDir * minSep;

            float closingSpeed = Vector3.Dot(otherVel - railVel, sepDir);
            if (closingSpeed > -0.02f)
                otherVel -= sepDir * (closingSpeed + 0.04f);
        }

        private static float simDt = 0.01f;
        private static Vector3 lastCushionContact;

        /// <summary>
        /// Bật băng giống hệt BallController.HandleCushionCollisionResponse + TryComputeCushionToiPosition:
        /// - Không "chained": dùng vận tốc/xoáy đầu bước, giải đúng thời điểm chạm mặt băng (tâm cách mặt băng đúng R),
        ///   rồi đi tiếp phần thời gian còn lại của bước với vận tốc sau bật băng.
        /// - "Chained" (vừa va bi khác trong cùng bước): chỉ đẩy bi ra khỏi mặt băng như engine (không đặt lại theo thời điểm chạm).
        /// </summary>
        private static bool ApplyCushionBounce(ref VirtualBall b, Vector3 n, float planeD, bool facing, int step, float R, PhysicsConfig config)
        {
            bool chained = b.lastBallStep == step;
            Vector3 v0 = chained ? b.vel : b.prevVel;
            Vector3 w0 = chained ? b.ang : b.prevAng;
            v0.y = 0f;
            float approach = -(v0.x * n.x + v0.z * n.z);
            if (approach < 0.02f) return false;
            if (!ComputeCushionBounceImpulse(v0, w0, n, facing, config, out Vector3 vPost, out Vector3 wPost)) return false;

            Vector3 contact;
            if (chained)
            {
                Vector3 pos = b.pos;
                float sepNow = (pos.x * n.x + pos.z * n.z) - planeD;
                if (sepNow < R + 0.0002f) pos += n * (R + 0.0002f - sepNow);
                b.pos = pos;
                contact = pos;
            }
            else
            {
                Vector3 p0 = b.prevPos;
                float gap0 = (p0.x * n.x + p0.z * n.z) - planeD - R;
                float t = Mathf.Max(0f, gap0 / approach);
                Vector3 P = new Vector3(p0.x + v0.x * t, b.pos.y, p0.z + v0.z * t);
                float sep = (P.x * n.x + P.z * n.z) - planeD;
                if (sep < R) P += n * (R - sep);
                float tRem = Mathf.Max(0f, simDt - t);
                b.pos = new Vector3(P.x + vPost.x * tRem, b.pos.y, P.z + vPost.z * tRem);
                contact = P;
            }

            vPost.y = 0f;
            b.vel = vPost;
            b.ang = wPost;
            b.lastCushionStep = step;
            lastCushionContact = contact;
            return true;
        }

        private static void ResolveCushionAndJawCollisions(ref VirtualBall b, int step, float R, PhysicsConfig config)
        {
            if (b.lastCushionStep == step)
                return;

            Vector3 pos = b.pos;
            Vector3 vel = b.vel;

            // 1. Kiểm tra 4 đoạn băng thẳng (ngoài khu vực miệng lỗ)
            const float a = 0.002f;
            float shortHalfZ = TableWrapper.ShortCushionHalfSpanZ - a;

            if (Mathf.Abs(pos.z) <= shortHalfZ)
            {
                if (pos.x - TableWrapper.FootCushionX <= R && vel.x < -0.02f)
                {
                    if (ApplyCushionBounce(ref b, Vector3.right, TableWrapper.FootCushionX, false, step, R, config)) return;
                }
                else if (TableWrapper.HeadCushionX - pos.x <= R && vel.x > 0.02f)
                {
                    if (ApplyCushionBounce(ref b, Vector3.left, -TableWrapper.HeadCushionX, false, step, R, config)) return;
                }
            }

            bool inLongSpan = (pos.x >= -1.014f + a && pos.x <= -0.076f) || (pos.x >= 0.064f && pos.x <= 1.002f - a);
            if (inLongSpan)
            {
                if (TableWrapper.CushionHalfWidth - pos.z <= R && vel.z > 0.02f)
                {
                    if (ApplyCushionBounce(ref b, Vector3.back, -TableWrapper.CushionHalfWidth, false, step, R, config)) return;
                }
                else if (pos.z - (-TableWrapper.CushionHalfWidth) <= R && vel.z < -0.02f)
                {
                    if (ApplyCushionBounce(ref b, Vector3.forward, -TableWrapper.CushionHalfWidth, false, step, R, config)) return;
                }
            }

            // 2. Kiểm tra 12 má lỗ vát (Corner Facings & Side Jaws)
            Vector2 pXZ = new Vector2(pos.x, pos.z);
            for (int j = 0; j < jawSegments.Length; j++)
            {
                JawSegment jaw = jawSegments[j];
                Vector2 closest = ClosestPointOnSegment(pXZ, jaw.p1, jaw.p2);
                Vector2 diff = pXZ - closest;
                if (diff.sqrMagnitude > R * R) continue;
                float vn = -Vector3.Dot(vel, jaw.faceNormal);
                if (vn < 0.02f) continue;
                float planeD = jaw.p1.x * jaw.faceNormal.x + jaw.p1.y * jaw.faceNormal.z;
                if (ApplyCushionBounce(ref b, jaw.faceNormal, planeD, true, step, R, config)) return;
            }
        }

        private static Vector2 ClosestPointOnSegment(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 ab = b - a;
            float abLenSq = ab.sqrMagnitude;
            if (abLenSq < 1e-8f) return a;
            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / abLenSq);
            return a + ab * t;
        }

        private static bool ComputeCushionBounceImpulse(
            Vector3 v0, Vector3 w0, Vector3 nXZ, bool isPocketFacing,
            PhysicsConfig config,
            out Vector3 vPost, out Vector3 wPost)
        {
            vPost = v0;
            wPost = w0;

            float vn = -Vector3.Dot(v0, nXZ);
            if (vn < 0.02f)
                return false;

            float m = config.BallMass;
            float R = config.BallRadius;
            float inertia = 0.4f * m * R * R;

            Vector3 up = Vector3.up;
            Vector3 t = Vector3.Cross(up, nXZ).normalized;

            float s = isPocketFacing ? 0f : Mathf.Clamp(config.CushionNoseHeight, 0f, 0.9f);
            float c = Mathf.Sqrt(Mathf.Max(0f, 1f - s * s));
            Vector3 rc = R * (-nXZ * c + up * s);

            Vector3 u = v0 + Vector3.Cross(w0, rc);

            float e;
            if (isPocketFacing)
            {
                float facingRes = config.PocketFacingRestitution;
                e = Mathf.Lerp(facingRes, facingRes * 0.75f, Mathf.Clamp01(vn / Mathf.Max(0.01f, config.CushionRestitutionSpeedRef)));
            }
            else
            {
                e = Mathf.Lerp(config.CushionRestitutionSlow,
                               config.CushionRestitutionFast,
                               Mathf.Clamp01(vn / Mathf.Max(0.01f, config.CushionRestitutionSpeedRef)));
            }

            float knn = 1f / m + Vector3.Cross(rc, nXZ).sqrMagnitude / inertia;
            float jn = (1f + e) * vn / knn;

            float ut = Vector3.Dot(u, t);
            float uu = Vector3.Dot(u, up);

            Vector3 dUt = t / m + Vector3.Cross(Vector3.Cross(rc, t) / inertia, rc);
            Vector3 dUu = Vector3.Cross(Vector3.Cross(rc, up) / inertia, rc);
            float k11 = Vector3.Dot(dUt, t), k21 = Vector3.Dot(dUt, up);
            float k12 = Vector3.Dot(dUu, t), k22 = Vector3.Dot(dUu, up);
            float det = k11 * k22 - k12 * k21;

            float jt = 0f, ju = 0f;
            float frictionCoeff = isPocketFacing ? config.PocketFacingFriction : config.CushionFriction;
            if (Mathf.Abs(det) > 1e-12f)
            {
                jt = (-ut * k22 + uu * k12) / det;
                ju = (-uu * k11 + ut * k21) / det;
                float jfMag = Mathf.Sqrt(jt * jt + ju * ju);
                float jfMax = frictionCoeff * jn;
                if (jfMag > jfMax && jfMag > 1e-9f)
                {
                    float scale = jfMax / jfMag;
                    jt *= scale;
                    ju *= scale;
                }
            }

            Vector3 jTotal = jn * nXZ + jt * t + ju * up;
            vPost = v0 + (jn * nXZ + jt * t) / m;
            vPost.y = 0f;
            wPost = w0 + Vector3.Cross(rc, jTotal) / inertia;
            return true;
        }

        private static bool TryCheckPocketCapture(ref VirtualBall b, out int capturedPocketId)
        {
            Vector2 ballXZ = new Vector2(b.pos.x, b.pos.z);
            float speed = b.vel.magnitude;

            for (int p = 0; p < 6; p++)
            {
                Vector2 pocketXZ = pocketCentersXZ[p];
                float dist = Vector2.Distance(ballXZ, pocketXZ);

                bool isCorner = (p != 2 && p != 3);
                float baseCap = isCorner ? 0.098f : 0.085f;
                float minCap = isCorner ? 0.078f : 0.065f;
                float effective = Mathf.Max(minCap, baseCap - 0.008f * Mathf.Max(0f, speed - 2f));

                // Với bi số 8: dùng ngưỡng chặt 96% bán kính bắt bi để đảm bảo 100% chỉ khi bi 8 thực sự đi sâu vào lòng lỗ mới báo true
                float margin = (b.number == 8) ? 0.96f : 1.0f;
                if (dist <= effective * margin)
                {
                    capturedPocketId = p;
                    return true;
                }
            }

            capturedPocketId = -1;
            return false;
        }

        private static Vector2 GetDefaultPocketCenterXZ(int pocketId)
        {
            switch (pocketId)
            {
                case 0: return new Vector2(-1.085f,  0.518f); // FootLeft
                case 1: return new Vector2(-1.085f, -0.518f); // FootRight
                case 2: return new Vector2(-0.006f,  0.542f); // SideLeft
                case 3: return new Vector2(-0.006f, -0.542f); // SideRight
                case 4: return new Vector2( 1.073f,  0.518f); // HeadLeft
                case 5: return new Vector2( 1.073f, -0.518f); // HeadRight
                default: return Vector2.zero;
            }
        }

        // =====================================================================================
        // MẮT THẦN TIÊN TRI (#07): chạy thử cú đánh TỪNG BƯỚC giống engine và GHI LẠI QUỸ ĐẠO
        // =====================================================================================

        private static float simCueRollScale = 1f;

        /// <summary>Kết quả chạy thử cú đánh dùng để vẽ tia Mắt Thần.</summary>
        public sealed class OracleSimResult
        {
            public readonly System.Collections.Generic.List<Vector3> CuePts = new System.Collections.Generic.List<Vector3>(48);
            public readonly System.Collections.Generic.List<Vector3> CueBounces = new System.Collections.Generic.List<Vector3>(12);
            public readonly System.Collections.Generic.List<Vector3> TgtPts = new System.Collections.Generic.List<Vector3>(48);
            public readonly System.Collections.Generic.List<Vector3> TgtBounces = new System.Collections.Generic.List<Vector3>(12);

            /// <summary>Số điểm của bi cái tính tới lúc chạm bi đầu tiên (đoạn trước va chạm).</summary>
            public int CuePreContactCount;
            public int TargetBallNumber = -1;
            public Vector3 GhostPos;
            public Vector3 TargetStartPos;
            public bool TargetHitOtherBall;
            public Vector3 TargetSecondContactPos;
            public int CuePocketId = -1;
            public Vector3 CuePocketPos;
            public int TgtPocketId = -1;
            public Vector3 TgtPocketPos;
            public Vector3 CueFinalPos;
            public Vector3 TgtFinalPos;

            public void Clear()
            {
                CuePts.Clear(); CueBounces.Clear(); TgtPts.Clear(); TgtBounces.Clear();
                CuePreContactCount = 0;
                TargetBallNumber = -1;
                GhostPos = TargetStartPos = TargetSecondContactPos = Vector3.zero;
                TargetHitOtherBall = false;
                CuePocketId = TgtPocketId = -1;
                CuePocketPos = TgtPocketPos = CueFinalPos = TgtFinalPos = Vector3.zero;
            }
        }

        private struct SkillWall
        {
            public Transform tr;
            public Vector3 halfSize;
            public Vector3 center;
        }

        private sealed class PathTrack
        {
            public System.Collections.Generic.List<Vector3> pts;
            public System.Collections.Generic.List<Vector3> bounces;
            public Vector3 lastDir;
            public bool done;
        }

        private static readonly System.Collections.Generic.List<SkillWall> skillWalls = new System.Collections.Generic.List<SkillWall>(8);
        private static readonly BallController[] simBallRefs = new BallController[16];
        private static readonly PathTrack cueTrack = new PathTrack();
        private static readonly PathTrack tgtTrack = new PathTrack();
        private static int lastWallScanFrame = -1;

        private static void ApplyGravityWellsStep(ref VirtualBall b, float dt)
        {
            if (simGravityWells.Count == 0) return;
            Vector3 v = b.vel; v.y = 0f;
            float speed = v.magnitude;
            if (speed < 0.03f) return;

            for (int wIdx = 0; wIdx < simGravityWells.Count; wIdx++)
            {
                var gw = simGravityWells[wIdx];
                if (gw.Radius <= 0.01f) continue;
                Vector3 d = gw.Center - b.pos; d.y = 0f;
                float dist = d.magnitude;
                if (dist > gw.Radius || dist < 0.004f) continue;

                float k = 1f - dist / gw.Radius;
                float k2 = k * k;
                Vector3 radial = d / dist;
                Vector3 tangent = Vector3.Cross(Vector3.up, radial);

                float radialPull = (5.5f + 24.0f * k2) + speed * (3.8f + 9.5f * k);
                float swirlPull = (1.6f + 6.0f * k) + speed * (1.35f * k);
                Vector3 acc = radial * radialPull + tangent * swirlPull;
                v += acc * dt;
                speed = v.magnitude;

                if (dist < 0.095f && speed > 0.45f)
                {
                    Vector3 orbitalDir = (radial * 0.68f + tangent * 0.73f).normalized;
                    Vector3 targetVel = orbitalDir * (speed * 0.84f);
                    v = Vector3.Lerp(v, targetVel, dt * 5.8f);
                    speed = v.magnitude;
                }
            }
            v.y = 0f;
            b.vel = v;
        }

        private static void ApplyRailRubIfSliding(ref VirtualBall b, float R, PhysicsConfig config, float dt)
        {
            float speed = b.vel.magnitude;
            if (speed <= 1e-4f) return;

            // Khớp với BallController.ApplyRailSlidingDragIfTouching khi bi lăn song song sát băng thẳng (trong 3mm)
            const float a = 0.002f;
            float shortHalfZ = TableWrapper.ShortCushionHalfSpanZ - a;
            float touchThresh = R + 0.003f;
            bool touchingStraightRail = false;
            Vector3 pos = b.pos;

            if (Mathf.Abs(pos.z) <= shortHalfZ)
            {
                if ((pos.x - TableWrapper.FootCushionX <= touchThresh && -b.vel.x < 0.02f) ||
                    (TableWrapper.HeadCushionX - pos.x <= touchThresh && b.vel.x < 0.02f))
                {
                    touchingStraightRail = true;
                }
            }
            if (!touchingStraightRail)
            {
                bool inLongSpan = (pos.x >= -1.014f + a && pos.x <= -0.076f) || (pos.x >= 0.064f && pos.x <= 1.002f - a);
                if (inLongSpan &&
                    ((TableWrapper.CushionHalfWidth - pos.z <= touchThresh && b.vel.z < 0.02f) ||
                     (pos.z - (-TableWrapper.CushionHalfWidth) <= touchThresh && -b.vel.z < 0.02f)))
                {
                    touchingStraightRail = true;
                }
            }

            if (!touchingStraightRail) return;

            float rScale = b.number == 0 ? simCueRollScale : (b.rollScale > 0f ? b.rollScale : 1f);
            float railRubDecel = 0.008f * 9.81f * rScale * dt;
            float newSpeed = Mathf.Max(0f, speed - railRubDecel);
            Vector3 vSlip = new Vector3(b.vel.x + (b.ang.z * R), 0f, b.vel.z - (b.ang.x * R));
            bool pureRolling = vSlip.magnitude <= 0.015f;
            if (pureRolling && newSpeed < config.RestLinearThreshold)
            {
                b.vel = Vector3.zero;
                b.ang = Vector3.zero;
                return;
            }
            b.vel *= (newSpeed / speed);
            if (pureRolling && R > 0.001f)
            {
                b.ang = new Vector3(b.vel.z / R, b.ang.y, -b.vel.x / R);
            }
        }

        /// <summary>
        /// Chạy thử cú đánh với bước thời gian chia nhỏ chống xuyên (anti-tunneling sub-stepping) và ghi lại
        /// quỹ đạo của bi cái + bi đầu tiên bi cái chạm. Đồng bộ đầy đủ ma sát sát băng, tường Tuyệt Kỹ và Hố Đen Trọng Lực.
        /// </summary>
        /// <param name="cueIgnores">Bi Cái Bóng Ma: trả về true nếu bi cái đi xuyên qua quả bi này.</param>
        /// <param name="captureSafetyScale">Tỷ lệ bán kính bắt bi (1.0 cho tia chính; &lt; 1.0 cho tia kiểm thử độ chắc chắn).</param>
        public static bool SimulateOracleShot(
            Vector3 shotDirection, float power01, Vector2 cueContact01, float cueElevationDeg,
            BallManager ballManager, PhysicsConfig config,
            System.Func<BallController, bool> cueIgnores,
            OracleSimResult result,
            float captureSafetyScale = 1f)
        {
            if (result == null) return false;
            result.Clear();
            if (ballManager == null || config == null) return false;
            var tableWrapper = ballManager.TableWrapper;

            EnsureJawsInitialized();
            var pockets = tableWrapper != null ? tableWrapper.Pockets : null;
            for (int p = 0; p < 6; p++)
            {
                if (pockets != null && p < pockets.Length && pockets[p] != null)
                {
                    Vector3 pp = pockets[p].PocketPosition;
                    pocketCentersXZ[p] = new Vector2(pp.x, pp.z);
                }
                else
                {
                    pocketCentersXZ[p] = GetDefaultPocketCenterXZ(p);
                }
            }
            CollectSkillWalls();
            simGravityWells.Clear();
            CollectGravityWells?.Invoke(simGravityWells);

            var allBalls = ballManager.AllBalls;
            if (allBalls == null) return false;
            int ballCount = 0;
            int cueIdx = -1;
            for (int i = 0; i < allBalls.Length && ballCount < 16; i++)
            {
                var b = allBalls[i];
                if (b == null || b.IsPocketed || !b.gameObject.activeInHierarchy) continue;
                Vector3 p = b.Rigidbody != null ? b.Rigidbody.position : b.transform.position;
                int idx = ballCount++;
                simBallRefs[idx] = b;
                simBalls[idx] = new VirtualBall
                {
                    number = b.BallNumber,
                    active = true,
                    pos = p, prevPos = p,
                    vel = Vector3.zero, prevVel = Vector3.zero,
                    ang = Vector3.zero, prevAng = Vector3.zero,
                    rollScale = b.BallNumber == 0 ? BallController.SkillCueRollingScale : b.SkillRollingFrictionScale,
                    lastBallStep = -1, lastCushionStep = -1
                };
                if (b.BallNumber == 0) cueIdx = idx;
            }
            if (cueIdx < 0) return false;

            // Vận tốc & xoáy ban đầu giống hệt ShotExecutor.ExecuteShot
            Vector3 shotDir = new Vector3(shotDirection.x, 0f, shotDirection.z);
            if (shotDir.sqrMagnitude < 1e-6f) return false;
            shotDir.Normalize();
            float shotPower = Mathf.Clamp01(power01);
            if (shotPower <= 0.001f) return false;

            float m = config.BallMass;
            float R = config.BallRadius;
            float breakMul = IsRackIntact(ballManager) ? 1.088f : 1f;
            float impulseMagnitude = shotPower * config.MaxShotImpulse * breakMul * Mathf.Max(0.1f, ShotExecutor.SkillImpulseMultiplier);
            Vector3 launchVelocity = shotDir * impulseMagnitude / m;
            Vector2 contact = Vector2.ClampMagnitude(cueContact01, 1f);
            Vector2 bOffset = contact * config.MaxContactOffset;
            launchVelocity /= 1f + config.OffsetSpeedLoss * bOffset.sqrMagnitude;
            Vector3 launchAngular = Vector3.zero;
            if (contact.sqrMagnitude > 0.001f && config.SpinStrength > 0f)
            {
                float k = 2.5f * launchVelocity.magnitude / 0.02855f * config.SpinStrength;
                Vector3 axis = Vector3.Cross(Vector3.up, shotDir).normalized;
                launchAngular = axis * (bOffset.y * k) + Vector3.up * (-bOffset.x * k);
            }
            float elevation = Mathf.Clamp(cueElevationDeg, 0f, config.MaxCueElevation);
            if (breakMul <= 1f && elevation >= config.MinJumpAngle)
            {
                launchVelocity *= Mathf.Cos(elevation * Mathf.Deg2Rad);
            }

            simBalls[cueIdx].vel = simBalls[cueIdx].prevVel = launchVelocity;
            simBalls[cueIdx].ang = simBalls[cueIdx].prevAng = launchAngular;

            InitTrack(cueTrack, result.CuePts, result.CueBounces, simBalls[cueIdx].pos, launchVelocity);
            tgtTrack.pts = result.TgtPts;
            tgtTrack.bounces = result.TgtBounces;
            tgtTrack.done = true;
            int tgtIdx = -1;

            float dt = Time.fixedDeltaTime > 0.0005f ? Time.fixedDeltaTime : 0.01f;
            int maxSteps = Mathf.CeilToInt(7f / dt);
            float eBall = Mathf.Clamp(config.BallRestitution, 0.5f, 1f);
            float triggerRadius = 2f * R + 0.0028f;
            float triggerRadiusSq = triggerRadius * triggerRadius;
            float maxAllowedDisp = R * 0.45f; // Tối đa ~1.28cm mỗi bước con -> triệt tiêu xuyên má lỗ / mũi băng / bi cản ở lực mạnh!
            int subStepId = 0;

            float prevRollScale = simCueRollScale;
            simCueRollScale = BallController.SkillCueRollingScale;
            try
            {
                for (int step = 1; step <= maxSteps; step++)
                {
                    float maxSpeedSq = 0f;
                    for (int i = 0; i < ballCount; i++)
                    {
                        if (!simBalls[i].active) continue;
                        float s2 = simBalls[i].vel.sqrMagnitude;
                        if (s2 > maxSpeedSq) maxSpeedSq = s2;
                    }
                    float maxDisp = Mathf.Sqrt(maxSpeedSq) * dt;
                    int subSteps = maxDisp > maxAllowedDisp ? Mathf.Clamp(Mathf.CeilToInt(maxDisp / maxAllowedDisp), 2, 6) : 1;
                    float subDt = dt / subSteps;
                    simDt = subDt;

                    bool anyMovingOuter = false;
                    for (int sub = 0; sub < subSteps; sub++)
                    {
                        subStepId++;
                        bool anyMoving = false;
                        for (int i = 0; i < ballCount; i++)
                        {
                            if (!simBalls[i].active) continue;
                            ApplyClothSpinStep(ref simBalls[i], config, subDt);
                            ApplyGravityWellsStep(ref simBalls[i], subDt);
                            if (simBalls[i].vel.sqrMagnitude > 1e-7f || simBalls[i].ang.sqrMagnitude > 1e-5f) anyMoving = true;
                            simBalls[i].prevPos = simBalls[i].pos;
                            simBalls[i].prevVel = simBalls[i].vel;
                            simBalls[i].prevAng = simBalls[i].ang;
                        }
                        if (!anyMoving) break;
                        anyMovingOuter = true;

                        for (int i = 0; i < ballCount; i++)
                        {
                            if (!simBalls[i].active) continue;
                            simBalls[i].pos += simBalls[i].vel * subDt;
                        }

                        // Va chạm bi-bi (TOI) giống BallController.HandleBallCollisionResponse
                        for (int i = 0; i < ballCount; i++)
                        {
                            if (!simBalls[i].active) continue;
                            for (int j = i + 1; j < ballCount; j++)
                            {
                                if (!simBalls[j].active) continue;
                                if ((i == cueIdx || j == cueIdx) && cueIgnores != null)
                                {
                                    var other = simBallRefs[i == cueIdx ? j : i];
                                    if (other != null && cueIgnores(other)) continue;
                                }

                                Vector3 diffCurr = simBalls[i].pos - simBalls[j].pos; diffCurr.y = 0f;
                                Vector3 diffPrev = simBalls[i].prevPos - simBalls[j].prevPos; diffPrev.y = 0f;
                                if (diffCurr.sqrMagnitude > triggerRadiusSq && diffPrev.sqrMagnitude > triggerRadiusSq) continue;

                                bool before = simBalls[i].lastBallStep == subStepId;
                                ResolvePairCollision(ref simBalls[i], ref simBalls[j], subStepId, subDt, R, eBall, config);
                                if (before || simBalls[i].lastBallStep != subStepId) continue;

                                // Có va chạm thực sự giữa i và j trong bước con này
                                Vector3 ci = lastPairContact1, cj = lastPairContact2;
                                if (i == cueIdx || j == cueIdx)
                                {
                                    int otherIdx = i == cueIdx ? j : i;
                                    Vector3 cueC = i == cueIdx ? ci : cj;
                                    Vector3 othC = i == cueIdx ? cj : ci;
                                    if (!cueTrack.done) AddTrackPoint(cueTrack, cueC, simBalls[cueIdx].vel, false);
                                    if (tgtIdx < 0)
                                    {
                                        tgtIdx = otherIdx;
                                        result.TargetBallNumber = simBalls[otherIdx].number;
                                        result.GhostPos = cueC;
                                        result.TargetStartPos = othC;
                                        result.CuePreContactCount = result.CuePts.Count;
                                        InitTrack(tgtTrack, result.TgtPts, result.TgtBounces, othC, simBalls[otherIdx].vel);
                                        continue;
                                    }
                                }
                                if (tgtIdx >= 0 && !tgtTrack.done && (i == tgtIdx || j == tgtIdx))
                                {
                                    Vector3 tC = i == tgtIdx ? ci : cj;
                                    AddTrackPoint(tgtTrack, tC, simBalls[tgtIdx].vel, false);
                                    if (!result.TargetHitOtherBall)
                                    {
                                        result.TargetHitOtherBall = true;
                                        result.TargetSecondContactPos = tC;
                                    }
                                }
                            }
                        }

                        // Băng thẳng + 12 má lỗ + tường Tuyệt Kỹ + ma sát cọ thành băng
                        for (int i = 0; i < ballCount; i++)
                        {
                            if (!simBalls[i].active || simBalls[i].vel.sqrMagnitude < 1e-7f) continue;
                            ResolveCushionAndJawCollisions(ref simBalls[i], subStepId, R, config);
                            if (simBalls[i].lastCushionStep != subStepId) ResolveSkillWallCollisions(ref simBalls[i], subStepId, R, config);

                            if (simBalls[i].lastCushionStep == subStepId)
                            {
                                if (i == cueIdx && !cueTrack.done) AddTrackPoint(cueTrack, lastCushionContact, simBalls[i].vel, true);
                                else if (i == tgtIdx && !tgtTrack.done) AddTrackPoint(tgtTrack, lastCushionContact, simBalls[i].vel, true);
                            }
                            else
                            {
                                ApplyRailRubIfSliding(ref simBalls[i], R, config, subDt);
                            }
                        }

                        // Kiểm tra rơi lỗ tại vị trí cuối bước con (giống PocketDetector)
                        for (int i = 0; i < ballCount; i++)
                        {
                            if (!simBalls[i].active) continue;
                            if (!TryCheckOracleCapture(ref simBalls[i], simBallRefs[i], captureSafetyScale, out int pId)) continue;

                            Vector3 capPos = simBalls[i].pos;
                            simBalls[i].active = false;
                            simBalls[i].vel = Vector3.zero;
                            simBalls[i].ang = Vector3.zero;
                            Vector3 pc = new Vector3(pocketCentersXZ[pId].x, capPos.y, pocketCentersXZ[pId].y);
                            if (i == cueIdx && !cueTrack.done)
                            {
                                cueTrack.pts.Add(capPos);
                                cueTrack.done = true;
                                result.CuePocketId = pId;
                                result.CuePocketPos = pc;
                            }
                            else if (i == tgtIdx && !tgtTrack.done)
                            {
                                tgtTrack.pts.Add(capPos);
                                tgtTrack.done = true;
                                result.TgtPocketId = pId;
                                result.TgtPocketPos = pc;
                            }
                        }

                        // Theo dõi đổi hướng (cong do xoáy / Hố Đen) và điểm dừng
                        UpdateTrackFree(cueTrack, ref simBalls[cueIdx], subStepId);
                        if (tgtIdx >= 0) UpdateTrackFree(tgtTrack, ref simBalls[tgtIdx], subStepId);

                        if (cueTrack.done && (tgtIdx < 0 || tgtTrack.done)) break;
                    }

                    if (!anyMovingOuter) break;
                    if (cueTrack.done && (tgtIdx < 0 || tgtTrack.done)) break;
                }
            }
            finally
            {
                simCueRollScale = prevRollScale;
                for (int i = 0; i < 16; i++) simBallRefs[i] = null;
            }

            // Chốt điểm cuối nếu hết thời gian mô phỏng
            if (!cueTrack.done) cueTrack.pts.Add(simBalls[cueIdx].pos);
            if (tgtIdx >= 0 && !tgtTrack.done) tgtTrack.pts.Add(simBalls[tgtIdx].pos);
            result.CueFinalPos = result.CuePts.Count > 0 ? result.CuePts[result.CuePts.Count - 1] : simBalls[cueIdx].pos;
            result.TgtFinalPos = result.TgtPts.Count > 0 ? result.TgtPts[result.TgtPts.Count - 1] : Vector3.zero;
            if (result.TargetBallNumber < 0) result.CuePreContactCount = result.CuePts.Count;
            return true;
        }

        private static void InitTrack(PathTrack t, System.Collections.Generic.List<Vector3> pts, System.Collections.Generic.List<Vector3> bounces, Vector3 start, Vector3 vel)
        {
            t.pts = pts;
            t.bounces = bounces;
            t.pts.Add(start);
            vel.y = 0f;
            t.lastDir = vel.sqrMagnitude > 1e-8f ? vel.normalized : Vector3.zero;
            t.done = false;
        }

        private static void AddTrackPoint(PathTrack t, Vector3 p, Vector3 velAfter, bool isBounce)
        {
            t.pts.Add(p);
            if (isBounce) t.bounces.Add(p);
            velAfter.y = 0f;
            if (velAfter.sqrMagnitude > 1e-8f) t.lastDir = velAfter.normalized;
        }

        private static void UpdateTrackFree(PathTrack t, ref VirtualBall b, int step)
        {
            if (t.done) return;
            if (!b.active) { t.done = true; return; }
            Vector3 v = b.vel; v.y = 0f;
            if (v.sqrMagnitude < 1e-7f)
            {
                // Bi dừng hẳn
                t.pts.Add(b.pos);
                t.done = true;
                return;
            }
            if (b.lastCushionStep == step || b.lastBallStep == step) return;
            Vector3 dir = v.normalized;
            if (t.lastDir.sqrMagnitude > 0.5f && Vector3.Dot(dir, t.lastDir) < 0.99966f) // ~1.5°
            {
                t.pts.Add(b.pos);
                t.lastDir = dir;
            }
            else if (t.lastDir.sqrMagnitude < 0.5f)
            {
                t.lastDir = dir;
            }
        }

        private static bool TryCheckOracleCapture(ref VirtualBall b, BallController bRef, float captureSafetyScale, out int capturedPocketId)
        {
            Vector2 ballXZ = new Vector2(b.pos.x, b.pos.z);
            float speed = b.vel.magnitude;
            float scale = Mathf.Clamp(captureSafetyScale, 0.75f, 1.0f);
            for (int p = 0; p < 6; p++)
            {
                if (bRef != null && PocketDetector.SkillPocketBlocked != null && PocketDetector.SkillPocketBlocked(p, bRef)) continue;
                float dist = Vector2.Distance(ballXZ, pocketCentersXZ[p]);
                bool isCorner = (p != 2 && p != 3);
                float baseCap = isCorner ? 0.098f : 0.085f;
                float minCap = isCorner ? 0.078f : 0.065f;
                float effective = Mathf.Max(minCap, baseCap - 0.008f * Mathf.Max(0f, speed - 2f));
                if (bRef != null && PocketDetector.SkillCaptureBonus != null)
                    effective += Mathf.Max(0f, PocketDetector.SkillCaptureBonus(p, bRef));
                if (dist <= effective * scale)
                {
                    capturedPocketId = p;
                    return true;
                }
            }
            capturedPocketId = -1;
            return false;
        }

        /// <summary>Thu thập các collider Tuyệt Kỹ (Tường Băng, khiên Phong Ấn) đang có trên bàn.</summary>
        private static void CollectSkillWalls()
        {
            if (lastWallScanFrame == Time.frameCount) return;
            lastWallScanFrame = Time.frameCount;
            skillWalls.Clear();
            var boxes = Object.FindObjectsOfType<BoxCollider>();
            for (int i = 0; i < boxes.Length; i++)
            {
                var bc = boxes[i];
                if (bc == null || !bc.enabled || bc.isTrigger || !bc.gameObject.activeInHierarchy) continue;
                if (!bc.gameObject.name.StartsWith("Cushion_Skill")) continue;
                skillWalls.Add(new SkillWall { tr = bc.transform, center = bc.center, halfSize = bc.size * 0.5f });
            }
        }

        private static void ResolveSkillWallCollisions(ref VirtualBall b, int step, float R, PhysicsConfig config)
        {
            if (skillWalls.Count == 0 || b.lastCushionStep == step) return;
            for (int k = 0; k < skillWalls.Count; k++)
            {
                var w = skillWalls[k];
                if (w.tr == null) continue;
                Vector3 local = w.tr.InverseTransformPoint(b.pos) - w.center;
                Vector3 clampedLocal = new Vector3(
                    Mathf.Clamp(local.x, -w.halfSize.x, w.halfSize.x),
                    local.y,
                    Mathf.Clamp(local.z, -w.halfSize.z, w.halfSize.z));
                Vector3 closest = w.tr.TransformPoint(clampedLocal + w.center);
                Vector3 diff = b.pos - closest; diff.y = 0f;
                if (diff.sqrMagnitude > R * R) continue;

                // Pháp tuyến mặt phẳng chuẩn giống BallController.TryResolveCushionPlanarNormal (Cushion_Skill*)
                Vector3 nWorld = diff.sqrMagnitude > 1e-10f ? diff.normalized : -b.vel.normalized;
                Vector3 nLocal = w.tr.InverseTransformDirection(nWorld);
                Vector3 axis = Mathf.Abs(nLocal.z) >= Mathf.Abs(nLocal.x) * 0.35f
                    ? w.tr.forward * Mathf.Sign(nLocal.z)
                    : w.tr.right * Mathf.Sign(nLocal.x);
                axis.y = 0f;
                if (axis.sqrMagnitude < 1e-6f) continue;
                axis.Normalize();
                if (-Vector3.Dot(b.vel, axis) < 0.02f) continue;

                float planeD = closest.x * axis.x + closest.z * axis.z;
                if (ApplyCushionBounce(ref b, axis, planeD, false, step, R, config)) return;
            }
        }

        private static bool IsRackIntact(BallManager ballManager)
        {
            var objectBalls = ballManager.GetActiveObjectBalls();
            if (objectBalls == null || objectBalls.Count < 15) return false;

            Vector3 min = new Vector3(float.MaxValue, 0f, float.MaxValue);
            Vector3 max = new Vector3(float.MinValue, 0f, float.MinValue);
            for (int i = 0; i < objectBalls.Count; i++)
            {
                Vector3 p = objectBalls[i].transform.position;
                if (p.x < min.x) min.x = p.x;
                if (p.x > max.x) max.x = p.x;
                if (p.z < min.z) min.z = p.z;
                if (p.z > max.z) max.z = p.z;
            }

            return (max.x - min.x) < 0.33f && (max.z - min.z) < 0.33f;
        }
    }
}

