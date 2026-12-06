using System.Collections;
using UnityEngine;

public class BossSetupManager : MonoBehaviour
{
    [SerializeField] private SetupMiniBossDay5 setupMiniBossDay5;
    public IEnumerator PlaySetupBossLevel(int level)
    {
        ILevelBoss boss = level switch
        {
            5 => setupMiniBossDay5,
            _ => null
        };

        if (boss != null)
            yield return boss.PlayBossLevel();
    }
}
