using Game.Editor.Validation;
using Game.Runtime.Core;
using UnityEditor;

namespace Game.Editor.Layout
{
    /// <summary>
    /// Runs the whole chain from the layout splines (the source of truth) in order: terrain bake, town,
    /// models, wear and damage, trees, grass and details, kerbs, field crops, then the validator. Use after moving layout knots.
    /// The layout splines themselves are never rebuilt here, so hand edits to them are kept.
    /// </summary>
    public static class RebuildAll
    {
        private const string LogGroup = "Rebuild";

        [MenuItem("Tools/Thornwatch/Layout/Rebuild All From Layout")]
        public static void Run()
        {
            System.Diagnostics.Stopwatch watch = System.Diagnostics.Stopwatch.StartNew();
            TerrainBaker.Bake();
            TownBuilder.Build();
            ModelSwap.Swap();
            WearBuilder.Build(); // before the scatter, so trees and grass keep off the wreckage and the scorched ground
            BoundaryBuilder.Build();
            VegetationScatter.Scatter();
            DetailScatter.Scatter();
            KerbBuilder.Build();
            FieldBuilder.Build();
            LightingBuilder.Build();
            WaterBuilder.Build();
            DebugToolsBuilder.Build();
            bool valid = TownValidator.Validate();
            GameLog.Log("Rebuilt everything in " + watch.Elapsed.TotalSeconds.ToString("0") + " s; validator " + (valid ? "green" : "has failures"), LogGroup);
        }
    }
}
