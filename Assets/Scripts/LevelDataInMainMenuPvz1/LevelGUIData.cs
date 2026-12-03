using System;
using UnityEngine;

[Serializable]
public class LevelGUIData
{
    [Header("Level Information")]
    public int level;
    public int realLevel;   // Level thực tế (1, 2, 3... 30...)

    [Header("GUI Background")]
    public Color grayColor = new Color32(157, 157, 157, 255);
    public bool isBossLevel;

    [Header("GUI Map")]
    public Sprite mapImage;
    public Sprite zombieImage;
    public Sprite plantImage;

    [Header("Plant GUI Settings")]
    public Vector3 plantImageScale = Vector3.one;
    public Vector3 mapImageScale = Vector3.one;
    public int rotationMapImage;

    public float currentOffsetYZombieSprite = 63f;
    public float offsetYZombieSprite;
}
