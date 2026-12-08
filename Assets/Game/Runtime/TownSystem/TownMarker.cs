using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace Game.Runtime.TownSystem
{
    public enum MarkerType
    {
        Plaza,
        Landmark,
        Spawn,
        NpcService,
        Inn,
        InnInterior,
        Exit,
        River,
        Bridge,
        ScaleReference,
        Alley,
        Street,
        Teleport
    }

    /// <summary>
    /// Names a required place in the town. It only draws in the Scene view (gizmo, label, facing arrow);
    /// the validator and the capture tool read its type. Nothing here runs in a build.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class TownMarker : MonoBehaviour
    {
        private const float PointRadius = 0.6f;
        private const float CapsuleHeight = 1.8f;
        private const float CapsuleRadius = 0.3f;
        private const float ArrowLength = 2.5f;
        private const float LabelHeight = 3f;

        [SerializeField, Tooltip("What this place is. The validator counts markers by type.\nBu noktanın türü. Doğrulayıcı marker'ları türe göre sayar.")]
        private MarkerType _type;

        [SerializeField, Tooltip("Draw the facing arrow. Turn on for markers that face somewhere (spawn, NPCs, exits).\nYön okunu çiz. Bir yöne bakan marker'lar için açın (doğuş, NPC, çıkış).")]
        private bool _showFacing;

        public MarkerType Type => _type;

#if UNITY_EDITOR
        private void OnDrawGizmos()
        {
            Gizmos.color = ColorFor(_type);
            Vector3 position = transform.position;

            if (_type == MarkerType.NpcService || _type == MarkerType.Spawn)
            {
                DrawCapsule(position);
            }
            else
            {
                Gizmos.DrawSphere(position, PointRadius);
            }

            if (_showFacing)
            {
                Vector3 from = position + Vector3.up * CapsuleRadius;
                Gizmos.DrawLine(from, from + transform.forward * ArrowLength);
            }

            Handles.Label(position + Vector3.up * LabelHeight, name);
        }

        private static void DrawCapsule(Vector3 foot)
        {
            Vector3 low = foot + Vector3.up * CapsuleRadius;
            Vector3 high = foot + Vector3.up * (CapsuleHeight - CapsuleRadius);
            Gizmos.DrawWireSphere(low, CapsuleRadius);
            Gizmos.DrawWireSphere(high, CapsuleRadius);
            Gizmos.DrawLine(low + Vector3.left * CapsuleRadius, high + Vector3.left * CapsuleRadius);
            Gizmos.DrawLine(low + Vector3.right * CapsuleRadius, high + Vector3.right * CapsuleRadius);
            Gizmos.DrawLine(low + Vector3.forward * CapsuleRadius, high + Vector3.forward * CapsuleRadius);
            Gizmos.DrawLine(low + Vector3.back * CapsuleRadius, high + Vector3.back * CapsuleRadius);
        }

        // Gizmo colours are a reading aid in the Scene view, not art; kept beside the gizmo code.
        private static Color ColorFor(MarkerType type)
        {
            switch (type)
            {
                case MarkerType.Spawn:
                case MarkerType.Teleport: return Color.cyan;
                case MarkerType.NpcService: return Color.yellow;
                case MarkerType.Exit: return Color.red;
                case MarkerType.Landmark: return Color.magenta;
                case MarkerType.River:
                case MarkerType.Bridge: return Color.blue;
                case MarkerType.Inn:
                case MarkerType.InnInterior: return new Color(1f, 0.5f, 0f);
                default: return Color.white;
            }
        }
#endif
    }
}
