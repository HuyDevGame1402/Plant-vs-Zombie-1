using UnityEngine;

public class WallnutBowling : MonoBehaviour, IRowPlacedPlant
{
    public enum Dir { None = 0, Up = -1, Down = 1 }   // Up = giảm số hàng

    [Header("Hàng hiện tại (0 = trên cùng, 4 = dưới cùng)")]
    public int row = 2;

    [Header("Y tâm nut của từng hàng")]
    public float[] laneY = { 3.15f, 1.3f, -0.3f, -2f, -3.75f };

    [Header("Tốc độ lăn trục X (unit/giây)")]
    public float minSpeedX = 1.2f;
    public float maxSpeedX = 1.8f;
    public float speedMultiplier = 1f;

    [Header("Tốc độ đổi lane trục Y (unit/giây)")]
    public float speedY = 3.4f;

    [Header("Hướng ban đầu (để test, game gốc là None)")]
    public Dir direction = Dir.None;

    [Header("Hiệu ứng xoay")]
    public Transform visual;
    public float rollDegreesPerUnit = 200f;

    [Header("Xóa khi ra khỏi màn hình")]
    public float despawnX = 10f;

    // ===== Hộp va chạm ngang (chỉ theo X) =====
    [Header("Hộp va chạm ngang (chỉ theo X)")]
    public float nutHalfWidth = 0.3f;       // gốc 60px = 0.6 unit, nửa = 0.3
    public float zombieHalfWidth = 0.4f;    // chỉnh theo thân zombie của bạn
    public float zombieCenterOffsetX = 0f;  // nếu pivot zombie lệch khỏi giữa thân
    // =================================================

    float speedX;
    int targetRow;
    bool changingLane;
    bool started;

    [Header("Sát thương (số lần đỡ bị trừ mỗi lần trúng)")]
    public int bowlingDamage = 1;

    [ContextMenu("Test Random")]
    void TestRandom()
    {
        int up = 0;
        for (int i = 0; i < 1000; i++)
            if (Random.Range(0, 2) == 0) up++;
        Debug.Log($"Up: {up} / Down: {1000 - up}");
    }

    /// <summary>
    /// CreatePlantManager gọi ngay sau khi Instantiate: chỉ truyền hàng, không đặt theo ô.
    /// Y của nut được căn theo laneY[row] (an toàn cả khi gọi trước hoặc sau Start).
    /// </summary>
    public void SetRow(int newRow)
    {
        row = Mathf.Clamp(newRow, 0, laneY.Length - 1);
        targetRow = row;
        changingLane = false;

        var p = transform.position;
        p.y = laneY[row];
        transform.position = p;

        if (started)
            PlanNextLane();
    }

    void Start()
    {
        speedX = Random.Range(minSpeedX, maxSpeedX) * speedMultiplier;
        if (visual == null) visual = transform;

        row = Mathf.Clamp(row, 0, laneY.Length - 1);

        // Đặt nut đúng Y của hàng khởi tạo
        var p = transform.position;
        p.y = laneY[row];
        transform.position = p;

        targetRow = row;
        started = true;
        PlanNextLane();   // nếu direction != None thì bắt đầu trượt luôn
    }

    void Update()
    {
        // 1) Trục X
        float dx = speedX * Time.deltaTime;
        transform.position += new Vector3(dx, 0f, 0f);
        visual.Rotate(0f, 0f, -dx * rollDegreesPerUnit);

        // 2) Trục Y
        if (changingLane)
        {
            Vector3 p = transform.position;
            p.y = Mathf.MoveTowards(p.y, laneY[targetRow], speedY * Time.deltaTime);
            transform.position = p;

            if (Mathf.Approximately(p.y, laneY[targetRow]))
            {
                row = targetRow;
                changingLane = false;
                OnAlignedToLane();
            }
        }
        else if (direction == Dir.None)
        {
            // Chưa có hướng: kiểm tra zombie mỗi frame, giống gốc mỗi tick.
            if (TryHitZombie())
                BounceOffZombie();
        }

        if (transform.position.x > despawnX)
            Destroy(gameObject);
    }

    // Gọi mỗi khi nut vừa căn đúng một lane.
    void OnAlignedToLane()
    {
        if (TryHitZombie())
            BounceOffZombie();   // đổi hướng, và tự PlanNextLane vì đang không đổi lane
        else
            PlanNextLane();      // không trúng thì đi tiếp theo hướng cũ
    }

    // Kiểm tra zombie có bị nut va chạm hay không.
    // Cùng hàng + chồng lấp ngang theo X (chạm mép cũng tính trúng).
    bool TryHitZombie()
    {
        float nutX = transform.position.x;
        float nutMin = nutX - nutHalfWidth;
        float nutMax = nutX + nutHalfWidth;

        var list = CampaignZombie.All;
        for (int i = 0; i < list.Count; i++)
        {
            CampaignZombie z = list[i];
            if (z == null || z.LaneIndex != row || !z.IsHittable) continue;

            float zx = z.transform.position.x + zombieCenterOffsetX;
            if (nutMin <= zx + zombieHalfWidth && nutMax >= zx - zombieHalfWidth)
            {
                z.BowlingHealth.TakeBowlingHit(bowlingDamage);
                return true;
            }
        }
        return false;
    }

    // Chọn lane kế dựa trên hướng; bật ngược ở hàng 0 và hàng 4.
    void PlanNextLane()
    {
        if (direction == Dir.None) return;

        if (direction == Dir.Up && row == 0)
            direction = Dir.Down;
        else if (direction == Dir.Down && row == laneY.Length - 1)
            direction = Dir.Up;

        targetRow = row + (int)direction;
        changingLane = true;
    }

    // Giữ nguyên hàm BounceOffZombie().
    public void BounceOffZombie()
    {
        Debug.Log($"[Bowling] hit ở row {row}, hướng trước: {direction}");

        if (direction == Dir.None)
            direction = Random.Range(0, 2) == 0 ? Dir.Up : Dir.Down;
        else
            direction = (direction == Dir.Up) ? Dir.Down : Dir.Up;

        Debug.Log($"[Bowling] hướng sau: {direction}");

        if (!changingLane) PlanNextLane();
    }

    // Vẽ vạch các lane trong Scene view để dễ kiểm tra số đo.
    void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow;

        foreach (float y in laneY)
            Gizmos.DrawLine(new Vector3(-10, y, 0), new Vector3(10, y, 0));
    }
}