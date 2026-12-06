using UnityEngine;

namespace PVZ.Conveyor
{
    [CreateAssetMenu(menuName = "PVZ/Boss Plant Data", fileName = "BossPlant_")]
    public class BossPlantData : ScriptableObject
    {
        public string plantId;          // vd: "peashooter"
        public string displayName;
        public PlantData plantData;
    }
}