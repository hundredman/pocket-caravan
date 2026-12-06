using System.Collections.Generic;
using UnityEngine;

namespace PocketCaravan
{
    /// <summary>
    /// 전서구 (2026-12-06 Sam "돈 쓸 곳은 소비재로, 전서구가 그나마 낫다. 다만 정보는 제한적으로 일부만").
    /// - 장터 시설 창 맨 아래 "전서구" 카드에서 가 본 장터 하나를 골라 비둘기를 날린다. 한 마리 Price냥, 한 번에 한 마리.
    /// - 비둘기는 거리만큼 게임 시간이 지나야 돌아온다 (1 + 맵 거리 × 0.5시간, 1~6시간. 현실 15초~1분 30초).
    /// - 돌아오면 그 장터 소식 두 줄만 가져온다: 가장 비싸게 사 주는 물건 하나, 가장 싸게 파는 물건 하나 (돌아온 때의 값).
    ///   들은 두 값은 장부(L)에 직접 본 것처럼 적힌다 (나그네 소문 InnRumor와 같은 규칙). 다른 물건 값은 알려 주지 않는다.
    /// - 가 본 장터로만 보낼 수 있다: 그 장터 사람을 알아야 답장을 써 준다.
    /// 저장: 공용 메모 pigeon:town(gm.Db.towns 번호 + 1, 0이면 없음) · pigeon:at(돌아오는 PlayHours) · pigeon:from(보낸 장터 번호 + 1).
    /// 서버는 쓰지 않는다 (혼자 하기와 같음). 시세는 이 게임의 MarketState를 읽는다.
    /// </summary>
    public class Pigeon : MonoBehaviour
    {
        public const int Price = 10;
        const string TownKey = "pigeon:town", AtKey = "pigeon:at";

        static Pigeon inst;
        SpriteRenderer bird;
        float flyT = -1f; bool flyingIn;
        Vector3 flyFrom;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (inst != null || FindFirstObjectByType<Pigeon>() != null) return;
            var go = new GameObject("Pigeon"); DontDestroyOnLoad(go); inst = go.AddComponent<Pigeon>();
        }

        static GameManager GM => GameManager.I;

        /// <summary>날아가 있는 비둘기의 목적지 (없으면 null)</summary>
        public static TownData Away
        {
            get
            {
                var gm = GM; if (gm == null || gm.Db == null) return null;
                int i = Mathf.RoundToInt(gm.GetMemo(TownKey, 0f)) - 1;
                return i >= 0 && i < gm.Db.towns.Count ? gm.Db.towns[i] : null;
            }
        }

        /// <summary>돌아오기까지 남은 게임 시간</summary>
        public static float HoursLeft => GM == null ? 0f : Mathf.Max(0f, GM.GetMemo(AtKey, 0f) - GM.Clock.PlayHours);

        public static float FlightHours(TownData from, TownData to)
        {
            if (from == null || to == null) return 3f;
            var d = from.worldCoord - to.worldCoord;
            return Mathf.Clamp(1f + .5f * (Mathf.Abs(d.x) + Mathf.Abs(d.y)), 1f, 6f);
        }

        /// <summary>비둘기를 보낼 수 있는 장터: 장부에 한 번이라도 적힌(가 본) 장터, 지금 장터는 뺀다. 가까운 순</summary>
        public static List<TownData> Destinations(TownData here)
        {
            var list = new List<TownData>();
            var gm = GM; if (gm == null || gm.Db == null) return list;
            var seen = new HashSet<string>();
            foreach (var q in gm.Player.ledger.Export()) seen.Add(q.town);
            foreach (var t in gm.Db.towns)
                if (t != null && t != here && t.region != null && seen.Contains(t.id)) list.Add(t);
            list.Sort((a, b) => FlightHours(here, a).CompareTo(FlightHours(here, b)));
            return list;
        }

        /// <summary>보낼 수 없는 까닭 (보낼 수 있으면 null)</summary>
        public static string Denial(PlayerState p)
        {
            var away = Away;
            if (away != null) return $"비둘기가 {away.displayName}에 가 있어요 (약 {Mathf.CeilToInt(HoursLeft)}시간 뒤)";
            if (p.money < Price) return $"{Price}냥이 필요해요";
            return null;
        }

        /// <summary>날린다. 성공하면 null, 아니면 까닭</summary>
        public static string Send(TownData here, TownData to)
        {
            var gm = GM; if (gm == null || to == null) return "보낼 곳이 없어요";
            string denial = Denial(gm.Player); if (denial != null) return denial;
            int index = gm.Db.towns.IndexOf(to); if (index < 0) return "보낼 곳이 없어요";
            if (!SavedEconomyChange.Try(gm, () =>
            {
                gm.Player.money -= Price;
                gm.SetMemo(TownKey, index + 1);
                gm.SetMemo(AtKey, gm.Clock.PlayHours + FlightHours(here, to));
            })) return SavedEconomyChange.Failure;
            if (inst == null) Boot();
            if (inst != null) inst.FlyOut();
            Sfx.Play("open", .7f);
            return null;
        }

        void Update()
        {
            AnimateBird();
            var gm = GM;
            if (gm == null || gm.IsTravelling || UIState.Blocking || PlayerController.Instance == null || MapRoot.Current == null) return;
            var to = Away;
            if (to == null) { if (gm.GetMemo(TownKey, 0f) > 0f) gm.SetMemo(TownKey, 0f); return; }
            if (gm.Clock.PlayHours < gm.GetMemo(AtKey, 0f)) return;
            Arrive(gm, to);
        }

        void Arrive(GameManager gm, TownData town)
        {
            gm.SetMemo(TownKey, 0f); gm.SetMemo(AtKey, 0f);
            var m = gm.GetMarket(town);
            ItemData high = null, low = null; int highPrice = 0, lowPrice = 0; float highScore = 0f, lowScore = 0f;
            if (m != null)
                foreach (var st in town.stock)
                {
                    var item = st.item;
                    if (item == null || item.questItem || item.basePrice <= 0) continue;
                    int sell = m.SellPrice(item);
                    if (sell > 0 && sell / item.basePrice > highScore) { high = item; highPrice = sell; highScore = sell / item.basePrice; }
                    if (!m.CanBuy(item) || ReputationPricing.BuyDenial(gm.Player, town, item) != null) continue;   // 못 사는 물건(평판 부족)은 싸다고 알려 주지 않는다
                    int buy = m.BuyPrice(item);
                    if (buy > 0 && item.basePrice / buy > lowScore) { low = item; lowPrice = buy; lowScore = item.basePrice / buy; }
                }
            if (low == high) low = null;
            var known = new List<ItemData>();
            var lines = new List<string>();
            if (high != null) { known.Add(high); lines.Add($"{Josa.Eul(high.displayName)} {highPrice}냥에 사 준대요"); }
            if (low != null) { known.Add(low); lines.Add($"{Josa.Eul(low.displayName)} {lowPrice}냥에 판대요"); }
            if (m != null && known.Count > 0) gm.Player.ledger.Observe(town, m, known, gm.Clock.day);   // 들은 두 값만 장부에
            string news = lines.Count > 0 ? string.Join(" · ", lines) : "별 소식이 없대요";
            Notify.Show($"비둘기가 돌아왔다! {town.displayName} 소식: {news}. 장부(L)에 적었다.", 7f);
            Sfx.Play("accept", .8f);
            FlyIn();
            gm.SaveNow();
        }

        // ---- 보이는 비둘기: 보낼 때 내 머리 위에서 날아오르고, 돌아올 때 오른쪽 위에서 내려앉는다 ----
        void EnsureBird()
        {
            if (bird != null) return;
            var go = new GameObject("전서구");
            go.transform.SetParent(transform, false);
            bird = go.AddComponent<SpriteRenderer>();
            bird.sortingOrder = 25;
            go.transform.localScale = new Vector3(2f, 2f, 1f);   // 8px 비둘기는 너무 작아 안 보였다 (12/06 화면 확인) → 두 배
            bird.enabled = false;
        }

        void FlyOut()
        {
            var pc = PlayerController.Instance; if (pc == null) return;
            EnsureBird(); flyT = 0f; flyingIn = false; flyFrom = pc.transform.position + new Vector3(0f, 1.2f, 0f);
        }

        void FlyIn()
        {
            if (PlayerController.Instance == null) return;
            EnsureBird(); flyT = 0f; flyingIn = true;
        }

        void AnimateBird()
        {
            if (bird == null || flyT < 0f) return;
            var pc = PlayerController.Instance;
            if (pc == null) { flyT = -1f; bird.enabled = false; return; }
            flyT += Time.deltaTime;
            const float Dur = 2.2f;
            float k = Mathf.Clamp01(flyT / Dur);
            bird.enabled = true;
            bird.sprite = VeniceUtil.Sprite(k < 1f ? ((int)(flyT * 10f) % 2 == 0 ? "pigeon_2" : "pigeon_1") : "pigeon_0");
            Vector3 head = pc.transform.position + new Vector3(0f, 1.2f, 0f);
            Vector3 sky = new Vector3(5f, 4f, 0f);
            if (flyingIn)
            {
                bird.flipX = true;
                bird.transform.position = Vector3.Lerp(head + sky, head, 1f - (1f - k) * (1f - k));
                bird.color = new Color(1f, 1f, 1f, Mathf.Clamp01(k * 3f) * Mathf.Clamp01((Dur + .8f - flyT) / .4f));
                if (flyT > Dur + .8f) { flyT = -1f; bird.enabled = false; }
            }
            else
            {
                bird.flipX = false;
                bird.transform.position = Vector3.Lerp(flyFrom, flyFrom + sky, k * k);
                bird.color = new Color(1f, 1f, 1f, Mathf.Clamp01((1f - k) * 2.5f));
                if (k >= 1f) { flyT = -1f; bird.enabled = false; }
            }
        }
    }
}
