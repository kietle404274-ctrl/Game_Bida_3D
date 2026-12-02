using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Game.Billiards.Camera;
using Game.Billiards.Core;
using Game.Billiards.Match;
using Game.Billiards.Physics;

namespace Game.Billiards.AI
{
    public class AIController : MonoBehaviour
    {
        [Header("AI Configuration")]
        [SerializeField] private bool isAIEnabled = true;
        [SerializeField] private int aiPlayerIndex = 1; // Mặc định Player B (1) là AI
        [SerializeField] private AIDifficulty difficulty = AIDifficulty.Normal;

        [Header("System References")]
        [SerializeField] private MatchStateManager matchStateManager;
        [SerializeField] private TurnManager turnManager;
        [SerializeField] private BallManager ballManager;
        [SerializeField] private TableWrapper tableWrapper;
        [SerializeField] private ShotExecutor shotExecutor;
        [SerializeField] private CueController cueController;
        [SerializeField] private CameraDirector cameraDirector;
        [SerializeField] private BallInHandController ballInHandController;

        [Header("Pacing")]
        [SerializeField] private float thinkDurationSeconds = 0.35f;
        [Tooltip("Thời gian AI loay hoay ngắm (ngẫu nhiên trong khoảng này) trước khi đánh")]
        [SerializeField] private float aimWanderMinSeconds = 0.6f;
        [SerializeField] private float aimWanderMaxSeconds = 1.0f;

        [Header("Debug")]
        [Tooltip("Bật để AI cố tình đánh bi cái xuống lỗ (scratch) mỗi lượt — dùng test đặt bi. Trong lúc chơi bấm F9 để bật/tắt.")]
        [SerializeField] private bool debugForceFoul = false;

        private AIDifficultyProfile currentProfile;
        private Coroutine activeAIRoutine;

        public bool IsAIEnabled => isAIEnabled;
        public AIDifficulty Difficulty => difficulty;
        public AIDifficultyProfile CurrentProfile => currentProfile;

        public event Action<ShotCandidate> OnAIDecisionMade;

        private void Awake()
        {
            ApplyDifficultyProfile();
            // Ép buộc giới hạn nhịp độ tối đa để không bao giờ bị scene serialization cũ (1s suy nghĩ + 2-3s ngắm) ghi đè
            thinkDurationSeconds = Mathf.Min(thinkDurationSeconds, 0.35f);
            aimWanderMinSeconds = Mathf.Min(aimWanderMinSeconds, 0.5f);
            aimWanderMaxSeconds = Mathf.Min(aimWanderMaxSeconds, 0.9f);
        }

        private void Update()
        {
            if (UnityEngine.Input.GetKeyDown(KeyCode.F9))
            {
                debugForceFoul = !debugForceFoul;
                Debug.Log($"[AIController] DEBUG ep AI danh loi (scratch): {(debugForceFoul ? "BAT" : "TAT")}");
            }
        }

        public void Initialize(
            MatchStateManager stateMgr, 
            TurnManager tManager, 
            BallManager bManager, 
            TableWrapper tWrapper, 
            ShotExecutor executor, 
            CueController cueCtrl, 
            CameraDirector camDir, 
            BallInHandController bihCtrl)
        {
            matchStateManager = stateMgr;
            turnManager = tManager;
            ballManager = bManager;
            tableWrapper = tWrapper;
            shotExecutor = executor;
            cueController = cueCtrl;
            cameraDirector = camDir;
            ballInHandController = bihCtrl;

            ApplyDifficultyProfile();
            SubscribeEvents();
        }

        public void SetDifficulty(AIDifficulty newDifficulty)
        {
            difficulty = newDifficulty;
            ApplyDifficultyProfile();
        }

        public void SetAIEnabled(bool enabled, int playerIndex = 1)
        {
            isAIEnabled = enabled;
            aiPlayerIndex = playerIndex;

            if (!isAIEnabled)
            {
                CancelActiveRoutine();
                return;
            }

            if (IsMyTurn())
            {
                EvaluateCurrentStateAndAct();
            }
        }

        private void ApplyDifficultyProfile()
        {
            currentProfile = AIDifficultyProfile.GetProfile(difficulty);
            if (currentProfile != null)
            {
                Debug.Log($"[AIController] Đã nạp Profile độ khó: {currentProfile.displayName} (difficulty={difficulty}, MaxCutAngle={currentProfile.maxCutAngleDegrees}°, AimNoise={currentProfile.aimNoiseDegrees}°, PowerNoise={currentProfile.powerNoiseFraction:P0}, UsePositionPlay={currentProfile.usePositionPlay}, wPosition={currentProfile.wPosition}, AllowKick={currentProfile.allowKickShots}, AllowCombo={currentProfile.allowComboShots}, AllowBank={currentProfile.allowBankShots})");
            }
        }

        private void SubscribeEvents()
        {
            if (matchStateManager != null)
            {
                matchStateManager.OnPhaseChanged -= HandlePhaseChanged;
                matchStateManager.OnPhaseChanged += HandlePhaseChanged;

                matchStateManager.OnRackStarted -= HandleRackStarted;
                matchStateManager.OnRackStarted += HandleRackStarted;

                matchStateManager.OnRackEnded -= HandleRackEnded;
                matchStateManager.OnRackEnded += HandleRackEnded;
                matchStateManager.OnMatchWon -= HandleMatchWon;
                matchStateManager.OnMatchWon += HandleMatchWon;
            }

            if (turnManager != null)
            {
                turnManager.OnTurnChanged -= HandleTurnChanged;
                turnManager.OnTurnChanged += HandleTurnChanged;
            }
        }

        private void OnDestroy()
        {
            if (matchStateManager != null)
            {
                matchStateManager.OnPhaseChanged -= HandlePhaseChanged;
                matchStateManager.OnRackStarted -= HandleRackStarted;
                matchStateManager.OnRackEnded -= HandleRackEnded;
                matchStateManager.OnMatchWon -= HandleMatchWon;
            }

            if (turnManager != null)
            {
                turnManager.OnTurnChanged -= HandleTurnChanged;
            }

            if (activeAIRoutine != null)
            {
                StopCoroutine(activeAIRoutine);
                activeAIRoutine = null;
            }
        }

        private void HandleRackEnded(Core.RackOutcome outcome)
        {
            CancelActiveRoutine();
        }

        private void HandleMatchWon(int winnerIndex)
        {
            CancelActiveRoutine();
        }

        /// <summary>Dừng mọi hành động đang dở của AI (suy nghĩ, ngắm, đặt bi) khi ván/trận kết thúc.</summary>
        private void CancelActiveRoutine()
        {
            if (activeAIRoutine != null)
            {
                StopCoroutine(activeAIRoutine);
                activeAIRoutine = null;
            }
        }

        private bool IsShotAllowedPhase()
        {
            if (matchStateManager == null) return false;
            var p = matchStateManager.CurrentPhase;
            return p == MatchPhase.Aiming || p == MatchPhase.BreakSetup;
        }

        private bool IsMyTurn()
        {
            if (!isAIEnabled || matchStateManager == null || matchStateManager.State == null)
                return false;

            return matchStateManager.CurrentPlayerIndex == aiPlayerIndex;
        }

        private void HandleTurnChanged(int newPlayerIndex)
        {
            Debug.Log($"[AIController] TurnChanged -> {newPlayerIndex} (aiIndex={aiPlayerIndex}, enabled={isAIEnabled})");
            if (newPlayerIndex == aiPlayerIndex && isAIEnabled)
            {
                EvaluateCurrentStateAndAct();
            }
        }

        private void HandlePhaseChanged(MatchPhase newPhase)
        {
            if (IsMyTurn())
            {
                EvaluateCurrentStateAndAct();
            }
        }

        private void HandleRackStarted()
        {
            if (IsMyTurn())
            {
                EvaluateCurrentStateAndAct();
            }
        }

        private void EvaluateCurrentStateAndAct()
        {
            if (!IsMyTurn()) return;

            if (activeAIRoutine != null)
            {
                StopCoroutine(activeAIRoutine);
            }

            MatchPhase phase = matchStateManager.CurrentPhase;
            Debug.Log($"[AIController] Evaluate: phase={phase}");

            if (phase == MatchPhase.BallInHand)
            {
                activeAIRoutine = StartCoroutine(AIBallInHandRoutine());
            }
            else if (phase == MatchPhase.Aiming || phase == MatchPhase.BreakSetup)
            {
                activeAIRoutine = StartCoroutine(AIAimingAndShotRoutine());
            }
        }

        private IEnumerator AIBallInHandRoutine()
        {
            if (cameraDirector != null) cameraDirector.SwitchToOpponentCamera();

            // Khoảng nghỉ tạo nhịp điệu tự nhiên như cơ thủ đang suy nghĩ
            yield return new WaitForSeconds(thinkDurationSeconds * 0.7f);

            if (!IsMyTurn() || matchStateManager.CurrentPhase != MatchPhase.BallInHand)
            {
                activeAIRoutine = null;
                yield break;
            }

            bool headStringOnly = (ballInHandController != null) && ballInHandController.IsHeadStringOnly;
            Vector3 bestPos = BallInHandPlanner.FindBestPlacement(
                headStringOnly, 
                matchStateManager.State, 
                ballManager, 
                tableWrapper, 
                currentProfile
            );

            if (ballInHandController != null)
            {
                ballInHandController.TryPlaceBallAt(bestPos);
                yield return new WaitForSeconds(0.4f);
                ballInHandController.ConfirmPlacement();
            }

            activeAIRoutine = null;
        }

        private IEnumerator AIAimingAndShotRoutine()
        {
            // Mọi lượt của AI (kể cả cú phá bi) dùng camera góc nhìn đối thủ (thấy toàn bàn)
            if (cameraDirector != null)
                cameraDirector.SwitchToOpponentCamera();

            // Suy nghĩ trước khi ra quyết định
            yield return new WaitForSeconds(thinkDurationSeconds);

            // Đặt lại camera đối thủ phòng khi intro dàn bi/handler khác đã chuyển về camera ngắm
            if (cameraDirector != null && cameraDirector.CurrentState != CameraState.OpponentView)
                cameraDirector.SwitchToOpponentCamera();

            if (!IsMyTurn() || (matchStateManager.CurrentPhase != MatchPhase.Aiming && matchStateManager.CurrentPhase != MatchPhase.BreakSetup))
            {
                activeAIRoutine = null;
                yield break;
            }

            var cueBall = (ballManager != null) ? ballManager.CueBall : null;
            if (cueBall == null)
            {
                activeAIRoutine = null;
                yield break;
            }

            Vector3 cuePos = cueBall.transform.position;
            ShotCandidate chosenCandidate = null;

            // 1. Trường hợp Khai cuộc (Break Shot)
            if (matchStateManager.State.turnSequence == 0 || matchStateManager.CurrentPhase == MatchPhase.BreakSetup)
            {
                chosenCandidate = GenerateBreakCandidate(cuePos);
            }
            else
            {
                // 2. Lượt đánh thường: Lập danh sách ứng viên (Pot candidates)
                var potCandidates = ShotCandidateGenerator.GenerateAllPotCandidates(
                    cuePos, 
                    matchStateManager.State, 
                    ballManager, 
                    tableWrapper, 
                    currentProfile
                );

                List<ShotCandidate> allCandidates = new List<ShotCandidate>(potCandidates);

                // Thêm phương án đánh bi mượn (Combo Shots) nếu cấp độ cho phép
                if (currentProfile != null && currentProfile.allowComboShots)
                {
                    var comboCandidates = ShotCandidateGenerator.GenerateComboCandidates(
                        cuePos,
                        matchStateManager.State,
                        ballManager,
                        tableWrapper,
                        currentProfile
                    );
                    if (comboCandidates != null && comboCandidates.Count > 0)
                    {
                        allCandidates.AddRange(comboCandidates);
                    }
                }

                // Thêm phương án đánh bi mục tiêu dội băng vào lỗ (Bank Shots) nếu được phép
                if (currentProfile != null && currentProfile.allowBankShots)
                {
                    var bankCandidates = ShotCandidateGenerator.GenerateBankCandidates(
                        cuePos,
                        matchStateManager.State,
                        ballManager,
                        tableWrapper,
                        currentProfile
                    );
                    if (bankCandidates != null && bankCandidates.Count > 0)
                    {
                        allCandidates.AddRange(bankCandidates);
                    }
                }

                // 4. Chọn phương án tấn công tốt nhất (Ăn thẳng, Combo, Bắn băng).
                // Nếu không có cửa ăn nào (allCandidates.Count == 0), chuyển sang GenerateFallbackShot thông minh:
                // ưu tiên chạm thẳng bi hợp lệ có đường thoáng (đủ lực chạm băng), nếu bị giấu bi hoàn toàn mới dùng Kick 1 băng.
                chosenCandidate = UtilityEvaluator.SelectBestCandidate(allCandidates, currentProfile);

                if (chosenCandidate == null)
                {
                    chosenCandidate = GenerateFallbackShot(cuePos);
                }

                if (chosenCandidate != null)
                {
                    Debug.Log($"[AIController] Decision: type={chosenCandidate.shotType}, target={chosenCandidate.targetBallNumber}, pocket={chosenCandidate.targetPocketId}, utility={chosenCandidate.finalUtilityScore:F2}, power={chosenCandidate.estimatedPower01:F2}");
                }
            }

            OnAIDecisionMade?.Invoke(chosenCandidate);

            // 3. Chuyển candidate thành ShotCommand có thêm sai số theo cấp độ khó
            ShotCommand finalCommand = chosenCandidate.ToShotCommand(aiPlayerIndex, currentProfile);

            // DEBUG: ép AI đánh bi cái thẳng xuống lỗ gần nhất để test nhanh đặt bi
            if (debugForceFoul && tableWrapper != null && tableWrapper.Pockets != null)
            {
                float bestDist = float.MaxValue;
                Vector3 bestDir = finalCommand.direction;
                foreach (var pocket in tableWrapper.Pockets)
                {
                    if (pocket == null) continue;
                    Vector3 to = pocket.PocketPosition - cuePos;
                    to.y = 0f;
                    if (to.sqrMagnitude > 0.01f && to.sqrMagnitude < bestDist)
                    {
                        bestDist = to.sqrMagnitude;
                        bestDir = to.normalized;
                    }
                }
                finalCommand.direction = bestDir;
                finalCommand.power01 = 0.6f;
            }

            // 4. Đồng bộ hướng ngắm hiển thị gậy cơ và camera
            if (cameraDirector != null)
            {
                cameraDirector.SetCueBallTarget(cueBall.transform);
            }

            if (cueController != null)
            {
                cueController.SetAimingState(true);
                cueController.UpdateAim(finalCommand.direction, finalCommand.power01);
            }

            // Loay hoay ngắm 2-3 giây cho giống người thật: cơ lắc qua lại quanh hướng đã chọn rồi thu hẹp dần về đúng hướng
            float wanderDuration = UnityEngine.Random.Range(aimWanderMinSeconds, aimWanderMaxSeconds);
            float wanderTimer = 0f;
            float phaseA = UnityEngine.Random.Range(0f, 6.28f);
            float phaseB = UnityEngine.Random.Range(0f, 6.28f);
            float startOffset = UnityEngine.Random.Range(8f, 16f) * (UnityEngine.Random.value < 0.5f ? -1f : 1f);

            while (wanderTimer < wanderDuration)
            {
                if (!IsMyTurn() || !IsShotAllowedPhase()) { activeAIRoutine = null; yield break; }

                float t = wanderTimer / wanderDuration;
                float damping = 1f - Mathf.SmoothStep(0f, 1f, t); // 1 -> 0
                float wobbleDeg = (startOffset * Mathf.Cos(t * 3.2f) + 3.5f * Mathf.Sin(wanderTimer * 5.1f + phaseA)) * damping;
                float powerWobble = 0.07f * Mathf.Sin(wanderTimer * 3.7f + phaseB) * damping;

                Vector3 wobbleDir = Quaternion.Euler(0f, wobbleDeg, 0f) * finalCommand.direction;
                if (cueController != null)
                {
                    cueController.UpdateAim(wobbleDir, Mathf.Clamp01(finalCommand.power01 + powerWobble));
                }

                wanderTimer += Time.deltaTime;
                yield return null;
            }

            if (!IsMyTurn() || !IsShotAllowedPhase()) { activeAIRoutine = null; yield break; }

            if (cueController != null)
            {
                cueController.UpdateAim(finalCommand.direction, finalCommand.power01);
            }

            // Dừng ngắn trước khi hạ cơ đánh
            yield return new WaitForSeconds(0.15f);

            // 5. Thực thi cú đánh qua ShotExecutor (dùng chung pipeline với người chơi theo Rule A09)
            if (cameraDirector != null)
            {
                cameraDirector.TryActivatePredictedEightBallPocketCamera(finalCommand, ballManager, tableWrapper);
            }

            if (cueController != null)
            {
                cueController.TriggerStrikeAnimation(() =>
                {
                    if (shotExecutor != null && IsShotAllowedPhase())
                    {
                        shotExecutor.ExecuteShot(finalCommand);
                    }
                    if (cameraDirector != null)
                    {
                        cameraDirector.SwitchToOpponentCamera();
                    }
                });
            }
            else if (shotExecutor != null)
            {
                shotExecutor.ExecuteShot(finalCommand);
                if (cameraDirector != null)
                {
                    cameraDirector.SwitchToOpponentCamera();
                }
            }

            activeAIRoutine = null;
        }

        private ShotCandidate GenerateBreakCandidate(Vector3 cuePos)
        {
            Vector3 targetApex = (tableWrapper != null) ? tableWrapper.FootSpot : new Vector3(-0.502f, 0.8635f, 0f);

            // Cơ thủ AI chọn vị trí đặt bi cái trong vùng Bếp (Kitchen) giống cơ thủ thực tế
            // (phá từ cánh trái, cánh phải hoặc lệch nhẹ khỏi tâm để mở dàn bi tốt nhất)
            if (ballInHandController != null && tableWrapper != null)
            {
                float[] zOffsets = { -0.26f, -0.14f, 0f, 0.14f, 0.26f };
                float chosenZ = zOffsets[UnityEngine.Random.Range(0, zOffsets.Length)] + UnityEngine.Random.Range(-0.03f, 0.03f);
                float chosenX = tableWrapper.HeadStringX + UnityEngine.Random.Range(0.01f, 0.08f);
                Vector3 kitchenPos = new Vector3(chosenX, tableWrapper.HeadSpot.y, chosenZ);
                if (ballInHandController.PlaceCueBallInKitchen(kitchenPos, true) && ballManager != null && ballManager.CueBall != null)
                {
                    cuePos = ballManager.CueBall.transform.position;
                }
            }

            Vector3 breakDir = (targetApex - cuePos);
            breakDir.y = 0f;
            breakDir = breakDir.normalized;

            // Lực đề-pa mạnh chuẩn giải đấu (88% - 98%)
            float breakPower = UnityEngine.Random.Range(0.88f, 0.98f);

            return new ShotCandidate
            {
                shotType = AIShotType.Break,
                targetBallNumber = 1,
                targetPocketId = -1,
                aimDirection = breakDir,
                estimatedPower01 = breakPower,
                estimatedSpin = new Vector2(0f, 0.08f), // Ngọn cơ hơi trên tâm nhẹ để ghìm bi cái (Squat & Pop)
                isSafety = false,
                isLegalBreak = true,
                finalUtilityScore = 1.0f
            };
        }

        private ShotCandidate GenerateFallbackShot(Vector3 cuePos)
        {
            // 1. Ưu tiên tìm bi hợp lệ CÓ ĐƯỜNG NHÌN THẲNG THÔNG THOÁNG (kể cả chạm má trái/phải)
            //    để đánh dứt khoát đủ lực chạm băng hợp luật WPA, tuyệt đối tránh đâm xuyên qua bi cản hoặc đánh quá nhẹ 0.22!
            if (matchStateManager != null && ballManager != null)
            {
                var legalBalls = TableStateAnalyzer.GetLegalTargetBalls(matchStateManager.State, ballManager);
                float[] lateralOffsets = { 0f, -0.55f, 0.55f, -1.05f, 1.05f, -1.45f, 1.45f };

                int bestClearTarget = -1;
                Vector3 bestClearDir = Vector3.forward;
                float bestClearScore = -1f;
                float bestClearDist = 0.6f;

                int leastBlockedTarget = -1;
                Vector3 leastBlockedDir = Vector3.forward;
                float leastBlockedMinDist = -1f;
                float leastBlockedDist = 0.6f;

                foreach (int bNum in legalBalls)
                {
                    var b = ballManager.GetBall(bNum);
                    if (b == null || b.IsPocketed || !b.gameObject.activeInHierarchy) continue;

                    Vector3 targetPos = b.transform.position;
                    Vector3 toBall = targetPos - cuePos;
                    toBall.y = 0f;
                    float dist = toBall.magnitude;
                    if (dist < 0.02f) continue;

                    Vector3 baseDir = toBall / dist;
                    Vector3 perp = new Vector3(-baseDir.z, 0f, baseDir.x);
                    int[] ignored = new int[] { 0, bNum };

                    // Ghi nhận phương án dự phòng ít bị chắn nhất phòng trường hợp bị snooker tuyệt đối
                    PathClearanceChecker.IsSegmentClear(cuePos, targetPos, PathClearanceChecker.MIN_CLEARANCE_RADIUS, ignored, ballManager, out float centerMinDist);
                    if (centerMinDist > leastBlockedMinDist)
                    {
                        leastBlockedMinDist = centerMinDist;
                        leastBlockedTarget = bNum;
                        leastBlockedDir = baseDir;
                        leastBlockedDist = dist;
                    }

                    for (int o = 0; o < lateralOffsets.Length; o++)
                    {
                        float offsetR = lateralOffsets[o] * PathClearanceChecker.BALL_RADIUS;
                        Vector3 aimPoint = targetPos + perp * offsetR;
                        Vector3 toAim = aimPoint - cuePos;
                        toAim.y = 0f;
                        float aimDist = toAim.magnitude;
                        if (aimDist < 0.02f) continue;

                        Vector3 aimDir = toAim / aimDist;
                        // Tính điểm chạm bi cái (lùi 1 chút trước mặt bi mục tiêu) để kiểm tra hành lang không đụng bi cản
                        Vector3 checkEnd = aimPoint - aimDir * PathClearanceChecker.BALL_RADIUS;
                        if (!PathClearanceChecker.IsSegmentClear(cuePos, checkEnd, PathClearanceChecker.MIN_CLEARANCE_RADIUS * 1.02f, ignored, ballManager, out float clearanceDist))
                            continue;

                        // Điểm ưu tiên: chạm mặt dày (offset nhỏ) + thoáng + cự ly gần
                        float fullnessScore = 1f - Mathf.Abs(lateralOffsets[o]) / 1.8f;
                        float distScore = Mathf.Clamp01(1f - dist / 2.2f);
                        float clearBonus = Mathf.Clamp01(clearanceDist / (4f * PathClearanceChecker.BALL_RADIUS));
                        float totalScore = fullnessScore * 0.50f + distScore * 0.30f + clearBonus * 0.20f;

                        if (totalScore > bestClearScore)
                        {
                            bestClearScore = totalScore;
                            bestClearTarget = bNum;
                            bestClearDir = aimDir;
                            bestClearDist = dist;
                        }
                    }
                }

                if (bestClearTarget >= 0)
                {
                    // Lực đủ mạnh (0.34 - 0.56) để sau va chạm bi mục tiêu hoặc bi cái chạm băng hợp lệ WPA
                    float safePower = Mathf.Clamp(0.32f + bestClearDist * 0.14f, 0.34f, 0.56f);
                    return new ShotCandidate
                    {
                        shotType = AIShotType.Safety,
                        targetBallNumber = bestClearTarget,
                        targetPocketId = -1,
                        aimDirection = bestClearDir,
                        estimatedPower01 = safePower,
                        estimatedSpin = Vector2.zero,
                        isSafety = true,
                        finalUtilityScore = 0.25f
                    };
                }

                // 2. Bị giấu bi hoàn toàn (không có đường thẳng nào thoáng): thử cú Kick Shot 1 băng chuẩn vật lý
                if (currentProfile != null && currentProfile.allowKickShots && tableWrapper != null)
                {
                    var kick = KickShotPlanner.FindBestKickShot(cuePos, matchStateManager.State, ballManager, tableWrapper, currentProfile);
                    if (kick != null) return kick;
                }

                // 3. Phương án cuối cùng khi bị snooker tuyệt đối (0 đường thẳng & 0 đường 1 băng)
                if (leastBlockedTarget >= 0)
                {
                    float rescuePower = Mathf.Clamp(0.36f + leastBlockedDist * 0.10f, 0.36f, 0.52f);
                    return new ShotCandidate
                    {
                        shotType = AIShotType.Safety,
                        targetBallNumber = leastBlockedTarget,
                        targetPocketId = -1,
                        aimDirection = leastBlockedDir,
                        estimatedPower01 = rescuePower,
                        estimatedSpin = Vector2.zero,
                        isSafety = true,
                        finalUtilityScore = 0.15f
                    };
                }
            }

            return new ShotCandidate
            {
                shotType = AIShotType.Safety,
                targetBallNumber = -1,
                targetPocketId = -1,
                aimDirection = Vector3.forward,
                estimatedPower01 = 0.36f,
                estimatedSpin = Vector2.zero,
                isSafety = true,
                finalUtilityScore = 0.10f
            };
        }
    }
}
