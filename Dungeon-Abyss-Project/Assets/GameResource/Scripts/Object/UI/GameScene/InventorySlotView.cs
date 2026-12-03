using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DdaIT.Object.UI
{
    public class InventorySlotView : SlotView
    {
        [SerializeField] private Image _itemIcon;
        [SerializeField] private TextMeshProUGUI _itemCountText;

        [SerializeField] private Image _countBackground;

        [SerializeField] private GameObject _selectionFrame;

        /// <summary>현재 선택된 퀵슬롯의 테두리를 표시한다.</summary>
        public void SetSelected(bool selected)
        {
            if (_selectionFrame != null)
                _selectionFrame.SetActive(selected);
        }

        public Sprite ItemIcon => _itemIcon.overrideSprite;
        public Vector2 IconSize => _itemIcon.rectTransform.rect.size;

        /// <summary>아이템 아이콘과 스택 수량을 표시한다.</summary>
        public void RenderInventoryItem(Sprite itemIcon, int count)
        {
            _itemIcon.overrideSprite = itemIcon;
            _itemIcon.enabled = count > 0;
            bool showCount = count > 0 && (itemIcon == null || count > 1);
            _itemCountText.text = showCount ? count.ToString() : string.Empty;
            if (_countBackground != null)
                _countBackground.enabled = showCount;
        }
    }
}
