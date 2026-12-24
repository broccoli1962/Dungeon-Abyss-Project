using UnityEngine;

namespace DdaIT.Object.Character.Player
{
    /// <summary>장착 프리팹의 행동·외형 설정을 제공하고 손잡이를 손 소켓에 맞춘다.</summary>
    public sealed class HeldItemView : MonoBehaviour
    {
        [SerializeField] private Transform _grip;
        [SerializeField] private bool _leftHand;
        [SerializeField] private HeldItemAction _action;
        [SerializeField] private HeldItemCarry _carryHands;
        [SerializeField] private AnimatorOverrideController _animatorOverride;
        [SerializeField] private GameObject _throwPrefab;
        [SerializeField, Min(0.1f)] private float _throwSpeed = 8f;
        [SerializeField, Min(0f)] private float _throwLift = 3f;
        [SerializeField, Min(0f)] private float _throwGravity = 9.81f;
        [SerializeField] private Vector3 _hitCenter;
        [SerializeField] private Vector3 _hitHalfExtents;

        internal bool LeftHand => _leftHand;
        internal HeldItemAction Action => _action;
        internal HeldItemCarry CarryHands => _carryHands;
        internal AnimatorOverrideController AnimatorOverride => _animatorOverride;
        internal GameObject ThrowPrefab => _throwPrefab;
        internal float ThrowSpeed => _throwSpeed;
        internal float ThrowLift => _throwLift;
        internal float ThrowGravity => _throwGravity;
        internal Vector3 HitCenter => _hitCenter;
        internal Vector3 HitHalfExtents => _hitHalfExtents;

        internal void AlignGrip(Transform socket)
        {
            // 원본 모델의 피벗과 소켓이 달라도 Grip의 월드 자세를 일치시킨다.
            transform.rotation = socket.rotation * Quaternion.Inverse(_grip.rotation) * transform.rotation;
            transform.position += socket.position - _grip.position;
        }
    }
}
