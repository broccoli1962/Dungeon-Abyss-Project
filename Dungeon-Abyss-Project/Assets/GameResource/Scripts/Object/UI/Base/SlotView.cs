using DdaIT.Util;
using R3;
using UnityEngine.EventSystems;

namespace DdaIT.Object.UI
{
    /// <summary>슬롯 위치와 포인터 입력을 소유한 화면에 전달한다.</summary>
    public abstract class SlotView : CachedMonobehaviour, IPointerDownHandler
    {
        private readonly Subject<(int Index, PointerEventData.InputButton Button)> _clicked = new();

        public int Index { get; private set; }
        public Observable<(int Index, PointerEventData.InputButton Button)> Clicked => _clicked;

        /// <summary>소유 화면에서 사용하는 슬롯 인덱스를 설정한다.</summary>
        public void Init(int index) => Index = index;

        /// <summary>왼쪽 또는 오른쪽 버튼을 누르는 순간 슬롯 인덱스와 버튼을 알린다.</summary>
        public void OnPointerDown(PointerEventData data)
        {
            if (data.button == PointerEventData.InputButton.Left || data.button == PointerEventData.InputButton.Right)
                _clicked.OnNext((Index, data.button));
        }

        /// <summary>슬롯의 클릭 구독을 정리한다.</summary>
        protected virtual void OnDestroy() => _clicked.Dispose();
    }
}
