using DdaIT.Util;
using R3;
using UnityEngine.EventSystems;

namespace DdaIT.Object.UI
{
    /// <summary>인벤토리 패널 바깥에서 왼쪽 버튼을 누르면 버리기를 요청한다.</summary>
    public sealed class DiscardArea : CachedMonobehaviour, IPointerDownHandler
    {
        private readonly Subject<Unit> _pressed = new();
        public Observable<Unit> Pressed => _pressed;

        /// <summary>바깥 영역의 좌클릭을 팝업에 전달한다.</summary>
        public void OnPointerDown(PointerEventData data)
        {
            if (data.button == PointerEventData.InputButton.Left)
                _pressed.OnNext(Unit.Default);
        }

        private void OnDestroy() => _pressed.Dispose();
    }
}
