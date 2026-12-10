
using UnityEngine;

#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace PvzFx
{
    public class PotatoMineExplosionSpawner : MonoBehaviour
    {
        [Header("Kéo file vào đây")]
        public Texture2D atlasTexture;
        public TextAsset atlasJson;

        [Header("Cài đặt")]
        public float pixelsPerUnit = 100f;
        public float effectScale = 1f;
        public bool includeBlastMark = false;
        public string sortingLayer = "Default";
        public int sortingOrder = 50;

        [Tooltip("Để trống = tự tìm shader Additive")]
        public Material additiveMaterial;

        [Header("Text Sprite")]
        public GameObject textSprite;

        [Header("Offset hiệu ứng (world units)")]
        public Vector2 effectOffset = Vector2.zero;

        [SerializeField] private bool drawOffsetGizmo = true;

        PvzAtlas _atlas;
        System.Collections.Generic.List<EmitterDef> _defs;

        // Đếm số hiệu ứng đang chạy
        private int activeEffects = 0;

        void Awake()
        {
            _atlas = new PvzAtlas(
                atlasTexture,
                atlasJson,
                pixelsPerUnit
            );

            _defs = PotatoMineFx.Create(includeBlastMark);

            if (additiveMaterial == null)
            {
                Shader sh = Shader.Find(
                    "Legacy Shaders/Particles/Additive"
                );

                if (sh != null)
                    additiveMaterial = new Material(sh);
                else
                    Debug.LogWarning(
                        "Không tìm thấy shader Additive, hãy gán additiveMaterial thủ công."
                    );
            }

            if (textSprite != null)
                textSprite.SetActive(false);
        }

        /// <summary>
        /// Gọi khi Potato Mine nổ.
        /// </summary>
        public void Explode(Vector3 worldPos)
        {
            Vector3 finalPos = worldPos + new Vector3(
                effectOffset.x,
                effectOffset.y,
                0f
            );

            // Có hiệu ứng đang chạy -> bật Text Sprite
            if (textSprite != null)
                textSprite.SetActive(true);

            // Tăng số lượng hiệu ứng đang chạy
            activeEffects++;

            // Tạo hiệu ứng và đăng ký callback khi kết thúc
            PvzParticleEffect.Play(
                _defs,
                _atlas,
                finalPos,
                effectScale,
                additiveMaterial,
                sortingOrder,
                sortingLayer,
                OnExplosionEffectFinished
            );
        }

        /// <summary>
        /// Được gọi khi toàn bộ particle của một hiệu ứng đã biến mất.
        /// </summary>
        private void OnExplosionEffectFinished()
        {
            activeEffects--;

            if (activeEffects < 0)
                activeEffects = 0;

            // Chỉ ẩn Text khi tất cả hiệu ứng đã kết thúc
            if (activeEffects == 0)
            {
                if (textSprite != null)
                    textSprite.SetActive(false);
            }
        }

        // Test nhanh: nhấn Space để nổ tại vị trí object này
        void Update()
        {
            bool pressed = false;

#if ENABLE_INPUT_SYSTEM
            Keyboard kb = Keyboard.current;

            if (kb != null)
                pressed = kb.spaceKey.wasPressedThisFrame;

#elif ENABLE_LEGACY_INPUT_MANAGER
            pressed = Input.GetKeyDown(KeyCode.Space);
#endif

            if (pressed)
                Explode(transform.position);
        }

        void OnDrawGizmosSelected()
        {
            if (!drawOffsetGizmo)
                return;

            Gizmos.color = Color.yellow;

            Vector3 p = transform.position + new Vector3(
                effectOffset.x,
                effectOffset.y,
                0f
            );

            Gizmos.DrawWireSphere(p, 0.08f);
        }
    }
}
