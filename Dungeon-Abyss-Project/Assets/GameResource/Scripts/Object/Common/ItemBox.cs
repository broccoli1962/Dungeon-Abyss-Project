using DdaIT.Object.Character.Player;
using DdaIT.Object.Management;
using Unity.Netcode;
using UnityEngine;

namespace DdaIT.Object.Common
{
    /// <summary>서버가 보유 수량을 관리하는 월드 아이템 상자다.</summary>
    public sealed class ItemBox : NetworkBehaviour, IInteractable
    {
        [field: SerializeField] public int ItemId { get; private set; }
        [field: SerializeField] public int Count { get; private set; }
        private readonly NetworkVariable<Vector2Int> _stack = new();

        /// <summary>초기 수량과 이후 남은 수량을 각 피어에 적용한다.</summary>
        public override void OnNetworkSpawn()
        {
            if (IsServer) _stack.Value = new Vector2Int(ItemId, Count);
            _stack.OnValueChanged += OnStackChanged;
            OnStackChanged(default, _stack.Value);
        }

        /// <summary>상자 수량 구독을 해제한다.</summary>
        public override void OnNetworkDespawn() => _stack.OnValueChanged -= OnStackChanged;

        private void OnStackChanged(Vector2Int previous, Vector2Int current)
        {
            ItemId = current.x;
            Count = current.y;
        }

        bool IInteractable.CanInteract(LocalPlayerDriver player) => isActiveAndEnabled && Count > 0;

        void IInteractable.Interact(LocalPlayerDriver player) => player.PickUp(this);

        /// <summary>스폰할 상자에 담긴 인벤토리 스택을 설정한다.</summary>
        public void Initialize(int itemId, int count)
        {
            ItemId = itemId;
            Count = count;
        }

        /// <summary>서버 인벤토리가 받은 수량만 차감하고 빈 상자를 제거한다.</summary>
        public int PickUp(LocalPlayerInventory inventory)
        {
            if (!IsServer || !IsSpawned || inventory == null || Count <= 0 ||
                !TableManager.TryGetItem(ItemId, out var item)) return 0;
            int added = inventory.AddStack(item, Count);
            if (added == 0) return 0;
            _stack.Value = new Vector2Int(ItemId, Count - added);
            if (Count == 0) NetworkObject.Despawn();
            return added;
        }
    }
}
