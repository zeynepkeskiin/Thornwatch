using UnityEngine;

namespace Game.Editor.Layout.Settings
{
  
    [CreateAssetMenu(menuName = "Thornwatch/Builders/WaterBuilder", fileName = "WaterBuilder")]
    public sealed class WaterBuilderSettings : ScriptableObject
    {
        public int StreamRocks = 27;
        public int FleckEmitters = 9;
        public int FishSpots = 7;
        public int Birds = 8;
        public float RockClearBridge = 9.3f;
        public float FleckSpacing = 31f;
        public float TownReach = 190f;
    }
}
