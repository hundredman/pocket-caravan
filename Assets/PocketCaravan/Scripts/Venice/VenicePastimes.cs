using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using G = PocketCaravan.GoryeoPastimes;

namespace PocketCaravan
{
    /// <summary>
    /// 베네치아 전통 놀이 3개 (2026-12-06, 은샘: 문명별 놀이 수를 맞춘다. 베네치아가 3개로 가장 적었다).
    /// 무대(배경·내 캐릭터·가루·준비·별)는 고려 놀이 무대(GoryeoPastimes.Stage)를 같이 쓰고, 그림만 Resources/Venice/Pastimes에서 읽는다
    /// (만드는 도구 Tools/ArtGen/venice_pastimes_art.py). 참가비 없음 · Esc는 손해 없이 닫힘 · 보상은 하루 한 번 소액 · 최고 기록은 남는다.
    /// 1) 다리 위 밀어내기 (리알토): 옛 베네치아 두 편(카스텔라니·니콜로티)의 다리 싸움을 주먹 없이 밀어내기로.
    ///    ←→를 번갈아 눌러 밀고, 상대가 몸을 낮추면 손을 멈춘다(그때 밀면 상대가 비켜서 내가 휘청). 셋을 운하에 빠뜨린다.
    /// 2) 과녁 석궁 (산 에라스모): 1299년 리도에 생긴 과녁터처럼 둑의 과녁에 다섯 발. 깃발로 바람을 읽고 ←→로 겨눠 Space.
    ///    겨눈 곳만 보이고, 바람에 밀려 맞을 자리는 보이지 않는다.
    /// 3) 마리아 축제 배 꾸미기 (부라노): 앞 배 장식을 보고 내 배에 같은 차례로 건다(기억). 맞히면 장식이 하나씩 는다.
    /// 4) 바다 반지 던지기 (키오자): 센사 축제에 물길 말뚝 둘 사이로 놋쇠 고리를 던진다. 고리는 늘 같은 거리에 떨어지니 다가오는 말뚝을 보고 미리 던진다.
    /// 시작: 다리 위 조선공, 과녁터 경비에게 말을 걸면 시작한다. 저장: 공용 메모 "venice:pastime:이름:day" · ":best".
    /// 근거·출처: 놀이 후보 문서(https://claude.ai/artifact/8dWgAWedwx8ohEkxgW5nT3).
    /// </summary>
    public static class VenicePastimes
    {
        static readonly RegionMemo Memo = new RegionMemo("venice:pastime:");
        public static bool DoneToday(string id) => Memo.DoneToday($"{id}:day");
        static void MarkToday(string id) => Memo.MarkToday($"{id}:day");
        public static int Best(string id) => Mathf.RoundToInt(Memo.Get($"{id}:best", 0f));
        static bool SetBest(string id, int score) { if (score <= Best(id)) return false; Memo.Set($"{id}:best", score); return true; }

        static readonly Dictionary<string, Sprite> art = new Dictionary<string, Sprite>();
        static Sprite V(string name)
        {
            if (!art.TryGetValue(name, out var sp) || sp == null) art[name] = sp = Resources.Load<Sprite>("Venice/Pastimes/" + name);
            return sp;
        }
        /// <summary>베네치아 그림을 2배로. x는 가운데, bottom은 발밑</summary>
        static void Pic(string name, float x, float bottom, bool flipX = false, float scale = 2f) => G.Put(V(name), x, bottom, scale, flipX);
        /// <summary>사람 그림의 위쪽만 (배에 앉은 사람·물에서 머리만 내민 사람)</summary>
        static void Upper(string name, float x, float bottom, float keep, bool flipX = false)
        {
            var sp = V(name); if (sp == null) return;
            float w = sp.rect.width * 2f, h = sp.rect.height * 2f * keep;
            CuteUI.Sprite(sp, new Rect(Mathf.Round(x - w / 2f + G.ox), Mathf.Round(bottom - h + G.oy), w, Mathf.Round(h)), new Rect(0, 1f - keep, 1, keep), flipX);
        }

        static readonly Color32 Water = new Color32(62, 120, 146, 255), Foam = new Color32(236, 246, 250, 255), Red = new Color32(214, 84, 72, 255),
            Gold = new Color32(246, 196, 72, 255), Sand = new Color32(226, 206, 160, 255), Ink = new Color32(58, 40, 36, 255);

        /// <summary>베네치아 무대: 그림 자리만 바꾼다</summary>
        public abstract class Stage : G.Stage
        {
            protected override Sprite BgSprite(string bg) => V(bg);
            public override string MapSprite => "";
            /// <summary>맵에 세울 사람 (Resources/Venice/Pastimes/People/…)</summary>
            public abstract string MapPerson { get; }
            protected static readonly string[] Cheers = { "브라보!", "밀어!", "좋아!", "오!" };
        }

        // ---------------- 1) 다리 위 밀어내기 ----------------

        public class BridgePush : Stage
        {
            public override string Id => "bridge";
            public override string DisplayName => "다리 위 조선공";
            public override string ActionVerb => "말 걸기";
            public override string Title => "다리 위 밀어내기";
            public override string Where => "리알토 운하 다리";
            public override string Hint => "→를 연타해 밀어요. 상대가 몸을 뒤로 젖히면 ←를 꾹 눌러 버티고, 몸을 낮추면 손을 멈춰요. 다리 끝 말뚝 밖으로 밀어내면 이겨요.";
            public override string MapPerson => "People/boatwright_d0";
            protected override string Greeter => "다리 위 조선공";
            protected override string KeyHint => "→ 밀기 · ← 버티기";
            protected override string Greeting => "니콜로티 어부들이 또 다리를 막았어요.\n우리 편으로 한판 밀어 볼래요? 주먹은 안 써요. 물에 빠뜨리면 이겨요.";

            const int Rounds = 3;
            static readonly string[] Foes = { "fisher", "sailor", "porter" };
            static readonly string[] FoeNames = { "니콜로티 어부", "니콜로티 뱃사람", "니콜로티 짐꾼" };
            static readonly float[] FoeForce = { .3f, .38f, .46f };    // 상대가 미는 힘 (초당)
            const float Push = .045f, RoundTime = 15f;
            enum Mode { Push, Crouch, Dodge, Windup, Shove, Open, Fall }
            Mode mode; float modeT, p, roundT, stumble, fallT, pushAnim; int round, wins; bool meFell, roundOver, bracing, braced;
            float autoNext;
#pragma warning disable 0649
            bool autoForTest;   // 자동 플레이 확인용 (에디터 점검 도구가 켠다)
#pragma warning restore 0649
            protected override string Status => round < Rounds ? $"{round + 1}번째 상대: {FoeNames[round]} · 이김 {wins} · 최고 {Best(Id)}" : $"이김 {wins} · 최고 {Best(Id)}";
            protected override void Begin() { Fresh(); round = wins = 0; NewRound(); }
            void NewRound() { p = 0f; roundT = 0f; stumble = fallT = pushAnim = 0f; roundOver = false; meFell = false; SetMode(Mode.Push); }
            void SetMode(Mode m)
            {
                mode = m;
                modeT = m == Mode.Push ? UnityEngine.Random.Range(1.1f, 2.3f) - round * .15f : m == Mode.Crouch ? .5f - round * .05f : m == Mode.Dodge ? .55f
                      : m == Mode.Windup ? .6f - round * .06f : m == Mode.Shove ? .35f : m == Mode.Open ? .6f : 1.2f;
                if (m == Mode.Shove) braced = false;
            }
            // 12/06 2차 점검(은샘: 키마다 뜻이 있어야): → = 앞으로 밀기(연타), ← = 뒤발로 버티기(누르고 있기).
            // 상대는 그냥 밀기 → 몸을 뒤로 젖혔다가 확 밀치기(버티면 상대가 휘청해 크게 밀린다) · 몸을 낮췄다가 옆으로 비키기(그때 밀면 내가 휘청) 중 하나를 한다.
            int Pushed()
            {
                if (autoForTest)
                {
                    if (Time.unscaledTime < autoNext || mode == Mode.Crouch || mode == Mode.Dodge || mode == Mode.Shove || (mode == Mode.Windup && modeT < .25f)) return 0;
                    autoNext = Time.unscaledTime + UnityEngine.Random.Range(.08f, .13f);
                    return 1;
                }
                return InputReader.MovePressed().x > 0 ? 1 : 0;
            }
            bool Brace() => autoForTest ? mode == Mode.Shove || (mode == Mode.Windup && modeT < .25f) : InputReader.MoveVector().x < -.5f;
            protected override void Tick(float dt)
            {
                stumble = Mathf.Max(0f, stumble - dt * 2.5f); pushAnim = Mathf.Max(0f, pushAnim - dt * 6f);
                if (!Playing) return;
                if (mode == Mode.Fall)
                {
                    fallT += dt;
                    if (fallT >= 1.3f) { round++; if (round >= Rounds) End(); else NewRound(); }
                    return;
                }
                roundT += dt; modeT -= dt;
                bracing = Brace();
                if (!bracing && Pushed() > 0)
                {
                    if (mode == Mode.Dodge)
                    {   // 상대가 비켜선 자리를 밀어 버렸다: 앞으로 휘청
                        p -= .2f; stumble = 1f; Shake(.8f); Sfx.Play("bump", .5f);
                        Pop("휘청!", new Vector2(Contact - 20, Feet - 64), CuteUI.Down);
                        SetMode(Mode.Push);
                    }
                    else { p += mode == Mode.Open ? Push * 2.2f : Push; pushAnim = 1f; Sfx.Play("step", .25f); }
                }
                if (mode == Mode.Push) p -= FoeForce[round] * (bracing ? .5f : 1f) * dt;
                if (mode == Mode.Shove)
                {
                    if (bracing && !braced) { braced = true; Sfx.Play("bump", .4f); Pop("버텼다!", new Vector2(Contact, Feet - 64), CuteUI.Up); SetMode(Mode.Open); }
                    else if (!bracing) p -= 1.1f * dt;   // 확 밀린다 (0.35초 동안 많이)
                }
                if (modeT <= 0f)
                {
                    if (mode == Mode.Push) { float k = UnityEngine.Random.value; SetMode(k < .4f ? Mode.Crouch : k < .78f ? Mode.Windup : Mode.Push); }
                    else if (mode == Mode.Crouch) { SetMode(Mode.Dodge); Burst(Contact + 14, Feet - 2, 5, new Color32(214, 202, 180, 255), 40f, 20f); }
                    else if (mode == Mode.Dodge) { SetMode(Mode.Open); Pop("기우뚱", new Vector2(Contact + 20, Feet - 64), CuteUI.Up); }
                    else if (mode == Mode.Windup) SetMode(Mode.Shove);
                    else if (mode == Mode.Shove) { stumble = .6f; Pop("밀렸다…", new Vector2(Contact - 20, Feet - 64), CuteUI.Down); SetMode(Mode.Push); }
                    else SetMode(Mode.Push);
                }
                if (p >= 1f || p <= -1f || roundT >= RoundTime)
                {
                    meFell = p <= -1f;
                    bool won = p >= 1f;
                    if (won) { wins++; Cheer(1.4f); Confetti(Contact + 30, Feet - 40); Pop(Cheers[UnityEngine.Random.Range(0, Cheers.Length)], new Vector2(W / 2f, 26), CuteUI.Up); }
                    else if (meFell) Pop("풍덩…", new Vector2(W / 2f, 26), CuteUI.Down);
                    else Pop("무승부", new Vector2(W / 2f, 26), CuteUI.Text);
                    p = Mathf.Clamp(p, -1f, 1f);
                    if (won || meFell) Sfx.Play("drop", .6f);
                    roundOver = won || meFell;
                    mode = Mode.Fall; fallT = 0f;
                }
            }
            void End()
            {
                bool rec = SetBest(Id, wins); grade = wins;
                Finale(W / 2f, 40f);
                int coins = wins * 8 + (wins >= 3 ? 6 : 0);
                if (coins > 0 && !DoneToday(Id)) { GameManager.I.Player.money += coins; MarkToday(Id); result = $"세 판 중 {wins}판 이겼다! 카스텔라니 편이 {coins}냥을 모아 줬다."; Sfx.Play("levelup", .6f); }
                else if (coins > 0) result = $"세 판 중 {wins}판 이겼다! (오늘 상은 이미 받았다)";
                else result = "세 판 다 졌다… 다리 위는 만만하지 않다.";
                if (rec) result += " 최고 기록!";
            }
            float Contact => W / 2f + p * 104f;
            protected override void Draw(Rect r)
            {
                Backdrop(r, "bg_bridge");
                float deck = H - 60f;   // 다리 걷는 면 (배경 36줄 × 2)
                bool falling = mode == Mode.Fall && roundOver;
                // 나와 상대
                float meX = Contact - 15f - stumble * 6f, foeX = Contact + 15f + (mode == Mode.Windup ? 5f : mode == Mode.Shove ? -6f : 0f);
                // 다리 끝 말뚝 (여기 밖으로 밀리면 운하로) · 가운데 흰 발자국 (옛 다리 싸움의 출발 자리)
                // 12/06 점검: 갈색 말뚝이 뒤 건물 문과 똑같아 보여서 베네치아 줄무늬 말뚝(팔리나)으로 그린다
                var red = new Color32(204, 72, 64, 255); var white = new Color32(248, 244, 236, 255); var gold = new Color32(246, 196, 72, 255);
                foreach (float ex in new[] { W / 2f - 128f, W / 2f + 128f })
                {
                    G.F(ex - 4f, deck - 30f, 8f, 31f, Ink);
                    for (int k = 0; k < 5; k++) G.F(ex - 3f, deck - 29f + k * 6f, 6f, 6f, k % 2 == 0 ? red : white);
                    G.F(ex - 4f, deck - 34f, 8f, 4f, Ink); G.F(ex - 3f, deck - 33f, 6f, 3f, gold);
                }
                // 가운데 출발 금 (판마다 여기서 맞붙는다)
                var mark = new Color32(150, 128, 116, 255);
                G.F(W / 2f - 1f, deck - 1f, 2f, 5f, mark);
                                string foe = Foes[Mathf.Min(round, Rounds - 1)];
                bool step = pushAnim > .5f || (mode == Mode.Push && G.Blink(0) && Playing && !finished);
                if (falling && !meFell) DrawFall(foe + "_l0", foeX + 10f, deck, true);
                else if (!finished)
                {
                    // 12/06 점검: 몸을 낮추는 게 잘 안 보여서 납작하게 웅크린다 (그다음에 옆으로 비킨다)
                    G.Shadow(foeX, deck - 2, 22);
                    float sq = mode == Mode.Crouch ? .8f : mode == Mode.Dodge ? .9f : 1f;
                    float sx = mode == Mode.Windup ? .9f : 2f - sq, sy = mode == Mode.Windup ? 1.06f : sq;   // 뒤로 젖히면 길쭉하게
                    G.Put(V($"People/{foe}_l{(step && mode == Mode.Push ? 1 : 0)}"), foeX + (mode == Mode.Dodge ? 12f : mode == Mode.Crouch ? 3f : 0f), deck, 2f, false, sx, sy);
                }
                if (falling && meFell) DrawFallMe(meX - 10f, deck);
                else if (bracing && !finished)
                {   // 뒤발로 버틴다: 몸을 낮추고 조금 뒤로
                    var pc = PlayerController.Instance; var fr = pc != null && pc.anim != null ? pc.anim.frames : null;
                    G.Shadow(meX - 3f, deck - 2, 22);
                    if (fr != null && fr.Length >= 16) G.Put(fr[3 * 4], meX - 3f, deck, 2f, false, 1.08f, .9f); else Me(meX, deck, false);
                }
                else Me(meX, deck, step);
                // 앞쪽 운하의 곤돌라 두 척과 구경꾼
                Boat(70f, 0, false); Boat(W - 70f, 2, true);
                Overlay();
            }
            static readonly string[] Fans = { "People/lady_d0", "People/merchant_d0", "People/child_d0", "People/gondolier_d0" };
            void Boat(float x, int i, bool flip)
            {
                float bob = Mathf.Round(Mathf.Sin(Time.unscaledTime * 2f + i) * 1.5f);
                for (int k = 0; k < 2; k++)
                {
                    float hop = Cheering && G.Blink(i + k) ? 4f : 0f;
                    Upper(Fans[i + k], x - 16 + k * 30, H - 16 + bob - hop, .6f, flip);
                }
                Pic("boat", x, H - 2 + bob, flip);
            }
            /// <summary>상대가 다리 앞쪽으로 넘어져 물에 빠진다 (넘어짐 → 물보라 → 머리만 내밀고 투덜)</summary>
            void DrawFall(string sprite, float x, float deck, bool flip)
            {
                float k = Mathf.Clamp01(fallT / .45f);
                if (fallT < .45f) { Pic("People/" + sprite, x + k * 8f, deck + k * k * 44f, false); return; }
                float s = fallT - .45f;
                Pic("splash_" + Mathf.Min(2, (int)(s / .12f)), x + 8f, deck + 50f);
                if (s > .3f) Upper("People/" + sprite, x + 8f, deck + 48f, .45f, flip);
            }
            void DrawFallMe(float x, float deck)
            {
                float k = Mathf.Clamp01(fallT / .45f);
                if (fallT < .45f) { Me(x - k * 8f, deck + k * k * 44f, true, true); return; }
                float s = fallT - .45f;
                Pic("splash_" + Mathf.Min(2, (int)(s / .12f)), x - 8f, deck + 50f);
            }
        }

        // ---------------- 2) 과녁 석궁 ----------------

        public class Crossbow : Stage
        {
            public override string Id => "crossbow";
            public override string DisplayName => "과녁터 경비";
            public override string ActionVerb => "말 걸기";
            public override string Title => "과녁 석궁";
            public override string Where => "산 에라스모 둑 과녁터";
            public override string Hint => "←→로 겨누고 Space로 쏴요. 깃발이 펄럭이는 쪽으로 바람이 화살을 밀어요. 다섯 발로 점수를 모아요.";
            public override string MapPerson => "People/guard_d0";
            protected override string Greeter => "과녁터 경비";
            protected override string KeyHint => "←→ 겨누기 · Space";
            protected override string Greeting => "리도 과녁터처럼 여기서도 쏘기 연습을 해요.\n다섯 발 쏴 볼래요? 깃발을 잘 봐요. 바람이 화살을 밀어요.";

            const int Bolts = 5;
            const float Ring = 21f;                                   // 과녁 반지름 (화면 칸)
            int shot, score, lastPts; float ax, ay, wind, flyT, waitT; bool flying; Vector2 land;
            readonly List<Vector2> holes = new List<Vector2>();
#pragma warning disable 0649
            bool autoForTest;
#pragma warning restore 0649
            float autoAt;
            protected override string Status => $"남은 화살 {Bolts - shot} · 점수 {score} · 최고 {Best(Id)}";
            protected override void Begin() { Fresh(); shot = score = 0; holes.Clear(); flying = false; waitT = 0f; NewWind(); }
            void NewWind()
            {
                ax = UnityEngine.Random.Range(-.3f, .3f); ay = 0f; autoAt = UnityEngine.Random.Range(1.2f, 2.2f);
                do wind = UnityEngine.Random.Range(-1f, 1f); while (shot > 0 && Mathf.Abs(wind) < .12f && UnityEngine.Random.value < .6f);
            }
            Vector2 Center => new Vector2(W / 2f + 32f, 36f);
            float SwayX => Mathf.Sin(t * 2.3f) * .16f + Mathf.Sin(t * 5.1f) * .05f;
            float SwayY => Mathf.Sin(t * 1.7f) * .5f;
            protected override void Tick(float dt)
            {
                if (!Playing) return;
                if (waitT > 0f) { waitT -= dt; if (waitT <= 0f) { if (shot >= Bolts) End(); else NewWind(); } return; }
                if (flying)
                {
                    flyT += dt / .42f;
                    if (flyT >= 1f)
                    {
                        flying = false; shot++;
                        float d = land.magnitude;
                        lastPts = d < .2f ? 10 : d < .45f ? 7 : d < .72f ? 4 : d < 1f ? 1 : 0;
                        score += lastPts;
                        var at = Center + land * Ring;
                        if (lastPts > 0) { holes.Add(land); Shake(.4f); Sfx.Play(lastPts >= 7 ? "coin" : "bump", .45f); Burst(at.x, at.y, lastPts >= 10 ? 10 : 5, lastPts >= 10 ? Gold : new Color32(236, 220, 170, 255), 50f, 40f); }
                        else { Sfx.Play("step", .4f); Burst(at.x, Center.y + 30f, 6, Sand, 40f, 30f); }
                        if (lastPts >= 10) Cheer(.9f);
                        Pop(lastPts > 0 ? $"{lastPts}점" : "빗나감", new Vector2(at.x, Center.y - 34), lastPts >= 7 ? CuteUI.Up : lastPts > 0 ? CuteUI.Text : CuteUI.Down);
                        waitT = .9f;
                    }
                    return;
                }
                float mv = autoForTest ? Mathf.Clamp(-wind * .9f - ax, -1f, 1f) * 3f : InputReader.MoveVector().x;
                ax = Mathf.Clamp(ax + mv * dt * .9f, -1.6f, 1.6f);
                bool fire = autoForTest ? (autoAt -= dt) <= 0f && Mathf.Abs(SwayY) < .2f : InputReader.InteractPressed();
                if (fire)
                {
                    // 맞는 자리 = 겨눈 곳 + 흔들림 + 바람 (바람 몫은 화면에 보이지 않는다)
                    land = new Vector2(ax + SwayX + wind * .9f, SwayY);
                    flying = true; flyT = 0f; Sfx.Play("open", .35f);
                }
            }
            void End()
            {
                bool rec = SetBest(Id, score); grade = score >= 35 ? 3 : score >= 22 ? 2 : score >= 10 ? 1 : 0;
                Finale(W / 2f, 40f);
                int coins = Mathf.Min(25, score / 2);
                if (score >= 10 && !DoneToday(Id)) { GameManager.I.Player.money += coins; MarkToday(Id); result = $"다섯 발 {score}점! 경비가 연습 상으로 {coins}냥을 줬다."; Sfx.Play("levelup", .6f); }
                else if (score >= 10) result = $"다섯 발 {score}점! (오늘 상은 이미 받았다)";
                else result = $"다섯 발 {score}점… 바람을 더 읽어 보자.";
                if (rec) result += " 최고 기록!";
            }
            protected override void Draw(Rect r)
            {
                Backdrop(r, "bg_target");
                var c = Center;
                // 바람 깃발 둘 (길 양옆). 바람이 셀수록 펄럭인다
                int k = Mathf.Abs(wind) < .25f ? 0 : Mathf.Abs(wind) < .65f ? 1 : 2;
                int flap = k > 0 && G.Blink(0) ? k - 1 : k;
                Pic("flag_" + flap, c.x - 62f, c.y + 22f, wind < 0f, 2f);
                Pic("flag_" + (k > 0 && G.Blink(1) ? k - 1 : k), c.x + 70f, c.y + 28f, wind < 0f, 2f);
                // 과녁과 박힌 화살
                Pic("target", c.x, c.y + Ring + 10f);
                foreach (var h in holes) Pic("bolt_stuck", c.x + h.x * Ring, c.y + h.y * Ring + 5f);
                // 나는 화살 (작아지며 날아간다)
                var me = new Vector2(W / 2f - 70f, H + 6f);
                if (flying)
                {
                    var to = c + land * Ring; if (land.magnitude >= 1f) to.y = c.y + 30f;
                    var at = Vector2.Lerp(me + new Vector2(8, -58), to, flyT);
                    float s = Mathf.Lerp(4f, 1.5f, flyT);
                    G.F(at.x - s / 2f, at.y - s / 2f - Mathf.Sin(flyT * Mathf.PI) * 10f, s, s, Ink);
                }
                // 겨눈 곳 (바람은 빼고 겨눈 자리만)
                if (!flying && waitT <= 0f && Playing && !finished)
                {
                    var aim = c + new Vector2(ax + SwayX, SwayY) * Ring;
                    Pic("aim", aim.x, aim.y + 11f);
                }
                // 나 (뒷모습) + 어깨의 석궁
                var pc = PlayerController.Instance;
                var fr = pc != null && pc.anim != null ? pc.anim.frames : null;
                var back = fr != null && fr.Length >= 16 ? fr[4] : null;
                G.Shadow(me.x, me.y - 4, 26);
                G.Put(back, me.x, me.y, 2f, false);
                Pic("crossbow", me.x + 6f, me.y - 30f);
                Overlay();
            }
        }

        // ---------------- 3) 마리아 축제 배 꾸미기 ----------------

        /// <summary>
        /// 마리아 축제(940년대~1379): 신부 열둘을 태운 행렬 배가 운하를 지났다. 앞 배가 장식을 보여 주고 지나가면
        /// 내 배 기둥에 같은 차례로 장식을 건다(기억 놀이). 앞 배가 지나간 뒤에는 답이 화면에 없다. 맞히면 장식이 하나씩 늘어난다.
        /// </summary>
        public class Marie : Stage
        {
            public override string Id => "marie";
            public override string DisplayName => "축제 배 꾸미는 아가씨";
            public override string ActionVerb => "말 걸기";
            public override string Title => "마리아 축제 배 꾸미기";
            public override string Where => "부라노 운하 · 마리아 축제";
            public override string Hint => "앞 배의 장식을 잘 봐 두었다가, 내 배 기둥에 같은 차례로 걸어요. ←→로 고르고 Space로 걸어요.";
            public override string MapPerson => "People/lady_d0";
            protected override string Greeter => "축제 배 꾸미는 아가씨";
            protected override string KeyHint => "←→ 고르기 · Space";
            protected override string Greeting => "마리아 축제 행렬이 곧 지나가요.\n앞 배 장식을 잘 보고 우리 배도 똑같이 꾸며 줄래요? 차례가 맞아야 해요.";

            const float Length = 50f, BargeW = 208f;
            enum Phase { ShowIn, Show, ShowOut, MineIn, Hang, Judge, MineOut }
            Phase ph; float phT, judgeShow; int len, cursor, correct, mistakes; bool lastOk;
            readonly List<int> want = new List<int>(), got = new List<int>();
#pragma warning disable 0649
            bool autoForTest;
#pragma warning restore 0649
            float autoNext;
            protected override string Status => $"남은 {Mathf.Max(0f, Length - Mathf.Max(0f, t - Ready)):0}초 · 똑같이 꾸민 배 {correct} · 최고 {Best(Id)}";
            protected override void Begin() { Fresh(); len = 3; correct = mistakes = 0; cursor = 0; NewRound(); }
            void NewRound()
            {
                want.Clear(); got.Clear();
                for (int i = 0; i < len; i++)
                {
                    int k; do k = UnityEngine.Random.Range(0, 4); while (i >= 2 && want[i - 1] == k && want[i - 2] == k);
                    want.Add(k);
                }
                Go(Phase.ShowIn);
            }
            void Go(Phase p) { ph = p; phT = 0f; }
            float ShowTime => 1.4f + len * .5f;
            protected override void Tick(float dt)
            {
                judgeShow = Mathf.Max(0f, judgeShow - dt);
                if (!Playing) return;
                phT += dt;
                bool timeUp = t - Ready >= Length;
                switch (ph)
                {
                    case Phase.ShowIn: if (phT >= .9f) Go(Phase.Show); break;
                    case Phase.Show: if (phT >= ShowTime) Go(Phase.ShowOut); break;
                    case Phase.ShowOut: if (phT >= .9f) { if (timeUp) End(); else Go(Phase.MineIn); } break;
                    case Phase.MineIn: if (phT >= .8f) Go(Phase.Hang); break;
                    case Phase.Hang:
                        if (timeUp) { End(); return; }
                        int mv; bool hang;
                        if (autoForTest)
                        {
                            mv = 0; hang = false;
                            if (Time.unscaledTime >= autoNext)
                            {
                                int goal = want[got.Count];
                                if (cursor != goal) { mv = ((goal - cursor + 4) % 4) <= 2 ? 1 : -1; autoNext = Time.unscaledTime + .16f; }
                                else { hang = true; autoNext = Time.unscaledTime + .3f; if (UnityEngine.Random.value < .06f) cursor = (cursor + 1) % 4; }
                            }
                        }
                        else { mv = InputReader.MovePressed().x; hang = InputReader.InteractPressed(); }
                        if (mv != 0) { cursor = (cursor + mv + 4) % 4; Sfx.Play("step", .2f); }
                        if (hang)
                        {
                            got.Add(cursor); Sfx.Play("open", .35f);
                            var at = PostTop(W / 2f, got.Count - 1);
                            Burst(at.x, at.y + 10f, 4, Gold, 30f, 30f);
                            if (got.Count >= len) Judge();
                        }
                        break;
                    case Phase.Judge: if (phT >= 1.6f) Go(Phase.MineOut); break;
                    case Phase.MineOut: if (phT >= .9f) { if (timeUp) End(); else NewRound(); } break;
                }
            }
            void Judge()
            {
                lastOk = true;
                for (int i = 0; i < len; i++) if (got[i] != want[i]) lastOk = false;
                Go(Phase.Judge); judgeShow = 1.6f;
                if (lastOk)
                {
                    correct++; Cheer(1.2f); Confetti(W / 2f, H - 60f); Sfx.Play("success", .55f);
                    Pop(Cheers[UnityEngine.Random.Range(0, Cheers.Length)], new Vector2(W / 2f, 30), CuteUI.Up);
                    len = Mathf.Min(5, len + 1);   // 기둥은 가운데 다섯까지 (양끝엔 사공과 탄 사람)
                }
                else { mistakes++; Shake(.4f); Sfx.Play("bump", .45f); Pop("차례가 달라요…", new Vector2(W / 2f, 30), CuteUI.Down); }
            }
            void End()
            {
                Go(Phase.MineOut);
                bool rec = SetBest(Id, correct); grade = correct >= 5 ? 3 : correct >= 3 ? 2 : correct >= 1 ? 1 : 0;
                Finale(W / 2f, 40f);
                int coins = correct >= 2 ? Mathf.Min(25, correct * 5) : 0;
                if (coins > 0 && !DoneToday(Id)) { GameManager.I.Player.money += coins; MarkToday(Id); result = $"배 {correct}척을 똑같이 꾸몄다! 축제 사람들이 {coins}냥을 모아 줬다."; Sfx.Play("levelup", .6f); }
                else if (coins > 0) result = $"배 {correct}척을 똑같이 꾸몄다! (오늘 몫은 이미 받았다)";
                else result = correct == 1 ? "배 한 척을 똑같이 꾸몄다. 다음엔 더!" : "앞 배 장식을 차례대로 기억해 보자.";
                if (rec) result += " 최고 기록!";
            }

            // 배 그림: barge.png 104x20을 2배. 기둥 i(0~6)는 왼쪽에서 (14+12i)*2, 꼭대기는 위에서 2*2
            float BargeBottom => H - 4f;
            int First => (7 - len) / 2;
            Vector2 PostTop(float cx, int k) => new Vector2(cx - BargeW / 2f + (14 + 12 * (First + k)) * 2f + 1f, BargeBottom - 40f + 4f);
            float Ease(float k) => k * k * (3f - 2f * k);
            float ModelX
            {
                get
                {
                    float off = BargeW / 2f + 20f;
                    if (ph == Phase.ShowIn) return Mathf.Lerp(-off, W / 2f, Ease(Mathf.Clamp01(phT / .9f)));
                    if (ph == Phase.Show) return W / 2f;
                    if (ph == Phase.ShowOut) return Mathf.Lerp(W / 2f, W + off, Ease(Mathf.Clamp01(phT / .9f)));
                    return -1000f;
                }
            }
            float MineX
            {
                get
                {
                    float off = BargeW / 2f + 20f;
                    if (ph == Phase.MineIn) return Mathf.Lerp(-off, W / 2f, Ease(Mathf.Clamp01(phT / .8f)));
                    if (ph == Phase.Hang || ph == Phase.Judge) return W / 2f;
                    if (ph == Phase.MineOut) return Mathf.Lerp(W / 2f, W + off, Ease(Mathf.Clamp01(phT / .9f)));
                    return -1000f;
                }
            }
            static readonly string[] Quay = { "People/merchant_d0", "People/child_d0", "People/noble_d0", "People/musician_d0" };
            protected override void Draw(Rect r)
            {
                Backdrop(r, "bg_marie");
                // 둑 위 구경꾼과 아가씨 (둑길 = 배경 38줄 × 2)
                float quay = 77f;
                for (int i = 0; i < Quay.Length; i++)
                {
                    float hop = Cheering && G.Blink(i) ? 4f : 0f;
                    Pic(Quay[i], 26f + i * 30f + (i >= 2 ? 200f : 0f), quay - hop);
                }
                Pic("People/lady_d" + (Cheering && G.Blink(5) ? 1 : 0), W / 2f + 110f, quay);
                float bob = Mathf.Round(Mathf.Sin(Time.unscaledTime * 2f) * 1f);
                // 앞 배 (본보기)
                float mx = ModelX;
                if (mx > -500f) DrawBarge(mx, bob, want, want.Count, -1, false);
                // 내 배
                float my = MineX;
                if (my > -500f) DrawBarge(my, bob, got, len, ph == Phase.Hang ? got.Count : -1, true);
                // 판정: 틀린 기둥에 붉은 표시 (판정 뒤에만)
                if (ph == Phase.Judge && !lastOk)
                    for (int i = 0; i < len; i++)
                        if (got[i] != want[i]) { var pt = PostTop(my, i); G.F(pt.x - 7f, pt.y - 10f, 14f, 3f, Red); }
                // 고르는 판 (걸 때만)
                if (ph == Phase.Hang || ph == Phase.MineIn)
                {
                    float px = W / 2f - 58f, py = 22f;
                    G.F(px - 4f, py - 4f, 124f, 36f, new Color32(255, 250, 236, 235));
                    G.F(px - 4f, py - 4f, 124f, 2f, Ink); G.F(px - 4f, py + 30f, 124f, 2f, Ink);
                    G.F(px - 4f, py - 4f, 2f, 36f, Ink); G.F(px + 118f, py - 4f, 2f, 36f, Ink);
                    for (int k = 0; k < 4; k++)
                    {
                        float cx = px + 14f + k * 30f;
                        if (k == cursor) { G.F(cx - 13f, py - 2f, 26f, 32f, Gold); G.F(cx - 11f, py, 22f, 28f, new Color32(255, 250, 236, 255)); }
                        Pic("orn_" + k, cx, py + 27f);
                    }
                }
                Overlay();
            }
            void DrawBarge(float cx, float bob, List<int> orn, int posts, int next, bool mine)
            {
                // 고물의 사공과 이물에 탄 사람 (앞 배에는 축제 신부, 내 배에는 나). 발은 뱃전에 가려진다
                Pic("People/gondolier_r" + (G.Blink(2) ? 1 : 0), cx - BargeW / 2f + 24f, BargeBottom - 12f + bob);
                if (mine) Me(cx + BargeW / 2f - 26f, BargeBottom - 12f + bob, false, true);
                else Pic("People/lady_d0", cx + BargeW / 2f - 26f, BargeBottom - 12f + bob);
                Pic("barge", cx, BargeBottom + bob);
                for (int i = 0; i < posts; i++)
                {
                    var pt = PostTop(cx, i); pt.y += bob;
                    if (i < orn.Count) Pic("orn_" + orn[i], pt.x, pt.y + 22f);
                    else if (i == next && G.Blink(0)) G.F(pt.x - 2f, pt.y - 4f, 4f, 3f, Gold);   // 다음에 걸 기둥
                }
            }
        }

        // ---------------- 4) 바다 반지 던지기 ----------------

        /// <summary>
        /// 바다 반지 던지기 (12/06): 센사(승천절) "바다와의 결혼"(1000년·1177년)에 도제가 리도 앞바다에 반지를 던진다.
        /// 그날 상인 배들도 물길 말뚝(브리콜라) 둘 사이로 놋쇠 고리를 던져 한 해 뱃길 운을 빈다. 배는 물길을 따라 나아가고 말뚝 쌍이 차례로 지나간다.
        /// Space를 누르면 고리를 던지고, 고리는 늘 같은 거리에 떨어진다(어디 떨어질지는 표시하지 않는다). 날아가는 동안 말뚝이 다가오니 미리 던져야 한다.
        /// 말뚝 사이에 떨어지면 1점, 한가운데면 2점. 고리 8개.
        /// </summary>
        public class SeaRing : Stage
        {
            public override string Id => "searing";
            public override string DisplayName => "센사 축제 사공";
            public override string ActionVerb => "말 걸기";
            public override string Title => "바다 반지 던지기";
            public override string Where => "석호 물길 · 센사 축제";
            public override string Hint => "Space로 고리를 던져 깃발 줄로 이은 말뚝 둘 사이에 넣어요. 고리는 늘 빨간 부표에 떨어지니 말뚝이 오기 전에 던져요. 한가운데 2점.";
            public override string MapPerson => "People/gondolier_d0";
            protected override string Greeter => "센사 축제 사공";
            protected override string KeyHint => "Space";
            protected override string Greeting => "오늘은 도제께서 바다에 반지를 던지는 날이에요.\n우리도 물길 말뚝 사이로 고리를 던져 뱃길 운을 빌어요. 한번 해 볼래요?";

            const int Rings = 8; const float Flight = .85f, Length = 50f;
            struct Gate { public float x, gap; public bool used; }
            readonly List<Gate> gates = new List<Gate>();
            float speed, nextGate, ringT = -1f, landShow, landX; int left, score, inGate, centers; string landKind = "";
#pragma warning disable 0649
            bool autoForTest;
#pragma warning restore 0649
            protected override string Status => $"남은 고리 {left} · 점수 {score} · 최고 {Best(Id)}";
            protected override void Begin() { Fresh(); gates.Clear(); left = Rings; score = inGate = centers = 0; ringT = -1f; landShow = 0f; speed = 52f; nextGate = 0f; Spawn(W + 30f); }
            float MeX => 104f;
            float Deck => H - 14f;
            Vector2 Hand => new Vector2(MeX + 10f, Deck - 26f);
            float LandX => 236f;
            float WaterY => H - 20f;
            void Spawn(float x)
            {
                float gap = UnityEngine.Random.Range(54f, 72f) - Mathf.Min(12f, inGate * 1.5f);   // 넣을수록 좁은 물길
                gates.Add(new Gate { x = x, gap = gap });
                nextGate = UnityEngine.Random.Range(1.9f, 3.0f);
            }
            protected override void Tick(float dt)
            {
                landShow = Mathf.Max(0f, landShow - dt);
                if (!Playing) return;
                speed = Mathf.MoveTowards(speed, 52f + inGate * 4f, dt * 10f);   // 물살이 조금씩 빨라진다
                for (int i = gates.Count - 1; i >= 0; i--) { var g = gates[i]; g.x -= speed * dt; gates[i] = g; if (g.x + g.gap < -20f) gates.RemoveAt(i); }
                nextGate -= dt; if (nextGate <= 0f) Spawn(W + 30f);
                if (ringT >= 0f)
                {
                    ringT += dt;
                    if (ringT >= Flight) Land();
                }
                else if (left > 0)
                {
                    bool throwIt;
                    if (autoForTest)
                    {
                        throwIt = false;
                        foreach (var g in gates) if (!g.used && Mathf.Abs(g.x + g.gap / 2f - speed * Flight - LandX) < 3f) throwIt = UnityEngine.Random.value < .85f;
                    }
                    else throwIt = InputReader.InteractPressed();
                    if (throwIt) { left--; ringT = 0f; Sfx.Play("open", .35f); }
                }
                if ((left == 0 && ringT < 0f && landShow <= 0f) || t - Ready >= Length) End();
            }
            void Land()
            {
                ringT = -1f; landX = LandX; landShow = 1f;
                landKind = "miss";
                for (int i = 0; i < gates.Count; i++)
                {
                    var g = gates[i];
                    float l = g.x, rr = g.x + g.gap;
                    if (Mathf.Abs(landX - l) < 9f || Mathf.Abs(landX - rr) < 9f) { landKind = "pole"; break; }   // 말뚝 묶음 폭 18
                    if (landX > l && landX < rr && !g.used)
                    {
                        g.used = true; gates[i] = g; inGate++;
                        bool mid = Mathf.Abs(landX - (l + g.gap / 2f)) <= g.gap * .18f;
                        score += mid ? 2 : 1; if (mid) centers++;
                        landKind = mid ? "center" : "in";
                        break;
                    }
                }
                if (landKind == "center") { Cheer(1.3f); Confetti(landX, WaterY - 30f); Sfx.Play("success", .55f); Pop("한가운데!", new Vector2(landX, WaterY - 46f), CuteUI.Up); }
                else if (landKind == "in") { Cheer(); Sfx.Play("coin", .5f); Pop(Cheers[UnityEngine.Random.Range(0, Cheers.Length)], new Vector2(landX, WaterY - 46f), CuteUI.Up); }
                else if (landKind == "pole") { Shake(.4f); Sfx.Play("bump", .45f); Pop("땡!", new Vector2(landX, WaterY - 46f), CuteUI.Down); }
                else { Sfx.Play("drop", .35f); Pop("퐁당", new Vector2(landX, WaterY - 40f), CuteUI.Text); }
            }
            void End()
            {
                if (finished) return;
                bool rec = SetBest(Id, score); grade = score >= 11 ? 3 : score >= 6 ? 2 : score >= 2 ? 1 : 0;
                Finale(W / 2f, 40f);
                int coins = score >= 2 ? Mathf.Min(25, score * 3) : 0;
                if (coins > 0 && !DoneToday(Id)) { GameManager.I.Player.money += coins; MarkToday(Id); result = $"고리 {inGate}개가 물길에 들어갔다! 사공들이 {coins}냥을 모아 줬다."; Sfx.Play("levelup", .6f); }
                else if (coins > 0) result = $"고리 {inGate}개가 물길에 들어갔다! (오늘 몫은 이미 받았다)";
                else result = "말뚝이 부표에 오기 조금 전에 던져 보자. 고리는 늘 부표 자리에 떨어진다.";
                if (centers >= 3) result += " 올해 뱃길은 탄탄하겠다!";
                if (rec) result += " 최고 기록!";
            }
            protected override void Draw(Rect r)
            {
                Backdrop(r, "bg_ring");
                float bob = Mathf.Round(Mathf.Sin(Time.unscaledTime * 2f) * 1.5f);
                // 말뚝 (뒤쪽 것부터)
                foreach (var g in gates)
                {
                    Pic("pole", g.x, H - 2f + Mathf.Round(Mathf.Sin(Time.unscaledTime * 1.6f + g.x * .05f)));
                    Pic("pole", g.x + g.gap, H - 4f + Mathf.Round(Mathf.Sin(Time.unscaledTime * 1.6f + g.x * .05f + 1f)));
                    // 12/06 점검: 어느 말뚝 둘이 한 물길인지 안 보여서, 한 쌍을 축제 깃발 줄로 잇는다 (넣은 물길은 깃발이 금빛)
                    float y0 = H - 62f, y1 = H - 64f;
                    for (int k = 0; k <= 12; k++)
                    {
                        float u = k / 12f, x = g.x + g.gap * u, y = Mathf.Lerp(y0, y1, u) + Mathf.Sin(u * Mathf.PI) * 6f;
                        G.F(x, y, 2f, 1f, Ink);
                        if (k > 0 && k < 12 && k % 2 == 0)
                        {
                            var fc = g.used ? Gold : (k / 2) % 2 == 0 ? Red : Foam;
                            G.F(x - 1f, y + 1f, 4f, 3f, fc); G.F(x, y + 4f, 2f, 1f, fc);
                        }
                    }
                }
                // 고리가 떨어지는 자리 = 빨간 부표 (늘 여기 떨어진다. 말뚝이 다가오는 걸 보고 미리 던진다)
                {
                    float by = WaterY + 2f + Mathf.Round(Mathf.Sin(Time.unscaledTime * 2.4f) * 1f);
                    G.F(LandX - 4f, by - 7f, 8f, 8f, Ink);
                    G.F(LandX - 3f, by - 6f, 6f, 3f, Red); G.F(LandX - 3f, by - 3f, 6f, 3f, Foam);
                    G.F(LandX - 1f, by - 10f, 2f, 3f, Ink);
                }
                // 떨어진 자리의 물보라·물결
                if (landShow > 0f)
                {
                    float s = 1f - landShow;
                    if (landKind == "pole") Pic("ring", landX - 6f - s * 20f, WaterY - 20f + s * s * 40f);
                    else Pic("splash_" + Mathf.Min(2, (int)(s / .12f)), landX, WaterY + 4f);
                    if (landKind != "pole" && s < .6f && G.Blink(0)) G.F(landX - 1f, WaterY - 2f, 3f, 2f, Gold);
                }
                // 내 배: 고물의 사공, 이물에 선 나
                Pic("People/gondolier_r" + (G.Blink(2) ? 1 : 0), MeX - 74f, Deck + bob);
                Me(MeX, Deck + bob, ringT >= 0f && ringT < .15f, false);
                Pic("boat", MeX - 40f, H - 2f + bob);
                // 날아가는 고리 (일정한 포물선)
                if (ringT >= 0f)
                {
                    float k = ringT / Flight;
                    var a = Hand + new Vector2(0f, bob); var b = new Vector2(LandX, WaterY);
                    var p = Vector2.Lerp(a, b, k); p.y -= Mathf.Sin(k * Mathf.PI) * 70f;
                    Pic("ring", p.x, p.y + 5f);
                }
                Overlay();
            }
        }

        // ---------------- 자리 ----------------

        struct Place { public string map; public Type game; public Vector2Int at; }
        // at = 맵에서 화면을 보고 고른 칸. 막혀 있으면 근처 빈 칸을 찾는다.
        static readonly Place[] Places =
        {
            new Place { map = "venice_rialto", game = typeof(BridgePush), at = new Vector2Int(42, 35) },
            new Place { map = "venice_santerasmo", game = typeof(Crossbow), at = new Vector2Int(33, 27) },
            new Place { map = "venice_burano", game = typeof(Marie), at = new Vector2Int(33, 36) },   // 북쪽으로 튀어나온 돌 부두 (바구니 옆)
            new Place { map = "venice_chioggia", game = typeof(SeaRing), at = new Vector2Int(22, 12) },   // 남서쪽 나무 부두 끝 (배 타는 자리)
        };
        static bool Free(MapRoot mr, Vector3Int c) => mr.IsWalkable(c) && Interactable.At(c) == null;
        static Vector3? Near(MapRoot mr, Vector3Int want)
        {
            for (int r = 0; r <= 6; r++)
                for (int dx = -r; dx <= r; dx++)
                    for (int dy = -r; dy <= r; dy++)
                    {
                        if (Mathf.Max(Mathf.Abs(dx), Mathf.Abs(dy)) != r) continue;
                        var c = want + new Vector3Int(dx, dy, 0);
                        if (Free(mr, c)) return mr.CellCenter(c);
                    }
            return null;
        }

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
                    var pos = Near(mr, new Vector3Int(p.at.x, p.at.y, 0));
                    if (pos == null) { Debug.LogWarning($"[베네치아 놀이] {p.map}: 자리가 없다"); continue; }
                    var go = new GameObject("베네치아 놀이");
                    go.transform.SetParent(mr.transform, true);
                    go.transform.position = pos.Value;
                    var game = (Stage)go.AddComponent(p.game);
                    game.blocksMovement = true;
                    var sp = V(game.MapPerson);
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
            ActivityHints.Rules[typeof(BridgePush)] = _ => ("다리 위 밀어내기", DoneToday("bridge"));
            ActivityHints.Rules[typeof(Crossbow)] = _ => ("과녁 석궁", DoneToday("crossbow"));
            ActivityHints.Rules[typeof(Marie)] = _ => ("마리아 축제 배 꾸미기", DoneToday("marie"));
            ActivityHints.Rules[typeof(SeaRing)] = _ => ("바다 반지 던지기", DoneToday("searing"));
            if (UnityEngine.Object.FindFirstObjectByType<Runner>() != null) return;
            var go = new GameObject("VenicePastimes");
            UnityEngine.Object.DontDestroyOnLoad(go);
            go.AddComponent<Runner>();
        }
    }
}
