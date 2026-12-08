using UnityEngine;

namespace DdaIT.Object.Character.Player
{
    /// <summary>장착 프리팹의 손잡이 기준점을 플레이어의 손 소켓에 맞춘다.</summary>
    public sealed class HeldItemView : MonoBehaviour
    {
        [SerializeField] private Transform _grip;
        [SerializeField] private bool _leftHand;
        internal bool LeftHand => _leftHand;

        internal void AlignGrip(Transform socket)
        {
            // 원본 모델의 피벗과 소켓이 달라도 Grip의 월드 자세를 일치시킨다.
            transform.rotation = socket.rotation * Quaternion.Inverse(_grip.rotation) * transform.rotation;
            transform.position += socket.position - _grip.position;
        }
    }
}
