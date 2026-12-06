using UnityEngine;

namespace PocketCaravan
{
    /// <summary>
    /// 호위꾼 (2026-12-06 Sam "호위 시스템도 추가할지"). 쓰고 나면 없어지는 소비재.
    /// - 장터 시설 창 "호위꾼" 카드에서 Price냥에 하루(게임 24시간, 현실 6분) 고용한다. 한 번에 한 명.
    /// - 그동안 도적이 나타나 쫓아오려 하면 호위꾼이 막아서고 도적은 물러난다. 그걸로 계약이 끝난다.
    /// - 도적을 한 번도 안 만나면 하루가 지나 저절로 끝난다 (돈은 돌려받지 않는다: 길을 지켜 준 값).
    /// 저장: 공용 메모 escort:until (끝나는 PlayHours). 서버는 쓰지 않는다.
    /// </summary>
    public class Escort : MonoBehaviour
    {
        public const int Price = 30;
        public const float Hours = 24f;
        const string UntilKey = "escort:until";

        static Escort inst;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (inst != null || FindFirstObjectByType<Escort>() != null) return;
            var go = new GameObject("Escort"); DontDestroyOnLoad(go); inst = go.AddComponent<Escort>();
        }

        static GameManager GM => GameManager.I;

        public static bool Active => GM != null && GM.Clock.PlayHours < GM.GetMemo(UntilKey, 0f);
        public static int HoursLeft => GM == null ? 0 : Mathf.Max(0, Mathf.CeilToInt(GM.GetMemo(UntilKey, 0f) - GM.Clock.PlayHours));

        /// <summary>고용할 수 없는 까닭 (할 수 있으면 null)</summary>
        public static string Denial(PlayerState p)
        {
            if (Active) return $"이미 호위꾼이 따라오고 있어요 ({HoursLeft}시간 남음)";
            if (p.money < Price) return $"{Price}냥이 필요해요";
            return null;
        }

        public static string Hire()
        {
            var gm = GM; if (gm == null) return "지금은 고용할 수 없어요";
            string denial = Denial(gm.Player); if (denial != null) return denial;
            if (!SavedEconomyChange.Try(gm, () =>
            {
                gm.Player.money -= Price;
                gm.SetMemo(UntilKey, gm.Clock.PlayHours + Hours);
            })) return SavedEconomyChange.Failure;
            Sfx.Play("coin");
            return null;
        }

        /// <summary>도적을 막아 주고 계약이 끝난다</summary>
        public static void Use()
        {
            var gm = GM; if (gm == null) return;
            gm.ClearMemo(UntilKey);
            gm.SaveNow();
        }

        void OnGUI()
        {
            var gm = GM;
            if (gm == null || !Active || UIState.Blocking || MapRoot.Current == null || gm.IsTravelling) return;
            TaskCard.Badge("escort", CuteUI.Pic.People, $"호위꾼 · {HoursLeft}시간", CuteUI.Up);
        }
    }
}
