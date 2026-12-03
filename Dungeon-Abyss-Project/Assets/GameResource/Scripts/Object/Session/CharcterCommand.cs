using Unity.Netcode;
using UnityEngine;

namespace DdaIT.Object.Session
{
    public struct CharacterCommand : INetworkSerializable
    {
        // 수신한 호스트가 네트워크 객체의 슬롯을 지정한다.
        public SlotId SlotId;
        public Vector3 Position;
        public Vector3 MoveDirection;
        public float SpeedRatio;
        public bool Aim;
        public float Yaw;

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter{
            serializer.SerializeValue(ref Position);
            serializer.SerializeValue(ref MoveDirection);
            serializer.SerializeValue(ref SpeedRatio);
            serializer.SerializeValue(ref Aim);
            serializer.SerializeValue(ref Yaw);
        }
    }

    /// <summary>
    /// 애니메이션 상태 정보
    /// </summary>
    public struct CharacterAnimationParams{
        public float SpeedRatio;
        public bool IsAiming;
        public LifeState LifeState;
        public Vector3 MoveDirection;
    }
}
