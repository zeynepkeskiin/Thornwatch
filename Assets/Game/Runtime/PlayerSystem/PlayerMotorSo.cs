using UnityEngine;

namespace Game.Runtime.PlayerSystem
{
    [CreateAssetMenu(menuName = "Thornwatch/Player Motor Settings", fileName = "PlayerMotor")]
    public sealed class PlayerMotorSo : ScriptableObject
    {
        [Tooltip("Default speed in m/s. Read every frame.\nVarsayılan koşu hızı (m/sn). Her karede okunur.")]
        public float RunSpeed = 5.5f;

        [Tooltip("Speed while walk is toggled on (m/s).\nYürüme açıkken hız (m/sn).")]
        public float WalkSpeed = 2f;

        [Tooltip("Speed while sprint is held (m/s).\nKoşu tuşu basılıyken hız (m/sn).")]
        public float SprintSpeed = 7.5f;

        [Tooltip("Seconds the body takes to turn toward the move direction.\nGövdenin hareket yönüne dönme süresi (sn).")]
        public float TurnSmoothTime = 0.08f;

        [Tooltip("Seconds to reach the target speed from standing.\nDururken hedef hıza çıkma süresi (sn).")]
        public float AccelerationTime = 0.1f;

        [Tooltip("Gravity in m/s² (negative).\nYerçekimi (m/sn², eksi).")]
        public float Gravity = -20f;

        [Tooltip("Jump apex height in metres.\nZıplama yüksekliği (m).")]
        public float JumpHeight = 0.9f;

        [Tooltip("Small downward speed kept while grounded so the controller stays on slopes and steps.\nYerdeyken eğimlerde ve basamaklarda yere yapışık kalmak için küçük aşağı hız.")]
        public float GroundStickSpeed = -2f;
    }
}