using System;
using System.Collections.Generic;
using PlantReanimation.Core;
using UnityEngine;

namespace PlantReanimation.Controllers.Chomper
{
    public class PotatomineController : PlantReanimController
    {
        public enum MineState
        {
            Buried,
            Rising,
            Armed,
            Mashed
        }

        private const string BuriedClip = "buried";
        private const string RiseClip = "rise";
        private const string ArmedClip = "armed";
        private const string BlinkClip = "blink";
        private const string MashedClip = "mashed";

        private const string BlinkTrackName = "PotatoMine_blink";

        // Trong file reanim gốc: stem hiện ở frame 0..14, frame 15 có f = -1
        // và ẩn luôn từ đó trở đi (armed / blink / mashed đều không có stem).
        private const string StemTrackName = "PotatoMine_stem";

        // Thân củ khoai. Trong data gốc stem nằm SAU face nên bị vẽ đè lên thân;
        // ta hoán đổi sorting để stem nằm sau thân, thân lớn lên sẽ che stem.
        // Lưu ý: PlantReanimRenderer tạo mỗi layer là MeshRenderer (không phải SpriteRenderer).
        private const string BodyTrackName = "anim_face";

        // Đèn đỏ nháy khi armed
        private const string GlowTrackName = "anim_glow";

        [Header("State")]
        [SerializeField] private MineState currentState = MineState.Buried;

        public MineState CurrentState
        {
            get { return currentState; }
        }

        [Header("Arming")]
        [Tooltip("Tự trồi lên sau thời gian Arm Delay.")]
        public bool autoRise = true;

        [Min(0f)]
        [Tooltip("Thời gian nằm dưới đất trước khi trồi lên.")]
        public float armDelay = 14f;

        [Header("Rise")]
        [Min(0.1f)]
        [Tooltip("Tốc độ animation khi Potato Mine trồi lên.")]
        public float riseSpeed = 1.6f;

        [Header("Armed Flash Delay (nháy đỏ)")]
        [Tooltip("Đặt cả Min và Max = 0 để chạy armed ngay sau rise, đúng như animation gốc.")]
        [Min(0f)]
        public float armedFlashDelayMin = 0.5f;

        [Min(0f)]
        public float armedFlashDelayMax = 1f;

        [Header("Blink")]
        public bool autoBlink = true;

        [Min(0.1f)]
        public float blinkIntervalMin = 3f;

        [Min(0.1f)]
        public float blinkIntervalMax = 6f;

        [Header("Test in Play Mode")]
        public bool riseNow;
        public bool blinkNow;
        public bool mashedNow;

        private float riseCountdown;
        private float blinkCountdown;

        private bool waitingForArmedFlash;
        private float armedFlashCountdown;

        private PlantReanimPlayer blinkPlayer;
        private PlantReanimAnimator blinkAnimator;

        private MeshRenderer[] stemRenderers;
        private MeshRenderer[] bodyRenderers;
        private int stemBackOrder;
        private int bodyFrontOrder;
        private bool sortingCached;

        public event Action BecameArmed;

        protected override void InitializePlant()
        {
            base.InitializePlant();

            if (!IsReady)
                return;

            currentState = MineState.Buried;
            riseCountdown = Mathf.Max(0f, armDelay);
            waitingForArmedFlash = false;
            sortingCached = false;
            stemRenderers = null;
            bodyRenderers = null;

            blinkPlayer = new PlantReanimPlayer();
            blinkPlayer.Initialize(data.fps);

            blinkAnimator = new PlantReanimAnimator();
            blinkAnimator.Initialize(
                data,
                blinkPlayer,
                plantRenderer,
                data.GetAtlasPartByIndex,
                profile.layers);

            blinkPlayer.OnCompleted += HandleBlinkCompleted;

            ResetBlinkCountdown();

            SetGlowVisible(false);
            SetStemVisible(true);
        }

        protected override void Update()
        {
            // Chỉ tăng tốc khi Potato Mine đang trồi lên.
            if (player != null)
            {
                player.SetSpeed(
                    currentState == MineState.Rising ? riseSpeed : 1f);
            }

            base.Update();

            if (!IsReady)
                return;

            KeepStemBehindBody();

            if (riseNow)
            {
                riseNow = false;
                Rise();
            }

            if (mashedNow)
            {
                mashedNow = false;
                PlayMashed();
            }

            if (currentState == MineState.Buried && autoRise)
            {
                riseCountdown -= Time.deltaTime;

                if (riseCountdown <= 0f)
                    Rise();
            }

            // Đã trồi lên xong, đang đợi trước khi nháy đỏ.
            if (waitingForArmedFlash)
            {
                armedFlashCountdown -= Time.deltaTime;

                if (armedFlashCountdown <= 0f)
                    BeginArmed();
            }

            if (currentState != MineState.Armed || blinkPlayer == null)
                return;

            if (blinkNow)
            {
                blinkNow = false;
                PlayBlink();
            }

            blinkPlayer.SetSpeed(1f);
            blinkPlayer.Update(Time.deltaTime);

            if (!autoBlink || blinkPlayer.IsPlaying)
                return;

            blinkCountdown -= Time.deltaTime;

            if (blinkCountdown <= 0f)
                PlayBlink();
        }

        protected override void OnDisable()
        {
            waitingForArmedFlash = false;

            if (blinkPlayer != null)
            {
                blinkPlayer.OnCompleted -= HandleBlinkCompleted;
                blinkPlayer.Stop();
            }

            if (blinkAnimator != null)
                blinkAnimator.Dispose();

            blinkPlayer = null;
            blinkAnimator = null;

            base.OnDisable();
        }

        protected override void BuildClips()
        {
            runtimeClips.Clear();

            PlantReanimTrack idleMarker = data.GetTrack("anim_idle");
            PlantReanimTrack riseMarker = data.GetTrack("anim_rise");
            PlantReanimTrack armedMarker = data.GetTrack("anim_armed");
            PlantReanimTrack blinkMarker = data.GetTrack("anim_blink");
            PlantReanimTrack mashedMarker = data.GetTrack("anim_mashed");

            int buriedStart;
            int buriedEnd;

            if (!TryGetVisibleSpan(idleMarker, out buriedStart, out buriedEnd))
            {
                Debug.LogError("[PotatomineController] Không tìm thấy anim_idle.", this);
                return;
            }

            int riseStart;
            int riseEnd;

            if (!TryGetVisibleSpan(riseMarker, out riseStart, out riseEnd))
            {
                Debug.LogError("[PotatomineController] Không tìm thấy anim_rise.", this);
                return;
            }

            int armedStart;
            int armedEnd;

            if (!TryGetVisibleSpan(armedMarker, out armedStart, out armedEnd))
            {
                Debug.LogError("[PotatomineController] Không tìm thấy anim_armed.", this);
                return;
            }

            List<string> spriteTracks = GetSpriteTrackNames();

            // Buried + Rise: chạy ĐẦY ĐỦ track (kể cả stem) đúng như reanim gốc,
            // trừ glow (glow chỉ sáng ở clip armed).
            List<string> riseTracks = new List<string>(spriteTracks);
            riseTracks.Remove(GlowTrackName);

            // Armed / Mashed: stem đã bị ẩn từ frame 15 trong data gốc,
            // nên không đưa stem vào các clip này để nó không bị bật lại.
            List<string> armedTracks = new List<string>(spriteTracks);
            armedTracks.Remove(StemTrackName);

            List<string> mashedTracks = new List<string>(armedTracks);
            mashedTracks.Remove(GlowTrackName);

            AddClip(BuriedClip, buriedStart, buriedEnd, true, riseTracks);

            // Tên mặc định của PlantReanimController.
            AddClip("full_idle", buriedStart, buriedEnd, true, riseTracks);

            AddClip(RiseClip, riseStart, riseEnd, false, riseTracks);

            AddClip(ArmedClip, armedStart, armedEnd, true, armedTracks);

            int blinkStart;
            int blinkEnd;

            if (TryGetVisibleSpan(blinkMarker, out blinkStart, out blinkEnd))
            {
                AddClip(
                    BlinkClip,
                    blinkStart,
                    blinkEnd,
                    false,
                    new List<string> { BlinkTrackName });
            }

            int mashedStart;
            int mashedEnd;

            if (TryGetVisibleSpan(mashedMarker, out mashedStart, out mashedEnd))
            {
                AddClip(MashedClip, mashedStart, mashedEnd, false, mashedTracks);
            }

            if (string.IsNullOrEmpty(initialClip) ||
                !runtimeClips.ContainsKey(initialClip))
            {
                initialClip = "full_idle";
            }
        }

        private void AddClip(
            string clipName,
            int startFrame,
            int endFrame,
            bool loop,
            List<string> trackNames)
        {
            PlantReanimClip clip = new PlantReanimClip
            {
                name = clipName,
                startFrame = startFrame,
                endFrame = endFrame,
                loop = loop
            };

            clip.trackNames.AddRange(trackNames);

            if (clip.IsValid(data.FrameCount))
            {
                runtimeClips[clipName] = clip;
            }
            else
            {
                Debug.LogError(
                    "[PotatomineController] Clip '" + clipName + "' không hợp lệ.",
                    this);
            }
        }

        private bool TryGetVisibleSpan(
            PlantReanimTrack track,
            out int startFrame,
            out int endFrame)
        {
            startFrame = -1;
            endFrame = -1;

            if (track == null || track.transforms == null)
                return false;

            bool visible = true;

            for (int i = 0; i < track.transforms.Count; i++)
            {
                PlantReanimFrame frame = track.transforms[i];

                if (frame != null && frame.f.HasValue)
                    visible = frame.f.Value != -1;

                if (!visible)
                    continue;

                if (startFrame < 0)
                    startFrame = i;

                endFrame = i;
            }

            return startFrame >= 0 && endFrame >= startFrame;
        }

        private List<string> GetSpriteTrackNames()
        {
            List<string> names = new List<string>();

            foreach (PlantReanimTrack track in data.tracks)
            {
                if (track == null || string.IsNullOrWhiteSpace(track.name))
                    continue;

                if (HasValidImage(track))
                    names.Add(track.name);
            }

            return names;
        }

        private bool HasValidImage(PlantReanimTrack track)
        {
            if (track.transforms == null)
                return false;

            foreach (PlantReanimFrame frame in track.transforms)
            {
                if (frame == null || !frame.i.HasValue)
                    continue;

                if (data.GetAtlasPartByIndex(frame.i.Value) != null)
                    return true;
            }

            return false;
        }

        private void SetGlowVisible(bool visible)
        {
            if (plantRenderer == null)
                return;

            plantRenderer.SetLayerVisible(GlowTrackName, visible);
        }

        private MeshRenderer[] FindRenderers(string objectName)
        {
            List<MeshRenderer> found = new List<MeshRenderer>();
            MeshRenderer[] all = GetComponentsInChildren<MeshRenderer>(true);

            for (int i = 0; i < all.Length; i++)
            {
                if (all[i] != null &&
                    string.Equals(
                        all[i].gameObject.name,
                        objectName,
                        StringComparison.OrdinalIgnoreCase))
                {
                    found.Add(all[i]);
                }
            }

            return found.ToArray();
        }

        /// <summary>
        /// Hoán đổi Order in Layer của stem và thân (anim_face):
        /// stem lấy order gốc của thân, thân lấy order gốc của stem.
        /// Làm từ đầu và giữ mỗi frame nên không còn đoạn stem đè lên thân
        /// rồi tắt đột ngột.
        /// </summary>
        private void KeepStemBehindBody()
        {
            if (!sortingCached)
            {
                stemRenderers = FindRenderers(StemTrackName);
                bodyRenderers = FindRenderers(BodyTrackName);

                if (stemRenderers.Length == 0 || bodyRenderers.Length == 0)
                {
                    // Renderer chưa được tạo (hoặc sai tên): thử lại frame sau.
                    stemRenderers = null;
                    bodyRenderers = null;
                    return;
                }

                int stemOriginal = stemRenderers[0].sortingOrder;
                int bodyOriginal = bodyRenderers[0].sortingOrder;

                // Stem ban đầu cao hơn thân thì mới cần hoán đổi.
                if (stemOriginal > bodyOriginal)
                {
                    stemBackOrder = bodyOriginal;
                    bodyFrontOrder = stemOriginal;
                }
                else
                {
                    stemBackOrder = stemOriginal;
                    bodyFrontOrder = bodyOriginal;
                }

                sortingCached = true;
            }

            for (int i = 0; i < stemRenderers.Length; i++)
            {
                if (stemRenderers[i] != null)
                    stemRenderers[i].sortingOrder = stemBackOrder;
            }

            for (int i = 0; i < bodyRenderers.Length; i++)
            {
                if (bodyRenderers[i] != null)
                    bodyRenderers[i].sortingOrder = bodyFrontOrder;
            }
        }

        private void SetStemVisible(bool visible)
        {
            if (plantRenderer == null)
                return;

            plantRenderer.SetLayerVisible(StemTrackName, visible);
        }

        // =========================================================
        // PUBLIC API
        // =========================================================

        public bool Rise()
        {
            if (!IsReady || currentState != MineState.Buried)
                return false;

            if (!PlayOnce(RiseClip))
                return false;

            currentState = MineState.Rising;
            riseCountdown = 0f;
            waitingForArmedFlash = false;

            // Không cho glow xuất hiện trong lúc trồi lên.
            SetGlowVisible(false);

            return true;
        }

        public bool PlayBlink()
        {
            if (!IsReady ||
                currentState != MineState.Armed ||
                blinkPlayer == null ||
                blinkPlayer.IsPlaying)
            {
                return false;
            }

            PlantReanimClip clip;

            if (!runtimeClips.TryGetValue(BlinkClip, out clip))
                return false;

            blinkPlayer.PlayOnce(clip);
            ResetBlinkCountdown();

            return true;
        }

        public bool PlayMashed()
        {
            if (!IsReady || !runtimeClips.ContainsKey(MashedClip))
                return false;

            waitingForArmedFlash = false;
            currentState = MineState.Mashed;

            SetStemVisible(false);
            SetGlowVisible(false);

            return PlayOnce(MashedClip);
        }

        public bool ReturnToBuried()
        {
            if (!IsReady || !Play(BuriedClip, true))
                return false;

            waitingForArmedFlash = false;

            SetGlowVisible(false);
            SetStemVisible(true);

            currentState = MineState.Buried;
            riseCountdown = Mathf.Max(0f, armDelay);

            return true;
        }

        protected override void HandleClipCompleted(PlantReanimClip clip)
        {
            base.HandleClipCompleted(clip);

            if (clip == null)
                return;

            if (string.Equals(clip.name, RiseClip, StringComparison.OrdinalIgnoreCase))
            {
                // Reanim gốc ẩn stem ở frame 15; đảm bảo nó vẫn ẩn khi rise kết thúc.
                SetStemVisible(false);

                float min = Mathf.Max(0f, armedFlashDelayMin);
                float max = Mathf.Max(min, armedFlashDelayMax);
                float delay = UnityEngine.Random.Range(min, max);

                if (delay <= 0.001f)
                {
                    BeginArmed();
                }
                else
                {
                    waitingForArmedFlash = true;
                    armedFlashCountdown = delay;
                }
            }
        }

        private void BeginArmed()
        {
            waitingForArmedFlash = false;

            currentState = MineState.Armed;

            SetStemVisible(false);
            SetGlowVisible(true);

            Play(ArmedClip, true);

            ResetBlinkCountdown();

            if (BecameArmed != null)
                BecameArmed.Invoke();
        }

        private void HandleBlinkCompleted(PlantReanimClip clip)
        {
            if (plantRenderer != null)
                plantRenderer.SetLayerVisible(BlinkTrackName, false);

            ResetBlinkCountdown();
        }

        private void ResetBlinkCountdown()
        {
            float min = Mathf.Max(0.1f, blinkIntervalMin);
            float max = Mathf.Max(min, blinkIntervalMax);

            blinkCountdown = UnityEngine.Random.Range(min, max);
        }

        [ContextMenu("Rise Potato Mine")]
        private void RiseFromContextMenu()
        {
            Rise();
        }

        [ContextMenu("Blink Potato Mine")]
        private void BlinkFromContextMenu()
        {
            PlayBlink();
        }

        [ContextMenu("Mash Potato Mine")]
        private void MashFromContextMenu()
        {
            PlayMashed();
        }
    }
}