using Game.Runtime.TownSystem;
using UnityEditor;
using UnityEditor.IMGUI.Controls;
using UnityEngine;

namespace Game.Editor.Blockout
{
    /// <summary>
    /// Scene-view handles for a blockout box: drag any face to resize; the opposite face stays where
    /// it is (the pivot follows the ground face). Shows name and size in metres.
    /// </summary>
    [CustomEditor(typeof(BlockoutVolume))]
    [CanEditMultipleObjects]
    public sealed class BlockoutVolumeEditor : UnityEditor.Editor
    {
        private const float LabelLift = 1f;
        private readonly BoxBoundsHandle _handle = new BoxBoundsHandle();

        private void OnSceneGUI()
        {
            BlockoutVolume volume = (BlockoutVolume)target;
            Transform transform = volume.transform;
            Vector3 size = volume.Size;

            using (new Handles.DrawingScope(Color.white, Matrix4x4.TRS(transform.position, transform.rotation, Vector3.one)))
            {
                _handle.center = new Vector3(0f, size.y * 0.5f, 0f);
                _handle.size = size;

                EditorGUI.BeginChangeCheck();
                _handle.DrawHandle();
                if (EditorGUI.EndChangeCheck())
                {
                    Undo.RecordObject(volume, "Resize blockout");
                    Undo.RecordObject(transform, "Resize blockout");

                    Vector3 newSize = _handle.size;
                    Vector3 groundCentre = _handle.center - new Vector3(0f, newSize.y * 0.5f, 0f);
                    transform.position += transform.rotation * groundCentre;
                    volume.SetSize(newSize);
                    EditorUtility.SetDirty(volume);
                }

                Handles.Label(new Vector3(0f, size.y + LabelLift, 0f),
                    volume.name + "\n" + size.x.ToString("0.#") + " × " + size.y.ToString("0.#") + " × " + size.z.ToString("0.#") + " m");
            }
        }
    }
}
