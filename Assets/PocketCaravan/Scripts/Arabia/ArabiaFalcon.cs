using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using G = PocketCaravan.GoryeoPastimes;

namespace PocketCaravan
{
    /// <summary>
    /// 매 부르기 (2026-12-06, 은샘: 문명별 놀이를 같은 수로). 아바스 시대 바그다드에서 매사냥이 성했고 북유럽 흰매까지 사들였다.
    /// 사냥감을 해치지 않게, 매사냥꾼이 매를 길들이는 "미끼 훈련"으로 만든다: 줄 끝 깃털 미끼를 돌리면 하늘을 돌던 매가 내리꽂는다.
    /// 매가 미끼에 닿기 직전에 Space로 미끼를 휙 당겨 올리면 매가 스쳐 지나가 다시 오른다(한 번). 아슬아슬할수록 한 번 더.
    /// 너무 일찍 당기면 매가 흥미를 잃고 그냥 오르고, 늦으면 매가 미끼를 낚아채 내려앉아 고기 한 점을 먹는다(시간만 간다). 45초.
    /// 당길 때는 화면에 표시하지 않는다(매가 다가오는 모습만 보고 맞춘다).
    /// 그림 Resources/Arabia/Falcon (Tools/ArtGen/arabia_falcon_art.py). 매 부리는 노인에게 말을 걸어 시작한다.
    /// 저장: 공용 메모 "arabia:pastime:falcon:day" · ":best". 보상은 하루 한 번 소액.
    /// </summary>
    public class ArabiaFalcon : G.Stage
    {
        static readonly RegionMemo Memo = new RegionMemo("arabia:pastime:");
        public static bool DoneToday() => Memo.DoneToday("falcon:day");
        static int BestOf() => Mathf.RoundToInt(Memo.Get("falcon:best", 0f));

        public override string Id => "falcon";
        public override string DisplayName => "매 부리는 노인";
        public override Kind Category => Kind.Person;
        public override string MapSprite => "";
        public override string Title => "매 부르기";
        public override string Where => "사막 언저리 · 미끼 훈련";
        public override string Hint => "매가 내리꽂을 때 미끼 둘레 큰 원 안에 들어오면 Space로 미끼를 당겨요. 빨간 작은 원 안이면 2점, 미끼에 닿으면 매가 낚아채요. 45초.";
        protected override string Greeter => "매 부리는 노인";
        protected override string Greeting => "이 녀석이 내 매 '바르크'라오. 미끼를 돌려 볼 텐가?\n닿기 직전에 휙 당겨야 해. 너무 이르면 시시해하고, 늦으면 낚아채 버리지.";
        protected override Sprite BgSprite(string bg) => A(bg);
        static readonly Dictionary<string, Sprite> art = new Dictionary<string, Sprite>();
        static Sprite A(string n) { if (!art.TryGetValue(n, out var s) || s == null) art[n] = s = Resources.Load<Sprite>("Arabia/Falcon/" + n); return s; }

        const float Length = 45f, PassFar = 46f, Close = 22f, Grab = 8f;
        enum Phase { Circle, Stoop, Pass, Feed }
        Phase ph; float phT, dur, ang, lureAng, yank; int score, passes, closes, grabs, earlies;
        Vector2 from, pos, vel;
#pragma warning disable 0649
        bool autoForTest;
#pragma warning restore 0649
        protected override string Status => $"남은 {Mathf.Max(0f, Length - Mathf.Max(0f, t - Ready)):0}초 · 스친 횟수 {score} · 최고 {BestOf()}";
        protected override void Begin()
        {
            Fresh(); score = passes = closes = grabs = earlies = 0; ang = 2.4f; lureAng = 0f; yank = 0f;
            pos = CirclePos(ang); Go(Phase.Circle);
        }
        void Go(Phase p)
        {
            ph = p; phT = 0f;
            if (p == Phase.Circle) dur = Random.Range(1.1f, 2.2f);
            if (p == Phase.Stoop) { from = pos; dur = Random.Range(1.1f, 1.6f); }
        }

        float MeX => 76f;
        Vector2 Hand => new Vector2(MeX + 10f, Feet - 26f);
        /// <summary>줄 끝 미끼: 손 앞에서 세로로 빙빙 돈다. 당긴 뒤 잠깐은 손에 있다</summary>
        Vector2 Lure => yank > 0f ? Hand + new Vector2(4f, -6f) : Hand + new Vector2(26f, 4f) + new Vector2(Mathf.Cos(lureAng), Mathf.Sin(lureAng)) * 13f;
        Vector2 CirclePos(float a) => new Vector2(220f + Mathf.Cos(a) * 92f, 30f + Mathf.Sin(a) * 14f);

        protected override void Tick(float dt)
        {
            lureAng += dt * 5.5f; yank = Mathf.Max(0f, yank - dt);
            if (!Playing) { pos = CirclePos(ang); return; }
            phT += dt;
            bool timeUp = t - Ready >= Length;
            bool press = autoForTest ? ph == Phase.Stoop && (pos - Lure).magnitude < 30f : InputReader.InteractPressed();
            switch (ph)
            {
                case Phase.Circle:
                    {
                        ang += dt * 1.7f;
                        var np = CirclePos(ang); vel = (np - pos) / Mathf.Max(dt, .0001f); pos = np;
                        if (press && yank <= 0f) { yank = .5f; Sfx.Play("step", .25f); }   // 매가 높을 땐 그냥 미끼만 올라간다
                        if (timeUp) { End(); return; }
                        if (phT >= dur && yank <= 0f) { Go(Phase.Stoop); Sfx.Play("open", .3f); }
                        break;
                    }
                case Phase.Stoop:
                    {
                        float u = Mathf.Clamp01(phT / dur);
                        var target = Lure;
                        var np = from + (target - from) * Mathf.Pow(u, 1.3f);   // 갈수록 빨라지는 내리꽂기 (끝에서 살짝 늦춘다)
                        vel = (np - pos) / Mathf.Max(dt, .0001f); pos = np;
                        float d = (pos - target).magnitude;
                        if (press)
                        {
                            yank = .6f; Sfx.Play("step", .35f);
                            if (d > PassFar) { earlies++; Pop("너무 일렀다", pos + new Vector2(0f, -14f), CuteUI.Down); vel = new Vector2(vel.x * .4f, -160f); Go(Phase.Pass); }
                            else
                            {
                                int gain = d <= Close ? 2 : 1; score += gain; passes++; if (gain == 2) closes++;
                                Pop(gain == 2 ? "아슬아슬!" : "휙!", pos + new Vector2(0f, -16f), CuteUI.Up);
                                Burst(pos.x, pos.y, 5, new Color32(236, 236, 240, 255), 50f, 30f, 2f);
                                Cheer(gain == 2 ? 1.2f : .7f); Sfx.Play(gain == 2 ? "success" : "coin", .45f);
                                Go(Phase.Pass);
                            }
                            break;
                        }
                        if (d <= Grab || u >= 1f)
                        {
                            grabs++; Shake(.3f); Sfx.Play("bump", .4f);
                            Pop("낚아챘다!", pos + new Vector2(0f, -16f), CuteUI.Down);
                            Go(Phase.Feed);
                        }
                        break;
                    }
                case Phase.Pass:
                    {
                        // 스쳐 지나가 다시 하늘로 (지나가던 쪽으로 휘어 오른다)
                        vel += new Vector2(0f, -420f) * dt; vel.x = Mathf.MoveTowards(vel.x, Mathf.Sign(vel.x == 0f ? 1f : vel.x) * 150f, 300f * dt);
                        pos += vel * dt;
                        if (phT >= .9f || pos.y < 28f)
                        {
                            ang = Mathf.Atan2((pos.y - 30f) / 14f, (pos.x - 220f) / 92f);
                            if (timeUp) { End(); return; }
                            Go(Phase.Circle);
                        }
                        break;
                    }
                case Phase.Feed:
                    // 미끼를 물고 내려앉아 고기 한 점. 노인이 다시 날려 보낸다
                    pos = new Vector2(Hand.x + 30f, Feet - 2f);
                    if (phT >= 2.2f) { if (timeUp) { End(); return; } vel = new Vector2(120f, -200f); Go(Phase.Pass); }
                    break;
            }
        }
        void End()
        {
            if (finished) return;
            bool rec = score > BestOf(); if (rec) Memo.Set("falcon:best", score);
            grade = score >= 12 ? 3 : score >= 7 ? 2 : score >= 3 ? 1 : 0;
            Finale(W / 2f, 40f);
            int coins = score >= 3 ? Mathf.Min(25, score * 2) : 0;
            if (coins > 0 && !DoneToday()) { GameManager.I.Player.money += coins; Memo.MarkToday("falcon:day"); result = $"매가 {passes}번 스쳐 갔다! 노인이 훈련 삯 {coins}냥을 줬다."; Sfx.Play("levelup", .6f); }
            else if (coins > 0) result = $"매가 {passes}번 스쳐 갔다! (오늘 삯은 이미 받았다)";
            else result = "매가 다가오는 걸 끝까지 보고, 닿기 직전에 당겨 보자.";
            if (closes >= 3) result += " 바르크가 마음에 들어 한다!";
            if (rec) result += " 최고 기록!";
        }

        protected override void Draw(Rect r)
        {
            Backdrop(r, "bg_falcon");
            // 뒤쪽 구경하는 아이 둘, 오른쪽 매 부리는 노인
            G.Shadow(222f, Back - 2f, 20f, 46); G.Put(A("boy_d0"), 222f, Back - (Cheering && G.Blink(0) ? 4f : 0f), 2f, false);
            G.Shadow(248f, Back - 2f, 20f, 46); G.Put(A("girl_d0"), 248f, Back - (Cheering && G.Blink(1) ? 4f : 0f), 2f, false);
            G.Shadow(300f, Feet - 2f, 22f); G.Put(A("elder_d0"), 300f, Feet, 2f, false);
            // 나와 미끼 줄
            Me(MeX, Feet, false, false);
            var lp = Lure;
            int n = 14;
            for (int i = 0; i <= n; i++) { var p = Vector2.Lerp(Hand, lp, i / (float)n); G.F(p.x, p.y, 1f, 1f, new Color32(120, 84, 60, 255)); }
            // 12/06 점검: 언제 당겨야 하는지 기준이 안 보여서, 매가 내리꽂는 동안 미끼 둘레에 두 원을 그린다
            // 갈색 점선 원 = 여기 들어오면 당겨도 된다, 빨간 원 = 아슬아슬(2점). 매가 미끼에 닿으면 낚아챈다
            if (ph == Phase.Stoop && Playing)
            {
                Ring(lp, PassFar, new Color32(120, 84, 60, 210), 36);   // 모래 위에서도 보이게 진한 갈색
                Ring(lp, Close, new Color32(214, 84, 72, 255), 22);    // 아슬아슬 = 빨강
            }
            // 매
            var fs = FalconSprite(out bool flip);
            if (ph == Phase.Feed)
            {
                G.Put(A("lure"), pos.x + 6f, Feet + 2f, 2f, false);
                G.Put(A("falcon_perch"), pos.x, Feet, 2f, false);
            }
            else
            {
                G.Put(A("lure"), lp.x, lp.y + 6f, 2f, false);
                if (fs != null) G.Put(fs, pos.x, pos.y + fs.rect.height, 2f, flip);
            }
            Overlay();
        }
        static void Ring(Vector2 c, float rad, Color32 col, int dots)
        {
            float spin = Time.unscaledTime * .8f;
            for (int i = 0; i < dots; i++)
            {
                float a = spin + i * Mathf.PI * 2f / dots;
                G.F(c.x + Mathf.Cos(a) * rad - 1f, c.y + Mathf.Sin(a) * rad - 1f, 2f, 2f, col);
            }
        }
        Sprite FalconSprite(out bool flip)
        {
            flip = vel.x < 0f;
            if (ph == Phase.Stoop && phT / dur > .25f) return A("falcon_stoop");
            return A(((int)(Time.unscaledTime * (ph == Phase.Pass ? 10f : 6f))) % 2 == 0 ? "falcon_fly_0" : "falcon_fly_1");
        }

        // ---------------- 자리 ----------------
        static readonly (string map, Vector2Int at)[] Places = { ("arabia_central_dunes", new Vector2Int(106, 27)) };   // 큰 오아시스 북쪽 트인 모래밭, 흙길 옆 (화면 보고 고름)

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
                    Vector3? at = null;
                    for (int rad = 0; rad <= 6 && at == null; rad++)
                        for (int dx = -rad; dx <= rad && at == null; dx++)
                            for (int dy = -rad; dy <= rad && at == null; dy++)
                            {
                                if (Mathf.Max(Mathf.Abs(dx), Mathf.Abs(dy)) != rad) continue;
                                var c = new Vector3Int(p.at.x + dx, p.at.y + dy, 0);
                                if (mr.IsWalkable(c) && Interactable.At(c) == null) at = mr.CellCenter(c);
                            }
                    if (at == null) { Debug.LogWarning($"[아라비아 놀이] {p.map}: 매 부르기 자리가 없다"); continue; }
                    var go = new GameObject("매 부르기");
                    go.transform.SetParent(mr.transform, true);
                    go.transform.position = at.Value;
                    var game = go.AddComponent<ArabiaFalcon>();
                    game.blocksMovement = true;
                    var sp = A("elder_d0");
                    if (sp == null) continue;
                    var pic = new GameObject("그림"); pic.transform.SetParent(go.transform, false);
                    pic.transform.localPosition = new Vector2(0f, sp.bounds.extents.y - .4f);
                    var sr = pic.AddComponent<SpriteRenderer>(); sr.sprite = sp; sr.sortingOrder = 10;
                    // 팔뚝에 앉은 매 (무엇을 하는 사람인지 보이게)
                    var f = A("falcon_perch");
                    if (f != null)
                    {
                        var fo = new GameObject("매"); fo.transform.SetParent(go.transform, false);
                        fo.transform.localPosition = new Vector2(.5f, .45f);
                        var fr = fo.AddComponent<SpriteRenderer>(); fr.sprite = f; fr.sortingOrder = 11;
                    }
                }
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            ActivityHints.Rules[typeof(ArabiaFalcon)] = _ => ("매 부르기", DoneToday());
            if (FindFirstObjectByType<Runner>() != null) return;
            var go = new GameObject("ArabiaFalcon");
            DontDestroyOnLoad(go);
            go.AddComponent<Runner>();
        }
    }
}
