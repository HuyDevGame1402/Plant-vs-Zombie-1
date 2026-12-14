using UnityEngine;

/// <summary>Chỉ lưu trạng thái đang là ngày hay đêm. Đặt 1 object duy nhất trong scene.</summary>
public class DayNightManager : MonoBehaviour
{
    public static DayNightManager Instance { get; private set; }

    [SerializeField] private bool isNight;

    public bool IsNight => isNight;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(this);
            return;
        }

        Instance = this;
    }

    /// <summary>Script khác gọi hàm này để đặt ngày/đêm.</summary>
    public void SetNight(bool night)
    {
        isNight = night;
    }

    private void OnDestroy()
    {
        if (Instance == this)
            Instance = null;
    }
}