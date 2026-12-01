using System;
using System.Collections;
using System.Collections.Generic;
using ExitGames.Client.Photon;
using Photon.Pun;
using Photon.Realtime;
using UnityEngine;
using UnityEngine.UI;
using Game.Billiards.Network;

namespace Game.Billiards.Skills
{
    /// <summary>
    /// Hộp thư nhận lá bài đối thủ chọn: đăng ký ngay khi vào scene trận để không bỏ lỡ gói tin
    /// nếu máy đối thủ chọn xong trước khi máy này mở màn hình rút bài.
    /// </summary>
    public class SkillDraftInbox : MonoBehaviour, IOnEventCallback
    {
        private static SkillDraftInbox instance;
        private static readonly Dictionary<int, SkillId> picks = new Dictionary<int, SkillId>();

        public static void Ensure()
        {
            if (instance != null) return;
            picks.Clear();
            var go = new GameObject("SkillDraftInbox");
            instance = go.AddComponent<SkillDraftInbox>();
        }

        /// <summary>Xóa lựa chọn của ván trước để chuẩn bị rút bài cho ván mới.</summary>
        public static void ClearPicks()
        {
            Ensure();
            picks.Clear();
        }

        public static bool TryGetPick(int playerIdx, out SkillId id) => picks.TryGetValue(playerIdx, out id);

        private void OnEnable() { PhotonNetwork.AddCallbackTarget(this); }
        private void OnDisable() { PhotonNetwork.RemoveCallbackTarget(this); }
        private void OnDestroy() { if (instance == this) instance = null; }

        public void OnEvent(EventData photonEvent)
        {
            if (photonEvent.Code != NetworkConstants.EVENT_SKILL_DRAFT_PICK) return;
            if (photonEvent.CustomData is int[] d && d.Length >= 2 && d[0] >= 0 && d[0] <= 1)
            {
                picks[d[0]] = (SkillId)d[1];
            }
        }
    }

    /// <summary>
    /// Màn hình rút bài đầu mỗi ván chế độ Đấu Tuyệt Kỹ:
    /// 3 lá bài Ma Sói úp mặt sau cam sẫm nâu -> đồng loạt xoay tại chỗ quanh trục dọc (3 vòng, chậm dần) -> dừng cùng lúc ở mặt trước.
    /// Người chơi chọn 1 lá (click / phím 1-3, SPACE để khóa; hết 12 giây tự khóa lá đang chọn), sau đó lật bài đối đầu 2 người.
    /// </summary>
    public class SkillDraftUI : MonoBehaviour
    {
        public static bool IsRunning { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            IsRunning = false;
        }

        private const float SpinDuration = 1.6f;
        private const float PickDuration = 12f;
        private const float RemoteWaitTimeout = 18f;

        private int localIdx;
        private int seed;
        private string nameA, nameB;
        private Action<SkillId, SkillId> onDone;

        private RectTransform root;
        private Text titleText, timerText, statusText;
        private readonly Image[] cardImages = new Image[3];
        private readonly RectTransform[] cardFrames = new RectTransform[3];
        private readonly Text[] tagTexts = new Text[3];
        private SkillId[] options;
        private int selected = -1;
        private bool locked;
        private Button lockButton;

        private void OnDestroy()
        {
            if (Audio.AudioManager.Instance != null)
            {
                Audio.AudioManager.Instance.StopTimerTick();
            }
            IsRunning = false;
        }

        public static void Play(MonoBehaviour host, int localPlayerIdx, int matchSeed, string playerAName, string playerBName, Action<SkillId, SkillId> done)
        {
            SkillDraftInbox.ClearPicks();
            var canvas = SkillUiKit.FindRootCanvas();
            if (canvas == null)
            {
                var a = SkillDefinitions.DraftOptions(matchSeed, 0)[0];
                var b = SkillDefinitions.DraftOptions(matchSeed, 1)[0];
                done?.Invoke(a, b);
                return;
            }
            IsRunning = true;
            var rt = SkillUiKit.NewOverlayRoot("SkillDraftOverlay", canvas, 950);
            var ui = rt.gameObject.AddComponent<SkillDraftUI>();
            ui.root = rt;
            ui.localIdx = localPlayerIdx;
            ui.seed = matchSeed;
            ui.nameA = playerAName;
            ui.nameB = playerBName;
            ui.onDone = done;
            ui.StartCoroutine(ui.Run());
        }

        private IEnumerator Run()
        {
            IsRunning = true;
            SkillUiKit.CursorRequests++;
            options = SkillDefinitions.DraftOptions(seed, localIdx);
            Build();

            // 1. Âm thanh rút 3 lá bài + đồng loạt xoay tại chỗ quanh trục dọc rồi dừng cùng lúc
            SkillAudio.PlayCardDealSwipe();
            SkillAudio.PlayCardSpinFullPreview();
            float t = 0f;
            while (t < SpinDuration)
            {
                t += Time.unscaledDeltaTime;
                float k = Mathf.Clamp01(t / SpinDuration);
                float ease = 1f - Mathf.Pow(1f - k, 3f);
                float angle = ease * 3f * Mathf.PI; // 1.5 vòng lật = kết thúc ở mặt trước
                float c = Mathf.Cos(angle);
                bool front = c < 0f;
                for (int i = 0; i < 3; i++)
                {
                    cardImages[i].sprite = front ? SkillDefinitions.CardSprite(options[i]) : SkillDefinitions.CardBackSprite();
                    SkillLocalization.AttachOrUpdateCardOverlay(cardImages[i], front ? options[i] : SkillId.None);
                    cardFrames[i].localScale = new Vector3(Mathf.Max(0.04f, Mathf.Abs(c)), 1f, 1f);
                }
                yield return null;
            }
            for (int i = 0; i < 3; i++)
            {
                cardImages[i].sprite = SkillDefinitions.CardSprite(options[i]);
                SkillLocalization.AttachOrUpdateCardOverlay(cardImages[i], options[i]);
                cardFrames[i].localScale = Vector3.one;
                cardFrames[i].gameObject.AddComponent<SkillHoverScale>().hoverScale = 1.05f;
            }
            SkillAudio.PlayCardRevealStopSnap();
            // Nhịp nảy nhẹ khi đồng loạt dừng
            float bounce = 0f;
            while (bounce < 0.25f)
            {
                bounce += Time.unscaledDeltaTime;
                float s = 1f + 0.06f * Mathf.Sin(bounce / 0.25f * Mathf.PI);
                for (int i = 0; i < 3; i++) cardFrames[i].localScale = Vector3.one * s;
                yield return null;
            }
            for (int i = 0; i < 3; i++) cardFrames[i].localScale = Vector3.one;

            // 2. Chọn 1 lá
            Select(0, false);
            lockButton.gameObject.SetActive(true);
            float remaining = PickDuration;
            int lastDraftTickSec = -1;
            while (!locked)
            {
                remaining -= Time.unscaledDeltaTime;
                int wholeSec = Mathf.CeilToInt(Mathf.Max(0f, remaining));
                timerText.text = SkillLocalization.Format("draft_timer", wholeSec);
                if (wholeSec != lastDraftTickSec)
                {
                    lastDraftTickSec = wholeSec;
                    if (remaining > 0f && remaining <= 5f && Audio.AudioManager.Instance != null)
                    {
                        Audio.AudioManager.Instance.PlayTimerTick();
                    }
                }
                if (UnityEngine.Input.GetKeyDown(KeyCode.Alpha1) || UnityEngine.Input.GetKeyDown(KeyCode.Keypad1)) Select(0);
                if (UnityEngine.Input.GetKeyDown(KeyCode.Alpha2) || UnityEngine.Input.GetKeyDown(KeyCode.Keypad2)) Select(1);
                if (UnityEngine.Input.GetKeyDown(KeyCode.Alpha3) || UnityEngine.Input.GetKeyDown(KeyCode.Keypad3)) Select(2);
                if (UnityEngine.Input.GetKeyDown(KeyCode.Space) || UnityEngine.Input.GetKeyDown(KeyCode.Return) || UnityEngine.Input.GetKeyDown(KeyCode.KeypadEnter)) Lock();
                if (remaining <= 0f) Lock();
                UpdateRemoteBadge();
                yield return null;
            }
            if (Audio.AudioManager.Instance != null)
            {
                Audio.AudioManager.Instance.StopTimerTick();
            }

            // 3. Chờ đối thủ
            SkillId mine = options[selected];
            int remoteIdx = 1 - localIdx;
            float wait = 0f;
            SkillId remote;
            while (!SkillDraftInbox.TryGetPick(remoteIdx, out remote))
            {
                wait += Time.unscaledDeltaTime;
                timerText.text = "";
                statusText.text = SkillLocalization.Get("draft_locked_waiting");
                if (wait >= RemoteWaitTimeout || !PhotonNetwork.InRoom)
                {
                    remote = SkillDefinitions.DraftOptions(seed, remoteIdx)[0];
                    break;
                }
                yield return null;
            }

            SkillId skillA = localIdx == 0 ? mine : remote;
            SkillId skillB = localIdx == 0 ? remote : mine;

            // 4. Lật bài đối đầu
            yield return ShowFaceOff(skillA, skillB);

            // Chờ nhả hết phím/chuột trước khi mở khóa thao tác trận đấu để không bị dính phím Enter/Space/Click sang lượt phá bi
            float guardWait = 0f;
            while (guardWait < 0.35f && (UnityEngine.Input.GetMouseButton(0) || UnityEngine.Input.GetKey(KeyCode.Space) || UnityEngine.Input.GetKey(KeyCode.Return) || UnityEngine.Input.GetKey(KeyCode.KeypadEnter)))
            {
                guardWait += Time.unscaledDeltaTime;
                yield return null;
            }
            yield return null;

            SkillUiKit.CursorRequests = Mathf.Max(0, SkillUiKit.CursorRequests - 1);
            IsRunning = false;
            Destroy(root.gameObject);
            onDone?.Invoke(skillA, skillB);
        }

        private void Build()
        {
            var dim = SkillUiKit.NewImage("Dim", root, new Color(0.03f, 0.02f, 0.01f, 0.88f), null, true);
            SkillUiKit.Stretch(dim.rectTransform);

            var panel = SkillUiKit.NewImage("Panel", root, SkillUiKit.DarkBrown, null, true);
            SkillUiKit.Place(panel.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1280f, 760f));
            SkillUiKit.AddFrame(panel, SkillUiKit.Amber, 3f);

            titleText = SkillUiKit.NewText("Title", panel.transform, SkillLocalization.Get("draft_title"), 30, SkillUiKit.Cream);
            SkillUiKit.Place(titleText.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -42f), new Vector2(1100f, 42f));

            timerText = SkillUiKit.NewText("Timer", panel.transform, SkillLocalization.Get("draft_dealing"), 17, SkillUiKit.AmberBright, FontStyle.Normal);
            SkillUiKit.Place(timerText.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -80f), new Vector2(900f, 26f));

            statusText = SkillUiKit.NewText("Status", panel.transform, "", 15, new Color(0.55f, 1f, 0.7f));
            SkillUiKit.Place(statusText.rectTransform, new Vector2(1f, 1f), new Vector2(-30f, -30f), new Vector2(460f, 24f), new Vector2(1f, 1f));
            statusText.alignment = TextAnchor.MiddleRight;

            const float cw = 300f, ch = 431f, gap = 60f;
            for (int i = 0; i < 3; i++)
            {
                float x = (i - 1) * (cw + gap);
                var frame = SkillUiKit.NewRect("CardSlot" + i, panel.transform);
                SkillUiKit.Place(frame, new Vector2(0.5f, 0.5f), new Vector2(x, -10f), new Vector2(cw, ch));
                cardFrames[i] = frame;

                var img = SkillUiKit.NewImage("Card_" + i, frame, Color.white, SkillDefinitions.CardBackSprite(), true);
                SkillUiKit.Stretch(img.rectTransform);
                img.preserveAspect = true;
                cardImages[i] = img;
                int captured = i;
                var btn = img.gameObject.AddComponent<Button>();
                btn.transition = Selectable.Transition.None;
                img.gameObject.AddComponent<Game.Billiards.Audio.SuppressDefaultClickSound>();
                btn.onClick.AddListener(() => { if (!locked) Select(captured); });

                var tagBg = SkillUiKit.NewParallelogram("Tag", frame, new Color(1f, 0.80f, 0.18f, 1f), new Color(1f, 0.94f, 0.6f, 1f), 9f, true, out _);
                SkillUiKit.Place(tagBg.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, 14f), new Vector2(194f, 28f));
                tagTexts[i] = SkillUiKit.NewText("Text", tagBg.transform, SkillLocalization.Format("draft_selected_tag", i + 1), 13, new Color(0.12f, 0.06f, 0.02f));
                SkillUiKit.Stretch(tagTexts[i].rectTransform);
                tagBg.gameObject.SetActive(false);
            }

            lockButton = SkillUiKit.NewButton("BtnLock", panel.transform, SkillLocalization.Get("draft_lock_btn"), new Vector2(0.5f, 0f), new Vector2(0f, 46f),
                new Vector2(340f, 50f), new Color(0.85f, 0.55f, 0.08f, 1f), new Color(1f, 0.9f, 0.4f, 1f), Lock, 18, new Color(0.12f, 0.06f, 0.02f));
            lockButton.gameObject.AddComponent<Game.Billiards.Audio.SuppressDefaultClickSound>();
            lockButton.gameObject.SetActive(false);
        }

        private void Select(int idx, bool playSound = true)
        {
            int next = Mathf.Clamp(idx, 0, 2);
            selected = next;
            if (playSound)
            {
                SkillAudio.PlayCardSelectFlip(0.96f + selected * 0.05f);
            }
            for (int i = 0; i < 3; i++)
            {
                if (tagTexts[i] != null)
                {
                    tagTexts[i].text = SkillLocalization.Format("draft_selected_tag", i + 1);
                    tagTexts[i].transform.parent.gameObject.SetActive(i == selected);
                }
                if (cardImages[i] != null) cardImages[i].color = i == selected ? Color.white : new Color(0.72f, 0.72f, 0.72f, 1f);
            }
        }

        private void Lock()
        {
            if (locked || options == null) return;
            locked = true;
            if (lockButton != null) lockButton.gameObject.SetActive(false);
            if (PhotonNetwork.InRoom)
            {
                var opts = new RaiseEventOptions { Receivers = ReceiverGroup.Others };
                PhotonNetwork.RaiseEvent(NetworkConstants.EVENT_SKILL_DRAFT_PICK, new[] { localIdx, (int)options[selected] }, opts, SendOptions.SendReliable);
            }
            SkillAudio.PlayCardLockSeal();
            for (int i = 0; i < 3; i++)
            {
                if (i != selected && cardFrames[i] != null) cardFrames[i].gameObject.SetActive(false);
            }
            if (cardFrames[selected] != null) cardFrames[selected].anchoredPosition = new Vector2(0f, -10f);
        }

        private void UpdateRemoteBadge()
        {
            if (statusText == null) return;
            statusText.text = SkillDraftInbox.TryGetPick(1 - localIdx, out _)
                ? SkillLocalization.Get("draft_opp_locked")
                : SkillLocalization.Get("draft_opp_picking");
        }

        private IEnumerator ShowFaceOff(SkillId a, SkillId b)
        {
            foreach (Transform child in root) Destroy(child.gameObject);
            yield return null;

            SkillAudio.PlayFaceOffReveal();

            var dim = SkillUiKit.NewImage("Dim", root, new Color(0.03f, 0.02f, 0.01f, 0.9f), null, true);
            SkillUiKit.Stretch(dim.rectTransform);
            var title = SkillUiKit.NewText("Title", root, SkillLocalization.Get("draft_faceoff_title"), 38, SkillUiKit.AmberBright);
            SkillUiKit.Place(title.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 300f), new Vector2(1000f, 50f));
            var vs = SkillUiKit.NewText("VS", root, "VS", 54, SkillUiKit.Cream);
            SkillUiKit.Place(vs.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 0f), new Vector2(160f, 70f));

            RectTransform left = BuildFaceCard(a, nameA, -300f);
            RectTransform right = BuildFaceCard(b, nameB, 300f);

            float t = 0f;
            while (t < 0.45f)
            {
                t += Time.unscaledDeltaTime;
                float k = 1f - Mathf.Pow(1f - Mathf.Clamp01(t / 0.45f), 3f);
                left.anchoredPosition = new Vector2(Mathf.Lerp(-900f, -300f, k), 0f);
                right.anchoredPosition = new Vector2(Mathf.Lerp(900f, 300f, k), 0f);
                yield return null;
            }
            float hold = 0f;
            while (hold < 2.2f) { hold += Time.unscaledDeltaTime; yield return null; }
        }

        private RectTransform BuildFaceCard(SkillId id, string playerName, float x)
        {
            var frame = SkillUiKit.NewRect("Face_" + playerName, root);
            SkillUiKit.Place(frame, new Vector2(0.5f, 0.5f), new Vector2(x, 0f), new Vector2(300f, 431f));
            var img = SkillUiKit.NewImage("Card", frame, Color.white, SkillDefinitions.CardSprite(id));
            SkillUiKit.Stretch(img.rectTransform);
            img.preserveAspect = true;
            SkillLocalization.AttachOrUpdateCardOverlay(img, id);
            var label = SkillUiKit.NewText("Name", frame, playerName, 20, SkillUiKit.Cream);
            SkillUiKit.Place(label.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, -26f), new Vector2(360f, 30f));
            return frame;
        }
    }
}
