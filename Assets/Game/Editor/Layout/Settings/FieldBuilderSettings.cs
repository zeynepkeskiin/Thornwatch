using UnityEngine;

namespace Game.Editor.Layout.Settings
{
    
    [CreateAssetMenu(menuName = "Thornwatch/Builders/FieldBuilder", fileName = "FieldBuilder")]
    public sealed class FieldBuilderSettings : ScriptableObject
    {
        public float SoilPieceLength = 16.47f;
        public float SoilSink = 0.06f;
        public float RidgeTop = 0.29f;
        public float CabbageStep = 0.82f;
        public float PumpkinStep = 1.93f;
        public float SunflowerStep = 0.71f;
        public float WeedStep = 1.37f;
        public float PatchScale = 0.13f;
        public float PatchGap = 0.31f;
        public float RandomGap = 0.09f;
        public float SideJitter = 0.11f;
        public float SunflowerFacing = 121.7f;
        public float SunflowerFacingJitter = 17.3f;
        public float GateSwing = 71.4f;
        public float LooseHayShare = 0.27f;
    }
}
