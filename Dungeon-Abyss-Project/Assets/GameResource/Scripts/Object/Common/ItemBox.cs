using DdaIT.Util;
using DdaIT.Object.Character.Player;
using DdaIT.Object.Management;
using UnityEngine;

namespace DdaIT.Object.Common
{
    /// <summary>월드의 아이템 상자를 나타낸다.</summary>
    public sealed class ItemBox : CachedMonobehaviour, IInteractable
    {
        [field: SerializeField] public int ItemId { get; private set; }
        [field: SerializeField] public int Count { get; private set; }

        bool IInteractable.CanInteract(LocalPlayerDriver player) => isActiveAndEnabled && Count > 0;

        void IInteractable.Interact(LocalPlayerDriver player) => PickUp(player.Inventory);

        /// <summary>상자에 담긴 인벤토리 스택을 설정한다.</summary>
        public void Initialize(int itemId, int count)
        {
            ItemId = itemId;
            Count = count;
        }

        /// <summary>인벤토리가 받은 수량만 차감하고 빈 상자를 제거한다.</summary>
        public int PickUp(LocalPlayerInventory inventory)
        {
            if (inventory == null || Count <= 0 || !TableManager.TryGetItem(ItemId, out var item))
                return 0;

            int added = inventory.AddStack(item, Count);
            Count -= added;
            if (Count == 0)
                Destroy(gameObject);
            return added;
        }
    }
}
