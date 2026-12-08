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

    /// <summary>기본 이동 중 아이템을 든 손을 나타낸다. 값은 Animator의 CarryHands 임곗값과 대응한다.</summary>
    public enum HeldItemCarry : byte
    {
        None = 0,
        Left = 1,
        Right = 2,
        Both = 3
    }
}
