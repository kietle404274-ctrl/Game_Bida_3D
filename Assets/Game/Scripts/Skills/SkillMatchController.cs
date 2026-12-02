using System;
using System.Collections;
using System.Collections.Generic;
using ExitGames.Client.Photon;
using Photon.Pun;
using Photon.Realtime;
using UnityEngine;
using Game.Billiards.Core;
using Game.Billiards.Match;
using Game.Billiards.Network;
using Game.Billiards.Physics;
using CameraDirector = Game.Billiards.Camera.CameraDirector;

namespace Game.Billiards.Skills
{
    /// <summary>
    /// Điều phối chế độ Đấu Tuyệt Kỹ Online trong trận:
    /// - Mỗi người giữ 1 Tuyệt Kỹ (chọn ở pha rút bài), hồi chiêu tính theo lượt của chính mình.
    /// - Chiêu Buff dùng trong lượt của mình (phím F trước khi bắn); chiêu Bẫy dùng ở "pha bày bẫy" 6 giây ngay sau khi lượt kết thúc.
    /// - Bẫy có thời gian tồn tại (1-2 lượt); hồi chiêu chỉ bắt đầu đếm khi bẫy biến mất.
    /// - Mọi kích hoạt được đồng bộ qua Photon và áp dụng trên cả 2 máy (Master vẫn là máy quyết định vật lý/luật).
    /// </summary>
    public class SkillMatchController : MonoBehaviour, IOnEventCallback
    {
        public static SkillMatchController Instance { get; private set; }
        public static bool IsActive => Instance != null;

        /// <summary>Khóa thao tác ngắm/bắn/đặt bi: đang chọn lá bài đầu trận, đang ở pha bày bẫy (cả 2 máy), đang đặt chiêu (cả 2 máy) hoặc đang diễn hoạt hoán vị lượng tử.</summary>
        public static bool IsGameplayInputLocked =>
            SkillDraftUI.IsRunning ||
            (Instance != null && (Instance.trapPhaseActive || Instance.placementActive || Instance.remotePlacementActive || Instance.quantumSwapAnimating));

        /// <summary>True trong đúng frame người chơi vừa click chuột hoàn tất/hủy đặt chiêu để tránh rò rỉ click đó thành cú bắn bi.</summary>
        public static bool WasPlacementClickConsumedThisFrame =>
            Instance != null && Time.frameCount <= Instance.lastPlacementExitFrame;

        /// <summary>Kết quả pha rút bài (index 0 = chủ phòng, 1 = khách) để khởi tạo khi vào trận.</summary>
        public static SkillId[] DraftedSkills = { SkillId.None, SkillId.None };

        private const float TrapPhaseDuration = 6f;
        private const float TrapPhaseRemoteTimeout = 11f;
        private const float PlacementDuration = 15f;
        private const float PlacementRemoteTimeout = 17.5f;
        private const float WallLength = 0.28f;
        private const float WallThickness = 0.03f;
        private const float WallHeight = 0.066f;
        private const float GravityRadius = 0.28f;
        private const float NovaRadius = 0.38f;

        public class PlayerSkillState
        {
            public SkillId Skill;
            public int Cooldown;
            public bool TrapActive;
        }

        private class ActiveTrap
        {
            public int Owner;
            public SkillId Skill;
            public int Remaining;
            public GameObject Root;
            public Vector3 Center;
            public int PocketId = -1;
        }

        // ---- Tham chiếu ----
        private MatchStateManager msm;
        private TurnManager turnManager;
        private BallManager ballManager;
        private ShotExecutor shotExecutor;
        private TableWrapper table;
        private CameraDirector cameraDirector;
        private NetworkMatchManager netMgr;
        private int localIdx;
        private float ballY;

        private readonly PlayerSkillState[] players = { new PlayerSkillState(), new PlayerSkillState() };
        private readonly List<ActiveTrap> traps = new List<ActiveTrap>();
        private int lastTurnPlayer = -1;

        // Buff đang gắn cho cú đánh hiện tại
        private SkillId armedBuff = SkillId.None;
        private int armedOwner = -1;
        private bool shotInFlight;
        private bool firstContactHandled;
        private bool anchorManualUsed;

        /// <summary>
        /// CÔNG TẮC ĐƯỜNG LUI cho Phanh Từ Trường (#06):
        ///  - true  (mặc định mới): bi cái KHÔNG tự phanh khi chạm bi đầu; người chơi bấm [F] lần 2 bất kỳ lúc nào
        ///          khi bi cái đang lăn để phanh. Gói EVENT_SKILL_MANUAL_STOP gửi kèm tọa độ phanh [owner, x, y, z].
        ///  - false (cơ chế cũ): tự phanh khi bi cái chạm bi mục tiêu đầu tiên; [F] lần 2 chỉ phanh được trước khi chạm,
        ///          gói mạng chỉ gửi [owner] như trước.
        /// </summary>
        public static bool AnchorManualBrakeMode = true;
        private Vector3 aegisCuePos;
        private readonly List<BallController> phantomIgnored = new List<BallController>();
        private readonly List<BallController> phantomPendingRestore = new List<BallController>();
        private GameObject buffFxRoot;

        // Pha bày bẫy cuối lượt
        private bool trapPhaseActive;
        private int trapPhaseOwner = -1;
        private float trapPhaseTimer;
        private bool pendingMirageTimerCut;

        // Đặt chiêu (chuột) - giới hạn 15s
        private bool placementActive;
        private SkillId placementSkill;
        private int placementMode; // 0 = trong lượt mình, 1 = pha bày bẫy
        private float placementTimer;
        private GameObject placementGhost;
        private float placementAngle;
        private int hoveredPocket = -1;
        private int swapFirstBall = -1;
        private GameObject swapFirstMarker;
        private LineRenderer swapTetherLine;
        private SkillCyberMatrixConduit swapCyberConduit;
        private bool quantumSwapAnimating;
        private Coroutine quantumSwapRoutine;
        private Vector3 lastPlacementPoint;
        private bool placementValid;
        private int lastPlacementExitFrame = -10;

        // Trạng thái đối thủ đang đặt chiêu (máy người xem chờ 15s)
        private bool remotePlacementActive;
        private int remotePlacementOwner = -1;
        private SkillId remotePlacementSkill = SkillId.None;
        private int remotePlacementMode;
        private float remotePlacementTimer;

        // Lưu vật liệu gốc của các bi mục tiêu đối phương khi Bi Cái Bóng Ma làm mờ/trong suốt
        private Material phantomBallMat;
        private MaterialPropertyBlock phantomPropBlock;
        private readonly Dictionary<BallController, Material> phantomOrigMats = new Dictionary<BallController, Material>();
        private readonly Dictionary<BallController, UnityEngine.Rendering.ShadowCastingMode> phantomOrigShadows =
            new Dictionary<BallController, UnityEngine.Rendering.ShadowCastingMode>();

        public int LocalPlayerIndex => localIdx;
        public PlayerSkillState GetPlayer(int idx) => players[Mathf.Clamp(idx, 0, 1)];
        public bool TrapPhaseActive => trapPhaseActive;
        public int TrapPhaseOwner => trapPhaseOwner;
        public float TrapPhaseRemaining => Mathf.Max(0f, TrapPhaseDuration - trapPhaseTimer);
        public bool PlacementActive => placementActive;
        public SkillId PlacementSkill => placementSkill;
        public float PlacementRemaining => Mathf.Max(0f, PlacementDuration - placementTimer);
        public bool RemotePlacementActive => remotePlacementActive;
        public int RemotePlacementOwner => remotePlacementOwner;
        public SkillId RemotePlacementSkill => remotePlacementSkill;
        public float RemotePlacementRemaining => Mathf.Max(0f, PlacementDuration - remotePlacementTimer);
        public bool IsPlayerPlacing(int idx) =>
            (placementActive && idx == localIdx) || (remotePlacementActive && remotePlacementOwner == idx);
        public SkillId ArmedBuff => armedBuff;
        public int ArmedOwner => armedOwner;
        public bool IsShotInFlight => shotInFlight;
        public bool IsLocalMagneticAnchorArmed => armedBuff == SkillId.MagneticAnchor && armedOwner == localIdx;
        public bool IsLocalMagneticAnchorManualStopReady => IsLocalMagneticAnchorArmed && shotInFlight
            && (AnchorManualBrakeMode ? !anchorManualUsed : !firstContactHandled);
        public bool IsLocalOracleSightArmed => armedBuff == SkillId.OracleSight && armedOwner == localIdx && !shotInFlight;
        public string PlacementHint { get; private set; } = "";

        public void TriggerLocalManualAnchorStop()
        {
            if (IsLocalMagneticAnchorManualStopReady)
            {
                ManualAnchorStopLocal();
            }
        }

        /// <summary>Số lượt còn lại của bẫy đang tồn tại của người chơi (0 nếu không có).</summary>
        public int TrapRemainingOf(int owner)
        {
            foreach (var t in traps) if (t.Owner == owner) return t.Remaining;
            return 0;
        }

        public bool IsMirageBlindingLocal()
        {
            if (msm == null || msm.CurrentPlayerIndex != localIdx) return false;
            foreach (var t in traps) if (t.Skill == SkillId.MirageFog && t.Owner != localIdx) return true;
            return false;
        }

        public bool IsMirageActiveOnTable()
        {
            foreach (var t in traps) if (t.Skill == SkillId.MirageFog) return true;
            return false;
        }

        public event Action OnStateChanged;

        // =====================================================================
        // Khởi tạo
        // =====================================================================

        public static SkillMatchController Create(GameObject host, MatchStateManager stateMgr, TurnManager turnMgr, BallManager bMgr,
            ShotExecutor executor, TableWrapper tableWrapper, CameraDirector camDir, NetworkMatchManager networkMgr)
        {
            var ctrl = host.GetComponent<SkillMatchController>();
            if (ctrl == null) ctrl = host.AddComponent<SkillMatchController>();
            ctrl.Init(stateMgr, turnMgr, bMgr, executor, tableWrapper, camDir, networkMgr);
            return ctrl;
        }

        private void Init(MatchStateManager stateMgr, TurnManager turnMgr, BallManager bMgr, ShotExecutor executor,
            TableWrapper tableWrapper, CameraDirector camDir, NetworkMatchManager networkMgr)
        {
            Instance = this;
            msm = stateMgr;
            turnManager = turnMgr;
            ballManager = bMgr;
            shotExecutor = executor;
            table = tableWrapper;
            cameraDirector = camDir;
            netMgr = networkMgr;
            localIdx = netMgr != null && netMgr.IsOnlineMatch ? netMgr.LocalPlayerIndex : (PhotonNetwork.IsMasterClient ? 0 : 1);
            ballY = table != null ? table.FootSpot.y : 0.8635f;

            players[0].Skill = DraftedSkills[0];
            players[1].Skill = DraftedSkills[1];

            if (msm != null)
            {
                msm.OnPhaseChanged += HandlePhaseChanged;
                msm.OnRackStarted += HandleRackStarted;
                msm.OnRackEnded += HandleRackEnded;
                msm.OnMatchWon += HandleMatchWon;
                lastTurnPlayer = msm.CurrentPlayerIndex;
            }
            if (turnManager != null) turnManager.OnTurnChanged += HandleTurnChanged;
            if (shotExecutor != null) shotExecutor.OnShotExecuted += HandleShotExecuted;
            if (ballManager != null && ballManager.CueBall != null) ballManager.CueBall.OnCollisionOccurred += HandleCueCollision;

            PocketDetector.SkillPocketBlocked = IsPocketBlocked;
            PocketDetector.SkillCaptureBonus = PocketCaptureBonus;
            EightBallPocketPredictor.CollectGravityWells = FillActiveGravityWells;
            TurnManager.ShotResultFilter = FilterShotResult;
            UI.AimGuide.IgnoreBallPredicate = ShouldCueIgnoreBall;

            SkillFx.WarmupAllProceduralAssets();
            SkillAudio.WarmupAllClips();
            SkillHudUI.Create(this);
            Debug.Log($"[Skills] Bắt đầu chế độ Đấu Tuyệt Kỹ. P0={players[0].Skill}, P1={players[1].Skill}, local={localIdx}");
        }

        private void OnEnable() { PhotonNetwork.AddCallbackTarget(this); }

        private void OnDisable() { PhotonNetwork.RemoveCallbackTarget(this); }

        private void OnDestroy()
        {
            if (msm != null)
            {
                msm.OnPhaseChanged -= HandlePhaseChanged;
                msm.OnRackStarted -= HandleRackStarted;
                msm.OnRackEnded -= HandleRackEnded;
                msm.OnMatchWon -= HandleMatchWon;
            }
            if (turnManager != null) turnManager.OnTurnChanged -= HandleTurnChanged;
            if (shotExecutor != null) shotExecutor.OnShotExecuted -= HandleShotExecuted;
            if (ballManager != null && ballManager.CueBall != null) ballManager.CueBall.OnCollisionOccurred -= HandleCueCollision;

            ClearArmedBuff(true);
            ClearAllTraps();
            CancelPlacement();
            if (Instance == this) Instance = null;
            PocketDetector.SkillPocketBlocked = null;
            PocketDetector.SkillCaptureBonus = null;
            EightBallPocketPredictor.CollectGravityWells = null;
            TurnManager.ShotResultFilter = null;
            UI.AimGuide.IgnoreBallPredicate = null;
            UI.AimGuide.OracleActive = false;
            UI.AimGuide.OverdriveActive = false;
            UI.AimGuide.ForceHidden = false;
            ShotExecutor.SkillImpulseMultiplier = 1f;
            BallController.SkillCueRollingScale = 1f;
            SkillUiKit.CursorRequests = 0;
            DraftedSkills = new[] { SkillId.None, SkillId.None };
        }

        // =====================================================================
        // Sự kiện trận đấu
        // =====================================================================

        private void EnsureHudExists()
        {
            if (SkillHudUI.Instance == null) SkillHudUI.Create(this);
            else SkillHudUI.Instance.Refresh();
        }

        private void HandleRackStarted()
        {
            if (quantumSwapRoutine != null)
            {
                StopCoroutine(quantumSwapRoutine);
                quantumSwapRoutine = null;
            }
            quantumSwapAnimating = false;
            ClearArmedBuff(true);
            ClearAllTraps();
            CancelPlacement();
            EndRemotePlacement(false);
            EndTrapPhase(false);
            lastTurnPlayer = msm != null ? msm.CurrentPlayerIndex : 0;
            EnsureHudExists();
            OnStateChanged?.Invoke();
        }

        /// <summary>Áp dụng 2 lá bài vừa rút lại cho ván đấu mới (mỗi ván chọn lại 1 lần).</summary>
        public void ApplyNewRackDraft(SkillId skillA, SkillId skillB)
        {
            DraftedSkills[0] = skillA;
            DraftedSkills[1] = skillB;
            ClearArmedBuff(true);
            ClearAllTraps();
            CancelPlacement();
            EndRemotePlacement(false);
            EndTrapPhase(false);
            players[0].Skill = skillA;
            players[0].Cooldown = 0;
            players[0].TrapActive = false;
            players[1].Skill = skillB;
            players[1].Cooldown = 0;
            players[1].TrapActive = false;
            lastTurnPlayer = msm != null ? msm.CurrentPlayerIndex : 0;
            EnsureHudExists();
            OnStateChanged?.Invoke();
        }

        private void HandleRackEnded(RackOutcome outcome) { HandleRackStarted(); }

        private void HandleMatchWon(int winner) { HandleRackStarted(); }

        /// <summary>
        /// Cho phép PlayerInputController / GameplayHUD gọi ngay đầu OnTurnChanged để
        /// SkillMatchController kịp bật pha bày bẫy trước khi camera / gậy / thông báo lượt chuyển sang người kế tiếp.
        /// </summary>
        public void NotifyTurnChangedImmediate(int newIdx)
        {
            HandleTurnChanged(newIdx);
        }

        private void HandleTurnChanged(int newIdx)
        {
            // Client nhận RaiseTurnChanged cả khi người chơi giữ lượt -> vẫn phát OnStateChanged để cập nhật trạng thái sau cú phá bi
            if (newIdx == lastTurnPlayer)
            {
                OnStateChanged?.Invoke();
                return;
            }
            lastTurnPlayer = newIdx;

            CancelPlacement();
            EndRemotePlacement(false);
            ClearArmedBuff(false);

            // 1. Đếm thời gian tồn tại của bẫy; bẫy hết hạn thì bắt đầu hồi chiêu cho chủ bẫy
            for (int i = traps.Count - 1; i >= 0; i--)
            {
                var t = traps[i];
                t.Remaining--;
                if (t.Remaining <= 0)
                {
                    if (t.Skill == SkillId.IceWall)
                    {
                        SkillAudio.PlayIceWallShatterExpire();
                    }
                    RemoveTrapAt(i);
                }
            }

            // 2. Giảm hồi chiêu của người chơi vừa nhận lượt
            var p = players[newIdx];
            if (p.Cooldown > 0 && !p.TrapActive) p.Cooldown--;

            // 3. Pha bày bẫy cuối lượt cho người vừa hết lượt: kích hoạt NGAY LẬP TỨC (0 frame trễ)
            //    để người nhận lượt vẫn giữ chế độ người xem cho tới khi đối thủ đặt bẫy xong hoặc bỏ qua.
            //    Không mở pha bày bẫy nếu người vừa hết lượt vừa phạm lỗi hết giờ đếm ngược (ShotClockExpired).
            int prevOwner = 1 - newIdx;
            bool prevTimedOut = turnManager != null && turnManager.LastShotResult != null &&
                turnManager.LastShotResult.foul == FoulType.ShotClockExpired;
            if (msm != null &&
                !prevTimedOut &&
                msm.CurrentPhase != MatchPhase.RackResult &&
                msm.CurrentPhase != MatchPhase.MatchResult &&
                CanUseEndOfTurn(prevOwner))
            {
                BeginTrapPhase(prevOwner);
            }
            OnStateChanged?.Invoke();
        }

        private void HandlePhaseChanged(MatchPhase phase)
        {
            if (shotInFlight && phase != MatchPhase.ShotInProgress && phase != MatchPhase.ResolveShot)
            {
                ClearArmedBuff(false);
            }

            if (phase == MatchPhase.RackResult || phase == MatchPhase.MatchResult)
            {
                CancelPlacement();
                EndRemotePlacement(false);
                EndTrapPhase(false);
                ClearArmedBuff(false);
            }
            else if (TurnManager.IsTimedTurnPhase(phase) && (trapPhaseActive || remotePlacementActive))
            {
                // Đồng hồ lượt không chạy và người nhận lượt vẫn ở chế độ người xem khi đối thủ đang bày bẫy / đặt chiêu
                EnforceSpectatorStateDuringSkillWait();
            }
            else if ((phase == MatchPhase.Aiming || phase == MatchPhase.BreakSetup) && pendingMirageTimerCut && !trapPhaseActive && !remotePlacementActive)
            {
                ApplyMirageTimerCut();
            }
            OnStateChanged?.Invoke();
        }

        private void EnforceSpectatorStateDuringSkillWait()
        {
            if (turnManager != null) turnManager.StopShotTimer();
            if (cameraDirector != null) cameraDirector.SwitchToOpponentCamera();
        }

        private void RestoreActiveTurnAfterSkillWait(bool resetTimerToFull = false)
        {
            if (msm == null) return;
            var phase = msm.CurrentPhase;
            if (!TurnManager.IsTimedTurnPhase(phase)) return;

            if (netMgr != null) netMgr.UpdateInputPermissions();

            bool isMyTurn = msm.CurrentPlayerIndex == localIdx;
            if (cameraDirector != null)
            {
                if (isMyTurn)
                {
                    if (phase == MatchPhase.BallInHand)
                    {
                        if (ballManager != null && ballManager.CueBall != null)
                        {
                            cameraDirector.SetCueBallTarget(ballManager.CueBall.transform);
                        }
                        cameraDirector.SwitchToTopDownCamera();
                    }
                    else
                    {
                        cameraDirector.SwitchToAimCamera();
                    }
                }
                else
                {
                    cameraDirector.SwitchToOpponentCamera();
                }
            }

            UI.GameplayHUD.ShowCurrentTurnBannerStatic();

            if (turnManager != null)
            {
                turnManager.ResumeOrStartShotTimer(resetTimerToFull);
                if (pendingMirageTimerCut) ApplyMirageTimerCut();
            }
        }

        private void HandleShotExecuted(ShotCommand cmd)
        {
            CancelPlacement();
            EndRemotePlacement(false);
            ShotExecutor.SkillImpulseMultiplier = 1f; // xung lực đã áp dụng xong
            if (armedBuff == SkillId.None) return;
            shotInFlight = true;
            firstContactHandled = false;
            anchorManualUsed = false;
            var cue = ballManager != null ? ballManager.CueBall : null;
            if (cue != null)
            {
                aegisCuePos = cue.transform.position;
                if (armedBuff == SkillId.Overdrive)
                {
                    SpawnOverdriveLaunchMachCone(cue.transform.position, cmd.direction);
                }
            }
            UI.AimGuide.OracleActive = false;
            UI.AimGuide.OverdriveActive = false;
            UI.AimGuide.PhantomCueActive = false;
            UI.AimGuide.ShockwaveNovaActive = false;
            UI.AimGuide.OracleOverheadActive = false;
            if (armedBuff == SkillId.OracleSight)
            {
                SkillAudio.StopOracleSightLoop(false);
            }

            if (OracleVerifyEnabled && armedBuff == SkillId.OracleSight && armedOwner == localIdx && UI.AimGuide.OracleSnapshotValid)
            {
                StartCoroutine(OracleVerifyRoutine());
            }
        }

        /// <summary>Công cụ đo sai số Mắt Thần: so dự đoán với kết quả thật sau mỗi cú đánh (in ra Console).</summary>
        public static bool OracleVerifyEnabled = true;

        private IEnumerator OracleVerifyRoutine()
        {
            Vector3 predCue = UI.AimGuide.OracleSnapCueFinal;
            Vector3 predTgt = UI.AimGuide.OracleSnapTgtFinal;
            int tgtNum = UI.AimGuide.OracleSnapTgtBall;
            int predTgtPocket = UI.AimGuide.OracleSnapTgtPocket;
            int predCuePocket = UI.AimGuide.OracleSnapCuePocket;
            float power = UI.AimGuide.OracleSnapPower;

            var cue = ballManager != null ? ballManager.CueBall : null;
            var tgt = (tgtNum >= 0 && ballManager != null) ? ballManager.GetBall(tgtNum) : null;
            Vector3 lastCuePos = cue != null ? cue.transform.position : Vector3.zero;
            Vector3 lastTgtPos = tgt != null ? tgt.transform.position : Vector3.zero;

            // Ghi lại điểm bật băng THỰC TẾ của bi cái và bi mục tiêu để so với dự đoán
            var predCueBounces = new List<Vector3>(UI.AimGuide.OracleSnapCueBounces);
            var predTgtBounces = new List<Vector3>(UI.AimGuide.OracleSnapTgtBounces);
            var actCueBounces = new List<Vector3>(12);
            var actTgtBounces = new List<Vector3>(12);
            System.Action<BallController, Vector3> onBounce = (b, p) =>
            {
                if (b == null) return;
                if (b.BallNumber == 0) actCueBounces.Add(p);
                else if (b.BallNumber == tgtNum) actTgtBounces.Add(p);
            };
            BallController.OnCushionBounceResolved += onBounce;

            float t = 0f;
            yield return new WaitForSeconds(0.25f);
            while (t < 14f)
            {
                bool moving = false;
                if (cue != null && !cue.IsPocketed) { lastCuePos = cue.transform.position; moving |= cue.Rigidbody != null && cue.Rigidbody.velocity.sqrMagnitude > 0.0004f; }
                if (tgt != null && !tgt.IsPocketed) { lastTgtPos = tgt.transform.position; moving |= tgt.Rigidbody != null && tgt.Rigidbody.velocity.sqrMagnitude > 0.0004f; }
                if (!moving) break;
                t += Time.deltaTime;
                yield return null;
            }
            BallController.OnCushionBounceResolved -= onBounce;

            LogBounceCompare("bi cái", predCueBounces, actCueBounces);
            LogBounceCompare($"bi mục tiêu #{tgtNum}", predTgtBounces, actTgtBounces);

            int actualTgtPocket = (tgt != null && tgt.IsPocketed) ? NearestPocketId(lastTgtPos) : -1;
            int actualCuePocket = (cue != null && cue.IsPocketed) ? NearestPocketId(lastCuePos) : -1;
            float cueErr = Vector2.Distance(new Vector2(predCue.x, predCue.z), new Vector2(lastCuePos.x, lastCuePos.z)) * 100f;
            float tgtErr = tgtNum >= 0 ? Vector2.Distance(new Vector2(predTgt.x, predTgt.z), new Vector2(lastTgtPos.x, lastTgtPos.z)) * 100f : 0f;
            bool pocketMatch = predTgtPocket == actualTgtPocket;
            Debug.Log($"[OracleVerify] lực {power * 100f:F0}% | bi cái lệch {cueErr:F1}cm (dự đoán lỗ {predCuePocket} / thực tế {actualCuePocket}) | " +
                      $"bi mục tiêu #{tgtNum} lệch {tgtErr:F1}cm | dự đoán lỗ #{predTgtPocket} → thực tế lỗ #{actualTgtPocket} {(pocketMatch ? "✔" : "✘")}");
        }

        private static void LogBounceCompare(string label, List<Vector3> pred, List<Vector3> act)
        {
            int n = Mathf.Max(pred.Count, act.Count);
            for (int i = 0; i < n && i < 6; i++)
            {
                string p = i < pred.Count ? $"({pred[i].x:F3}, {pred[i].z:F3})" : "—";
                string a = i < act.Count ? $"({act[i].x:F3}, {act[i].z:F3})" : "—";
                string err = (i < pred.Count && i < act.Count)
                    ? $"{Vector2.Distance(new Vector2(pred[i].x, pred[i].z), new Vector2(act[i].x, act[i].z)) * 100f:F1}cm"
                    : "thiếu";
                Debug.Log($"[OracleVerify] băng #{i + 1} {label}: dự đoán {p} | thực tế {a} | lệch {err}");
            }
        }

        private int NearestPocketId(Vector3 pos)
        {
            var tw = ballManager != null ? ballManager.TableWrapper : null;
            if (tw == null || tw.Pockets == null) return -1;
            int best = -1;
            float bestD = float.MaxValue;
            foreach (var p in tw.Pockets)
            {
                if (p == null) continue;
                Vector3 d = p.PocketPosition - pos; d.y = 0f;
                if (d.sqrMagnitude < bestD) { bestD = d.sqrMagnitude; best = p.PocketId; }
            }
            return best;
        }

        // =====================================================================
        // Điều kiện dùng chiêu
        // =====================================================================

        private bool IsLocalShooterReady()
        {
            if (msm == null || msm.State == null) return false;
            if (msm.CurrentPlayerIndex != localIdx) return false;
            if (msm.CurrentPhase != MatchPhase.Aiming) return false;
            if (msm.State.turnSequence == 0) return false; // không dùng ở cú phá bi
            if (shotInFlight) return false;
            if (UI.HudModalState.IsModalOpen || UI.OnlineChatUI.IsChatOpen || UI.OnlineEmojiController.IsPickerOpen) return false;
            return true;
        }

        public bool CanLocalActivateNow()
        {
            if (trapPhaseActive && trapPhaseOwner == localIdx)
                return CanUseEndOfTurn(localIdx);
            return CanUseOwnTurnLocal(out _);
        }

        public bool CanUseOwnTurnLocal(out string reason)
        {
            reason = "";
            var p = players[localIdx];
            var def = SkillDefinitions.Get(p.Skill);
            if (def == null) { reason = SkillLocalization.Get("hud_state_wait_turn"); return false; }
            if (!def.CanUseOwnTurn) { reason = SkillLocalization.Get("hud_state_wait_end"); return false; }
            if (p.TrapActive) { reason = SkillLocalization.Format("hud_state_trap_turns", TrapRemainingOf(localIdx)); return false; }
            if (p.Cooldown > 0) { reason = SkillLocalization.Format("hud_state_cooldown_turns", p.Cooldown); return false; }
            if (armedBuff != SkillId.None) { reason = SkillLocalization.Get("hud_state_active"); return false; }
            if (trapPhaseActive || remotePlacementActive) { reason = SkillLocalization.Get("hud_state_wait_turn"); return false; }
            if (!IsLocalShooterReady()) { reason = SkillLocalization.Get("hud_state_wait_turn"); return false; }
            if (p.Skill == SkillId.QuantumSwap && (msm.State.tableOpen || msm.State.playerAGroup == PlayerGroup.Open))
            {
                reason = SkillLocalization.Get("err_no_group");
                return false;
            }
            return true;
        }

        private bool CanUseEndOfTurn(int owner)
        {
            var p = players[owner];
            var def = SkillDefinitions.Get(p.Skill);
            return def != null && def.CanUseEndOfTurn && p.Cooldown <= 0 && !p.TrapActive;
        }

        // =====================================================================
        // Pha bày bẫy cuối lượt & Đặt chiêu từ xa (15s)
        // =====================================================================

        private void BeginTrapPhase(int owner)
        {
            trapPhaseActive = true;
            trapPhaseOwner = owner;
            trapPhaseTimer = 0f;
            EnforceSpectatorStateDuringSkillWait();
            if (owner == localIdx) SkillUiKit.CursorRequests++;
            OnStateChanged?.Invoke();
        }

        private void EndTrapPhase(bool restartTimer)
        {
            if (!trapPhaseActive) return;
            if (trapPhaseOwner == localIdx) SkillUiKit.CursorRequests = Mathf.Max(0, SkillUiKit.CursorRequests - 1);
            trapPhaseActive = false;
            trapPhaseOwner = -1;
            CancelPlacement();
            EndRemotePlacement(false);
            if (restartTimer)
            {
                RestoreActiveTurnAfterSkillWait(true);
            }
            OnStateChanged?.Invoke();
        }

        private void BeginRemotePlacement(int owner, SkillId skill, int mode)
        {
            if (mode == 0 && turnManager != null) turnManager.NotifyPlayerInputActivity(owner);
            remotePlacementActive = true;
            remotePlacementOwner = owner;
            remotePlacementSkill = skill;
            remotePlacementMode = mode;
            remotePlacementTimer = 0f;
            EnforceSpectatorStateDuringSkillWait();
            OnStateChanged?.Invoke();
        }

        private void EndRemotePlacement(bool restoreTurn)
        {
            if (!remotePlacementActive) return;
            int prevMode = remotePlacementMode;
            remotePlacementActive = false;
            remotePlacementOwner = -1;
            remotePlacementSkill = SkillId.None;
            remotePlacementTimer = 0f;
            if (restoreTurn && !trapPhaseActive)
            {
                RestoreActiveTurnAfterSkillWait(prevMode == 1);
            }
            OnStateChanged?.Invoke();
        }

        private void ApplyMirageTimerCut()
        {
            pendingMirageTimerCut = false;
            if (turnManager == null || turnManager.TotalShotTime <= 0f) return;
            turnManager.CompensateShotTimer(turnManager.TotalShotTime * 0.4f);
        }

        private void SkipTrapPhaseLocal()
        {
            if (!trapPhaseActive || trapPhaseOwner != localIdx) return;
            RaiseToOthers(NetworkConstants.EVENT_SKILL_TRAP_SKIP, new[] { localIdx });
            EndTrapPhase(true);
        }

        // =====================================================================
        // Vòng lặp
        // =====================================================================

        private void Update()
        {
            if (msm == null) return;

            // Màn sương: ẩn thước ngắm của nạn nhân
            UI.AimGuide.ForceHidden = IsMirageBlindingLocal();

            // Giữ người bị đặt bẫy luôn ở góc nhìn người xem trong suốt thời gian chờ bẫy / đặt chiêu
            if ((trapPhaseActive || remotePlacementActive) && msm.CurrentPlayerIndex == localIdx && cameraDirector != null)
            {
                if (cameraDirector.CurrentState != Game.Billiards.Camera.CameraState.OpponentView)
                {
                    cameraDirector.SwitchToOpponentCamera();
                }
            }

            if (remotePlacementActive)
            {
                remotePlacementTimer += Time.unscaledDeltaTime;
                if (remotePlacementTimer >= PlacementRemoteTimeout)
                {
                    // Dự phòng trường hợp gói tin timeout bị trễ mạng
                    ApplyPlacementTimeout(remotePlacementOwner, remotePlacementSkill, remotePlacementMode);
                }
            }

            if (trapPhaseActive)
            {
                trapPhaseTimer += Time.unscaledDeltaTime;
                if (trapPhaseOwner == localIdx)
                {
                    if (!placementActive)
                    {
                        if (UnityEngine.Input.GetKeyDown(KeyCode.F)) TryActivateLocal();
                        else if (UnityEngine.Input.GetKeyDown(KeyCode.Space)) SkipTrapPhaseLocal();
                        if (trapPhaseTimer >= TrapPhaseDuration) SkipTrapPhaseLocal();
                    }
                }
                else if (!remotePlacementActive && trapPhaseTimer >= TrapPhaseRemoteTimeout)
                {
                    EndTrapPhase(true); // không nhận được phản hồi từ đối thủ
                }
            }
            else if (!placementActive && !remotePlacementActive && UnityEngine.Input.GetKeyDown(KeyCode.F) && !UI.OnlineChatUI.IsTyping)
            {
                if (armedBuff == SkillId.MagneticAnchor && armedOwner == localIdx && shotInFlight)
                {
                    ManualAnchorStopLocal();
                }
                else
                {
                    TryActivateLocal();
                }
            }

            if (placementActive)
            {
                placementTimer += Time.unscaledDeltaTime;
                if (placementTimer >= PlacementDuration)
                {
                    HandlePlacementTimeoutLocal();
                }
                else
                {
                    UpdatePlacement();
                }
            }

            RestorePhantomPairsWhenSeparated();
        }

        private void FixedUpdate()
        {
            if (ballManager == null || ballManager.AllBalls == null) return;

            // Bẫy Trọng Trường (Hố Đen Vũ Trụ): lực hút mạnh bẻ cong cả cú bắn 100% lực
            foreach (var t in traps)
            {
                if (t.Skill != SkillId.GravityWell) continue;
                foreach (var b in ballManager.AllBalls)
                {
                    if (b == null || b.IsPocketed || b.IsAirborne || b.Rigidbody == null || b.Rigidbody.isKinematic) continue;
                    Vector3 v = b.Rigidbody.velocity; v.y = 0f;
                    float speed = v.magnitude;
                    if (speed < 0.03f) continue;
                    Vector3 d = t.Center - b.transform.position; d.y = 0f;
                    float dist = d.magnitude;
                    if (dist > GravityRadius || dist < 0.004f) continue;

                    float k = 1f - dist / GravityRadius;
                    float k2 = k * k;
                    Vector3 radial = d / dist;
                    Vector3 tangent = Vector3.Cross(Vector3.up, radial);

                    // Gia tốc hướng tâm tỉ lệ với cả khoảng cách và vận tốc bi để cú bắn 100% lực (5.5 - 7.5 m/s)
                    // lướt qua trong ~0.06s vẫn bị uốn cong quỹ đạo 25° - 35° rõ rệt về phía tâm Hố Đen
                    float radialPull = (5.5f + 24.0f * k2) + speed * (3.8f + 9.5f * k);
                    float swirlPull = (1.6f + 6.0f * k) + speed * (1.35f * k);

                    Vector3 acc = radial * radialPull + tangent * swirlPull;
                    b.Rigidbody.AddForce(acc, ForceMode.Acceleration);

                    // Khi bi đi vào sát Chân Trời Sự Kiện (dist < 0.095m), tăng lực cuốn xoáy giữ quỹ đạo quanh tâm
                    if (dist < 0.095f && speed > 0.45f)
                    {
                        Vector3 orbitalDir = (radial * 0.68f + tangent * 0.73f).normalized;
                        Vector3 targetVel = orbitalDir * (speed * 0.84f);
                        b.Rigidbody.velocity = Vector3.Lerp(v, targetVel, Time.fixedDeltaTime * 5.8f);
                    }

                    if (speed > 0.18f && k > 0.15f)
                    {
                        SkillAudio.PlayGravityWellPullPulse();
                    }
                }
            }

            // Lỗ Hút Từ Tính: hút mạnh bi mục tiêu đang lăn trong bán kính phễu từ trường 24cm quanh miệng lỗ
            if (armedBuff == SkillId.MagneticPocket && shotInFlight && table != null && table.Pockets != null)
            {
                const float magnetRadius = 0.24f;
                foreach (var b in ballManager.AllBalls)
                {
                    if (b == null || b.IsCueBall || b.IsPocketed || b.Rigidbody == null || b.Rigidbody.isKinematic) continue;
                    Vector3 v = b.Rigidbody.velocity; v.y = 0f;
                    float speed = v.magnitude;
                    if (speed < 0.015f) continue;
                    foreach (var pd in table.Pockets)
                    {
                        if (pd == null) continue;
                        Vector3 d = pd.PocketPosition - b.transform.position; d.y = 0f;
                        float dist = d.magnitude;
                        if (dist > magnetRadius || dist < 0.003f) continue;
                        float k = 1f - dist / magnetRadius;
                        Vector3 pullDir = d / dist;
                        float pullAccel = 2.2f + 8.5f * k * k + speed * 2.4f * k;
                        b.Rigidbody.AddForce(pullDir * pullAccel, ForceMode.Acceleration);

                        // Hãm nhẹ vận tốc trượt ngang để bi uốn cong mượt vào thẳng miệng lỗ
                        Vector3 radialVel = Vector3.Project(v, pullDir);
                        Vector3 lateralVel = v - radialVel;
                        b.Rigidbody.AddForce(-lateralVel * (3.2f * k), ForceMode.Acceleration);
                        SkillAudio.NotifyMagneticPocketPulling();
                    }
                }
            }
        }

        // =====================================================================
        // Kích hoạt tại máy này
        // =====================================================================

        public void TryActivateLocal()
        {
            var p = players[localIdx];
            var def = SkillDefinitions.Get(p.Skill);
            if (def == null) return;

            bool endOfTurn = trapPhaseActive && trapPhaseOwner == localIdx;
            if (endOfTurn)
            {
                if (!def.CanUseEndOfTurn) return;
            }
            else
            {
                if (!CanUseOwnTurnLocal(out string reason))
                {
                    ShowToast(reason);
                    return;
                }
            }

            int mode = endOfTurn ? 1 : 0;
            if (mode == 0 && turnManager != null) turnManager.NotifyPlayerInputActivity(localIdx);
            if (def.NeedsPlacement)
            {
                BeginPlacement(def.Id, mode);
            }
            else
            {
                SendAndApply(p.Skill, mode, 0f, 0f, 0f);
            }
        }

        private void SendAndApply(SkillId id, int mode, float p0, float p1, float p2)
        {
            var payload = new float[] { localIdx, (int)id, mode, p0, p1, p2 };
            RaiseToOthers(NetworkConstants.EVENT_SKILL_ACTIVATE, payload);
            ApplyActivation(localIdx, id, mode, p0, p1, p2);
        }

        private static void RaiseToOthers(byte code, object payload)
        {
            if (!PhotonNetwork.InRoom) return;
            var opts = new RaiseEventOptions { Receivers = ReceiverGroup.Others };
            PhotonNetwork.RaiseEvent(code, payload, opts, SendOptions.SendReliable);
        }

        private void ShowToast(string msg)
        {
            if (string.IsNullOrEmpty(msg)) return;
            SkillHudUI.ShowToast(msg);
        }

        // =====================================================================
        // Áp dụng kích hoạt (cả 2 máy)
        // =====================================================================

        private void ApplyActivation(int owner, SkillId id, int mode, float p0, float p1, float p2)
        {
            var def = SkillDefinitions.Get(id);
            if (def == null) return;
            if (mode == 0 && turnManager != null) turnManager.NotifyPlayerInputActivity(owner);
            var p = players[owner];
            p.Skill = id;

            EndRemotePlacement(false);

            switch (id)
            {
                case SkillId.IceWall:
                    CreateIceWall(owner, new Vector3(p0, 0f, p1), p2);
                    break;
                case SkillId.PocketSeal:
                    CreatePocketSeal(owner, Mathf.RoundToInt(p0));
                    break;
                case SkillId.GravityWell:
                    CreateGravityWell(owner, new Vector3(p0, 0f, p1));
                    break;
                case SkillId.MirageFog:
                    CreateMirage(owner);
                    break;
                case SkillId.QuantumSwap:
                    ApplyQuantumSwap(Mathf.RoundToInt(p0), Mathf.RoundToInt(p1));
                    p.Cooldown = def.CooldownTurns;
                    break;
                default:
                    ArmBuff(owner, id);
                    p.Cooldown = def.CooldownTurns;
                    break;
            }

            // Với các chiêu cần đặt (Tường Băng, Phong Ấn Lỗ, Bẫy Trọng Trường, Hoán Vị),
            // hiệu ứng thẻ bài xoay 3D đã hiển thị ngay lúc vừa ấn phím [F] nên không lặp lại lần 2 khi đặt xong.
            if (!def.NeedsPlacement)
            {
                SkillHudUI.ShowActivationBanner(owner, id, owner == localIdx);
            }
            SkillAudio.PlaySkillActivated(id);

            if (mode == 1)
            {
                EndTrapPhase(true);
            }
            else if (id == SkillId.QuantumSwap)
            {
                // Giữ camera ở góc nhìn toàn bàn (OpponentCamera) trong 0.55s diễn hoạt hoán vị Parabol 3D,
                // sau đó QuantumSwapSequence sẽ tự gọi RestoreActiveTurnAfterSkillWait() để trả về góc ngắm cơ.
            }
            else if (def.NeedsPlacement)
            {
                RestoreActiveTurnAfterSkillWait(false);
            }
            else if (msm != null && turnManager != null && TurnManager.IsTimedTurnPhase(msm.CurrentPhase))
            {
                turnManager.ResumeOrStartShotTimer(false);
            }
            OnStateChanged?.Invoke();
        }

        private void AddTrap(ActiveTrap trap)
        {
            var def = SkillDefinitions.Get(trap.Skill);
            trap.Remaining = def != null ? def.TrapLifetimeTurns : 1;
            traps.Add(trap);
            players[trap.Owner].TrapActive = true;
        }

        private void RemoveTrapAt(int index)
        {
            var t = traps[index];
            traps.RemoveAt(index);
            if (t.Root != null) Destroy(t.Root);
            var p = players[t.Owner];
            bool stillHas = false;
            foreach (var other in traps) if (other.Owner == t.Owner) stillHas = true;
            p.TrapActive = stillHas;
            var def = SkillDefinitions.Get(t.Skill);
            if (!stillHas && def != null) p.Cooldown = def.CooldownTurns;
        }

        private void ClearAllTraps()
        {
            for (int i = traps.Count - 1; i >= 0; i--)
            {
                var t = traps[i];
                if (t.Root != null) Destroy(t.Root);
            }
            traps.Clear();
            players[0].TrapActive = false;
            players[1].TrapActive = false;
            pendingMirageTimerCut = false;
            UI.AimGuide.ForceHidden = false;
        }

        // ---------------- Tường Băng ----------------

        private Material iceMat;

        private GameObject BuildIceWallObject(Vector3 centerXZ, float angleDeg, bool ghost)
        {
            float clothY = table != null ? table.ClothSurfaceY : ballY - 0.0286f;
            var root = new GameObject(ghost ? "SkillIceWall_Ghost" : "SkillIceWall");
            root.transform.position = new Vector3(centerXZ.x, clothY, centerXZ.z);
            root.transform.rotation = Quaternion.Euler(0f, angleDeg, 0f);

            if (iceMat == null)
            {
                iceMat = SkillFx.CrystalVertexColorMaterial();
            }

            // 1. Cụm 35 Gai Pha Lê Lục Giác Nhô Ra Chi Chít với Cấu Tạo 4 Tầng Màu (Xanh Lam Thẳm #062852 -> Băng Ngọc #1A8CD8 -> Lam Sáng #5CE6FF -> Tuyết Sắc Nét #E8FFFF)
            var ridgeEdges = new List<Vector3[]>();
            var visual = new GameObject("IceMesh");
            visual.transform.SetParent(root.transform, false);
            var mf = visual.AddComponent<MeshFilter>();
            int seed = Mathf.RoundToInt(centerXZ.x * 1000f) * 31 + Mathf.RoundToInt(centerXZ.z * 1000f) + 137;
            mf.sharedMesh = SkillFx.BuildJaggedIceMesh(WallLength, WallThickness, WallHeight * 1.18f, seed, ridgeEdges);
            SkillFx.AttachOwnedMesh(visual, mf.sharedMesh);
            var rend = visual.AddComponent<MeshRenderer>();
            rend.sharedMaterial = iceMat;
            rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            // 2. Tầng 4 — Viền Tuyết Sắc Nét Dọc Sống Cạnh (Razor-Edge Frost Highlight Wireframe #E8FFFF)
            var wireRoot = new GameObject("CrystalRidgeHighlights");
            wireRoot.transform.SetParent(root.transform, false);
            Color razorFrost = new Color(0.91f, 1.0f, 1.0f, 0.88f);
            Material wireMat = SkillFx.UnlitAlphaMaterial(razorFrost);
            for (int i = 0; i < ridgeEdges.Count; i++)
            {
                var pts = ridgeEdges[i];
                if (pts == null || pts.Length < 2) continue;
                var lr = SkillFx.NewLine("Ridge_" + i, wireRoot.transform, razorFrost, 0.0018f, false, pts.Length);
                lr.sharedMaterial = wireMat;
                lr.alignment = LineAlignment.View;
                lr.startWidth = 0.0014f;
                lr.endWidth = 0.0022f;
                for (int p = 0; p < pts.Length; p++) lr.SetPosition(p, pts[p]);
            }

            // 3. Thảm Sương Băng Lạnh & Hoa Tuyết Tinh Thể dưới chân tường băng
            var frostBase = new GameObject("SubZeroFrostBase");
            frostBase.transform.SetParent(root.transform, false);
            frostBase.transform.localPosition = new Vector3(0f, 0.002f, 0f);
            float hx = WallLength * 0.5f + 0.012f, hz = WallThickness * 0.5f + 0.016f;
            var glow = SkillFx.NewLine("Glow", frostBase.transform, new Color(0.36f, 0.90f, 1f, 0.85f), 0.0045f, true, 6);
            glow.sharedMaterial = SkillFx.UnlitAlphaMaterial(new Color(0.36f, 0.90f, 1f, 0.85f));
            glow.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            glow.SetPosition(0, new Vector3(-hx, 0f, 0f));
            glow.SetPosition(1, new Vector3(-hx + 0.018f, -hz, 0f));
            glow.SetPosition(2, new Vector3(hx - 0.018f, -hz, 0f));
            glow.SetPosition(3, new Vector3(hx, 0f, 0f));
            glow.SetPosition(4, new Vector3(hx - 0.018f, hz, 0f));
            glow.SetPosition(5, new Vector3(-hx + 0.018f, hz, 0f));

            // Đám mây hơi lạnh bốc quanh chân tường băng
            if (!ghost)
            {
                for (int c = 0; c < 4; c++)
                {
                    float cx = Mathf.Lerp(-WallLength * 0.36f, WallLength * 0.36f, c / 3f);
                    var mistQuad = GameObject.CreatePrimitive(PrimitiveType.Quad);
                    mistQuad.name = "FrostColdMist_" + c;
                    Destroy(mistQuad.GetComponent<Collider>());
                    mistQuad.transform.SetParent(frostBase.transform, false);
                    mistQuad.transform.localPosition = new Vector3(cx, 0.003f + (c % 2) * 0.001f, ((c % 2 == 0) ? 1f : -1f) * 0.012f);
                    mistQuad.transform.localRotation = Quaternion.Euler(90f, c * 37f, 0f);
                    mistQuad.transform.localScale = new Vector3(0.12f, 0.09f, 1f);
                    var mRenderer = mistQuad.GetComponent<MeshRenderer>();
                    mRenderer.sharedMaterial = SkillFx.GetSoftSmokeCloudMaterial();
                    mRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    var mpb = new MaterialPropertyBlock();
                    mpb.SetColor("_Color", new Color(0.72f, 0.96f, 1f, 0.38f));
                    mRenderer.SetPropertyBlock(mpb);
                }
            }

            if (!ghost)
            {
                // Va chạm: hộp phẳng tuyệt đối (tên bắt đầu bằng "Cushion_Skill" để BallController chuẩn hóa pháp tuyến phẳng)
                var colGo = new GameObject("Cushion_SkillIceWall");
                colGo.transform.SetParent(root.transform, false);
                colGo.transform.localPosition = new Vector3(0f, WallHeight * 0.5f, 0f);
                var box = colGo.AddComponent<BoxCollider>();
                box.size = new Vector3(WallLength, WallHeight, WallThickness);
                box.sharedMaterial = new PhysicMaterial("SkillIceWallMat")
                {
                    bounciness = 0f, dynamicFriction = 0f, staticFriction = 0f,
                    bounceCombine = PhysicMaterialCombine.Minimum, frictionCombine = PhysicMaterialCombine.Minimum
                };
            }
            return root;
        }

        private void CreateIceWall(int owner, Vector3 centerXZ, float angleDeg)
        {
            var root = BuildIceWallObject(centerXZ, angleDeg, false);
            root.AddComponent<SkillSpawnPop>();
            AddTrap(new ActiveTrap { Owner = owner, Skill = SkillId.IceWall, Root = root, Center = root.transform.position });
        }

        private bool IsWallPlacementValid(Vector3 centerXZ, float angleDeg)
        {
            if (ballManager == null || ballManager.AllBalls == null) return true;
            Quaternion rot = Quaternion.Euler(0f, angleDeg, 0f);
            Vector3 half = new Vector3(WallLength * 0.5f + 0.03f, 0.05f, WallThickness * 0.5f + 0.03f);
            foreach (var b in ballManager.AllBalls)
            {
                if (b == null || b.IsPocketed || !b.gameObject.activeInHierarchy) continue;
                Vector3 local = Quaternion.Inverse(rot) * (b.transform.position - new Vector3(centerXZ.x, b.transform.position.y, centerXZ.z));
                if (Mathf.Abs(local.x) < half.x && Mathf.Abs(local.z) < half.z) return false;
            }
            return true;
        }

        // ---------------- Phong Ấn Lỗ ----------------

        private static bool IsCornerPocket(int pocketId) => pocketId != 2 && pocketId != 3;

        private bool GetPocketMouth(int pocketId, out Vector3 mouth, out Vector3 normalIntoTable, out Vector3 pocketPos)
        {
            mouth = normalIntoTable = pocketPos = Vector3.zero;
            if (table == null || table.Pockets == null) return false;
            PocketDetector pd = null;
            foreach (var p in table.Pockets) if (p != null && p.PocketId == pocketId) pd = p;
            if (pd == null) return false;
            pocketPos = pd.PocketPosition;
            float sx = Mathf.Sign(pocketPos.x);
            float sz = Mathf.Sign(pocketPos.z);
            if (IsCornerPocket(pocketId))
            {
                float cx = sx < 0 ? TableWrapper.FootCushionX + 0.026f : TableWrapper.HeadCushionX - 0.026f;
                mouth = new Vector3(cx, ballY, sz * (TableWrapper.CushionHalfWidth - 0.026f));
                normalIntoTable = new Vector3(-sx, 0f, -sz).normalized;
            }
            else
            {
                mouth = new Vector3(-0.006f, ballY, sz * (TableWrapper.CushionHalfWidth + 0.004f));
                normalIntoTable = new Vector3(0f, 0f, -sz);
            }
            return true;
        }

        private GameObject BuildPocketSealObject(int pocketId, bool ghost)
        {
            if (!GetPocketMouth(pocketId, out Vector3 mouth, out Vector3 nIn, out Vector3 pocketPos))
            {
                return new GameObject(ghost ? "SkillPocketSeal_Ghost" : "SkillPocketSeal");
            }
            float clothY = table != null ? table.ClothSurfaceY : ballY - 0.0286f;
            Color emerald = new Color(0.22f, 0.98f, 0.68f, 1f);
            Color gold = new Color(1f, 0.84f, 0.28f, 1f);
            Color mintBright = new Color(0.72f, 1f, 0.88f, 1f);

            var root = new GameObject(ghost ? "SkillPocketSeal_Ghost" : ("SkillPocketSeal_" + pocketId));
            root.transform.position = new Vector3(mouth.x, clothY, mouth.z);
            root.transform.rotation = Quaternion.LookRotation(nIn, Vector3.up);

            float width = IsCornerPocket(pocketId) ? 0.15f : 0.16f;
            float gateZ = -0.012f;

            if (!ghost)
            {
                // Hộp chắn phẳng ngang miệng lỗ (trục X cục bộ dọc miệng lỗ)
                var colGo = new GameObject("Cushion_SkillSeal");
                colGo.transform.SetParent(root.transform, false);
                colGo.transform.localPosition = new Vector3(0f, WallHeight * 0.5f, gateZ);
                var box = colGo.AddComponent<BoxCollider>();
                box.size = new Vector3(width, WallHeight, 0.02f);
                box.sharedMaterial = new PhysicMaterial("SkillSealMat")
                {
                    bounciness = 0f, dynamicFriction = 0f, staticFriction = 0f,
                    bounceCombine = PhysicMaterialCombine.Minimum, frictionCombine = PhysicMaterialCombine.Minimum
                };
            }

            // 1. Hai Trụ Pha Lê Ngọc Lục Bảo 3D (Crystal Obelisk Pillars) dựng hai bên mép miệng lỗ, cao vượt mặt thành băng
            const float sealElevationY = 0.068f; // Cao hơn mặt thành băng gỗ & viền da lỗ (~0.056m) để vòng tròn đa giác nổi trọn vẹn trên thành băng
            Mesh obeliskMesh = SkillFx.BuildCrystalObeliskMesh(0.013f, sealElevationY + 0.012f);
            Material obeliskMat = SkillFx.UnlitMaterial(new Color(0.14f, 0.72f, 0.50f, 1f), 1.8f);
            for (int side = -1; side <= 1; side += 2)
            {
                var pillar = new GameObject(side < 0 ? "LeftCrystalPillar" : "RightCrystalPillar");
                pillar.transform.SetParent(root.transform, false);
                pillar.transform.localPosition = new Vector3(side * width * 0.5f, 0f, gateZ);
                var mf = pillar.AddComponent<MeshFilter>();
                mf.sharedMesh = obeliskMesh;
                var mr = pillar.AddComponent<MeshRenderer>();
                mr.sharedMaterial = obeliskMat;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

                // Vòng kim cương vàng xoay quanh đỉnh trụ pha lê (ngang tầm pháp trận trên thành băng)
                var crown = new GameObject("PillarCrown");
                crown.transform.SetParent(pillar.transform, false);
                crown.transform.localPosition = new Vector3(0f, sealElevationY, 0f);
                SkillFx.NewPolygon("CrownRing", crown.transform, gold, 0.018f, 0.0038f, 4, 45f);
                crown.AddComponent<SkillSpin>().degreesPerSecond = side * 95f;
            }

            // 2. Cổng Chắn Năng Lượng & Xiềng Xích Hoàng Kim Đan Chéo Chữ X (nhìn rõ từ cả góc ngắm thấp AimCamera)
            var gateRoot = new GameObject("ArcaneChainGate");
            gateRoot.transform.SetParent(root.transform, false);
            gateRoot.transform.localPosition = new Vector3(0f, 0f, gateZ);

            // Thanh ngang đỉnh cổng và chân cổng
            var bottomBar = SkillFx.NewLine("BottomSealBar", gateRoot.transform, emerald, 0.008f, false, 2);
            bottomBar.alignment = LineAlignment.View;
            bottomBar.SetPosition(0, new Vector3(-width * 0.5f, 0.005f, 0f));
            bottomBar.SetPosition(1, new Vector3(width * 0.5f, 0.005f, 0f));

            var topBar = SkillFx.NewLine("TopSealBar", gateRoot.transform, mintBright, 0.0065f, false, 2);
            topBar.alignment = LineAlignment.View;
            topBar.SetPosition(0, new Vector3(-width * 0.5f, sealElevationY - 0.002f, 0f));
            topBar.SetPosition(1, new Vector3(width * 0.5f, sealElevationY - 0.002f, 0f));

            // 2 sợi Xiềng Xích Hoàng Kim đan chéo chữ X căng giữa 2 trụ pha lê
            var chainA = SkillFx.NewLine("ChainDiagA", gateRoot.transform, gold, 0.0055f, false, 2);
            chainA.alignment = LineAlignment.View;
            chainA.SetPosition(0, new Vector3(-width * 0.48f, 0.008f, 0f));
            chainA.SetPosition(1, new Vector3(width * 0.48f, sealElevationY - 0.004f, 0f));

            var chainB = SkillFx.NewLine("ChainDiagB", gateRoot.transform, gold, 0.0055f, false, 2);
            chainB.alignment = LineAlignment.View;
            chainB.SetPosition(0, new Vector3(-width * 0.48f, sealElevationY - 0.004f, 0f));
            chainB.SetPosition(1, new Vector3(width * 0.48f, 0.008f, 0f));

            // Ấn Kim Cương Khóa Tâm dựng đứng ngay giao điểm chữ X của cổng chắn
            var gateCrest = SkillFx.NewLine("GateCenterCrest", gateRoot.transform, mintBright, 0.005f, true, 4);
            gateCrest.alignment = LineAlignment.View;
            float cy = sealElevationY * 0.5f;
            gateCrest.SetPosition(0, new Vector3(0f, cy + 0.018f, -0.002f));
            gateCrest.SetPosition(1, new Vector3(0.018f, cy, -0.002f));
            gateCrest.SetPosition(2, new Vector3(0f, cy - 0.018f, -0.002f));
            gateCrest.SetPosition(3, new Vector3(-0.018f, cy, -0.002f));

            // 3. Pháp Trận Hình Tròn Đa Giác 12 Cạnh, Ngôi Sao Lục Giác 6 Cánh (Hexagram) & Ổ Khóa Cổ Ngữ
            //    được nâng lên độ cao clothY + 0.068m (NỔI HẲN LÊN TRÊN MẶT THÀNH BĂNG, không bị thành băng che khuất)
            var runes = new GameObject("HexagramMagicSeal");
            runes.transform.SetParent(root.transform, false);
            runes.transform.position = new Vector3(pocketPos.x, clothY + sealElevationY, pocketPos.z);

            // Vành năng lượng ngọc lục bảo phát sáng dưới chân pháp trận trên thành băng
            var sealRimGo = new GameObject("PocketElevatedRimDisc");
            sealRimGo.transform.SetParent(runes.transform, false);
            sealRimGo.transform.localPosition = new Vector3(0f, -0.0015f, 0f);
            sealRimGo.AddComponent<MeshFilter>().sharedMesh = SkillFx.BuildDiscMesh(0.056f, 0.090f, 40);
            var sealRimMr = sealRimGo.AddComponent<MeshRenderer>();
            sealRimMr.sharedMaterial = SkillFx.UnlitMaterial(new Color(0.06f, 0.38f, 0.26f, 1f), 1.35f);
            sealRimMr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            // Vòng cổ ngữ ngoài + Đa giác 12 cạnh xoay xuôi chiều (+45 độ/s) nổi trên mặt thành băng
            var outerWheel = new GameObject("OuterRuneWheel");
            outerWheel.transform.SetParent(runes.transform, false);
            SkillFx.NewCircle("OuterCircle", outerWheel.transform, emerald, 0.092f, 0.006f, 48);
            SkillFx.NewCircle("OuterGoldRim", outerWheel.transform, gold, 0.085f, 0.0035f, 48);
            SkillFx.NewPolygon("DodecagramRim", outerWheel.transform, gold, 0.084f, 0.0035f, 12, 15f);
            SkillFx.NewPolygon("InnerOctagon", outerWheel.transform, mintBright, 0.062f, 0.003f, 8, 22.5f);
            outerWheel.AddComponent<SkillSpin>().degreesPerSecond = 45f;

            // Ngôi Sao Lục Giác 6 Cánh (2 tam giác đều lồng nhau) xoay ngược chiều (-65 độ/s)
            var hexagramWheel = new GameObject("HexagramStarWheel");
            hexagramWheel.transform.SetParent(runes.transform, false);
            hexagramWheel.transform.localPosition = new Vector3(0f, 0.002f, 0f);
            SkillFx.NewPolygon("HexTriEmerald", hexagramWheel.transform, emerald, 0.078f, 0.005f, 3, 0f);
            SkillFx.NewPolygon("HexTriGold", hexagramWheel.transform, gold, 0.078f, 0.005f, 3, 60f);
            SkillFx.NewPolygon("InnerHexagon", hexagramWheel.transform, mintBright, 0.044f, 0.0038f, 6, 30f);
            SkillFx.NewCircle("InnerCoreRing", hexagramWheel.transform, gold, 0.036f, 0.0035f, 36);
            hexagramWheel.AddComponent<SkillSpin>().degreesPerSecond = -65f;

            // Biểu tượng Ổ Khóa Phong Ấn (Arcane Padlock) ở chính tâm pháp trận trên thành băng
            var padlock = new GameObject("PadlockEmblem");
            padlock.transform.SetParent(runes.transform, false);
            padlock.transform.localPosition = new Vector3(0f, 0.004f, 0f);
            padlock.transform.rotation = Quaternion.LookRotation(nIn, Vector3.up);
            // Thân ổ khóa
            var lockBody = SkillFx.NewPolygon("LockBody", padlock.transform, gold, 0.019f, 0.0042f, 4, 45f);
            lockBody.transform.localPosition = new Vector3(0f, 0f, -0.005f);
            // Quai ổ khóa (cung tròn phía trên thân khóa)
            var shackle = SkillFx.NewArc("LockShackle", padlock.transform, mintBright, 0.0115f, 0.004f, 0f, 180f, 18);
            shackle.transform.localPosition = new Vector3(0f, 0f, 0.008f);
            // Tâm ổ khóa
            var keyhole = SkillFx.NewCircle("Keyhole", padlock.transform, emerald, 0.0048f, 0.0032f, 16);
            keyhole.transform.localPosition = new Vector3(0f, 0.001f, -0.005f);
            padlock.AddComponent<SkillPulse>();

            return root;
        }

        private void CreatePocketSeal(int owner, int pocketId)
        {
            if (!GetPocketMouth(pocketId, out _, out _, out Vector3 pocketPos)) return;
            var root = BuildPocketSealObject(pocketId, false);
            root.AddComponent<SkillSpawnPop>();
            AddTrap(new ActiveTrap { Owner = owner, Skill = SkillId.PocketSeal, Root = root, Center = pocketPos, PocketId = pocketId });
        }

        private bool IsPocketBlocked(int pocketId, BallController ball)
        {
            foreach (var t in traps) if (t.Skill == SkillId.PocketSeal && t.PocketId == pocketId) return true;
            return false;
        }

        private float PocketCaptureBonus(int pocketId, BallController ball)
        {
            if (armedBuff == SkillId.MagneticPocket && shotInFlight && ball != null && !ball.IsCueBall) return 0.012f;
            return 0f;
        }

        private void FillActiveGravityWells(List<EightBallPocketPredictor.GravityWellZone> outZones)
        {
            if (outZones == null || traps == null) return;
            for (int i = 0; i < traps.Count; i++)
            {
                var t = traps[i];
                if (t.Skill == SkillId.GravityWell)
                {
                    outZones.Add(new EightBallPocketPredictor.GravityWellZone { Center = t.Center, Radius = GravityRadius });
                }
            }
        }

        // ---------------- Bẫy Trọng Trường (Hố Đen Thiên Hà & Vành Cổ Ngữ 1024x1024 Chuẩn Ảnh Mẫu) ----------------

        private GameObject BuildGravityWellObject(Vector3 centerXZ, bool ghost)
        {
            float clothY = table != null ? table.ClothSurfaceY : ballY - 0.0286f;
            var root = new GameObject(ghost ? "SkillGravityWell_Ghost" : "SkillGravityWell");
            root.transform.position = new Vector3(centerXZ.x, clothY + 0.002f, centerXZ.z);

            // Trong texture gw_runic_outer_rim.png (1024x1024), vòng tròn neon ngoài cùng nằm ở bán kính chuẩn hóa r_norm = 0.894.
            // Do đó đường kính Quad = (GravityRadius / 0.894f) * 2f = 0.6264m để vòng ranh giới trùng khít r = 0.28m (28cm)!
            float quadDiameter = (GravityRadius / 0.894f) * 2f;

            // 1. LỚP ĐÁY: Lõi Hố Đen Đen Tuyền Sâu Thẳm + Quầng Xoáy Thiên Hà Hồng/Tím/Cyan Mịn Màng (quay -88 độ/s)
            var baseHolder = new GameObject("BaseAbyssAndNebulaHolder");
            baseHolder.transform.SetParent(root.transform, false);
            baseHolder.transform.localPosition = new Vector3(0f, 0.0006f, 0f);
            var baseQuad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            baseQuad.name = "BaseAbyssAndNebulaQuad";
            var col1 = baseQuad.GetComponent<Collider>();
            if (col1 != null) Destroy(col1);
            baseQuad.transform.SetParent(baseHolder.transform, false);
            baseQuad.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            baseQuad.transform.localScale = new Vector3(quadDiameter, quadDiameter, 1f);
            var mr1 = baseQuad.GetComponent<MeshRenderer>();
            if (mr1 != null)
            {
                mr1.sharedMaterial = SkillFx.GetGravityWellBaseNebulaMaterial();
                mr1.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                mr1.receiveShadows = false;
            }
            baseHolder.AddComponent<SkillSpin>().degreesPerSecond = -88f;

            // 2. LỚP GIỮA: Luồng Xoáy Plasma Nội Tâm tốc độ cao tạo hiệu ứng dòng chảy thiên hà sống động (quay -162 độ/s)
            var swirlHolder = new GameObject("InnerPhotonSwirlHolder");
            swirlHolder.transform.SetParent(root.transform, false);
            swirlHolder.transform.localPosition = new Vector3(0f, 0.0014f, 0f);
            var swirlQuad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            swirlQuad.name = "InnerPhotonSwirlQuad";
            var col2 = swirlQuad.GetComponent<Collider>();
            if (col2 != null) Destroy(col2);
            swirlQuad.transform.SetParent(swirlHolder.transform, false);
            swirlQuad.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            swirlQuad.transform.localScale = new Vector3(quadDiameter, quadDiameter, 1f);
            var mr2 = swirlQuad.GetComponent<MeshRenderer>();
            if (mr2 != null)
            {
                mr2.sharedMaterial = SkillFx.GetGravityWellInnerSwirlMaterial();
                mr2.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                mr2.receiveShadows = false;
            }
            swirlHolder.AddComponent<SkillSpin>().degreesPerSecond = -162f;

            // 3. LỚP VÀNH NGOÀI 28CM: Vành Kép Neon + 48 Ký Tự Cổ Ngữ Phát Sáng + 108 Vạch Chia Độ + 420 Hạt Bụi Sao (quay chậm +14 độ/s)
            var rimHolder = new GameObject("RunicOuterRimHolder");
            rimHolder.transform.SetParent(root.transform, false);
            rimHolder.transform.localPosition = new Vector3(0f, 0.0022f, 0f);
            var rimQuad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            rimQuad.name = "RunicOuterRimQuad";
            var col3 = rimQuad.GetComponent<Collider>();
            if (col3 != null) Destroy(col3);
            rimQuad.transform.SetParent(rimHolder.transform, false);
            rimQuad.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            rimQuad.transform.localScale = new Vector3(quadDiameter, quadDiameter, 1f);
            var mr3 = rimQuad.GetComponent<MeshRenderer>();
            if (mr3 != null)
            {
                mr3.sharedMaterial = SkillFx.GetGravityWellRunicRimMaterial();
                mr3.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                mr3.receiveShadows = false;
            }
            rimHolder.AddComponent<SkillSpin>().degreesPerSecond = 14f;

            // 4. HIỆU ỨNG SÓNG XOẮN KHÔNG GIAN KÉO BI (giống viên bi sọc ở góc phải dưới của ảnh mẫu)
            if (!ghost)
            {
                var vortexDyn = root.AddComponent<SkillGravityWellVortex>();
                vortexDyn.Init(ballManager, GravityRadius, mr2);
            }

            return root;
        }

        private void CreateGravityWell(int owner, Vector3 centerXZ)
        {
            var root = BuildGravityWellObject(centerXZ, false);
            root.AddComponent<SkillSpawnPop>();
            AddTrap(new ActiveTrap { Owner = owner, Skill = SkillId.GravityWell, Root = root, Center = new Vector3(centerXZ.x, ballY, centerXZ.z) });
        }

        // ---------------- Màn Sương Ảo Ảnh 3D ----------------

        private GameObject BuildMirageFog3DObject()
        {
            float clothY = table != null ? table.ClothSurfaceY : ballY - 0.0286f;
            Vector3 tableCenter = table != null
                ? (table.HeadSpot + table.FootSpot) * 0.5f
                : new Vector3(0f, clothY, 0f);
            tableCenter.y = clothY + 0.005f;

            var root = new GameObject("SkillMirageFog3D");
            root.transform.position = tableCenter;
            var anim = root.AddComponent<SkillMirageTableFogAnim>();
            anim.Init();
            return root;
        }

        private void CreateMirage(int owner)
        {
            var fogRoot = BuildMirageFog3DObject();
            AddTrap(new ActiveTrap { Owner = owner, Skill = SkillId.MirageFog, Root = fogRoot, Center = Vector3.zero });
            // Nạn nhân là người đang có lượt
            if (msm != null && msm.CurrentPlayerIndex != owner) pendingMirageTimerCut = true;
            OnStateChanged?.Invoke();
        }

        // ---------------- Hoán Vị Không Gian — Phương Án 3: Ma Trận Số Hóa Voxel (Cyber-Matrix Voxel Teleport) ----------------

        private GameObject BuildQuantumTargetMarker(string name, Color primaryColor, Color accentColor)
        {
            var root = new GameObject(name);

            // 1. Đĩa Ma Trận Lục Giác Số Hóa Kép & Lưới Tổ Ong (qs_cyber_hex_matrix.png - 1024x1024) sát mặt nỉ
            var hexBaseHolder = new GameObject("CyberHexMatrixBase");
            hexBaseHolder.transform.SetParent(root.transform, false);
            hexBaseHolder.transform.localPosition = new Vector3(0f, 0.0012f, 0f);

            var hexQuad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            hexQuad.name = "CyberHexMatrixQuad";
            var qCol = hexQuad.GetComponent<Collider>();
            if (qCol != null) Destroy(qCol);
            hexQuad.transform.SetParent(hexBaseHolder.transform, false);
            hexQuad.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            hexQuad.transform.localScale = new Vector3(0.196f, 0.196f, 1f);
            var qMr = hexQuad.GetComponent<MeshRenderer>();
            if (qMr != null)
            {
                qMr.sharedMaterial = SkillFx.GetQuantumCyberHexMatrixMaterial();
                qMr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                qMr.receiveShadows = false;
                qMr.sortingOrder = 3;
                var mpb = new MaterialPropertyBlock();
                Color tint = Color.Lerp(Color.white, primaryColor, 0.25f);
                mpb.SetColor("_Color", tint);
                qMr.SetPropertyBlock(mpb);
            }

            // Khung Lục Giác Kép phát sáng sắc nét trên mặt nỉ (khớp 100% Panel 3)
            Color whiteHot = new Color(0.94f, 1.0f, 1.0f, 1f);
            SkillFx.NewPolygon("OuterCyberHexGlow", hexBaseHolder.transform, primaryColor, 0.076f, 0.0062f, 6, 0f);
            SkillFx.NewPolygon("OuterCyberHexCore", hexBaseHolder.transform, whiteHot, 0.076f, 0.0024f, 6, 0f);
            SkillFx.NewPolygon("MidCyberHex", hexBaseHolder.transform, accentColor, 0.062f, 0.0040f, 6, 0f);
            SkillFx.NewPolygon("InnerCyberHex", hexBaseHolder.transform, primaryColor, 0.044f, 0.0032f, 6, 0f);

            // 6 Vạch khóa góc trên 6 đỉnh lục giác ngoài
            for (int v = 0; v < 6; v++)
            {
                float a = v * 60f * Mathf.Deg2Rad;
                var tick = SkillFx.NewLine("HexVertexTick_" + v, hexBaseHolder.transform, whiteHot, 0.0026f, false, 2, true);
                tick.SetPosition(0, new Vector3(Mathf.Cos(a) * 0.060f, 0.001f, Mathf.Sin(a) * 0.060f));
                tick.SetPosition(1, new Vector3(Mathf.Cos(a) * 0.082f, 0.001f, Mathf.Sin(a) * 0.082f));
            }

            // 6 Ô Lục Giác Vệ Tinh Nhỏ (Satellite Mini Hex Tiles) tách rời quanh các góc lục giác lớn (khớp 100% Panel 3)
            float[] satAngles = { 24f, -20f, 145f, 200f, 262f, 320f };
            float[] satRadii = { 0.092f, 0.096f, 0.088f, 0.095f, 0.086f, 0.094f };
            for (int i = 0; i < satAngles.Length; i++)
            {
                float rad = satAngles[i] * Mathf.Deg2Rad;
                var miniHex = new GameObject("SatelliteMiniHex_" + i);
                miniHex.transform.SetParent(hexBaseHolder.transform, false);
                miniHex.transform.localPosition = new Vector3(Mathf.Cos(rad) * satRadii[i], 0.0008f, Mathf.Sin(rad) * satRadii[i]);
                Color sCol = (i % 2 == 0) ? primaryColor : accentColor;
                SkillFx.NewPolygon("MiniHexRim", miniHex.transform, sCol, 0.0102f, 0.0028f, 6, 0f);
                SkillFx.NewPolygon("MiniHexFill", miniHex.transform, Color.Lerp(sCol, whiteHot, 0.48f), 0.0055f, 0.0042f, 6, 0f);
            }

            // 2. ỐNG CÔNG NGHỆ TRONG SUỐT 3D KÉP (Main Translucent Tech Tube + Side Secondary Tech Tube — chuẩn 100% Panel 3!)
            var mainCyl = SkillFx.BuildCyberDataCylinderMesh("MainHologramDataCylinder", root.transform, 0.052f, 0.225f, primaryColor, accentColor, 40, 14);
            mainCyl.transform.localPosition = new Vector3(0f, 0.002f, 0f);

            // Ống công nghệ phụ nhỏ đứng sát bên cạnh lục giác (như trong Panel 3)
            var sideCyl = SkillFx.BuildCyberDataCylinderMesh("SideHologramDataCylinder", root.transform, 0.0185f, 0.156f, accentColor, primaryColor, 24, 10);
            sideCyl.transform.localPosition = new Vector3(-0.062f, 0.002f, 0.022f);

            // 3. Cụm 14 Hạt Khối Vuông Voxel 3D (Floating 3D Voxel Cubes) trồi lên quanh viên bi trong lòng Ống Công Nghệ Trong Suốt
            var voxelCluster = new GameObject("CyberVoxelCluster");
            voxelCluster.transform.SetParent(root.transform, false);
            var vAnim = voxelCluster.AddComponent<SkillCyberVoxelClusterAnim>();
            vAnim.Init(primaryColor, accentColor);

            return root;
        }

        private void ApplyQuantumSwap(int ballA, int ballB)
        {
            if (ballManager == null) return;
            var a = ballManager.GetBall(ballA);
            var b = ballManager.GetBall(ballB);
            if (a == null || b == null || a.IsPocketed || b.IsPocketed) return;

            if (quantumSwapRoutine != null)
            {
                StopCoroutine(quantumSwapRoutine);
                quantumSwapRoutine = null;
            }
            quantumSwapRoutine = StartCoroutine(QuantumSwapSequence(a, b));
        }

        private IEnumerator QuantumSwapSequence(BallController a, BallController b)
        {
            quantumSwapAnimating = true;
            OnStateChanged?.Invoke();

            Vector3 pa = a.transform.position;
            Vector3 pb = b.transform.position;
            Quaternion ra = a.transform.rotation;
            Quaternion rb = b.transform.rotation;
            Vector3 origScaleA = a.transform.localScale;
            Vector3 origScaleB = b.transform.localScale;
            float clothY = table != null ? table.ClothSurfaceY : ballY - 0.0286f;

            // Bảng màu Ma Trận Số Hóa Voxel (Panel 3: Cyber Emerald-Cyan #00FFCC & Neon Violet #C44DFF)
            Color cyberCyan = new Color(0.00f, 1.00f, 0.82f, 1f);
            Color cyberViolet = new Color(0.76f, 0.30f, 1.00f, 1f);
            Color whiteVoxel = new Color(0.94f, 1.00f, 1.00f, 1f);

            if (a.SphereCollider != null) a.SphereCollider.enabled = false;
            if (b.SphereCollider != null) b.SphereCollider.enabled = false;
            a.SetKinematic(true);
            b.SetKinematic(true);

            // 1. Mở 2 Ma Trận Lục Giác Số Hóa + 2 Ống Công Nghệ Trong Suốt 3D tại pa và pb
            var fxRoot = new GameObject("QuantumSwapCyberMatrixFx");
            var portalA = BuildQuantumTargetMarker("CyberMatrixPortalA", cyberCyan, cyberViolet);
            portalA.transform.SetParent(fxRoot.transform, false);
            portalA.transform.position = new Vector3(pa.x, clothY + 0.003f, pa.z);

            var portalB = BuildQuantumTargetMarker("CyberMatrixPortalB", cyberViolet, cyberCyan);
            portalB.transform.SetParent(fxRoot.transform, false);
            portalB.transform.position = new Vector3(pb.x, clothY + 0.003f, pb.z);

            // 2. Hành Lang Bản Mạch Điện Tử PCB (Flat PCB Circuit Conduit) nối thẳng giữa Ma Trận A và Ma Trận B
            var conduitGo = new GameObject("CyberSwapCircuitConduit");
            conduitGo.transform.SetParent(fxRoot.transform, false);
            var conduitComp = conduitGo.AddComponent<SkillCyberMatrixConduit>();
            conduitComp.Init(cyberCyan, cyberViolet);
            conduitComp.UpdateEndpoints(pa, pb, clothY);

            // 3. Khởi tạo 28 Khối Vuông Voxel 3D (14 khối Cyan từ Bi A sang B + 14 khối Violet từ Bi B sang A)
            const int voxelCountPerSide = 14;
            Transform[] voxelsAtoB = new Transform[voxelCountPerSide];
            Transform[] voxelsBtoA = new Transform[voxelCountPerSide];
            Vector3[] voxelOffsetsA = new Vector3[voxelCountPerSide];
            Vector3[] voxelOffsetsB = new Vector3[voxelCountPerSide];

            for (int i = 0; i < voxelCountPerSide; i++)
            {
                float sz = Mathf.Lerp(0.0080f, 0.0155f, ((i * 5) % 9) / 8f);
                var vA = SkillFx.CreateCyberVoxelCube("StreamVoxelA_" + i, fxRoot.transform, sz, cyberCyan, whiteVoxel);
                var vB = SkillFx.CreateCyberVoxelCube("StreamVoxelB_" + i, fxRoot.transform, sz, cyberViolet, whiteVoxel);
                voxelsAtoB[i] = vA.transform;
                voxelsBtoA[i] = vB.transform;

                float ang = i * (Mathf.PI * 2f / voxelCountPerSide);
                float rOff = 0.014f + (i % 3) * 0.012f;
                float yOff = 0.014f + (i % 4) * 0.018f;
                voxelOffsetsA[i] = new Vector3(Mathf.Cos(ang) * rOff, yOff, Mathf.Sin(ang) * rOff);
                voxelOffsetsB[i] = new Vector3(Mathf.Sin(ang) * rOff, yOff, Mathf.Cos(ang) * rOff);
            }

            SpawnFlash(pa, cyberCyan);
            SpawnFlash(pb, cyberViolet);

            Vector3 chord = pb - pa;
            chord.y = 0f;
            Vector3 dir = chord.sqrMagnitude > 0.0001f ? chord.normalized : Vector3.right;
            Vector3 perp = Vector3.Cross(Vector3.up, dir);

            // Diễn hoạt 3 Pha (1.02s): Phân rã Voxel trong Ống Công Nghệ -> Truyền dẫn qua Mạch PCB -> Tái cấu trúc
            const float duration = 1.02f;
            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                float u = t * t * (3f - 2f * t);
                float midPhase = Mathf.Sin(u * Mathf.PI);

                float sideOffset = midPhase * 0.026f;
                float liftY = midPhase * 0.022f;
                Vector3 posA = Vector3.Lerp(pa, pb, u) + Vector3.up * liftY + perp * sideOffset;
                Vector3 posB = Vector3.Lerp(pb, pa, u) + Vector3.up * liftY - perp * sideOffset;

                // Thu nhỏ nhẹ thân bi ở giữa hành trình khi đang phân rã thành luồng hạt Voxel, rồi tái cấu trúc về 100%
                float scaleFactor = Mathf.Lerp(1.0f, 0.38f, Mathf.Pow(midPhase, 0.85f));
                if (a != null)
                {
                    a.transform.position = posA;
                    a.transform.localScale = origScaleA * scaleFactor;
                    a.transform.Rotate(Vector3.up, 540f * Time.deltaTime, Space.World);
                }
                if (b != null)
                {
                    b.transform.position = posB;
                    b.transform.localScale = origScaleB * scaleFactor;
                    b.transform.Rotate(Vector3.up, -540f * Time.deltaTime, Space.World);
                }

                // Cập nhật dòng chảy 28 Khối Vuông Voxel 3D bay dọc mạch dẫn giữa 2 Ống Công Nghệ
                for (int i = 0; i < voxelCountPerSide; i++)
                {
                    float lag = (i / (float)voxelCountPerSide) * 0.38f;
                    float uVoxel = Mathf.Clamp01((t * 1.38f) - lag);
                    float scatter = Mathf.Sin(uVoxel * Mathf.PI);

                    if (voxelsAtoB[i] != null)
                    {
                        Vector3 baseA = Vector3.Lerp(pa, pb, uVoxel);
                        baseA.y = clothY + 0.014f;
                        voxelsAtoB[i].position = baseA + voxelOffsetsA[i] * (0.50f + 1.25f * scatter) + perp * (0.018f * scatter);
                        voxelsAtoB[i].Rotate(new Vector3(190f, 310f, 150f) * Time.deltaTime, Space.Self);
                    }
                    if (voxelsBtoA[i] != null)
                    {
                        Vector3 baseB = Vector3.Lerp(pb, pa, uVoxel);
                        baseB.y = clothY + 0.014f;
                        voxelsBtoA[i].position = baseB + voxelOffsetsB[i] * (0.50f + 1.25f * scatter) - perp * (0.018f * scatter);
                        voxelsBtoA[i].Rotate(new Vector3(-220f, 260f, -170f) * Time.deltaTime, Space.Self);
                    }
                }

                conduitComp.UpdateEndpoints(pa, pb, clothY);
                yield return null;
            }

            if (fxRoot != null) Destroy(fxRoot);

            if (a != null && b != null)
            {
                a.transform.localScale = origScaleA;
                b.transform.localScale = origScaleB;
                a.ResetTo(pb, ra);
                b.ResetTo(pa, rb);
                UnityEngine.Physics.SyncTransforms();
                a.StopAndRest();
                b.StopAndRest();

                SpawnFlash(pb, cyberCyan);
                SpawnFlash(pa, cyberViolet);

                // Hào quang Ma Trận Lục Giác đánh dấu sau hoán đổi kéo dài 2.8s dưới chân 2 quả bi
                SkillQuantumAfterglow.Attach(a.transform, clothY, cyberCyan, cyberViolet, 2.8f);
                SkillQuantumAfterglow.Attach(b.transform, clothY, cyberViolet, cyberCyan, 2.8f);
            }

            quantumSwapAnimating = false;
            quantumSwapRoutine = null;
            RestoreActiveTurnAfterSkillWait();
            OnStateChanged?.Invoke();
        }

        // ---------------- Buff cho cú đánh ----------------

        private void ArmBuff(int owner, SkillId id)
        {
            ClearArmedBuff(true);
            armedBuff = id;
            armedOwner = owner;
            shotInFlight = false;
            firstContactHandled = false;
            anchorManualUsed = false;

            var cue = ballManager != null ? ballManager.CueBall : null;
            Color c = SkillDefinitions.Get(id).Color;
            if (cue != null)
            {
                buffFxRoot = new GameObject("SkillBuffFx");
                buffFxRoot.AddComponent<SkillFollow>().target = cue.transform;

                switch (id)
                {
                    case SkillId.AegisShield:
                        BuildAegisShieldBuffFx(buffFxRoot.transform);
                        break;
                    case SkillId.Overdrive:
                        BuildOverdriveBuffFx(buffFxRoot.transform, cue, owner == localIdx);
                        break;
                    case SkillId.ShockwaveNova:
                        BuildShockwaveBuffFx(buffFxRoot.transform, cue);
                        break;
                    case SkillId.MagneticAnchor:
                        BuildMagneticAnchorBuffFx(buffFxRoot.transform);
                        break;
                    case SkillId.OracleSight:
                        BuildOracleSightBuffFx(buffFxRoot.transform);
                        break;
                    case SkillId.MagneticPocket:
                        BuildMagneticPocketCueHalo(buffFxRoot.transform);
                        break;
                    case SkillId.PhantomCue:
                        BuildPhantomCueBuffFx(buffFxRoot.transform, cue);
                        break;
                    default:
                    {
                        var auraWheel = new GameObject("BuffAuraWheel");
                        auraWheel.transform.SetParent(buffFxRoot.transform, false);
                        auraWheel.transform.localPosition = new Vector3(0f, -0.024f, 0f);
                        SkillFx.NewCircle("Aura", auraWheel.transform, c, 0.044f, 0.005f);
                        SkillFx.NewPolygon("InnerPoly", auraWheel.transform, Color.Lerp(c, Color.white, 0.45f), 0.036f, 0.0032f, 6, 30f);
                        auraWheel.AddComponent<SkillSpin>().degreesPerSecond = 85f;
                        break;
                    }
                }

                if (id == SkillId.Overdrive || id == SkillId.ShockwaveNova)
                {
                    var trail = cue.gameObject.GetComponent<TrailRenderer>();
                    if (trail == null) trail = cue.gameObject.AddComponent<TrailRenderer>();
                    Color trailCol = id == SkillId.Overdrive ? new Color(1.0f, 0.56f, 0.08f, 1f)
                                   : new Color(1f, 0.76f, 0.18f, 1f);
                    Color trailEnd = id == SkillId.Overdrive ? new Color(1.0f, 0.28f, 0.02f, 0f)
                                   : new Color(trailCol.r, trailCol.g, trailCol.b, 0f);
                    trail.sharedMaterial = SkillFx.UnlitMaterial(trailCol, 2.2f);
                    trail.time = id == SkillId.Overdrive ? 0.48f : 0.35f;
                    trail.startWidth = id == SkillId.Overdrive ? 0.056f : 0.044f;
                    trail.endWidth = 0f;
                    trail.startColor = trailCol;
                    trail.endColor = trailEnd;
                    trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    trail.Clear();
                    trail.emitting = true;
                }
                else
                {
                    var trail = cue.gameObject.GetComponent<TrailRenderer>();
                    if (trail != null)
                    {
                        trail.emitting = false;
                        trail.Clear();
                    }
                }
            }

            switch (id)
            {
                case SkillId.Overdrive:
                    // Nâng cấp chỉ số Siêu Thanh: +65% tốc độ phóng bi cái, -70% ma sát lăn bi cái, +65% độ dài thước ngắm dự đoán
                    ShotExecutor.SkillImpulseMultiplier = 1.65f;
                    BallController.SkillCueRollingScale = 0.30f;
                    UI.AimGuide.OverdriveActive = owner == localIdx;
                    break;
                case SkillId.PhantomCue:
                    ApplyPhantomIgnores(owner);
                    UI.AimGuide.PhantomCueActive = owner == localIdx;
                    break;
                case SkillId.MagneticAnchor:
                    UI.AimGuide.MagneticAnchorActive = owner == localIdx;
                    break;
                case SkillId.ShockwaveNova:
                    UI.AimGuide.ShockwaveNovaActive = owner == localIdx;
                    break;
                case SkillId.OracleSight:
                    UI.AimGuide.OracleActive = owner == localIdx;
                    SkillAudio.StartOracleSightLoop(owner == localIdx);
                    break;
                case SkillId.MagneticPocket:
                    if (table != null && table.Pockets != null)
                    {
                        float clothY = table.ClothSurfaceY;
                        foreach (var pd in table.Pockets)
                        {
                            if (pd == null) continue;
                            if (!GetPocketMouth(pd.PocketId, out Vector3 mouth, out Vector3 nIn, out Vector3 pocketPos))
                            {
                                pocketPos = pd.PocketPosition;
                                mouth = pocketPos;
                                nIn = (-pocketPos).normalized;
                                nIn.y = 0f;
                            }
                            var ring = new GameObject("PocketMagnetVortex_" + pd.PocketId);
                            if (buffFxRoot != null && buffFxRoot.transform.parent != null)
                                ring.transform.SetParent(buffFxRoot.transform.parent, false);
                            ring.transform.position = new Vector3(pocketPos.x, clothY, pocketPos.z);
                            var vortex = ring.AddComponent<SkillPocketMagnetVortex>();
                            vortex.Init(ballManager, pd.PocketId, pocketPos, mouth, nIn, clothY);
                            magnetRings.Add(ring);
                        }
                    }
                    break;
            }
        }

        private void BuildMagneticPocketCueHalo(Transform root)
        {
            Color indigoPole = new Color(0.28f, 0.16f, 0.92f, 1f);      // #4729EB (Indigo Violet)
            Color electricBlue = new Color(0.12f, 0.56f, 1.0f, 1f);     // #1E90FF (Electric Blue)
            Color iceCyan = new Color(0.45f, 0.96f, 1.0f, 1f);          // #73F5FF (Ice Cyan)
            Color whiteSpark = new Color(0.95f, 0.99f, 1.0f, 1f);

            var haloWheel = new GameObject("MagneticDualPoleCueHalo");
            haloWheel.transform.SetParent(root, false);
            haloWheel.transform.localPosition = new Vector3(0f, -0.024f, 0f);

            // Vòng từ trường Bão Sấm Điện Từ (Indigo Violet #4729EB + Electric Blue #1E90FF + Ice Cyan #73F5FF)
            SkillFx.NewArc("NorthPoleArc", haloWheel.transform, electricBlue, 0.048f, 0.0055f, 8f, 172f, 24);
            SkillFx.NewArc("SouthPoleArc", haloWheel.transform, iceCyan, 0.048f, 0.0055f, 188f, 352f, 24);
            SkillFx.NewArc("NorthInnerArc", haloWheel.transform, indigoPole, 0.038f, 0.0038f, 15f, 165f, 18);
            SkillFx.NewArc("SouthInnerArc", haloWheel.transform, Color.Lerp(iceCyan, whiteSpark, 0.5f), 0.038f, 0.0038f, 195f, 345f, 18);
            SkillFx.NewPolygon("CoreHex", haloWheel.transform, whiteSpark, 0.030f, 0.0030f, 6, 30f);

            haloWheel.AddComponent<SkillSpin>().degreesPerSecond = 155f;
        }

        /// <summary>
        /// Hiệu ứng Bi Cái Bóng Ma (Skill #05 — Phương Án 1: U MINH LINH HỒN / SPECTRAL WRAITH):
        /// - Tầng Đáy: Pháp trận cổ ngữ U Minh kép (pc_wraith_runic_seal.png - 1024x1024) màu Xanh Ngọc Linh Hồn (#40FFD0)
        ///   kèm ngôi sao 6 cánh lồng nhau &amp; vòng ấn chú xoay dưới chân bi cái.
        /// - Tầng Khói Trắng Sương Mù Linh Hồn 3D (SkillPhantomWraithCueShroud): Quả bi cái giữ nguyên màu Trắng Sứ trong trẻo,
        ///   được bao bọc bởi 12 lọn Khói Trắng Sương Mù (Pure Ethereal White Smoke) uốn lượn bốc lên từ vòng pháp trận giống hệt 100% Panel 1.
        /// - Trình theo dõi xuyên thấu (Pass-Through Tracker): Mỗi khi bi cái lăn xuyên qua lòng một viên bi đối thủ,
        ///   bùng nổ vòng khói linh hồn và phát âm thanh gió linh thể Doppler (PlayPhantomPassThrough).
        /// </summary>
        private void BuildPhantomCueBuffFx(Transform root, BallController cue)
        {
            Color ectoMint = new Color(0.32f, 1.00f, 0.86f, 1f);      // Xanh Ngọc Pháp Trận Đáy
            Color ghostIce = new Color(0.76f, 0.98f, 0.96f, 1f);      // Trắng Ngọc Pháp Trận Trong
            Color whiteSmokeCore = Color.white;                       // Khói Trắng Tinh Khiết
            Color whiteSmokeSoft = new Color(0.95f, 0.99f, 1.00f, 1f);// Khói Trắng Bồng Bềnh
            Color whiteSmokeRim = new Color(0.90f, 0.96f, 0.98f, 1f); // Sương Trắng Mềm Mại

            // 1. Pháp trận cổ ngữ U Minh (pc_wraith_runic_seal.png) dưới chân bi cái
            var sealOuterRoot = new GameObject("WraithRunicSealOuter");
            sealOuterRoot.transform.SetParent(root, false);
            sealOuterRoot.transform.localPosition = new Vector3(0f, -0.0246f, 0f);

            var sealQuad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            sealQuad.name = "WraithRunicSealQuad";
            var sqCol = sealQuad.GetComponent<Collider>();
            if (sqCol != null) Destroy(sqCol);
            sealQuad.transform.SetParent(sealOuterRoot.transform, false);
            sealQuad.transform.localPosition = Vector3.zero;
            sealQuad.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            sealQuad.transform.localScale = new Vector3(0.152f, 0.152f, 1f);
            var sqMr = sealQuad.GetComponent<MeshRenderer>();
            if (sqMr != null)
            {
                sqMr.sharedMaterial = SkillFx.GetPhantomWraithRunicSealMaterial();
                sqMr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                sqMr.receiveShadows = false;
                sqMr.sortingOrder = 2;
            }
            SkillFx.NewCircle("OuterMintSealRing", sealOuterRoot.transform, ectoMint, 0.066f, 0.0028f, 48);
            SkillFx.NewCircle("InnerIceSealRing", sealOuterRoot.transform, ghostIce, 0.052f, 0.0022f, 44);
            sealOuterRoot.AddComponent<SkillSpin>().degreesPerSecond = 32f;

            // Vòng ngôi sao 6 cánh cổ ngữ xoay ngược chiều bên trong pháp trận
            var sealInnerRoot = new GameObject("WraithRunicSealInner");
            sealInnerRoot.transform.SetParent(root, false);
            sealInnerRoot.transform.localPosition = new Vector3(0f, -0.0242f, 0f);
            SkillFx.NewPolygon("HexagramA", sealInnerRoot.transform, ectoMint, 0.050f, 0.0022f, 3, 0f);
            SkillFx.NewPolygon("HexagramB", sealInnerRoot.transform, ghostIce, 0.050f, 0.0022f, 3, 60f);
            sealInnerRoot.AddComponent<SkillSpin>().degreesPerSecond = -45f;

            // 2. Hệ thống Khói Trắng Sương Mù 3D mềm mại chân thật (ParticleSystem + 8 dải sương pc_ectoplasm_smoke_wisp.png không có vỏ cầu cứng)
            var smokeGo = new GameObject("WraithVolumetricSmokeShroud");
            smokeGo.transform.SetParent(root, false);
            smokeGo.transform.localPosition = Vector3.zero;
            var smokeComp = smokeGo.AddComponent<SkillPhantomWraithCueShroud>();
            smokeComp.Init(this, cue, whiteSmokeCore, whiteSmokeSoft, whiteSmokeRim);
        }

        /// <summary>
        /// Hiệu ứng Khiên Chắn Phạt (Skill #12 — Phương Án 1: VÒM THÁNH KHIÊN LỤC GIÁC 3D / SACRED AEGIS DOME):
        /// - Tầng Đáy: Pháp trận cổ ngữ Vàng Hoàng Gia 8 cánh (ag_sacred_runic_circle.png - 1024x1024) xoay uy nghiêm dưới mặt nỉ.
        /// - Vòm Khiên Lục Giác Tổ Ong 3D (BuildSacredAegisHoneycombDomeMesh): Bán cầu năng lượng phủ lưới tổ ong bán trong suốt
        ///   chuyển sắc từ Vàng Kim ở chân vòm sang Xanh Thánh Quang (#30F2FF) trên đỉnh vòm, nhìn rõ viên bi cái bên trong.
        /// - 3 Tấm Khiên Hiệp Sĩ Vàng Kim 3D (ag_knight_shield_crest.png - 512x512) kèm dải lụa ánh sáng vàng bay tuần tra quanh xích đạo vòm.
        /// </summary>
        private void BuildAegisShieldBuffFx(Transform root)
        {
            Color royalGold = new Color(1.00f, 0.84f, 0.24f, 1f);
            Color warmGold = new Color(1.00f, 0.92f, 0.52f, 1f);
            Color celestialCyan = new Color(0.20f, 0.94f, 1.00f, 1f);
            Color whitePure = new Color(1.00f, 0.99f, 0.92f, 1f);

            // 1. Pháp trận cổ ngữ Vàng Hoàng Gia 8 cánh (ag_sacred_runic_circle.png) nằm phẳng trên mặt nỉ dưới chân bi cái
            var sacredBaseOuter = new GameObject("AegisSacredRunicBaseOuter");
            sacredBaseOuter.transform.SetParent(root, false);
            sacredBaseOuter.transform.localPosition = new Vector3(0f, -0.0246f, 0f);

            var runeQuad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            runeQuad.name = "AegisSacredRunicQuad";
            var rCol = runeQuad.GetComponent<Collider>();
            if (rCol != null) Destroy(rCol);
            runeQuad.transform.SetParent(sacredBaseOuter.transform, false);
            runeQuad.transform.localPosition = Vector3.zero;
            runeQuad.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            runeQuad.transform.localScale = new Vector3(0.168f, 0.168f, 1f);
            var rMr = runeQuad.GetComponent<MeshRenderer>();
            if (rMr != null)
            {
                rMr.sharedMaterial = SkillFx.GetAegisSacredRunicCircleMaterial();
                rMr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                rMr.receiveShadows = false;
                rMr.sortingOrder = 2;
            }
            SkillFx.NewCircle("OuterGoldRunicRim", sacredBaseOuter.transform, royalGold, 0.068f, 0.0032f, 52);
            SkillFx.NewCircle("MidWarmGoldRim", sacredBaseOuter.transform, warmGold, 0.056f, 0.0024f, 48);
            sacredBaseOuter.AddComponent<SkillSpin>().degreesPerSecond = -38f;

            // Ngôi sao 8 cánh & vòng cổ ngữ trong xoay ngược chiều
            var sacredBaseInner = new GameObject("AegisSacredRunicBaseInner");
            sacredBaseInner.transform.SetParent(root, false);
            sacredBaseInner.transform.localPosition = new Vector3(0f, -0.0242f, 0f);
            SkillFx.NewStarBurst("OctagramSacredStar", sacredBaseInner.transform, royalGold, 0.055f, 0.028f, 8, 0.0024f);
            SkillFx.NewCircle("InnerCyanBaseRing", sacredBaseInner.transform, celestialCyan, 0.044f, 0.0024f, 44);
            sacredBaseInner.AddComponent<SkillSpin>().degreesPerSecond = 52f;

            // 2. Vòm Khiên Lục Giác Tổ Ong 3D bán trong suốt (3D Honeycomb Geodesic Dome Mesh) bao bọc trọn vẹn bi cái
            var domeRoot = new GameObject("SacredAegisHoneycombDomeRoot");
            domeRoot.transform.SetParent(root, false);
            domeRoot.transform.localPosition = new Vector3(0f, -0.0238f, 0f);

            var domeMeshGo = SkillFx.BuildSacredAegisHoneycombDomeMesh("AegisHoneycombDomeMesh", domeRoot.transform, 0.053f, 1.05f, 40, 16);
            domeMeshGo.transform.localPosition = Vector3.zero;

            // Khung sườn lục giác ánh sáng bổ trợ trên bề mặt vòm
            var domeWire = SkillFx.BuildAegisDomeWireframe("AegisDomeWireframe", domeRoot.transform, celestialCyan, royalGold, 0.0535f);
            domeWire.transform.localPosition = Vector3.zero;
            domeRoot.AddComponent<SkillSpin>().degreesPerSecond = 26f;

            // 3. Ba Tấm Khiên Hiệp Sĩ Vàng Kim 3D (ag_knight_shield_crest.png) + Dải Lụa Ánh Sáng bay tuần tra quanh xích đạo vòm
            var orbitRoot = new GameObject("OrbitingKnightShieldCrests");
            orbitRoot.transform.SetParent(root, false);
            orbitRoot.transform.localPosition = new Vector3(0f, 0.002f, 0f);

            Material crestMat = SkillFx.GetAegisKnightShieldCrestMaterial();
            const float orbitR = 0.058f;
            for (int i = 0; i < 3; i++)
            {
                float a = i * (Mathf.PI * 2f / 3f);
                float deg = a * Mathf.Rad2Deg;

                var crestPivot = new GameObject("KnightShieldCrest_" + i);
                crestPivot.transform.SetParent(orbitRoot.transform, false);
                crestPivot.transform.localPosition = new Vector3(Mathf.Cos(a) * orbitR, 0.002f, Mathf.Sin(a) * orbitR);
                // Hướng mặt tấm khiên ra phía ngoài vòm và hơi nghiêng theo độ cong vòm bán cầu
                Vector3 outward = new Vector3(Mathf.Cos(a), 0.16f, Mathf.Sin(a)).normalized;
                crestPivot.transform.localRotation = Quaternion.LookRotation(outward, Vector3.up);

                var shieldQuad = GameObject.CreatePrimitive(PrimitiveType.Quad);
                shieldQuad.name = "KnightShieldQuad_" + i;
                var sCol = shieldQuad.GetComponent<Collider>();
                if (sCol != null) Destroy(sCol);
                shieldQuad.transform.SetParent(crestPivot.transform, false);
                shieldQuad.transform.localPosition = Vector3.zero;
                shieldQuad.transform.localRotation = Quaternion.identity;
                shieldQuad.transform.localScale = new Vector3(0.032f, 0.036f, 1f);
                var sMr = shieldQuad.GetComponent<MeshRenderer>();
                if (sMr != null)
                {
                    sMr.sharedMaterial = crestMat;
                    sMr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    sMr.receiveShadows = false;
                    sMr.sortingOrder = 7;
                }

                // Khung viền khiên hiệp sĩ 3D phát sáng sắc nét phía sau & trước tấm khiên
                var rimShield = SkillFx.NewPolygon("ShieldGoldRim", crestPivot.transform, royalGold, 0.0145f, 0.0022f, 5, -18f);
                rimShield.transform.localRotation = Quaternion.identity;
                var innerGem = SkillFx.NewPolygon("ShieldCyanGem", crestPivot.transform, whitePure, 0.0055f, 0.0018f, 4, 45f);
                innerGem.transform.localRotation = Quaternion.identity;
                innerGem.transform.localPosition = new Vector3(0f, 0.001f, -0.001f);

                // Dải lụa ánh sáng Vàng Hoàng Gia (Golden Light Ribbon Trail) uốn cong bám đuôi mỗi tấm khiên
                var ribbonGlow = SkillFx.NewArc("ShieldOrbitRibbonGlow_" + i, orbitRoot.transform, new Color(royalGold.r, royalGold.g, royalGold.b, 0.72f), orbitR, 0.0046f, deg - 68f, deg - 8f, 20);
                ribbonGlow.startColor = new Color(royalGold.r, royalGold.g, royalGold.b, 0.05f);
                ribbonGlow.endColor = new Color(royalGold.r, royalGold.g, royalGold.b, 0.88f);

                var ribbonCore = SkillFx.NewArc("ShieldOrbitRibbonCore_" + i, orbitRoot.transform, whitePure, orbitR, 0.0018f, deg - 55f, deg - 8f, 16);
                ribbonCore.startColor = new Color(warmGold.r, warmGold.g, warmGold.b, 0.0f);
                ribbonCore.endColor = whitePure;
            }
            orbitRoot.AddComponent<SkillSpin>().degreesPerSecond = 115f;
        }

        /// <summary>
        /// Hiệu ứng Cú Đánh Siêu Thanh (Skill #04 — Phiên Bản 1: MŨI TÊN NEON RỖNG &amp; LỐC XOÁY LỬA VÀNG-CAM):
        /// - Quanh Bi Cái: Vòng Lốc Xoáy Lửa Vàng-Cam Rực Cháy (od_fire_vortex_aura.png - 1024x1024) cuộn tròn sát mặt nỉ
        ///   kèm hạt tàn lửa vàng bay lên quanh thân bi trắng (giống hệt 100% ảnh mẫu Phiên Bản 1).
        /// - Dọc Đường Ngắm (SkillOverdriveAimChevrons): 3 Mũi Tên Neon Rỗng Viền Kép (&gt; &gt; &gt;) tách rời nhau hoàn toàn,
        ///   tuyệt đối KHÔNG có đường kẻ thẳng ở giữa và KHÔNG có khung xương cá hai bên!
        /// - Quanh Bi Mục Tiêu (khi ngắm): Vòng lửa khóa mục tiêu dưới đáy + Quầng Lửa Vàng-Cam Bốc Cao bao quanh viên bi mục tiêu!
        /// </summary>
        private void BuildOverdriveBuffFx(Transform root, BallController cue, bool isLocalOwner)
        {
            Color whiteHot = new Color(1.00f, 0.99f, 0.90f, 1f);
            Color goldCore = new Color(1.00f, 0.84f, 0.26f, 1f);
            Color orangeFire = new Color(1.00f, 0.45f, 0.05f, 1f);
            Color deepFlame = new Color(0.95f, 0.24f, 0.02f, 1f);

            // 1. Vòng Lốc Xoáy Lửa Vàng-Cam Kép (Swirling Fire Vortex — od_fire_vortex_aura.png) cuộn quanh chân bi cái
            var vortexOuterPivot = new GameObject("OverdriveFireVortexOuter");
            vortexOuterPivot.transform.SetParent(root, false);
            vortexOuterPivot.transform.localPosition = new Vector3(0f, -0.0246f, 0f);

            var vortexQuad1 = GameObject.CreatePrimitive(PrimitiveType.Quad);
            vortexQuad1.name = "FireVortexOuterQuad";
            vortexQuad1.transform.SetParent(vortexOuterPivot.transform, false);
            vortexQuad1.transform.localPosition = Vector3.zero;
            vortexQuad1.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            vortexQuad1.transform.localScale = new Vector3(0.168f, 0.168f, 1f);
            var col1 = vortexQuad1.GetComponent<Collider>();
            if (col1 != null) Destroy(col1);
            var mr1 = vortexQuad1.GetComponent<MeshRenderer>();
            if (mr1 != null)
            {
                mr1.sharedMaterial = SkillFx.GetOverdriveFireVortexMaterial();
                mr1.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                mr1.receiveShadows = false;
                mr1.sortingOrder = 2;
            }
            SkillFx.NewCircle("OuterFlameRing", vortexOuterPivot.transform, new Color(orangeFire.r, orangeFire.g, orangeFire.b, 0.82f), 0.056f, 0.0038f, 48);
            vortexOuterPivot.AddComponent<SkillSpin>().degreesPerSecond = -140f;

            // Lớp xoáy lửa thứ 2 bên trong xoay nhanh hơn tạo hiệu ứng ngọn lửa cuộn xoáy sống động
            var vortexInnerPivot = new GameObject("OverdriveFireVortexInner");
            vortexInnerPivot.transform.SetParent(root, false);
            vortexInnerPivot.transform.localPosition = new Vector3(0f, -0.0241f, 0f);

            var vortexQuad2 = GameObject.CreatePrimitive(PrimitiveType.Quad);
            vortexQuad2.name = "FireVortexInnerQuad";
            vortexQuad2.transform.SetParent(vortexInnerPivot.transform, false);
            vortexQuad2.transform.localPosition = Vector3.zero;
            vortexQuad2.transform.localRotation = Quaternion.Euler(90f, 45f, 0f);
            vortexQuad2.transform.localScale = new Vector3(0.132f, 0.132f, 1f);
            var col2 = vortexQuad2.GetComponent<Collider>();
            if (col2 != null) Destroy(col2);
            var mr2 = vortexQuad2.GetComponent<MeshRenderer>();
            if (mr2 != null)
            {
                mr2.sharedMaterial = SkillFx.GetOverdriveFireVortexMaterial();
                mr2.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                mr2.receiveShadows = false;
                mr2.sortingOrder = 3;
            }
            SkillFx.NewCircle("InnerWhiteGoldRing", vortexInnerPivot.transform, goldCore, 0.041f, 0.0028f, 40);
            vortexInnerPivot.AddComponent<SkillSpin>().degreesPerSecond = -220f;

            // Quầng lửa mỏng bốc nhẹ quanh lưng bi cái (Low Flame Shroud)
            var cueFlameShroud = SkillFx.BuildVolumetricOpenCylinder(
                "CueBallFlameShroud", root,
                0.036f, 0.044f, 0.032f,
                orangeFire, goldCore, deepFlame,
                0.48f, 0.24f, 0.0f, 32, 8, 4);
            cueFlameShroud.transform.localPosition = new Vector3(0f, -0.024f, 0f);
            cueFlameShroud.AddComponent<SkillSpin>().degreesPerSecond = -160f;

            // 2. Ba Mũi Tên Neon Rỗng Viền Kép (> > >) & Quầng Lửa Bốc Cao Quanh Bi Mục Tiêu (Phiên Bản 1)
            if (isLocalOwner)
            {
                var chevronsGo = new GameObject("OverdriveSupersonicChevronsV1");
                chevronsGo.transform.SetParent(root, false);
                chevronsGo.transform.localPosition = new Vector3(0f, -0.0235f, 0f);
                var chevComp = chevronsGo.AddComponent<SkillOverdriveAimChevrons>();
                chevComp.Init(this, cameraDirector, whiteHot, goldCore, orangeFire);
            }

            // 3. Đuôi Sao Chổi Lửa Vàng-Cam Rực Cháy bám theo bi cái khi bắn (Fiery Golden-Orange Comet Trail)
            var coreTrailGo = new GameObject("OverdriveWhiteGoldCoreTrail");
            coreTrailGo.transform.SetParent(root, false);
            var coreTrail = coreTrailGo.AddComponent<TrailRenderer>();
            coreTrail.sharedMaterial = SkillFx.UnlitMaterial(whiteHot, 2.8f);
            coreTrail.time = 0.30f;
            coreTrail.startWidth = 0.026f;
            coreTrail.endWidth = 0f;
            coreTrail.startColor = whiteHot;
            coreTrail.endColor = new Color(1.0f, 0.82f, 0.22f, 0f);
            coreTrail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            var goldTrailGo = new GameObject("OverdriveOrangeGoldFlameTrail");
            goldTrailGo.transform.SetParent(root, false);
            var goldTrail = goldTrailGo.AddComponent<TrailRenderer>();
            goldTrail.sharedMaterial = SkillFx.UnlitMaterial(goldCore, 2.6f);
            goldTrail.time = 0.38f;
            goldTrail.startWidth = 0.042f;
            goldTrail.endWidth = 0f;
            goldTrail.startColor = goldCore;
            goldTrail.endColor = new Color(1.0f, 0.36f, 0.04f, 0f);
            goldTrail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        private void BuildShockwaveBuffFx(Transform root, BallController cue)
        {
            // Bảng màu Khoa Học Viễn Tưởng — Pháo Ion Quỹ Đạo (khớp 100% Hình 1: Cue Ball Armed State)
            Color ionCyan = new Color(0.00f, 0.85f, 1.00f, 1f);
            Color hazardOrange = new Color(1.00f, 0.42f, 0.00f, 1f);
            Color amberGold = new Color(1.00f, 0.76f, 0.22f, 1f);
            Color whitePlatinum = new Color(0.95f, 0.99f, 1.00f, 1f);

            // =========================================================================
            // 1. TẦNG ĐÁY: ĐĨA LÒ PHẢN ỨNG ION (ION REACTOR BASE DISC - sn_ion_reactor_base.png)
            // =========================================================================
            var reactorBaseRoot = new GameObject("IonReactorBaseRoot");
            reactorBaseRoot.transform.SetParent(root, false);
            reactorBaseRoot.transform.localPosition = new Vector3(0f, -0.0246f, 0f);

            var reactorQuad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            reactorQuad.name = "IonReactorBaseQuad";
            var rqCol = reactorQuad.GetComponent<Collider>();
            if (rqCol != null) Destroy(rqCol);
            reactorQuad.transform.SetParent(reactorBaseRoot.transform, false);
            reactorQuad.transform.localPosition = Vector3.zero;
            reactorQuad.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            reactorQuad.transform.localScale = new Vector3(0.138f, 0.138f, 1f);
            var rqMr = reactorQuad.GetComponent<MeshRenderer>();
            if (rqMr != null)
            {
                rqMr.sharedMaterial = SkillFx.GetSciFiIonReactorBaseMaterial();
                rqMr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                rqMr.receiveShadows = false;
                rqMr.sortingOrder = 2;
            }
            reactorBaseRoot.AddComponent<SkillSpin>().degreesPerSecond = 26f;

            // Vòng lõi phân đoạn Bạc Bạch Kim xoay ngược chiều tạo chiều sâu cơ khí lò phản ứng
            var counterCore = new GameObject("ReactorCounterCore");
            counterCore.transform.SetParent(root, false);
            counterCore.transform.localPosition = new Vector3(0f, -0.0240f, 0f);
            SkillFx.NewSegmentedArcRing("PlatinumCoreArcs", counterCore.transform, whitePlatinum, 0.036f, 0.0028f, 6, 0.62f, 8);
            SkillFx.NewPolygon("InnerIonOctagon", counterCore.transform, ionCyan, 0.044f, 0.0022f, 8, 22.5f);
            counterCore.AddComponent<SkillSpin>().degreesPerSecond = -42f;

            // 4 Ngàm Khóa Góc Cam Chiến Thuật (#FF6B00) ôm ngoài Đĩa Lò Phản Ứng
            var cornerFrame = new GameObject("HazardOrangeBrackets");
            cornerFrame.transform.SetParent(root, false);
            cornerFrame.transform.localPosition = new Vector3(0f, -0.0238f, 0f);
            SkillFx.NewCornerBrackets("OrangeTargetBrackets", cornerFrame.transform, hazardOrange, 0.062f, 0.34f, 0.0036f);
            var bracketPulse = cornerFrame.AddComponent<SkillPulseScale>();
            bracketPulse.amplitude = 0.055f;
            bracketPulse.frequency = 4.2f;

            // =========================================================================
            // 2. TẦNG GIỮA: KHIÊN TỔ ONG LỤC GIÁC 3D & 2 VÀNH CON QUAY PLASMA NGHIÊNG + TIA HỒ QUANG
            // =========================================================================
            var shieldRoot = new GameObject("GeodesicPlasmaShield3D");
            shieldRoot.transform.SetParent(root, false);
            shieldRoot.transform.localPosition = new Vector3(0f, -0.012f, 0f);

            var miniDome = SkillFx.BuildSciFiGeodesicDomeMesh(
                "CueHexShieldDome", shieldRoot.transform, 0.0345f, 1.18f, 20, 7, false);
            var miniMr = miniDome.GetComponent<MeshRenderer>();
            if (miniMr != null) miniMr.sortingOrder = 4;

            var miniWire = SkillFx.BuildSciFiGeodesicWireframeOverlay(
                "CueHexShieldWire", shieldRoot.transform, 0.0348f, 1.18f,
                new Color(0.0f, 0.88f, 1.0f, 0.68f),
                new Color(1.0f, 0.45f, 0.05f, 0.72f),
                new Color(0.92f, 0.99f, 1.0f, 0.78f));
            shieldRoot.AddComponent<SkillSpin>().degreesPerSecond = -34f;

            // Vành Con Quay Plasma 1 (Ion Cyan #00D8FF nghiêng 56°)
            var gyroCyanRoot = new GameObject("GyroPlasmaRing_IonCyan");
            gyroCyanRoot.transform.SetParent(root, false);
            gyroCyanRoot.transform.localPosition = new Vector3(0f, 0.002f, 0f);
            gyroCyanRoot.transform.localRotation = Quaternion.Euler(56f, 18f, 0f);
            var ringCyanGlow = SkillFx.NewCircle("CyanOrbitGlow", gyroCyanRoot.transform, new Color(0f, 0.85f, 1f, 0.52f), 0.0435f, 0.0068f, 44);
            ringCyanGlow.transform.localRotation = Quaternion.identity;
            var ringCyanCore = SkillFx.NewCircle("CyanOrbitCore", gyroCyanRoot.transform, whitePlatinum, 0.0435f, 0.0024f, 44);
            ringCyanCore.transform.localRotation = Quaternion.identity;
            var spinCyan = gyroCyanRoot.AddComponent<SkillOrbitTiltSpin>();
            spinCyan.eulerVelocity = new Vector3(65f, 220f, 35f);

            // Vành Con Quay Plasma 2 (Tactical Hazard Orange #FF6B00 nghiêng đối xứng -56°)
            var gyroOrangeRoot = new GameObject("GyroPlasmaRing_HazardOrange");
            gyroOrangeRoot.transform.SetParent(root, false);
            gyroOrangeRoot.transform.localPosition = new Vector3(0f, 0.002f, 0f);
            gyroOrangeRoot.transform.localRotation = Quaternion.Euler(-56f, -42f, 0f);
            var ringOrangeGlow = SkillFx.NewCircle("OrangeOrbitGlow", gyroOrangeRoot.transform, new Color(1f, 0.42f, 0f, 0.58f), 0.0450f, 0.0065f, 44);
            ringOrangeGlow.transform.localRotation = Quaternion.identity;
            var ringOrangeCore = SkillFx.NewCircle("OrangeOrbitCore", gyroOrangeRoot.transform, amberGold, 0.0450f, 0.0024f, 44);
            ringOrangeCore.transform.localRotation = Quaternion.identity;
            var spinOrange = gyroOrangeRoot.AddComponent<SkillOrbitTiltSpin>();
            spinOrange.eulerVelocity = new Vector3(-58f, -195f, 48f);

            // 6 Tia Sét Hồ Quang Ion nhảy múa trên bề mặt bi cái & nối ra 2 vành Gyroscope
            var surfaceArcsGo = new GameObject("CueIonSurfaceArcs");
            surfaceArcsGo.transform.SetParent(root, false);
            surfaceArcsGo.transform.localPosition = Vector3.zero;
            surfaceArcsGo.AddComponent<SkillCueIonSurfaceArcs>();

            // =========================================================================
            // 3. TẦNG ĐỈNH: VỆ TINH PHÁO ION QUỸ ĐẠO 3D CHÂN THẬT (ORBITAL ION BEACON)
            // =========================================================================
            var satGo = SkillFx.BuildRealisticOrbitalIonSatellite("OrbitalIonBeacon3D", root, 1.18f);
            satGo.AddComponent<SkillFaceCameraYaw>();

            // =========================================================================
            // 4. VỆT ĐUÔI PLASMA KÉP TRÊN BI CÁI KHI PHÓNG TỚI BI MỤC TIÊU
            // =========================================================================
            if (cue != null)
            {
                var cyanTrailGo = new GameObject("ShockwaveIonCyanTrail");
                cyanTrailGo.transform.SetParent(root, false);
                var cyanTrail = cyanTrailGo.AddComponent<TrailRenderer>();
                cyanTrail.sharedMaterial = SkillFx.UnlitMaterial(ionCyan, 2.4f);
                cyanTrail.time = 0.34f;
                cyanTrail.startWidth = 0.044f;
                cyanTrail.endWidth = 0f;
                cyanTrail.startColor = new Color(0f, 0.85f, 1f, 0.90f);
                cyanTrail.endColor = new Color(0f, 0.55f, 1f, 0f);
                cyanTrail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

                var orangeTrailGo = new GameObject("ShockwaveHazardOrangeTrail");
                orangeTrailGo.transform.SetParent(root, false);
                var orangeTrail = orangeTrailGo.AddComponent<TrailRenderer>();
                orangeTrail.sharedMaterial = SkillFx.UnlitMaterial(hazardOrange, 2.5f);
                orangeTrail.time = 0.26f;
                orangeTrail.startWidth = 0.024f;
                orangeTrail.endWidth = 0f;
                orangeTrail.startColor = amberGold;
                orangeTrail.endColor = new Color(1f, 0.38f, 0f, 0f);
                orangeTrail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        }

        private void BuildMagneticAnchorBuffFx(Transform root)
        {
            // Tông Đỏ Hồng Ngọc Phanh Khẩn Cấp & Bạc Titan Cơ Khí (khớp 100% hình mẫu Phanh Từ Trường)
            Color crimsonBrake = new Color(1.0f, 0.14f, 0.34f, 1f);
            Color silverTitanium = new Color(0.86f, 0.94f, 1.0f, 1f);
            Color rubyNeon = new Color(1.0f, 0.42f, 0.62f, 1f);

            // 1. Đĩa Phanh Cơ Khí Đục Lỗ Tản Nhiệt (Perforated Crimson-Titanium Brake Rotor 256x256) nằm sát mặt nỉ dưới chân bi cái
            var rotorOuter = new GameObject("PerforatedBrakeRotor");
            rotorOuter.transform.SetParent(root, false);
            rotorOuter.transform.localPosition = new Vector3(0f, -0.024f, 0f);

            var rotorQuad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            rotorQuad.name = "DrilledRotorQuad";
            var col = rotorQuad.GetComponent<Collider>();
            if (col != null) Destroy(col);
            rotorQuad.transform.SetParent(rotorOuter.transform, false);
            rotorQuad.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            rotorQuad.transform.localScale = new Vector3(0.118f, 0.118f, 1f);
            var mr = rotorQuad.GetComponent<MeshRenderer>();
            if (mr != null)
            {
                mr.sharedMaterial = SkillFx.GetPerforatedBrakeRotorMaterial();
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                mr.receiveShadows = false;
            }

            // Vành laser Đỏ Neon ngoài + trong tăng độ rực rỡ
            SkillFx.NewCircle("OuterCrimsonLaserRim", rotorOuter.transform, crimsonBrake, 0.054f, 0.0040f, 44);
            SkillFx.NewCircle("InnerRubyHubRim", rotorOuter.transform, rubyNeon, 0.031f, 0.0032f, 36);
            rotorOuter.AddComponent<SkillSpin>().degreesPerSecond = -48f;

            // 2. Bốn Cụm Ngàm Kẹp Thủy Lực Đỏ-Bạc (4 Hydraulic Caliper Clamps) ở 4 góc 45° / 135° / 225° / 315° ép sát đĩa phanh
            var caliperRoot = new GameObject("BrakeCaliperJaws");
            caliperRoot.transform.SetParent(root, false);
            caliperRoot.transform.localPosition = new Vector3(0f, -0.022f, 0f);
            for (int i = 0; i < 4; i++)
            {
                float ang = 45f + i * 90f;
                float rad = ang * Mathf.Deg2Rad;
                var jaw = new GameObject("CaliperJaw_" + i);
                jaw.transform.SetParent(caliperRoot.transform, false);
                jaw.transform.localPosition = new Vector3(Mathf.Cos(rad) * 0.044f, 0.002f, Mathf.Sin(rad) * 0.044f);
                // Xoay ngàm kẹp hướng thẳng vào tâm bi cái
                jaw.transform.localRotation = Quaternion.Euler(0f, -ang + 90f, 0f);

                // Vỏ ngàm kẹp hình chữ U Bạc Titan (ôm từ rìa đĩa phanh vào sát bi cái)
                var housing = SkillFx.NewLine("TitaniumHousing", jaw.transform, silverTitanium, 0.0036f, false, 4);
                housing.SetPosition(0, new Vector3(-0.0085f, 0.001f, -0.014f));
                housing.SetPosition(1, new Vector3(-0.0095f, 0.001f,  0.015f));
                housing.SetPosition(2, new Vector3( 0.0095f, 0.001f,  0.015f));
                housing.SetPosition(3, new Vector3( 0.0085f, 0.001f, -0.014f));

                // Lõi piston thủy lực Đỏ Crimson phát sáng bên trong ngàm kẹp
                var pistonL = SkillFx.NewLine("CrimsonPistonL", jaw.transform, crimsonBrake, 0.0032f, false, 2);
                pistonL.SetPosition(0, new Vector3(-0.0040f, 0.002f, -0.012f));
                pistonL.SetPosition(1, new Vector3(-0.0040f, 0.002f,  0.012f));

                var pistonR = SkillFx.NewLine("CrimsonPistonR", jaw.transform, crimsonBrake, 0.0032f, false, 2);
                pistonR.SetPosition(0, new Vector3( 0.0040f, 0.002f, -0.012f));
                pistonR.SetPosition(1, new Vector3( 0.0040f, 0.002f,  0.012f));

                SkillFx.NewChevron("InwardClampArrow", jaw.transform, rubyNeon, 0.009f, 0.008f, 0.0028f);
            }
            caliperRoot.AddComponent<SkillPulse>();

            // 3. Biểu Tượng Mỏ Neo Hologram 3D Bạc-Lam lơ lửng phía trên bi cái (luôn hướng mặt về phía Camera người chơi)
            var anchorEmblem = SkillFx.BuildHolographicAnchorEmblem("HolographicBrakeAnchor", root, crimsonBrake, silverTitanium, 1.08f);
            anchorEmblem.transform.localPosition = new Vector3(0f, 0.032f, 0f);
            anchorEmblem.AddComponent<SkillFaceCameraYaw>();
        }

        private void BuildOracleSightBuffFx(Transform root)
        {
            Color emeraldNeon = new Color(0.14f, 1.0f, 0.66f, 1f);
            Color goldSolar = new Color(1.0f, 0.86f, 0.30f, 1f);
            Color cyanBright = new Color(0.18f, 0.94f, 1.0f, 1f);

            // 1. Tầng đáy: Vòng Pháp Trận Cổ Ngữ Tiên Tri (256x256) sát mặt nỉ xoay quanh chân bi cái
            var lowerRuneRoot = new GameObject("OracleLowerRuneCircle");
            lowerRuneRoot.transform.SetParent(root, false);
            lowerRuneRoot.transform.localPosition = new Vector3(0f, -0.024f, 0f);

            var lowerQuad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            lowerQuad.name = "LowerRuneQuad";
            var c1 = lowerQuad.GetComponent<Collider>();
            if (c1 != null) Destroy(c1);
            lowerQuad.transform.SetParent(lowerRuneRoot.transform, false);
            lowerQuad.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            lowerQuad.transform.localScale = new Vector3(0.128f, 0.128f, 1f);
            var mr1 = lowerQuad.GetComponent<MeshRenderer>();
            if (mr1 != null)
            {
                mr1.sharedMaterial = SkillFx.GetOracleRuneCircleMaterial();
                mr1.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                mr1.receiveShadows = false;
            }
            SkillFx.NewCircle("OuterEmeraldHalo", lowerRuneRoot.transform, emeraldNeon, 0.059f, 0.0038f, 44);
            SkillFx.NewCircle("InnerGoldHalo", lowerRuneRoot.transform, goldSolar, 0.044f, 0.0030f, 36);
            lowerRuneRoot.AddComponent<SkillSpin>().degreesPerSecond = 46f;

            // 2. Tầng giữa: Vòng Pháp Trận Cổ Ngữ thứ 2 lơ lửng ngang trên thân bi (+1.6cm) xoay ngược chiều
            var upperRuneRoot = new GameObject("OracleUpperRuneCircle");
            upperRuneRoot.transform.SetParent(root, false);
            upperRuneRoot.transform.localPosition = new Vector3(0f, 0.016f, 0f);

            var upperQuad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            upperQuad.name = "UpperRuneQuad";
            var c2 = upperQuad.GetComponent<Collider>();
            if (c2 != null) Destroy(c2);
            upperQuad.transform.SetParent(upperRuneRoot.transform, false);
            upperQuad.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            upperQuad.transform.localScale = new Vector3(0.096f, 0.096f, 1f);
            var mr2 = upperQuad.GetComponent<MeshRenderer>();
            if (mr2 != null)
            {
                mr2.sharedMaterial = SkillFx.GetOracleRuneCircleMaterial();
                mr2.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                mr2.receiveShadows = false;
            }
            SkillFx.NewCircle("UpperGoldRim", upperRuneRoot.transform, goldSolar, 0.043f, 0.0028f, 36);
            upperRuneRoot.AddComponent<SkillSpin>().degreesPerSecond = -64f;

            // 3. Sáu tia sáng thần nhãn dựng đứng nối từ vòng đáy lên vòng trên
            var beamRoot = new GameObject("OracleVerticalBeams");
            beamRoot.transform.SetParent(root, false);
            for (int i = 0; i < 6; i++)
            {
                float a = i * (Mathf.PI * 2f / 6f);
                var bLine = SkillFx.NewLine("OraclePillar_" + i, beamRoot.transform, (i % 2 == 0) ? emeraldNeon : goldSolar, 0.0026f, false, 2);
                bLine.alignment = LineAlignment.View;
                bLine.startWidth = 0.0032f;
                bLine.endWidth = 0.0012f;
                bLine.SetPosition(0, new Vector3(Mathf.Cos(a) * 0.048f, -0.022f, Mathf.Sin(a) * 0.048f));
                bLine.SetPosition(1, new Vector3(Mathf.Cos(a) * 0.040f,  0.032f, Mathf.Sin(a) * 0.040f));
            }

            // 4. Con Mắt Thần Horus 3D (Eye of Horus Hologram) Vàng Kim - Ngọc Bích lơ lửng trên đỉnh bi cái
            var eyeEmblem = SkillFx.BuildHolographicOracleEye("HolographicEyeOfHorus", root, 1.15f);
            eyeEmblem.transform.localPosition = new Vector3(0f, 0.025f, 0f);
            eyeEmblem.AddComponent<SkillFaceCameraYaw>();
        }

        private readonly List<GameObject> magnetRings = new List<GameObject>();

        private void ClearArmedBuff(bool immediateRestore)
        {
            if (armedBuff == SkillId.PhantomCue) BeginPhantomRestore(immediateRestore);
            if (armedBuff == SkillId.OracleSight) SkillAudio.StopOracleSightLoop(immediateRestore);
            if (armedBuff == SkillId.MagneticPocket) SkillAudio.StopMagneticPocketPullSound(immediateRestore);
            armedBuff = SkillId.None;
            armedOwner = -1;
            shotInFlight = false;
            firstContactHandled = false;
            anchorManualUsed = false;
            ShotExecutor.SkillImpulseMultiplier = 1f;
            BallController.SkillCueRollingScale = 1f;
            UI.AimGuide.OracleActive = false;
            UI.AimGuide.OracleOverheadActive = false;
            UI.AimGuide.OverdriveActive = false;
            UI.AimGuide.MagneticAnchorActive = false;
            UI.AimGuide.ShockwaveNovaActive = false;
            UI.AimGuide.PhantomCueActive = false;
            if (buffFxRoot != null) Destroy(buffFxRoot);
            buffFxRoot = null;
            foreach (var r in magnetRings) if (r != null) Destroy(r);
            magnetRings.Clear();
            var cue = ballManager != null ? ballManager.CueBall : null;
            if (cue != null)
            {
                var trail = cue.GetComponent<TrailRenderer>();
                if (trail != null) trail.emitting = false;
            }
        }

        /// <summary>
        /// Kiểm tra xem cơ thủ (owner) đã ăn sạch 7 viên bi thuộc nhóm của mình và hiện đang nhắm tới Bi Số 8 (Bi Đen) hay chưa.
        /// </summary>
        private bool IsOwnerTargetingEightBall(int owner)
        {
            if (msm == null || msm.State == null || msm.State.tableOpen || ballManager == null) return false;
            PlayerGroup own = owner == 0 ? msm.State.playerAGroup : msm.State.playerBGroup;
            if (own == PlayerGroup.EightBall) return true;
            if (own != PlayerGroup.Solids && own != PlayerGroup.Stripes) return false;

            int start = (own == PlayerGroup.Solids) ? 1 : 9;
            int end = (own == PlayerGroup.Solids) ? 7 : 15;
            for (int i = start; i <= end; i++)
            {
                var b = ballManager.GetBall(i);
                if (b != null && !b.IsPocketed && b.gameObject.activeInHierarchy)
                {
                    return false; // Vẫn còn bi mục tiêu nhóm mình trên bàn
                }
            }
            return true; // Đã dọn sạch 7 bi nhóm mình -> Mục tiêu hiện tại chính là Bi Số 8 (Bi Đen)!
        }

        private bool IsOpponentGroupBallForOwner(int owner, BallController b)
        {
            if (b == null || b.IsCueBall) return false;
            if (b.IsEightBall)
            {
                // Nếu cơ thủ đã ăn hết bi mục tiêu nhóm mình (chỉ còn Bi Đen là mục tiêu kết liễu),
                // TUYỆT ĐỐI KHÔNG làm mờ/xuyên qua Bi Đen để cơ thủ có thể ngắm và bắn trúng Bi Đen!
                return !IsOwnerTargetingEightBall(owner);
            }
            if (msm == null || msm.State == null || msm.State.tableOpen) return false;
            PlayerGroup own = owner == 0 ? msm.State.playerAGroup : msm.State.playerBGroup;
            if (own == PlayerGroup.Solids) return b.IsStripe;
            if (own == PlayerGroup.Stripes) return b.IsSolid;
            if (own == PlayerGroup.EightBall) return !b.IsEightBall;
            return false;
        }

        private void ApplyPhantomIgnores(int owner)
        {
            var cue = ballManager != null ? ballManager.CueBall : null;
            if (cue == null || cue.SphereCollider == null) return;
            foreach (var b in ballManager.AllBalls)
            {
                if (b == null || b == cue || b.SphereCollider == null) continue;
                // TUYỆT ĐỐI bỏ qua các viên bi đã rơi xuống lỗ hoặc đang inactive để không bao giờ sinh hiệu ứng khói ở các lỗ!
                if (b.IsPocketed || !b.gameObject.activeInHierarchy) continue;
                bool ignore = IsOpponentGroupBallForOwner(owner, b);
                if (!ignore) continue;
                UnityEngine.Physics.IgnoreCollision(cue.SphereCollider, b.SphereCollider, true);
                SetBallPhantomVisual(b, true);
                phantomIgnored.Add(b);
            }
        }

        private void EnsurePhantomMaterial(Material referenceMat)
        {
            if (phantomBallMat == null)
            {
                var resMat = Resources.Load<Material>("Skills/PhantomBall");
                if (resMat != null)
                {
                    phantomBallMat = new Material(resMat);
                }
                else if (referenceMat != null)
                {
                    phantomBallMat = new Material(referenceMat);
                    phantomBallMat.SetFloat("_SurfaceType", 1f);
                    phantomBallMat.SetFloat("_BlendMode", 0f);
                    phantomBallMat.SetFloat("_SrcBlend", 1f);
                    phantomBallMat.SetFloat("_DstBlend", 10f);
                    phantomBallMat.SetFloat("_ZWrite", 0f);
                    phantomBallMat.SetFloat("_TransparentZWrite", 0f);
                    phantomBallMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                    phantomBallMat.EnableKeyword("_ENABLE_FOG_ON_TRANSPARENT");
                    phantomBallMat.SetOverrideTag("RenderType", "Transparent");
                    phantomBallMat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
                }
            }
            if (phantomBallMat != null && referenceMat != null)
            {
                if (referenceMat.HasProperty("_BaseColorMap") && phantomBallMat.HasProperty("_BaseColorMap"))
                    phantomBallMat.SetTexture("_BaseColorMap", referenceMat.GetTexture("_BaseColorMap"));
                if (referenceMat.HasProperty("_MainTex") && phantomBallMat.HasProperty("_MainTex"))
                    phantomBallMat.SetTexture("_MainTex", referenceMat.GetTexture("_MainTex"));
            }
            if (phantomPropBlock == null)
            {
                phantomPropBlock = new MaterialPropertyBlock();
                // Làm bi đối phương trong suốt như thủy tinh linh hồn (alpha ~0.42) vẫn nhìn rõ số bi ở tâm như Panel 1 (#9, #11)
                Color phantomTint = new Color(0.54f, 0.78f, 0.84f, 0.42f);
                phantomPropBlock.SetColor("_BaseColor", phantomTint);
                phantomPropBlock.SetColor("_Color", phantomTint);
            }
        }

        private void SetBallPhantomVisual(BallController b, bool phantom)
        {
            if (b == null) return;
            var mr = b.GetComponent<MeshRenderer>();
            if (mr == null) mr = b.GetComponentInChildren<MeshRenderer>();
            if (mr == null) return;

            if (phantom)
            {
                if (!phantomOrigMats.ContainsKey(b))
                {
                    phantomOrigMats[b] = mr.sharedMaterial;
                    phantomOrigShadows[b] = mr.shadowCastingMode;
                }
                EnsurePhantomMaterial(phantomOrigMats[b]);
                if (phantomBallMat != null)
                {
                    mr.sharedMaterial = phantomBallMat;
                }
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                if (phantomPropBlock != null)
                {
                    mr.SetPropertyBlock(phantomPropBlock);
                }
                if (!b.IsPocketed && b.gameObject.activeInHierarchy)
                {
                    float clothY = table != null ? table.ClothSurfaceY : ballY - 0.0286f;
                    SkillPhantomBallWraithAura.Attach(b, clothY);
                }
            }
            else
            {
                SkillPhantomBallWraithAura.Detach(b);
                if (phantomOrigMats.TryGetValue(b, out Material origMat) && origMat != null)
                {
                    mr.sharedMaterial = origMat;
                }
                if (phantomOrigShadows.TryGetValue(b, out var origShadow))
                {
                    mr.shadowCastingMode = origShadow;
                }
                mr.SetPropertyBlock(null);
                phantomOrigMats.Remove(b);
                phantomOrigShadows.Remove(b);
            }
        }

        private bool ShouldCueIgnoreBall(BallController b)
        {
            return armedBuff == SkillId.PhantomCue && phantomIgnored.Contains(b);
        }

        private void BeginPhantomRestore(bool immediate)
        {
            var cue = ballManager != null ? ballManager.CueBall : null;
            foreach (var b in phantomIgnored)
            {
                if (b == null) continue;
                if (immediate || cue == null) RestorePair(cue, b);
                else phantomPendingRestore.Add(b);
            }
            phantomIgnored.Clear();
            if (immediate && phantomPendingRestore.Count > 0)
            {
                foreach (var b in phantomPendingRestore)
                {
                    if (b != null) RestorePair(cue, b);
                }
                phantomPendingRestore.Clear();
            }
        }

        private void RestorePair(BallController cue, BallController b)
        {
            if (b != null) SetBallPhantomVisual(b, false);
            if (cue == null || b == null || cue.SphereCollider == null || b.SphereCollider == null) return;
            UnityEngine.Physics.IgnoreCollision(cue.SphereCollider, b.SphereCollider, false);
        }

        private void RestorePhantomPairsWhenSeparated()
        {
            if (phantomPendingRestore.Count == 0) return;
            var cue = ballManager != null ? ballManager.CueBall : null;
            float minSep = (ballManager != null && ballManager.PhysicsConfig != null ? ballManager.PhysicsConfig.BallRadius : 0.02855f) * 2f + 0.002f;
            for (int i = phantomPendingRestore.Count - 1; i >= 0; i--)
            {
                var b = phantomPendingRestore[i];
                if (b == null || cue == null) { phantomPendingRestore.RemoveAt(i); continue; }
                Vector3 d = b.transform.position - cue.transform.position; d.y = 0f;
                if (b.IsPocketed || cue.IsPocketed || d.magnitude > minSep)
                {
                    RestorePair(cue, b);
                    phantomPendingRestore.RemoveAt(i);
                }
            }
        }

        private void HandleCueCollision(BallController cue, Collision collision)
        {
            if (!shotInFlight || firstContactHandled || collision == null) return;
            if (armedBuff != SkillId.MagneticAnchor && armedBuff != SkillId.ShockwaveNova && armedBuff != SkillId.Overdrive) return;
            // Cơ chế mới: Phanh Từ Trường không tự phanh khi chạm bi đầu, chờ người chơi bấm [F] lần 2
            if (armedBuff == SkillId.MagneticAnchor && AnchorManualBrakeMode) return;
            var other = collision.gameObject.GetComponent<BallController>();
            if (other == null || other.IsCueBall) return;
            firstContactHandled = true;
            StartCoroutine(ApplyFirstContactEffectAfterPhysics(armedBuff, other));
        }

        private IEnumerator ApplyFirstContactEffectAfterPhysics(SkillId buff, BallController struck)
        {
            yield return new WaitForFixedUpdate();
            var cue = ballManager != null ? ballManager.CueBall : null;
            if (cue == null) yield break;

            if (buff == SkillId.Overdrive)
            {
                Vector3 impactDir = Vector3.forward;
                if (struck != null)
                {
                    Vector3 d = struck.transform.position - cue.transform.position;
                    d.y = 0f;
                    if (d.sqrMagnitude > 0.0001f) impactDir = d.normalized;

                    // Truyền động năng Siêu Thanh (+52% tốc độ phóng) sang viên bi mục tiêu đầu tiên
                    // kèm giảm 75% ma sát lăn trên mặt nỉ (SkillRollingFrictionScale = 0.25f) và +40% động lượng xuyên phá
                    if (struck.Rigidbody != null && !struck.Rigidbody.isKinematic && !struck.IsPocketed)
                    {
                        struck.SkillRollingFrictionScale = 0.25f;
                        Vector3 sv = struck.Rigidbody.velocity;
                        sv.y = 0f;
                        float spd = sv.magnitude;
                        if (spd < 0.25f) sv = impactDir * 2.85f;
                        else sv = sv.normalized * Mathf.Min(spd * 1.52f, 9.2f);
                        struck.Rigidbody.velocity = sv;
                        float r = ballManager != null && ballManager.PhysicsConfig != null ? ballManager.PhysicsConfig.BallRadius : 0.02855f;
                        struck.Rigidbody.angularVelocity = Vector3.Cross(Vector3.up, sv) / Mathf.Max(0.01f, r);
                        struck.SyncPreStepState();
                        SkillSupersonicBallBoost.Attach(struck);
                    }
                }
                SpawnOverdriveSonicBoomFx(cue.transform.position, impactDir);
                SkillAudio.PlayOverdriveSonicBoom();
            }
            else if (buff == SkillId.MagneticAnchor)
            {
                StopCueBall(cue);
            }
            else if (buff == SkillId.ShockwaveNova && ballManager.AllBalls != null)
            {
                Vector3 center = cue.transform.position;
                float rBall = ballManager != null && ballManager.PhysicsConfig != null ? ballManager.PhysicsConfig.BallRadius : 0.02855f;

                // Tăng thêm +28% xung lực cho chính viên bi bị chạm trực tiếp để phá cụm mạnh mẽ
                if (struck != null && !struck.IsPocketed && struck.Rigidbody != null && !struck.Rigidbody.isKinematic)
                {
                    Vector3 sv = struck.Rigidbody.velocity;
                    sv.y = 0f;
                    Vector3 radialStruck = struck.transform.position - center;
                    radialStruck.y = 0f;
                    Vector3 pushDir = radialStruck.sqrMagnitude > 0.0001f ? radialStruck.normalized : Vector3.forward;
                    sv = sv * 1.28f + pushDir * 1.15f;
                    if (sv.magnitude > 8.2f) sv = sv.normalized * 8.2f;
                    struck.Rigidbody.velocity = sv;
                    struck.Rigidbody.angularVelocity = Vector3.Cross(Vector3.up, sv) / Mathf.Max(0.01f, rBall);
                    struck.SyncPreStepState();
                    SkillBlastedBallTrail.Attach(struck.transform, new Color(1f, 0.45f, 0.04f, 1f));
                }

                // Sóng xung kích bán kính 38cm (NovaRadius = 0.38m) hất văng mạnh mọi bi xung quanh (1.45 -> 4.65 m/s)
                var blastedPositions = new List<Vector3>(8);
                if (struck != null) blastedPositions.Add(struck.transform.position);
                foreach (var b in ballManager.AllBalls)
                {
                    if (b == null || b == cue || b == struck || b.IsPocketed || b.Rigidbody == null || b.Rigidbody.isKinematic) continue;
                    Vector3 d = b.transform.position - center; d.y = 0f;
                    float dist = d.magnitude;
                    if (dist > NovaRadius || dist < 0.001f) continue;
                    float norm = Mathf.Clamp01(1f - dist / NovaRadius);
                    float dv = 1.45f + 3.20f * Mathf.Pow(norm, 0.72f);
                    Vector3 radialDir = d / dist;
                    Vector3 v = b.Rigidbody.velocity + radialDir * dv;
                    v.y = 0f;
                    if (v.magnitude > 8.2f) v = v.normalized * 8.2f;
                    b.Rigidbody.velocity = v;
                    b.Rigidbody.angularVelocity = Vector3.Cross(Vector3.up, v) / Mathf.Max(0.01f, rBall);
                    b.SyncPreStepState();
                    SkillBlastedBallTrail.Attach(b.transform, new Color(0.0f, 0.86f, 1.0f, 1f));
                    blastedPositions.Add(b.transform.position);
                }
                SpawnShockwaveNovaBlastFx(center, blastedPositions);
                SkillAudio.PlayShockwaveNovaBlast();
            }
        }

        private void StopCueBall(BallController cue)
        {
            if (cue == null || cue.Rigidbody == null || cue.Rigidbody.isKinematic) return;
            cue.Rigidbody.velocity = Vector3.zero;
            cue.Rigidbody.angularVelocity = Vector3.zero;
            cue.SyncPreStepState();
            SpawnMagneticClampFx(cue.transform.position);
            SkillAudio.PlayMagneticBrakeClamp();
        }

        private void ManualAnchorStopLocal()
        {
            var cue = ballManager != null ? ballManager.CueBall : null;
            if (!AnchorManualBrakeMode)
            {
                // ---- Cơ chế cũ (đường lui) ----
                if (firstContactHandled) return;
                firstContactHandled = true;
                StopCueBall(cue);
                RaiseToOthers(NetworkConstants.EVENT_SKILL_MANUAL_STOP, localIdx);
                return;
            }

            // ---- Cơ chế mới: bấm [F] lần 2 bất kỳ lúc nào khi bi cái đang lăn ----
            if (anchorManualUsed || cue == null || cue.IsPocketed) return;
            anchorManualUsed = true;
            Vector3 stopPos = cue.Rigidbody != null ? cue.Rigidbody.position : cue.transform.position;
            StopCueBall(cue);
            if (netMgr != null) netMgr.NotifyCueBallManualStop(stopPos);
            RaiseToOthers(NetworkConstants.EVENT_SKILL_MANUAL_STOP, new float[] { localIdx, stopPos.x, stopPos.y, stopPos.z });
        }

        private void ApplyRemoteManualAnchorStop(Vector3 stopPos)
        {
            var cue = ballManager != null ? ballManager.CueBall : null;
            if (cue == null || cue.IsPocketed) return;
            anchorManualUsed = true;
            if (cue.Rigidbody != null && !cue.Rigidbody.isKinematic)
            {
                cue.Rigidbody.position = stopPos;
            }
            cue.transform.position = stopPos;
            StopCueBall(cue);
            if (netMgr != null) netMgr.NotifyCueBallManualStop(stopPos);
        }

        // ---------------- Khiên Miễn Phạt (chỉ chạy trên máy quyết định luật, đồng bộ hiệu ứng sang Client) ----------------

        private ShotResult FilterShotResult(ShotResult result)
        {
            if (result == null || armedBuff != SkillId.AegisShield || !shotInFlight) return result;
            if (!result.HasFoul || result.rackEnded || result.foul == FoulType.ShotClockExpired) return result;

            var cue = ballManager != null ? ballManager.CueBall : null;
            Vector3 effectPos = aegisCuePos;
            if (cue != null)
            {
                if (cue.IsPocketed || result.cueBallScratch)
                {
                    cue.ResetTo(aegisCuePos, Quaternion.identity);
                    effectPos = aegisCuePos;
                }
                else
                {
                    effectPos = cue.transform.position;
                }
            }
            Debug.Log($"[Skills] Khiên Miễn Phạt hóa giải lỗi {result.foul}: không cấp Ball-in-Hand cho đối thủ.");
            result.foul = FoulType.None;
            result.cueBallScratch = false;
            result.calledShotMade = false;

            int rescueOwner = armedOwner >= 0 ? armedOwner : localIdx;
            TriggerAegisMiracleRescue(rescueOwner, effectPos);
            RaiseToOthers(NetworkConstants.EVENT_SKILL_AEGIS_RESCUE, new float[] { rescueOwner, effectPos.x, effectPos.y, effectPos.z });
            return result;
        }

        private void TriggerAegisMiracleRescue(int owner, Vector3 rescuePos)
        {
            SpawnAegisMiracleRescueFx(rescuePos);
            SkillAudio.PlayAegisMiracleRescue();
            SkillHudUI.TriggerAegisCardShatter(owner);
            SkillHudUI.ShowToast(SkillLocalization.Get("toast_aegis_title") + " — " + SkillLocalization.Get("toast_aegis_sub"));
        }

        // ---------------- Hiệu ứng 3D chuyên biệt cho từng chiêu Buff ----------------

        private void SpawnFlash(Vector3 pos, Color c)
        {
            float clothY = table != null ? table.ClothSurfaceY : pos.y - 0.0286f;
            var go = new GameObject("SkillFlash");
            go.transform.position = new Vector3(pos.x, clothY + 0.005f, pos.z);
            SkillFx.NewCircle("Ring", go.transform, c, 0.05f, 0.006f);
            go.AddComponent<SkillExpandFade>().maxScale = 2.4f;
        }

        private void SpawnOverdriveLaunchMachCone(Vector3 pos, Vector3 shotDir)
        {
            float clothY = table != null ? table.ClothSurfaceY : pos.y - 0.0286f;
            float ballRadius = (ballManager != null && ballManager.PhysicsConfig != null) ? ballManager.PhysicsConfig.BallRadius : 0.02855f;
            Vector3 dir = new Vector3(shotDir.x, 0f, shotDir.z);
            if (dir.sqrMagnitude < 0.0001f) dir = Vector3.forward;
            dir.Normalize();

            // 1. Hai Vòng Nón Xung Kích Phá Âm Thanh (2 Upright Sonic Boom Mach Rings + Khói Ngưng Tụ — khớp 100% ảnh mẫu Phiên Bản 1)
            var root = new GameObject("OverdriveLaunchMachCone");
            root.transform.position = new Vector3(pos.x, clothY + ballRadius, pos.z);
            root.transform.rotation = Quaternion.LookRotation(dir, Vector3.up);

            Color whiteHot = new Color(1.00f, 0.99f, 0.92f, 1f);
            Color goldCore = new Color(1.00f, 0.85f, 0.28f, 1f);
            Color orangeFire = new Color(1.00f, 0.45f, 0.05f, 1f);

            // Vòng Nón Âm Thanh 1 (phía trước bi cái)
            var mach1Glow = SkillFx.NewCircle("MachRingFrontGlow", root.transform, orangeFire, 0.048f, 0.0068f, 44);
            mach1Glow.transform.localRotation = Quaternion.identity;
            mach1Glow.transform.localPosition = new Vector3(0f, 0f, 0.024f);
            var mach1Core = SkillFx.NewCircle("MachRingFrontCore", root.transform, whiteHot, 0.048f, 0.0028f, 44);
            mach1Core.transform.localRotation = Quaternion.identity;
            mach1Core.transform.localPosition = new Vector3(0f, 0f, 0.024f);

            // Vòng Nón Âm Thanh 2 (lớn hơn phía sau vòng 1)
            var mach2Glow = SkillFx.NewCircle("MachRingRearGlow", root.transform, goldCore, 0.064f, 0.0062f, 48);
            mach2Glow.transform.localRotation = Quaternion.identity;
            mach2Glow.transform.localPosition = new Vector3(0f, 0f, -0.012f);
            var mach2Core = SkillFx.NewCircle("MachRingRearCore", root.transform, whiteHot, 0.064f, 0.0024f, 48);
            mach2Core.transform.localRotation = Quaternion.identity;
            mach2Core.transform.localPosition = new Vector3(0f, 0f, -0.012f);

            // Đám sương trắng ngưng tụ (Vapor Condensation Cloud) bao quanh 2 vòng nón âm thanh
            for (int v = 0; v < 2; v++)
            {
                var vaporQuad = GameObject.CreatePrimitive(PrimitiveType.Quad);
                vaporQuad.name = "SonicVaporMist_" + v;
                var vCol = vaporQuad.GetComponent<Collider>();
                if (vCol != null) Destroy(vCol);
                vaporQuad.transform.SetParent(root.transform, false);
                vaporQuad.transform.localPosition = new Vector3(0f, 0f, v == 0 ? 0.022f : -0.012f);
                vaporQuad.transform.localRotation = Quaternion.identity;
                float vs = v == 0 ? 0.125f : 0.155f;
                vaporQuad.transform.localScale = new Vector3(vs, vs, 1f);
                var vMr = vaporQuad.GetComponent<MeshRenderer>();
                if (vMr != null)
                {
                    vMr.sharedMaterial = SkillFx.GetSoftSmokeCloudMaterial(new Color(1.0f, 0.96f, 0.88f, 0.42f));
                    vMr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    vMr.receiveShadows = false;
                }
            }

            // Vòng sóng xung kích tròn trên mặt bàn
            var groundRing = SkillFx.NewCircle("GroundSonicBlastRing", root.transform, goldCore, 0.056f, 0.0046f, 44);
            groundRing.transform.localPosition = new Vector3(0f, -ballRadius + 0.004f, 0f);

            var fade = root.AddComponent<SkillExpandFade>();
            fade.maxScale = 2.75f;
            fade.duration = 0.48f;

            // 2. Bùng Nổ Tia Lửa Vàng-Cam Ngay Giữa Đầu Cơ Và Bi Cái Khi Bắn
            Vector3 contactPos = new Vector3(pos.x, clothY + ballRadius, pos.z) - dir * (ballRadius * 1.02f);
            var sparkGo = new GameObject("OverdriveCueTipContactSparks");
            sparkGo.transform.position = contactPos;
            sparkGo.transform.rotation = Quaternion.LookRotation(dir, Vector3.up);
            var sparkComp = sparkGo.AddComponent<SkillOverdriveCueImpactSparks>();
            sparkComp.Init(dir, clothY, ballRadius);
        }

        private void SpawnOverdriveSonicBoomFx(Vector3 pos, Vector3 impactDir)
        {
            float clothY = table != null ? table.ClothSurfaceY : pos.y - 0.0286f;
            Vector3 dir = new Vector3(impactDir.x, 0f, impactDir.z);
            if (dir.sqrMagnitude < 0.0001f) dir = Vector3.forward;
            dir.Normalize();

            var root = new GameObject("OverdriveSonicBoomImpact");
            root.transform.position = new Vector3(pos.x, clothY + 0.028f, pos.z);
            root.transform.rotation = Quaternion.LookRotation(dir, Vector3.up);

            Color whiteHot = new Color(1.00f, 0.99f, 0.92f, 1f);
            Color goldFlame = new Color(1.00f, 0.85f, 0.28f, 1f);
            Color orangeFire = new Color(1.00f, 0.45f, 0.05f, 1f);

            // 1. Hai Vòng Nón Phá Bức Tường Âm Thanh Vàng-Trắng (Vertical Mach Shockwave Rings) dựng đứng tại điểm va chạm
            var coneAGlow = SkillFx.NewCircle("SonicMachConeAGlow", root.transform, orangeFire, 0.056f, 0.0075f, 44);
            coneAGlow.transform.localRotation = Quaternion.identity;
            var coneACore = SkillFx.NewCircle("SonicMachConeACore", root.transform, whiteHot, 0.056f, 0.0030f, 44);
            coneACore.transform.localRotation = Quaternion.identity;

            var coneBGlow = SkillFx.NewCircle("SonicMachConeBGlow", root.transform, goldFlame, 0.078f, 0.0062f, 48);
            coneBGlow.transform.localRotation = Quaternion.identity;
            coneBGlow.transform.localPosition = new Vector3(0f, 0f, -0.022f);
            var coneBCore = SkillFx.NewCircle("SonicMachConeBCore", root.transform, whiteHot, 0.078f, 0.0025f, 48);
            coneBCore.transform.localRotation = Quaternion.identity;
            coneBCore.transform.localPosition = new Vector3(0f, 0f, -0.022f);

            // 2. Chớp nổ sao 10 cánh Siêu Thanh + Vòng sóng lửa Vàng-Cam lan tỏa trên mặt bàn
            var ground = new GameObject("SonicGroundBurst");
            ground.transform.SetParent(root.transform, false);
            ground.transform.localPosition = new Vector3(0f, -0.022f, 0f);
            SkillFx.NewStarBurst("SonicStar10", ground.transform, whiteHot, 0.098f, 0.038f, 10, 0.0045f);
            SkillFx.NewCircle("SonicShockRingOuter", ground.transform, orangeFire, 0.082f, 0.0065f, 48);
            SkillFx.NewCircle("SonicShockRingInner", ground.transform, goldFlame, 0.064f, 0.0042f, 44);

            var fade = root.AddComponent<SkillExpandFade>();
            fade.maxScale = 3.2f;
            fade.duration = 0.56f;
        }

        private void SpawnShockwaveNovaBlastFx(Vector3 pos, List<Vector3> blastedPositions = null)
        {
            float clothY = table != null ? table.ClothSurfaceY : pos.y - 0.0286f;
            var go = new GameObject("SkillShockwaveNovaBlast3D");
            go.transform.position = new Vector3(pos.x, clothY + 0.0045f, pos.z);
            var burst = go.AddComponent<SkillNovaEmpBurst>();
            burst.Init(NovaRadius, blastedPositions);
        }

        private void SpawnMagneticClampFx(Vector3 pos)
        {
            float clothY = table != null ? table.ClothSurfaceY : pos.y - 0.0286f;
            var go = new GameObject("SkillMagneticClamp3D");
            go.transform.position = new Vector3(pos.x, clothY + 0.005f, pos.z);
            go.AddComponent<SkillMagneticClampAnim>();
        }

        private void SpawnAegisMiracleRescueFx(Vector3 pos)
        {
            float clothY = table != null ? table.ClothSurfaceY : pos.y - 0.0286f;
            var go = new GameObject("SkillAegisMiracleRescue3D");
            go.transform.position = new Vector3(pos.x, clothY + 0.005f, pos.z);
            go.AddComponent<SkillAegisRescueAnim>();
        }

        // =====================================================================
        // Đặt chiêu bằng chuột
        // =====================================================================

        private void BeginPlacement(SkillId id, int mode)
        {
            CancelPlacement();
            placementActive = true;
            placementSkill = id;
            placementMode = mode;
            placementTimer = 0f;
            placementAngle = 0f;
            hoveredPocket = -1;
            swapFirstBall = -1;
            SkillUiKit.CursorRequests++;

            if (turnManager != null) turnManager.StopShotTimer();
            RaiseToOthers(NetworkConstants.EVENT_SKILL_PLACEMENT_START, new int[] { localIdx, (int)id, mode });

            // Hiển thị ngay hiệu ứng Thẻ Bài Xoay 3D giữa màn hình ngay khi vừa ấn phím [F]
            SkillHudUI.ShowActivationBanner(localIdx, id, true);

            switch (id)
            {
                case SkillId.IceWall:
                    placementGhost = BuildIceWallObject(Vector3.zero, 0f, true);
                    PlacementHint = SkillLocalization.Get("hint_ice_wall");
                    break;
                case SkillId.PocketSeal:
                    placementGhost = BuildPocketSealObject(0, true);
                    PlacementHint = SkillLocalization.Get("hint_pocket_seal");
                    break;
                case SkillId.GravityWell:
                    placementGhost = BuildGravityWellObject(Vector3.zero, true);
                    PlacementHint = SkillLocalization.Get("hint_gravity");
                    break;
                case SkillId.QuantumSwap:
                {
                    // Chuyển sang góc nhìn toàn bàn (OpponentCamera) để người chơi thấy rõ toàn bộ bi trên bàn không bị che khuất
                    if (cameraDirector != null)
                    {
                        cameraDirector.SwitchToOpponentCamera();
                    }
                    Color cyberCyan = new Color(0.00f, 1.00f, 0.82f, 1f);
                    Color cyberViolet = new Color(0.74f, 0.32f, 1.00f, 1f);
                    placementGhost = BuildQuantumTargetMarker("SwapHoverGhost", cyberViolet, cyberCyan);
                    PlacementHint = SkillLocalization.Get("hint_swap_first");
                    break;
                }
            }
            OnStateChanged?.Invoke();
        }

        private void CancelPlacement(bool notifyRemoteCancel = false)
        {
            if (!placementActive) return;
            int prevMode = placementMode;
            placementActive = false;
            placementTimer = 0f;
            lastPlacementExitFrame = Time.frameCount;
            SkillUiKit.CursorRequests = Mathf.Max(0, SkillUiKit.CursorRequests - 1);
            if (placementGhost != null) Destroy(placementGhost);
            placementGhost = null;
            if (swapFirstMarker != null) Destroy(swapFirstMarker);
            swapFirstMarker = null;
            if (swapTetherLine != null) Destroy(swapTetherLine.gameObject);
            swapTetherLine = null;
            if (swapCyberConduit != null) Destroy(swapCyberConduit.gameObject);
            swapCyberConduit = null;
            PlacementHint = "";
            if (notifyRemoteCancel)
            {
                RaiseToOthers(NetworkConstants.EVENT_SKILL_TRAP_SKIP, new[] { localIdx });
                if (prevMode == 0 && !trapPhaseActive)
                {
                    RestoreActiveTurnAfterSkillWait();
                }
            }
            OnStateChanged?.Invoke();
        }

        private void HandlePlacementTimeoutLocal()
        {
            if (!placementActive) return;
            SkillId timedOutSkill = placementSkill;
            int mode = placementMode;
            RaiseToOthers(NetworkConstants.EVENT_SKILL_PLACEMENT_TIMEOUT, new int[] { localIdx, (int)timedOutSkill, mode });
            ApplyPlacementTimeout(localIdx, timedOutSkill, mode);
        }

        private void ApplyPlacementTimeout(int owner, SkillId id, int mode)
        {
            if (owner < 0 || owner > 1) return;
            var def = SkillDefinitions.Get(id);

            CancelPlacement(false);
            EndRemotePlacement(false);

            // Kỹ năng mất hiệu lực và chuyển sang trạng thái chờ hồi chiêu
            var p = players[owner];
            p.Skill = id;
            p.TrapActive = false;
            p.Cooldown = def != null ? Mathf.Max(1, def.CooldownTurns) : 2;

            string skillName = def != null ? def.Name : id.ToString();
            bool isSelf = owner == localIdx;
            string msg = isSelf
                ? SkillLocalization.Format("hud_place_timeout_self", skillName)
                : SkillLocalization.Format("hud_place_timeout_opp", skillName);

            ShowToast(msg);
            UI.FoulPopupUI.ShowLagResult(
                SkillLocalization.Get("hud_badge_skill"),
                skillName.ToUpperInvariant() + " — 15S",
                msg,
                isSelf ? 2 : 0,
                2.8f);
            if (Audio.AudioManager.Instance != null)
            {
                Audio.AudioManager.Instance.PlayButtonClick();
            }

            // Chuyển lượt cho đối phương và đưa người bị đặt bẫy thoát khỏi chế độ người xem
            if (mode == 1 || trapPhaseActive)
            {
                if (trapPhaseActive) EndTrapPhase(true);
                else RestoreActiveTurnAfterSkillWait(true);
            }
            else
            {
                ForceSwitchTurnToOpponentAfterTimeout(owner);
            }
            OnStateChanged?.Invoke();
        }

        private void ForceSwitchTurnToOpponentAfterTimeout(int timedOutOwner)
        {
            if (msm == null || msm.State == null) return;
            int nextPlayer = 1 - Mathf.Clamp(timedOutOwner, 0, 1);

            if (msm.CurrentPlayerIndex == timedOutOwner)
            {
                msm.State.currentPlayerIndex = nextPlayer;
                msm.State.turnSequence++;
            }

            // Bỏ qua xử lý giảm cooldown lặp cho chính lượt vừa ép chuyển
            lastTurnPlayer = nextPlayer;
            var nextSkillState = players[nextPlayer];
            if (nextSkillState.Cooldown > 0 && !nextSkillState.TrapActive)
            {
                nextSkillState.Cooldown--;
            }

            if (turnManager != null)
            {
                turnManager.StopShotTimer();
                turnManager.RaiseTurnChanged(nextPlayer);
            }
            msm.SetPhase(MatchPhase.Aiming);
            RestoreActiveTurnAfterSkillWait(true);
        }

        private bool MouseOnTable(out Vector3 point)
        {
            point = Vector3.zero;
            var cam = cameraDirector != null && cameraDirector.MainCamera != null ? cameraDirector.MainCamera : UnityEngine.Camera.main;
            if (cam == null) return false;
            Ray ray = cam.ScreenPointToRay(UnityEngine.Input.mousePosition);
            Plane plane = new Plane(Vector3.up, new Vector3(0f, ballY, 0f));
            if (!plane.Raycast(ray, out float enter)) return false;
            point = ray.GetPoint(enter);
            return true;
        }

        private void UpdatePlacement()
        {
            if (UnityEngine.Input.GetMouseButtonDown(1) || UnityEngine.Input.GetKeyDown(KeyCode.Escape))
            {
                if (placementMode == 1 && trapPhaseActive)
                {
                    SkipTrapPhaseLocal();
                }
                else
                {
                    CancelPlacement(true);
                }
                return;
            }

            bool hasPoint = MouseOnTable(out Vector3 p);
            float clothY = table != null ? table.ClothSurfaceY : ballY - 0.0286f;
            float minX = TableWrapper.FootCushionX + 0.06f, maxX = TableWrapper.HeadCushionX - 0.06f;
            float maxZ = TableWrapper.CushionHalfWidth - 0.05f;

            switch (placementSkill)
            {
                case SkillId.IceWall:
                {
                    if (UnityEngine.Input.GetKey(KeyCode.Q)) placementAngle -= 120f * Time.unscaledDeltaTime;
                    if (UnityEngine.Input.GetKey(KeyCode.E)) placementAngle += 120f * Time.unscaledDeltaTime;
                    placementAngle += UnityEngine.Input.mouseScrollDelta.y * 10f;
                    if (hasPoint)
                    {
                        p.x = Mathf.Clamp(p.x, minX + 0.06f, maxX - 0.06f);
                        p.z = Mathf.Clamp(p.z, -maxZ + 0.02f, maxZ - 0.02f);
                        lastPlacementPoint = p;
                    }
                    placementValid = IsWallPlacementValid(lastPlacementPoint, placementAngle);
                    if (placementGhost != null)
                    {
                        placementGhost.transform.position = new Vector3(lastPlacementPoint.x, clothY, lastPlacementPoint.z);
                        placementGhost.transform.rotation = Quaternion.Euler(0f, placementAngle, 0f);
                        SetGhostTint(placementValid ? new Color(0.35f, 0.9f, 1f) : new Color(1f, 0.3f, 0.3f));
                    }
                    if (UnityEngine.Input.GetMouseButtonDown(0) && hasPoint && placementValid)
                    {
                        Vector3 c = lastPlacementPoint;
                        float a = placementAngle;
                        int mode = placementMode;
                        CancelPlacement();
                        SendAndApply(SkillId.IceWall, mode, c.x, c.z, a);
                    }
                    break;
                }
                case SkillId.GravityWell:
                {
                    if (hasPoint)
                    {
                        p.x = Mathf.Clamp(p.x, minX, maxX);
                        p.z = Mathf.Clamp(p.z, -maxZ, maxZ);
                        lastPlacementPoint = p;
                    }
                    if (placementGhost != null) placementGhost.transform.position = new Vector3(lastPlacementPoint.x, clothY + 0.004f, lastPlacementPoint.z);
                    if (UnityEngine.Input.GetMouseButtonDown(0) && hasPoint)
                    {
                        Vector3 c = lastPlacementPoint;
                        int mode = placementMode;
                        CancelPlacement();
                        SendAndApply(SkillId.GravityWell, mode, c.x, c.z, 0f);
                    }
                    break;
                }
                case SkillId.PocketSeal:
                {
                    int prevPocket = hoveredPocket;
                    if (hasPoint && table != null && table.Pockets != null)
                    {
                        float best = float.MaxValue;
                        foreach (var pd in table.Pockets)
                        {
                            if (pd == null) continue;
                            Vector3 d = pd.PocketPosition - p; d.y = 0f;
                            if (d.sqrMagnitude < best) { best = d.sqrMagnitude; hoveredPocket = pd.PocketId; }
                        }
                    }
                    if (hoveredPocket >= 0 && hoveredPocket != prevPocket)
                    {
                        if (placementGhost != null) Destroy(placementGhost);
                        placementGhost = BuildPocketSealObject(hoveredPocket, true);
                    }
                    if (UnityEngine.Input.GetMouseButtonDown(0) && hoveredPocket >= 0)
                    {
                        int pid = hoveredPocket;
                        int mode = placementMode;
                        CancelPlacement();
                        SendAndApply(SkillId.PocketSeal, mode, pid, 0f, 0f);
                    }
                    break;
                }
                case SkillId.QuantumSwap:
                {
                    if (cameraDirector != null && cameraDirector.CurrentState != Game.Billiards.Camera.CameraState.OpponentView)
                    {
                        cameraDirector.SwitchToOpponentCamera();
                    }
                    BallController hovered = BallUnderMouse();
                    bool hoveredIsObjectBall = hovered != null && !hovered.IsCueBall && !hovered.IsEightBall && !hovered.IsPocketed;
                    BallController firstBall = (swapFirstBall >= 0 && ballManager != null) ? ballManager.GetBall(swapFirstBall) : null;
                    bool firstIsOpp = firstBall != null && IsOpponentGroupBallForOwner(localIdx, firstBall);
                    bool hoveredIsOpp = hoveredIsObjectBall && IsOpponentGroupBallForOwner(localIdx, hovered);

                    // Cho phép chọn BẤT KỲ bi mục tiêu nào trước (bi mình hoặc bi đối thủ đều được).
                    // Sau khi chọn Bi 1, click sang bi nhóm ngược lại sẽ thực thi hoán đổi ngay; click vào bi cùng nhóm sẽ đổi Bi 1 đang chọn!
                    bool validOpposite = swapFirstBall >= 0 && hoveredIsObjectBall && (hoveredIsOpp != firstIsOpp);
                    bool valid = hoveredIsObjectBall && (swapFirstBall < 0 || hovered.BallNumber != swapFirstBall);

                    Color cyberCyan = new Color(0.00f, 1.00f, 0.82f, 1f);
                    Color cyberViolet = new Color(0.76f, 0.30f, 1.00f, 1f);

                    if (placementGhost != null)
                    {
                        bool showGhost = hovered != null && (swapFirstBall < 0 || hovered.BallNumber != swapFirstBall);
                        placementGhost.SetActive(showGhost);
                        if (showGhost && hovered != null)
                        {
                            placementGhost.transform.position = new Vector3(hovered.transform.position.x, clothY + 0.003f, hovered.transform.position.z);
                            if (!hoveredIsObjectBall)
                            {
                                Color invalidRed = new Color(1f, 0.28f, 0.28f, 1f);
                                UpdateQuantumMarkerPalette(placementGhost, invalidRed, invalidRed);
                            }
                            else if (swapFirstBall < 0 || validOpposite)
                            {
                                Color pCol = hoveredIsOpp ? cyberViolet : cyberCyan;
                                Color aCol = hoveredIsOpp ? cyberCyan : cyberViolet;
                                UpdateQuantumMarkerPalette(placementGhost, pCol, aCol);
                            }
                            else
                            {
                                // Bi cùng nhóm với Bi 1 (click sẽ đổi Bi 1 sang bi này)
                                Color pCol = hoveredIsOpp ? cyberViolet : cyberCyan;
                                Color aCol = new Color(1f, 0.88f, 0.35f, 1f);
                                UpdateQuantumMarkerPalette(placementGhost, pCol, aCol);
                            }
                        }
                    }

                    // Nếu đã chọn Bi 1 -> vẽ Mạch Dẫn Bản Mạch Điện Tử (PCB Circuit Conduit + Luồng Voxel 3D) nối từ Bi 1 tới Bi 2 / con trỏ
                    if (swapFirstBall >= 0 && firstBall != null)
                    {
                        Vector3 startPt = firstBall.transform.position;
                        Vector3 endPt = hovered != null
                            ? hovered.transform.position
                            : (hasPoint ? new Vector3(p.x, clothY + 0.025f, p.z) : startPt);
                        if (swapCyberConduit != null)
                        {
                            swapCyberConduit.UpdateEndpoints(startPt, endPt, clothY);
                        }
                    }

                    if (UnityEngine.Input.GetMouseButtonDown(0) && valid)
                    {
                        if (swapFirstBall < 0 || !validOpposite)
                        {
                            swapFirstBall = hovered.BallNumber;
                            Color primaryCol = hoveredIsOpp ? cyberViolet : cyberCyan;
                            Color accentCol = hoveredIsOpp ? cyberCyan : cyberViolet;
                            SpawnFlash(hovered.transform.position, primaryCol);
                            if (swapFirstMarker != null) Destroy(swapFirstMarker);
                            swapFirstMarker = BuildQuantumTargetMarker("SwapLockedFirstBall", primaryCol, accentCol);
                            swapFirstMarker.transform.position = new Vector3(hovered.transform.position.x, clothY + 0.003f, hovered.transform.position.z);

                            if (swapCyberConduit != null) Destroy(swapCyberConduit.gameObject);
                            var conduitGo = new GameObject("SwapCyberMatrixConduit");
                            conduitGo.transform.SetParent(transform, false);
                            swapCyberConduit = conduitGo.AddComponent<SkillCyberMatrixConduit>();
                            swapCyberConduit.Init(primaryCol, accentCol);
                            swapCyberConduit.UpdateEndpoints(hovered.transform.position, hovered.transform.position, clothY);

                            SkillAudio.PlayQuantumSelectFirstBall();
                            PlacementHint = SkillLocalization.Format(hoveredIsOpp ? "hint_swap_second_own" : "hint_swap_second", swapFirstBall);
                            OnStateChanged?.Invoke();
                        }
                        else
                        {
                            int a = swapFirstBall, b = hovered.BallNumber;
                            CancelPlacement();
                            SendAndApply(SkillId.QuantumSwap, 0, a, b, 0f);
                        }
                    }
                    break;
                }
            }
        }

        private static void UpdateQuantumMarkerPalette(GameObject marker, Color primaryCol, Color accentCol)
        {
            if (marker == null) return;
            foreach (var tube in marker.GetComponentsInChildren<SkillCyberTechTube3D>(true))
            {
                if (tube.gameObject.name.Contains("Side"))
                    tube.SetColors(accentCol, primaryCol);
                else
                    tube.SetColors(primaryCol, accentCol);
            }
            var hexBase = marker.transform.Find("CyberHexMatrixBase");
            if (hexBase != null)
            {
                Color whiteHot = new Color(0.94f, 1.0f, 1.0f, 1f);
                foreach (var lr in hexBase.GetComponentsInChildren<LineRenderer>(true))
                {
                    string n = lr.gameObject.name;
                    Color c = primaryCol;
                    if (n.Contains("Core") || n.Contains("Tick")) c = whiteHot;
                    else if (n.Contains("Mid")) c = accentCol;
                    else if (n.Contains("Fill")) c = Color.Lerp(primaryCol, whiteHot, 0.48f);
                    lr.startColor = c;
                    lr.endColor = c;
                }
            }
        }

        private void SetGhostTint(Color c)
        {
            if (placementGhost == null) return;
            foreach (var lr in placementGhost.GetComponentsInChildren<LineRenderer>(true))
            {
                lr.startColor = c;
                lr.endColor = c;
                lr.sharedMaterial = SkillFx.UnlitMaterial(c);
            }
        }

        private BallController BallUnderMouse()
        {
            if (!MouseOnTable(out Vector3 p) || ballManager == null || ballManager.AllBalls == null) return null;
            BallController best = null;
            float bestD = 0.048f * 0.048f;
            foreach (var b in ballManager.AllBalls)
            {
                if (b == null || b.IsPocketed || !b.gameObject.activeInHierarchy) continue;
                Vector3 d = b.transform.position - p; d.y = 0f;
                if (d.sqrMagnitude < bestD) { bestD = d.sqrMagnitude; best = b; }
            }
            return best;
        }

        // =====================================================================
        // Mạng
        // =====================================================================

        public void OnEvent(EventData photonEvent)
        {
            switch (photonEvent.Code)
            {
                case NetworkConstants.EVENT_SKILL_ACTIVATE:
                {
                    if (!(photonEvent.CustomData is float[] d) || d.Length < 6) return;
                    int owner = Mathf.RoundToInt(d[0]);
                    if (owner == localIdx || owner < 0 || owner > 1) return;
                    ApplyActivation(owner, (SkillId)Mathf.RoundToInt(d[1]), Mathf.RoundToInt(d[2]), d[3], d[4], d[5]);
                    break;
                }
                case NetworkConstants.EVENT_SKILL_TRAP_SKIP:
                {
                    if (remotePlacementActive && remotePlacementOwner != localIdx)
                    {
                        EndRemotePlacement(true);
                    }
                    if (trapPhaseActive && trapPhaseOwner != localIdx)
                    {
                        EndTrapPhase(true);
                    }
                    break;
                }
                case NetworkConstants.EVENT_SKILL_PLACEMENT_START:
                {
                    if (!(photonEvent.CustomData is int[] d) || d.Length < 3) return;
                    int owner = d[0];
                    if (owner == localIdx || owner < 0 || owner > 1) return;
                    SkillId startedSkill = (SkillId)d[1];
                    BeginRemotePlacement(owner, startedSkill, d[2]);
                    // Hiển thị ngay hiệu ứng Thẻ Bài Xoay 3D trên máy đối thủ ngay khi người dùng vừa ấn phím [F]
                    SkillHudUI.ShowActivationBanner(owner, startedSkill, false);
                    break;
                }
                case NetworkConstants.EVENT_SKILL_PLACEMENT_TIMEOUT:
                {
                    if (!(photonEvent.CustomData is int[] d) || d.Length < 3) return;
                    int owner = d[0];
                    if (owner == localIdx || owner < 0 || owner > 1) return;
                    ApplyPlacementTimeout(owner, (SkillId)d[1], d[2]);
                    break;
                }
                case NetworkConstants.EVENT_SKILL_MANUAL_STOP:
                {
                    if (armedBuff != SkillId.MagneticAnchor) break;
                    if (photonEvent.CustomData is float[] sd && sd.Length >= 4)
                    {
                        // Gói mới kèm tọa độ phanh: neo bi cái đúng vị trí người bắn đã phanh
                        if (!anchorManualUsed) ApplyRemoteManualAnchorStop(new Vector3(sd[1], sd[2], sd[3]));
                    }
                    else if (!firstContactHandled)
                    {
                        firstContactHandled = true;
                        StopCueBall(ballManager != null ? ballManager.CueBall : null);
                    }
                    break;
                }
                case NetworkConstants.EVENT_SKILL_AEGIS_RESCUE:
                {
                    if (!(photonEvent.CustomData is float[] d) || d.Length < 4) return;
                    int owner = Mathf.RoundToInt(d[0]);
                    Vector3 rescuePos = new Vector3(d[1], d[2], d[3]);
                    var cue = ballManager != null ? ballManager.CueBall : null;
                    if (cue != null && cue.IsPocketed)
                    {
                        cue.ResetTo(rescuePos, Quaternion.identity);
                    }
                    TriggerAegisMiracleRescue(owner, rescuePos);
                    break;
                }
            }
        }
    }

    // ---- Thành phần hiệu ứng nhỏ ----

    public class SkillSpin : MonoBehaviour
    {
        public float degreesPerSecond = 90f;
        private void Update() { transform.Rotate(0f, degreesPerSecond * Time.deltaTime, 0f, Space.World); }
    }

    public class SkillFollow : MonoBehaviour
    {
        public Transform target;
        private void LateUpdate()
        {
            if (target == null) return;
            transform.position = target.position;
        }
    }

    public class SkillPulse : MonoBehaviour
    {
        private Vector3 baseScale;
        private void Awake() { baseScale = transform.localScale; }
        private void Update()
        {
            float s = 1f + 0.12f * Mathf.Sin(Time.time * 6f);
            transform.localScale = baseScale * s;
        }
    }

    /// <summary>Hiện ra với nhịp phóng to nhẹ khi vừa tạo bẫy.</summary>
    public class SkillSpawnPop : MonoBehaviour
    {
        private float t;
        private Vector3 baseScale;
        private void Awake() { baseScale = transform.localScale; transform.localScale = baseScale * 0.2f; }
        private void Update()
        {
            if (t >= 1f) return;
            t = Mathf.Min(1f, t + Time.deltaTime * 3.5f);
            float k = 1f + 0.18f * Mathf.Sin(t * Mathf.PI) ;
            transform.localScale = baseScale * Mathf.Lerp(0.2f, 1f, 1f - Mathf.Pow(1f - t, 3f)) * (t < 1f ? k : 1f);
        }
    }

    /// <summary>Ba vòng sóng hấp dẫn liên tục thu nhỏ từ rìa vùng hút vào Chân Trời Sự Kiện của Hố Đen.</summary>
    public class SkillBlackHolePulse : MonoBehaviour
    {
        private readonly LineRenderer[] rings = new LineRenderer[3];
        private float outerR = 0.28f;
        private float innerR = 0.06f;
        private Color colorA;
        private Color colorB;

        public void Init(float outerRadius, float innerRadius, Color cA, Color cB)
        {
            outerR = outerRadius;
            innerR = innerRadius;
            colorA = cA;
            colorB = cB;
            for (int i = 0; i < rings.Length; i++)
            {
                rings[i] = SkillFx.NewCircle("InwardWave_" + i, transform, cA, 1f, 0.0045f, 56);
            }
        }

        private void Update()
        {
            float basePhase = Time.time * 0.85f;
            for (int i = 0; i < rings.Length; i++)
            {
                var lr = rings[i];
                if (lr == null) continue;
                float u = Mathf.Repeat(basePhase + i / (float)rings.Length, 1f);
                // u = 0 ở rìa ngoài -> u = 1 thu rút mạnh vào lõi Chân Trời Sự Kiện
                float curved = u * u;
                float r = Mathf.Lerp(outerR, innerR, curved);
                lr.transform.localScale = new Vector3(r, r, 1f);
                float alpha = Mathf.Sin(u * Mathf.PI);
                Color c = Color.Lerp(colorB, colorA, u);
                c.a = alpha * 0.85f;
                lr.startColor = c;
                lr.endColor = c;
            }
        }
    }

    /// <summary>Vòng sáng lan rộng rồi tắt dần (tự hủy).</summary>
    public class SkillExpandFade : MonoBehaviour
    {
        public float maxScale = 2.5f;
        public float duration = 0.55f;
        private float t;
        private LineRenderer[] lines;
        private void Awake() { lines = GetComponentsInChildren<LineRenderer>(); }
        private void Update()
        {
            t += Time.deltaTime / duration;
            transform.localScale = Vector3.one * Mathf.Lerp(1f, maxScale, t);
            if (lines != null)
            {
                foreach (var l in lines)
                {
                    if (l == null) continue;
                    Color c = l.startColor; c.a = 1f - t;
                    l.startColor = c; l.endColor = c;
                }
            }
            if (t >= 1f) Destroy(gameObject);
        }
    }

    /// <summary>
    /// Hào quang đánh dấu sau khi Hoán Đổi Lượng Tử (2.8 giây):
    /// Giữ vòng sáng lục giác xoay dưới chân bi + kim cương lơ lửng trên đầu bi vừa hoán vị
    /// để khi camera quay về góc ngắm cơ (AimCamera), người chơi nhận diện ngay lập tức 2 bi vừa đổi chỗ.
    /// </summary>
    public class SkillQuantumAfterglow : MonoBehaviour
    {
        private Transform target;
        private float clothY;
        private float duration = 2.8f;
        private float elapsed;
        private LineRenderer[] lines;
        private Transform topBeacon;

        public static void Attach(Transform ballTransform, float surfaceY, Color primary, Color accent, float lifeSeconds = 2.8f)
        {
            if (ballTransform == null) return;
            var go = new GameObject("SkillQuantumAfterglow");
            var comp = go.AddComponent<SkillQuantumAfterglow>();
            comp.target = ballTransform;
            comp.clothY = surfaceY;
            comp.duration = lifeSeconds;

            go.transform.position = new Vector3(ballTransform.position.x, surfaceY + 0.005f, ballTransform.position.z);

            var wheel = new GameObject("AfterglowWheel");
            wheel.transform.SetParent(go.transform, false);
            var hexQuad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            hexQuad.name = "AfterglowCyberHexQuad";
            var qCol = hexQuad.GetComponent<Collider>();
            if (qCol != null) Destroy(qCol);
            hexQuad.transform.SetParent(wheel.transform, false);
            hexQuad.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            hexQuad.transform.localScale = new Vector3(0.145f, 0.145f, 1f);
            var qMr = hexQuad.GetComponent<MeshRenderer>();
            if (qMr != null)
            {
                qMr.sharedMaterial = SkillFx.GetQuantumCyberHexMatrixMaterial();
                qMr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                qMr.receiveShadows = false;
                qMr.sortingOrder = 2;
            }
            SkillFx.NewPolygon("OuterHexHalo", wheel.transform, primary, 0.056f, 0.0042f, 6, 0f);
            SkillFx.NewPolygon("HexFrame", wheel.transform, accent, 0.044f, 0.0032f, 6, 0f);
            SkillFx.NewPolygon("InnerHexHalo", wheel.transform, primary, 0.032f, 0.0028f, 6, 0f);
            wheel.AddComponent<SkillSpin>().degreesPerSecond = 65f;

            var beacon = SkillFx.CreateCyberVoxelCube("TopVoxelBeacon", go.transform, 0.014f, primary, Color.white);
            beacon.transform.localPosition = new Vector3(0f, 0.082f, 0f);
            beacon.transform.localRotation = Quaternion.Euler(35f, 45f, 0f);
            beacon.AddComponent<SkillSpin>().degreesPerSecond = -135f;
            comp.topBeacon = beacon.transform;

            comp.lines = go.GetComponentsInChildren<LineRenderer>(true);
        }

        private void LateUpdate()
        {
            if (target == null || !target.gameObject.activeInHierarchy)
            {
                Destroy(gameObject);
                return;
            }
            elapsed += Time.deltaTime;
            if (elapsed >= duration)
            {
                Destroy(gameObject);
                return;
            }

            transform.position = new Vector3(target.position.x, clothY + 0.005f, target.position.z);
            float u = Mathf.Clamp01(elapsed / duration);
            float pulse = 1f + 0.10f * Mathf.Sin(elapsed * 8.5f);
            transform.localScale = new Vector3(pulse, 1f, pulse);

            if (topBeacon != null)
            {
                topBeacon.localPosition = new Vector3(0f, 0.078f + 0.008f * Mathf.Sin(elapsed * 6f), 0f);
            }

            float fade = u < 0.72f ? 1f : Mathf.Clamp01((1f - u) / 0.28f);
            if (lines != null)
            {
                for (int i = 0; i < lines.Length; i++)
                {
                    var lr = lines[i];
                    if (lr == null) continue;
                    Color c = lr.startColor;
                    c.a = fade * (0.72f + 0.28f * Mathf.Sin(elapsed * 10f));
                    lr.startColor = c;
                    lr.endColor = c;
                }
            }
        }
    }

    /// <summary>
    /// Thước Ngắm Mũi Tên Neon Rỗng &amp; Quầng Lửa Bi Mục Tiêu (Skill #04 Cú Đánh Siêu Thanh — Phiên Bản 1: SUPERSONIC CHEVRONS):
    /// - Dọc theo đường ngắm từ Bi Cái tới Bi Mục Tiêu: Hiển thị 3 Mũi Tên Neon Rỗng Viền Kép (&gt; &gt; &gt;) tách rời nhau hoàn toàn
    ///   (od_hollow_neon_chevron.png + NewHollowChevronOutline), tuyệt đối KHÔNG có đường kẻ thẳng ở giữa và KHÔNG có khung xương cá hai bên!
    /// - Quanh Bi Mục Tiêu đang ngắm trúng: Hiển thị Vòng Lửa Khóa Mục Tiêu dưới mặt nỉ + Quầng Lửa Vàng-Cam Bốc Cao (Rising Flame Crown)
    ///   bao quanh viên bi mục tiêu giống hệt 100% ảnh mẫu Phiên Bản 1!
    /// </summary>
    public class SkillOverdriveAimChevrons : MonoBehaviour
    {
        private SkillMatchController ctrl;
        private CameraDirector camDir;

        private const int ChevronCount = 3;

        private readonly Transform[] chevronRoots = new Transform[ChevronCount];
        private readonly MeshRenderer[] chevronQuads = new MeshRenderer[ChevronCount];
        private readonly LineRenderer[] chevronOuterGlows = new LineRenderer[ChevronCount];
        private readonly LineRenderer[] chevronInnerCores = new LineRenderer[ChevronCount];

        // Cụm Quầng Lửa Bốc Cao quanh Bi Mục Tiêu (Target Ball Rising Flame Crown)
        private GameObject targetFlameRoot;
        private Transform targetVortexSpin;
        private Transform targetFlameCylinderOuter;
        private Transform targetFlameCylinderInner;
        private LineRenderer targetBaseGlowRing;
        private LineRenderer targetBaseCoreRing;

        private Color colWhiteHot;
        private Color colGoldCore;
        private Color colOrangeFire;

        public void Init(SkillMatchController controller, CameraDirector cameraDirector, Color whiteHot, Color goldFlame, Color orangeFire)
        {
            ctrl = controller;
            camDir = cameraDirector;
            colWhiteHot = whiteHot;
            colGoldCore = goldFlame;
            colOrangeFire = orangeFire;

            Material chevMat = SkillFx.GetOverdriveHollowChevronMaterial();

            // 1. Ba Mũi Tên Neon Rỗng Viền Kép (> > >) rời nhau nằm phẳng trên mặt nỉ
            for (int i = 0; i < ChevronCount; i++)
            {
                var cRoot = new GameObject("HollowNeonChevron_" + i);
                cRoot.transform.SetParent(transform, false);
                chevronRoots[i] = cRoot.transform;

                // Lớp Quad phủ Texture od_hollow_neon_chevron.png (Mũi tên neon rỗng phát sáng mềm mại)
                var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
                quad.name = "HollowChevronQuad_" + i;
                var col = quad.GetComponent<Collider>();
                if (col != null) Destroy(col);
                quad.transform.SetParent(cRoot.transform, false);
                quad.transform.localPosition = new Vector3(0f, 0.0008f, 0f);
                quad.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                quad.transform.localScale = new Vector3(0.088f, 0.084f, 1f);
                var mr = quad.GetComponent<MeshRenderer>();
                if (mr != null)
                {
                    mr.sharedMaterial = chevMat;
                    mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    mr.receiveShadows = false;
                    mr.sortingOrder = 5;
                }
                chevronQuads[i] = mr;

                // Viền ống Neon Rỗng Kép (Hollow Polygon 6 đỉnh khép kín) giúp mũi tên rỗng bên trong cực kỳ sắc nét ở mọi góc nghiêng Camera
                var glowLr = SkillFx.NewHollowChevronOutline("HollowChevronGlow_" + i, cRoot.transform, colOrangeFire, 0.032f, 0.034f, 0.0115f, 0.0052f);
                glowLr.transform.localPosition = new Vector3(0f, 0.0012f, 0f);
                glowLr.sortingOrder = 6;
                chevronOuterGlows[i] = glowLr;

                var coreLr = SkillFx.NewHollowChevronOutline("HollowChevronCore_" + i, cRoot.transform, colWhiteHot, 0.032f, 0.034f, 0.0115f, 0.0022f);
                coreLr.transform.localPosition = new Vector3(0f, 0.0018f, 0f);
                coreLr.sortingOrder = 7;
                chevronInnerCores[i] = coreLr;
            }

            // 2. Quầng Lửa Vàng-Cam Bốc Cao bao quanh Bi Mục Tiêu khi đang ngắm (Target Ball Rising Flame Crown - Phiên Bản 1)
            targetFlameRoot = new GameObject("OverdriveTargetBallFlameCrown");
            targetFlameRoot.transform.SetParent(transform, false);

            var vortexGo = new GameObject("TargetFireVortexSpin");
            vortexGo.transform.SetParent(targetFlameRoot.transform, false);
            vortexGo.transform.localPosition = new Vector3(0f, 0.0008f, 0f);
            targetVortexSpin = vortexGo.transform;

            var tQuad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            tQuad.name = "TargetFireVortexQuad";
            var tCol = tQuad.GetComponent<Collider>();
            if (tCol != null) Destroy(tCol);
            tQuad.transform.SetParent(targetVortexSpin, false);
            tQuad.transform.localPosition = Vector3.zero;
            tQuad.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            tQuad.transform.localScale = new Vector3(0.142f, 0.142f, 1f);
            var tMr = tQuad.GetComponent<MeshRenderer>();
            if (tMr != null)
            {
                tMr.sharedMaterial = SkillFx.GetOverdriveFireVortexMaterial();
                tMr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                tMr.receiveShadows = false;
                tMr.sortingOrder = 3;
            }

            targetBaseGlowRing = SkillFx.NewCircle("TargetFireBaseGlowRing", targetFlameRoot.transform, colOrangeFire, 0.038f, 0.0056f, 44);
            targetBaseGlowRing.transform.localPosition = new Vector3(0f, 0.0012f, 0f);

            targetBaseCoreRing = SkillFx.NewCircle("TargetFireBaseCoreRing", targetFlameRoot.transform, colWhiteHot, 0.035f, 0.0024f, 44);
            targetBaseCoreRing.transform.localPosition = new Vector3(0f, 0.0018f, 0f);

            // Hai lớp Vách Lửa Hình Trụ Bốc Cao (Rising Flame Shroud Cylinder) ôm quanh viên bi mục tiêu
            Color deepRedFlame = new Color(0.95f, 0.22f, 0.02f, 1f);
            var cylOuter = SkillFx.BuildVolumetricOpenCylinder(
                "TargetRisingFlameOuter", targetFlameRoot.transform,
                0.034f, 0.044f, 0.056f,
                colGoldCore, colOrangeFire, deepRedFlame,
                0.78f, 0.44f, 0.0f, 36, 10, 6);
            cylOuter.transform.localPosition = new Vector3(0f, 0.001f, 0f);
            targetFlameCylinderOuter = cylOuter.transform;

            var cylInner = SkillFx.BuildVolumetricOpenCylinder(
                "TargetRisingFlameInner", targetFlameRoot.transform,
                0.030f, 0.036f, 0.045f,
                colWhiteHot, colGoldCore, colOrangeFire,
                0.85f, 0.48f, 0.0f, 32, 8, 7);
            cylInner.transform.localPosition = new Vector3(0f, 0.001f, 0f);
            targetFlameCylinderInner = cylInner.transform;
        }

        private void LateUpdate()
        {
            if (ctrl == null || ctrl.ArmedBuff != SkillId.Overdrive || ctrl.IsShotInFlight)
            {
                gameObject.SetActive(false);
                return;
            }
            if (camDir != null)
            {
                Vector3 dir = camDir.AimDirection;
                dir.y = 0f;
                if (dir.sqrMagnitude > 0.0001f)
                {
                    transform.rotation = Quaternion.LookRotation(dir.normalized, Vector3.up);
                }
            }

            float hitDist = UI.AimGuide.OverdriveHitDistance;
            BallController targetBall = UI.AimGuide.OverdriveTargetBall;

            // 1. Phân bố 3 Mũi Tên Neon Rỗng (> > >) tách rời nhau trên đoạn đường giữa Bi Cái và Bi Mục Tiêu
            float zStart = Mathf.Min(0.088f, hitDist * 0.30f);
            float zEnd = Mathf.Max(zStart + 0.04f, hitDist - 0.078f);
            float spanLen = Mathf.Max(0.02f, zEnd - zStart);

            // Thu nhỏ nhẹ kích thước mũi tên nếu bi cái đứng quá sát bi mục tiêu để 3 mũi tên luôn tách rời rõ ràng
            float compactScale = Mathf.Clamp(spanLen / 0.24f, 0.52f, 1.0f);
            float tWave = Time.time * 6.5f;

            for (int i = 0; i < ChevronCount; i++)
            {
                var cRoot = chevronRoots[i];
                if (cRoot == null) continue;

                // Vị trí chuẩn của 3 mũi tên (20%, 50%, 80% quãng đường ngắm) + nhịp trượt nhẹ về phía bi mục tiêu
                float baseU = (i + 0.5f) / ChevronCount;
                float wave = 0.5f + 0.5f * Mathf.Sin(tWave - i * 1.15f);
                float glideOffset = Mathf.Repeat(Time.time * 0.55f, 1f) * 0.08f - 0.04f;
                float u = Mathf.Clamp(baseU + glideOffset, 0.12f, 0.88f);
                float zPos = zStart + u * spanLen;

                cRoot.localPosition = new Vector3(0f, 0f, zPos);
                float pulseScale = compactScale * Mathf.Lerp(0.94f, 1.08f, wave);
                cRoot.localScale = new Vector3(pulseScale, 1f, pulseScale);

                var glowLr = chevronOuterGlows[i];
                var coreLr = chevronInnerCores[i];
                if (glowLr != null)
                {
                    Color gc = Color.Lerp(colOrangeFire, colGoldCore, wave * 0.45f);
                    gc.a = Mathf.Lerp(0.68f, 0.98f, wave);
                    glowLr.startColor = gc;
                    glowLr.endColor = gc;
                }
                if (coreLr != null)
                {
                    Color cc = Color.Lerp(colGoldCore, colWhiteHot, 0.55f + 0.45f * wave);
                    cc.a = Mathf.Lerp(0.82f, 1.0f, wave);
                    coreLr.startColor = cc;
                    coreLr.endColor = cc;
                }
            }

            // 2. Cập nhật Quầng Lửa Bốc Cao quanh Bi Mục Tiêu (hoặc tại Ghost Ball nếu ngắm vào băng)
            if (targetFlameRoot != null)
            {
                Vector3 worldTargetPos = (targetBall != null)
                    ? targetBall.transform.position
                    : UI.AimGuide.OverdriveGhostPos;

                Vector3 localTarget = transform.InverseTransformPoint(worldTargetPos);
                localTarget.y = 0f;
                targetFlameRoot.transform.localPosition = localTarget;
                targetFlameRoot.transform.rotation = Quaternion.identity;

                float dt = Time.deltaTime;
                if (targetVortexSpin != null) targetVortexSpin.Rotate(0f, -185f * dt, 0f, Space.Self);
                if (targetFlameCylinderOuter != null)
                {
                    targetFlameCylinderOuter.Rotate(0f, -140f * dt, 0f, Space.Self);
                    float hPulse = 1.0f + 0.12f * Mathf.Sin(Time.time * 11f);
                    targetFlameCylinderOuter.localScale = new Vector3(1f, hPulse, 1f);
                }
                if (targetFlameCylinderInner != null)
                {
                    targetFlameCylinderInner.Rotate(0f, 210f * dt, 0f, Space.Self);
                    float hPulse2 = 1.0f + 0.14f * Mathf.Cos(Time.time * 14f);
                    targetFlameCylinderInner.localScale = new Vector3(1f, hPulse2, 1f);
                }
            }
        }
    }

    /// <summary>
    /// Hiệu ứng Bùng Nổ Tia Lửa Kim Loại & Sét Cao Thế Ngay Giữa Đầu Cơ Và Bi Cái Khi Bắn (Phương Án 3 — Right Panel):
    /// - Đĩa chớp nổ 3 tầng (Đỏ Hồng Ngọc + Băng Điện Cyan + Lõi Trắng Nhiệt Hạch) ngay khe va chạm đầu cơ - bi cái.
    /// - Hệ thống hạt Stretched-Billboard (48 hạt tia lửa tốc độ cao văng sang hai bên).
    /// - 18 vệt tia lửa kim loại kéo dài (Streaked Fire Sparks) + 8 nhánh sét điện từ zíc-zắc (Jagged Cyan/Gold Lightning Arcs).
    /// </summary>
    public class SkillOverdriveCueImpactSparks : MonoBehaviour
    {
        private const int StreakCount = 18;
        private const int ArcCount = 8;
        private const int ArcSegments = 7;

        private struct SparkStreak
        {
            public LineRenderer glowLr;
            public LineRenderer coreLr;
            public Vector3 dir;
            public float speed;
            public float length;
            public bool isCyan;
        }

        private readonly SparkStreak[] streaks = new SparkStreak[StreakCount];
        private readonly LineRenderer[] arcGlows = new LineRenderer[ArcCount];
        private readonly LineRenderer[] arcCores = new LineRenderer[ArcCount];
        private readonly float[] arcAngles = new float[ArcCount];
        private readonly float[] arcLengths = new float[ArcCount];

        private Transform flashFlat;
        private Transform flashTilt;
        private float elapsed;
        private const float Duration = 0.42f;

        public void Init(Vector3 shotDir, float clothY, float ballRadius)
        {
            Color whiteHot = new Color(1.0f, 0.99f, 0.92f, 1f);
            Color goldSpark = new Color(1.0f, 0.86f, 0.28f, 1f);
            Color crimsonGlow = new Color(1.0f, 0.45f, 0.05f, 1f);
            Color iceCyan = new Color(1.0f, 0.94f, 0.65f, 1f);
            Color electricCyan = new Color(0.95f, 0.28f, 0.02f, 1f);

            // 1. Tâm Nổ Ánh Chớp 3 Tầng (od_contact_flash.png) tại khe chạm giữa Đầu Cơ và Bi Cái
            var flatQuad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            flatQuad.name = "ContactFlashFlat";
            flatQuad.transform.SetParent(transform, false);
            flatQuad.transform.localPosition = new Vector3(0f, -ballRadius + 0.004f, 0f);
            flatQuad.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            flatQuad.transform.localScale = new Vector3(0.135f, 0.135f, 1f);
            var col1 = flatQuad.GetComponent<Collider>();
            if (col1 != null) Destroy(col1);
            var mr1 = flatQuad.GetComponent<MeshRenderer>();
            if (mr1 != null)
            {
                mr1.sharedMaterial = SkillFx.GetOverdriveContactFlashMaterial();
                mr1.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                mr1.receiveShadows = false;
                mr1.sortingOrder = 5;
            }
            flashFlat = flatQuad.transform;

            var tiltQuad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            tiltQuad.name = "ContactFlashTilt";
            tiltQuad.transform.SetParent(transform, false);
            tiltQuad.transform.localPosition = new Vector3(0f, 0.002f, 0f);
            tiltQuad.transform.localRotation = Quaternion.Euler(35f, 0f, 0f);
            tiltQuad.transform.localScale = new Vector3(0.115f, 0.115f, 1f);
            var col2 = tiltQuad.GetComponent<Collider>();
            if (col2 != null) Destroy(col2);
            var mr2 = tiltQuad.GetComponent<MeshRenderer>();
            if (mr2 != null)
            {
                mr2.sharedMaterial = SkillFx.GetOverdriveContactFlashMaterial();
                mr2.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                mr2.receiveShadows = false;
                mr2.sortingOrder = 6;
            }
            flashTilt = tiltQuad.transform;

            // 2. Hệ thống hạt ParticleSystem Stretched-Billboard (48 hạt tia lửa kim loại & điện cao thế)
            var psGo = new GameObject("OverdriveSparkParticles");
            psGo.transform.SetParent(transform, false);
            psGo.transform.localPosition = Vector3.zero;
            var ps = psGo.AddComponent<ParticleSystem>();
            var psRenderer = psGo.GetComponent<ParticleSystemRenderer>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = ps.main;
            main.duration = 0.38f;
            main.loop = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.14f, 0.34f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.85f, 2.65f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.008f, 0.018f);
            main.gravityModifier = 0.35f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.playOnAwake = false;

            var grad = new Gradient();
            grad.SetKeys(
                new[]
                {
                    new GradientColorKey(whiteHot, 0f),
                    new GradientColorKey(goldSpark, 0.38f),
                    new GradientColorKey(crimsonGlow, 0.78f),
                    new GradientColorKey(electricCyan, 1f)
                },
                new[]
                {
                    new GradientAlphaKey(1f, 0f),
                    new GradientAlphaKey(0.92f, 0.55f),
                    new GradientAlphaKey(0f, 1f)
                });
            main.startColor = new ParticleSystem.MinMaxGradient(grad);

            var emission = ps.emission;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 48) });

            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.012f;

            var sizeOverLife = ps.sizeOverLifetime;
            sizeOverLife.enabled = true;
            sizeOverLife.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0f));

            if (psRenderer != null)
            {
                psRenderer.renderMode = ParticleSystemRenderMode.Stretch;
                psRenderer.lengthScale = 3.2f;
                psRenderer.velocityScale = 0.085f;
                psRenderer.sharedMaterial = SkillFx.GetOverdriveSparkParticleMaterial();
                psRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                psRenderer.receiveShadows = false;
                psRenderer.sortingOrder = 6;
            }
            ps.Play();

            // 3. Chùm 18 Tia Lửa Vệt Dài (Streaked Fire Sparks) văng tỏa sang hai bên khe chạm đầu cơ - bi cái
            for (int i = 0; i < StreakCount; i++)
            {
                float side = (i % 2 == 0) ? 1f : -1f;
                int halfIdx = i / 2;
                float u = halfIdx / (float)(StreakCount / 2);
                // Góc văng tỏa rộng 35° -> 150° sang hai bên để nhìn rõ từ góc camera trên cao và sau cơ
                float angleDeg = side * Mathf.Lerp(32f, 148f, u) + Mathf.Sin(i * 2.3f) * 8f;
                float rad = angleDeg * Mathf.Deg2Rad;
                float pitch = Mathf.Lerp(-0.08f, 0.28f, (i % 3) * 0.5f);
                Vector3 localDir = new Vector3(Mathf.Sin(rad), pitch, Mathf.Cos(rad)).normalized;

                bool isCyan = (i % 4 == 0);
                Color glowC = isCyan ? electricCyan : crimsonGlow;
                Color coreC = isCyan ? iceCyan : Color.Lerp(goldSpark, whiteHot, 0.55f);

                var glowLr = SkillFx.NewLine("SparkStreakGlow_" + i, transform, glowC, 0.0068f, false, 2);
                var coreLr = SkillFx.NewLine("SparkStreakCore_" + i, transform, coreC, 0.0024f, false, 2);
                glowLr.endWidth = 0.0012f;
                coreLr.endWidth = 0.0005f;

                streaks[i] = new SparkStreak
                {
                    glowLr = glowLr,
                    coreLr = coreLr,
                    dir = localDir,
                    speed = Mathf.Lerp(0.42f, 0.92f, ((i * 7) % 11) / 10f),
                    length = Mathf.Lerp(0.036f, 0.078f, ((i * 5) % 9) / 8f),
                    isCyan = isCyan
                };
            }

            // 4. Chùm 8 Nhánh Sét Điện Từ Zíc-Zắc (Jagged Cyan-White & Gold Lightning Arcs) phóng quanh mũi cơ và lưng bi cái
            for (int i = 0; i < ArcCount; i++)
            {
                float side = (i % 2 == 0) ? 1f : -1f;
                float aDeg = side * (42f + (i / 2) * 28f);
                arcAngles[i] = aDeg * Mathf.Deg2Rad;
                arcLengths[i] = 0.065f + (i % 3) * 0.022f;

                bool isCyan = (i % 2 == 0);
                Color glowC = isCyan ? electricCyan : crimsonGlow;
                Color coreC = isCyan ? iceCyan : goldSpark;

                arcGlows[i] = SkillFx.NewLine("ContactArcGlow_" + i, transform, glowC, 0.0062f, false, ArcSegments);
                arcCores[i] = SkillFx.NewLine("ContactArcCore_" + i, transform, coreC, 0.0022f, false, ArcSegments);
            }

            UpdateVisuals(0f);
        }

        private void Update()
        {
            elapsed += Time.deltaTime;
            if (elapsed >= Duration)
            {
                Destroy(gameObject);
                return;
            }
            UpdateVisuals(elapsed / Duration);
        }

        private void UpdateVisuals(float u)
        {
            float fade = Mathf.Clamp01(1f - u * u);

            // Phóng to nhanh rồi thu nhỏ tâm chớp nổ
            float flashScale = Mathf.Sin(Mathf.Clamp01(u * 2.2f) * Mathf.PI);
            if (flashFlat != null)
            {
                float s = Mathf.Lerp(0.06f, 0.165f, flashScale) * fade;
                flashFlat.localScale = new Vector3(s, s, 1f);
                flashFlat.localRotation = Quaternion.Euler(90f, elapsed * 240f, 0f);
            }
            if (flashTilt != null)
            {
                float s = Mathf.Lerp(0.05f, 0.135f, flashScale) * fade;
                flashTilt.localScale = new Vector3(s, s, 1f);
            }

            // Cập nhật 18 vệt tia lửa kim loại văng ra
            for (int i = 0; i < StreakCount; i++)
            {
                var st = streaks[i];
                if (st.glowLr == null || st.coreLr == null) continue;

                float distHead = 0.010f + st.speed * elapsed;
                float curLen = st.length * Mathf.Clamp01(1f - u * 0.75f);
                float distTail = Mathf.Max(0.004f, distHead - curLen);

                Vector3 p0 = st.dir * distTail;
                Vector3 p1 = st.dir * distHead;

                st.glowLr.SetPosition(0, p0);
                st.glowLr.SetPosition(1, p1);
                st.coreLr.SetPosition(0, p0);
                st.coreLr.SetPosition(1, p1);

                Color gc = st.glowLr.startColor;
                gc.a = fade * 0.90f;
                st.glowLr.startColor = gc;
                st.glowLr.endColor = new Color(gc.r, gc.g, gc.b, 0f);

                Color cc = st.coreLr.startColor;
                cc.a = fade;
                st.coreLr.startColor = cc;
                st.coreLr.endColor = new Color(cc.r, cc.g, cc.b, fade * 0.25f);
            }

            // Cập nhật 8 nhánh sét điện từ zíc-zắc quanh đầu cơ - bi cái
            float tBolt = Time.time * 38f;
            for (int i = 0; i < ArcCount; i++)
            {
                var gLr = arcGlows[i];
                var cLr = arcCores[i];
                if (gLr == null || cLr == null) continue;

                float ang = arcAngles[i];
                Vector3 radial = new Vector3(Mathf.Sin(ang), 0.05f, Mathf.Cos(ang)).normalized;
                Vector3 perp = new Vector3(radial.z, 0.15f, -radial.x).normalized;
                float maxLen = arcLengths[i] * Mathf.Lerp(0.65f, 1.25f, u);

                for (int s = 0; s < ArcSegments; s++)
                {
                    float su = s / (float)(ArcSegments - 1);
                    float env = Mathf.Sin(su * Mathf.PI);
                    float jitter = Mathf.Sin(su * 19f + tBolt + i * 2.1f) * 0.014f * env;
                    Vector3 pt = radial * (0.008f + su * maxLen) + perp * jitter;
                    gLr.SetPosition(s, pt);
                    cLr.SetPosition(s, pt);
                }

                Color gc = gLr.startColor;
                gc.a = fade * 0.88f;
                gLr.startColor = gc;
                gLr.endColor = new Color(gc.r, gc.g, gc.b, 0f);

                Color cc = cLr.startColor;
                cc.a = fade;
                cLr.startColor = cc;
                cLr.endColor = new Color(cc.r, cc.g, cc.b, 0f);
            }
        }
    }

    /// <summary>
    /// Hiệu ứng Truyền Động Năng Pháo Điện Từ Siêu Thanh sang viên bi mục tiêu đầu tiên (Phương Án 3):
    /// - Giảm 75% ma sát lăn trên mặt nỉ (SkillRollingFrictionScale = 0.25f) + lực đẩy bù liên tục giúp bi mục tiêu lao vút cực nhanh.
    /// - Tạo Hào Quang Lục Giác Sét-Lửa (Railgun Plasma Halo) xoay dưới chân bi mục tiêu.
    /// - Tạo Đuôi Sao Chổi Lửa Đỏ-Vàng + Dòng Tia Sét Băng Điện Cyan-Trắng Zíc-Zắc bám đuôi bi mục tiêu.
    /// - Bù +40% động lượng xuyên phá nếu bi mục tiêu va quẹt vào bi chắn đường trên đường tới lỗ.
    /// </summary>
    public class SkillSupersonicBallBoost : MonoBehaviour
    {
        private BallController ball;
        private TrailRenderer outerTrail;
        private TrailRenderer coreTrail;
        private GameObject followerRoot;
        private Transform haloPivot;
        private LineRenderer lightningGlow;
        private LineRenderer lightningCore;
        private const int TrailBoltPoints = 14;
        private readonly Vector3[] historyPos = new Vector3[TrailBoltPoints];
        private float elapsed;
        private Vector3 lastVel;
        private bool breakthroughUsed;

        public static void Attach(BallController targetBall)
        {
            if (targetBall == null) return;
            var existing = targetBall.GetComponent<SkillSupersonicBallBoost>();
            if (existing != null) Destroy(existing);

            targetBall.SkillRollingFrictionScale = 0.25f;
            var comp = targetBall.gameObject.AddComponent<SkillSupersonicBallBoost>();
            comp.ball = targetBall;
            comp.SetupVisuals();
        }

        private void SetupVisuals()
        {
            Color whiteHot = new Color(1.0f, 0.99f, 0.92f, 1f);
            Color goldCore = new Color(1.0f, 0.86f, 0.28f, 1f);
            Color crimsonPlasma = new Color(1.0f, 0.46f, 0.05f, 1f);
            Color iceCyan = new Color(1.0f, 0.94f, 0.62f, 1f);
            Color electricCyan = new Color(0.95f, 0.26f, 0.02f, 1f);

            // 1. Đuôi Sao Chổi Lửa Cam-Vàng bám theo tâm bi mục tiêu (Phiên Bản 1)
            var outerGo = new GameObject("SupersonicTargetOuterTrail");
            outerGo.transform.SetParent(transform, false);
            outerTrail = outerGo.AddComponent<TrailRenderer>();
            outerTrail.sharedMaterial = SkillFx.UnlitMaterial(crimsonPlasma, 2.5f);
            outerTrail.time = 0.36f;
            outerTrail.startWidth = 0.045f;
            outerTrail.endWidth = 0f;
            outerTrail.startColor = crimsonPlasma;
            outerTrail.endColor = new Color(1f, 0.75f, 0.20f, 0f);
            outerTrail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            var coreGo = new GameObject("SupersonicTargetCoreTrail");
            coreGo.transform.SetParent(transform, false);
            coreTrail = coreGo.AddComponent<TrailRenderer>();
            coreTrail.sharedMaterial = SkillFx.UnlitMaterial(goldCore, 2.8f);
            coreTrail.time = 0.26f;
            coreTrail.startWidth = 0.022f;
            coreTrail.endWidth = 0f;
            coreTrail.startColor = whiteHot;
            coreTrail.endColor = new Color(1f, 0.86f, 0.30f, 0f);
            coreTrail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            // 2. Vòng Lốc Xoáy Lửa Vàng-Cam (od_fire_vortex_aura.png) xoay dưới chân bi mục tiêu
            followerRoot = new GameObject("SupersonicTargetFireVortexFollower");
            followerRoot.transform.position = transform.position;
            followerRoot.transform.rotation = Quaternion.identity;

            var pivotGo = new GameObject("TargetFireVortexHaloPivot");
            pivotGo.transform.SetParent(followerRoot.transform, false);
            pivotGo.transform.localPosition = new Vector3(0f, -0.0245f, 0f);
            haloPivot = pivotGo.transform;

            var haloQuad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            haloQuad.name = "TargetFireVortexHaloQuad";
            haloQuad.transform.SetParent(haloPivot, false);
            haloQuad.transform.localPosition = Vector3.zero;
            haloQuad.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            haloQuad.transform.localScale = new Vector3(0.132f, 0.132f, 1f);
            var col = haloQuad.GetComponent<Collider>();
            if (col != null) Destroy(col);
            var mr = haloQuad.GetComponent<MeshRenderer>();
            if (mr != null)
            {
                mr.sharedMaterial = SkillFx.GetOverdriveFireVortexMaterial();
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                mr.receiveShadows = false;
                mr.sortingOrder = 2;
            }

            lightningGlow = SkillFx.NewLine("TargetLightningGlow", followerRoot.transform, electricCyan, 0.0070f, false, TrailBoltPoints);
            lightningCore = SkillFx.NewLine("TargetLightningCore", followerRoot.transform, iceCyan, 0.0024f, false, TrailBoltPoints);
            lightningGlow.useWorldSpace = true;
            lightningCore.useWorldSpace = true;

            Vector3 initPos = transform.position;
            for (int i = 0; i < TrailBoltPoints; i++)
            {
                historyPos[i] = initPos;
                lightningGlow.SetPosition(i, initPos);
                lightningCore.SetPosition(i, initPos);
            }
        }

        private void LateUpdate()
        {
            if (ball == null || ball.IsPocketed || followerRoot == null) return;

            Vector3 curPos = transform.position;
            followerRoot.transform.position = curPos;
            followerRoot.transform.rotation = Quaternion.identity;

            if (haloPivot != null)
            {
                haloPivot.Rotate(0f, -165f * Time.deltaTime, 0f, Space.Self);
            }

            // Cập nhật chuỗi điểm lịch sử để vẽ dòng tia sét Cyan-Trắng zíc-zắc bám đuôi bi mục tiêu
            if (Vector3.Distance(curPos, historyPos[0]) > 0.012f)
            {
                for (int i = TrailBoltPoints - 1; i > 0; i--)
                {
                    historyPos[i] = historyPos[i - 1];
                }
                historyPos[0] = curPos;
            }
            else
            {
                historyPos[0] = curPos;
            }

            if (lightningGlow != null && lightningCore != null)
            {
                float tBolt = Time.time * 30f;
                for (int i = 0; i < TrailBoltPoints; i++)
                {
                    float u = i / (float)(TrailBoltPoints - 1);
                    Vector3 basePt = historyPos[i];
                    Vector3 dir = (i < TrailBoltPoints - 1) ? (historyPos[i] - historyPos[i + 1]) : Vector3.forward;
                    dir.y = 0f;
                    Vector3 perp = dir.sqrMagnitude > 0.00001f ? new Vector3(-dir.normalized.z, 0f, dir.normalized.x) : Vector3.right;
                    float env = Mathf.Sin(u * Mathf.PI);
                    float zig = Mathf.Sin(u * 22f - tBolt) * 0.014f * env;
                    Vector3 p = new Vector3(basePt.x, basePt.y - 0.018f, basePt.z) + perp * zig;
                    lightningGlow.SetPosition(i, p);
                    lightningCore.SetPosition(i, p);
                }
            }
        }

        private void FixedUpdate()
        {
            elapsed += Time.fixedDeltaTime;
            if (ball == null || ball.IsPocketed || ball.Rigidbody == null || ball.Rigidbody.isKinematic || elapsed > 3.6f)
            {
                Cleanup();
                return;
            }

            // Đảm bảo hệ số giảm ma sát lăn 75% luôn duy trì suốt quãng đường bi mục tiêu lăn
            ball.SkillRollingFrictionScale = 0.25f;

            Vector3 v = ball.Rigidbody.velocity;
            v.y = 0f;
            float speed = v.magnitude;
            if (speed < 0.05f && elapsed > 0.18f)
            {
                Cleanup();
                return;
            }

            // Lực đẩy bù gia tốc điện từ giúp bi mục tiêu giữ tốc độ cao lâu hơn hẳn bình thường
            if (speed > 0.10f)
            {
                ball.Rigidbody.AddForce(v.normalized * 0.34f, ForceMode.Acceleration);
                lastVel = v;
            }
        }

        private void OnCollisionEnter(Collision col)
        {
            if (breakthroughUsed || ball == null || ball.Rigidbody == null || ball.Rigidbody.isKinematic || col == null) return;
            var otherBall = col.gameObject.GetComponent<BallController>();
            if (otherBall == null || otherBall.IsCueBall) return;

            // Xuyên phá chướng ngại: giữ lại thêm 40% động lượng hướng tới trước khi va phải bi chắn đường
            if (lastVel.sqrMagnitude > 0.25f)
            {
                breakthroughUsed = true;
                Vector3 cur = ball.Rigidbody.velocity;
                cur.y = 0f;
                Vector3 boosted = Vector3.Lerp(cur, lastVel, 0.40f) * 1.18f;
                if (boosted.magnitude > 7.8f) boosted = boosted.normalized * 7.8f;
                ball.Rigidbody.velocity = boosted;
            }
        }

        private void Cleanup()
        {
            if (ball != null) ball.SkillRollingFrictionScale = 1f;
            if (outerTrail != null && outerTrail.gameObject != null) Destroy(outerTrail.gameObject);
            if (coreTrail != null && coreTrail.gameObject != null) Destroy(coreTrail.gameObject);
            if (followerRoot != null) Destroy(followerRoot);
            Destroy(this);
        }

        private void OnDestroy()
        {
            if (ball != null) ball.SkillRollingFrictionScale = 1f;
            if (outerTrail != null && outerTrail.gameObject != null) Destroy(outerTrail.gameObject);
            if (coreTrail != null && coreTrail.gameObject != null) Destroy(coreTrail.gameObject);
            if (followerRoot != null) Destroy(followerRoot);
        }
    }

    /// <summary>Co giãn nhịp thở mượt mà (Pulse Scale) cho khung ngàm khóa góc hoặc biểu tượng 3D.</summary>
    public class SkillPulseScale : MonoBehaviour
    {
        public float amplitude = 0.06f;
        public float frequency = 4.0f;
        private Vector3 baseScale = Vector3.one;

        private void Awake()
        {
            baseScale = transform.localScale;
        }

        private void Update()
        {
            float s = 1f + Mathf.Sin(Time.time * frequency) * amplitude;
            transform.localScale = baseScale * s;
        }
    }

    /// <summary>Xoay con quay hồi chuyển 3 trục (Gyroscopic 3D Orbit Spin) cho vành đai Plasma quanh bi cái.</summary>
    public class SkillOrbitTiltSpin : MonoBehaviour
    {
        public Vector3 eulerVelocity = new Vector3(45f, 180f, 30f);
        private void Update()
        {
            transform.Rotate(eulerVelocity * Time.deltaTime, Space.Self);
        }
    }

    /// <summary>6 Tia Hồ Quang Điện Ion Xanh-Trắng &amp; Cam Chiến Thuật nhảy múa trên mặt cầu bi cái.</summary>
    public class SkillCueIonSurfaceArcs : MonoBehaviour
    {
        private readonly LineRenderer[] arcs = new LineRenderer[6];
        private const int Pts = 7;
        private const float BallR = 0.0315f;

        private void Awake()
        {
            Color ionCyan = new Color(0.15f, 0.92f, 1.0f, 0.92f);
            Color whiteSpark = new Color(0.95f, 0.99f, 1.0f, 0.96f);
            Color hazardOrange = new Color(1.0f, 0.52f, 0.08f, 0.90f);

            for (int i = 0; i < arcs.Length; i++)
            {
                Color c = (i % 3 == 0) ? whiteSpark : (i % 3 == 1 ? ionCyan : hazardOrange);
                var lr = SkillFx.NewLine("CueIonArc_" + i, transform, c, 0.0022f, false, Pts);
                lr.alignment = LineAlignment.View;
                lr.startWidth = 0.0026f;
                lr.endWidth = 0.0012f;
                arcs[i] = lr;
            }
        }

        private void Update()
        {
            float t = Time.time;
            for (int i = 0; i < arcs.Length; i++)
            {
                var lr = arcs[i];
                if (lr == null) continue;
                float a0 = i * (Mathf.PI * 2f / arcs.Length) + t * 2.6f;
                float a1 = a0 + 0.95f + 0.35f * Mathf.Sin(t * 7.5f + i * 2.1f);
                float el0 = -0.35f + 0.45f * Mathf.Sin(t * 5.2f + i * 1.7f);
                float el1 = 0.45f + 0.42f * Mathf.Cos(t * 6.4f + i * 2.3f);

                Vector3 v0 = new Vector3(Mathf.Cos(el0) * Mathf.Cos(a0), Mathf.Sin(el0), Mathf.Cos(el0) * Mathf.Sin(a0));
                Vector3 v1 = new Vector3(Mathf.Cos(el1) * Mathf.Cos(a1), Mathf.Sin(el1), Mathf.Cos(el1) * Mathf.Sin(a1));

                for (int p = 0; p < Pts; p++)
                {
                    float s = p / (float)(Pts - 1);
                    Vector3 dir = Vector3.Slerp(v0, v1, s).normalized;
                    float jitterR = BallR + ((p > 0 && p < Pts - 1)
                        ? Mathf.Sin(t * 62f + i * 4.3f + p * 5.7f) * 0.0042f
                        : 0f);
                    lr.SetPosition(p, dir * jitterR);
                }
            }
        }
    }

    /// <summary>Vệt lửa Plasma Kép (Ion Cyan + Cam Chiến Thuật + Lõi Trắng) trên các viên bi bị Xung Kích Nổ Khuôn hất văng.</summary>
    public class SkillBlastedBallTrail : MonoBehaviour
    {
        private float elapsed;
        private GameObject trailRoot;

        public static void Attach(Transform ballTransform, Color primaryColor)
        {
            if (ballTransform == null) return;
            var existing = ballTransform.GetComponent<SkillBlastedBallTrail>();
            if (existing != null) Destroy(existing);

            var comp = ballTransform.gameObject.AddComponent<SkillBlastedBallTrail>();
            comp.trailRoot = new GameObject("NovaBlastBallTrailRoot");
            comp.trailRoot.transform.SetParent(ballTransform, false);

            Color ionCyan = new Color(0.0f, 0.86f, 1.0f, 0.92f);
            Color hazardOrange = new Color(1.0f, 0.45f, 0.02f, 0.95f);
            Color whiteCore = new Color(0.96f, 0.99f, 1.0f, 0.98f);

            // Lớp 1: Hào quang Plasma ngoài (Ion Cyan hoặc Cam tùy vai trò bi)
            var outerGo = new GameObject("OuterPlasmaTrail");
            outerGo.transform.SetParent(comp.trailRoot.transform, false);
            var trOuter = outerGo.AddComponent<TrailRenderer>();
            trOuter.sharedMaterial = SkillFx.UnlitMaterial(primaryColor, 2.3f);
            trOuter.time = 0.42f;
            trOuter.startWidth = 0.046f;
            trOuter.endWidth = 0f;
            trOuter.startColor = primaryColor;
            trOuter.endColor = new Color(ionCyan.r, ionCyan.g, ionCyan.b, 0f);
            trOuter.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            // Lớp 2: Vệt lửa Cam Chiến Thuật đan xen
            var midGo = new GameObject("MidOrangeTrail");
            midGo.transform.SetParent(comp.trailRoot.transform, false);
            var trMid = midGo.AddComponent<TrailRenderer>();
            trMid.sharedMaterial = SkillFx.UnlitMaterial(hazardOrange, 2.5f);
            trMid.time = 0.30f;
            trMid.startWidth = 0.025f;
            trMid.endWidth = 0f;
            trMid.startColor = hazardOrange;
            trMid.endColor = new Color(1f, 0.25f, 0f, 0f);
            trMid.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            // Lớp 3: Lõi laser Bạch Kim sắc nét ở giữa
            var coreGo = new GameObject("InnerWhiteCoreTrail");
            coreGo.transform.SetParent(comp.trailRoot.transform, false);
            var trCore = coreGo.AddComponent<TrailRenderer>();
            trCore.sharedMaterial = SkillFx.UnlitMaterial(whiteCore, 2.8f);
            trCore.time = 0.22f;
            trCore.startWidth = 0.011f;
            trCore.endWidth = 0f;
            trCore.startColor = whiteCore;
            trCore.endColor = new Color(0.5f, 0.95f, 1f, 0f);
            trCore.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        private void Update()
        {
            elapsed += Time.deltaTime;
            if (elapsed >= 0.95f)
            {
                if (trailRoot != null) Destroy(trailRoot);
                Destroy(this);
            }
        }

        private void OnDestroy()
        {
            if (trailRoot != null) Destroy(trailRoot);
        }
    }

    /// <summary>
    /// Vụ Nổ Pháo Ion Quỹ Đạo 3D (Sci-Fi Orbital Ion Dome Detonation bán kính 38cm — khớp 100% Hình 3):
    /// 1. Cột Laser Quỹ Đạo (Vertical Orbital Ion Sky-Beam) giáng thẳng từ bầu trời + 2 Vòng Xoắn Ốc Cam Chiến Thuật (Helical Plasma Coils).
    /// 2. Vòm Nổ Tổ Ong Lục Giác 3D (Geodesic Hexagonal Shockwave Dome) nở rộng tới R = 0.38m với dải màu Xanh Ion -> Cam Nóng Đỏ.
    /// 3. Sóng Xung Kích Đồng Tâm &amp; Đĩa Khóa Mục Tiêu 38cm bùng sáng trên mặt nỉ.
    /// 4. 12 Tia Sét Cao Thế EMP 360° + Các Tia Phóng Năng Lượng Trực Tiếp (Direct Kinetic Ion Beams) găm thẳng vào từng viên bi bị hất văng.
    /// </summary>
    public class SkillNovaEmpBurst : MonoBehaviour
    {
        private float maxRadius = 0.38f;
        private float duration = 0.82f;
        private float elapsed;

        private Transform domeTrans;
        private MeshRenderer domeMeshRenderer;
        private MaterialPropertyBlock domeProps;
        private Transform scanRingUpper;
        private Transform scanRingLower;

        private Transform shockwaveQuadTrans;
        private MeshRenderer shockwaveQuadMr;
        private MaterialPropertyBlock shockwaveQuadProps;

        private Transform reticleQuadTrans;
        private MeshRenderer reticleQuadMr;
        private MaterialPropertyBlock reticleQuadProps;

        private LineRenderer skyBeamOuter;
        private LineRenderer skyBeamMid;
        private LineRenderer skyBeamCore;
        private LineRenderer skyHelixA;
        private LineRenderer skyHelixB;
        private LineRenderer skyApertureRing;
        private const int HelixPts = 36;
        private const float SkyBeamHeight = 0.92f;

        private LineRenderer ringOuter;
        private LineRenderer ringMid;
        private LineRenderer ringInner;
        private LineRenderer coreStar;
        private readonly LineRenderer[] empArcs = new LineRenderer[12];
        private readonly List<LineRenderer> directTargetBeams = new List<LineRenderer>(8);
        private readonly List<Vector3> targetLocalOffsets = new List<Vector3>(8);
        private const int ArcPts = 10;

        public void Init(float blastRadius, List<Vector3> blastedWorldPositions = null)
        {
            maxRadius = Mathf.Max(0.25f, blastRadius);
            Color ionCyan = new Color(0.00f, 0.86f, 1.00f, 1f);
            Color hazardOrange = new Color(1.00f, 0.42f, 0.00f, 1f);
            Color amberBright = new Color(1.00f, 0.76f, 0.18f, 1f);
            Color whiteCore = new Color(0.96f, 0.99f, 1.00f, 1f);

            // =========================================================================
            // 1. CỘT LASER QUỸ ĐẠO GIÁNG TỪ BẦU TRỜI (VERTICAL ORBITAL ION SKY-BEAM + DUAL HELIX)
            // =========================================================================
            skyBeamOuter = SkillFx.NewLine("OrbitalSkyBeamOuter", transform, new Color(0f, 0.85f, 1f, 0.42f), 0.105f, false, 2);
            skyBeamOuter.alignment = LineAlignment.View;
            skyBeamOuter.SetPosition(0, new Vector3(0f, 0f, 0f));
            skyBeamOuter.SetPosition(1, new Vector3(0f, SkyBeamHeight, 0f));

            skyBeamMid = SkillFx.NewLine("OrbitalSkyBeamMid", transform, new Color(0.32f, 0.95f, 1f, 0.82f), 0.048f, false, 2);
            skyBeamMid.alignment = LineAlignment.View;
            skyBeamMid.SetPosition(0, new Vector3(0f, 0f, 0f));
            skyBeamMid.SetPosition(1, new Vector3(0f, SkyBeamHeight, 0f));

            skyBeamCore = SkillFx.NewLine("OrbitalSkyBeamCore", transform, whiteCore, 0.019f, false, 2);
            skyBeamCore.alignment = LineAlignment.View;
            skyBeamCore.SetPosition(0, new Vector3(0f, 0f, 0f));
            skyBeamCore.SetPosition(1, new Vector3(0f, SkyBeamHeight, 0f));

            skyHelixA = SkillFx.NewLine("OrbitalSkyHelixA", transform, hazardOrange, 0.0075f, false, HelixPts);
            skyHelixA.alignment = LineAlignment.View;
            skyHelixB = SkillFx.NewLine("OrbitalSkyHelixB", transform, amberBright, 0.0060f, false, HelixPts);
            skyHelixB.alignment = LineAlignment.View;

            skyApertureRing = SkillFx.NewCircle("OrbitalSkyAperture", transform, ionCyan, 0.12f, 0.006f, 36);
            skyApertureRing.transform.localPosition = new Vector3(0f, SkyBeamHeight * 0.92f, 0f);

            // =========================================================================
            // 2. VÒM NỔ TỔ ONG LỤC GIÁC 3D NỞ RỘNG (GEODESIC HEXAGONAL SHOCKWAVE DOME)
            // =========================================================================
            var domeRoot = new GameObject("NovaGeodesicDomeRoot");
            domeRoot.transform.SetParent(transform, false);
            domeTrans = domeRoot.transform;
            domeTrans.localScale = Vector3.one * 0.05f;

            var domeMeshGo = SkillFx.BuildSciFiGeodesicDomeMesh(
                "NovaGeodesicHexMesh", domeTrans, 1f, 0.58f, 28, 10, true);
            domeMeshRenderer = domeMeshGo.GetComponent<MeshRenderer>();
            if (domeMeshRenderer != null) domeMeshRenderer.sortingOrder = 5;

            SkillFx.BuildSciFiGeodesicWireframeOverlay(
                "NovaGeodesicWireframe", domeTrans, 1.004f, 0.58f,
                ionCyan, hazardOrange, whiteCore);

            var srUp = SkillFx.NewCircle("DomeShockScanUpper", domeTrans, whiteCore, 0.72f, 0.0055f, 48);
            scanRingUpper = srUp.transform;
            var srLow = SkillFx.NewCircle("DomeShockScanLower", domeTrans, hazardOrange, 0.92f, 0.0065f, 48);
            scanRingLower = srLow.transform;

            // =========================================================================
            // 3. ĐĨA SÓNG XUNG KÍCH ĐỒNG TÂM & VÒNG KHÓA QUỸ ĐẠO TRÊN MẶT NỈ
            // =========================================================================
            var swQuad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            swQuad.name = "NovaFeltShockwaveQuad";
            var swCol = swQuad.GetComponent<Collider>();
            if (swCol != null) Destroy(swCol);
            swQuad.transform.SetParent(transform, false);
            swQuad.transform.localPosition = new Vector3(0f, 0.0005f, 0f);
            swQuad.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            shockwaveQuadTrans = swQuad.transform;
            shockwaveQuadMr = swQuad.GetComponent<MeshRenderer>();
            if (shockwaveQuadMr != null)
            {
                shockwaveQuadMr.sharedMaterial = SkillFx.GetSciFiShockwaveRingsMaterial();
                shockwaveQuadMr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                shockwaveQuadMr.receiveShadows = false;
                shockwaveQuadMr.sortingOrder = 2;
            }

            var retQuad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            retQuad.name = "NovaFeltReticleFlashQuad";
            var retCol = retQuad.GetComponent<Collider>();
            if (retCol != null) Destroy(retCol);
            retQuad.transform.SetParent(transform, false);
            retQuad.transform.localPosition = new Vector3(0f, 0.0002f, 0f);
            retQuad.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            float reticleDiam = (maxRadius / 0.82f) * 2f;
            retQuad.transform.localScale = new Vector3(reticleDiam, reticleDiam, 1f);
            reticleQuadTrans = retQuad.transform;
            reticleQuadMr = retQuad.GetComponent<MeshRenderer>();
            if (reticleQuadMr != null)
            {
                reticleQuadMr.sharedMaterial = SkillFx.GetSciFiOrbitalReticleMaterial();
                reticleQuadMr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                reticleQuadMr.receiveShadows = false;
                reticleQuadMr.sortingOrder = 1;
            }

            ringOuter = SkillFx.NewCircle("BlastRingOuter", transform, ionCyan, 1f, 0.0095f, 64);
            ringMid = SkillFx.NewCircle("BlastRingMid", transform, hazardOrange, 1f, 0.0075f, 56);
            ringInner = SkillFx.NewPolygon("BlastPolyInner", transform, amberBright, 1f, 0.0055f, 12, 15f);
            coreStar = SkillFx.NewStarBurst("CoreEmpStar", transform, whiteCore, 0.15f, 0.048f, 12, 0.0055f);

            // =========================================================================
            // 4. 12 TIA SÉT CAO THẾ EMP 360° & TIA XUNG LỰC TRỰC TIẾP TỚI CÁC BI BỊ HẤT VĂNG
            // =========================================================================
            for (int i = 0; i < empArcs.Length; i++)
            {
                Color arcCol = (i % 3 == 0) ? whiteCore : (i % 2 == 0 ? ionCyan : hazardOrange);
                var lr = SkillFx.NewLine("EmpLightning_" + i, transform, arcCol, 0.0055f, false, ArcPts);
                lr.alignment = LineAlignment.View;
                lr.startWidth = 0.0072f;
                lr.endWidth = 0.0022f;
                empArcs[i] = lr;
            }

            if (blastedWorldPositions != null)
            {
                Vector3 origin = transform.position;
                for (int i = 0; i < blastedWorldPositions.Count; i++)
                {
                    Vector3 rel = blastedWorldPositions[i] - origin;
                    rel.y = 0.024f;
                    if (rel.sqrMagnitude < 0.0001f) continue;
                    targetLocalOffsets.Add(rel);

                    var beamLr = SkillFx.NewLine("DirectKineticIonBeam_" + i, transform, amberBright, 0.0085f, false, ArcPts);
                    beamLr.alignment = LineAlignment.View;
                    beamLr.startWidth = 0.010f;
                    beamLr.endWidth = 0.004f;
                    directTargetBeams.Add(beamLr);
                }
            }
        }

        private void Update()
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            float easeOut = 1f - Mathf.Pow(1f - t, 3.2f);
            float rNow = Mathf.Lerp(0.05f, maxRadius, easeOut);
            float fade = Mathf.Clamp01(1f - Mathf.Pow(t, 1.55f));
            float beamFade = Mathf.Clamp01(1f - Mathf.Pow(t / 0.72f, 1.35f));

            // 1. Cập nhật Cột Laser Quỹ Đạo & 2 Vòng Xoắn Ốc Cam Chiến Thuật
            if (skyBeamOuter != null)
            {
                float wMul = Mathf.Lerp(1.35f, 0.25f, t);
                skyBeamOuter.startWidth = 0.115f * wMul;
                skyBeamOuter.endWidth = 0.085f * wMul;
                SetLineAlpha(skyBeamOuter, 0.46f * beamFade);
            }
            if (skyBeamMid != null)
            {
                float wMul = Mathf.Lerp(1.25f, 0.30f, t);
                skyBeamMid.startWidth = 0.052f * wMul;
                skyBeamMid.endWidth = 0.038f * wMul;
                SetLineAlpha(skyBeamMid, 0.85f * beamFade);
            }
            if (skyBeamCore != null)
            {
                float wMul = Mathf.Lerp(1.20f, 0.18f, t);
                skyBeamCore.startWidth = 0.022f * wMul;
                skyBeamCore.endWidth = 0.015f * wMul;
                SetLineAlpha(skyBeamCore, beamFade);
            }
            if (skyApertureRing != null)
            {
                skyApertureRing.transform.Rotate(0f, 0f, 220f * Time.deltaTime, Space.Self);
                SetLineAlpha(skyApertureRing, 0.88f * beamFade);
            }

            UpdateSkyHelix(skyHelixA, 0f, beamFade, rNow);
            UpdateSkyHelix(skyHelixB, Mathf.PI, beamFade, rNow);

            // 2. Cập nhật Vòm Nổ Tổ Ong Lục Giác 3D nở rộng tới R = 0.38m
            if (domeTrans != null)
            {
                domeTrans.localScale = new Vector3(rNow, rNow, rNow);
                domeTrans.Rotate(0f, 145f * Time.deltaTime, 0f, Space.Self);
            }
            if (domeMeshRenderer != null)
            {
                if (domeProps == null) domeProps = new MaterialPropertyBlock();
                domeMeshRenderer.GetPropertyBlock(domeProps);
                domeProps.SetColor("_Color", new Color(1f, 1f, 1f, fade * 0.95f));
                domeMeshRenderer.SetPropertyBlock(domeProps);
            }
            if (scanRingUpper != null)
            {
                float sweepA = ((elapsed * 2.8f) % 1f);
                float latA = Mathf.Lerp(0.18f, 0.82f, sweepA) * Mathf.PI * 0.5f;
                float rLatA = Mathf.Cos(latA);
                float yLatA = Mathf.Sin(latA) * 0.58f;
                scanRingUpper.localPosition = new Vector3(0f, yLatA, 0f);
                scanRingUpper.localScale = new Vector3(rLatA, rLatA, 1f);
            }
            if (scanRingLower != null)
            {
                float sweepB = ((elapsed * 2.8f + 0.5f) % 1f);
                float latB = Mathf.Lerp(0.12f, 0.78f, sweepB) * Mathf.PI * 0.5f;
                float rLatB = Mathf.Cos(latB);
                float yLatB = Mathf.Sin(latB) * 0.58f;
                scanRingLower.localPosition = new Vector3(0f, yLatB, 0f);
                scanRingLower.localScale = new Vector3(rLatB, rLatB, 1f);
            }

            // 3. Cập nhật Đĩa Sóng Xung Kích Đồng Tâm & Đĩa Khóa Quỹ Đạo 38cm trên mặt nỉ
            if (shockwaveQuadTrans != null)
            {
                float swDiam = rNow * 2.15f;
                shockwaveQuadTrans.localScale = new Vector3(swDiam, swDiam, 1f);
                shockwaveQuadTrans.Rotate(0f, 0f, -95f * Time.deltaTime, Space.Self);
                if (shockwaveQuadMr != null)
                {
                    if (shockwaveQuadProps == null) shockwaveQuadProps = new MaterialPropertyBlock();
                    shockwaveQuadMr.GetPropertyBlock(shockwaveQuadProps);
                    shockwaveQuadProps.SetColor("_Color", new Color(1f, 1f, 1f, fade * 0.94f));
                    shockwaveQuadMr.SetPropertyBlock(shockwaveQuadProps);
                }
            }
            if (reticleQuadTrans != null && reticleQuadMr != null)
            {
                reticleQuadTrans.Rotate(0f, 0f, 38f * Time.deltaTime, Space.Self);
                if (reticleQuadProps == null) reticleQuadProps = new MaterialPropertyBlock();
                reticleQuadMr.GetPropertyBlock(reticleQuadProps);
                reticleQuadProps.SetColor("_Color", new Color(1f, 1f, 1f, fade * 0.86f));
                reticleQuadMr.SetPropertyBlock(reticleQuadProps);
            }

            UpdateRing(ringOuter, rNow, fade);
            UpdateRing(ringMid, rNow * 0.78f, fade);
            UpdateRing(ringInner, rNow * 0.52f, fade);

            if (coreStar != null)
            {
                float starScale = Mathf.Lerp(0.65f, 2.05f, easeOut);
                coreStar.transform.localScale = new Vector3(starScale, starScale, 1f);
                SetLineAlpha(coreStar, fade);
            }

            // 4. Cập nhật 12 tia sét EMP zíc-zắc phóng vòm cầu 360° ra bán kính rNow
            for (int i = 0; i < empArcs.Length; i++)
            {
                var lr = empArcs[i];
                if (lr == null) continue;
                float baseAng = (i / (float)empArcs.Length) * Mathf.PI * 2f + elapsed * 1.9f;
                Vector3 dir = new Vector3(Mathf.Cos(baseAng), 0f, Mathf.Sin(baseAng));
                Vector3 perp = new Vector3(-dir.z, 0f, dir.x);
                for (int p = 0; p < ArcPts; p++)
                {
                    float s = p / (float)(ArcPts - 1);
                    Vector3 pt = dir * (s * rNow);
                    pt.y = 0.005f + Mathf.Sin(s * Mathf.PI) * (rNow * 0.42f) * fade;
                    if (p > 0 && p < ArcPts - 1)
                    {
                        float jitter = Mathf.Sin(Time.time * 62f + i * 3.1f + p * 4.7f) * 0.024f;
                        pt += perp * jitter;
                    }
                    lr.SetPosition(p, pt);
                }
                Color c = lr.startColor;
                c.a = fade;
                lr.startColor = c;
                lr.endColor = new Color(c.r, c.g, c.b, fade * 0.40f);
            }

            // 5. Cập nhật các Tia Xung Lực Trực Tiếp phóng thẳng từ tâm vụ nổ tới các bi bị hất văng
            for (int i = 0; i < directTargetBeams.Count; i++)
            {
                var lr = directTargetBeams[i];
                if (lr == null) continue;
                Vector3 targetRel = targetLocalOffsets[i] * Mathf.Lerp(1f, 1.55f, easeOut);
                Vector3 dir = new Vector3(targetRel.x, 0f, targetRel.z);
                float len = dir.magnitude;
                if (len > 0.001f) dir /= len;
                Vector3 perp = new Vector3(-dir.z, 0f, dir.x);
                for (int p = 0; p < ArcPts; p++)
                {
                    float s = p / (float)(ArcPts - 1);
                    Vector3 pt = Vector3.Lerp(new Vector3(0f, 0.024f, 0f), targetRel, s);
                    if (p > 0 && p < ArcPts - 1)
                    {
                        float jitter = Mathf.Sin(Time.time * 75f + i * 5.1f + p * 3.9f) * 0.016f;
                        pt += perp * jitter;
                        pt.y += Mathf.Cos(Time.time * 68f + p * 4.2f) * 0.010f;
                    }
                    lr.SetPosition(p, pt);
                }
                SetLineAlpha(lr, fade * 0.95f);
            }

            if (t >= 1f) Destroy(gameObject);
        }

        private void UpdateSkyHelix(LineRenderer helix, float phaseOffset, float alpha, float rNow)
        {
            if (helix == null) return;
            float spin = elapsed * 18f + phaseOffset;
            float baseSpiralR = Mathf.Lerp(0.032f, Mathf.Min(0.11f, rNow * 0.35f), 0.5f);
            for (int i = 0; i < HelixPts; i++)
            {
                float u = i / (float)(HelixPts - 1);
                float y = (1f - u) * SkyBeamHeight * 0.92f;
                float r = Mathf.Lerp(0.022f, baseSpiralR * 1.45f, u);
                float ang = spin + u * Mathf.PI * 6.5f;
                helix.SetPosition(i, new Vector3(Mathf.Cos(ang) * r, y, Mathf.Sin(ang) * r));
            }
            SetLineAlpha(helix, alpha * 0.92f);
        }

        private static void SetLineAlpha(LineRenderer lr, float alpha)
        {
            if (lr == null) return;
            Color sc = lr.startColor;
            sc.a = alpha;
            lr.startColor = sc;
            Color ec = lr.endColor;
            ec.a = alpha * 0.65f;
            lr.endColor = ec;
        }

        private static void UpdateRing(LineRenderer lr, float radius, float alpha)
        {
            if (lr == null) return;
            lr.transform.localScale = new Vector3(radius, radius, 1f);
            Color c = lr.startColor;
            c.a = alpha;
            lr.startColor = c;
            lr.endColor = c;
        }
    }

    /// <summary>
    /// Hiệu ứng Phanh Từ Trường Đỏ Hồng Ngọc &amp; Bạc Titan (Crimson-Ruby &amp; Titanium-Silver Electromagnetic Brake Lock 3D):
    /// - 2 Vòng Sóng Hãm Từ Trường thu ngược từ ngoài vào tâm (Imploding Brake Rings)
    /// - Đĩa Phanh Lục Giác / Bát Giác Đỏ Crimson + 4 Cọc Ghim Trọng Lực
    /// - 4 Hàm Kẹp Phanh Thủy Lực Đỏ-Bạc (Caliper Claws) sập mạnh khóa cứng bi cái
    /// - Biểu Tượng Mỏ Neo Hologram 3D giáng xuống đỉnh bi cái
    /// </summary>
    public class SkillMagneticClampAnim : MonoBehaviour
    {
        private float elapsed;
        private const float Duration = 1.15f;
        private readonly Transform[] clamps = new Transform[4];
        private Transform implodeOuter;
        private Transform implodeInner;
        private Transform anchorDrop;
        private LineRenderer[] allLines;

        private void Awake()
        {
            Color crimsonBrake = new Color(1.0f, 0.12f, 0.26f, 1f);
            Color silverTitanium = new Color(0.88f, 0.95f, 1.0f, 1f);
            Color rubyGlow = new Color(1.0f, 0.38f, 0.54f, 1f);

            // 1. Đĩa Phanh Lục Giác & Bát Giác Đỏ-Bạc dưới mặt nỉ
            SkillFx.NewPolygon("TitaniumBrakeOctagon", transform, silverTitanium, 0.082f, 0.0046f, 8, 22.5f);
            for (int i = 0; i < 4; i++)
            {
                float startDeg = i * 90f + 10f;
                SkillFx.NewArc("CrimsonRotorArc_" + i, transform, crimsonBrake, 0.064f, 0.0062f, startDeg, startDeg + 70f, 18);
            }
            SkillFx.NewPolygon("CenterLockHex", transform, crimsonBrake, 0.036f, 0.0045f, 6, 0f);
            SkillFx.NewPolygon("InnerCrossDiamond", transform, silverTitanium, 0.028f, 0.0036f, 4, 45f);

            // 2. Hai Vòng Sóng Hãm Từ Trường Thu Ngược Vào Tâm (Imploding Brake Rings: co từ ngoài vào khóa bi)
            var impOutGo = new GameObject("ImplodeRingOuter");
            impOutGo.transform.SetParent(transform, false);
            SkillFx.NewCircle("RingOut", impOutGo.transform, crimsonBrake, 1f, 0.0055f, 48);
            implodeOuter = impOutGo.transform;

            var impInGo = new GameObject("ImplodeRingInner");
            impInGo.transform.SetParent(transform, false);
            SkillFx.NewPolygon("PolyIn", impInGo.transform, silverTitanium, 1f, 0.0045f, 8, 0f);
            implodeInner = impInGo.transform;

            // 3. Bốn Hàm Kẹp Phanh Thủy Lực Đỏ-Bạc (Crimson-Titanium Caliper Claws) + Cọc Ghim Laser Đỏ ở 4 góc
            for (int i = 0; i < 4; i++)
            {
                float ang = 45f + i * 90f;
                var arm = new GameObject("MagneticClampArm_" + i);
                arm.transform.SetParent(transform, false);
                arm.transform.localRotation = Quaternion.Euler(0f, ang, 0f);

                // Hàm kẹp mũi tên kép hướng thẳng vào tâm bi cái
                SkillFx.NewChevron("OuterTitaniumJaw", arm.transform, silverTitanium, 0.026f, 0.023f, 0.006f).transform.localRotation = Quaternion.Euler(90f, 180f, 0f);
                SkillFx.NewChevron("InnerCrimsonJaw", arm.transform, crimsonBrake, 0.018f, 0.017f, 0.0042f).transform.localRotation = Quaternion.Euler(90f, 180f, 0f);

                // Cọc ghim laser đỏ dựng đứng tại mỗi ngàm kẹp
                var pin = SkillFx.NewLine("BrakeAnchorPin", arm.transform, rubyGlow, 0.0038f, false, 2);
                pin.alignment = LineAlignment.View;
                pin.SetPosition(0, new Vector3(0f, 0f, 0f));
                pin.SetPosition(1, new Vector3(0f, 0.052f, 0f));

                clamps[i] = arm.transform;
            }

            // 4. Biểu Tượng Mỏ Neo Hologram 3D Đỏ-Bạc giáng từ trên xuống khóa đỉnh bi cái
            var anchorGo = SkillFx.BuildHolographicAnchorEmblem("ClampHolographicAnchor", transform, crimsonBrake, silverTitanium, 1.22f);
            anchorDrop = anchorGo.transform;
            anchorDrop.localPosition = new Vector3(0f, 0.115f, 0f);

            allLines = GetComponentsInChildren<LineRenderer>(true);
        }

        private void Update()
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / Duration);

            // Trong 0.15s đầu: 4 hàm kẹp thủy lực lao từ r = 0.115m sập chặt vào r = 0.032m quanh bi cái
            float snapT = Mathf.Clamp01(elapsed / 0.15f);
            float snapEase = 1f - Mathf.Pow(1f - snapT, 3f);
            float dist = Mathf.Lerp(0.115f, 0.032f, snapEase);
            for (int i = 0; i < 4; i++)
            {
                if (clamps[i] == null) continue;
                float rad = (45f + i * 90f) * Mathf.Deg2Rad;
                clamps[i].localPosition = new Vector3(Mathf.Cos(rad) * dist, 0.006f, Mathf.Sin(rad) * dist);
            }

            // Sóng hãm từ trường thu ngược từ ngoài (0.16m) ép chặt vào tâm bi cái (0.030m)
            float implodeT = Mathf.Clamp01(elapsed / 0.28f);
            float impEase = 1f - Mathf.Pow(1f - implodeT, 2.5f);
            if (implodeOuter != null)
            {
                float rOut = Mathf.Lerp(0.165f, 0.034f, impEase);
                implodeOuter.localScale = new Vector3(rOut, rOut, 1f);
            }
            if (implodeInner != null)
            {
                float rIn = Mathf.Lerp(0.130f, 0.028f, impEase);
                implodeInner.localScale = new Vector3(rIn, rIn, 1f);
                implodeInner.Rotate(0f, -180f * Time.deltaTime, 0f, Space.Self);
            }

            // Biểu tượng Mỏ Neo Hologram giáng xuống khóa đỉnh bi cái rồi xoay nhẹ
            if (anchorDrop != null)
            {
                float dropY = Mathf.Lerp(0.115f, 0.044f, snapEase);
                anchorDrop.localPosition = new Vector3(0f, dropY, 0f);
                anchorDrop.Rotate(0f, 110f * Time.deltaTime, 0f, Space.Self);
            }

            float fade = t < 0.68f ? 1f : Mathf.Clamp01((1f - t) / 0.32f);
            if (allLines != null)
            {
                for (int i = 0; i < allLines.Length; i++)
                {
                    var lr = allLines[i];
                    if (lr == null) continue;
                    Color c = lr.startColor;
                    c.a = fade;
                    lr.startColor = c;
                    lr.endColor = c;
                }
            }

            if (t >= 1f) Destroy(gameObject);
        }
    }

    /// <summary>
    /// Hiệu ứng Khiên Chắn Phạt Hóa Giải Lỗi &amp; Hồi Sinh Bi Cái (Skill #12 — Phương Án 1: SACRED AEGIS DOME):
    /// - Pháp Trận Hào Quang Mặt Trời 8 Cánh (ag_resurrection_sunburst.png - 1024x1024) tỏa sáng rực rỡ dưới chân bi cái.
    /// - Cột Sáng Hồi Sinh Thánh Quang 3D Khối Trụ (3-Layer Volumetric Divine Light Pillar Cylinder) cao 42cm giáng thẳng từ trên cao xuống bi cái.
    /// - 28 Mảnh Vỡ Lục Giác Tổ Ong 3D (ag_hex_shard_tile.png + khung viền lục giác 3D) bung vỡ tỏa ra xung quanh cột sáng theo vòm cầu 3D.
    /// - Hệ thống hạt tinh thể ánh sáng Vàng Kim bay bổng lên dọc cột sáng.
    /// </summary>
    public class SkillAegisRescueAnim : MonoBehaviour
    {
        private const int ShardCount = 28;
        private const float Duration = 1.65f;

        private float elapsed;
        private Transform starRoot;
        private Transform sunburstQuadTr;
        private Transform pillarOuterTr;
        private Transform pillarMidTr;
        private Transform pillarCoreTr;
        private Transform risingHaloA;
        private Transform risingHaloB;

        private readonly Transform[] hexShards = new Transform[ShardCount];
        private readonly Vector3[] shardStartPos = new Vector3[ShardCount];
        private readonly Vector3[] shardVel = new Vector3[ShardCount];
        private readonly Vector3[] shardSpin = new Vector3[ShardCount];
        private LineRenderer[] allLines;

        private void Awake()
        {
            Color royalGold = new Color(1.00f, 0.85f, 0.26f, 1f);
            Color warmAmber = new Color(1.00f, 0.68f, 0.14f, 1f);
            Color celestialCyan = new Color(0.20f, 0.94f, 1.00f, 1f);
            Color whitePure = new Color(1.00f, 0.99f, 0.92f, 1f);

            // 1. Pháp Trận Hào Quang Mặt Trời 8 Cánh (ag_resurrection_sunburst.png) nở rộng dưới mặt nỉ
            var sigil = new GameObject("OctagramRescueSunburstSigil");
            sigil.transform.SetParent(transform, false);
            starRoot = sigil.transform;

            var sunQuad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            sunQuad.name = "ResurrectionSunburstQuad";
            var sCol = sunQuad.GetComponent<Collider>();
            if (sCol != null) Destroy(sCol);
            sunQuad.transform.SetParent(sigil.transform, false);
            sunQuad.transform.localPosition = new Vector3(0f, 0.001f, 0f);
            sunQuad.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            sunQuad.transform.localScale = new Vector3(0.245f, 0.245f, 1f);
            var sMr = sunQuad.GetComponent<MeshRenderer>();
            if (sMr != null)
            {
                sMr.sharedMaterial = SkillFx.GetAegisResurrectionSunburstMaterial();
                sMr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                sMr.receiveShadows = false;
                sMr.sortingOrder = 3;
            }
            sunburstQuadTr = sunQuad.transform;

            SkillFx.NewStarBurst("Star8OuterGold", sigil.transform, royalGold, 0.108f, 0.046f, 8, 0.0042f);
            SkillFx.NewStarBurst("Star8InnerWhite", sigil.transform, whitePure, 0.082f, 0.035f, 8, 0.0028f, 22.5f);
            SkillFx.NewCircle("SacredOuterGoldRim", sigil.transform, royalGold, 0.102f, 0.0040f, 52);
            SkillFx.NewCircle("SacredInnerCyanRim", sigil.transform, celestialCyan, 0.068f, 0.0028f, 44);

            // 2. Cột Sáng Hồi Sinh Thánh Quang 3D Khối Trụ (3-Layer Volumetric Divine Light Pillar Cylinder) giáng từ trên cao xuống bi cái
            var pillarRoot = new GameObject("DivineVolumetricLightPillar3D");
            pillarRoot.transform.SetParent(transform, false);

            var cylOuter = SkillFx.BuildVolumetricOpenCylinder(
                "DivinePillarOuterAura", pillarRoot.transform,
                0.064f, 0.082f, 0.42f,
                royalGold, warmAmber, royalGold,
                0.52f, 0.28f, 0.0f, 36, 12, 4);
            pillarOuterTr = cylOuter.transform;

            var cylMid = SkillFx.BuildVolumetricOpenCylinder(
                "DivinePillarMidBeam", pillarRoot.transform,
                0.042f, 0.048f, 0.40f,
                whitePure, royalGold, warmAmber,
                0.78f, 0.46f, 0.0f, 36, 12, 5);
            pillarMidTr = cylMid.transform;

            var cylCore = SkillFx.BuildVolumetricOpenCylinder(
                "DivinePillarWhiteGoldCore", pillarRoot.transform,
                0.025f, 0.028f, 0.38f,
                whitePure, whitePure, royalGold,
                0.95f, 0.64f, 0.0f, 32, 10, 6);
            pillarCoreTr = cylCore.transform;

            // 8 Tia Thánh Quang Dọc (Vertical God-Rays) chạy dọc theo thành cột sáng
            for (int i = 0; i < 8; i++)
            {
                float a = i * (Mathf.PI * 2f / 8f);
                float r = 0.036f;
                Color beamCol = (i % 2 == 0) ? whitePure : royalGold;
                var beam = SkillFx.NewLine("GodRayBeam_" + i, pillarRoot.transform, beamCol, 0.0065f, false, 2);
                beam.alignment = LineAlignment.View;
                beam.startWidth = 0.0072f;
                beam.endWidth = 0.0016f;
                beam.SetPosition(0, new Vector3(Mathf.Cos(a) * r, 0.002f, Mathf.Sin(a) * r));
                beam.SetPosition(1, new Vector3(Mathf.Cos(a) * (r * 0.72f), 0.34f, Mathf.Sin(a) * (r * 0.72f)));
            }

            // Hai Vòng Thánh Quang dâng lên dọc cột sáng
            var haloGoA = new GameObject("RisingSacredHaloA");
            haloGoA.transform.SetParent(transform, false);
            SkillFx.NewCircle("HaloGoldOuter", haloGoA.transform, royalGold, 0.058f, 0.0042f, 44);
            SkillFx.NewCircle("HaloWhiteInner", haloGoA.transform, whitePure, 0.046f, 0.0024f, 40);
            risingHaloA = haloGoA.transform;

            var haloGoB = new GameObject("RisingSacredHaloB");
            haloGoB.transform.SetParent(transform, false);
            SkillFx.NewPolygon("HaloHexCyan", haloGoB.transform, celestialCyan, 0.064f, 0.0036f, 6, 30f);
            risingHaloB = haloGoB.transform;

            // 3. 28 Mảnh Khiên Lục Giác Tổ Ong 3D (Shattered Hexagonal Shield Shards — ag_hex_shard_tile.png)
            // Phân bố thành 3 tầng vòm cầu xung quanh cột sáng, xen kẽ Xanh Thánh Quang & Vàng Hoàng Gia giống hệt 100% ảnh mẫu!
            Material shardMat = SkillFx.GetAegisHexShardTileMaterial();
            int idx = 0;
            int[] ringCounts = { 11, 10, 7 };
            float[] ringElevDeg = { 22f, 46f, 68f };
            float[] ringStartR = { 0.056f, 0.054f, 0.048f };

            for (int ring = 0; ring < ringCounts.Length; ring++)
            {
                int cnt = ringCounts[ring];
                float elevRad = ringElevDeg[ring] * Mathf.Deg2Rad;
                float cosE = Mathf.Cos(elevRad);
                float sinE = Mathf.Sin(elevRad);
                float baseR = ringStartR[ring];

                for (int s = 0; s < cnt && idx < ShardCount; s++, idx++)
                {
                    float azim = (s + (ring % 2) * 0.5f) * (Mathf.PI * 2f / cnt);
                    Vector3 normalDir = new Vector3(Mathf.Cos(azim) * cosE, sinE, Mathf.Sin(azim) * cosE).normalized;
                    Vector3 initPos = new Vector3(normalDir.x * baseR, 0.014f + normalDir.y * baseR * 0.95f, normalDir.z * baseR);

                    var shardGo = new GameObject("AegisHexShard3D_" + idx);
                    shardGo.transform.SetParent(transform, false);
                    shardGo.transform.localPosition = initPos;
                    shardGo.transform.localRotation = Quaternion.LookRotation(normalDir, Vector3.up);

                    // Tấm Quad phủ Texture mảnh vỡ lục giác 3D ag_hex_shard_tile.png
                    var tileQuad = GameObject.CreatePrimitive(PrimitiveType.Quad);
                    tileQuad.name = "HexTileQuad_" + idx;
                    var tCol = tileQuad.GetComponent<Collider>();
                    if (tCol != null) Destroy(tCol);
                    tileQuad.transform.SetParent(shardGo.transform, false);
                    tileQuad.transform.localPosition = Vector3.zero;
                    tileQuad.transform.localRotation = Quaternion.identity;
                    float tileSize = Mathf.Lerp(0.024f, 0.018f, ring * 0.35f);
                    tileQuad.transform.localScale = new Vector3(tileSize, tileSize, 1f);
                    var tMr = tileQuad.GetComponent<MeshRenderer>();
                    if (tMr != null)
                    {
                        tMr.sharedMaterial = shardMat;
                        tMr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                        tMr.receiveShadows = false;
                        tMr.sortingOrder = 7;
                    }

                    // Viền lục giác phát sáng sắc nét bao quanh từng mảnh khiên vỡ (xen kẽ Cyan và Gold)
                    bool isGoldShard = ((idx + ring) % 2 == 0);
                    Color rimCol = isGoldShard ? royalGold : celestialCyan;
                    var hexRim = SkillFx.NewPolygon("ShardHexRim", shardGo.transform, rimCol, tileSize * 0.44f, 0.0022f, 6, 30f);
                    hexRim.transform.localRotation = Quaternion.identity;
                    var hexCore = SkillFx.NewPolygon("ShardHexInner", shardGo.transform, whitePure, tileSize * 0.28f, 0.0012f, 6, 30f);
                    hexCore.transform.localRotation = Quaternion.identity;

                    hexShards[idx] = shardGo.transform;
                    shardStartPos[idx] = initPos;
                    float outSpeed = Mathf.Lerp(0.11f, 0.19f, ((idx * 7) % 11) / 10f);
                    shardVel[idx] = new Vector3(normalDir.x * outSpeed, (0.08f + normalDir.y * 0.12f), normalDir.z * outSpeed);
                    shardSpin[idx] = new Vector3(
                        ((idx % 2 == 0) ? 1f : -1f) * (140f + (idx * 19) % 120),
                        ((idx % 3 == 0) ? -1f : 1f) * (160f + (idx * 23) % 140),
                        95f);
                }
            }

            // 4. Hệ thống Hạt Tinh Thể Ánh Sáng Vàng Kim bay lên dọc Cột Sáng Hồi Sinh (Golden Sparkle Particles)
            var psGo = new GameObject("AegisDivineSparkles");
            psGo.transform.SetParent(transform, false);
            psGo.transform.localPosition = new Vector3(0f, 0.01f, 0f);
            var ps = psGo.AddComponent<ParticleSystem>();
            var psRen = psGo.GetComponent<ParticleSystemRenderer>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = ps.main;
            main.duration = 1.2f;
            main.loop = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.55f, 1.25f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.18f, 0.48f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.007f, 0.015f);
            main.gravityModifier = -0.15f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.playOnAwake = false;

            var grad = new Gradient();
            grad.SetKeys(
                new[]
                {
                    new GradientColorKey(whitePure, 0f),
                    new GradientColorKey(royalGold, 0.45f),
                    new GradientColorKey(celestialCyan, 1f)
                },
                new[]
                {
                    new GradientAlphaKey(0f, 0f),
                    new GradientAlphaKey(1f, 0.18f),
                    new GradientAlphaKey(0.85f, 0.72f),
                    new GradientAlphaKey(0f, 1f)
                });
            main.startColor = new ParticleSystem.MinMaxGradient(grad);

            var emission = ps.emission;
            emission.rateOverTime = 24f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 36) });

            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 18f;
            shape.radius = 0.055f;
            shape.rotation = new Vector3(-90f, 0f, 0f);

            if (psRen != null)
            {
                psRen.renderMode = ParticleSystemRenderMode.Billboard;
                psRen.sharedMaterial = SkillFx.GetOverdriveSparkParticleMaterial();
                psRen.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                psRen.receiveShadows = false;
                psRen.sortingOrder = 8;
            }
            ps.Play();

            allLines = GetComponentsInChildren<LineRenderer>(true);
        }

        private void Update()
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / Duration);
            float ease = 1f - Mathf.Pow(1f - t, 3f);

            if (starRoot != null)
            {
                starRoot.Rotate(0f, 72f * Time.deltaTime, 0f, Space.Self);
                float s = Mathf.Lerp(0.58f, 1.28f, ease);
                starRoot.localScale = new Vector3(s, 1f, s);
            }

            if (sunburstQuadTr != null)
            {
                float pulse = 0.245f * (1f + 0.08f * Mathf.Sin(elapsed * 14f));
                sunburstQuadTr.localScale = new Vector3(pulse, pulse, 1f);
            }

            // Cột sáng hồi sinh xoay nhẹ và thu hẹp thanh thoát khi t tiến về 1
            float pillarFadeWidth = t < 0.65f ? Mathf.Lerp(0.85f, 1.08f, t / 0.65f) : Mathf.Lerp(1.08f, 0.15f, (t - 0.65f) / 0.35f);
            if (pillarOuterTr != null)
            {
                pillarOuterTr.Rotate(0f, -90f * Time.deltaTime, 0f, Space.Self);
                pillarOuterTr.localScale = new Vector3(pillarFadeWidth, 1f, pillarFadeWidth);
            }
            if (pillarMidTr != null)
            {
                pillarMidTr.Rotate(0f, 140f * Time.deltaTime, 0f, Space.Self);
                pillarMidTr.localScale = new Vector3(pillarFadeWidth, 1f, pillarFadeWidth);
            }
            if (pillarCoreTr != null)
            {
                pillarCoreTr.localScale = new Vector3(pillarFadeWidth, 1f, pillarFadeWidth);
            }

            if (risingHaloA != null)
            {
                risingHaloA.localPosition = new Vector3(0f, Mathf.Lerp(0.008f, 0.28f, ease), 0f);
                risingHaloA.Rotate(0f, -180f * Time.deltaTime, 0f, Space.Self);
            }
            if (risingHaloB != null)
            {
                float uB = Mathf.Clamp01((elapsed - 0.12f) / (Duration * 0.85f));
                risingHaloB.localPosition = new Vector3(0f, Mathf.Lerp(0.006f, 0.22f, 1f - Mathf.Pow(1f - uB, 2.5f)), 0f);
                risingHaloB.Rotate(0f, 160f * Time.deltaTime, 0f, Space.Self);
            }

            // Cập nhật 28 mảnh khiên lục giác 3D bung vỡ ra xung quanh cột sáng rồi lơ lửng chậm lại
            float shardMoveEase = 1f - Mathf.Pow(1f - t, 2.4f);
            float shardScale = t < 0.72f ? 1f : Mathf.Clamp01((1f - t) / 0.28f);
            for (int i = 0; i < ShardCount; i++)
            {
                var sh = hexShards[i];
                if (sh == null) continue;
                sh.localPosition = shardStartPos[i] + shardVel[i] * (shardMoveEase * 0.62f);
                sh.Rotate(shardSpin[i] * (Time.deltaTime * (1f - t * 0.55f)), Space.Self);
                sh.localScale = Vector3.one * shardScale;
            }

            float fade = t < 0.60f ? 1f : Mathf.Clamp01((1f - t) / 0.40f);
            if (allLines != null)
            {
                for (int i = 0; i < allLines.Length; i++)
                {
                    var lr = allLines[i];
                    if (lr == null) continue;
                    Color c = lr.startColor;
                    c.a = fade;
                    lr.startColor = c;
                    lr.endColor = c;
                }
            }

            if (t >= 1f) Destroy(gameObject);
        }
    }

    /// <summary>
    /// Hiệu ứng Sương Mù Ảo Ảnh 3D trên mặt bàn bida (SkillMirageTableFogAnim):
    /// Bao phủ chuẩn xác toàn bộ chiều dài bàn (trục X: -0.94m -> +0.94m) và chiều rộng bàn (trục Z: -0.38m -> +0.38m),
    /// kết hợp 18 đám mây khói sương 3D (Volumetric Perlin Smoke Quads) + ParticleSystem khói tím bồng bềnh
    /// + 10 cụm xoáy sương tím bán trong suốt + 6 dải lụa sương mù uốn lượn mềm mại.
    /// </summary>
    public class SkillMirageTableFogAnim : MonoBehaviour
    {
        private readonly Transform[] mistClouds = new Transform[10];
        private readonly Vector3[] cloudBasePos = new Vector3[10];
        private readonly Transform[] smokePuffs = new Transform[18];
        private readonly Vector3[] puffBasePos = new Vector3[18];
        private readonly float[] puffBaseScale = new float[18];
        private readonly LineRenderer[] mistRibbons = new LineRenderer[6];
        private const int RibbonPts = 32;

        public void Init()
        {
            Color purpleMist = new Color(0.74f, 0.36f, 1.0f, 0.34f);
            Color lavenderSoft = new Color(0.86f, 0.56f, 1.0f, 0.30f);
            Color violetDeep = new Color(0.56f, 0.20f, 0.94f, 0.36f);

            // 1. Mười tám đám mây khói sương 3D (Volumetric Soft Smoke Cloud Quads) phủ đều khắp mặt bàn (X dài, Z rộng)
            for (int i = 0; i < smokePuffs.Length; i++)
            {
                int col = i % 6; // 6 cột dọc theo chiều dài X (-0.82m -> +0.82m)
                int row = i / 6; // 3 hàng ngang theo chiều rộng Z (-0.27m -> +0.27m)
                float bx = Mathf.Lerp(-0.82f, 0.82f, col / 5f) + ((row % 2 == 0) ? 0.04f : -0.04f);
                float bz = Mathf.Lerp(-0.27f, 0.27f, row / 2f) + ((col % 2 == 0) ? 0.03f : -0.03f);
                float by = 0.008f + (i % 4) * 0.0045f;

                var puff = GameObject.CreatePrimitive(PrimitiveType.Quad);
                puff.name = "VolumetricSmokeCloud_" + i;
                var colComp = puff.GetComponent<Collider>();
                if (colComp != null) Destroy(colComp);
                puff.transform.SetParent(transform, false);

                puffBasePos[i] = new Vector3(bx, by, bz);
                puff.transform.localPosition = puffBasePos[i];
                puff.transform.localRotation = Quaternion.Euler(90f, (i * 47f) % 360f, 0f);
                float sc = 0.52f + (i % 3) * 0.11f;
                puffBaseScale[i] = sc;
                puff.transform.localScale = new Vector3(sc * 1.18f, sc * 0.92f, 1f);

                var mr = puff.GetComponent<MeshRenderer>();
                if (mr != null)
                {
                    Color smokeTint = (i % 3 == 0)
                        ? new Color(0.78f, 0.42f, 1.0f, 0.38f)
                        : (i % 3 == 1)
                            ? new Color(0.64f, 0.26f, 0.96f, 0.34f)
                            : new Color(0.88f, 0.58f, 1.0f, 0.32f);
                    mr.sharedMaterial = SkillFx.GetSoftSmokeCloudMaterial(smokeTint);
                    mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    mr.receiveShadows = false;
                }
                smokePuffs[i] = puff.transform;
            }

            // 2. Hệ thống hạt khói sương 3D (ParticleSystem) tỏa mây tím lững lờ trên toàn bộ thảm nỉ
            var psGo = new GameObject("MirageVolumetricSmokeParticles");
            psGo.transform.SetParent(transform, false);
            psGo.transform.localPosition = new Vector3(0f, 0.014f, 0f);
            var ps = psGo.AddComponent<ParticleSystem>();
            var psRen = psGo.GetComponent<ParticleSystemRenderer>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = ps.main;
            main.loop = true;
            main.playOnAwake = true;
            main.duration = 6f;
            main.prewarm = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(3.2f, 4.8f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.015f, 0.045f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.36f, 0.58f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(0.72f, 0.34f, 1.0f, 0.28f),
                new Color(0.88f, 0.56f, 1.0f, 0.24f));
            main.maxParticles = 48;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;

            var emission = ps.emission;
            emission.rateOverTime = 11f;

            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Box;
            // Trục X là chiều dài bàn (1.76m), trục Z là chiều rộng lòng bàn (0.68m)
            shape.scale = new Vector3(1.76f, 0.02f, 0.68f);

            var colOverLife = ps.colorOverLifetime;
            colOverLife.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[]
                {
                    new GradientColorKey(new Color(0.70f, 0.34f, 1.0f), 0f),
                    new GradientColorKey(new Color(0.84f, 0.52f, 1.0f), 0.5f),
                    new GradientColorKey(new Color(0.62f, 0.24f, 0.95f), 1f)
                },
                new[]
                {
                    new GradientAlphaKey(0f, 0f),
                    new GradientAlphaKey(0.32f, 0.25f),
                    new GradientAlphaKey(0.30f, 0.75f),
                    new GradientAlphaKey(0f, 1f)
                });
            colOverLife.color = new ParticleSystem.MinMaxGradient(grad);

            if (psRen != null)
            {
                psRen.renderMode = ParticleSystemRenderMode.HorizontalBillboard;
                psRen.sharedMaterial = SkillFx.GetSoftSmokeCloudMaterial(new Color(0.82f, 0.48f, 1.0f, 0.36f));
                psRen.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                psRen.receiveShadows = false;
            }
            ps.Play();

            // 3. Mười cụm vòng xoáy sương tím bán trong suốt trải đều suốt chiều dài bàn (trục X: -0.80m -> +0.80m, trục Z: -0.26m -> +0.26m)
            Vector3[] offsets =
            {
                new Vector3(-0.80f, 0.005f, -0.25f),
                new Vector3(-0.78f, 0.006f,  0.25f),
                new Vector3(-0.42f, 0.005f, -0.22f),
                new Vector3(-0.38f, 0.006f,  0.24f),
                new Vector3(-0.04f, 0.005f, -0.26f),
                new Vector3( 0.04f, 0.006f,  0.26f),
                new Vector3( 0.40f, 0.005f, -0.24f),
                new Vector3( 0.44f, 0.006f,  0.22f),
                new Vector3( 0.78f, 0.005f, -0.25f),
                new Vector3( 0.80f, 0.006f,  0.25f),
            };

            Material softSpiralMat = SkillFx.UnlitAlphaMaterial(new Color(0.80f, 0.46f, 1.0f, 0.30f));

            for (int i = 0; i < mistClouds.Length; i++)
            {
                var cloud = new GameObject("MirageMistWisp_" + i);
                cloud.transform.SetParent(transform, false);
                cloudBasePos[i] = offsets[i];
                cloud.transform.localPosition = offsets[i];

                float rOuter = 0.16f + (i % 3) * 0.025f;
                Color cA = (i % 2 == 0) ? lavenderSoft : purpleMist;
                Color cB = (i % 2 == 0) ? purpleMist : violetDeep;

                var spA = SkillFx.NewAccretionSpiral("MistSpiralA", cloud.transform, cA, cB, rOuter * 0.22f, rOuter, 0.011f, 0.003f, i * 1.1f, 1.15f, 32);
                var spB = SkillFx.NewAccretionSpiral("MistSpiralB", cloud.transform, cB, cA, rOuter * 0.18f, rOuter * 0.85f, 0.009f, 0.0025f, i * 1.1f + Mathf.PI, 1.15f, 32);
                spA.sharedMaterial = softSpiralMat;
                spB.sharedMaterial = softSpiralMat;

                cloud.AddComponent<SkillSpin>().degreesPerSecond = (i % 2 == 0 ? 1f : -1f) * (22f + (i % 3) * 7f);
                mistClouds[i] = cloud.transform;
            }

            // 4. Sáu dải lụa sương mù tím nhạt chạy dọc suốt chiều dài bàn X (-0.94m -> +0.94m), nằm gọn trong băng Z (-0.34m -> +0.34m)
            for (int r = 0; r < mistRibbons.Length; r++)
            {
                Color rc = (r % 2 == 0) ? lavenderSoft : purpleMist;
                var lr = SkillFx.NewLine("MirageRibbon_" + r, transform, rc, 0.013f, false, RibbonPts);
                lr.sharedMaterial = softSpiralMat;
                lr.startWidth = 0.004f;
                lr.endWidth = 0.014f;
                mistRibbons[r] = lr;
            }
        }

        private void Update()
        {
            float t = Time.time;

            // Chuyển động trôi bồng bềnh của 18 đám mây khói sương 3D trong lòng bàn
            for (int i = 0; i < smokePuffs.Length; i++)
            {
                var p = smokePuffs[i];
                if (p == null) continue;
                Vector3 bp = puffBasePos[i];
                float dx = Mathf.Sin(t * (0.42f + (i % 4) * 0.07f) + i * 1.3f) * 0.075f;
                float dz = Mathf.Cos(t * (0.38f + (i % 3) * 0.08f) + i * 1.9f) * 0.055f;
                p.localPosition = new Vector3(
                    Mathf.Clamp(bp.x + dx, -0.92f, 0.92f),
                    bp.y + 0.003f * Mathf.Sin(t * 1.4f + i),
                    Mathf.Clamp(bp.z + dz, -0.35f, 0.35f));
                p.Rotate(0f, 0f, (i % 2 == 0 ? 9f : -9f) * Time.deltaTime, Space.Self);
                float pulse = 1f + 0.08f * Mathf.Sin(t * 1.6f + i * 0.9f);
                float sc = puffBaseScale[i] * pulse;
                p.localScale = new Vector3(sc * 1.18f, sc * 0.92f, 1f);
            }

            // Chuyển động 10 cụm xoáy sương giữ nghiêm ngặt trong phạm vi băng bàn
            for (int i = 0; i < mistClouds.Length; i++)
            {
                var tr = mistClouds[i];
                if (tr == null) continue;
                Vector3 bp = cloudBasePos[i];
                float dx = Mathf.Sin(t * (0.58f + i * 0.06f) + i * 1.4f) * 0.065f;
                float dz = Mathf.Cos(t * (0.48f + i * 0.05f) + i * 2.1f) * 0.045f;
                tr.localPosition = new Vector3(
                    Mathf.Clamp(bp.x + dx, -0.88f, 0.88f),
                    bp.y + 0.002f * Mathf.Sin(t * 1.8f + i),
                    Mathf.Clamp(bp.z + dz, -0.31f, 0.31f));
            }

            // 6 dải lụa sương trải dọc toàn bộ trục dài X (-0.94m đến +0.94m) và chỉ uốn nhẹ theo trục ngang Z (-0.38m đến +0.38m)
            for (int r = 0; r < mistRibbons.Length; r++)
            {
                var lr = mistRibbons[r];
                if (lr == null) continue;
                float zCenter = Mathf.Lerp(-0.33f, 0.33f, r / (float)(mistRibbons.Length - 1));
                float dir = (r % 2 == 0) ? 1f : -1f;
                for (int p = 0; p < RibbonPts; p++)
                {
                    float u = p / (float)(RibbonPts - 1);
                    float x = Mathf.Lerp(-0.94f, 0.94f, u);
                    float zWave = Mathf.Sin(u * Mathf.PI * 2.6f + t * 1.25f * dir + r * 1.3f) * 0.048f;
                    float yWave = 0.006f + 0.006f * Mathf.Sin(u * Mathf.PI + t * 1.7f + r);
                    lr.SetPosition(p, new Vector3(x, yWave, Mathf.Clamp(zCenter + zWave, -0.39f, 0.39f)));
                }
            }
        }
    }

    /// <summary>
    /// Hiệu ứng 3D Lỗ Hút Từ Tính (Skill #08 - MagneticPocket) phiên bản BÃO SẤM ĐIỆN TỪ (Electric Storm) cho cả 6 lỗ bida:
    /// - Bảng màu Điện Từ (Indigo Violet #4828F0 + Electric Blue #1E90FF + Ice Cyan #73F5FF + Lõi Trắng Sét).
    /// - Vùng Ảnh Hưởng Phạm Vi Hút 24cm Động trên mặt nỉ (dùng NewFlatLine hướng thẳng mặt phẳng lên +Y nên cực kỳ sắc nét và rực rỡ):
    ///   + Vành Ranh Giới Kép phát sáng + Vành Hồ Quang Điện Bò Quanh Rìa 23.2cm (Perimeter Crackling Lightning)
    ///   + 4 Tia Sét Xuyên Tâm (Continuous Radial Lightning Arcs) phóng liên tục từ vành ngoài hút thẳng vào miệng lỗ
    ///   + Tia Quét Radar (Sweep Beam &amp; 3 vệt đuôi mờ) + 3 Đường Xoáy Hút Xoắn Ốc + 6 Sóng Hút Gia Tốc + 2 Làn Mũi Tên Chevron (>>>) + 6 Tia Lửa Điện trên nỉ.
    /// - Sấm Sét 3D quanh miệng lỗ: 3 Hồ Quang Điện bò lách tách quanh vòng nhẫn nổi + 2 Tia Sét Đánh Xuống Liên Tục
    ///   từ vòng nhẫn nổi (+6.4cm) xuống mặt nỉ kèm vòng xung kích loe sáng tại điểm chạm.
    /// - Khi bi mục tiêu lọt vào vùng hút: Phóng Chùm 6 Nhánh Tia Sét Điện Từ Zíc-Zắc kéo bi + Lồng Điện Hồ Quang (Electric Cage 4 vòng)
    ///   ôm sát bề mặt viên bi đang bị hút về lỗ!
    /// </summary>
    public class SkillPocketMagnetVortex : MonoBehaviour
    {
        private BallManager ballManager;
        private int pocketId;
        private Vector3 pocketPos;
        private Vector3 mouthPos;
        private Vector3 normalIntoTable;
        private float clothY;
        private float sectorHalfAngleDeg;

        private Transform elevatedRingRoot;
        private Transform funnelSpinRoot;
        private Transform aoeRoot;
        private MeshRenderer sectorMeshRenderer;
        private MaterialPropertyBlock sectorPropBlock;
        private LineRenderer outerBoundaryArc;
        private LineRenderer outerBoundaryCore;
        private LineRenderer perimeterLightningArc;
        private readonly LineRenderer[] chevronLanes = new LineRenderer[8]; // 2 làn x 4 mũi tên >>>
        private readonly LineRenderer[] suctionArcs = new LineRenderer[6];

        // Hiệu ứng động trên mặt nỉ (Radial Lightning Bolts + Radar Sweep + Spiral Streamlines + Cloth Micro-Sparks)
        private readonly LineRenderer[] clothRadialBolts = new LineRenderer[4];
        private readonly LineRenderer[] clothRadialCores = new LineRenderer[4];
        private readonly LineRenderer[] radarSweepRays = new LineRenderer[4];
        private readonly LineRenderer[] spiralStreams = new LineRenderer[3];
        private readonly LineRenderer[] clothSparks = new LineRenderer[6];
        private const int RadialBoltPts = 16;
        private const int PerimeterLightningPts = 36;
        private const int SpiralPts = 22;
        private const int SparkPts = 5;

        // Hiệu ứng sấm sét 3D quanh miệng lỗ (Crawling Ring Arcs + 2 Tia Sét Đánh Xuống Liên Tục)
        private readonly LineRenderer[] crawlingRingArcs = new LineRenderer[3];
        private const int RingArcPts = 14;
        private readonly LineRenderer[] strikeBoltMains = new LineRenderer[2];
        private readonly LineRenderer[] strikeBoltCores = new LineRenderer[2];
        private readonly LineRenderer[] strikeBoltBranches = new LineRenderer[2];
        private readonly LineRenderer[] strikeImpactRings = new LineRenderer[2];
        private readonly float[] nextStrikeTimes = new float[2];
        private readonly float[] strikeActiveTimers = new float[2];
        private readonly Vector3[] strikeStartLocals = new Vector3[2];
        private readonly Vector3[] strikeEndLocals = new Vector3[2];
        private readonly Vector3[] strikeBranchEndLocals = new Vector3[2];
        private const int StrikeBoltPts = 14;
        private const int StrikeBranchPts = 7;
        private const float StrikeDuration = 0.28f;

        // Hiệu ứng kéo bi bằng luồng điện + Lồng điện bao quanh bi mục tiêu
        private readonly LineRenderer[] lightningStrands = new LineRenderer[6];
        private readonly LineRenderer[] ballCageArcs = new LineRenderer[4];
        private Transform targetLockRing;
        private const int LightningPts = 22;
        private const int BallCagePts = 14;

        private static readonly Color IndigoPole = new Color(0.32f, 0.18f, 0.96f, 1f);   // #522EF5
        private static readonly Color ElectricBlue = new Color(0.14f, 0.62f, 1.0f, 1f);  // #249EFF
        private static readonly Color IceCyan = new Color(0.48f, 0.97f, 1.0f, 1f);       // #7AF7FF
        private static readonly Color WhiteCore = new Color(0.96f, 0.99f, 1.0f, 1f);

        private static void SetFlatPt(LineRenderer lr, int idx, float x, float z, float yOffset = 0.002f)
        {
            // Do NewFlatLine đã xoay localRotation = Euler(90, 0, 0):
            // local X = ngang, local Y = tiến về +Z của parent, local Z = -Y của parent (nên truyền -yOffset để nổi lên trên mặt nỉ)
            lr.SetPosition(idx, new Vector3(x, z, -yOffset));
        }

        public void Init(BallManager bm, int pId, Vector3 pPos, Vector3 mPos, Vector3 nIn, float cY)
        {
            ballManager = bm;
            pocketId = pId;
            pocketPos = pPos;
            mouthPos = mPos;
            normalIntoTable = nIn.sqrMagnitude > 0.001f ? nIn.normalized : Vector3.forward;
            normalIntoTable.y = 0f;
            normalIntoTable.Normalize();
            clothY = cY;

            bool isCorner = (pocketId != 2 && pocketId != 3);
            sectorHalfAngleDeg = isCorner ? 43.5f : 84.0f;

            // Khởi tạo thời điểm đánh sét liên tục cho 2 kênh sét của mỗi lỗ
            nextStrikeTimes[0] = Time.time + 0.05f + (pocketId * 0.11f) % 0.35f;
            nextStrikeTimes[1] = Time.time + 0.22f + (pocketId * 0.17f) % 0.40f;

            // 1. VÒNG TỪ TRƯỜNG ĐIỆN TỪ NÂNG CAO (+6.4cm trên mặt nỉ, nổi vượt lên trên thành băng & miệng lỗ)
            elevatedRingRoot = new GameObject("ElevatedDualPoleRing").transform;
            elevatedRingRoot.SetParent(transform, false);
            elevatedRingRoot.localPosition = new Vector3(0f, 0.064f, 0f);

            var upperDiscGo = new GameObject("UpperMagneticDisc");
            upperDiscGo.transform.SetParent(elevatedRingRoot, false);
            var df = upperDiscGo.AddComponent<MeshFilter>();
            var dr = upperDiscGo.AddComponent<MeshRenderer>();
            df.sharedMesh = SkillFx.BuildDiscMesh(0.072f, 0.098f, 36);
            dr.sharedMaterial = SkillFx.UnlitAlphaMaterial(new Color(0.18f, 0.68f, 1.0f, 0.52f));
            dr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            SkillFx.NewArc("TopBluePoleArc", elevatedRingRoot, ElectricBlue, 0.092f, 0.0090f, 6f, 174f, 28);
            SkillFx.NewArc("TopCyanPoleArc", elevatedRingRoot, IceCyan, 0.092f, 0.0090f, 186f, 354f, 28);
            SkillFx.NewArc("InnerIndigoRim", elevatedRingRoot, Color.Lerp(IndigoPole, ElectricBlue, 0.5f), 0.076f, 0.0052f, 10f, 170f, 24);
            SkillFx.NewArc("InnerCyanRim", elevatedRingRoot, Color.Lerp(IceCyan, WhiteCore, 0.55f), 0.076f, 0.0052f, 190f, 350f, 24);
            SkillFx.NewCircle("OuterGlowHalo", elevatedRingRoot, WhiteCore, 0.103f, 0.0036f, 36);

            // 3 Hồ quang điện bò lách tách quanh chu vi vòng nhẫn nổi (dùng NewViewLine localSpace = false để đi theo vòng nhẫn!)
            for (int a = 0; a < crawlingRingArcs.Length; a++)
            {
                Color arcC = (a == 0) ? WhiteCore : (a == 1 ? IceCyan : ElectricBlue);
                var rArc = SkillFx.NewViewLine("CrawlingRingArc_" + a, elevatedRingRoot, arcC, 0.0050f, false, RingArcPts);
                crawlingRingArcs[a] = rArc;
            }

            var midRing = new GameObject("MidCounterRing").transform;
            midRing.SetParent(transform, false);
            midRing.localPosition = new Vector3(0f, 0.048f, 0f);
            SkillFx.NewArc("MidIndigoArc", midRing, IndigoPole, 0.078f, 0.0058f, 190f, 350f, 22);
            SkillFx.NewArc("MidCyanArc", midRing, IceCyan, 0.078f, 0.0058f, 10f, 170f, 22);
            midRing.gameObject.AddComponent<SkillSpin>().degreesPerSecond = 165f;

            // 2. PHỄU XOÁY LỐC XOÁY ĐIỆN TỪ 3D (Tornado Funnel Mesh + 8 Helical Spiral Coils)
            funnelSpinRoot = new GameObject("MagneticTornadoFunnel").transform;
            funnelSpinRoot.SetParent(transform, false);
            funnelSpinRoot.localPosition = Vector3.zero;

            var funnelMeshGo = new GameObject("FunnelVolumeMesh");
            funnelMeshGo.transform.SetParent(funnelSpinRoot, false);
            var fmf = funnelMeshGo.AddComponent<MeshFilter>();
            var fmr = funnelMeshGo.AddComponent<MeshRenderer>();
            fmf.sharedMesh = SkillFx.BuildMagneticFunnelMesh(0.035f, 0.092f, 0.064f, 36, 10);
            fmr.sharedMaterial = SkillFx.CrystalVertexColorMaterial();
            fmr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            fmr.receiveShadows = false;

            const int coilCount = 8;
            const int coilPts = 28;
            for (int c = 0; c < coilCount; c++)
            {
                Color startCol = (c % 2 == 0) ? ElectricBlue : IndigoPole;
                Color endCol = (c % 2 == 0) ? WhiteCore : IceCyan;
                var coil = SkillFx.NewViewLine("HelicalCoil_" + c, funnelSpinRoot, startCol, 0.0065f, false, coilPts);
                coil.startWidth = 0.0078f;
                coil.endWidth = 0.0030f;
                coil.startColor = startCol;
                coil.endColor = endCol;

                float baseAngle = c * (Mathf.PI * 2f / coilCount);
                for (int p = 0; p < coilPts; p++)
                {
                    float u = p / (float)(coilPts - 1);
                    float y = Mathf.Lerp(0.063f, 0.004f, u);
                    float r = Mathf.Lerp(0.092f, 0.034f, Mathf.Pow(u, 0.82f));
                    float ang = baseAngle + u * Mathf.PI * 2.4f;
                    coil.SetPosition(p, new Vector3(Mathf.Cos(ang) * r, y, Mathf.Sin(ang) * r));
                }
            }

            var throatRing = new GameObject("PocketThroatGlow").transform;
            throatRing.SetParent(transform, false);
            throatRing.localPosition = new Vector3(0f, 0.005f, 0f);
            SkillFx.NewCircle("ThroatCore", throatRing, WhiteCore, 0.039f, 0.0052f, 28);
            SkillFx.NewCircle("ThroatCyanHalo", throatRing, IceCyan, 0.047f, 0.0038f, 28);

            // 3. VÙNG ẢNH HƯỞNG PHẠM VI HÚT TỪ TRƯỜNG R = 24CM ĐỘNG TRÊN MẶT NỈ (SỬ DỤNG NewFlatLine ĐỂ HIỂN THỊ RỰC RỠ TRÊN MẶT BÀN)
            aoeRoot = new GameObject("MagneticAoESector24cm").transform;
            aoeRoot.SetParent(transform, false);
            Vector3 sectorOriginLocal = new Vector3((mouthPos.x - pocketPos.x) * 0.45f, 0.003f, (mouthPos.z - pocketPos.z) * 0.45f);
            aoeRoot.localPosition = sectorOriginLocal;
            aoeRoot.localRotation = Quaternion.LookRotation(normalIntoTable, Vector3.up);

            const float rInner = 0.042f;
            const float rOuter = 0.232f;
            const float rDashed = 0.245f;

            // 3a. Thảm quạt bán trong suốt chuyển sắc Bão Sấm Điện Từ
            var sectorMeshGo = new GameObject("AoESectorGradientMesh");
            sectorMeshGo.transform.SetParent(aoeRoot, false);
            var smf = sectorMeshGo.AddComponent<MeshFilter>();
            sectorMeshRenderer = sectorMeshGo.AddComponent<MeshRenderer>();
            smf.sharedMesh = SkillFx.BuildMagneticAoESectorMesh(rInner, rOuter, sectorHalfAngleDeg, 36, 10);
            sectorMeshRenderer.sharedMaterial = SkillFx.UnlitAlphaMaterial(Color.white);
            sectorMeshRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            sectorMeshRenderer.receiveShadows = false;
            sectorPropBlock = new MaterialPropertyBlock();

            // 3b. Vòng cung ranh giới chính R = 23.2cm KÉP (Hào quang Xanh Điện Từ 9mm + Lõi Trắng Băng 4.2mm cực kỳ nổi bật)
            const int arcPts = 40;
            outerBoundaryArc = SkillFx.NewFlatLine("OuterBluePerimeterGlow", aoeRoot, ElectricBlue, 0.0092f, false, arcPts);
            outerBoundaryCore = SkillFx.NewFlatLine("OuterWhitePerimeterCore", aoeRoot, WhiteCore, 0.0042f, false, arcPts);
            for (int p = 0; p < arcPts; p++)
            {
                float ang = Mathf.Lerp(-sectorHalfAngleDeg, sectorHalfAngleDeg, p / (float)(arcPts - 1)) * Mathf.Deg2Rad;
                float x = Mathf.Sin(ang) * rOuter;
                float z = Mathf.Cos(ang) * rOuter;
                SetFlatPt(outerBoundaryArc, p, x, z, 0.0018f);
                SetFlatPt(outerBoundaryCore, p, x, z, 0.0024f);
            }

            // Vòng cung Hồ Quang Điện zíc-zắc chạy dọc theo vành ranh giới 23.2cm (Perimeter Crackling Arc)
            perimeterLightningArc = SkillFx.NewFlatLine("PerimeterCracklingLightning", aoeRoot, IceCyan, 0.0045f, false, PerimeterLightningPts);

            // 3c. Vòng cung nét đứt màu Xanh Băng & Tím Chàm bao sát bên ngoài ở R = 24.5cm
            int dashCount = isCorner ? 12 : 18;
            for (int d = 0; d < dashCount; d++)
            {
                float a0 = Mathf.Lerp(-sectorHalfAngleDeg, sectorHalfAngleDeg, (d + 0.12f) / dashCount) * Mathf.Deg2Rad;
                float a1 = Mathf.Lerp(-sectorHalfAngleDeg, sectorHalfAngleDeg, (d + 0.76f) / dashCount) * Mathf.Deg2Rad;
                Color dashCol = (d % 2 == 0) ? IceCyan : ElectricBlue;
                var dash = SkillFx.NewFlatLine("OuterElectricDash_" + d, aoeRoot, dashCol, 0.0050f, false, 4);
                for (int k = 0; k < 4; k++)
                {
                    float ak = Mathf.Lerp(a0, a1, k / 3f);
                    SetFlatPt(dash, k, Mathf.Sin(ak) * rDashed, Mathf.Cos(ak) * rDashed, 0.0020f);
                }
            }

            // 3d. Hệ thống 17 vạch chia độ Radar (Radar Tick Marks) dọc theo vành ranh giới 23.2cm
            const int tickCount = 17;
            for (int tk = 0; tk < tickCount; tk++)
            {
                float ang = Mathf.Lerp(-sectorHalfAngleDeg, sectorHalfAngleDeg, tk / (float)(tickCount - 1)) * Mathf.Deg2Rad;
                bool major = (tk % 4 == 0);
                float tickLen = major ? 0.026f : 0.015f;
                Color tickCol = major ? WhiteCore : IceCyan;
                var tickLine = SkillFx.NewFlatLine("RadarTick_" + tk, aoeRoot, tickCol, major ? 0.0046f : 0.0030f, false, 2);
                float sx = Mathf.Sin(ang), cz = Mathf.Cos(ang);
                SetFlatPt(tickLine, 0, sx * rOuter, cz * rOuter, 0.0022f);
                SetFlatPt(tickLine, 1, sx * (rOuter - tickLen), cz * (rOuter - tickLen), 0.0022f);
            }

            // 3e. Hai đường biên thẳng KÉP (Hào quang Xanh Điện Từ + Lõi Trắng) chạy sát 2 mép băng giới hạn vùng quạt
            for (int side = -1; side <= 1; side += 2)
            {
                float ang = side * sectorHalfAngleDeg * Mathf.Deg2Rad;
                float sx = Mathf.Sin(ang), cz = Mathf.Cos(ang);
                var edgeGlow = SkillFx.NewFlatLine("SectorSideEdgeGlow_" + side, aoeRoot, ElectricBlue, 0.0075f, false, 2);
                SetFlatPt(edgeGlow, 0, sx * rInner, cz * rInner, 0.0020f);
                SetFlatPt(edgeGlow, 1, sx * rOuter, cz * rOuter, 0.0020f);

                var edgeCore = SkillFx.NewFlatLine("SectorSideEdgeCore_" + side, aoeRoot, IceCyan, 0.0035f, false, 2);
                SetFlatPt(edgeCore, 0, sx * rInner, cz * rInner, 0.0025f);
                SetFlatPt(edgeCore, 1, sx * rOuter, cz * rOuter, 0.0025f);
            }

            // 3f. 6 Vòng cung sóng hút điện từ đồng tâm gia tốc từ vành 23cm vào họng lỗ
            for (int i = 0; i < suctionArcs.Length; i++)
            {
                Color arcCol = (i % 2 == 0) ? IceCyan : ElectricBlue;
                suctionArcs[i] = SkillFx.NewFlatLine("SuctionWaveArc_" + i, aoeRoot, arcCol, 0.0048f, false, 30);
            }

            // 3g. Hai làn mũi tên Chevron (>>>) màu Trắng - Xanh Băng trượt song song dẫn hướng vào miệng lỗ
            for (int i = 0; i < chevronLanes.Length; i++)
            {
                Color chCol = (i % 2 == 0) ? WhiteCore : IceCyan;
                var ch = SkillFx.NewFlatLine("SuctionChevron_" + i, aoeRoot, chCol, 0.0052f, false, 3);
                chevronLanes[i] = ch;
            }

            // 3h. Tia Quét Radar Điện Từ (Rotating Radar Sweep Beam + 3 Trailing Rays) quét qua lại trên mặt nỉ
            for (int r = 0; r < radarSweepRays.Length; r++)
            {
                Color rayCol = (r == 0) ? WhiteCore : IceCyan;
                float w = (r == 0) ? 0.0065f : Mathf.Lerp(0.0048f, 0.0024f, r / 3f);
                var sRay = SkillFx.NewFlatLine("RadarSweepRay_" + r, aoeRoot, rayCol, w, false, 2);
                sRay.startWidth = w * 0.45f;
                sRay.endWidth = w;
                radarSweepRays[r] = sRay;
            }

            // 3i. 3 Đường Dòng Chảy Xoắn Ốc (Spiral Streamlines) cuốn từ rìa quạt 23cm xoáy tụ vào tâm lỗ
            for (int sp = 0; sp < spiralStreams.Length; sp++)
            {
                Color spCol = (sp == 1) ? IceCyan : ElectricBlue;
                var spLr = SkillFx.NewFlatLine("SpiralStream_" + sp, aoeRoot, spCol, 0.0046f, false, SpiralPts);
                spLr.startWidth = 0.0022f;
                spLr.endWidth = 0.0055f;
                spiralStreams[sp] = spLr;
            }

            // 3j. 4 TIA SÉT XUYÊN TÂM LIÊN TỤC (Continuous Radial Lightning Bolts) phóng ngoằn ngoèo từ vành 23cm hút thẳng vào miệng lỗ!
            for (int b = 0; b < clothRadialBolts.Length; b++)
            {
                var glowBolt = SkillFx.NewFlatLine("ClothRadialBoltGlow_" + b, aoeRoot, ElectricBlue, 0.0078f, false, RadialBoltPts);
                glowBolt.startWidth = 0.0052f;
                glowBolt.endWidth = 0.0085f;
                clothRadialBolts[b] = glowBolt;

                var coreBolt = SkillFx.NewFlatLine("ClothRadialBoltCore_" + b, aoeRoot, WhiteCore, 0.0034f, false, RadialBoltPts);
                coreBolt.startWidth = 0.0022f;
                coreBolt.endWidth = 0.0038f;
                clothRadialCores[b] = coreBolt;
            }

            // 3k. 6 Tia Lửa Điện Lách Tách (Crackling Cloth Micro-Sparks) phóng ngẫu nhiên trên mặt nỉ trong vùng hút
            for (int sk = 0; sk < clothSparks.Length; sk++)
            {
                Color skCol = (sk % 2 == 0) ? WhiteCore : IceCyan;
                var skLr = SkillFx.NewFlatLine("ClothMicroSpark_" + sk, aoeRoot, skCol, 0.0040f, false, SparkPts);
                clothSparks[sk] = skLr;
            }

            // 4. HAI KÊNH TIA SÉT 3D ĐÁNH XUỐNG LIÊN TỤC TỪ VÒNG NHẪN NỔI (+6.4cm) XUỐNG THẢM NỈ TRONG VÙNG HÚT
            for (int k = 0; k < 2; k++)
            {
                var sMain = SkillFx.NewViewLine("PeriodicStrikeGlow_" + k, transform, ElectricBlue, 0.011f, false, StrikeBoltPts);
                sMain.startWidth = 0.012f;
                sMain.endWidth = 0.0065f;
                sMain.enabled = false;
                strikeBoltMains[k] = sMain;

                var sCore = SkillFx.NewViewLine("PeriodicStrikeCore_" + k, transform, WhiteCore, 0.0048f, false, StrikeBoltPts);
                sCore.startWidth = 0.0052f;
                sCore.endWidth = 0.0028f;
                sCore.enabled = false;
                strikeBoltCores[k] = sCore;

                var sBranch = SkillFx.NewViewLine("PeriodicStrikeBranch_" + k, transform, IceCyan, 0.0038f, false, StrikeBranchPts);
                sBranch.startWidth = 0.0040f;
                sBranch.endWidth = 0.0014f;
                sBranch.enabled = false;
                strikeBoltBranches[k] = sBranch;

                var sRing = SkillFx.NewFlatLine("StrikeImpactShockRing_" + k, transform, WhiteCore, 0.0046f, true, 24);
                sRing.enabled = false;
                strikeImpactRings[k] = sRing;
            }

            // 5. CHÙM 6 NHÁNH TIA SÉT ĐIỆN TỪ ZÍC-ZẮC KÉO BI + LỒNG ĐIỆN HỒ QUANG ÔM BI MỤC TIÊU
            for (int s = 0; s < lightningStrands.Length; s++)
            {
                Color sCol = (s == 0) ? WhiteCore
                           : (s <= 2) ? IceCyan
                           : (s <= 4) ? ElectricBlue
                           : IndigoPole;
                float w = (s == 0) ? 0.0082f : 0.0052f;
                var lr = SkillFx.NewViewLine("PlasmaLightningStrand_" + s, transform, sCol, w, false, LightningPts);
                lr.startWidth = w;
                lr.endWidth = w * 0.62f;
                lr.startColor = sCol;
                lr.endColor = (s == 0) ? IceCyan : WhiteCore;
                lr.enabled = false;
                lightningStrands[s] = lr;
            }

            // 4 Vòng hồ quang điện zíc-zắc bao quanh bề mặt viên bi mục tiêu khi lọt vào vùng hút (Electric Ball Cage)
            for (int c = 0; c < ballCageArcs.Length; c++)
            {
                Color cageCol = (c % 2 == 0) ? WhiteCore : IceCyan;
                var cageLr = SkillFx.NewViewLine("TargetBallCageArc_" + c, transform, cageCol, 0.0042f, true, BallCagePts);
                cageLr.enabled = false;
                ballCageArcs[c] = cageLr;
            }

            var lockGo = new GameObject("TargetBallLockHalo");
            lockGo.transform.SetParent(transform, false);
            SkillFx.NewArc("LockBlue", lockGo.transform, ElectricBlue, 0.042f, 0.0055f, 8f, 172f, 18);
            SkillFx.NewArc("LockCyan", lockGo.transform, IceCyan, 0.042f, 0.0055f, 188f, 352f, 18);
            SkillFx.NewCircle("LockCoreRing", lockGo.transform, WhiteCore, 0.033f, 0.0032f, 24);
            lockGo.AddComponent<SkillSpin>().degreesPerSecond = 320f;
            lockGo.SetActive(false);
            targetLockRing = lockGo.transform;
        }

        private void Update()
        {
            float t = Time.time;

            // 1. Chuyển động Vòng Nhẫn Nổi & 3 Hồ Quang Điện Bò Quanh Vòng Nhẫn
            if (elevatedRingRoot != null)
            {
                elevatedRingRoot.Rotate(0f, -165f * Time.deltaTime, 0f, Space.Self);
                float bob = 0.064f + 0.0035f * Mathf.Sin(t * 4.2f + pocketId);
                elevatedRingRoot.localPosition = new Vector3(0f, bob, 0f);

                for (int a = 0; a < crawlingRingArcs.Length; a++)
                {
                    var rArc = crawlingRingArcs[a];
                    if (rArc == null) continue;
                    float baseAng = a * (Mathf.PI * 2f / 3f) + t * (2.8f + a * 0.8f);
                    float span = Mathf.PI * 0.55f;
                    for (int p = 0; p < RingArcPts; p++)
                    {
                        float u = p / (float)(RingArcPts - 1);
                        float ang = baseAng + (u - 0.5f) * span;
                        float env = Mathf.Sin(u * Mathf.PI);
                        float seed = t * 52f + p * 3.7f + a * 11.3f + pocketId * 5f;
                        float rJitter = 0.092f + Mathf.Sin(seed) * 0.0095f * env;
                        float yJitter = Mathf.Cos(seed * 1.3f) * 0.0068f * env;
                        rArc.SetPosition(p, new Vector3(Mathf.Cos(ang) * rJitter, yJitter, Mathf.Sin(ang) * rJitter));
                    }
                }
            }

            if (funnelSpinRoot != null)
            {
                funnelSpinRoot.Rotate(0f, -290f * Time.deltaTime, 0f, Space.Self);
            }

            // 2. Nhịp thở năng lượng trên thảm quạt AoE dưới mặt nỉ + Hồ quang điện bò dọc vành 23.2cm
            if (sectorMeshRenderer != null && sectorPropBlock != null)
            {
                float breath = 0.88f + 0.12f * Mathf.Sin(t * 5.0f + pocketId * 0.9f);
                sectorMeshRenderer.GetPropertyBlock(sectorPropBlock);
                sectorPropBlock.SetColor("_Color", new Color(1f, 1f, 1f, breath));
                sectorMeshRenderer.SetPropertyBlock(sectorPropBlock);
            }

            if (perimeterLightningArc != null)
            {
                for (int p = 0; p < PerimeterLightningPts; p++)
                {
                    float u = p / (float)(PerimeterLightningPts - 1);
                    float angDeg = Mathf.Lerp(-sectorHalfAngleDeg, sectorHalfAngleDeg, u);
                    float rad = angDeg * Mathf.Deg2Rad;
                    float seed = t * 48f + p * 4.3f + pocketId * 7f;
                    float rJit = 0.232f + Mathf.Sin(seed) * 0.0075f * Mathf.Sin(u * Mathf.PI);
                    SetFlatPt(perimeterLightningArc, p, Mathf.Sin(rad) * rJit, Mathf.Cos(rad) * rJit, 0.0030f);
                }
                float flicker = 0.72f + 0.28f * Mathf.Sin(t * 28f + pocketId);
                perimeterLightningArc.startColor = new Color(WhiteCore.r, WhiteCore.g, WhiteCore.b, flicker);
                perimeterLightningArc.endColor = new Color(IceCyan.r, IceCyan.g, IceCyan.b, flicker);
            }

            // 3. Cập nhật 6 vòng cung sóng hút đồng tâm gia tốc (nhanh dần khi cuốn vào họng lỗ) + hiệu ứng gợn điện
            for (int i = 0; i < suctionArcs.Length; i++)
            {
                var arc = suctionArcs[i];
                if (arc == null) continue;
                float phase = Mathf.Repeat(t * 1.05f + i / (float)suctionArcs.Length, 1f);
                float accelPhase = Mathf.Pow(phase, 1.35f);
                float r = Mathf.Lerp(0.228f, 0.042f, accelPhase);
                int cnt = arc.positionCount;
                for (int p = 0; p < cnt; p++)
                {
                    float u = p / (float)(cnt - 1);
                    float angDeg = Mathf.Lerp(-sectorHalfAngleDeg + 2f, sectorHalfAngleDeg - 2f, u);
                    float rad = angDeg * Mathf.Deg2Rad;
                    float ripple = Mathf.Sin(u * Mathf.PI * 10f + t * 26f + i * 2f) * 0.0032f * Mathf.Sin(u * Mathf.PI);
                    float rr = r + ripple;
                    SetFlatPt(arc, p, Mathf.Sin(rad) * rr, Mathf.Cos(rad) * rr, 0.0024f);
                }
                float alpha = Mathf.Sin(phase * Mathf.PI);
                Color baseC = (i % 2 == 0) ? IceCyan : ElectricBlue;
                Color c = Color.Lerp(baseC, WhiteCore, accelPhase * 0.55f);
                c.a = alpha * 0.96f;
                arc.startColor = c;
                arc.endColor = c;
            }

            // 4. Cập nhật 4 TIA SÉT XUYÊN TÂM LIÊN TỤC (Continuous Radial Lightning Bolts) phóng từ vành 23.2cm vào họng lỗ
            for (int b = 0; b < clothRadialBolts.Length; b++)
            {
                var glowBolt = clothRadialBolts[b];
                var coreBolt = clothRadialCores[b];
                if (glowBolt == null || coreBolt == null) continue;

                // Mỗi tia sét quét nhẹ quanh phân khu góc của mình và giật zíc-zắc liên tục như dòng điện cao thế
                float baseFrac = Mathf.Lerp(-0.76f, 0.76f, b / (float)(clothRadialBolts.Length - 1));
                float sway = Mathf.Sin(t * (2.4f + b * 0.55f) + b * 1.9f + pocketId) * 0.16f;
                float boltAngDeg = Mathf.Clamp((baseFrac + sway) * sectorHalfAngleDeg, -sectorHalfAngleDeg + 3f, sectorHalfAngleDeg - 3f);
                float boltRad = boltAngDeg * Mathf.Deg2Rad;
                Vector2 dir2D = new Vector2(Mathf.Sin(boltRad), Mathf.Cos(boltRad));
                Vector2 perp2D = new Vector2(dir2D.y, -dir2D.x);

                for (int p = 0; p < RadialBoltPts; p++)
                {
                    float u = p / (float)(RadialBoltPts - 1); // 0 = ngoài vành 23cm, 1 = họng lỗ 4.2cm
                    float r = Mathf.Lerp(0.230f, 0.042f, u);
                    float env = Mathf.Sin(u * Mathf.PI);
                    float zig = 0f;
                    if (p > 0 && p < RadialBoltPts - 1)
                    {
                        float seedA = t * 46f + p * 3.9f + b * 7.3f + pocketId * 3.1f;
                        float seedB = t * 64f - p * 5.1f + b * 11.7f;
                        zig = (Mathf.Sin(seedA) * 0.65f + Mathf.Cos(seedB) * 0.35f) * 0.015f * env;
                    }
                    Vector2 pos2D = dir2D * r + perp2D * zig;
                    SetFlatPt(glowBolt, p, pos2D.x, pos2D.y, 0.0032f);
                    SetFlatPt(coreBolt, p, pos2D.x, pos2D.y, 0.0038f);
                }

                float pulse = 0.65f + 0.35f * Mathf.Sin(t * 24f + b * 2.3f);
                Color gCol = (b % 2 == 0) ? ElectricBlue : IndigoPole;
                glowBolt.startColor = new Color(gCol.r, gCol.g, gCol.b, pulse * 0.85f);
                glowBolt.endColor = new Color(IceCyan.r, IceCyan.g, IceCyan.b, pulse);

                coreBolt.startColor = new Color(IceCyan.r, IceCyan.g, IceCyan.b, pulse * 0.90f);
                coreBolt.endColor = new Color(WhiteCore.r, WhiteCore.g, WhiteCore.b, pulse);
            }

            // 5. Cập nhật Tia Quét Radar Điện Từ (Radar Sweep Beam) quét qua lại trên vùng quạt
            float sweepSin = Mathf.Sin(t * 2.35f + pocketId * 1.1f);
            float sweepDirSign = Mathf.Cos(t * 2.35f + pocketId * 1.1f) >= 0f ? 1f : -1f;
            float sweepCenterDeg = sweepSin * (sectorHalfAngleDeg - 2.5f);
            for (int r = 0; r < radarSweepRays.Length; r++)
            {
                var sRay = radarSweepRays[r];
                if (sRay == null) continue;
                float trailDeg = Mathf.Clamp(sweepCenterDeg - sweepDirSign * r * 5.0f, -sectorHalfAngleDeg, sectorHalfAngleDeg);
                float rad = trailDeg * Mathf.Deg2Rad;
                float sx = Mathf.Sin(rad), cz = Mathf.Cos(rad);
                SetFlatPt(sRay, 0, sx * 0.042f, cz * 0.042f, 0.0028f);
                SetFlatPt(sRay, 1, sx * 0.231f, cz * 0.231f, 0.0028f);

                float a = (r == 0) ? 0.95f : (0.62f / r);
                Color c = (r == 0) ? WhiteCore : IceCyan;
                sRay.startColor = new Color(c.r, c.g, c.b, a * 0.45f);
                sRay.endColor = new Color(c.r, c.g, c.b, a);
            }

            // 6. Cập nhật 3 Đường Dòng Chảy Xoắn Ốc (Spiral Streamlines) cuốn từ vành ngoài vào tâm lỗ
            for (int sp = 0; sp < spiralStreams.Length; sp++)
            {
                var spLr = spiralStreams[sp];
                if (spLr == null) continue;
                float laneFrac = (sp - 1) * 0.60f; // -0.60, 0, +0.60
                float scroll = Mathf.Repeat(t * 1.75f + sp * 0.33f, 1f);
                for (int p = 0; p < SpiralPts; p++)
                {
                    float u = p / (float)(SpiralPts - 1); // 0 = ngoài rìa, 1 = trong họng lỗ
                    float r = Mathf.Lerp(0.228f, 0.044f, u);
                    float swirlDeg = laneFrac * (sectorHalfAngleDeg * 0.80f) * (1f - u * 0.55f)
                                   + Mathf.Sin(u * Mathf.PI * 2.4f - t * 7.5f + sp * 2.1f) * (sectorHalfAngleDeg * 0.18f) * (1f - u * 0.35f);
                    swirlDeg = Mathf.Clamp(swirlDeg, -sectorHalfAngleDeg + 2f, sectorHalfAngleDeg - 2f);
                    float rad = swirlDeg * Mathf.Deg2Rad;
                    SetFlatPt(spLr, p, Mathf.Sin(rad) * r, Mathf.Cos(rad) * r, 0.0026f);
                }
                float pulseA = 0.58f + 0.38f * Mathf.Sin(scroll * Mathf.PI * 2f);
                Color sc = (sp == 1) ? IceCyan : ElectricBlue;
                spLr.startColor = new Color(sc.r, sc.g, sc.b, pulseA * 0.55f);
                spLr.endColor = new Color(WhiteCore.r, WhiteCore.g, WhiteCore.b, pulseA);
            }

            // 7. Cập nhật 6 Tia Lửa Điện Lách Tách (Cloth Micro-Sparks) nhảy nhót trên thảm nỉ trong vùng quạt
            for (int sk = 0; sk < clothSparks.Length; sk++)
            {
                var skLr = clothSparks[sk];
                if (skLr == null) continue;
                int bucket = Mathf.FloorToInt(t * 15f + sk * 3.7f + pocketId * 2.3f);
                float h1 = Mathf.Sin(bucket * 12.9898f + sk * 78.233f) * 43758.5453f;
                h1 -= Mathf.Floor(h1);
                float h2 = Mathf.Sin(bucket * 39.346f + sk * 19.19f) * 24634.6345f;
                h2 -= Mathf.Floor(h2);

                float sparkR = Mathf.Lerp(0.065f, 0.215f, h1);
                float sparkAngDeg = Mathf.Lerp(-sectorHalfAngleDeg * 0.85f, sectorHalfAngleDeg * 0.85f, h2);
                float sparkRad = sparkAngDeg * Mathf.Deg2Rad;
                Vector2 centerPt = new Vector2(Mathf.Sin(sparkRad) * sparkR, Mathf.Cos(sparkRad) * sparkR);
                Vector2 dir = new Vector2(Mathf.Sin(sparkRad), Mathf.Cos(sparkRad));
                Vector2 perp = new Vector2(dir.y, -dir.x);

                for (int p = 0; p < SparkPts; p++)
                {
                    float u = (p / (float)(SparkPts - 1)) - 0.5f;
                    float zig = ((p % 2 == 0) ? 1f : -1f) * 0.0075f * Mathf.Sin((u + 0.5f) * Mathf.PI);
                    Vector2 pt = centerPt + dir * (u * 0.032f) + perp * zig;
                    SetFlatPt(skLr, p, pt.x, pt.y, 0.0035f);
                }
                float flicker = Mathf.Repeat(t * 15f + sk * 0.41f, 1f) < 0.75f ? 0.95f : 0.25f;
                Color c = (sk % 2 == 0) ? WhiteCore : IceCyan;
                c.a = flicker;
                skLr.startColor = c;
                skLr.endColor = c;
            }

            // 8. Cập nhật 2 làn mũi tên Chevron (>>>) trượt theo đường cong cánh quạt hút thẳng vào miệng lỗ
            for (int i = 0; i < chevronLanes.Length; i++)
            {
                var ch = chevronLanes[i];
                if (ch == null) continue;
                int lane = i / 4; // 0 = cánh trái, 1 = cánh phải
                int idxInLane = i % 4;
                float laneAngleDeg = (lane == 0 ? -1f : 1f) * (sectorHalfAngleDeg * 0.42f);
                float laneRad = laneAngleDeg * Mathf.Deg2Rad;
                Vector2 laneDir = new Vector2(Mathf.Sin(laneRad), Mathf.Cos(laneRad));
                Vector2 lanePerp = new Vector2(laneDir.y, -laneDir.x);

                float phase = Mathf.Repeat(t * 1.50f + idxInLane * 0.25f, 1f);
                float dist = Mathf.Lerp(0.208f, 0.050f, phase);
                float halfW = Mathf.Lerp(0.018f, 0.011f, phase);
                float armBack = 0.015f;

                Vector2 tip = laneDir * dist;
                Vector2 backCenter = laneDir * (dist + armBack);
                Vector2 leftWing = backCenter - lanePerp * halfW;
                Vector2 rightWing = backCenter + lanePerp * halfW;

                SetFlatPt(ch, 0, leftWing.x, leftWing.y, 0.0032f);
                SetFlatPt(ch, 1, tip.x, tip.y, 0.0032f);
                SetFlatPt(ch, 2, rightWing.x, rightWing.y, 0.0032f);

                float alpha = Mathf.Sin(phase * Mathf.PI);
                Color c = (i % 2 == 0) ? WhiteCore : IceCyan;
                c.a = alpha * 0.98f;
                ch.startColor = c;
                ch.endColor = c;
            }

            // 9. Cập nhật 2 Kênh Tia Sét 3D Đánh Xuống Liên Tục (từ Vòng Nhẫn Nổi xuống Mặt Nỉ)
            UpdatePeriodicLightningStrikes(t);

            // 10. Kiểm tra bi mục tiêu trong phạm vi vùng quạt hút (0.28m) để phóng Chùm 6 Nhánh Tia Sét Điện Từ + Lồng Điện Ôm Bi
            BallController bestBall = null;
            float bestDist = 0.28f;
            if (ballManager != null && ballManager.AllBalls != null)
            {
                foreach (var b in ballManager.AllBalls)
                {
                    if (b == null || b.IsCueBall || b.IsPocketed) continue;
                    Vector3 d = b.transform.position - pocketPos;
                    d.y = 0f;
                    float dist = d.magnitude;
                    if (dist < bestDist && dist > 0.01f)
                    {
                        bestDist = dist;
                        bestBall = b;
                    }
                }
            }

            if (bestBall != null)
            {
                Vector3 startLocal = new Vector3(0f, 0.018f, 0f);
                Vector3 endLocal = bestBall.transform.position - transform.position;
                endLocal.y = 0.0285f;

                Vector3 chord = endLocal - startLocal;
                chord.y = 0f;
                float chordLen = chord.magnitude;
                Vector3 dirXZ = chordLen > 0.001f ? (chord / chordLen) : Vector3.forward;
                Vector3 perpXZ = new Vector3(-dirXZ.z, 0f, dirXZ.x);
                float ballR = 0.0285f;

                for (int s = 0; s < lightningStrands.Length; s++)
                {
                    var lr = lightningStrands[s];
                    if (lr == null) continue;
                    if (!lr.enabled) lr.enabled = true;

                    float sideWrap = (s == 0) ? 0f
                                   : (s == 1) ? -0.98f
                                   : (s == 2) ?  0.98f
                                   : (s == 3) ? -0.54f
                                   : (s == 4) ?  0.54f
                                   : -0.26f;

                    Vector3 strandEnd = endLocal + perpXZ * (sideWrap * ballR) - dirXZ * (Mathf.Abs(sideWrap) * 0.008f);
                    Vector3 strandStart = startLocal + perpXZ * (sideWrap * 0.014f) + new Vector3(0f, (s % 3) * 0.009f, 0f);

                    for (int p = 0; p < LightningPts; p++)
                    {
                        float u = p / (float)(LightningPts - 1);
                        Vector3 pt = Vector3.Lerp(strandStart, strandEnd, u);
                        float env = Mathf.Sin(u * Mathf.PI);

                        float wrapCurve = Mathf.Sin(u * Mathf.PI) * sideWrap * 0.019f;
                        float arcY = env * (0.017f + (s % 2) * 0.010f);

                        float jitterX = 0f;
                        float jitterY = 0f;
                        if (p > 0 && p < LightningPts - 1)
                        {
                            float seedA = t * 44f + p * 2.7f + s * 5.1f;
                            float seedB = t * 59f - p * 3.9f + s * 7.3f;
                            jitterX = (Mathf.Sin(seedA) * 0.65f + Mathf.Cos(seedB) * 0.35f) * 0.016f * env;
                            jitterY = Mathf.Sin(seedB * 1.1f) * 0.0085f * env;
                        }

                        pt += perpXZ * (wrapCurve + jitterX) + Vector3.up * (arcY + jitterY);
                        lr.SetPosition(p, pt);
                    }
                }

                // Cập nhật Lồng Điện Hồ Quang (4 vòng điện zíc-zắc xoay quanh tâm viên bi mục tiêu đang bị hút)
                float cageR = ballR * 1.18f;
                for (int c = 0; c < ballCageArcs.Length; c++)
                {
                    var cageLr = ballCageArcs[c];
                    if (cageLr == null) continue;
                    if (!cageLr.enabled) cageLr.enabled = true;

                    Quaternion ringRot = Quaternion.Euler(
                        c * 45f + t * (190f + c * 35f),
                        c * 60f - t * (160f + c * 25f),
                        c * 30f);

                    for (int p = 0; p < BallCagePts; p++)
                    {
                        float ang = (p / (float)BallCagePts) * Mathf.PI * 2f;
                        float seed = t * 52f + p * 4.3f + c * 9.1f;
                        float rJit = cageR + Mathf.Sin(seed) * 0.0045f;
                        Vector3 localOnRing = new Vector3(Mathf.Cos(ang) * rJit, Mathf.Sin(ang) * rJit, Mathf.Cos(seed * 0.8f) * 0.003f);
                        Vector3 worldOffset = ringRot * localOnRing;
                        Vector3 pos = endLocal + worldOffset;
                        if (pos.y < 0.004f) pos.y = 0.004f;
                        cageLr.SetPosition(p, pos);
                    }
                }

                if (targetLockRing != null)
                {
                    if (!targetLockRing.gameObject.activeSelf) targetLockRing.gameObject.SetActive(true);
                    targetLockRing.localPosition = new Vector3(endLocal.x, 0.006f, endLocal.z);
                }
            }
            else
            {
                for (int s = 0; s < lightningStrands.Length; s++)
                {
                    if (lightningStrands[s] != null && lightningStrands[s].enabled)
                        lightningStrands[s].enabled = false;
                }
                for (int c = 0; c < ballCageArcs.Length; c++)
                {
                    if (ballCageArcs[c] != null && ballCageArcs[c].enabled)
                        ballCageArcs[c].enabled = false;
                }
                if (targetLockRing != null && targetLockRing.gameObject.activeSelf)
                    targetLockRing.gameObject.SetActive(false);
            }
        }

        private void UpdatePeriodicLightningStrikes(float t)
        {
            Quaternion sectorRot = Quaternion.LookRotation(normalIntoTable, Vector3.up);
            Vector3 sectorOriginLocal = aoeRoot != null ? aoeRoot.localPosition : Vector3.zero;

            for (int k = 0; k < 2; k++)
            {
                if (t >= nextStrikeTimes[k])
                {
                    nextStrikeTimes[k] = t + UnityEngine.Random.Range(0.26f, 0.58f);
                    strikeActiveTimers[k] = StrikeDuration;

                    float strikeAngDeg = UnityEngine.Random.Range(-sectorHalfAngleDeg * 0.85f, sectorHalfAngleDeg * 0.85f);
                    float strikeDist = UnityEngine.Random.Range(0.080f, 0.220f);
                    Vector3 localSectorDir = new Vector3(Mathf.Sin(strikeAngDeg * Mathf.Deg2Rad), 0f, Mathf.Cos(strikeAngDeg * Mathf.Deg2Rad));
                    Vector3 tableDir = sectorRot * localSectorDir;

                    strikeStartLocals[k] = tableDir * 0.088f + new Vector3(0f, 0.064f, 0f);
                    strikeEndLocals[k] = sectorOriginLocal + tableDir * strikeDist + new Vector3(0f, 0.004f, 0f);

                    Vector3 perp = new Vector3(-tableDir.z, 0f, tableDir.x);
                    float side = (UnityEngine.Random.value > 0.5f ? 1f : -1f) * UnityEngine.Random.Range(0.025f, 0.052f);
                    Vector3 brEnd = Vector3.Lerp(strikeStartLocals[k], strikeEndLocals[k], 0.76f) + perp * side;
                    brEnd.y = 0.006f;
                    strikeBranchEndLocals[k] = brEnd;
                }

                var sMain = strikeBoltMains[k];
                var sCore = strikeBoltCores[k];
                var sBranch = strikeBoltBranches[k];
                var sRing = strikeImpactRings[k];

                if (strikeActiveTimers[k] > 0f)
                {
                    strikeActiveTimers[k] -= Time.deltaTime;
                    float norm = 1f - Mathf.Clamp01(strikeActiveTimers[k] / StrikeDuration); // 0 -> 1
                    float fade = norm < 0.35f ? 1f : Mathf.Clamp01((1f - norm) / 0.65f);

                    Vector3 startPt = strikeStartLocals[k];
                    Vector3 endPt = strikeEndLocals[k];

                    if (sMain != null && sCore != null)
                    {
                        if (!sMain.enabled) sMain.enabled = true;
                        if (!sCore.enabled) sCore.enabled = true;

                        Vector3 chord = endPt - startPt;
                        Vector3 perpA = new Vector3(-chord.z, 0f, chord.x).normalized;
                        Vector3 perpB = Vector3.up;

                        Vector3 branchStart = startPt;
                        for (int p = 0; p < StrikeBoltPts; p++)
                        {
                            float u = p / (float)(StrikeBoltPts - 1);
                            Vector3 pt = Vector3.Lerp(startPt, endPt, u);
                            if (p > 0 && p < StrikeBoltPts - 1)
                            {
                                float env = Mathf.Sin(u * Mathf.PI);
                                float sA = t * 68f + p * 4.1f + pocketId * 7f + k * 13f;
                                pt += perpA * (Mathf.Sin(sA) * 0.018f * env) + perpB * (Mathf.Cos(sA * 1.3f) * 0.009f * env);
                            }
                            sMain.SetPosition(p, pt);
                            sCore.SetPosition(p, pt);
                            if (p == StrikeBoltPts / 2) branchStart = pt;
                        }

                        Color glowC = ElectricBlue;
                        glowC.a = fade * 0.96f;
                        sMain.startColor = glowC;
                        sMain.endColor = new Color(IceCyan.r, IceCyan.g, IceCyan.b, fade * 0.96f);

                        Color coreC = WhiteCore;
                        coreC.a = fade;
                        sCore.startColor = coreC;
                        sCore.endColor = coreC;

                        if (sBranch != null)
                        {
                            if (!sBranch.enabled) sBranch.enabled = true;
                            for (int b = 0; b < StrikeBranchPts; b++)
                            {
                                float ub = b / (float)(StrikeBranchPts - 1);
                                Vector3 bPt = Vector3.Lerp(branchStart, strikeBranchEndLocals[k], ub);
                                if (b > 0 && b < StrikeBranchPts - 1)
                                {
                                    float sB = t * 72f + b * 5.3f + k * 9f;
                                    bPt += perpA * (Mathf.Sin(sB) * 0.010f);
                                }
                                sBranch.SetPosition(b, bPt);
                            }
                            Color brC = IceCyan;
                            brC.a = fade * 0.90f;
                            sBranch.startColor = brC;
                            sBranch.endColor = new Color(brC.r, brC.g, brC.b, 0f);
                        }
                    }

                    // Vòng xung kích điện loe rộng trên mặt nỉ ngay tại điểm tia sét giáng xuống
                    if (sRing != null)
                    {
                        if (!sRing.enabled) sRing.enabled = true;
                        sRing.transform.localPosition = new Vector3(endPt.x, 0.004f, endPt.z);
                        float impactR = Mathf.Lerp(0.010f, 0.042f, norm);
                        int cnt = sRing.positionCount;
                        for (int i = 0; i < cnt; i++)
                        {
                            float a = (i / (float)cnt) * Mathf.PI * 2f;
                            SetFlatPt(sRing, i, Mathf.Cos(a) * impactR, Mathf.Sin(a) * impactR, 0.001f);
                        }
                        Color impC = Color.Lerp(WhiteCore, IceCyan, norm);
                        impC.a = fade * 0.98f;
                        sRing.startColor = impC;
                        sRing.endColor = impC;
                    }
                }
                else
                {
                    if (sMain != null && sMain.enabled) sMain.enabled = false;
                    if (sCore != null && sCore.enabled) sCore.enabled = false;
                    if (sBranch != null && sBranch.enabled) sBranch.enabled = false;
                    if (sRing != null && sRing.enabled) sRing.enabled = false;
                }
            }
        }
    }

    /// <summary>
    /// Giữ biểu tượng 3D Hologram (Mỏ Neo Phanh Từ Trường / Con Mắt Thần Horus) luôn xoay mặt hướng về phía Camera hiện tại,
    /// đồng thời nhấp nhô nhẹ nhàng trên đỉnh viên bi cái.
    /// </summary>
    public class SkillFaceCameraYaw : MonoBehaviour
    {
        private Vector3 baseLocalPos;
        private bool initialized;
        private UnityEngine.Camera cachedCam;

        private void LateUpdate()
        {
            if (!initialized)
            {
                baseLocalPos = transform.localPosition;
                initialized = true;
            }
            float bob = 0.0035f * Mathf.Sin(Time.time * 3.6f);
            transform.localPosition = new Vector3(baseLocalPos.x, baseLocalPos.y + bob, baseLocalPos.z);

            if (cachedCam == null || !cachedCam.isActiveAndEnabled)
                cachedCam = UnityEngine.Camera.main;
            var cam = cachedCam;
            if (cam != null)
            {
                Vector3 toCam = cam.transform.position - transform.position;
                toCam.y = 0f;
                if (toCam.sqrMagnitude > 0.0001f)
                {
                    transform.rotation = Quaternion.LookRotation(-toCam.normalized, Vector3.up);
                }
            }
        }
    }

    /// <summary>
    /// Hiệu ứng Động cho Hố Đen Thiên Hà &amp; Vành Cổ Ngữ (SkillGravityWellVortex):
    /// - Nhịp thở ánh sáng mượt mà cho lớp xoáy thiên hà nội tâm.
    /// - Khi viên bi lăn vào vùng 28cm: hiển thị Đĩa Gợn Sóng Xoắn Không Gian (gw_ball_warp_ripple.png) xoay dưới chân viên bi
    ///   kèm 2 dải năng lượng mảnh uốn cong từ vành hố đen ôm quanh viên bi đúng y hệt góc phải dưới của ảnh mẫu.
    /// </summary>
    public class SkillGravityWellVortex : MonoBehaviour
    {
        private BallManager ballManager;
        private float outerRadius = 0.28f;
        private MeshRenderer innerSwirlRenderer;
        private MaterialPropertyBlock swirlPropBlock;

        private Transform ballRippleHolder;
        private readonly LineRenderer[] warpTendrils = new LineRenderer[2];
        private const int TendrilPts = 24;

        public void Init(BallManager bMgr, float rOuter, MeshRenderer swirlMr)
        {
            ballManager = bMgr;
            outerRadius = rOuter;
            innerSwirlRenderer = swirlMr;
            swirlPropBlock = new MaterialPropertyBlock();

            Color magentaSoft = new Color(0.96f, 0.42f, 1.0f, 0.85f);
            Color cyanSoft = new Color(0.32f, 0.94f, 1.0f, 0.85f);
            Color whitePink = new Color(1.0f, 0.90f, 1.0f, 0.92f);

            // 1. Đĩa Gợn Sóng Không Gian xoay dưới chân viên bi đang bị hút (gw_ball_warp_ripple.png)
            var rippleGo = new GameObject("BallWarpRippleHolder");
            rippleGo.transform.SetParent(transform, false);
            var rippleQuad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            rippleQuad.name = "BallWarpRippleQuad";
            var col = rippleQuad.GetComponent<Collider>();
            if (col != null) Destroy(col);
            rippleQuad.transform.SetParent(rippleGo.transform, false);
            rippleQuad.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            rippleQuad.transform.localScale = new Vector3(0.155f, 0.155f, 1f);
            var rMr = rippleQuad.GetComponent<MeshRenderer>();
            if (rMr != null)
            {
                rMr.sharedMaterial = SkillFx.GetGravityWellBallRippleMaterial();
                rMr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                rMr.receiveShadows = false;
            }
            rippleGo.AddComponent<SkillSpin>().degreesPerSecond = -240f;
            rippleGo.SetActive(false);
            ballRippleHolder = rippleGo.transform;

            // 2. Hai dải lụa năng lượng mảnh uốn cong trên mặt bàn nối từ vành hố đen ôm vào viên bi (như ảnh mẫu)
            for (int w = 0; w < warpTendrils.Length; w++)
            {
                Color cStart = (w == 0) ? magentaSoft : cyanSoft;
                var lr = SkillFx.NewLine("BallWarpTendril_" + w, transform, cStart, 0.0036f, false, TendrilPts);
                lr.alignment = LineAlignment.View;
                lr.startWidth = 0.0040f;
                lr.endWidth = 0.0022f;
                lr.startColor = cStart;
                lr.endColor = whitePink;
                lr.enabled = false;
                warpTendrils[w] = lr;
            }
        }

        private void Update()
        {
            float t = Time.time;

            if (innerSwirlRenderer != null && swirlPropBlock != null)
            {
                float pulse = 0.86f + 0.14f * Mathf.Sin(t * 3.8f);
                innerSwirlRenderer.GetPropertyBlock(swirlPropBlock);
                swirlPropBlock.SetColor("_Color", new Color(1f, 1f, 1f, pulse));
                innerSwirlRenderer.SetPropertyBlock(swirlPropBlock);
            }

            BallController pulledBall = null;
            float bestDist = outerRadius * 1.08f;
            Vector3 centerWorld = transform.position;
            if (ballManager != null && ballManager.AllBalls != null)
            {
                foreach (var b in ballManager.AllBalls)
                {
                    if (b == null || b.IsPocketed || b.IsAirborne) continue;
                    Vector3 d = b.transform.position - centerWorld;
                    d.y = 0f;
                    float dist = d.magnitude;
                    if (dist < bestDist && dist > 0.008f)
                    {
                        bestDist = dist;
                        pulledBall = b;
                    }
                }
            }

            if (pulledBall != null)
            {
                Vector3 ballLocal = pulledBall.transform.position - centerWorld;
                ballLocal.y = 0.0032f;

                if (ballRippleHolder != null)
                {
                    if (!ballRippleHolder.gameObject.activeSelf) ballRippleHolder.gameObject.SetActive(true);
                    ballRippleHolder.localPosition = ballLocal;
                }

                float ballAng = Mathf.Atan2(ballLocal.z, ballLocal.x);
                const float ballR = 0.0285f;
                Vector3 radial = new Vector3(Mathf.Cos(ballAng), 0f, Mathf.Sin(ballAng));
                Vector3 tangent = new Vector3(-radial.z, 0f, radial.x);

                for (int w = 0; w < warpTendrils.Length; w++)
                {
                    var lr = warpTendrils[w];
                    if (lr == null) continue;
                    if (!lr.enabled) lr.enabled = true;

                    float side = (w == 0) ? 1f : -1f;
                    float startAng = ballAng + side * 0.48f;
                    float startR = Mathf.Lerp(0.11f, outerRadius * 0.88f, (w == 0) ? 0.85f : 0.45f);
                    Vector3 pStart = new Vector3(Mathf.Cos(startAng) * startR, 0.0035f, Mathf.Sin(startAng) * startR);
                    Vector3 pEnd = ballLocal + tangent * (side * ballR * 0.92f) + Vector3.up * 0.004f;

                    for (int p = 0; p < TendrilPts; p++)
                    {
                        float u = p / (float)(TendrilPts - 1);
                        Vector3 pt = Vector3.Lerp(pStart, pEnd, u);
                        float env = Mathf.Sin(u * Mathf.PI);
                        float curve = Mathf.Sin(u * Mathf.PI * 1.5f - t * 6.5f + w * 2.2f) * 0.022f * env;
                        pt += radial * (curve * side) + tangent * (env * 0.016f * side);
                        pt.y = 0.0038f;
                        lr.SetPosition(p, pt);
                    }
                }
            }
            else
            {
                if (ballRippleHolder != null && ballRippleHolder.gameObject.activeSelf)
                    ballRippleHolder.gameObject.SetActive(false);
                for (int w = 0; w < warpTendrils.Length; w++)
                {
                    if (warpTendrils[w] != null && warpTendrils[w].enabled)
                        warpTendrils[w].enabled = false;
                }
            }
        }
    }

    // =========================================================================
    // THÀNH PHẦN 3D CHO SKILL #05: BI CÁI BÓNG MA (U MINH LINH HỒN - SPECTRAL WRAITH)
    // =========================================================================

    /// <summary>
    /// Màn Khói Trắng Sương Mù Linh Hồn 3D bao quanh Bi Cái (Phương Án 1: 1. SPECTRAL WRAITH - U MINH LINH HỒN):
    /// - Hệ thống ParticleSystem phun Khói Trắng Sương Mù Tinh Khiết (#FFFFFF -> #F0FAF8) bồng bềnh quanh bi cái.
    /// - 12 Lọn Khói Trắng Sương Mù 3D (pc_ectoplasm_smoke_wisp.png) chia làm 2 tầng (6 đám khói đệm dưới chân + 6 lọn khói trắng uốn cong vươn cao)
    ///   bốc lên từ Pháp Trận Cổ Ngữ ôm quanh quả bi cái trắng sứ giống hệt 100% Panel 1.
    /// - Tự động phát hiện khoảnh khắc bi cái lăn xuyên qua lòng bi đối thủ để kích hoạt vòng khói nổ &amp; âm thanh gió linh hồn Doppler.
    /// </summary>
    public class SkillPhantomWraithCueShroud : MonoBehaviour
    {
        private const int SmokeWispCount = 8;
        private SkillMatchController ctrl;
        private BallController cueBall;
        private readonly Transform[] wispQuads = new Transform[SmokeWispCount];
        private readonly MeshRenderer[] wispRenderers = new MeshRenderer[SmokeWispCount];
        private MaterialPropertyBlock wispProps;
        private readonly HashSet<int> triggeredBallIds = new HashSet<int>();
        private BallController[] cachedBalls;
        private UnityEngine.Camera cachedCam;
        private Color colMint;
        private Color colIce;
        private Color colWhite;

        public void Init(SkillMatchController controller, BallController cue, Color whiteCol, Color mintCol, Color iceCol)
        {
            ctrl = controller;
            cueBall = cue;
            cachedBalls = FindObjectsOfType<BallController>();
            cachedCam = UnityEngine.Camera.main;
            colWhite = whiteCol;
            colMint = mintCol;
            colIce = iceCol;
            wispProps = new MaterialPropertyBlock();

            Material smokeMat = SkillFx.GetPhantomEctoplasmSmokeMaterial();

            // 1. Hệ thống ParticleSystem phun Khói Linh Hồn 3D liên tục quanh Bi Cái (cấu hình bản trước, màu Trắng)
            var psGo = new GameObject("WraithCueSmokeParticles");
            psGo.transform.SetParent(transform, false);
            psGo.transform.localPosition = new Vector3(0f, -0.016f, 0f);
            var ps = psGo.AddComponent<ParticleSystem>();
            var psRenderer = psGo.GetComponent<ParticleSystemRenderer>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = ps.main;
            main.duration = 2.0f;
            main.loop = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.75f, 1.25f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.012f, 0.036f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.052f, 0.092f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.gravityModifier = -0.024f; // Khói sương trắng bốc nhẹ nhàng lên trên
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startColor = Color.white;
            main.playOnAwake = false;

            var colOverLife = ps.colorOverLifetime;
            colOverLife.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[]
                {
                    new GradientColorKey(colWhite, 0f),
                    new GradientColorKey(colMint, 0.50f),
                    new GradientColorKey(colIce, 1f)
                },
                new[]
                {
                    new GradientAlphaKey(0f, 0f),
                    new GradientAlphaKey(0.46f, 0.24f),
                    new GradientAlphaKey(0.32f, 0.64f),
                    new GradientAlphaKey(0f, 1f)
                });
            colOverLife.color = new ParticleSystem.MinMaxGradient(grad);

            var emission = ps.emission;
            emission.rateOverTime = 24f;

            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = 0.032f;
            shape.rotation = new Vector3(-90f, 0f, 0f);

            var sizeOverLife = ps.sizeOverLifetime;
            sizeOverLife.enabled = true;
            sizeOverLife.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                new Keyframe(0f, 0.62f),
                new Keyframe(0.45f, 1.04f),
                new Keyframe(1f, 1.42f)));

            var rotOverLife = ps.rotationOverLifetime;
            rotOverLife.enabled = true;
            rotOverLife.z = new ParticleSystem.MinMaxCurve(-0.85f, 0.85f);

            if (psRenderer != null)
            {
                psRenderer.renderMode = ParticleSystemRenderMode.Billboard;
                psRenderer.sharedMaterial = smokeMat;
                psRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                psRenderer.receiveShadows = false;
                psRenderer.sortingOrder = 5;
            }
            ps.Play();

            // 2. Tám Dải Lụa Khói Ma Trơi 3D (Billboard Smoke Wisps) xoáy nâng lên quanh Bi Cái y như bản trước (màu Trắng)
            for (int i = 0; i < SmokeWispCount; i++)
            {
                var qGo = GameObject.CreatePrimitive(PrimitiveType.Quad);
                qGo.name = "CueWraithSmokeWisp_" + i;
                var col = qGo.GetComponent<Collider>();
                if (col != null) Destroy(col);
                qGo.transform.SetParent(transform, false);
                qGo.transform.localScale = Vector3.zero;
                var mr = qGo.GetComponent<MeshRenderer>();
                if (mr != null)
                {
                    mr.sharedMaterial = smokeMat;
                    mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    mr.receiveShadows = false;
                    mr.sortingOrder = 6;
                }
                wispQuads[i] = qGo.transform;
                wispRenderers[i] = mr;
            }

            UpdateCueSmokeWisps();
        }

        private void LateUpdate()
        {
            UpdateCueSmokeWisps();

            // Kiểm tra khoảnh khắc Bi Cái lăn xuyên qua lòng viên bi đối thủ khi đang bắn
            if (ctrl != null && ctrl.IsShotInFlight && cueBall != null && UI.AimGuide.IgnoreBallPredicate != null)
            {
                if (cachedBalls == null || cachedBalls.Length == 0)
                    cachedBalls = FindObjectsOfType<BallController>();
                var allBalls = cachedBalls;
                Vector3 cuePos = cueBall.transform.position;
                const float passRadius = 0.054f; // ~ 2 * BallRadius
                for (int i = 0; i < allBalls.Length; i++)
                {
                    var b = allBalls[i];
                    if (b == null || b == cueBall || b.IsPocketed || !b.gameObject.activeInHierarchy) continue;
                    if (!UI.AimGuide.IgnoreBallPredicate(b)) continue;

                    Vector3 d = b.transform.position - cuePos;
                    d.y = 0f;
                    if (d.sqrMagnitude <= passRadius * passRadius)
                    {
                        if (triggeredBallIds.Add(b.BallNumber))
                        {
                            SkillAudio.PlayPhantomPassThrough();
                            SpawnPassThroughWraithBurst(b.transform.position);
                        }
                    }
                }
            }
            else if (triggeredBallIds.Count > 0)
            {
                triggeredBallIds.Clear();
            }
        }

        private void UpdateCueSmokeWisps()
        {
            float t = Time.time;
            if (cachedCam == null || !cachedCam.isActiveAndEnabled)
                cachedCam = UnityEngine.Camera.main;
            var cam = cachedCam;
            Vector3 camPos = cam != null ? cam.transform.position : (transform.position + new Vector3(0f, 1f, -1f));

            for (int i = 0; i < SmokeWispCount; i++)
            {
                var w = wispQuads[i];
                var mr = wispRenderers[i];
                if (w == null || mr == null) continue;

                float phase = Mathf.Repeat(t * 0.62f + i / (float)SmokeWispCount, 1f);
                float baseAng = i * (Mathf.PI * 2f / SmokeWispCount) + t * 0.85f;
                float r = Mathf.Lerp(0.044f, 0.022f, phase);
                float y = Mathf.Lerp(-0.018f, 0.042f, phase);

                Vector3 localPos = new Vector3(Mathf.Cos(baseAng) * r, y, Mathf.Sin(baseAng) * r);
                w.localPosition = localPos;

                Vector3 worldPos = transform.TransformPoint(localPos);
                Vector3 toCam = camPos - worldPos;
                if (toCam.sqrMagnitude > 0.0001f)
                {
                    float rollZ = Mathf.Sin(t * 2.4f + i * 1.7f) * 28f + phase * 65f;
                    w.rotation = Quaternion.LookRotation(-toCam.normalized, Vector3.up) * Quaternion.Euler(0f, 0f, rollZ);
                }

                float bell = Mathf.Sin(phase * Mathf.PI);
                float smoothFade = bell * Mathf.Sqrt(Mathf.Max(0f, bell));
                float scale = Mathf.Lerp(0.058f, 0.096f, bell);
                w.localScale = new Vector3(scale, scale * 1.14f, 1f);

                float alpha = smoothFade * 0.52f;
                Color c = Color.Lerp(colWhite, colMint, phase * 0.6f);
                c.a = alpha;
                mr.GetPropertyBlock(wispProps);
                wispProps.SetColor("_Color", c);
                mr.SetPropertyBlock(wispProps);
            }
        }

        private void SpawnPassThroughWraithBurst(Vector3 ballPos)
        {
            var go = new GameObject("WraithPassThroughSmokeBurst");
            go.transform.position = new Vector3(ballPos.x, ballPos.y - 0.022f, ballPos.z);
            SkillFx.NewCircle("OuterMintWave", go.transform, colWhite, 0.044f, 0.0055f, 36);
            SkillFx.NewCircle("InnerIceWave", go.transform, colMint, 0.030f, 0.0042f, 32);
            var fade = go.AddComponent<SkillExpandFade>();
            fade.maxScale = 2.65f;
            fade.duration = 0.48f;
        }
    }

    /// <summary>
    /// Hào Quang Khói Linh Hồn &amp; Vòng Tròn Nét Đứt dưới chân từng viên Bi Đối Thủ đang còn trên bàn (#9, #11... trong Panel 1):
    /// - Chạy trực tiếp trên auraRoot độc lập để luôn tự hủy ngay lập tức nếu viên bi rơi xuống lỗ (IsPocketed) hoặc bị ẩn,
    ///   loại bỏ hoàn toàn 100% hiện tượng kẹt hình khói ở miệng lỗ!
    /// </summary>
    public class SkillPhantomBallWraithAura : MonoBehaviour
    {
        private const int WispCount = 5;
        private static readonly Dictionary<BallController, SkillPhantomBallWraithAura> activeAuras = new Dictionary<BallController, SkillPhantomBallWraithAura>();

        private BallController targetBall;
        private float surfaceY;
        private Transform dashedRingHolder;
        private readonly Transform[] smokeWisps = new Transform[WispCount];
        private readonly MeshRenderer[] smokeRenderers = new MeshRenderer[WispCount];
        private MaterialPropertyBlock propBlock;
        private Color primarySmokeCol;
        private Color secondarySmokeCol;

        public static void Attach(BallController ball, float clothY)
        {
            if (ball == null) return;
            Detach(ball);
            // TUYỆT ĐỐI không gắn hiệu ứng lên bi đã vào lỗ hoặc đang inactive!
            if (ball.IsPocketed || !ball.gameObject.activeInHierarchy) return;

            var rootGo = new GameObject("PhantomBallWraithAura_" + ball.BallNumber);
            Vector3 pos = ball.transform.position;
            rootGo.transform.position = new Vector3(pos.x, clothY + 0.002f, pos.z);

            var comp = rootGo.AddComponent<SkillPhantomBallWraithAura>();
            comp.targetBall = ball;
            comp.surfaceY = clothY;
            activeAuras[ball] = comp;
            comp.BuildVisuals();
        }

        public static void Detach(BallController ball)
        {
            if (ball == null) return;
            if (activeAuras.TryGetValue(ball, out var existing))
            {
                activeAuras.Remove(ball);
                if (existing != null && existing.gameObject != null)
                {
                    Destroy(existing.gameObject);
                }
            }
        }

        private void BuildVisuals()
        {
            propBlock = new MaterialPropertyBlock();

            // Phối xen kẽ 2 tông màu đúng y hệt Panel 1: Bi #9 Xanh Ngọc Linh Hồn (#40FFD0), Bi #11 Tím U Minh (#A86BFF)
            bool useMintPalette = (targetBall.BallNumber == 9) || (targetBall.BallNumber != 11 && (targetBall.BallNumber % 2 == 1));
            if (useMintPalette)
            {
                primarySmokeCol = new Color(0.28f, 1.00f, 0.84f, 1f);   // Ectoplasm Mint
                secondarySmokeCol = new Color(0.75f, 0.99f, 0.96f, 1f); // Pale Spectral Ice
            }
            else
            {
                primarySmokeCol = new Color(0.72f, 0.48f, 1.00f, 1f);   // Phantom Violet
                secondarySmokeCol = new Color(0.45f, 0.88f, 1.00f, 1f); // Spectral Cyan-Violet
            }

            // 1. Vòng Tròn Nét Đứt Linh Hồn (Dashed Spirit Ring - 14 đoạn nét đứt mảnh) dưới chân bi đối thủ (khớp 100% Panel 1!)
            var ringGo = new GameObject("DashedSpiritRing");
            ringGo.transform.SetParent(transform, false);
            dashedRingHolder = ringGo.transform;

            const int dashCount = 14;
            const float ringR = 0.044f;
            float stepDeg = 360f / dashCount;
            for (int d = 0; d < dashCount; d++)
            {
                float a0 = d * stepDeg + 4f;
                float a1 = (d + 1) * stepDeg - 6f;
                SkillFx.NewArc("SpiritDash_" + d, dashedRingHolder, primarySmokeCol, ringR, 0.0024f, a0, a1, 5);
            }
            SkillFx.NewCircle("InnerFaintSpiritCircle", dashedRingHolder, new Color(secondarySmokeCol.r, secondarySmokeCol.g, secondarySmokeCol.b, 0.52f), 0.033f, 0.0016f, 32);

            // 2. Hệ thống ParticleSystem phun Khói Linh Hồn 3D quanh từng Bi Đối Thủ y như bản trước
            Material smokeMat = SkillFx.GetPhantomEctoplasmSmokeMaterial();
            var psGo = new GameObject("OpponentBallWraithParticles");
            psGo.transform.SetParent(transform, false);
            psGo.transform.localPosition = new Vector3(0f, 0.008f, 0f);
            var ps = psGo.AddComponent<ParticleSystem>();
            var psRenderer = psGo.GetComponent<ParticleSystemRenderer>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = ps.main;
            main.duration = 2.0f;
            main.loop = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.68f, 1.15f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.010f, 0.030f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.046f, 0.080f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.gravityModifier = -0.020f;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.startColor = Color.white;
            main.playOnAwake = false;

            var colOverLife = ps.colorOverLifetime;
            colOverLife.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[]
                {
                    new GradientColorKey(secondarySmokeCol, 0f),
                    new GradientColorKey(primarySmokeCol, 0.55f),
                    new GradientColorKey(primarySmokeCol, 1f)
                },
                new[]
                {
                    new GradientAlphaKey(0f, 0f),
                    new GradientAlphaKey(0.42f, 0.25f),
                    new GradientAlphaKey(0.28f, 0.68f),
                    new GradientAlphaKey(0f, 1f)
                });
            colOverLife.color = new ParticleSystem.MinMaxGradient(grad);

            var emission = ps.emission;
            emission.rateOverTime = 14f;

            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = 0.028f;
            shape.rotation = new Vector3(-90f, 0f, 0f);

            var sizeOverLife = ps.sizeOverLifetime;
            sizeOverLife.enabled = true;
            sizeOverLife.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                new Keyframe(0f, 0.60f),
                new Keyframe(0.5f, 1.04f),
                new Keyframe(1f, 1.36f)));

            var rotOverLife = ps.rotationOverLifetime;
            rotOverLife.enabled = true;
            rotOverLife.z = new ParticleSystem.MinMaxCurve(-0.75f, 0.75f);

            if (psRenderer != null)
            {
                psRenderer.renderMode = ParticleSystemRenderMode.Billboard;
                psRenderer.sharedMaterial = smokeMat;
                psRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                psRenderer.receiveShadows = false;
                psRenderer.sortingOrder = 4;
            }
            ps.Play();

            // 3. Năm Dải Lụa Khói Ma Trơi 3D (pc_ectoplasm_smoke_wisp.png) ôm quanh viên bi đối thủ y như bản trước
            for (int i = 0; i < WispCount; i++)
            {
                var qGo = GameObject.CreatePrimitive(PrimitiveType.Quad);
                qGo.name = "BallWraithWisp_" + i;
                var col = qGo.GetComponent<Collider>();
                if (col != null) Destroy(col);
                qGo.transform.SetParent(transform, false);
                qGo.transform.localScale = Vector3.zero;
                var mr = qGo.GetComponent<MeshRenderer>();
                if (mr != null)
                {
                    mr.sharedMaterial = smokeMat;
                    mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    mr.receiveShadows = false;
                    mr.sortingOrder = 5;
                }
                smokeWisps[i] = qGo.transform;
                smokeRenderers[i] = mr;
            }

            UpdateBallAuraTransforms();
        }

        private void LateUpdate()
        {
            if (targetBall == null || targetBall.IsPocketed || !targetBall.gameObject.activeInHierarchy)
            {
                if (targetBall != null) activeAuras.Remove(targetBall);
                Destroy(gameObject);
                return;
            }

            UpdateBallAuraTransforms();
        }

        private void UpdateBallAuraTransforms()
        {
            if (targetBall == null) return;
            Vector3 bPos = targetBall.transform.position;
            transform.position = new Vector3(bPos.x, surfaceY + 0.002f, bPos.z);

            if (dashedRingHolder != null)
            {
                dashedRingHolder.Rotate(0f, 28f * Time.deltaTime, 0f, Space.Self);
            }

            float t = Time.time + targetBall.BallNumber * 0.7f;
            var cam = UnityEngine.Camera.main;
            Vector3 camPos = cam != null ? cam.transform.position : (bPos + new Vector3(0f, 1f, -1f));

            for (int i = 0; i < WispCount; i++)
            {
                var w = smokeWisps[i];
                var mr = smokeRenderers[i];
                if (w == null || mr == null) continue;

                float phase = Mathf.Repeat(t * 0.55f + i / (float)WispCount, 1f);
                float ang = i * (Mathf.PI * 2f / WispCount) + t * 0.65f;
                float r = Mathf.Lerp(0.038f, 0.020f, phase);
                float y = Mathf.Lerp(0.010f, 0.052f, phase);

                Vector3 localPos = new Vector3(Mathf.Cos(ang) * r, y, Mathf.Sin(ang) * r);
                w.localPosition = localPos;

                Vector3 worldPos = transform.TransformPoint(localPos);
                Vector3 toCam = camPos - worldPos;
                if (toCam.sqrMagnitude > 0.0001f)
                {
                    float rollZ = Mathf.Sin(t * 2.2f + i * 1.9f) * 24f + phase * 48f;
                    w.rotation = Quaternion.LookRotation(-toCam.normalized, Vector3.up) * Quaternion.Euler(0f, 0f, rollZ);
                }

                float bell = Mathf.Sin(phase * Mathf.PI);
                float smoothFade = bell * Mathf.Sqrt(Mathf.Max(0f, bell));
                float scale = Mathf.Lerp(0.048f, 0.080f, bell);
                w.localScale = new Vector3(scale, scale * 1.12f, 1f);

                float alpha = smoothFade * 0.46f;
                Color c = Color.Lerp(secondarySmokeCol, primarySmokeCol, phase);
                c.a = alpha;
                mr.GetPropertyBlock(propBlock);
                propBlock.SetColor("_Color", c);
                mr.SetPropertyBlock(propBlock);
            }
        }

        private void OnDestroy()
        {
            if (targetBall != null && activeAuras.TryGetValue(targetBall, out var cur) && cur == this)
            {
                activeAuras.Remove(targetBall);
            }
        }
    }

    // =========================================================================
    // THÀNH PHẦN 3D CHO SKILL #11: HOÁN VỊ KHÔNG GIAN (MA TRẬN SỐ HÓA VOXEL - CYBER MATRIX)
    // =========================================================================

    /// <summary>
    /// Đám Mây 14 Hạt Khối Vuông Voxel 3D (SkillCyberVoxelClusterAnim) lơ lửng và trồi lên quanh viên bi
    /// bên trong Ống Trụ Công Nghệ Trong Suốt 3D (khớp 100% Panel 3: Cyber-Matrix Voxel Teleport).
    /// </summary>
    public class SkillCyberVoxelClusterAnim : MonoBehaviour
    {
        private const int VoxelCount = 14;
        private readonly Transform[] voxels = new Transform[VoxelCount];
        private readonly float[] baseAngles = new float[VoxelCount];
        private readonly float[] baseRadii = new float[VoxelCount];
        private readonly float[] speeds = new float[VoxelCount];

        public void Init(Color primaryColor, Color accentColor)
        {
            Color whiteEdge = new Color(0.95f, 1.0f, 1.0f, 1f);
            for (int i = 0; i < VoxelCount; i++)
            {
                bool isPrimary = (i % 3 != 0);
                Color bodyCol = isPrimary ? primaryColor : accentColor;
                float size = Mathf.Lerp(0.0070f, 0.0138f, ((i * 7) % 10) / 9f);
                var vGo = SkillFx.CreateCyberVoxelCube("MatrixVoxel_" + i, transform, size, bodyCol, whiteEdge);
                voxels[i] = vGo.transform;
                baseAngles[i] = i * (Mathf.PI * 2f / VoxelCount);
                baseRadii[i] = Mathf.Lerp(0.018f, 0.044f, (i % 4) / 3f);
                speeds[i] = Mathf.Lerp(0.52f, 0.92f, (i % 5) / 4f);
            }
        }

        private void Update()
        {
            float t = Time.time;
            for (int i = 0; i < VoxelCount; i++)
            {
                var v = voxels[i];
                if (v == null) continue;

                float phase = Mathf.Repeat(t * speeds[i] + i * 0.14f, 1f);
                float ang = baseAngles[i] + t * (i % 2 == 0 ? 1.15f : -1.05f);
                float r = baseRadii[i] * Mathf.Lerp(1.08f, 0.68f, phase);
                float y = Mathf.Lerp(0.010f, 0.185f, phase);

                v.localPosition = new Vector3(Mathf.Cos(ang) * r, y, Mathf.Sin(ang) * r);
                v.Rotate(new Vector3(115f, 175f, 90f) * Time.deltaTime, Space.Self);
            }
        }
    }

    /// <summary>
    /// Mạch Dẫn Bản Mạch Điện Tử Trên Mặt Nỉ &amp; Dòng Chảy Hạt Voxel 3D (SkillCyberMatrixConduit):
    /// - Dải Bản Mạch PCB (qs_cyber_circuit_conduit.png) nằm sát mặt nỉ nối liền Ma Trận Lục Giác A và Ma Trận Lục Giác B.
    /// - 2 Đường Ray Biên phát sáng + 12 Khối Vuông Voxel 3D trượt dọc theo mạch dẫn (khớp 100% Panel 3!).
    /// </summary>
    public class SkillCyberMatrixConduit : MonoBehaviour
    {
        private const int ConduitVoxelCount = 12;
        private Transform conduitQuad;
        private LineRenderer leftRail;
        private LineRenderer rightRail;
        private LineRenderer centerBus;
        private readonly Transform[] streamVoxels = new Transform[ConduitVoxelCount];
        private Vector3 ptA;
        private Vector3 ptB;
        private float surfaceY;

        public void Init(Color colA, Color colB)
        {
            Color whiteHot = new Color(0.94f, 1.0f, 1.0f, 1f);

            var qGo = GameObject.CreatePrimitive(PrimitiveType.Quad);
            qGo.name = "CyberCircuitConduitQuad";
            var col = qGo.GetComponent<Collider>();
            if (col != null) Destroy(col);
            qGo.transform.SetParent(transform, false);
            var mr = qGo.GetComponent<MeshRenderer>();
            if (mr != null)
            {
                mr.sharedMaterial = SkillFx.GetQuantumCyberCircuitConduitMaterial();
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                mr.receiveShadows = false;
                mr.sortingOrder = 2;
            }
            conduitQuad = qGo.transform;

            leftRail = SkillFx.NewLine("ConduitLeftRail", transform, colA, 0.0042f, false, 2, true);
            leftRail.alignment = LineAlignment.View;
            leftRail.startColor = colA;
            leftRail.endColor = colB;

            rightRail = SkillFx.NewLine("ConduitRightRail", transform, colA, 0.0042f, false, 2, true);
            rightRail.alignment = LineAlignment.View;
            rightRail.startColor = colA;
            rightRail.endColor = colB;

            centerBus = SkillFx.NewLine("ConduitCenterBus", transform, whiteHot, 0.0028f, false, 2, true);
            centerBus.alignment = LineAlignment.View;
            centerBus.startColor = Color.Lerp(colA, whiteHot, 0.55f);
            centerBus.endColor = Color.Lerp(colB, whiteHot, 0.55f);

            for (int i = 0; i < ConduitVoxelCount; i++)
            {
                bool fromA = (i % 2 == 0);
                Color vCol = fromA ? colA : colB;
                float sz = Mathf.Lerp(0.0072f, 0.0135f, (i % 4) / 3f);
                var vGo = SkillFx.CreateCyberVoxelCube("ConduitVoxel_" + i, transform, sz, vCol, whiteHot);
                streamVoxels[i] = vGo.transform;
            }
        }

        public void UpdateEndpoints(Vector3 a, Vector3 b, float clothY)
        {
            ptA = a;
            ptB = b;
            surfaceY = clothY;
            RefreshGeometry();
        }

        private void Update()
        {
            RefreshGeometry();
        }

        private void RefreshGeometry()
        {
            Vector3 d = new Vector3(ptB.x - ptA.x, 0f, ptB.z - ptA.z);
            float dist = d.magnitude;
            if (dist < 0.02f)
            {
                if (conduitQuad != null) conduitQuad.gameObject.SetActive(false);
                if (leftRail != null) leftRail.enabled = false;
                if (rightRail != null) rightRail.enabled = false;
                if (centerBus != null) centerBus.enabled = false;
                for (int i = 0; i < ConduitVoxelCount; i++)
                    if (streamVoxels[i] != null) streamVoxels[i].gameObject.SetActive(false);
                return;
            }

            Vector3 dir = d / dist;
            Vector3 perp = new Vector3(-dir.z, 0f, dir.x);
            Vector3 mid = (ptA + ptB) * 0.5f;
            float y = surfaceY + 0.0025f;

            if (conduitQuad != null)
            {
                if (!conduitQuad.gameObject.activeSelf) conduitQuad.gameObject.SetActive(true);
                conduitQuad.position = new Vector3(mid.x, y, mid.z);
                float angleDeg = Mathf.Atan2(dir.z, dir.x) * Mathf.Rad2Deg;
                conduitQuad.rotation = Quaternion.Euler(90f, -angleDeg, 0f);
                conduitQuad.localScale = new Vector3(dist, 0.132f, 1f);
            }

            const float railHalfW = 0.038f;
            Vector3 pA = new Vector3(ptA.x, y + 0.0008f, ptA.z);
            Vector3 pB = new Vector3(ptB.x, y + 0.0008f, ptB.z);

            if (leftRail != null)
            {
                leftRail.enabled = true;
                leftRail.SetPosition(0, pA + perp * railHalfW);
                leftRail.SetPosition(1, pB + perp * railHalfW);
            }
            if (rightRail != null)
            {
                rightRail.enabled = true;
                rightRail.SetPosition(0, pA - perp * railHalfW);
                rightRail.SetPosition(1, pB - perp * railHalfW);
            }
            if (centerBus != null)
            {
                centerBus.enabled = true;
                centerBus.SetPosition(0, pA);
                centerBus.SetPosition(1, pB);
            }

            float t = Time.time;
            for (int i = 0; i < ConduitVoxelCount; i++)
            {
                var v = streamVoxels[i];
                if (v == null) continue;
                if (!v.gameObject.activeSelf) v.gameObject.SetActive(true);

                bool forward = (i % 2 == 0);
                float phase = Mathf.Repeat(t * 0.85f + i / (float)ConduitVoxelCount, 1f);
                float u = forward ? phase : (1f - phase);
                float laneOffset = ((i % 3) - 1) * 0.018f + Mathf.Sin(u * Mathf.PI * 3f + i) * 0.009f;
                float heightY = surfaceY + 0.014f + Mathf.Sin(u * Mathf.PI) * 0.026f + (i % 2) * 0.009f;

                Vector3 pos = Vector3.Lerp(pA, pB, u) + perp * laneOffset;
                pos.y = heightY;
                v.position = pos;
                v.Rotate(new Vector3(140f, 220f, 95f) * Time.deltaTime, Space.Self);
            }
        }
    }
}


