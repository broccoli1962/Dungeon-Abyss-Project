using DdaIT.Object.Character.Player;

namespace DdaIT
{
    public interface IInteractable
    {
        /// <summary>현재 플레이어가 대상을 선택할 수 있는지 반환한다.</summary>
        bool CanInteract(LocalPlayerDriver player);

        /// <summary>선택한 대상에 플레이어의 상호작용을 적용한다.</summary>
        void Interact(LocalPlayerDriver player);
    }
}
