using UnityEngine;

namespace Game.Editor.Layout.Settings
{
    
    [CreateAssetMenu(menuName = "Thornwatch/Builders/WearBuilder", fileName = "WearBuilder")]
    public sealed class WearBuilderSettings : ScriptableObject
    {
        public int ScorchedLayer = 6;
        public float BurntHouseHeight = 4.3f;
        public float ScorchMargin = 3.1f;
        public float ScorchStrength = 0.93f;
        public float ScorchCore = 0.62f;
        public float RubbleStep = 2.9f;
        public float CaravanOut = 27.3f;
        public float CartOffRoad = 2.1f;
        public float RoadKeep = 0.4f;
        public int DirtLayer = 1;
        public int CobbleLayer = 2;
        public float EarthBand = 2.7f;
        public float EarthStrength = 0.92f;
    }
}
