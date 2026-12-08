using UnityEngine;

namespace Game.Editor.Layout.Settings
{
  
    [CreateAssetMenu(menuName = "Thornwatch/Builders/DetailScatter", fileName = "DetailScatter")]
    public sealed class DetailScatterSettings : ScriptableObject
    {
        public int DetailResolution = 512;
        public int PatchResolution = 32;
        public int Seed = 8817;
        public float DetailDistance = 83f;
        public int WheatStraw = 6;
        public int Grass = 0;
        public int Dirt = 1;
        public int Cobble = 2;
        public int Gravel = 3;
        public int Forest = 4;
        public int Scorched = 6;
        public int GrassDark = 7;
        public int Rock = 8;
        public float RoadEdgeBand = 1.7f;
        public float RiverReedBand = 2.6f;
        public float BuildingBand = 1.9f;
        public float TreeBaseBand = 1.85f;
        public float BridgeClear = 0.8f;
        public float WallFootBand = 2.3f;
        public float BareFootBand = 1.15f;
        public float GridCell = 8f;
    }
}
