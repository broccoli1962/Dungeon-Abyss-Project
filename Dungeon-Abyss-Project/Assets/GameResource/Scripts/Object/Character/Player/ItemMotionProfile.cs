using UnityEngine;

namespace DdaIT.Object.Character.Player
{
    /// <summary>손에 든 아이템의 자세와 사용 클립을 여러 플레이어가 공유한다.</summary>
    [CreateAssetMenu(menuName = "Dungeon Abyss/Item Motion Profile")]
    public sealed class ItemMotionProfile : ScriptableObject
    {
        [SerializeField] private HandItemKind _kind;
        [SerializeField] private AnimationClip _idle, _action;
        [SerializeField] private AnimationClip _draw, _aimHold, _lower, _release;
        internal float DrawSeconds => _draw.length;
        internal float ReleaseSeconds => _release.length;
        internal HandItemKind Kind => _kind;
        internal AnimationClip ClipFor(string state) => state switch
        {
            "ItemHold" => _idle,
            "ItemUse" => _action,
            "BowDraw" => _draw,
            "BowAimHold" => _aimHold,
            "BowLower" => _lower,
            "BowRelease" => _release,
            _ => null
        };
        internal AnimationClip Action => _action;
    }
}
