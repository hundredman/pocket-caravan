using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using G = PocketCaravan.GoryeoPastimes;

namespace PocketCaravan
{
    /// <summary>
    /// 진주 캐기 (2026-12-06, 은샘: 문명별 놀이를 같은 수로). 12세기 이드리시가 바레인 바다의 진주잡이를 적었다.
    /// 다우 배에서 밧줄을 타고 내려가 바닥의 조개를 ←→로 찾아 Space로 떼어 바구니에 담고, ↑로 밧줄을 당겨 올라온다.
    /// 숨이 다하면 동료가 끌어 올린다(담은 조개는 그대로). 배 위에서 조개를 열어야 진주가 있는지 안다(물속에서는 보이지 않는다). 45초.
    /// 보상은 잠수부 품삯(돈)으로만 준다. 진주를 물건으로 주면 장터에서 비싸게 팔려 교역보다 커지기 때문 (12/06 보상 기준).
    /// 무대는 고려 놀이 무대(GoryeoPastimes.Stage), 그림 Resources/Arabia/Pearl (Tools/ArtGen/arabia_pearl_art.py).
    /// 저장: 공용 메모 "arabia:pastime:pearl:day" · ":best" (아라비아 놀이와 같은 칸).
    /// </summary>
    public class ArabiaPearl : G.Stage
    {
        static readonly RegionMemo Memo = new RegionMemo("arabia:pastime:");
        public static bool DoneToday() => Memo.DoneToday("pearl:day");
        static int BestOf() => Mathf.RoundToInt(Memo.Get("pearl:best", 0f));

        public override string Id => "pearl";
        public override string DisplayName => "진주 잠수부";
        public override Kind Category => Kind.Person;
        public override string MapSprite => "";
        public override string Title => "진주 캐기";
        public override string Where => "제다 앞바다 · 다우 배";
        public override string Hint => "←→로 바닥을 다니며 조개 앞에서 Space를 세 번 눌러 떼어요. ↑로 밧줄을 당겨 올라가요. 숨을 잘 봐요. 45초.";
        protected override string KeyHint => "←→ · Space · ↑";
        protected override string Greeter => "진주 잠수부";
        protected override string Greeting => "오늘은 물이 맑아요. 같이 내려가 볼래요?\n조개는 배 위에서 열어 봐야 진주가 있는지 알아요.";
        protected override Sprite BgSprite(string bg) => Resources.Load<Sprite>("Arabia/Pearl/" + bg);
        static Sprite A(string n) => Resources.Load<Sprite>("Arabia/Pearl/" + n);

        const float Length = 45f, Breath = 9f, Surface = 44f, BoatX = 244f;   // 배 그림 (bg_sea의 다우, 화면 x 192~256)
        enum Phase { Down, Floor, Up, Deck }
        Phase phase; float px, py, breath, phaseT, pry; int target = -1, carry, oysters, pearls, bigs; bool face = true;
        readonly List<float> beds = new List<float>();
        readonly List<(float x, float y, float born)> bubbles = new List<(float, float, float)>();
        readonly List<int> opened = new List<int>();   // 배 위에서 연 조개 (0 빈 것, 1 진주, 2 큰 진주)
#pragma warning disable 0649
        bool autoForTest;
#pragma warning restore 0649
        float Bed => H - 20f;
        protected override string Status => $"남은 {Mathf.Max(0f, Length - Mathf.Max(0f, t - Ready)):0}초 · 조개 {oysters} · 진주 {pearls + bigs} · 최고 {BestOf()}";
        protected override void Begin()
        {
            Fresh(); beds.Clear(); bubbles.Clear(); opened.Clear();
            for (int i = 0; i < 7; i++) beds.Add(Spot());
            px = BoatX; py = Surface; breath = Breath; carry = oysters = pearls = bigs = 0; pry = 0f; target = -1;
            Go(Phase.Down);
        }
        float Spot() { float x; int n = 0; do x = UnityEngine.Random.Range(40f, W - 24f); while (n++ < 20 && beds.Exists(b => Mathf.Abs(b - x) < 22f)); return x; }
        void Go(Phase p) { phase = p; phaseT = 0f; }

        protected override void Tick(float dt)
        {
            if (!Playing) return;
            phaseT += dt;
            for (int i = bubbles.Count - 1; i >= 0; i--) if (Time.unscaledTime - bubbles[i].born > 1.6f) bubbles.RemoveAt(i);
            if (t - Ready >= Length && phase != Phase.Up) { if (phase == Phase.Floor || phase == Phase.Down) { Go(Phase.Up); } else { End(); return; } }
            switch (phase)
            {
                case Phase.Down:
                    py = Mathf.Lerp(Surface, Bed, phaseT / 1.1f);
                    if (phaseT >= 1.1f) { py = Bed; Go(Phase.Floor); Burst(px, Bed, 6, new Color32(214, 196, 150, 255), 40f, 20f); }
                    break;
                case Phase.Floor:
                    breath -= dt;
                    if (UnityEngine.Random.value < dt * 2f) bubbles.Add((px + (face ? 4 : -4), py - 44, Time.unscaledTime));
                    float mv = autoForTest ? AutoMove() : InputReader.MoveVector().x;
                    if (Mathf.Abs(mv) > .1f) { face = mv > 0; px = Mathf.Clamp(px + mv * 80f * dt, 24f, W - 16f); pry = 0f; }
                    target = Nearest();
                    bool space = autoForTest ? target >= 0 && UnityEngine.Random.value < dt * 9f : InputReader.InteractPressed();
                    if (space && target >= 0)
                    {
                        pry += 1f; Shake(.25f); Sfx.Play("step", .3f);
                        Burst(beds[target], Bed - 4, 3, new Color32(214, 196, 150, 255), 30f, 20f);
                        if (pry >= 3f) { carry++; oysters++; beds.RemoveAt(target); pry = 0f; target = -1; Pop("+조개", new Vector2(px, Mathf.Max(40f, py - 56)), CuteUI.Up); Sfx.Play("coin", .35f); }
                    }
                    bool up = autoForTest ? (carry >= 3 || breath < 2.5f || beds.Count == 0) : InputReader.MovePressed().y > 0;
                    if (up) { Go(Phase.Up); Sfx.Play("open", .3f); }
                    else if (breath <= 0f) { Go(Phase.Up); Pop("숨이 차다! 끌어 올린다", new Vector2(px, Mathf.Max(40f, py - 60)), CuteUI.Down); }
                    break;
                case Phase.Up:
                    float k = Mathf.Clamp01(phaseT / 1.0f);
                    py = Mathf.Lerp(Bed, Surface, k); px = Mathf.Lerp(px, BoatX, k * .2f);
                    if (k >= 1f) { py = Surface; px = BoatX; Go(Phase.Deck); OpenBasket(); }
                    break;
                case Phase.Deck:
                    if (phaseT >= 1.4f)
                    {
                        while (beds.Count < 5) beds.Add(Spot());
                        breath = Breath; opened.Clear();
                        if (t - Ready >= Length) { End(); return; }
                        Go(Phase.Down);
                    }
                    break;
            }
        }
        float AutoMove()
        {
            if (beds.Count == 0) return 0f;
            float best = beds[0]; foreach (var b in beds) if (Mathf.Abs(b - px) < Mathf.Abs(best - px)) best = b;
            return Mathf.Abs(best - px) < 6f ? 0f : Mathf.Sign(best - px);
        }
        int Nearest()
        {
            int idx = -1; float d = 12f;
            for (int i = 0; i < beds.Count; i++) { float dd = Mathf.Abs(beds[i] - px); if (dd < d) { d = dd; idx = i; } }
            return idx;
        }
        /// <summary>배 위에서 조개를 연다: 대부분 비었고, 가끔 진주</summary>
        void OpenBasket()
        {
            for (int i = 0; i < carry; i++)
            {
                float r = UnityEngine.Random.value;
                int kind = r < .1f ? 2 : r < .38f ? 1 : 0;
                opened.Add(kind);
                if (kind == 2) { bigs++; Cheer(1.2f); Confetti(BoatX, Surface - 10); }
                else if (kind == 1) { pearls++; Cheer(.6f); }
            }
            if (carry > 0)
            {
                int got = 0; foreach (var o in opened) if (o > 0) got++;
                Pop(got > 0 ? $"진주 {got}알!" : "빈 조개뿐…", new Vector2(BoatX - 30, 40), got > 0 ? CuteUI.Up : CuteUI.Text);
                Sfx.Play(got > 0 ? "success" : "step", .5f);
            }
            carry = 0;
        }
        void End()
        {
            int score = pearls + bigs * 3;
            bool rec = pearls + bigs > BestOf(); if (rec) Memo.Set("pearl:best", pearls + bigs);   // 기록은 화면에 보이는 진주 알 수로
            grade = score >= 8 ? 3 : score >= 4 ? 2 : oysters >= 3 ? 1 : 0;
            Finale(W / 2f, 40f);
            int coins = Mathf.Min(30, oysters * 2 + pearls * 3 + bigs * 6);
            if (oysters >= 2 && !DoneToday()) { GameManager.I.Player.money += coins; Memo.MarkToday("pearl:day"); result = $"조개 {oysters}개, 진주 {pearls + bigs}알! 배 주인이 품삯 {coins}냥을 줬다."; Sfx.Play("levelup", .6f); }
            else if (oysters >= 2) result = $"조개 {oysters}개, 진주 {pearls + bigs}알! (오늘 품삯은 이미 받았다)";
            else result = $"조개 {oysters}개… 숨이 남아 있을 때 더 찾아보자.";
            if (rec) result += " 최고 기록!";
        }

        static readonly Color32 Rope = new Color32(214, 190, 140, 255), Bubble = new Color32(200, 240, 244, 255);
        protected override void Draw(Rect r)
        {
            Backdrop(r, "bg_sea");
            // 배 위 동료 (밧줄을 잡고 있다)
            G.Put(A("diver_r0"), BoatX - 30f, Surface + 2f, 2f, false);
            // 조개 (물속에서는 진주가 보이지 않는다)
            for (int i = 0; i < beds.Count; i++)
            {
                float jig = i == target && pry > 0f ? Mathf.Round(Mathf.Sin(Time.unscaledTime * 50f) * 1f) : 0f;
                G.Put(A("oyster"), beds[i] + jig, Bed + 2f, 2f, false);
            }
            // 밧줄 (배 → 잠수부 손)
            var hand = new Vector2(px + (face ? 6f : -6f), py - 26f);
            int n = 16;
            for (int k = 0; k <= n; k++) { var p = Vector2.Lerp(new Vector2(BoatX + 4f, Surface - 4f), hand, k / (float)n); p.y += Mathf.Sin(k / (float)n * Mathf.PI) * 6f; G.F(p.x, p.y, 2, 2, Rope); }
            // 잠수부 (나)
            bool swim = phase == Phase.Floor && Mathf.Abs(InputReader.MoveVector().x) > .1f || autoForTest && phase == Phase.Floor;
            Me(px, py, swim && G.Blink(0), !face);
            if (carry > 0) G.Put(A("basket"), px + (face ? -10f : 10f), py - 12f, 2f, false);
            foreach (var b in bubbles) { float a = Time.unscaledTime - b.born; float y = b.y - a * 40f; if (y > Surface + 2) G.F(b.x + Mathf.Sin(a * 6f) * 2f, y, 3, 3, Bubble); }
            // 배 위에서 연 조개
            if (phase == Phase.Deck)
                for (int i = 0; i < opened.Count; i++)
                {
                    // 배 앞 물 위에 띄운 판자 위에 나란히 (겹치지 않게 24칸씩). 12/06 녹화 점검: 배 위에 겹쳐 그리니 회색 덩어리로 보였다
                    float x0 = BoatX - 30f - (opened.Count - 1) * 12f;
                    if (i == 0) { G.F(x0 - 16f, Surface + 14f, (opened.Count - 1) * 24f + 32f, 5f, new Color32(150, 108, 70, 255)); G.F(x0 - 16f, Surface + 14f, (opened.Count - 1) * 24f + 32f, 1f, new Color32(196, 150, 100, 255)); }
                    float ox = x0 + i * 24f, oy = Surface + 14f;
                    G.Put(A("oyster_open"), ox, oy, 2f, false);
                    if (opened[i] > 0) G.Put(A("pearl"), ox, oy - 6f, opened[i] == 2 ? 3f : 2f, false);
                }
            // 숨 막대 (물속에서만)
            if (phase == Phase.Floor || phase == Phase.Down)
            {
                float bh = 60f, f = Mathf.Clamp01(breath / Breath);
                G.F(10, H - 30 - bh, 10, bh, new Color32(30, 56, 80, 255));
                G.F(11, H - 30 - bh * f, 8, bh * f, f < .3f ? new Color32(214, 84, 72, 255) : Bubble);
                CuteUI.LabelCenter(15, H - 26, "숨", CuteUI.Text, true, true);
            }
            Overlay();
        }

        // ---------------- 자리 ----------------
        static readonly (string map, Vector2Int at)[] Places = { ("arabia_jeddah", new Vector2Int(43, 10)) };

        class Runner : MonoBehaviour
        {
            void OnEnable() { SceneManager.sceneLoaded += OnLoaded; }
            void OnDisable() { SceneManager.sceneLoaded -= OnLoaded; }
            void OnLoaded(Scene s, LoadSceneMode m) => StartCoroutine(PlaceLater());
            System.Collections.IEnumerator PlaceLater()
            {
                yield return null;
                var mr = MapRoot.Current;
                if (mr == null || GameManager.I == null) yield break;
                foreach (var p in Places)
                {
                    if (p.map != mr.mapId) continue;
                    Vector3? pos = null;
                    for (int rad = 0; rad <= 6 && pos == null; rad++)
                        for (int dx = -rad; dx <= rad && pos == null; dx++)
                            for (int dy = -rad; dy <= rad && pos == null; dy++)
                            {
                                if (Mathf.Max(Mathf.Abs(dx), Mathf.Abs(dy)) != rad) continue;
                                var c = new Vector3Int(p.at.x + dx, p.at.y + dy, 0);
                                if (mr.IsWalkable(c) && Interactable.At(c) == null) pos = mr.CellCenter(c);
                            }
                    if (pos == null) { Debug.LogWarning($"[아라비아 놀이] {p.map}: 자리가 없다"); continue; }
                    var go = new GameObject("진주 캐기");
                    go.transform.SetParent(mr.transform, true);
                    go.transform.position = pos.Value;
                    var game = go.AddComponent<ArabiaPearl>();
                    game.blocksMovement = true;
                    var sp = A("diver_d0");
                    if (sp == null) continue;
                    var pic = new GameObject("그림"); pic.transform.SetParent(go.transform, false);
                    pic.transform.localPosition = new Vector2(0f, sp.bounds.extents.y - .4f);
                    var sr = pic.AddComponent<SpriteRenderer>(); sr.sprite = sp; sr.sortingOrder = 10;
                }
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            ActivityHints.Rules[typeof(ArabiaPearl)] = _ => ("진주 캐기", DoneToday());
            if (FindFirstObjectByType<Runner>() != null) return;
            var go = new GameObject("ArabiaPearl");
            DontDestroyOnLoad(go);
            go.AddComponent<Runner>();
        }
    }
}
