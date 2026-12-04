using System;
using DdaIT.Object.Character.Player;
using DdaIT.Object.Management;
using DdaIT.Util.Input;
using R3;
using UnityEngine;

namespace DdaIT.Object.UI
{
    public class InventoryViewPresenter : UIPresenter<InventoryView>
    {
        private UiPointerBlockerService _uiPointerService;

        private LocalPlayerInventory _inventory;
        private IDisposable _inventorySubscription;
        private Action _dropHeldStack;

        /// <summary>기존 구독을 해제하고 현재 플레이어의 슬롯과 포인터를 연결한다.</summary>
        public void Bind(UiPointerBlockerService service, LocalPlayerInventory inventory = null,
            Action dropHeldStack = null)
        {
            _inventorySubscription?.Dispose();
            _inventory = inventory;
            _dropHeldStack = dropHeldStack;
            _inventorySubscription = inventory?.Changed.Subscribe(_ => Refresh());
            Refresh();

            if (_uiPointerService == service)
                return;

            _uiPointerService?.Unregister(View);
            _uiPointerService = service;

            if (service != null)
                _uiPointerService?.Register(View);
        }

        public override void OnOpen()
        {
            base.OnOpen();

            Refresh();
        }

        public override void OnClose()
        {
            _inventorySubscription?.Dispose();
            _inventorySubscription = null;
            _inventory = null;
            _dropHeldStack = null;
            _uiPointerService?.Unregister(View);
            _uiPointerService = null;

            base.OnClose();
        }

        public void Refresh()
        {
            if (View.Slots == null)
                return;

            foreach (var slot in View.Slots)
            {
                if (slot == null)
                    continue;

                int count = 0;
                int id = 0;
                _inventory?.TryGetSlot(slot.Index, out id, out count);
                slot.RenderInventoryItem(GetIcon(id, count), count);
            }

            var held = _inventory?.HeldStack ?? default;
            View.RenderHeldStack(GetIcon(held.ItemId, held.Count), held.Count);
        }

        private static Sprite GetIcon(int id, int count)
        {
            if (count > 0 && TableManager.TryGetItem(id, out var item) &&
                TableManager.TryGetItemIcon(item.iconKey, out var icon))
                return icon;
            return null;
        }

        /// <summary>현재 커서 스택의 최대 수량에 맞춰 슬롯 클릭을 처리한다.</summary>
        public void ClickSlot(int index, bool rightClick)
        {
            if (_inventory == null)
                return;

            var held = _inventory.HeldStack;
            int limit = 0;
            if (held.Count > 0)
            {
                if (!TableManager.TryGetItem(held.ItemId, out var item))
                    return;
                limit = item.maxStack;
            }
            _inventory.TryClickSlot(index, rightClick, limit);
        }

        public void NotifyChanged()
        {
            _uiPointerService?.NotifyChanged();
        }

        /// <summary>열린 인벤토리에서 커서로 들고 있는 스택을 버린다.</summary>
        public void DiscardHeldStack()
        {
            if (View.IsBagOpen)
                _dropHeldStack?.Invoke();
        }
    }
}
