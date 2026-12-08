using UnityEngine;
using UnityEngine.Splines;

namespace Game.Runtime.TownSystem
{
    public enum LayoutKind
    {
        MainStreet,
        Lane,
        Path,
        River,
        Boundary,
        Square,
        OldWall,
        Palisade
    }

    /// <summary>
    /// Says what a layout spline is and how wide it is. The terrain baker, the town builder and the
    /// validator read these; move the spline's knots in the Scene view and re-bake to change the town.
    /// Data only — nothing runs in a build.
    /// </summary>
    [RequireComponent(typeof(SplineContainer))]
    public sealed class LayoutSpline : MonoBehaviour
    {
        [SerializeField, Tooltip("What this line is.\nBu çizginin ne olduğu.")]
        private LayoutKind _kind;

        [SerializeField, Tooltip("Average width in metres (roads, river). The baker lets it breathe ±15% along the length.\nOrtalama genişlik (m). Fırınlayıcı boyunca ±%15 değiştirir.")]
        private float _width = 4f;

        [SerializeField] private SplineContainer _container;

        public LayoutKind Kind => _kind;
        public float Width => _width;
        public Spline Spline => _container.Spline;

        public void Setup(LayoutKind kind, float width, SplineContainer container)
        {
            _kind = kind;
            _width = width;
            _container = container;
        }
    }
}
