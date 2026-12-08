using System.Collections.Generic;
using UnityEngine;

namespace Game.Editor.Layout
{
    /// <summary>
    /// The v2 town as data (PLAN.md 12): the knots the LayoutBuilder turns into scene splines. After the
    /// first build the scene splines are the truth; this table is only the starting shape.
    /// World origin = the plaza well. +X east, +Z north.
    /// </summary>
    public static class TownLayoutData
    {
        public enum Kind { Main, Lane, Path, Outside }

        public struct Road
        {
            public string Name;
            public Kind Kind;
            public float Width;
            public Vector2[] Knots;
            public Road(string name, Kind kind, float width, params Vector2[] knots)
            {
                Name = name; Kind = kind; Width = width; Knots = knots;
            }
        }

        private static Vector2 V(float x, float z) => new Vector2(x, z);

        /// <summary>Town edge: an indented oval leaning on the mountain foot (W, N), the river on the east.</summary>
        public static readonly Vector2[] Boundary =
        {
            V(-61.2f, 69.9f), V(-33.7f, 81.3f), V(1, 87.1f), V(32.3f, 79.3f), V(60.4f, 63.3f), V(80.7f, 39.1f), V(91.4f, 6.6f), V(95.3f, -19.1f), V(87.2f, -48.2f),
            V(73.4f, -74), V(45.5f, -90.3f), V(7.3f, -97.3f), V(-26, -86.6f), V(-51.1f, -68.5f), V(-67.7f, -45), V(-83.5f, -16.9f), V(-92.7f, 9.4f),
            V(-83.9f, 33.5f), V(-75.8f, 49.9f)
        };

        /// <summary>River centreline, north to south; it swings round the town's east side.</summary>
        public static readonly Vector2[] River =
        {
            V(66.8f, 256), V(78.9f, 148.7f), V(90.3f, 91.2f), V(101.6f, 48.9f), V(108.4f, 11.2f), V(106.8f, -21.3f), V(104, -50.7f), V(93.2f, -83.7f),
            V(100, -120.9f), V(126.6f, -190.6f), V(151.3f, -256)
        };
        public const float RiverHalfWidthMin = 7.3f, RiverHalfWidthMax = 9.8f;

        /// <summary>Irregular "teardrop" square, long axis from the court (SE) to the tower (NW).</summary>
        public static readonly Vector2[] Square =
        {
            V(-10.4f, 30.3f), V(11.9f, 27.1f), V(25.8f, 11.6f), V(28.7f, -10.9f), V(15.6f, -31.2f), V(-9.1f, -30.8f), V(-26.3f, -17.4f), V(-31.2f, 3.6f), V(-25.4f, 20.9f)
        };

        public static readonly Vector2 TowerCentre = V(-17.7f, 41.7f);
        public const float TowerRise = 1.7f, TowerRiseRadius = 9.4f;
        public static readonly Vector2 CourtCentre = V(17.4f, -40.1f);
        public const float CourtRadius = 11.3f;

        /// <summary>Old stone wall along the crag (west → east), towers at its bends.</summary>
        public static readonly Vector2[] OldWall = { V(-67.4f, 65.7f), V(-34.6f, 76.4f), V(-1.4f, 83.6f), V(30.6f, 77.4f), V(58, 58.8f), V(71.5f, 45.1f) };

        /// <summary>Palisade: from the crag's west end round the west and south to the river bank.</summary>
        public static readonly Vector2[] Palisade =
        {
            V(-67.4f, 65.7f), V(-76.7f, 49.5f), V(-84.9f, 32.4f), V(-92.8f, 10.7f), V(-85.5f, -15.5f), V(-70.1f, -43.7f), V(-53.5f, -71.2f), V(-25.8f, -88.6f),
            V(7.4f, -96.9f), V(45.4f, -93.5f), V(77.5f, -75.8f), V(89.2f, -65)
        };

        public static readonly Road[] Roads =
        {
            // Main streets (6–8 m), each running on past its gate to the terrain edge.
            new Road("KingsRoad", Kind.Main, 8.7f, V(17.6f, -49), V(8.3f, -57.2f), V(11.2f, -75.4f), V(7.4f, -96.9f), V(3.7f, -124.8f), V(13.3f, -169.3f), V(4.8f, -256)),
            new Road("ThornStreet", Kind.Main, 8.3f, V(-29.5f, 6.3f), V(-45.2f, 9.8f), V(-62.7f, 10.9f), V(-79.4f, 11.6f), V(-92.8f, 10.7f), V(-117.6f, 13.4f), V(-136.2f, 4.7f), V(-151.3f, 21.8f), V(-169.4f, 12.6f), V(-191.7f, 27.3f), V(-256, 38.9f)),
            new Road("BridgeStreet", Kind.Main, 8.6f, V(27.3f, -10.6f), V(44.1f, -7.9f), V(63.2f, -7.1f), V(84.6f, -5.6f), V(107.6f, -4.9f), V(126.4f, -5.4f), V(161.2f, 0.7f), V(199.3f, -7.4f), V(256, -5.2f)),
            // Lanes. The ring ("pomerium") runs 5–8 m inside the wall and palisade, houses on its inner side only.
            new Road("WallLane", Kind.Lane, 5.6f, V(-85.4f, 11.2f), V(-78.4f, 32.1f), V(-71.3f, 47.6f), V(-58.9f, 60.1f), V(-33.1f, 69.6f), V(0.4f, 73.8f), V(28.2f, 68.1f), V(53.6f, 53.4f), V(73.6f, 36.2f)),
            new Road("RiversideWalk", Kind.Lane, 5.8f, V(73.6f, 36.2f), V(84.7f, 6.1f), V(88.6f, -18.4f), V(81.3f, -45.1f), V(68.2f, -68.7f)),
            new Road("SouthLane", Kind.Lane, 5.2f, V(68.2f, -68.7f), V(42.8f, -84.1f), V(9.9f, -88.3f)),
            new Road("PalisadeWalk", Kind.Lane, 4.6f, V(7.1f, -87.6f), V(-23.4f, -80.7f), V(-46.2f, -63.9f), V(-62.3f, -41.8f), V(-77.6f, -15.3f), V(-85.4f, 11.2f)),
            // Inner lanes leave the square at its corners, between the services, and open outward; blocks stay ≥ 32 m.
            new Road("TowerLane", Kind.Lane, 5.3f, V(-7.6f, 31.4f), V(-1.3f, 50.2f), V(0.4f, 73.8f)),
            new Road("CoopersLane", Kind.Lane, 5.2f, V(13.8f, 28.9f), V(26.7f, 44.1f), V(28.2f, 68.1f)),
            new Road("MillLane", Kind.Lane, 5.4f, V(55.7f, -7.4f), V(63.4f, 18.9f), V(73.6f, 36.2f)),
            new Road("ChapelLane", Kind.Lane, 5.1f, V(-62.7f, 10.9f), V(-60.1f, 33.4f), V(-58.9f, 60.1f)),
            new Road("AnvilAlley", Kind.Lane, 5.3f, V(-28.1f, -18.3f), V(-44.8f, -27.2f), V(-62.3f, -41.8f)),
            new Road("StableLane", Kind.Lane, 5.2f, V(10.2f, -64.1f), V(-21.6f, -57.3f), V(-46.2f, -63.9f)),
            new Road("LanternLane", Kind.Lane, 5.4f, V(26.8f, -49.4f), V(47.3f, -56.2f), V(68.2f, -68.7f)),
            // Footpath through the orchard.
            new Road("OrchardPath", Kind.Path, 2.3f, V(-44.8f, -27.2f), V(-58.4f, -14.9f), V(-77.6f, -15.3f))
        };

      
        public enum Crop { Cabbage, Wheat, Pumpkin, Sunflower, Fallow, Meadow }

      
        public struct Field
        {
            public string Name;
            public Vector2[] Outline;
            public float RowYaw, RowSpacing, SecondShare;
            public Crop Main, Second;
            public Vector2 GateToward;

            public Field(string name, float rowYaw, float rowSpacing, Crop main, Crop second, float secondShare, Vector2 gateToward, params Vector2[] outline)
            {
                Name = name; RowYaw = rowYaw; RowSpacing = rowSpacing; Main = main; Second = second; SecondShare = secondShare; GateToward = gateToward; Outline = outline;
            }

            public List<Vector2> Polygon => new List<Vector2>(Outline);
            public bool HasRows => Main != Crop.Meadow;
        }

        public static readonly Field[] Fields =
        {
            // Hollin farm, west of the King's Road: cabbages, the far rows left fallow.
            new Field("Hollin_Cabbage", 8.4f, 2.3f, Crop.Cabbage, Crop.Fallow, 0.27f, V(-17.6f, -118.3f),
                V(-49.3f, -139.8f), V(-41.7f, -143.6f), V(-24.9f, -142.1f), V(-13.8f, -136.4f), V(-12.6f, -124.7f), V(-21.4f, -119.8f), V(-38.6f, -118.6f), V(-48.1f, -125.3f)),
            new Field("Hollin_Wheat", -6.1f, 2.6f, Crop.Wheat, Crop.Wheat, 0f, V(-46.3f, -146.2f),
                V(-52.1f, -166.9f), V(-44.6f, -172.3f), V(-29.3f, -171.1f), V(-23.7f, -163.4f), V(-25.8f, -153.6f), V(-36.9f, -151.8f), V(-49.6f, -155.2f)),
            // Greaves farm, east of the road: pumpkins with a strip of cabbages, and a sunflower patch.
            new Field("Greaves_Pumpkin", -11.7f, 2.1f, Crop.Pumpkin, Crop.Cabbage, 0.34f, V(22.7f, -121.6f),
                V(26.8f, -143.9f), V(31.4f, -150.6f), V(47.2f, -152.3f), V(55.6f, -144.1f), V(54.1f, -129.7f), V(43.3f, -126.2f), V(30.6f, -128.9f)),
            new Field("Greaves_Sunflower", 14.3f, 2.4f, Crop.Sunflower, Crop.Wheat, 0.41f, V(71.4f, -129.8f),
                V(44.1f, -117.3f), V(51.8f, -121.6f), V(62.7f, -119.2f), V(65.3f, -110.4f), V(59.6f, -104.8f), V(47.9f, -105.7f)),
            // The shepherd's grazing: no rows.
            new Field("Shepherd_Meadow", 18.3f, 0f, Crop.Meadow, Crop.Meadow, 0f, V(136.9f, 47.2f),
                V(133.7f, 24.1f), V(141.2f, 19.3f), V(156.8f, 20.6f), V(164.1f, 28.7f), V(161.9f, 39.8f), V(150.3f, 43.6f), V(139.4f, 41.2f))
        };

        public struct Hut
        {
            public string Name;
            public Vector2 Centre, Size;
            public float Height, Yaw;
            public Hut(string name, float x, float z, float w, float d, float h, float yaw) { Name = name; Centre = new Vector2(x, z); Size = new Vector2(w, d); Height = h; Yaw = yaw; }
        }

        public static readonly Hut[] Huts =
        {
            new Hut("Farm_Hollin_House", -17.6f, -118.3f, 9.3f, 7.6f, 5.4f, 81.6f),
            new Hut("Farm_Hollin_Barn", -36.8f, -110.9f, 12.7f, 8.4f, 6.1f, 8.6f),
            new Hut("Farm_Hollin_Haystack_1", -46.3f, -146.2f, 2.9f, 2.9f, 2.3f, 17f),
            new Hut("Farm_Hollin_Haystack_2", -49.8f, -142.4f, 2.6f, 2.6f, 2.1f, 41f),
            new Hut("Farm_Greaves_House", 22.7f, -121.6f, 8.6f, 7.3f, 5.1f, -84.3f),
            new Hut("Farm_Granary", 71.4f, -129.8f, 13.6f, 9.7f, 7.8f, -17.2f),
            new Hut("Farm_Greaves_Shed", 26.9f, -151.3f, 7.4f, 5.6f, 3.6f, -12.7f),
            new Hut("Farm_Greaves_Haystack", 58.6f, -131.4f, 2.8f, 2.8f, 2.2f, 9f),
            new Hut("Hut_Woodcutter", -121.4f, -31.7f, 7.3f, 6.1f, 4.3f, 63.2f),
            new Hut("Hut_Woodcutter_LogPile_1", -114.8f, -41.6f, 5.6f, 1.8f, 1.4f, 17.4f),
            new Hut("Hut_Woodcutter_LogPile_2", -127.6f, -22.3f, 4.9f, 1.7f, 1.2f, -38.8f),
            new Hut("Hut_Shepherd", 136.9f, 47.2f, 6.8f, 5.9f, 3.9f, 28.4f),
            new Hut("Hut_Fisher", 121.9f, -68.4f, 6.2f, 5.3f, 3.7f, -71.6f),
            new Hut("Hut_Fisher_Jetty", 113.8f, -66.1f, 7.6f, 2.1f, 0.4f, -71.6f),
            new Hut("Post_Wayside", 24.6f, -181.7f, 4.4f, 4.4f, 5.7f, 11.3f),
            new Hut("Shrine_Wayside", -6.3f, -214.6f, 1.7f, 1.4f, 2.6f, -8.9f),
            new Hut("Hut_Charcoal", -163.7f, 58.2f, 5.9f, 5.1f, 3.6f, -23.6f),
            new Hut("Hut_Charcoal_Kiln", -156.4f, 51.3f, 3.8f, 3.8f, 2.1f, 0f)
        };

        // Gates: position on the palisade line and the outward direction of the road through them.
        public static readonly Vector2 GateSouth = V(7.4f, -96.9f), GateWest = V(-92.8f, 10.7f), GateEast = V(126.4f, -5.4f);
        public static readonly Vector2 BridgeCentre = V(107.6f, -4.9f);
    }
}
