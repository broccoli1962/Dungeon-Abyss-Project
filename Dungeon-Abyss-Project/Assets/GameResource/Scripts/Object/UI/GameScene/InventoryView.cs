using System;
using System.Collections.Generic;
using DdaIT.Object.Character.Player;
using DdaIT.Util.Input;
using DdaIT.Util.Interface;
using R3;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace DdaIT.Object.UI
{
    public sealed class InventoryView : UIView<InventoryViewPresenter>, IUiPointerBlocker
    {
        [SerializeField] private InventorySlotView[] _slots;
        [SerializeField] private RectTransform _quickBar;
        [SerializeField] private RectTransform _bagArea;
        [SerializeField] private DiscardArea _discardArea;
        [SerializeField] private InventorySlotView _cursorView;

        private Canvas _canvas;
        public IReadOnlyList<InventorySlotView> Slots => _slots;
        public bool IsBagOpen => _bagArea.gameObject.activeSelf;
        public event Action BagClosed;

        protected override void Awake()
        {
            base.Awake();
            _discardArea.Pressed.Subscribe(_ => Presenter.DiscardHeldStack()).AddTo(this);
            for (int i = 0; i < _slots.Length; i++)
            {
                _slots[i].Init(i);
                _slots[i].Clicked.Subscribe(OnSlotClicked).AddTo(this);
            }
        }

        /// <summary>현재 로컬 플레이어의 인벤토리를 단축바와 가방에 연결한다.</summary>
        public void Bind(UiPointerBlockerService pointer, LocalPlayerInventory inventory, Action discard, Action<int, bool> clickSlot = null)
        {
            _canvas = GetComponentInParent<Canvas>()?.rootCanvas;
            Presenter.Bind(pointer, inventory, discard, clickSlot);
        }

        public void RenderQuickSlotSelection(int index)
        {
            for(int i = 0; i < LocalPlayerDriver.QuickSlotCount; i++)
            {
                _slots[i].SetSelected(i == index);
            }
        }

        /// <summary>단축바를 유지하면서 가방만 펼치거나 접는다.</summary>
        public void SetBagOpen(bool open)
        {
            if (IsBagOpen == open)
                return;

            _bagArea.gameObject.SetActive(open);
            Presenter.Refresh();
            Presenter.NotifyChanged();
            if (!open)
                BagClosed?.Invoke();
        }

        private void OnSlotClicked((int Index, PointerEventData.InputButton Button) click)
        {
            if (IsBagOpen)
                Presenter.ClickSlot(click.Index, click.Button == PointerEventData.InputButton.Right);
        }

        /// <summary>열린 인벤토리에서 UI가 소유하는 포인터 영역을 판정한다.</summary>
        public bool BlockPointer(Vector2 position)
        {
            if (!isActiveAndEnabled || !IsBagOpen)
                return false;

            var camera = _canvas != null && _canvas.renderMode != RenderMode.ScreenSpaceOverlay ? _canvas.worldCamera : null;
            return _cursorView.gameObject.activeSelf ||
                RectTransformUtility.RectangleContainsScreenPoint(_quickBar, position, camera) ||
                RectTransformUtility.RectangleContainsScreenPoint(_bagArea, position, camera);
        }

        /// <summary>집은 스택과 버리기 영역을 가방이 열린 동안 표시한다.</summary>
        public void RenderHeldStack(Sprite icon, int count)
        {
            bool visible = IsBagOpen && count > 0;
            bool changed = _cursorView.gameObject.activeSelf != visible;
            _discardArea.gameObject.SetActive(visible);
            _cursorView.RenderInventoryItem(icon, count);
            _cursorView.gameObject.SetActive(visible);
            if (changed)
                Presenter.NotifyChanged();
        }

        private void LateUpdate()
        {
            if (!_cursorView.gameObject.activeSelf || Pointer.current == null)
                return;

            var camera = _canvas != null && _canvas.renderMode != RenderMode.ScreenSpaceOverlay ? _canvas.worldCamera : null;
            if (RectTransformUtility.ScreenPointToWorldPointInRectangle(
                    CachedRectTransform, Pointer.current.position.ReadValue(), camera, out var position))
                _cursorView.transform.position = position;
        }

        protected override void OnHide()
        {
            SetBagOpen(false);
            base.OnHide();
        }
    }
}
