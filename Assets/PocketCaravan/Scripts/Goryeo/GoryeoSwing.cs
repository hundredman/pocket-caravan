using UnityEngine;

namespace PocketCaravan
{
    public static partial class GoryeoPastimes
    {
        /// <summary>
        /// 단오 그네 (2026-12-06, 은샘: 문명별 놀이를 같은 수로). 이규보가 1238년 단오 그네를 "나라 풍속"이라 적었다.
        /// 선 채로 타는 그네. 그네가 맨 아래를 지날 때 Space로 구르면 높아지고, 끝에서 구르면 힘이 빠진다.
        /// 앞쪽 가지에 매단 방울을 발끝으로 차면 한 번 울리고, 방울은 한 칸 더 높이 옮겨 단다. 30초.
        /// 맞는 때는 화면에 표시하지 않는다(그네가 내려오는 모습을 보고 맞춘다). 그림: bg_swing·bell (Tools/ArtGen/goryeo_swing_art.py).
        /// </summary>
        public class Swing : Stage
        {
            public override string Id => "swing";
            public override string DisplayName => "그네 타던 아낙";
            public override Kind Category => Kind.Person;
            public override string MapSprite => Keeper + "npc_resident_silk";
            public override string Title => "단오 그네";
            public override string Where => "느티나무 그네터";
            public override string Hint => "그네가 맨 아래를 지날 때 Space로 굴러요. 높이 올라가 앞 가지의 방울을 발끝으로 차 보세요. 30초.";
            protected override string Greeter => "그네 타던 아낙";
            protected override string Greeting => "단오에는 그네를 뛰어야지요.\n저 방울까지 차 보실래요? 맨 아래에서 굴러야 높이 올라가요.";

            const float Length = 30f, L = 106f;
            static readonly float[] BellAt = { .45f, .55f, .65f, .75f, .85f, .95f, 1.05f, 1.15f, 1.25f, 1.35f };   // 방울 높이 (그네 각도, 라디안). 12/06: 매 번 다음 칸으로만 옮겨 단다
            float th, om, crouch, ring; int bells, pumps, misses;
#pragma warning disable 0649
            bool autoForTest;
#pragma warning restore 0649
            protected override string Status => $"남은 {Mathf.Max(0f, Length - Mathf.Max(0f, t - Ready)):0}초 · 방울 {bells} · 최고 {Best(Id)}";
            protected override void Begin() { Fresh(); th = .12f; om = 0f; crouch = ring = 0f; bells = pumps = misses = 0; }
            Vector2 Pivot => new Vector2(W / 2f - 10f, -6f);
            Vector2 Seat(float a) => Pivot + new Vector2(Mathf.Sin(a), Mathf.Cos(a)) * L;
            float Bell => BellAt[Mathf.Min(bells, BellAt.Length - 1)];
            protected override void Tick(float dt)
            {
                crouch = Mathf.Max(0f, crouch - dt * 4f); ring = Mathf.Max(0f, ring - dt * 2f);
                if (!Playing) return;
                // 흔들이: 조금씩 힘이 빠진다
                int steps = 4; float h = dt / steps;
                for (int i = 0; i < steps; i++) { om += -9.5f * Mathf.Sin(th) * h; om *= 1f - .2f * h; th += om * h; }
                bool press = autoForTest ? Mathf.Abs(th) < .08f && crouch <= 0f : InputReader.InteractPressed();
                if (press)
                {
                    crouch = 1f;
                    if (Mathf.Abs(th) < .16f) { pumps++; om += Mathf.Sign(om == 0f ? 1f : om) * .33f; Sfx.Play("step", .35f); Burst(Seat(th).x, Feet, 3, Dust, 30f, 20f); }
                    else { misses++; om *= .82f; Pop("헛구름", new Vector2(Seat(th).x, Seat(th).y - 70), CuteUI.Down); }
                }
                // 앞쪽 끝에서 방울에 닿았는지 (앞으로 가다 멈추는 순간)
                if (om > 0f && th >= Bell && bells < BellAt.Length)
                {
                    bells++; ring = 1f; Cheer(); Shake(.4f); Sfx.Play("coin", .55f);
                    var b = BellPos(BellAt[Mathf.Min(bells - 1, BellAt.Length - 1)]);
                    Burst(b.x, b.y, 8, Gold, 60f, 50f);
                    Pop(Shouts[Random.Range(0, Shouts.Length)], new Vector2(70 + Random.Range(0, 3) * 40, Back - 64), CuteUI.Text);
                    Pop("딸랑!", new Vector2(b.x, b.y - 18), CuteUI.Up);
                    om *= .9f;
                }
                if (t - Ready >= Length) End();
            }
            /// <summary>방울이 걸린 자리: 그 각도까지 갔을 때 발끝 앞</summary>
            Vector2 BellPos(float a) => Seat(a) + new Vector2(14f, 2f);
            void End()
            {
                bool rec = SetBest(Id, bells); grade = bells >= 5 ? 3 : bells >= 3 ? 2 : bells >= 1 ? 1 : 0;
                Finale(W / 2f, 40f);
                int coins = bells >= 2 ? Mathf.Min(24, bells * 4) : 0;
                if (coins > 0 && !DoneToday(Id)) { GameManager.I.Player.money += coins; MarkToday(Id); result = $"방울을 {bells}번 울렸다! 구경꾼들이 엽전 {coins}냥을 던져 줬다."; Sfx.Play("levelup", .6f); }
                else if (coins > 0) result = $"방울을 {bells}번 울렸다! (오늘 엽전은 이미 받았다)";
                else result = $"방울 {bells}번… 맨 아래에서 굴러야 높이 오른다.";
                if (rec) result += " 최고 기록!";
            }
            static readonly string[] Crowd = { Keeper + "npc_resident_ricecake", Keeper + "npc_resident_silk", Keeper + "npc_capital_peddler" };
            protected override void Draw(Rect r)
            {
                Backdrop(r, "bg_swing");
                Fan(Crowd[0], 0, 30, Back + 8);
                Fan("Pastimes/child", 1, W - 70, Back + 10, true);
                Fan(Crowd[2], 2, W - 34, Back + 4, true);
                // 방울 (다음에 찰 것). 울린 직후엔 흔들린다
                var bp = BellPos(Bell); float sway = ring > 0f ? Mathf.Sin(Time.unscaledTime * 30f) * 3f * ring : 0f;
                Line(bp.x, 0f, bp.x + sway, bp.y - 20f, 1f, Ink);
                Put(Art("Pastimes/bell"), bp.x + sway, bp.y, 2f, false);
                // 줄과 발판
                var s = Seat(th); var piv = Pivot;
                Line(piv.x - 10f, piv.y, s.x - 10f, s.y, 2f, new Color32(214, 196, 150, 255));
                Line(piv.x + 10f, piv.y, s.x + 10f, s.y, 2f, new Color32(214, 196, 150, 255));
                float ground = Feet + 2f;
                Shadow(s.x, ground, Mathf.Lerp(30f, 14f, Mathf.Abs(th)), 46);
                // 선 채로 탄다: 구를 때 무릎을 살짝 굽힌다
                Me(s.x, s.y - 2f + crouch * 3f, crouch > .3f);
                F(s.x - 13f, s.y - 2f, 26f, 4f, Wood); F(s.x - 13f, s.y - 2f, 26f, 1f, WoodHi);
                Overlay();
            }
        }
    }
}
