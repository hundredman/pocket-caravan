using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using G = PocketCaravan.GoryeoPastimes;

namespace PocketCaravan
{
    /// <summary>
    /// 돌 들기 (2026-12-06, 은샘: 문명별 놀이를 같은 수로). 그레티르 사가 16장 등 사가에 힘자랑으로 무거운 돌을 드는 이야기가 나온다.
    /// 농가 마당의 들돌 셋(작은 돌 → 큰 돌)을 차례로 든다. Space를 빠르게 눌러 허리 높이로 안아 올리고,
    /// 돌이 기우는 쪽 반대로 ←→를 눌러 3초 버티면 돌담에 올린다. 기우는 쪽은 돌과 몸이 쏠리는 모습으로만 보인다.
    /// 놓치면 같은 돌을 다시. 45초. 무대는 고려 놀이 무대(GoryeoPastimes.Stage), 그림 Resources/North/Pastimes (Tools/ArtGen/north_stone_art.py).
    /// 저장: 공용 메모 "north:pastime:stones:day" · ":best". 보상은 하루 한 번 소액.
    /// </summary>
    public class NorthStoneLift : G.Stage
    {
        static readonly RegionMemo Memo = new RegionMemo("north:pastime:");
        public static bool DoneToday() => Memo.DoneToday("stones:day");
        static int BestOf() => Mathf.RoundToInt(Memo.Get("stones:best", 0f));

        public override string Id => "stones";
        public override string DisplayName => "농가 일꾼";
        public override Kind Category => Kind.Person;
        public override string MapSprite => "";
        public override string Title => "돌 들기";
        public override string Where => "농가 마당 · 들돌";
        public override string Hint => "Space(또는 ↑) 연타로 힘 막대를 채워 돌을 들고, 발밑 저울 눈금이 빨간 끝에 닿지 않게 ←→로 3초 버텨요. 돌 셋.";
        protected override string Greeter => "농가 일꾼";
        protected override string KeyHint => "Space 들기 · ←→ 균형";
        protected override string Greeting => "그레티르는 장정 넷도 못 드는 돌을 들었대요.\n우리 마당 들돌도 들어 볼래요? 작은 것부터요.";
        protected override Sprite BgSprite(string bg) => Resources.Load<Sprite>("North/Pastimes/" + bg);

        const float Length = 45f, HoldTime = 3f;
        static readonly string[] Names = { "작은 들돌", "장정 들돌", "그레티르 돌" };
        // 12/06 녹화 점검: 큰 돌은 1초에 8번쯤 눌러야 올라간다 (6번이면 겨우, 작은 돌은 누구나)
        static readonly float[] Gain = { .1f, .1f, .1f }, Slip = { .3f, .45f, .55f }, Wobble = { 1.1f, 1.5f, 1.9f };
        const float StoneScale = 1.5f, Rise = 7f;   // 창에서 돌 크기, 허리까지 안아 올리는 높이 (얼굴을 가리지 않게)
        enum Phase { Lift, Hold, Place, Drop }
        Phase ph; float phT, lift, tilt, tiltV, holdT, strain; int stone, placed;
#pragma warning disable 0649
        bool autoForTest;
#pragma warning restore 0649
        float autoNext;
        protected override string Status => $"남은 {Mathf.Max(0f, Length - Mathf.Max(0f, t - Ready)):0}초 · {(stone < 3 ? Names[stone] : "다 들었다")} · 올린 돌 {placed} · 최고 {BestOf()}";
        protected override void Begin() { Fresh(); stone = placed = 0; Go(Phase.Lift); }
        void Go(Phase p) { ph = p; phT = 0f; if (p == Phase.Lift) { lift = 0f; tilt = tiltV = holdT = 0f; } }

        protected override void Tick(float dt)
        {
            strain = Mathf.Max(0f, strain - dt * 4f);
            if (!Playing) return;
            phT += dt;
            if (t - Ready >= Length && ph != Phase.Place) { End(); return; }
            switch (ph)
            {
                case Phase.Lift:
                    {
                        bool press = autoForTest ? Time.unscaledTime >= autoNext : InputReader.InteractPressed() || InputReader.MovePressed().y > 0;   // ↑로 들어도 된다
                        if (autoForTest && press) autoNext = Time.unscaledTime + UnityEngine.Random.Range(.07f, .11f);
                        if (press) { lift += Gain[stone]; strain = 1f; if (UnityEngine.Random.value < .3f) Sfx.Play("step", .2f); }
                        lift = Mathf.Max(0f, lift - Slip[stone] * dt * (lift > 0f ? 1f : 0f));
                        if (lift >= 1f) { lift = 1f; Go(Phase.Hold); tiltV = (UnityEngine.Random.value < .5f ? -1f : 1f) * .4f; Sfx.Play("bump", .4f); Pop("들었다! 버텨!", new Vector2(W / 2f, 30), CuteUI.Up); }
                        break;
                    }
                case Phase.Hold:
                    {
                        // 돌이 저절로 기운다(점점 세게). ←→로 반대쪽에 힘을 준다
                        float push = autoForTest ? (Mathf.Abs(tilt) > .12f ? -Mathf.Sign(tilt) : 0f) : InputReader.MoveVector().x;
                        tiltV += (UnityEngine.Random.Range(-1f, 1f) * Wobble[stone] + tilt * 1.6f) * dt;
                        tiltV += push * 2.6f * dt;
                        tiltV *= 1f - 1.2f * dt;
                        tilt += tiltV * dt;
                        holdT += dt;
                        if (Mathf.Abs(tilt) >= 1f) { Go(Phase.Drop); Shake(1f); Sfx.Play("drop", .6f); Burst(StoneX, Feet - 2f, 10, new Color32(214, 220, 228, 255), 70f, 40f); Pop("쿵! 놓쳤다", new Vector2(W / 2f, 30), CuteUI.Down); break; }
                        if (holdT >= HoldTime) { Go(Phase.Place); placed++; Cheer(1.2f); Confetti(W / 2f, 40f); Sfx.Play("success", .55f); Pop($"{Names[stone]}을 돌담에!", new Vector2(W / 2f, 30), CuteUI.Up); }
                        break;
                    }
                case Phase.Drop:
                    if (phT >= 1f) Go(Phase.Lift);
                    break;
                case Phase.Place:
                    if (phT >= 1.3f) { stone++; if (stone >= 3) End(); else Go(Phase.Lift); }
                    break;
            }
        }
        void End()
        {
            if (finished) return;
            int best = BestOf(); bool rec = placed > best; if (rec) Memo.Set("stones:best", placed);
            grade = placed;
            Finale(W / 2f, 40f);
            int coins = placed >= 3 ? 25 : placed == 2 ? 16 : placed == 1 ? 8 : 0;
            if (coins > 0 && !DoneToday()) { GameManager.I.Player.money += coins; Memo.MarkToday("stones:day"); result = $"들돌 {placed}개를 돌담에 올렸다! 일꾼들이 {coins}냥을 모아 줬다."; Sfx.Play("levelup", .6f); }
            else if (coins > 0) result = $"들돌 {placed}개를 돌담에 올렸다! (오늘 몫은 이미 받았다)";
            else result = "돌이 꿈쩍도 안 한다… Space를 더 빠르게!";
            if (placed >= 3) result += " 그레티르 못지않다!";
            if (rec) result += " 최고 기록!";
        }

        float MeX => W / 2f - 4f;
        float StoneX => MeX + (ph == Phase.Hold ? tilt * 14f : 0f);
        static Sprite[] people;
        static Sprite P(int i)
        {
            if (people == null)
            {
                string[] n = { "listener0_d0", "listener1_d0", "listener2_d0", "bard_d0", "listener0_d1", "listener1_d1", "listener2_d1", "bard_d1" };
                people = new Sprite[n.Length];
                for (int k = 0; k < n.Length; k++) people[k] = NorthUtil.Load(n[k], new Vector2(.5f, 0f));   // 북유럽 사람 그림은 Texture라 한 번만 Sprite로
            }
            return people[i];
        }
        static readonly Dictionary<string, Sprite> art = new Dictionary<string, Sprite>();
        static Sprite A(string n) { if (!art.TryGetValue(n, out var s) || s == null) art[n] = s = Resources.Load<Sprite>("North/Pastimes/" + n); return s; }

        protected override void Draw(Rect r)
        {
            Backdrop(r, "bg_stones");
            // 구경꾼 (뒤쪽) 넷
            float[] fx = { 70f, 104f, 250f, 284f };
            for (int i = 0; i < 4; i++)
            {
                bool hop = Cheering && G.Blink(i);
                G.Shadow(fx[i], Back - 2f, 20f, 46);
                G.Put(P(hop ? i + 4 : i), fx[i], Back - (hop ? 4f : 0f), 2f, i >= 2);
            }
            // 아직 안 든 돌들 (오른쪽 땅) · 돌담에 올린 돌 (오른쪽 뒤)
            for (int k = stone + 1; k < 3; k++) G.Put(A("stone_" + k), W / 2f + 50f + (k - stone) * 38f, Feet, StoneScale, false);
            for (int k = 0; k < placed; k++) G.Put(A("stone_" + k), 280f + k * 22f, 62f - k * 2f, 1f, false);
            // 나 (앞모습). 힘줄 때 살짝 눌린다
            var pc = PlayerController.Instance;
            var fr = pc != null && pc.anim != null ? pc.anim.frames : null;
            var front = fr != null && fr.Length >= 16 ? fr[ph == Phase.Hold && G.Blink(0) ? 1 : 0] : null;
            float lean = ph == Phase.Hold ? tilt * 4f : 0f;
            G.Shadow(MeX, Feet - 2f, 26f);
            if (front != null) G.Put(front, MeX + lean, Feet, 2f, false, 1f + strain * .04f, 1f - strain * .04f);
            // 들돌: 땅(무릎 앞) → 허리 높이 (안아 든다)
            if (stone < 3 && ph != Phase.Place)
            {
                float h = ph == Phase.Drop ? Mathf.Max(0f, 1f - phT * 4f) * Rise : Mathf.SmoothStep(0f, 1f, lift) * Rise;
                float sx = ph == Phase.Drop ? MeX + Mathf.Sign(tilt) * 22f : StoneX;
                float shake = ph == Phase.Hold && Mathf.Abs(tilt) > .6f ? Mathf.Round(Mathf.Sin(Time.unscaledTime * 40f)) : 0f;
                G.Put(A("stone_" + stone), sx + shake, Feet + 2f - h, StoneScale, false);
            }
            else if (ph == Phase.Place && stone < 3)
            {
                // 돌담으로 굴려 올린다
                float k = Mathf.Clamp01(phT / 1f);
                var from = new Vector2(MeX, Feet + 2f - Rise); var to = new Vector2(280f + (placed - 1) * 22f, 62f - (placed - 1) * 2f);
                var p = Vector2.Lerp(from, to, k); p.y -= Mathf.Sin(k * Mathf.PI) * 20f;
                G.Put(A("stone_" + stone), p.x, p.y, Mathf.Lerp(StoneScale, 1f, k), false);
            }
            Meters();
            Overlay();
        }

        /// <summary>12/06 점검: 얼마나 들었는지, 얼마나 기울었는지, 몇 초 버텼는지가 그림으로 안 보여서 막대로 보여 준다</summary>
        void Meters()
        {
            if (stone >= 3 || finished) return;
            var frame = new Color32(92, 70, 58, 255); var bg = new Color32(236, 230, 220, 255);
            if (ph == Phase.Lift)
            {   // 힘 막대 (내 오른쪽, 아래에서 위로 찬다)
                float bx = MeX + 26f, top = Feet - 44f, hgt = 40f;
                G.F(bx - 1f, top - 1f, 8f, hgt + 2f, frame); G.F(bx, top, 6f, hgt, bg);
                float f = Mathf.Clamp01(lift) * hgt;
                G.F(bx, top + hgt - f, 6f, f, new Color32(246, 176, 72, 255));
                G.F(bx - 3f, top - 1f, 12f, 2f, frame);   // 꼭대기 = 다 들었다
            }
            else if (ph == Phase.Hold)
            {   // 발밑 저울: 가운데 초록, 양 끝 빨강. 눈금이 빨간 끝에 닿으면 놓친다
                float cx = MeX, y = Feet + 4f, half = 34f;
                G.F(cx - half - 1f, y - 1f, half * 2f + 2f, 7f, frame);
                G.F(cx - half, y, half * 2f, 5f, new Color32(150, 200, 130, 255));
                G.F(cx - half, y, 9f, 5f, new Color32(214, 84, 72, 255)); G.F(cx + half - 9f, y, 9f, 5f, new Color32(214, 84, 72, 255));
                float mx = cx + Mathf.Clamp(tilt, -1f, 1f) * (half - 2f);
                G.F(mx - 1f, y - 3f, 3f, 11f, G.Ink);
                // 버틴 시간: 세 칸이 차례로 찬다
                for (int i = 0; i < 3; i++)
                {
                    float px = cx - 13f + i * 10f, py = Feet - 58f;
                    float k = Mathf.Clamp01(holdT / HoldTime * 3f - i);
                    G.F(px - 1f, py - 1f, 8f, 8f, frame); G.F(px, py, 6f, 6f, bg);
                    if (k > 0f) G.F(px, py + 6f - 6f * k, 6f, 6f * k, new Color32(246, 196, 72, 255));
                }
            }
        }

        // ---------------- 자리 ----------------
        static readonly (string map, Vector2Int at)[] Places = { ("north_herd", new Vector2Int(27, 52)) };   // 헛간 앞 마당, 건초 더미와 썰매 사이 (화면 보고 고름)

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
                    if (pos == null) { Debug.LogWarning($"[북유럽 놀이] {p.map}: 자리가 없다"); continue; }
                    var go = new GameObject("돌 들기");
                    go.transform.SetParent(mr.transform, true);
                    go.transform.position = pos.Value;
                    var game = go.AddComponent<NorthStoneLift>();
                    game.blocksMovement = true;
                    var sp = NorthUtil.Load("listener1_d0", new Vector2(.5f, .5f));
                    if (sp == null) continue;
                    var pic = new GameObject("그림"); pic.transform.SetParent(go.transform, false);
                    pic.transform.localPosition = new Vector2(0f, sp.bounds.extents.y - .4f);
                    var sr = pic.AddComponent<SpriteRenderer>(); sr.sprite = sp; sr.sortingOrder = 10;
                    // 발치에 들돌 하나 (무엇을 하는 사람인지 보이게)
                    var st = Resources.Load<Sprite>("North/Pastimes/stone_1");
                    if (st != null)
                    {
                        var s2 = new GameObject("들돌"); s2.transform.SetParent(go.transform, false);
                        s2.transform.localPosition = new Vector2(.7f, -.3f);
                        var r2 = s2.AddComponent<SpriteRenderer>(); r2.sprite = st; r2.sortingOrder = 9;
                    }
                }
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            ActivityHints.Rules[typeof(NorthStoneLift)] = _ => ("돌 들기", DoneToday());
            if (FindFirstObjectByType<Runner>() != null) return;
            var go = new GameObject("NorthStoneLift");
            DontDestroyOnLoad(go);
            go.AddComponent<Runner>();
        }
    }
}
