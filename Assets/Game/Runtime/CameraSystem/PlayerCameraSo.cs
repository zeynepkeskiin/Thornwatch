using UnityEngine;

namespace Game.Runtime.CameraSystem
{
    [CreateAssetMenu(menuName = "Thornwatch/Player Camera Settings", fileName = "PlayerCamera")]
    public sealed class PlayerCameraSo : ScriptableObject
    {
        [Header("Look")]
        [Tooltip("Degrees turned per mouse pixel. Read every frame.\nFare pikseli başına dönüş (derece). Her karede okunur.")]
        public float MouseSensitivity = 0.12f;

        [Tooltip("Degrees per second at full right-stick tilt.\nSağ çubuk tam itildiğinde saniyedeki dönüş (derece).")]
        public float StickSensitivity = 160f;

        [Tooltip("Seconds of the blend when switching camera mode.\nKamera modu değişirken geçiş süresi (sn).")]
        public float ModeBlendTime = 0.6f;

        [Header("Shoulder camera")]
        public float ShoulderDistance = 3.2f;
        [Tooltip("Offset from the camera pivot (x = right shoulder).\nKamera pivotundan kayma (x = sağ omuz).")]
        public Vector3 ShoulderOffset = new Vector3(0.6f, 0f, 0f);
        public float ShoulderVerticalArm = 0.2f;
        public float ShoulderFov = 55f;
        public float ShoulderPitchMin = -30f;
        public float ShoulderPitchMax = 70f;
        [Tooltip("Pitch the shoulder camera starts at (degrees, positive looks down).\nOmuz kamerasının başlangıç eğimi (derece, artı aşağı bakar).")]
        public float ShoulderStartPitch = 12f;
        [Tooltip("Radius of the camera's collision probe (m).\nKameranın çarpışma yoklama yarıçapı (m).")]
        public float ShoulderCollisionRadius = 0.2f;
        [Tooltip("Layers the shoulder camera is pushed in front of.\nOmuz kamerasının önüne itildiği katmanlar.")]
        public LayerMask ShoulderObstacleLayers;

        [Header("Far camera")]
        public float FarFov = 40f;
        public float FarPitchMin = 50f;
        public float FarPitchMax = 72f;
        public float FarStartPitch = 60f;
        public float FarDistanceMin = 22f;
        public float FarDistanceMax = 40f;
        public float FarStartDistance = 30f;
        [Tooltip("Metres the far camera moves per zoom step.\nUzak kameranın her yakınlaştırma adımında gittiği mesafe (m).")]
        public float FarZoomStep = 2f;
    }
}
