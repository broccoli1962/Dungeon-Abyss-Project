using System;
using DdaIT.Object.Management;
using DdaIT.Object.UI;
using DdaIT.Util.Input;
using R3;
using UnityEngine;

namespace DdaIT.Object.Character.Player
{
    public sealed class LocalPlayerUi : IDisposable
    {
        private readonly CompositeDisposable _subscriptions = new();
        private LocalPlayerDriver _driver;
        private InventoryView _inventory;
        private bool _ownsCursor;
        private CursorLockMode _previousLockMode;
        private bool _previousCursorVisible;

        /// <summary>씬의 로컬 입력과 HUD 인벤토리를 연결한다.</summary>
        public void Bind(LocalPlayerDriver driver, UiPointerBlockerService pointer, InventoryView inventory)
        {
            Dispose();
            _driver = driver;
            _inventory = inventory;
            driver.BindUiPointerService(pointer);
            inventory.Bind(pointer, driver.Inventory, driver.DropHeldStack, driver.ClickInventorySlot);
            inventory.BagClosed += RestoreCursor;
            driver.InventoryRequested.Subscribe(_ => ToggleInventory()).AddTo(_subscriptions);
            UIManager.OnBackEmpty.Subscribe(_ => CloseInventory()).AddTo(_subscriptions);
            driver.SelectedQuickSlot.Subscribe(inventory.RenderQuickSlotSelection).AddTo(_subscriptions);
            driver.InputEnabledChanged.Subscribe(enabled =>
            {
                if (!enabled)
                    CloseInventory();
            }).AddTo(_subscriptions);
        }

        private void ToggleInventory()
        {
            if (!_driver.InputEnabled || !_inventory.isActiveAndEnabled || GameStateUtil.IsQuitting)
                return;

            if (_inventory.IsBagOpen)
            {
                CloseInventory();
                return;
            }

            _previousLockMode = Cursor.lockState;
            _previousCursorVisible = Cursor.visible;
            _ownsCursor = true;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            _inventory.SetBagOpen(true);
        }

        /// <summary>가방을 접고 커서를 복구한다.</summary>
        public void CloseInventory()
        {
            if (_inventory != null)
                _inventory.SetBagOpen(false);
        }

        private void RestoreCursor()
        {
            if (!_ownsCursor)
                return;

            _ownsCursor = false;
            if (!GameStateUtil.IsQuitting)
            {
                Cursor.lockState = _previousLockMode;
                Cursor.visible = _previousCursorVisible;
            }
        }

        /// <summary>씬 종료나 재연결 시 구독과 포인터 연결을 해제한다.</summary>
        public void Dispose()
        {
            _subscriptions.Clear();
            if (_inventory != null)
            {
                CloseInventory();
                _inventory.BagClosed -= RestoreCursor;
                _inventory.Bind(null, null, null);
                _inventory = null;
            }
            RestoreCursor();
            _driver?.BindUiPointerService(null);
            _driver = null;
        }
    }
}
