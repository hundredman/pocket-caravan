using System;
using UnityEngine;

namespace PocketCaravan
{
    /// <summary>
    /// 선택해서 읽는 상업 백과. 역사적 모티브와 게임 각색을 분리하며 경제 상태를 바꾸지 않는다.
    /// 11/18 윤채 (UT "글씨가 너무 많고 눈에 안 들어온다"): 한 번에 한 가지만 보이게 바꿨다.
    /// - 왼쪽 항목 목록, 오른쪽에 그 항목 제목 + 탭 셋(역사 속에서 · 게임에서는 · 여행 팁)과 탭 하나의 글만.
    /// - 위 머리말·안내 줄, 아래 "목록에서 항목을 고르세요"·닫기 단추는 뺐다 (오른쪽 위 X · Esc).
    /// - 글은 띄어쓰기에서만 줄을 바꾸고(CuteUI.WrapWords) 줄 사이를 띄운다. 참고 자료는 "역사 속에서" 탭 아래 작은 링크로.
    /// - ↑↓ 항목 · ←→ 탭. 마우스로도 누른다. 내용(JSON)은 그대로 쓴다.
    /// 11/18 은샘 "고려만 있고 퀄리티가 낮다": 기본 · 고려 · 베네치아 · 아라비아 · 북유럽 · 중앙 대륙 여섯 권을 위 단추로 고른다.
    /// 열면 지금 있는 지역 책부터. 글은 Resources/CommerceGuide/*.json
    /// </summary>
    public sealed class CommerceGuideUI : MonoBehaviour
    {
        [Serializable] public class Source { public string title, url; }
        [Serializable] public class Card
        {
            public string id, title, history, adaptation, travel;
            public Source[] sources;
            /// <summary>12/06 그림: 관련 물건 아이디 · 목록 아이콘(CuteUI.Pic 이름, 물건이 없을 때) · 그림 경로(비우면 Pictures/아이디) · 지역 그림을 빌릴 때 볼 곳(0~1)</summary>
            public string[] items;
            public string pic, picture;
            public float[] view;
        }
        [Serializable] public class Book { public string heading; public Card[] cards; }

        static readonly string[] BookFiles = { "Common", "Goryeo", "Venice", "Arabia", "North", "Center" };
        static readonly string[] BookNames = { "기본", "고려", "베네치아", "아라비아", "북유럽", "중앙 대륙" };
        readonly Book[] books = new Book[BookFiles.Length];
        int bookIndex = 1;
        /// <summary>지금 고른 책</summary>
        public Book Content => books[bookIndex];

        /// <summary>지금 맵의 지역 책 번호 (중앙 대륙 길목 transit_ 맵은 중앙 대륙)</summary>
        static int HereBook()
        {
            string map = MapRoot.Current != null ? MapRoot.Current.mapId : null;
            if (!string.IsNullOrEmpty(map) && map.StartsWith("transit_")) return 5;
            switch (Reactions.RegionOfMap(map))
            {
                case Reactions.Region.Venice: return 2;
                case Reactions.Region.Arabia: return 3;
                case Reactions.Region.North: return 4;
                default: return 1;
            }
        }
        public bool IsOpen { get; private set; }
        int selected, tab;
        float listScroll, pageScroll;
        Vector2 lastMove;

        static readonly string[] TabNames = { "역사 속에서", "게임에서는", "여행 팁" };
        static readonly CuteUI.Pic[] TabPics = { CuteUI.Pic.Scroll, CuteUI.Pic.Star4, CuteUI.Pic.Pin };

        void Awake()
        {
            for (int i = 0; i < BookFiles.Length; i++)
            {
                var text = Resources.Load<TextAsset>("CommerceGuide/" + BookFiles[i]);
                if (text != null) books[i] = JsonUtility.FromJson<Book>(text.text);
            }
        }

        public void Open()
        {
            var gm = GameManager.I;
            if (IsOpen || UIState.Blocking || gm == null || gm.IsTravelling) return;
            if (!UIState.TryOpen(this, Close)) return;
            IsOpen = true;
            bookIndex = HereBook(); selected = 0; tab = 0; listScroll = pageScroll = 0f;
            lastMove = Vector2.one;   // 열 때 눌려 있던 방향키는 무시
            Sfx.Play("open");
        }

        public void Close()
        {
            if (!IsOpen) return;
            IsOpen = false;
            UIState.Release(this);
        }

        void Update()
        {
            if (!IsOpen) return;
            if (InputReader.CancelPressed()) { Close(); return; }
            // ↑↓ 항목 · ←→ 탭 (누른 순간 한 번)
            Vector2 mv = InputReader.MoveVector();
            bool fresh = mv.sqrMagnitude > .25f && lastMove.sqrMagnitude <= .25f;
            lastMove = mv;
            if (!fresh || Content == null || Content.cards == null || Content.cards.Length == 0) return;
            if (Mathf.Abs(mv.y) > Mathf.Abs(mv.x)) Select(selected - (int)Mathf.Sign(mv.y), tab);
            else Select(selected, (tab + (mv.x > 0 ? 1 : 2)) % 3);
        }

        void Select(int card, int newTab)
        {
            card = Mathf.Clamp(card, 0, Content.cards.Length - 1);
            if (card == selected && newTab == tab) return;
            if (card != selected) newTab = 0;
            selected = card; tab = newTab; pageScroll = 0f;
            Sfx.Play("open", .4f);
        }

        void OnDisable() => Close();

        /// <summary>11/18 책 고르기 (은샘 여섯 권): 위 한 줄 작은 단추, 고른 책은 주황</summary>
        void DrawBooks(Rect r)
        {
            float bx = r.x + 16;
            for (int i = 0; i < BookNames.Length; i++)
            {
                bool on = i == bookIndex;
                float bw = Mathf.Round(CuteUI.Width(BookNames[i], true, on) + 16);
                var br = new Rect(bx, r.y + 20, bw, 16);
                bool hv = !on && br.Contains(Event.current.mousePosition);
                CuteUI.Box(br, 7, on ? CuteUI.Frame : hv ? CuteUI.Paper2 : CuteUI.Paper, on ? CuteUI.Ink : CuteUI.Line, 1);
                CuteUI.LabelCenter(br.center.x, br.center.y, BookNames[i], on ? CuteUI.White : CuteUI.Sub, true, on);
                if (CuteUI.Hit(br, GUIContent.none, GUIStyle.none) && !on) { bookIndex = i; selected = 0; tab = 0; listScroll = pageScroll = 0f; Sfx.Play("open", .4f); }
                bx = br.xMax + 4;
            }
        }

        // ---- 그림 (12/06 Sam "글만 있어서 지루하다") ----
        // 항목마다 위에 그 장소 그림 띠 + 관련 물건 아이콘. 목록 줄에도 작은 아이콘.
        // 그림: Resources/CommerceGuide/Pictures/<id> (게임 맵을 그대로 찍은 것). 없으면 지역 시작 화면 그림의 일부를 쓴다.
        static readonly string[] BookPictures = { null, "StartScreen/start_goryeo", "StartScreen/start_venice", "StartScreen/start_arabia", "StartScreen/start_north", null };
        readonly System.Collections.Generic.Dictionary<string, Texture2D> pictures = new System.Collections.Generic.Dictionary<string, Texture2D>();
        readonly System.Collections.Generic.Dictionary<string, ItemData> itemCache = new System.Collections.Generic.Dictionary<string, ItemData>();

        Texture2D Picture(string path)
        {
            if (string.IsNullOrEmpty(path)) return null;
            if (!pictures.TryGetValue(path, out var tex)) { tex = Resources.Load<Texture2D>(path); pictures[path] = tex; }
            return tex;
        }

        ItemData Item(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            if (itemCache.TryGetValue(id, out var it)) return it;
            it = GameManager.I != null ? GameManager.I.ItemById(id) : null;
            if (it != null) itemCache[id] = it;
            return it;
        }

        /// <summary>목록 줄·제목 옆 작은 그림: 관련 물건 첫째 아이콘, 없으면 카드의 pic 이름, 그것도 없으면 두루마리</summary>
        void CardIcon(Card c, float x, float y)
        {
            var it = c.items != null && c.items.Length > 0 ? Item(c.items[0]) : null;
            if (it != null && it.icon != null) { CuteUI.Sprite(it.icon, new Rect(x, y, 16, 16)); return; }
            var pic = CuteUI.Pic.Scroll;
            if (!string.IsNullOrEmpty(c.pic)) Enum.TryParse(c.pic, out pic);
            var ps = CuteUI.PicSize(pic);
            CuteUI.Icon(pic, Mathf.Round(x + (16 - ps.x) / 2f), Mathf.Round(y + (16 - ps.y) / 2f));
        }

        /// <summary>그림 띠. 그림은 원래 크기(그림 1칸 = 화면 1칸)로 잘라 보여 준다 (늘리면 픽셀이 뭉개져서)</summary>
        void DrawBanner(Rect b, Card c)
        {
            CuteUI.Box(b, 8, CuteUI.Paper2, CuteUI.Line, 1);
            var inner = new Rect(b.x + 2, b.y + 2, b.width - 4, b.height - 4);
            var tex = Picture(string.IsNullOrEmpty(c.picture) ? "CommerceGuide/Pictures/" + c.id : c.picture);
            bool own = tex != null;
            if (!own) tex = Picture(BookPictures[bookIndex]);
            if (tex != null && Event.current.type == EventType.Repaint)
            {
                // 지역 그림을 빌려 쓸 때는 카드마다 다른 곳을 보여 준다 (view = 가운데 0~1, 없으면 순서대로 퍼뜨림)
                float cx = .5f, cy = .5f;
                if (c.view != null && c.view.Length >= 2) { cx = c.view[0]; cy = c.view[1]; }
                else if (!own) { int n = Mathf.Max(1, Content.cards.Length); cx = .5f; cy = (selected + .5f) / n; }
                float w = Mathf.Min(inner.width, tex.width), h = Mathf.Min(inner.height, tex.height);
                float sx = Mathf.Clamp(cx * tex.width - w / 2f, 0, tex.width - w), sy = Mathf.Clamp((1f - cy) * tex.height - h / 2f, 0, tex.height - h);
                var dst = new Rect(inner.x + (inner.width - w) / 2f, inner.y + (inner.height - h) / 2f, w, h);
                GUI.DrawTextureWithTexCoords(dst, tex, new Rect(sx / tex.width, sy / tex.height, w / tex.width, h / tex.height));
            }
            else if (tex == null)
            {
                // 그림이 없는 책(기본): 네 지역 그림을 조금씩 나란히
                float qw = Mathf.Floor(inner.width / 4f);
                for (int k = 0; k < 4; k++)
                {
                    var t = Picture(BookPictures[k + 1]);
                    if (t == null || Event.current.type != EventType.Repaint) continue;
                    float w = Mathf.Min(qw - (k < 3 ? 2 : 0), t.width), h = Mathf.Min(inner.height, t.height);
                    float sy = (t.height - h) * (.35f + .1f * (selected % 3));
                    GUI.DrawTextureWithTexCoords(new Rect(inner.x + k * qw, inner.y, w, h), t, new Rect((t.width - w) / 2f / t.width, sy / t.height, w / t.width, h / t.height));
                }
            }

            // 아래 왼쪽: 제목 명패 (그림 위에 글씨를 바로 쓰지 않고 종이 위에)
            float tw = CuteUI.Width(c.title, false, true);
            var plate = new Rect(b.x + 6, b.yMax - 25, tw + 34, 20);
            CuteUI.Box(plate, 7, CuteUI.Paper, CuteUI.Ink, 1, 1);
            CardIcon(c, plate.x + 5, plate.y + 2);
            CuteUI.Label(plate.x + 25, plate.center.y, c.title, CuteUI.Text, false, true);

            // 아래 오른쪽: 관련 물건 (아이콘 + 이름, 자리가 모자라면 아이콘만)
            if (c.items == null || c.items.Length == 0) return;
            var shown = new System.Collections.Generic.List<ItemData>();
            foreach (var id in c.items) { var it = Item(id); if (it != null) shown.Add(it); }
            if (shown.Count == 0) return;
            float room = b.xMax - 6 - (plate.xMax + 8);
            bool names = true;
            float total = 0;
            foreach (var it in shown) total += 22 + CuteUI.Width(it.displayName, true) + 6 + 3;
            if (total > room) { names = false; total = shown.Count * 23; }
            float x = b.xMax - 6 - total + 3;
            foreach (var it in shown)
            {
                float cw = names ? 22 + CuteUI.Width(it.displayName, true) + 6 : 20;
                var chip = new Rect(x, b.yMax - 25, cw, 20);
                if (chip.x < plate.xMax + 6) { x += cw + 3; continue; }
                CuteUI.Box(chip, 7, CuteUI.Paper, CuteUI.Line, 1, 1);
                TradeLedgerUI.ItemIcon(it, chip.x + 2, chip.y + 2, 1);
                if (names) CuteUI.Label(chip.x + 20, chip.center.y, it.displayName, CuteUI.Sub, true);
                x += cw + 3;
            }
        }

        // 화면 검사(GoryeoPaperWindowsReview)가 읽는 자리
        Rect lastWindow, listViewport, pageViewport;

        void OnGUI()
        {
            if (!IsOpen) return;
            UIStyle.Begin();
            GUI.depth = -10;
            float width = Mathf.Min(560, UIStyle.VirtualWidth - 16), height = UIStyle.WindowHeight(300) - 6;
            var r = new Rect(Mathf.Round((UIStyle.VirtualWidth - width) / 2), Mathf.Round((UIStyle.VirtualHeight - height) / 2 + 6), width, height);
            lastWindow = r;
            CuteUI.Dim(); CuteUI.Window(r); CuteUI.TitlePlate(r.center.x, r.y - 11, "상업 백과");
            CuteUI.Keycap(r.xMax - 32 - CuteUI.KeycapWidth("Esc") - 3, r.y - 3, "Esc");
            if (CuteUI.CloseButton(r.xMax - 32f, r.y - 9f)) { Close(); return; }
            // 12/06 Sam "글씨가 다른 UI 위에 쓰여진다": 예전에는 항목 제목이 책 단추 줄과 같은 높이에 그려져 단추 위에 겹쳤다.
            // 이제 맨 위 한 줄은 책 단추만, 그 아래부터 왼쪽 목록 · 오른쪽 그림 띠 · 탭 · 글 상자를 칸을 나눠 그린다.
            DrawBooks(r);
            bool empty = Content == null || Content.cards == null || Content.cards.Length == 0;
            if (empty) { CuteUI.LabelCenter(r.center.x, r.center.y, "이 책은 아직 준비하지 못했어요", CuteUI.Sub); return; }
            selected = Mathf.Clamp(selected, 0, Content.cards.Length - 1);
            float top = r.y + 44;

            // ---- 왼쪽: 항목 목록 (줄마다 작은 그림) ----
            float listW = Mathf.Round(Mathf.Clamp(width * .28f, 112, 156));   // 12/06 줄 앞 아이콘 자리만큼 넓힘
            var list = new Rect(r.x + 16, top, listW, r.yMax - 16 - top);
            listViewport = list;
            const float rowH = 24, gap = 5;
            float listH = Content.cards.Length * (rowH + gap) - gap;
            listScroll = TradeLedgerUI.Scroll(list, listScroll, listH);
            GUI.BeginGroup(new Rect(list.x - 2, list.y - 2, list.width + 4, list.height + 4));
            for (int i = 0; i < Content.cards.Length; i++)
            {
                var row = new Rect(2, 2 + i * (rowH + gap) - listScroll, listW - (listH > list.height ? 5 : 0), rowH);
                if (row.yMax < 0 || row.y > list.height + 4) continue;
                bool on = i == selected, hover = !on && row.Contains(Event.current.mousePosition);
                if (on) CuteUI.Box(row, 7, CuteUI.Interact, CuteUI.Ink, 1, 2, CuteUI.InteractLo);
                else CuteUI.Box(row, 7, hover ? CuteUI.Paper2 : CuteUI.Paper, on ? CuteUI.Ink : CuteUI.Line, 1);
                CardIcon(Content.cards[i], row.x + 5, row.y + 4);
                string title = TradeLedgerUI.Fit(Content.cards[i].title, row.width - 30, false, on);
                CuteUI.Label(row.x + 25, row.center.y, title, on ? CuteUI.White : CuteUI.Text, false, on);
                if (CuteUI.Hit(row, GUIContent.none, GUIStyle.none)) Select(i, i == selected ? tab : 0);
            }
            GUI.EndGroup();

            // ---- 오른쪽: 그림 띠(제목·물건) + 탭 + 글 하나 ----
            var card = Content.cards[selected];
            float px = list.xMax + 14, pw = r.xMax - 16 - px, py = top;
            DrawBanner(new Rect(px, py, pw, 70), card);
            py += 70 + 5;
            // 탭: 비어 있는 탭은 건너뛴다
            string[] bodies = { card.history, card.adaptation, card.travel };
            if (string.IsNullOrEmpty(bodies[tab])) for (int k = 0; k < 3; k++) if (!string.IsNullOrEmpty(bodies[k])) { tab = k; break; }
            float tx = px;
            for (int k = 0; k < 3; k++)
            {
                if (string.IsNullOrEmpty(bodies[k])) continue;
                bool on = k == tab;
                float tw = CuteUI.Width(TabNames[k], true, on) + 26;
                var tr = new Rect(tx, py, tw, 18);
                bool hover = !on && tr.Contains(Event.current.mousePosition);
                CuteUI.Box(tr, 8, on ? CuteUI.Interact : hover ? CuteUI.Paper2 : CuteUI.Paper, on ? CuteUI.Ink : CuteUI.Line, 1, on ? 1 : 0, CuteUI.InteractLo);
                var ps = CuteUI.PicSize(TabPics[k]);
                CuteUI.Icon(TabPics[k], tr.x + 7, tr.center.y - ps.y / 2f, 1, on ? CuteUI.White : CuteUI.Sub);
                CuteUI.Label(tr.x + 9 + ps.x, tr.center.y, TabNames[k], on ? CuteUI.White : CuteUI.Sub, true, on);
                if (CuteUI.Hit(tr, GUIContent.none, GUIStyle.none) && !on) { tab = k; pageScroll = 0f; Sfx.Play("open", .4f); }
                tx = tr.xMax + 5;
            }
            py += 22;

            // 글 상자
            var box = new Rect(px, py, pw, r.yMax - 16 - py);
            pageViewport = box;
            CuteUI.Box(box, 8, CuteUI.Paper2, CuteUI.Line, 1);
            var inner = new Rect(box.x + 12, box.y + 8, box.width - 24, box.height - 16);
            string body = bodies[tab] ?? "";
            float textW = inner.width - 6;   // 오른쪽 굴림 막대 자리
            float textH = CuteUI.WrapWords(0, 0, textW, body, CuteUI.Text, false, false);
            bool showSources = tab == 0 && card.sources != null && card.sources.Length > 0;
            float sourcesH = showSources ? 18 + card.sources.Length * 18 : 0;
            pageScroll = TradeLedgerUI.Scroll(inner, pageScroll, textH + sourcesH);
            GUI.BeginGroup(inner);
            float y = -pageScroll;
            CuteUI.WrapWords(0, y, textW, body, CuteUI.Text);
            y += textH;
            if (showSources)
            {
                y += 8;
                CuteUI.Label(0, y + 5, "참고 자료 (누르면 브라우저로 열려요)", CuteUI.Sub, true);
                y += 14;
                foreach (var source in card.sources)
                {
                    if (string.IsNullOrEmpty(source.url) || !source.url.StartsWith("https://", StringComparison.Ordinal)) continue;
                    string t = TradeLedgerUI.Fit(source.title, inner.width - 16, true, false);
                    var lr = new Rect(0, y, CuteUI.Width(t, true) + 14, 15);
                    bool hover = lr.Contains(Event.current.mousePosition);
                    CuteUI.Box(lr, 6, hover ? CuteUI.Paper : CuteUI.Paper2, CuteUI.Line, 1);
                    CuteUI.Label(lr.x + 7, lr.center.y, t, CuteUI.Interact, true);
                    if (CuteUI.Hit(lr, GUIContent.none, GUIStyle.none)) Application.OpenURL(source.url);
                    y += 18;
                }
            }
            GUI.EndGroup();
        }
    }
}
