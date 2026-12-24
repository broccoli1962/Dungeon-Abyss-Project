namespace DdaIT.Object.Character.Player
{
    public enum HeldItemAction : byte
    {
        None,
        Melee,
        Eat,
        Drink,
        Bow
    }

    /// <summary>기본 이동 중 아이템을 든 손을 나타내며 Animator의 CarryHands 조건값으로 사용한다.</summary>
    public enum HeldItemCarry : byte
    {
        None = 0,
        Left = 1,
        Right = 2,
        Both = 3
    }
}
