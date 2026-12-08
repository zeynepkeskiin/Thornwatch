using UnityEngine;

namespace Game.Editor.Layout.Settings
{
    
    [CreateAssetMenu(menuName = "Thornwatch/Builders/TownBuilder", fileName = "TownBuilder")]
    public sealed class TownBuilderSettings : ScriptableObject
    {
        public int Seed = 7341;
        public float GapMin = 5.2f;
        public float GapMax = 7.9f;
        public float SetbackMin = 1.1f;
        public float SetbackMax = 2.4f;
        public float RoadClear = 0.7f;
        public float BoundaryMargin = 2.9f;
        public float RowPairChance = 0.34f;
        public float PlotYawJitter = 3.7f;
        public float ProbeStep = 1.7f;
        public float HouseFrontMin = 8.3f;
        public float HouseFrontMax = 13.7f;
        public float HouseDepthMin = 7.4f;
        public float HouseDepthMax = 11.6f;
        public float HouseHeightMin = 5.2f;
        public float HouseHeightMax = 8.9f;
        public float OldWallThickness = 3.7f;
        public float OldWallHeight = 8.6f;
        public float OldWallSegment = 7.3f;
        public float WallTowerSize = 7.6f;
        public float WallTowerHeight = 13.4f;
        [Tooltip("palisade logs are cut back to the opening, so they run into the pylons with no slit")]
        public float PalisadeThickness = 0.9f;
        [Tooltip("palisade logs are cut back to the opening, so they run into the pylons with no slit")]
        public float PalisadeHeight = 4.7f;
        [Tooltip("palisade logs are cut back to the opening, so they run into the pylons with no slit")]
        public float PalisadeSegment = 3.7f;
        public float RuinSegments = 3f;
        public float TowerHeight = 37.6f;
        public float TowerWidth = 9.3f;
        public float SettleFalloff = 4.3f;
        public float BlockerHeight = 6.4f;
        public float BlockerThickness = 0.9f;
        public float BankOffset = 0.6f;
        public float VestibuleLength = 21.3f;
        public float VestibuleHalf = 7.2f;
        public float ExitOffset = 6.3f;
        public float BridgeOverhang = 3.4f;
        public float BridgeTopY = -0.4f;
        public float FieldFenceHeight = 1.1f;
        public float FieldFenceThickness = 0.25f;
        public float FieldFenceSegment = 2.47f;
        public float FieldClear = 2.3f;
        public int FieldFenceMissingPercent = 9;
        public float JettyOnLand = 1.6f;
        public float JettyAboveBank = 0.12f;
        public float SpiralStep = 1.7f;
        public float SpiralRadius = 26.3f;
        public float FountainBox = 6.1f;
        public float FountainHeight = 0.9f;
        public float RuneRing = 6.7f;
        public float RuneBox = 0.9f;
        public float RuneHeight = 1.15f;
        public float ArrivalRing = 4.9f;
        public float SpawnHalfView = 44f;
        public float SpawnStepBack = 0.9f;
        public float SpawnMaxBack = 7.3f;
    }
}
