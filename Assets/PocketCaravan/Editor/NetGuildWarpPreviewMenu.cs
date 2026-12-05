using UnityEditor;

namespace PocketCaravan.EditorTools
{
    /// <summary>12/05: 만국 상인회 순간 이동 화면을 바로 본다 (Play 중에만). ←→ 캐릭터 바꾸기 · Space 다시 · Esc 닫기</summary>
    public static class NetGuildWarpPreviewMenu
    {
        const string Path = "Pocket Caravan/상인회/순간 이동 화면 미리보기 (Play 중)";

        [MenuItem(Path)]
        static void Open() => NetGuildWarp.OpenPreview();

        [MenuItem(Path, true)]
        static bool CanOpen() => EditorApplication.isPlaying;
    }
}
