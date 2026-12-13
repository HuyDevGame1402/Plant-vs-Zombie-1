using System;
using PlantReanimation.Core;
using UnityEngine;

namespace PlantReanimation.Controllers.Chomper
{
    /// <summary>
    /// Chỉ lo phát animation trong chomper.reanim.compiled.reanim.json.
    /// Thứ tự idle -> bite -> chew -> swallow do state của cây Chomper quyết định.
    /// </summary>
    public class ChomperController : PlantReanimController
    {
        [Header("Tên marker trong Reanim JSON")]
        public string idleMarker = "anim_idle";
        public string biteMarker = "anim_bite";
        public string chewMarker = "anim_chew";
        public string swallowMarker = "anim_swallow";

        [Header("Tên clip")]
        public string idleClipName = "idle";
        public string biteClipName = "bite";
        public string chewClipName = "chew";
        public string swallowClipName = "swallow";

        [Header("Thời điểm ngoạm")]
        [Tooltip("Frame trong clip bite (tính từ 0) lúc hàm đóng lại và gây damage.")]
        [Min(0)] public int biteHitFrame = 16;

        public event Action BiteHit;
        public event Action BiteCompleted;
        public event Action SwallowCompleted;

        private bool biteHitPending;

        protected override void InitializePlant()
        {
            base.InitializePlant();

            if (player != null)
            {
                player.OnFrameUpdated -= HandleFrameUpdated;
                player.OnFrameUpdated += HandleFrameUpdated;
            }
        }

        // Player gọi hàm này mỗi lần cập nhật frame, kể cả frame cuối của clip.
        private void HandleFrameUpdated(PlantReanimPlaybackState state)
        {
            if (!biteHitPending || state.clip == null ||
                !string.Equals(state.clip.name, biteClipName, StringComparison.OrdinalIgnoreCase))
                return;

            int lastFrame = state.clip.endFrame - state.clip.startFrame;

            if (state.currentFrame - state.clip.startFrame < Mathf.Min(biteHitFrame, lastFrame))
                return;

            biteHitPending = false; // mỗi cú cắn chỉ gây damage một lần
            BiteHit?.Invoke();
        }

        protected override void BuildClips()
        {
            runtimeClips.Clear();

            AddMarkerClip(idleMarker, idleClipName, true);
            AddMarkerClip(biteMarker, biteClipName, false);
            AddMarkerClip(chewMarker, chewClipName, true); // nhai lặp suốt thời gian chờ
            AddMarkerClip(swallowMarker, swallowClipName, false);

            // PlantReanimController mặc định khởi chạy clip "full_idle".
            // Tạo alias để giữ nguyên giá trị mặc định đó trong Inspector.
            PlantReanimClip idleClip;
            if (runtimeClips.TryGetValue(idleClipName, out idleClip))
            {
                runtimeClips["full_idle"] = new PlantReanimClip
                {
                    name = "full_idle",
                    startFrame = idleClip.startFrame,
                    endFrame = idleClip.endFrame,
                    loop = true,
                    trackNames = new System.Collections.Generic.List<string>(
                        idleClip.trackNames)
                };
            }

            LogMissingClip(idleClipName);
            LogMissingClip(biteClipName);
            LogMissingClip(chewClipName);
            LogMissingClip(swallowClipName);
        }

        private void AddMarkerClip(string markerName, string clipName, bool loop)
        {
            if (data == null || data.tracks == null)
                return;

            PlantReanimTrack marker = data.GetTrack(markerName);
            if (marker == null || marker.transforms == null)
            {
                Debug.LogError(
                    "[ChomperController] Không tìm thấy marker '" +
                    markerName + "' trong Reanim JSON.",
                    this);
                return;
            }

            int startFrame = -1;
            int endFrame = -1;
            bool visible = true;

            for (int i = 0; i < marker.transforms.Count; i++)
            {
                PlantReanimFrame frame = marker.transforms[i];

                // Marker bắt đầu hiện nếu f khác -1.
                // Nếu f bị bỏ trống thì giữ trạng thái frame trước.
                if (frame != null && frame.f.HasValue)
                    visible = frame.f.Value != -1;

                if (visible)
                {
                    if (startFrame < 0)
                        startFrame = i;

                    endFrame = i;
                }
                else if (startFrame >= 0)
                {
                    break;
                }
            }

            if (startFrame < 0 || endFrame < startFrame)
            {
                Debug.LogError(
                    "[ChomperController] Marker '" + markerName +
                    "' không có frame hiển thị hợp lệ.",
                    this);
                return;
            }

            PlantReanimClip clip = new PlantReanimClip
            {
                name = clipName,
                startFrame = startFrame,
                endFrame = endFrame,
                loop = loop
            };

            // Tất cả track hình ảnh cần được cập nhật trong từng clip.
            // Bỏ qua marker anim_* vì chúng chỉ đánh dấu vùng animation.
            foreach (PlantReanimTrack track in data.tracks)
            {
                if (track == null ||
                    string.IsNullOrWhiteSpace(track.name) ||
                    track.name.StartsWith(
                        "anim_",
                        StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                if (HasAtlasImage(track))
                    clip.trackNames.Add(track.name);
            }

            if (clip.IsValid(data.FrameCount))
            {
                runtimeClips[clipName] = clip;
            }
            else
            {
                Debug.LogError(
                    "[ChomperController] Clip '" + clipName +
                    "' không hợp lệ. Hãy kiểm tra atlas và Reanim JSON.",
                    this);
            }
        }

        private bool HasAtlasImage(PlantReanimTrack track)
        {
            if (track.transforms == null)
                return false;

            foreach (PlantReanimFrame frame in track.transforms)
            {
                if (frame != null &&
                    frame.i.HasValue &&
                    data.GetAtlasPartByIndex(frame.i.Value) != null)
                {
                    return true;
                }
            }

            return false;
        }

        private void LogMissingClip(string clipName)
        {
            if (!runtimeClips.ContainsKey(clipName))
            {
                Debug.LogError(
                    "[ChomperController] Không tạo được clip '" +
                    clipName + "'. Kiểm tra marker và atlas trong profile.",
                    this);
            }
        }

        public bool PlayIdle() => PlayWithBlend(idleClipName, true, clipBlendSeconds);
        public bool PlayBite()
        {
            biteHitPending = true;
            return PlayWithBlend(biteClipName, false, clipBlendSeconds);
        }

        // Không blend khi vào chew: tay zombie đang ẩn ở bite,
        // nếu blend nó sẽ bay từ vị trí mặc định về miệng.
        public bool PlayChew() => PlayWithBlend(chewClipName, true, 0f);

        public bool PlaySwallow() => PlayWithBlend(swallowClipName, false, clipBlendSeconds);

        private bool PlayWithBlend(string clipName, bool loop, float blendSeconds)
        {
            if (animator != null)
                animator.BlendSeconds = blendSeconds;

            return Play(clipName, loop);
        }

        protected override void HandleClipCompleted(PlantReanimClip clip)
        {
            base.HandleClipCompleted(clip);

            if (clip == null)
                return;

            if (string.Equals(clip.name, biteClipName, StringComparison.OrdinalIgnoreCase))
                BiteCompleted?.Invoke();
            else if (string.Equals(clip.name, swallowClipName, StringComparison.OrdinalIgnoreCase))
                SwallowCompleted?.Invoke();
        }
    }
}