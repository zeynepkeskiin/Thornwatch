using UnityEngine;

namespace Game.Editor.Layout.Settings
{
 
    [CreateAssetMenu(menuName = "Thornwatch/Builders/BoundaryBuilder", fileName = "BoundaryBuilder")]
    public sealed class BoundaryBuilderSettings : ScriptableObject
    {
        public float SideStepMin = 1.3f;
        public float SideStepMax = 2.9f;
        public float SideJitter = 1.1f;
        public float BankStepMin = 1.2f;
        public float BankStepMax = 2.4f;
        public float BankJitter = 0.5f;
        public float BoulderMin = 4.3f;
        public float BoulderMax = 9.7f;
        public float RiverBlockerAbove = 2.2f;
        public float GateBlockerAbove = 3.3f;
        public float CloudDomeRadius = 1380f;
    }
}
