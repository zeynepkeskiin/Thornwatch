using UnityEngine;

namespace Game.Editor.Layout.Settings
{
   
    [CreateAssetMenu(menuName = "Thornwatch/Builders/VegetationScatter", fileName = "VegetationScatter")]
    public sealed class VegetationScatterSettings : ScriptableObject
    {
        public int Seed = 5419;
        public float ForestCell = 6.7f;
        public float MixedCell = 8.3f;
        public float OpenCell = 23.6f;
        public float RiverCell = 7.9f;
        public float TownCell = 13.7f;
        public float BushCell = 5.3f;
        public float RoadClear = 2.3f;
        public float RiverClear = 3.1f;
        public float BuildingClear = 1.6f;
        public float FieldClear = 1.9f;
        public float PalisadeOuterStrip = 7.4f;
        public float PineAbove = 14.6f;
        public float MixedBand = 7.3f;
        public float SingleLodCull = 0.012f;
    }
}
