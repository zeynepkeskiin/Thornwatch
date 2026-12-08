using UnityEngine;

namespace Game.Editor.Layout.Settings
{
   
    [CreateAssetMenu(menuName = "Thornwatch/Builders/LightingBuilder", fileName = "LightingBuilder")]
    public sealed class LightingBuilderSettings : ScriptableObject
    {
        [Tooltip("Street lamp scale: FK's lamp is 2.9 m tall; 1.42 makes it about 4.2 m.")]
        public float LampScale = 1.42f;
        [Tooltip("Lamps, torches and fires stay at least this far (m) outside any road's edge.")]
        public float RoadKeepOut = 0.9f;
        [Tooltip("And this far (m) off the square's and the Waystone court's paving.")]
        public float PavingKeepOut = 0.7f;
        public float LampStepMin = 20.7f;
        public float LampStepMax = 27.9f;
        public float LampFromKerb = 1.25f;
        public float LampGateClear = 9.4f;
        public float LampSpacing = 7.3f;
        public float SquareLampStep = 16.3f;
        public float SquareLampInset = 1.1f;
        public float LampIntensity = 4.3f;
        public float LampRange = 11.7f;
        public float TorchIntensity = 4.1f;
        public float TorchRange = 9.2f;
        public float BrazierIntensity = 3.9f;
        public float BrazierRange = 10.3f;
        public float WindowIntensity = 2.7f;
        public float WindowRange = 7.1f;
        public float WindowOut = 0.7f;
        public float WindowHeight = 2.4f;
        public float RoadTorchStepMin = 33.7f;
        public float RoadTorchStepMax = 46.3f;
        public float RoadTorchReach = 230f;
        public float HutFireOut = 4.6f;
        public int ForestCampCount = 4;
        public float ForestCampRingMin = 128f;
        public float ForestCampRingMax = 214f;
        public float ForestCampClear = 4.3f;
    }
}
