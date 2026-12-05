
using UnityEngine;
using PlantReanimation.Controllers.WallNut;

[RequireComponent(typeof(PlantHealth))]
public class Wallnut : Plant, IIdle
{
    [Header("References")]
    [SerializeField] private WallNutController wallNutControllerAnimation;

    private IdleState idleState;
    private PlantHealth plantHealth;

    // =========================================================
    // UNITY LIFECYCLE
    // =========================================================

    protected override void Awake()
    {
        // Gọi Awake của Plant để khởi tạo StateMachine.
        base.Awake();

        // Lấy PlantHealth.
        plantHealth = GetComponent<PlantHealth>();
    }

    private void OnEnable()
    {
        if (plantHealth == null)
            plantHealth = GetComponent<PlantHealth>();

        if (plantHealth == null)
        {
            Debug.LogError("[Wallnut] Không tìm thấy PlantHealth!", this);
            return;
        }

        // Đăng ký nhận thông báo khi máu thay đổi.
        plantHealth.HealthChanged -= HandleHealthChanged;
        plantHealth.HealthChanged += HandleHealthChanged;

        // Đồng bộ máu hiện tại ngay khi bật Wallnut.
        HandleHealthChanged(
            plantHealth.CurrentHealth,
            plantHealth.MaxHealth
        );
    }

    private void OnDisable()
    {
        if (plantHealth != null)
        {
            plantHealth.HealthChanged -= HandleHealthChanged;
        }
    }

    // =========================================================
    // HEALTH EVENT
    // =========================================================

    private void HandleHealthChanged(int currentHealth, int maxHealth)
    {
        if (wallNutControllerAnimation == null)
            return;

        // Gửi dữ liệu máu cho Controller xử lý trạng thái nứt.
        wallNutControllerAnimation.SetHealth(currentHealth, maxHealth);
    }

    // =========================================================
    // INITIALIZE STATE
    // =========================================================

    protected override void InitializeStates()
    {
        idleState = new IdleState(this, this);

        stateMachine.ChangeState(idleState);
    }

    // =========================================================
    // IDLE STATE
    // =========================================================

    public void OnIdleEnter()
    {
        if (wallNutControllerAnimation == null)
        {
            Debug.LogError(
                "[Wallnut] Chưa gán WallNutController!",
                this
            );
            return;
        }

        if (!wallNutControllerAnimation.gameObject.activeSelf)
        {
            wallNutControllerAnimation.gameObject.SetActive(true);
        }

        bool played = wallNutControllerAnimation.Play("full_idle", true);

        if (!played)
        {
            Debug.LogWarning(
                "[Wallnut] Không thể phát animation full_idle!",
                this
            );
            return;
        }

        Debug.Log("[Wallnut] Enter Idle", this);
    }

    public void OnIdleUpdate()
    {
        // Wallnut không có hành động tấn công.
        // WallNutController tự quản lý animation và Blink.
    }

    public void OnIdleExit()
    {
        Debug.Log("[Wallnut] Exit Idle", this);
    }
}
