using UnityEngine;

namespace Game.Editor.Layout.Settings
{
   
    [CreateAssetMenu(menuName = "Thornwatch/Builders/TerrainBaker", fileName = "TerrainBaker")]
    public sealed class TerrainBakerSettings : ScriptableObject
    {
        public float Size = 512f;
        public float Height = 120f;
        public float BaseY = -20f;
        public int HeightRes = 513;
        public int AlphaRes = 1024;
        public float TiltPerMetre = 0.015f;
        public float TownNoiseAmp = 0.6f;
        public float TownNoiseScale = 0.02f;
        public float TownFloor = -0.8f;
        public float FootRise = 2.5f;
        public float FootBand = 20f;
        public float MountainAmp = 58f;
        public float MountainStart = 8f;
        public float MountainSpan = 150f;
        public float MountainPower = 1.35f;
        public float FootWarpAmp = 12f;
        public float FootWarpScale = 0.012f;
        public float EastHillAmp = 30f;
        public float EastHillStartX = 160f;
        public float EastHillEndX = 245f;
        public float DetailAmp = 2.2f;
        public float DetailScale = 0.04f;
        public float CragHeight = 7f;
        public float CragSigma = 7f;
        public float CragNorthShift = 2f;
        public float BedY = -3.2f;
        public float BankTopY = -1f;
        public float BankSlope = 4f;
        public float RiverBlend = 6f;
        public float RiverBlendGrowth = 0.5f;
        public float RiverBlendMax = 40f;
        public float BridgeDeckY = -0.4f;
        public float BridgeApproach = 8f;
        public float BridgeBankKeep = 0.6f;
        public float RoadSettle = 0.3f;
        public float RoadBand = 1.5f;
        public float RoadSmoothWindow = 12f;
        public float SampleStep = 2f;
        public float WidthBreath = 0.13f;
        public float WidthBreathWavelength = 31f;
        public float WanderFrequency = 0.027f;
        public float WanderAmplitude = 0.7f;
        public float JunctionOverlap = 3.4f;
        public float MainStreetPriority = 2.6f;
        public float MudMaxSlope = 6.5f;
        public float CellSize = 8f;
        public int Droplets = 70000;
        public int DropletLife = 30;
        public float Inertia = 0.05f;
        public float Capacity = 4f;
        public float MinCapacity = 0.01f;
        public float Deposit = 0.3f;
        public float Erode = 0.3f;
        public float Evaporate = 0.01f;
        public float Gravity = 4f;
        public float ErosionMaskStart = 25f;
        public float ErosionMaskFull = 60f;
        public int Grass = 0;
        public int Dirt = 1;
        public int Cobble = 2;
        public int Gravel = 3;
        public int Forest = 4;
        public int Mud = 5;
        public int GrassDark = 7;
        public int Rock = 8;
        public float RockSlopeStart = 33f;
        public float RockSlopeFull = 47f;
        public float CobbleRunOutside = 27f;
        public float KerbEdge = 0.22f;
        public float RutOffset = 1.35f;
        public float RutHalfWidth = 0.32f;
        public float RutStrength = 0.3f;
    }
}
