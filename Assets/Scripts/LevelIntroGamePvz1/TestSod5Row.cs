using UnityEngine;

public class TestSod5Row : MonoBehaviour
{
    public LevelSodRollAnimation sod;

    void Update()
    {
        if (sod == null)
        {
            if (Input.anyKeyDown)
                Debug.LogError("[TEST] Sod reference NULL!");
            return;
        }

        // 1: chạy cỏ 5 lane từ từ
        if (Input.GetKeyDown(KeyCode.Alpha1))
        {
            Debug.Log("[TEST] PRESS 1 - Play");
            sod.PlaySod5Row();
        }

        // 2: hiện đầy đủ cỏ 5 lane ngay
        if (Input.GetKeyDown(KeyCode.Alpha2))
        {
            Debug.Log("[TEST] PRESS 2 - Show 5 lane now");
            sod.ShowSod5RowNow();
        }

        // 3: reset về ban đầu
        if (Input.GetKeyDown(KeyCode.Alpha3))
        {
            Debug.Log("[TEST] PRESS 3 - Reset");
            sod.ResetSod5Row();
        }
    }
}