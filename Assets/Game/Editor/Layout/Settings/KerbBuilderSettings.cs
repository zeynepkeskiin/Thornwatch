using UnityEngine;

namespace Game.Editor.Layout.Settings
{

    [CreateAssetMenu(menuName = "Thornwatch/Builders/KerbBuilder", fileName = "KerbBuilder")]
    public sealed class KerbBuilderSettings : ScriptableObject
    {
        public float StoneLength = 2.07f;
        public float StoneHeight = 0.22f;
        public float StoneDepth = 0.38f;
        public float ProudMin = 0.06f;
        public float ProudMax = 0.09f;
        public float YawJitter = 2.6f;
        public float OffsetJitter = 0.03f;
        public float CobbleRunOutside = 27f;
        public float OpeningClear = 0.6f;
        public float GateClear = 7.4f;
        public float RiverClear = 1.1f;
    }
}
