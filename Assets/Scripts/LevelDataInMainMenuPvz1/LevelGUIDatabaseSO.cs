using UnityEngine;

[CreateAssetMenu(
    fileName = "DayGUIDatabase",
    menuName = "PVZ/Level GUI/LevelGUIDatabaseSO"
)]
public class LevelGUIDatabaseSO : ScriptableObject
{
    [Header("Level GUI Data")]
    public LevelGUIData[] levels = new LevelGUIData[10];
}
