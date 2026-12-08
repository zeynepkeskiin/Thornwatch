using UnityEngine;

namespace Game.Editor.Layout.Settings
{

    [CreateAssetMenu(menuName = "Thornwatch/Builders/ModelSwap", fileName = "ModelSwap")]
    public sealed class ModelSwapSettings : ScriptableObject
    {
        public float FitMinScale = 0.72f;
        public float FitMaxScale = 1.34f;
        public float WallTile = 5f;
        public float WallModelHeight = 5f;
        public float BridgeTile = 5.5f;
        public float BridgeRailTile = 5.01f;
        public float BridgeRailInset = 0.2f;
        public float BridgeRailScaleY = 1.12f;
        public float BridgeRailHeight = 1.38f;
        public float BridgeDeckUnderside = 0.3f;
        public float BridgeLogLength = 6.16f;
        public float BridgeLogThickness = 0.62f;
        public float BridgeLogRadius = 0.2f;
        public float BridgeCapOverhang = 0.7f;
        public float BridgePostInset = 0.35f;
        public float BridgePostSink = 0.4f;
        public float TowerPlinthShare = 0.43f;
        public float WaystonePlinthHeight = 3.37f;
        public float WaystoneCrystalScale = 1.34f;
        public float FencePanelLength = 2.47f;
        public int FenceLeanPercent = 24;
        public int FenceSunkPercent = 19;
        public float FenceLeanMin = 5.3f;
        public float FenceLeanMax = 15.7f;
        public float FenceSinkMin = 0.14f;
        public float FenceSinkMax = 0.43f;
        public float FenceSagMax = 6.2f;
        public float FenceYawJitter = 3.1f;
        public float FountainScale = 1.42f;
        public float RunePlinthScale = 0.62f;
        public float RuneCrystalScale = 0.78f;
        public float FountainLightHeight = 3.4f;
        public float FountainLightRange = 11.3f;
        public float FountainLightIntensity = 2.6f;
        public float WallHeightJitter = 0.08f;
        public float WallYawJitter = 1.6f;
        public float WallOffsetJitter = 0.18f;
        public float BrokenShare = 0.11f;
        public float TimberShare = 0.09f;
        public float TimberPatchHeight = 0.74f;
        public float FortificationChance = 0.13f;
        public float PalisadeHeightJitter = 0.06f;
        public float GateStoneReach = 12.6f;
        public float InnProbeHeight = 1.1f;
        public float InnProbeStep = 6f;
        public float SettleGapMin = 0.2f;
        public float SettleGapMax = 1.4f;
    }
}
