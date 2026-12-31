using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace DesktopDragon3D
{
    internal static class ChatTimes
    {
        public static string Short(DateTime utc)
        {
            DateTime t = utc.ToLocalTime(), now = DateTime.Now;
            if (t.Date == now.Date) return t.ToString("HH:mm");
            if (t.Date == now.Date.AddDays(-1)) return "Hôm qua";
            return t.ToString(t.Year == now.Year ? "dd/MM" : "dd/MM/yy");
        }

        public static string Day(DateTime utc)
        {
            DateTime t = utc.ToLocalTime(), now = DateTime.Now;
            if (t.Date == now.Date) return "Hôm nay";
            if (t.Date == now.Date.AddDays(-1)) return "Hôm qua";
            return t.ToString("dd/MM/yyyy");
        }

        public static string Presence(FriendContact f)
        {
            if (f.Gone) return "Không còn là bạn bè";
            if (f.IsOnline) return "● Đang hoạt động";
            if (f.LastSeenUtc == DateTime.MinValue) return "Chưa hoạt động";
            double minutes = (DateTime.UtcNow - f.LastSeenUtc).TotalMinutes;
            if (minutes < 60) return "Hoạt động " + Math.Max(1, (int)minutes) + " phút trước";
            if (minutes < 60 * 24) return "Hoạt động " + (int)(minutes / 60) + " giờ trước";
            return "Hoạt động " + (int)(minutes / 1440) + " ngày trước";
        }
    }

    // =========================================================================
    // LEFT SIDE: WAITING REQUESTS, THEN ALL CONVERSATIONS, NEWEST FIRST
    // =========================================================================
    internal sealed class ConversationList : DarkScroll
    {
        private readonly FriendHub _hub;
        private readonly MascotAvatars _avatars;
        private readonly List<ChatThread> _order = new List<ChatThread>();

        public ChatThread Chosen;
        public FriendRequest ChosenRequest;
        public event Action<ChatThread> ThreadClicked;
        public event Action<FriendRequest> RequestClicked;

        public ConversationList(FriendHub hub, MascotAvatars avatars)
        {
            _hub = hub;
            _avatars = avatars;
            BackColor = UiKit.Panel;
            AccessibleName = "Danh sách trò chuyện";
        }

        private static int RowH { get { return UiKit.U(60); } }
        private static int HeadH { get { return UiKit.U(28); } }

        public void Reload()
        {
            _order.Clear();
            _order.AddRange(_hub.Threads);
            _order.Sort(delegate(ChatThread a, ChatThread b) { return b.LastUtc.CompareTo(a.LastUtc); });
            int n = _hub.Requests.Count;
            ContentHeight = (n > 0 ? HeadH + n * RowH : 0) + HeadH + _order.Count * RowH + UiKit.U(6);
            Invalidate();
        }

        protected override void PaintContent(Graphics g, int y)
        {
            if (_hub.Requests.Count > 0)
            {
                y = PaintHead(g, y, "LỜI MỜI KẾT BẠN");
                foreach (FriendRequest r in _hub.Requests)
                {
                    Rectangle row = PaintRow(g, y, r == ChosenRequest);
                    _avatars.Draw(g, row.X + UiKit.U(8), row.Y + UiKit.U(9), UiKit.U(40), r.Mascot, r.Star, false);
                    PaintTexts(g, row, r.Name, "Muốn kết bạn với bạn", ChatTimes.Short(r.Utc), true, 1);
                    y += RowH;
                }
            }
            y = PaintHead(g, y, "TRÒ CHUYỆN");
            foreach (ChatThread t in _order)
            {
                if (y > Height) break;
                if (y + RowH > 0)
                {
                    Rectangle row = PaintRow(g, y, t == Chosen);
                    int size = UiKit.U(40), ax = row.X + UiKit.U(8), ay = row.Y + UiKit.U(9);
                    if (t.Group != null) MascotAvatars.DrawGroup(g, ax, ay, size, t.Title);
                    else _avatars.Draw(g, ax, ay, size, t.Friend.Mascot, t.Friend.Star, t.Friend.IsOnline);
                    PaintTexts(g, row, t.Title, Preview(t), ChatTimes.Short(t.LastUtc), t.Unread > 0, t.Unread);
                }
                y += RowH;
            }
            if (_order.Count == 0)
                TextRenderer.DrawText(g, "Chưa có cuộc trò chuyện nào.\nHãy sao chép mã kết bạn ở trên để mời bạn bè!", UiKit.Text(12.5f),
                    new Rectangle(UiKit.U(12), y + UiKit.U(6), Width - UiKit.U(24), UiKit.U(54)), UiKit.Quiet, TextFormatFlags.WordBreak | TextFormatFlags.NoPadding);
        }

        private int PaintHead(Graphics g, int y, string text)
        {
            TextRenderer.DrawText(g, text, UiKit.Text(11f, true), new Rectangle(UiKit.U(12), y, Width - UiKit.U(20), HeadH), UiKit.GoldSoft, TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            return y + HeadH;
        }

        private Rectangle PaintRow(Graphics g, int y, bool chosen)
        {
            Rectangle row = new Rectangle(UiKit.U(6), y + UiKit.U(1), Width - UiKit.U(16), RowH - UiKit.U(3));
            if (chosen)
            {
                UiKit.PaintCard(g, row, UiKit.U(9), Color.FromArgb(66, 48, 32), Color.FromArgb(165, UiKit.GoldSoft), 1.2f);
            }
            else if (row.Contains(Mouse))
            {
                UiKit.FillRound(g, row, UiKit.U(9), UiKit.Card);
            }
            return row;
        }

        private static void PaintTexts(Graphics g, Rectangle row, string name, string below, string time, bool strong, int count)
        {
            int left = row.X + UiKit.U(56), right = row.Right - UiKit.U(8);
            const TextFormatFlags flags = TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine;
            int timeW = TextRenderer.MeasureText(g, time, UiKit.Text(11f), Size.Empty, TextFormatFlags.NoPadding).Width;
            TextRenderer.DrawText(g, time, UiKit.Text(11f), new Point(right - timeW, row.Y + UiKit.U(11)), UiKit.Quiet, TextFormatFlags.NoPadding);
            TextRenderer.DrawText(g, name, UiKit.Text(13.5f, true), new Rectangle(left, row.Y + UiKit.U(8), right - timeW - left - UiKit.U(6), UiKit.U(20)), UiKit.White, flags);
            TextRenderer.DrawText(g, below, UiKit.Text(12f, strong), new Rectangle(left, row.Y + UiKit.U(30), right - left - (count > 0 ? UiKit.U(30) : 0), UiKit.U(18)), strong ? UiKit.White : UiKit.Quiet, flags);
            UiKit.Badge(g, right, row.Y + UiKit.U(39), count);
        }

        private static string Preview(ChatThread t)
        {
            if (t.Lines.Count == 0) return "";
            ChatLine l = t.Lines[t.Lines.Count - 1];
            string text;
            if (l.Kind == ChatLineKind.RoomInvite) text = "Lời mời vào phòng đấu";
            else if (l.Kind == ChatLineKind.Image) text = "[Hình ảnh]";
            else if (l.Kind == ChatLineKind.Sticker)
            {
                DragonStickerDef st = DragonStickerBook.Find(l.Text);
                text = st != null ? "[Sticker: " + st.Title + "]" : DragonStickerBook.PreviewLabel(l.Text);
            }
            else
            {
                text = OnlineGifService.PreviewLabel(l.Text).Replace('\n', ' ');
            }
            if (l.IsMine) return "Bạn: " + text;
            return t.Group != null && l.Kind != ChatLineKind.Note ? l.FromName + ": " + text : text;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            Cursor = At(e.Y) != null ? Cursors.Hand : Cursors.Default;
        }

        protected override void OnPressed(MouseEventArgs e)
        {
            object hit = At(e.Y);
            if (hit is FriendRequest && RequestClicked != null) RequestClicked((FriendRequest)hit);
            if (hit is ChatThread && ThreadClicked != null) ThreadClicked((ChatThread)hit);
        }

        private object At(int mouseY)
        {
            int y = mouseY + Scroll;
            int n = _hub.Requests.Count;
            if (n > 0)
            {
                y -= HeadH;
                if (y < 0) return null;
                if (y < n * RowH) return _hub.Requests[y / RowH];
                y -= n * RowH;
            }
            y -= HeadH;
            return y >= 0 && y < _order.Count * RowH ? _order[y / RowH] : null;
        }
    }

    // =========================================================================
    // THE MESSAGES OF ONE CONVERSATION (SUPPORTS ANIMATED ONLINE GIFS & IMAGES!)
    // =========================================================================
    internal sealed class ChatView : DarkScroll
    {
        private sealed class Piece
        {
            public ChatLine Line;
            public int Y;
            public int Height;
            public string Day;              // a date above it
            public bool ShowName;           // first of several by the same person in a group
            public string Below;            // what became of the user's own message
            public Rectangle Bubble;        // from the top of the content
            public Rectangle Join;          // button of an invite
            public Rectangle MediaBox;      // relative to Bubble
            public Size Text;
            public string GifUrl;
            public bool IsRemoteSticker;
            public DragonStickerDef Sticker;
            public bool IsImage;
            public bool NaturalLoaded;
        }

        public const int InviteMinutes = 60;
        private const TextFormatFlags Wrap = TextFormatFlags.WordBreak | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.TextBoxControl;

        private readonly DragonAssetBundle _assets;
        private readonly List<Piece> _pieces = new List<Piece>();
        private readonly Timer _animTimer;
        private ChatThread _thread;
        private bool _hasAnimated;

        public event Action<string> JoinRoomClicked;

        public ChatView(DragonAssetBundle assets)
        {
            _assets = assets;
            BackColor = Color.FromArgb(17, 14, 27);
            AccessibleName = "Tin nhắn";

            _animTimer = new Timer { Interval = 55 };
            _animTimer.Tick += delegate
            {
                if (Visible && _hasAnimated) Invalidate();
            };
            VisibleChanged += delegate { UpdateTimerState(); };
            OnlineGifService.MediaUpdated += OnMediaUpdated;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                OnlineGifService.MediaUpdated -= OnMediaUpdated;
                _animTimer.Dispose();
            }
            base.Dispose(disposing);
        }

        private void OnMediaUpdated()
        {
            if (IsDisposed) return;
            if (InvokeRequired)
            {
                try { BeginInvoke(new Action(OnMediaUpdated)); } catch { }
                return;
            }
            if (_thread == null) return;
            bool needRelayout = false;
            foreach (Piece p in _pieces)
            {
                if (p.GifUrl != null && !p.NaturalLoaded)
                {
                    AnimatedGifReel reel = OnlineGifService.GetOrLoadReel(p.GifUrl, 196);
                    if (reel != null && reel.Frames != null && reel.Frames.Length > 0)
                    {
                        needRelayout = true;
                        break;
                    }
                }
            }
            if (needRelayout)
            {
                bool follow = IsAtEnd;
                Arrange();
                if (follow) Scroll = MaxScroll;
            }
            if (Visible) Invalidate();
        }

        private void UpdateTimerState()
        {
            _animTimer.Enabled = Visible && _hasAnimated;
        }

        public void Show(ChatThread thread)
        {
            bool other = thread != _thread;
            bool follow = other || IsAtEnd || (thread.Lines.Count > 0 && thread.Lines[thread.Lines.Count - 1].IsMine && _pieces.Count > 0 && _pieces[_pieces.Count - 1].Line != thread.Lines[thread.Lines.Count - 1]);
            _thread = thread;
            Arrange();
            if (follow) Scroll = MaxScroll;
            Invalidate();
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            if (_thread == null) return;
            bool follow = IsAtEnd;
            Arrange();
            if (follow) Scroll = MaxScroll;
        }

        internal static Size FitGifBox(string gifUrl, bool isSticker, AnimatedGifReel reel, int maxW, int maxH, out bool loaded)
        {
            loaded = reel != null && reel.Frames != null && reel.Frames.Length > 0;
            if (isSticker || (gifUrl != null && gifUrl.IndexOf("notoemoji", StringComparison.OrdinalIgnoreCase) >= 0))
            {
                int eq = Math.Min(maxH, UiKit.U(124));
                return new Size(eq, eq);
            }
            if (!loaded) return new Size(Math.Min(maxW, UiKit.U(176)), Math.Min(maxH, UiKit.U(126)));
            Size nat = reel.NaturalSize.Width > 0 ? reel.NaturalSize : reel.Frames[0].Size;
            float scale = Math.Min(1.38f, Math.Min(maxW / (float)Math.Max(1, nat.Width), maxH / (float)Math.Max(1, nat.Height)));
            int w = Math.Max(UiKit.U(104), Math.Min(maxW, (int)Math.Round(nat.Width * scale)));
            int h = Math.Max(UiKit.U(80), Math.Min(maxH, (int)Math.Round(nat.Height * scale)));
            return new Size(w, h);
        }

        private void Arrange()
        {
            _pieces.Clear();
            _hasAnimated = false;
            if (_thread == null) { ContentHeight = 0; UpdateTimerState(); return; }

            int y = UiKit.U(10), gap = UiKit.U(4), side = UiKit.U(14);
            int most = Math.Max(UiKit.U(140), (int)(Width * 0.70f));
            ChatLine before = null;
            ChatLine lastMine = _thread.Lines.FindLast(delegate(ChatLine l) { return l.IsMine; });

            foreach (ChatLine line in _thread.Lines)
            {
                Piece p = new Piece { Line = line, Y = y };
                if (before == null || before.Utc.ToLocalTime().Date != line.Utc.ToLocalTime().Date) p.Day = ChatTimes.Day(line.Utc);
                bool follows = p.Day == null && before != null && before.Kind != ChatLineKind.Note && before.FromCode == line.FromCode && (line.Utc - before.Utc).TotalMinutes < 5;
                if (p.Day != null) y += UiKit.U(30);
                else if (!follows) y += UiKit.U(8);

                if (line.Kind == ChatLineKind.Note)
                {
                    p.Text = TextRenderer.MeasureText(line.Text, UiKit.Text(12f), new Size(Math.Max(80, Width - UiKit.U(60)), int.MaxValue), Wrap);
                    p.Bubble = new Rectangle((Width - p.Text.Width) / 2, y, p.Text.Width, p.Text.Height);
                    y += p.Text.Height + UiKit.U(8);
                }
                else
                {
                    p.ShowName = _thread.Group != null && !line.IsMine && !follows;
                    if (p.ShowName) y += UiKit.U(18);
                    int timeW = UiKit.U(40), padX = UiKit.U(12), padY = UiKit.U(8);

                    DragonStickerDef parsedSticker = null;
                    string parsedGifUrl = null;

                    if (line.Kind == ChatLineKind.RoomInvite)
                    {
                        p.Bubble = new Rectangle(0, y, UiKit.U(236), UiKit.U(line.IsMine ? 60 : 98));
                        if (!line.IsMine) p.Join = new Rectangle(padX, y + UiKit.U(58), p.Bubble.Width - padX * 2, UiKit.U(30));
                    }
                    else if (line.Kind == ChatLineKind.Image)
                    {
                        p.IsImage = true;
                        ChatImageCache.Entry img = ChatImageCache.Get(line.Id.ToString("N"), line.Text, Math.Min(most - UiKit.U(14), UiKit.U(236)), UiKit.U(176));
                        int iw = img != null ? img.ThumbSize.Width : UiKit.U(176);
                        int ih = img != null ? img.ThumbSize.Height : UiKit.U(116);
                        p.MediaBox = new Rectangle(UiKit.U(5), UiKit.U(5), iw, ih);
                        p.Bubble = new Rectangle(0, y, iw + UiKit.U(10), ih + UiKit.U(25));
                    }
                    else if (line.Kind == ChatLineKind.Sticker || DragonStickerBook.TryParse(line.Text, out parsedSticker))
                    {
                        p.Sticker = parsedSticker ?? DragonStickerBook.Find(line.Text) ?? DragonStickerBook.All[0];
                        _hasAnimated = true;
                        int sq = UiKit.U(112);
                        p.MediaBox = new Rectangle(UiKit.U(6), UiKit.U(4), sq, sq);
                        p.Bubble = new Rectangle(0, y, sq + UiKit.U(12), sq + UiKit.U(24));
                    }
                    else if (OnlineGifService.TryParseMedia(line.Text, out parsedGifUrl, out p.IsRemoteSticker))
                    {
                        p.GifUrl = parsedGifUrl;
                        _hasAnimated = true;
                        AnimatedGifReel reel = OnlineGifService.GetOrLoadReel(parsedGifUrl, 210);
                        Size gsz = FitGifBox(parsedGifUrl, p.IsRemoteSticker, reel, Math.Min(most - UiKit.U(14), UiKit.U(220)), UiKit.U(168), out p.NaturalLoaded);
                        p.MediaBox = new Rectangle(UiKit.U(4), UiKit.U(4), gsz.Width, gsz.Height);
                        p.Bubble = new Rectangle(0, y, gsz.Width + UiKit.U(8), gsz.Height + UiKit.U(24));
                    }
                    else
                    {
                        p.Text = TextRenderer.MeasureText(line.Text, UiKit.Text(14f), new Size(Math.Max(60, most - padX * 2 - timeW), int.MaxValue), Wrap);
                        p.Bubble = new Rectangle(0, y, p.Text.Width + padX * 2 + timeW, p.Text.Height + padY * 2);
                    }

                    p.Bubble.X = line.IsMine ? Width - side - p.Bubble.Width : side;
                    p.Join.X += p.Bubble.X;
                    y += p.Bubble.Height + gap;
                    if (line == lastMine || line.Failed) p.Below = Status(line);
                    if (p.Below != null) y += UiKit.U(17);
                }
                p.Height = y - p.Y;
                _pieces.Add(p);
                before = line;
            }
            ContentHeight = y + UiKit.U(10);
            UpdateTimerState();
        }

        private static string Status(ChatLine l)
        {
            if (l.Failed) return "Không gửi được";
            if (l.Got > 0) return l.Wanted > 1 ? "✓ Đã nhận " + l.Got + "/" + l.Wanted + " người" : "✓ Đã nhận";
            return l.Sent ? "Đã gửi" : "Đang gửi...";
        }

        private static bool IsOver(ChatLine invite)
        {
            return (DateTime.UtcNow - invite.Utc).TotalMinutes > InviteMinutes;
        }

        protected override void PaintContent(Graphics g, int top)
        {
            int nowMs = OnlineGifService.NowTickMs;
            int stickerTick = DragonStickerBook.CurrentTick;

            foreach (Piece p in _pieces)
            {
                if (top + p.Y > Height) break;
                if (top + p.Y + p.Height < 0) continue;
                ChatLine line = p.Line;
                Rectangle b = p.Bubble;
                b.Y += top;

                if (p.Day != null)
                {
                    Size dsz = TextRenderer.MeasureText(g, p.Day, UiKit.Text(11f, true), Size.Empty, TextFormatFlags.NoPadding);
                    Rectangle pill = new Rectangle((Width - dsz.Width - UiKit.U(22)) / 2, top + p.Y + UiKit.U(3), dsz.Width + UiKit.U(22), UiKit.U(20));
                    UiKit.FillRound(g, pill, pill.Height / 2f, Color.FromArgb(30, 26, 48));
                    UiKit.StrokeRound(g, pill, pill.Height / 2f, Color.FromArgb(72, 64, 102), 1f);
                    TextRenderer.DrawText(g, p.Day, UiKit.Text(11f, true), pill, UiKit.Quiet, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
                }

                if (line.Kind == ChatLineKind.Note)
                {
                    TextRenderer.DrawText(g, line.Text, UiKit.Text(12f), b, UiKit.Quiet, Wrap | TextFormatFlags.HorizontalCenter);
                    continue;
                }

                if (p.ShowName)
                    TextRenderer.DrawText(g, line.FromName, UiKit.Text(12f, true), new Point(b.X + UiKit.U(4), b.Y - UiKit.U(18)), NameColor(line.FromCode), TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);

                bool floatingSticker = p.Sticker != null || p.IsRemoteSticker;
                bool mediaCard = p.IsImage || (p.GifUrl != null && !p.IsRemoteSticker);
                bool hoverMedia = (p.IsImage || p.GifUrl != null) && b.Contains(Mouse);

                if (floatingSticker)
                {
                    // Transparent TikTok Stickers & 3D Animated Emojis float frameless over the dark glass!
                    if (hoverMedia)
                        UiKit.FillRound(g, b, UiKit.U(14), Color.FromArgb(26, 86, 198, 255));
                }
                else if (line.IsMine && !mediaCard)
                {
                    using (GraphicsPath bp = UiDraw.RoundRect(b.X + 0.5f, b.Y + 0.5f, b.Width - 1.5f, b.Height - 1.5f, UiKit.U(13)))
                    using (LinearGradientBrush br = new LinearGradientBrush(b, Color.FromArgb(88, 56, 198), Color.FromArgb(38, 92, 196), LinearGradientMode.Horizontal))
                    using (Pen pen = new Pen(Color.FromArgb(165, 130, 195, 255), 1.1f))
                    {
                        g.FillPath(br, bp);
                        g.DrawPath(pen, bp);
                    }
                }
                else
                {
                    Color fill = mediaCard ? Color.FromArgb(22, 27, 48) : Color.FromArgb(30, 37, 66);
                    Color rim = hoverMedia ? UiKit.Cyan : Color.FromArgb(120, 76, 90, 146);
                    UiKit.PaintCard(g, b, UiKit.U(13), fill, rim, hoverMedia ? 1.5f : 1f);
                }

                int padX = UiKit.U(12);
                if (line.Kind == ChatLineKind.RoomInvite)
                {
                    TextRenderer.DrawText(g, line.IsMine ? "⚔ Đã mời vào phòng đấu" : "⚔ Mời bạn vào phòng đấu", UiKit.Text(13f, true), new Point(b.X + padX, b.Y + UiKit.U(9)), UiKit.Gold, TextFormatFlags.NoPadding);
                    TextRenderer.DrawText(g, "Mã phòng: " + RoomKeys.Show(line.Text), UiKit.Text(13f), new Point(b.X + padX, b.Y + UiKit.U(31)), UiKit.White, TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
                    if (!line.IsMine)
                    {
                        Rectangle j = p.Join;
                        j.Y += top;
                        bool over = IsOver(line);
                        UiKit.FillRound(g, j, UiKit.U(7), over ? UiKit.Plain : j.Contains(Mouse) ? UiKit.Mix(UiKit.Go, Color.White, 0.14f) : UiKit.Go);
                        if (!over) UiKit.StrokeRound(g, j, UiKit.U(7), Color.FromArgb(160, 130, 255, 195), 1f);
                        TextRenderer.DrawText(g, over ? "Lời mời đã hết hạn" : "Vào phòng ngay", UiKit.Text(13f, true), j, over ? UiKit.Quiet : Color.White, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
                    }
                }
                else if (p.IsImage)
                {
                    Rectangle mrc = new Rectangle(b.X + p.MediaBox.X, b.Y + p.MediaBox.Y, p.MediaBox.Width, p.MediaBox.Height);
                    ChatImageCache.Entry img = ChatImageCache.Get(line.Id.ToString("N"), line.Text, mrc.Width, mrc.Height);
                    if (img != null && img.Thumb != null)
                    {
                        g.DrawImage(img.Thumb, mrc);
                    }
                    else
                    {
                        UiKit.FillRound(g, mrc, UiKit.U(8), UiKit.Surface);
                        TextRenderer.DrawText(g, "Không đọc được ảnh", UiKit.Text(12f), mrc, UiKit.Quiet, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
                    }
                }
                else if (p.Sticker != null)
                {
                    Rectangle mrc = new Rectangle(b.X + p.MediaBox.X, b.Y + p.MediaBox.Y, p.MediaBox.Width, p.MediaBox.Height);
                    DragonStickerBook.DrawAnimated(g, _assets, p.Sticker, mrc, stickerTick);
                }
                else if (p.GifUrl != null)
                {
                    Rectangle mrc = new Rectangle(b.X + p.MediaBox.X, b.Y + p.MediaBox.Y, p.MediaBox.Width, p.MediaBox.Height);
                    DrawOnlineGifBox(g, p.GifUrl, p.IsRemoteSticker, mrc, nowMs);
                }
                else
                {
                    TextRenderer.DrawText(g, line.Text, UiKit.Text(14f), new Rectangle(b.X + padX, b.Y + UiKit.U(8), p.Text.Width, p.Text.Height), UiKit.White, Wrap);
                }

                string time = line.Utc.ToLocalTime().ToString("HH:mm");
                int tw = TextRenderer.MeasureText(g, time, UiKit.Text(11f), Size.Empty, TextFormatFlags.NoPadding).Width;
                int ty = line.Kind == ChatLineKind.RoomInvite ? b.Y + UiKit.U(33) : b.Bottom - UiKit.U(19);
                TextRenderer.DrawText(g, time, UiKit.Text(11f), new Point(b.Right - tw - UiKit.U(9), ty), Color.FromArgb(204, 196, 222), TextFormatFlags.NoPadding);

                if (p.Below != null)
                    TextRenderer.DrawText(g, p.Below, UiKit.Text(11f), new Rectangle(b.Right - UiKit.U(220), b.Bottom + UiKit.U(2), UiKit.U(218), UiKit.U(16)), line.Failed ? UiKit.Bad : UiKit.Quiet, TextFormatFlags.Right | TextFormatFlags.NoPadding);
            }
        }

        internal static void DrawOnlineGifBox(Graphics g, string gifUrl, bool isSticker, Rectangle mrc, int nowMs)
        {
            AnimatedGifReel reel = OnlineGifService.GetOrLoadReel(gifUrl, 210);
            Bitmap frame = reel != null ? reel.FrameAt(nowMs) : null;
            bool transparentMode = isSticker || (gifUrl != null && gifUrl.IndexOf("notoemoji", StringComparison.OrdinalIgnoreCase) >= 0);

            if (frame != null)
            {
                GraphicsState st = g.Save();
                using (GraphicsPath clip = UiDraw.RoundRect(mrc.X, mrc.Y, mrc.Width, mrc.Height, UiKit.U(10)))
                {
                    if (!transparentMode)
                    {
                        using (SolidBrush bg = new SolidBrush(Color.FromArgb(11, 14, 26))) g.FillPath(bg, clip);
                        g.SetClip(clip);
                    }
                    InterpolationMode prev = g.InterpolationMode;
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    float scale = transparentMode
                        ? Math.Min((mrc.Width - 4f) / frame.Width, (mrc.Height - 4f) / frame.Height)
                        : Math.Max((float)mrc.Width / frame.Width, (float)mrc.Height / frame.Height);
                    float dw = frame.Width * scale, dh = frame.Height * scale;
                    g.DrawImage(frame, mrc.X + (mrc.Width - dw) * 0.5f, mrc.Y + (mrc.Height - dh) * 0.5f, dw, dh);
                    g.InterpolationMode = prev;
                }
                g.Restore(st);
                if (!transparentMode) UiKit.StrokeRound(g, mrc, UiKit.U(10), Color.FromArgb(85, 130, 180, 255), 1f);
            }
            else
            {
                int pulse = 36 + (int)(22 * Math.Sin(nowMs * 0.008));
                UiKit.FillRound(g, mrc, UiKit.U(10), Color.FromArgb(20, 25, 44));
                UiKit.FillRound(g, new Rectangle(mrc.X + 4, mrc.Y + 4, mrc.Width - 8, mrc.Height - 8), UiKit.U(8), Color.FromArgb(pulse, 86, 198, 255));
                string msg = (reel != null && reel.Failed) ? (transparentMode ? "Sticker" : "GIF") : "Đang tải...";
                TextRenderer.DrawText(g, msg, UiKit.Text(11.5f, true), mrc, UiKit.Cyan, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            }

            if (!transparentMode)
            {
                Rectangle tag = new Rectangle(mrc.Right - UiKit.U(33), mrc.Y + UiKit.U(6), UiKit.U(28), UiKit.U(16));
                UiKit.FillRound(g, tag, UiKit.U(5), Color.FromArgb(200, 11, 14, 28));
                UiKit.StrokeRound(g, tag, UiKit.U(5), Color.FromArgb(175, 56, 226, 255), 1f);
                TextRenderer.DrawText(g, "GIF", UiKit.Text(9.5f, true), tag, UiKit.Cyan, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            }
        }

        // Everybody in a group keeps one colour.
        private static readonly Color[] NameColors = new Color[]
        {
            Color.FromArgb(126, 214, 255), Color.FromArgb(255, 178, 120), Color.FromArgb(150, 232, 160), Color.FromArgb(232, 164, 255), Color.FromArgb(255, 214, 110), Color.FromArgb(255, 150, 176)
        };

        private static Color NameColor(string code)
        {
            int sum = 0;
            foreach (char c in code) sum = sum * 31 + c;
            return NameColors[(sum & 0x7FFFFFFF) % NameColors.Length];
        }

        private Piece At(Point p)
        {
            Point inside = new Point(p.X, p.Y + Scroll);
            return _pieces.Find(delegate(Piece x) { return x.Line.Kind != ChatLineKind.Note && x.Bubble.Contains(inside); });
        }

        private bool IsOnJoin(Piece hit, Point p)
        {
            return hit != null && hit.Join.Contains(new Point(p.X, p.Y + Scroll)) && !hit.Line.IsMine && !IsOver(hit.Line);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            Piece hit = At(e.Location);
            bool clickable = IsOnJoin(hit, e.Location) || (hit != null && (hit.IsImage || hit.GifUrl != null));
            Cursor = clickable ? Cursors.Hand : Cursors.Default;
        }

        protected override void OnPressed(MouseEventArgs e)
        {
            Piece hit = At(e.Location);
            if (hit == null) return;
            string sender = hit.Line.IsMine ? "Bạn" : hit.Line.FromName;

            if (e.Button == MouseButtons.Left)
            {
                if (IsOnJoin(hit, e.Location) && JoinRoomClicked != null) JoinRoomClicked(hit.Line.Text);
                else if (hit.IsImage) ImagePreviewForm.ShowImage(FindForm(), hit.Line.Text, sender);
                else if (hit.GifUrl != null) ImagePreviewForm.ShowOnlineGif(FindForm(), hit.GifUrl, sender);
                return;
            }

            if (e.Button != MouseButtons.Right) return;
            ContextMenuStrip menu = UiKit.Menu();
            if (hit.IsImage)
            {
                menu.Items.Add("Xem ảnh lớn").Click += delegate { ImagePreviewForm.ShowImage(FindForm(), hit.Line.Text, sender); };
                menu.Items.Add("Sao chép ảnh").Click += delegate
                {
                    ChatImageCache.Entry ent = ChatImageCache.Get(hit.Line.Id.ToString("N"), hit.Line.Text, 240, 180);
                    if (ent != null) ImagePreviewForm.CopyImage(ent.Full);
                };
                menu.Items.Add("Lưu ảnh...").Click += delegate
                {
                    ChatImageCache.Entry ent = ChatImageCache.Get(hit.Line.Id.ToString("N"), hit.Line.Text, 240, 180);
                    if (ent != null) ImagePreviewForm.SaveImage(FindForm(), ent.Full);
                };
            }
            else if (hit.GifUrl != null)
            {
                menu.Items.Add("Phóng to GIF").Click += delegate { ImagePreviewForm.ShowOnlineGif(FindForm(), hit.GifUrl, sender); };
                menu.Items.Add("Sao chép liên kết GIF").Click += delegate { FriendsForm.Copy(hit.GifUrl); };
            }
            else
            {
                menu.Items.Add(hit.Line.Kind == ChatLineKind.RoomInvite ? "Sao chép mã phòng" : "Sao chép tin nhắn").Click += delegate { FriendsForm.Copy(hit.Line.Text); };
            }
            menu.Show(this, e.Location);
        }
    }

    // =========================================================================
    // A LIST OF PEOPLE TO TICK, OR WITH ONE BUTTON EACH
    // =========================================================================
    internal sealed class PeopleRows : DarkScroll
    {
        public sealed class Row
        {
            public object Tag;
            public string Name;
            public string Below;
            public MascotKind Mascot;
            public int Star = 1;
            public bool NoPicture;
            public string Action;           // text of its button, or null
        }

        private readonly MascotAvatars _avatars;
        private List<Row> _rows = new List<Row>();
        public readonly HashSet<object> Ticked = new HashSet<object>();
        public bool CanTick;
        public string WhenEmpty = "";
        public event Action TicksChanged;
        public event Action<object> ActionClicked;

        public PeopleRows(MascotAvatars avatars) { _avatars = avatars; }

        private static int RowH { get { return UiKit.U(48); } }

        public void SetRows(List<Row> rows)
        {
            _rows = rows;
            ContentHeight = rows.Count * RowH;
            Invalidate();
        }

        private Rectangle ActionBox(int y)
        {
            return new Rectangle(Width - UiKit.U(108), y + UiKit.U(10), UiKit.U(92), UiKit.U(28));
        }

        protected override void PaintContent(Graphics g, int y)
        {
            const TextFormatFlags flags = TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine;
            if (_rows.Count == 0)
                TextRenderer.DrawText(g, WhenEmpty, UiKit.Text(13f), new Rectangle(UiKit.U(12), UiKit.U(12), Width - UiKit.U(24), Height - UiKit.U(20)), UiKit.Quiet, TextFormatFlags.WordBreak | TextFormatFlags.NoPadding);
            foreach (Row r in _rows)
            {
                Rectangle row = new Rectangle(UiKit.U(4), y + UiKit.U(2), Width - UiKit.U(14), RowH - UiKit.U(4));
                if (CanTick && row.Contains(Mouse)) UiKit.FillRound(g, row, UiKit.U(8), UiKit.Card);
                int x = UiKit.U(12);
                if (CanTick)
                {
                    bool on = Ticked.Contains(r.Tag);
                    Rectangle box = new Rectangle(x, y + UiKit.U(15), UiKit.U(18), UiKit.U(18));
                    UiKit.FillRound(g, box, UiKit.U(5), on ? Color.FromArgb(34, 154, 108) : Color.FromArgb(58, 52, 82));
                    UiKit.StrokeRound(g, box, UiKit.U(5), on ? Color.FromArgb(150, 140, 255, 200) : Color.FromArgb(120, 96, 86, 134), 1f);
                    if (on)
                    {
                        using (Pen tick = new Pen(Color.White, UiKit.Scale * 2f))
                            g.DrawLines(tick, new Point[] { new Point(box.X + UiKit.U(4), box.Y + UiKit.U(9)), new Point(box.X + UiKit.U(8), box.Y + UiKit.U(13)), new Point(box.X + UiKit.U(14), box.Y + UiKit.U(5)) });
                    }
                    x += UiKit.U(28);
                }
                if (!r.NoPicture)
                {
                    _avatars.Draw(g, x, y + UiKit.U(8), UiKit.U(32), r.Mascot, r.Star, false);
                    x += UiKit.U(42);
                }
                int right = r.Action != null ? ActionBox(y).X - UiKit.U(8) : Width - UiKit.U(14);
                bool two = !string.IsNullOrEmpty(r.Below);
                TextRenderer.DrawText(g, r.Name, UiKit.Text(13f, true), new Rectangle(x, y + UiKit.U(two ? 6 : 14), right - x, UiKit.U(19)), UiKit.White, flags);
                if (two) TextRenderer.DrawText(g, r.Below, UiKit.Text(12f), new Rectangle(x, y + UiKit.U(25), right - x, UiKit.U(17)), UiKit.Quiet, flags);
                if (r.Action != null)
                {
                    Rectangle a = ActionBox(y);
                    bool hot = a.Contains(Mouse);
                    UiKit.FillRound(g, a, UiKit.U(7), hot ? UiKit.Mix(UiKit.Plain, Color.White, 0.14f) : UiKit.Plain);
                    UiKit.StrokeRound(g, a, UiKit.U(7), hot ? UiKit.GoldSoft : Color.FromArgb(88, 78, 122), 1f);
                    TextRenderer.DrawText(g, r.Action, UiKit.Text(12f, true), a, Color.White, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
                }
                y += RowH;
            }
        }

        private Row At(Point p)
        {
            int i = (p.Y + Scroll) / RowH;
            return p.Y >= 0 && i < _rows.Count ? _rows[i] : null;
        }

        private bool IsOnAction(Row r, Point p)
        {
            return r != null && r.Action != null && ActionBox(_rows.IndexOf(r) * RowH - Scroll).Contains(p);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            Row r = At(e.Location);
            Cursor = r != null && (CanTick || IsOnAction(r, e.Location)) ? Cursors.Hand : Cursors.Default;
        }

        protected override void OnPressed(MouseEventArgs e)
        {
            Row r = At(e.Location);
            if (r == null || e.Button != MouseButtons.Left) return;
            if (CanTick)
            {
                if (!Ticked.Remove(r.Tag)) Ticked.Add(r.Tag);
                Invalidate();
                if (TicksChanged != null) TicksChanged();
            }
            else if (IsOnAction(r, e.Location) && ActionClicked != null) ActionClicked(r.Tag);
        }
    }

    // =========================================================================
    // THE WINDOW: PEOPLE ON THE LEFT, ONE PAGE ON THE RIGHT
    // =========================================================================
    internal sealed class FriendsForm : Form
    {
        private enum Page { Chat, Request, AddFriend, NewGroup, Members, AddMembers, Confirm }

        private readonly DragonStateData _state;
        private readonly FriendHub _hub;
        private readonly DragonRoomManager _room;
        private readonly MascotAvatars _avatars;
        private StickerPickerPopup _gifPopup;
        private Page _page;
        private ChatThread _thread;
        private FriendRequest _request;

        private readonly Panel _header = new Panel();
        private Label _title;
        private Button _btnTikTok;
        private Button _btnArena;
        private Button _btnClose;

        private readonly Panel _side = new Panel();
        private readonly Panel _meCard = new Panel();
        private Label _myName;
        private Label _online;
        private CueTextBox _nameBox;
        private Button _btnName;
        private Button _btnCopy;
        private Button _btnAdd;
        private Button _btnGroup;
        private ConversationList _list;
        private SwitchRow _notify;

        private readonly Panel _chatPage = new Panel();
        private readonly Panel _chatHead = new Panel();
        private Button _btnInvite;
        private Button _btnMore;
        private ChatView _view;
        private ChatComposerBar _composer;
        private Label _closed;

        private readonly Panel _requestPage = new Panel();
        private Label _requestText;
        private Button _btnAccept;
        private Button _btnDecline;
        private Button _btnBlock;

        private readonly Panel _addPage = new Panel();
        private Label _myCode;
        private Button _btnCopyBig;
        private CueTextBox _codeBox;
        private Button _btnAsk;
        private Label _askResult;
        private PeopleRows _sentRows;

        // Making a group, its members, and adding some are one page with other texts.
        private readonly Panel _groupPage = new Panel();
        private Label _groupTitle;
        private CueTextBox _groupName;
        private Button _btnRename;
        private Label _groupHint;
        private PeopleRows _groupRows;
        private Button _btnGroupMain;
        private Button _btnGroupBack;

        private readonly Panel _confirmPage = new Panel();
        private Label _confirmTitle;
        private Label _confirmText;
        private Button _btnYes;
        private Button _btnNo;
        private Action _whenYes;
        private Action _whenNo;

        public event Action OpenArenaRequested;
        public event Action OpenTikTokRequested;
        public event Action ProfileChanged;

        public FriendsForm(DragonStateData state, FriendHub hub, DragonRoomManager room, DragonAssetBundle assets, Icon icon)
        {
            _state = state;
            _hub = hub;
            _room = room;
            _avatars = new MascotAvatars(assets);
            Text = "Bạn bè & tin nhắn — Thần Long 3D";
            Icon = icon;
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            TopMost = true;
            KeyPreview = true;
            DoubleBuffered = true;
            BackColor = UiKit.Back;
            ForeColor = UiKit.White;
            Font = UiKit.Text(13f);
            Rectangle wa = DisplayMonitorHelper.GetActiveUserWorkingArea();
            Size = new Size(Math.Min(UiKit.U(900), wa.Width - 10), Math.Min(UiKit.U(616), wa.Height - 10));
            Location = new Point(wa.Left + (wa.Width - Width) / 2, wa.Top + (wa.Height - Height) / 2);

            hub.Join();
            Build();
            Arrange();
            _hub.Changed += Reload;
            ChatThread newest = null;
            foreach (ChatThread t in _hub.Threads) if (newest == null || t.LastUtc > newest.LastUtc) newest = t;
            if (newest != null) OpenThread(newest);
            else if (_hub.Requests.Count > 0) OpenRequest(_hub.Requests[0]);
            else OpenAddFriend();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _hub.Changed -= Reload;
                if (_gifPopup != null) _gifPopup.Dispose();
                _avatars.Dispose();
            }
            base.Dispose(disposing);
        }

        public static void Copy(string text)
        {
            // Another program may hold the clipboard for a moment.
            try { Clipboard.SetDataObject(text, true, 5, 60); }
            catch (System.Runtime.InteropServices.ExternalException) { }
        }

        // ---------------------------------------------------------------------
        // Controls
        // ---------------------------------------------------------------------
        private Button Add(Control to, string text, Color back, Action click, UiGlyph glyph = UiGlyph.None)
        {
            Button b = UiKit.Button(text, back, glyph);
            b.Click += delegate { click(); };
            to.Controls.Add(b);
            return b;
        }

        private Label Add(Control to, Label label)
        {
            to.Controls.Add(label);
            return label;
        }

        private static void WireRoundedPanel(Panel p, Color fill, Color border)
        {
            p.Paint += delegate(object s, PaintEventArgs e)
            {
                UiKit.PaintCard(e.Graphics, p.ClientRectangle, UiKit.U(10), fill, border, 1f);
            };
        }

        private void Build()
        {
            _header.BackColor = Color.FromArgb(26, 21, 40);
            _header.Paint += delegate(object s, PaintEventArgs e) { UiKit.PaintHeaderBar(e.Graphics, _header.ClientRectangle, UiKit.Gold); };
            _title = Add(_header, UiKit.Label("Bạn bè & Tin nhắn", 15f, true, UiKit.Gold));
            _btnTikTok = Add(_header, "TikTok", UiKit.TikTokTone, delegate { if (OpenTikTokRequested != null) OpenTikTokRequested(); }, UiGlyph.TikTok);
            _btnArena = Add(_header, "Phòng đấu", UiKit.Plain, delegate { if (OpenArenaRequested != null) OpenArenaRequested(); }, UiGlyph.Swords);
            _btnClose = Add(_header, "", UiKit.End, Hide, UiGlyph.Close);
            _btnClose.AccessibleName = "Đóng";
            UiKit.DragBy(this, _header, _title);
            Controls.Add(_header);

            // Left side
            _side.BackColor = UiKit.Panel;
            WireRoundedPanel(_side, UiKit.Panel, UiKit.Line);

            _meCard.BackColor = UiKit.Card;
            _meCard.Paint += delegate(object s, PaintEventArgs e)
            {
                UiKit.PaintCard(e.Graphics, _meCard.ClientRectangle, UiKit.U(10), UiKit.Card, Color.FromArgb(115, 96, 84, 144), 1f);
                _avatars.Draw(e.Graphics, UiKit.U(10), UiKit.U(10), UiKit.U(44), _state.ActiveMascot, _state.GetFormStar(_state.ActiveMascot), false);
            };
            _myName = Add(_meCard, UiKit.Label("", 14f, true, UiKit.White));
            _myName.AutoEllipsis = true;
            _online = Add(_meCard, UiKit.Label("", 12f, false, UiKit.Quiet));
            _nameBox = UiKit.Box("Tên của bạn", FriendHub.MaxName);
            _nameBox.Visible = false;
            _nameBox.KeyDown += delegate(object s, KeyEventArgs e)
            {
                if (e.KeyCode != Keys.Enter && e.KeyCode != Keys.Escape) return;
                e.SuppressKeyPress = e.Handled = true;
                EndNaming(e.KeyCode == Keys.Enter);
            };
            _meCard.Controls.Add(_nameBox);
            _btnName = Add(_meCard, "Đổi tên", UiKit.Plain, delegate { if (_nameBox.Visible) EndNaming(true); else BeginNaming(); });
            _btnCopy = Add(_meCard, "Sao chép mã kết bạn", UiKit.Plain, delegate { CopyMyCode(_btnCopy); }, UiGlyph.Copy);
            _side.Controls.Add(_meCard);

            _btnAdd = Add(_side, "Kết bạn", UiKit.Main, OpenAddFriend, UiGlyph.Plus);
            _btnGroup = Add(_side, "Tạo nhóm", UiKit.Plain, OpenNewGroup, UiGlyph.Friends);
            _list = new ConversationList(_hub, _avatars);
            _list.ThreadClicked += OpenThread;
            _list.RequestClicked += OpenRequest;
            _side.Controls.Add(_list);
            _notify = new SwitchRow("Báo khi có tin nhắn mới");
            _notify.On = _hub.Notify;
            _notify.Toggled += delegate
            {
                _hub.Notify = !_hub.Notify;
                _notify.On = _hub.Notify;
            };
            _side.Controls.Add(_notify);
            Controls.Add(_side);

            foreach (Panel page in new Panel[] { _chatPage, _requestPage, _addPage, _groupPage, _confirmPage })
            {
                page.BackColor = UiKit.Panel;
                WireRoundedPanel(page, UiKit.Panel, UiKit.Line);
                page.Visible = false;
                Controls.Add(page);
            }
            BuildChatPage();

            // Somebody wants to be a friend
            _requestPage.Paint += delegate(object s, PaintEventArgs e)
            {
                if (_request == null) return;
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                int size = UiKit.U(96);
                _avatars.Draw(e.Graphics, (_requestPage.Width - size) / 2, UiKit.U(90), size, _request.Mascot, _request.Star, false);
            };
            _requestText = Add(_requestPage, UiKit.Label("", 14f, false, UiKit.White));
            _requestText.TextAlign = ContentAlignment.TopCenter;
            _btnAccept = Add(_requestPage, "Đồng ý", UiKit.Go, delegate
            {
                ChatThread t = _hub.Accept(_request);
                if (t != null) OpenThread(t);
            }, UiGlyph.Check);
            _btnDecline = Add(_requestPage, "Từ chối", UiKit.Plain, delegate { Refuse(false); });
            _btnBlock = Add(_requestPage, "Chặn", UiKit.End, delegate { Refuse(true); });

            // Making friends
            Add(_addPage, UiKit.Label("Kết bạn qua mã định danh", 18f, true, UiKit.Gold)).Bounds = UiKit.R(24, 18, 420, 30);
            Add(_addPage, UiKit.Label("Mã kết bạn của bạn", 13f, true, UiKit.White)).Bounds = UiKit.R(24, 60, 400, 20);
            _myCode = Add(_addPage, UiKit.Label("", 23f, true, UiKit.Cyan));
            _btnCopyBig = Add(_addPage, "Sao chép mã", UiKit.Main, delegate { CopyMyCode(_btnCopyBig); }, UiGlyph.Copy);
            Add(_addPage, UiKit.Label("Gửi mã này cho người bạn muốn kết bạn. Mỗi mã được mã hóa riêng cho máy của bạn.", 12.5f, false, UiKit.Quiet)).Bounds = UiKit.R(24, 126, 530, 20);
            Add(_addPage, UiKit.Label("Nhập mã của người khác", 13f, true, UiKit.White)).Bounds = UiKit.R(24, 164, 400, 20);
            _codeBox = UiKit.Box("Ví dụ: K7QM-2XTR-9HDW-4PBC", 200);
            _codeBox.KeyDown += delegate(object s, KeyEventArgs e)
            {
                if (e.KeyCode != Keys.Enter) return;
                e.SuppressKeyPress = e.Handled = true;
                Ask();
            };
            _addPage.Controls.Add(_codeBox);
            _btnAsk = Add(_addPage, "Gửi lời mời", UiKit.Go, Ask, UiGlyph.Send);
            _askResult = Add(_addPage, UiKit.Label("", 13f, false, UiKit.Quiet));
            Add(_addPage, UiKit.Label("Lời mời đã gửi", 13f, true, UiKit.White)).Bounds = UiKit.R(24, 272, 400, 20);
            _sentRows = new PeopleRows(_avatars);
            _sentRows.BackColor = Color.FromArgb(17, 14, 27);
            _sentRows.WhenEmpty = "Không có lời mời nào đang chờ trả lời.";
            _sentRows.ActionClicked += delegate(object tag) { _hub.CancelRequest((SentRequest)tag); };
            _addPage.Controls.Add(_sentRows);

            // Groups
            _groupTitle = Add(_groupPage, UiKit.Label("", 18f, true, UiKit.Gold));
            _groupName = UiKit.Box("Tên nhóm", FriendHub.MaxName);
            _groupPage.Controls.Add(_groupName);
            _btnRename = Add(_groupPage, "Lưu tên", UiKit.Plain, delegate { _hub.RenameGroup(_thread, _groupName.Text); });
            _groupHint = Add(_groupPage, UiKit.Label("", 13f, false, UiKit.Quiet));
            _groupRows = new PeopleRows(_avatars);
            _groupRows.BackColor = Color.FromArgb(17, 14, 27);
            _groupRows.TicksChanged += RefreshGroupPage;
            _groupRows.ActionClicked += delegate(object tag)
            {
                string code = (string)tag;
                ChatThread thread = _thread;
                AskFirst("Mời ra khỏi nhóm?", thread.Group.Find(code).Name + " sẽ không nhận được tin nhắn mới của nhóm nữa.", "Mời ra", delegate
                {
                    _hub.RemoveFromGroup(thread, code);
                    OpenMembers();
                }, OpenMembers);
            };
            _groupPage.Controls.Add(_groupRows);
            _btnGroupMain = Add(_groupPage, "", UiKit.Go, OnGroupMain);
            _btnGroupBack = Add(_groupPage, "Quay lại", UiKit.Plain, delegate
            {
                if (_page == Page.AddMembers) OpenMembers();
                else if (_thread != null) OpenThread(_thread);
                else OpenAddFriend();
            });

            // Before anything that cannot be undone
            _confirmTitle = Add(_confirmPage, UiKit.Label("", 18f, true, UiKit.White));
            _confirmTitle.TextAlign = ContentAlignment.MiddleCenter;
            _confirmText = Add(_confirmPage, UiKit.Label("", 14f, false, UiKit.Quiet));
            _confirmText.TextAlign = ContentAlignment.TopCenter;
            _btnYes = Add(_confirmPage, "", UiKit.End, delegate { _whenYes(); });
            _btnNo = Add(_confirmPage, "Không", UiKit.Plain, delegate { _whenNo(); });
        }

        private void BuildChatPage()
        {
            _chatHead.BackColor = Color.FromArgb(26, 22, 42);
            _chatHead.Paint += delegate(object s, PaintEventArgs e)
            {
                if (_thread == null) return;
                Graphics g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                int size = UiKit.U(40);
                string below;
                Color color = UiKit.Quiet;
                if (_thread.Group != null)
                {
                    MascotAvatars.DrawGroup(g, UiKit.U(12), UiKit.U(8), size, _thread.Title);
                    below = _thread.Group.Gone ? "Bạn không còn trong nhóm" : _thread.Group.Members.Count + " thành viên";
                }
                else
                {
                    _avatars.Draw(g, UiKit.U(12), UiKit.U(8), size, _thread.Friend.Mascot, _thread.Friend.Star, _thread.Friend.IsOnline);
                    below = ChatTimes.Presence(_thread.Friend);
                    if (_thread.Friend.IsOnline) color = UiKit.Good;
                }
                int left = UiKit.U(62), w = _btnInvite.Left - left - UiKit.U(8);
                const TextFormatFlags flags = TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine;
                TextRenderer.DrawText(g, _thread.Title, UiKit.Text(15f, true), new Rectangle(left, UiKit.U(8), w, UiKit.U(21)), UiKit.White, flags);
                TextRenderer.DrawText(g, below, UiKit.Text(12f), new Rectangle(left, UiKit.U(30), w, UiKit.U(17)), color, flags);
                using (Pen p = new Pen(UiKit.Line)) g.DrawLine(p, UiKit.U(8), _chatHead.Height - 1, _chatHead.Width - UiKit.U(8), _chatHead.Height - 1);
            };
            _btnInvite = Add(_chatHead, "Mời đấu", UiKit.Plain, InviteToRoom, UiGlyph.Swords);
            _btnMore = Add(_chatHead, "", UiKit.Plain, OnMore);
            _chatPage.Controls.Add(_chatHead);

            _view = new ChatView(_avatars.Assets);
            _view.JoinRoomClicked += delegate(string code)
            {
                if (_room.InRoom && _room.IsOnlineRelay && _room.RoomCode == code) { if (OpenArenaRequested != null) OpenArenaRequested(); return; }
                _room.HostOrJoinOnlineRoom(code, false);
                if (OpenArenaRequested != null) OpenArenaRequested();
            };
            _chatPage.Controls.Add(_view);

            _composer = new ChatComposerBar("Nhắn tin, dán ảnh (Ctrl+V)...", FriendHub.MaxText, true);
            _composer.SendClicked += Send;
            _composer.OpenMediaTabClicked += OpenGifPicker;
            _composer.PickImageClicked += PickAndSendImage;
            _composer.InnerBox.ImagePasteRequested = delegate
            {
                if (_thread == null || !_thread.CanWrite) return false;
                byte[] jpg = ChatImageCodec.TryReadFromClipboard();
                if (jpg != null && _hub.SendImage(_thread, jpg))
                {
                    Reload();
                    return true;
                }
                return false;
            };
            _chatPage.Controls.Add(_composer);

            _closed = Add(_chatPage, UiKit.Label("", 13f, false, UiKit.Quiet));
            _closed.TextAlign = ContentAlignment.MiddleCenter;

            // Drag & Drop images directly into the chat conversation!
            foreach (Control dropTarget in new Control[] { _chatPage, _view })
            {
                dropTarget.AllowDrop = true;
                dropTarget.DragEnter += OnChatDragEnter;
                dropTarget.DragDrop += OnChatDragDrop;
            }
        }

        private void OnChatDragEnter(object sender, DragEventArgs e)
        {
            if (_thread != null && _thread.CanWrite && e.Data != null &&
                (e.Data.GetDataPresent(DataFormats.FileDrop) || e.Data.GetDataPresent(DataFormats.Bitmap)))
                e.Effect = DragDropEffects.Copy;
            else
                e.Effect = DragDropEffects.None;
        }

        private void OnChatDragDrop(object sender, DragEventArgs e)
        {
            if (_thread == null || !_thread.CanWrite) return;
            byte[] jpg = ChatImageCodec.TryReadFromDrag(e.Data);
            if (jpg != null && _hub.SendImage(_thread, jpg))
            {
                Reload();
                _composer.FocusInput();
            }
        }

        private void OpenGifPicker(int initialTab)
        {
            if (_thread == null || !_thread.CanWrite) return;
            if (_gifPopup == null || _gifPopup.IsDisposed)
            {
                _gifPopup = new StickerPickerPopup(_avatars.Assets);
                _gifPopup.GifSelected += delegate(OnlineGifItem item)
                {
                    if (_thread != null && _hub.SendOnlineGif(_thread, item)) { Reload(); _composer.FocusInput(); }
                };
                _gifPopup.StickerSelected += delegate(DragonStickerDef st)
                {
                    if (_thread != null && _hub.SendSticker(_thread, st)) { Reload(); _composer.FocusInput(); }
                };
                _gifPopup.EmojiSelected += delegate(string em)
                {
                    _composer.InsertAtCaret(em);
                };
            }
            _gifPopup.ShowAbove(_composer, initialTab);
        }

        private void PickAndSendImage()
        {
            if (_thread == null || !_thread.CanWrite) return;
            string unused;
            byte[] jpg = ChatImageCodec.PickImageWithDialog(this, out unused);
            if (jpg != null && _hub.SendImage(_thread, jpg))
            {
                Reload();
                _composer.FocusInput();
            }
        }

        internal static void InsertAtCaret(TextBox box, string s)
        {
            if (box == null || box.ReadOnly || string.IsNullOrEmpty(s)) return;
            int at = Math.Max(0, Math.Min(box.TextLength, box.SelectionStart));
            string next = box.Text.Substring(0, at) + s + box.Text.Substring(at + box.SelectionLength);
            if (next.Length <= box.MaxLength)
            {
                box.Text = next;
                box.SelectionStart = at + s.Length;
            }
            box.Focus();
        }

        private void Arrange()
        {
            UiKit.ApplyRoundedWindow(this, 12);
            int side = UiKit.U(290), head = UiKit.U(44);
            _header.Bounds = new Rectangle(2, 2, Width - 4, head);
            _title.Bounds = UiKit.R(16, 10, 300, 24);
            _btnClose.Bounds = new Rectangle(_header.Width - UiKit.U(42), UiKit.U(7), UiKit.U(34), UiKit.U(30));
            _btnArena.Bounds = new Rectangle(_btnClose.Left - UiKit.U(124), UiKit.U(7), UiKit.U(118), UiKit.U(30));
            _btnTikTok.Bounds = new Rectangle(_btnArena.Left - UiKit.U(104), UiKit.U(7), UiKit.U(98), UiKit.U(30));

            int top = head + UiKit.U(8), bottom = Height - UiKit.U(8);
            _side.Bounds = new Rectangle(UiKit.U(8), top, side, bottom - top);
            _meCard.Bounds = new Rectangle(UiKit.U(8), UiKit.U(8), side - UiKit.U(16), UiKit.U(100));
            _btnName.Bounds = new Rectangle(_meCard.Width - UiKit.U(72), UiKit.U(12), UiKit.U(64), UiKit.U(28));
            _myName.Bounds = new Rectangle(UiKit.U(62), UiKit.U(11), _btnName.Left - UiKit.U(66), UiKit.U(21));
            _nameBox.Bounds = new Rectangle(UiKit.U(62), UiKit.U(13), _btnName.Left - UiKit.U(68), UiKit.U(26));
            _online.Bounds = new Rectangle(UiKit.U(62), UiKit.U(34), _btnName.Left - UiKit.U(66), UiKit.U(18));
            _btnCopy.Bounds = new Rectangle(UiKit.U(8), UiKit.U(64), _meCard.Width - UiKit.U(16), UiKit.U(28));
            int half = (side - UiKit.U(22)) / 2;
            _btnAdd.Bounds = new Rectangle(UiKit.U(8), UiKit.U(114), half, UiKit.U(32));
            _btnGroup.Bounds = new Rectangle(UiKit.U(14) + half, UiKit.U(114), half, UiKit.U(32));
            _notify.Bounds = new Rectangle(UiKit.U(6), _side.Height - UiKit.U(36), side - UiKit.U(12), UiKit.U(30));
            _list.Bounds = new Rectangle(UiKit.U(2), UiKit.U(152), side - UiKit.U(4), _notify.Top - UiKit.U(154));

            Rectangle right = new Rectangle(_side.Right + UiKit.U(8), top, Width - _side.Right - UiKit.U(16), bottom - top);
            foreach (Panel page in new Panel[] { _chatPage, _requestPage, _addPage, _groupPage, _confirmPage }) page.Bounds = right;
            int w = right.Width, h = right.Height, pad = UiKit.U(24), inner = w - pad * 2;

            _chatHead.Bounds = new Rectangle(2, 2, w - 4, UiKit.U(56));
            _btnMore.Bounds = new Rectangle(_chatHead.Width - UiKit.U(102), UiKit.U(13), UiKit.U(92), UiKit.U(30));
            _btnInvite.Bounds = new Rectangle(_btnMore.Left - UiKit.U(120), UiKit.U(13), UiKit.U(114), UiKit.U(30));

            int inputH = UiKit.U(40), compY = h - inputH - UiKit.U(8);
            _composer.Bounds = new Rectangle(UiKit.U(10), compY, w - UiKit.U(20), inputH);
            _closed.Bounds = new Rectangle(UiKit.U(10), compY, w - UiKit.U(20), inputH);
            _view.Bounds = new Rectangle(2, _chatHead.Bottom, w - 4, compY - _chatHead.Bottom - UiKit.U(6));

            _requestText.Bounds = new Rectangle(pad, UiKit.U(204), inner, UiKit.U(74));
            int bw = UiKit.U(124), bx = (w - bw * 3 - UiKit.U(16)) / 2, by = UiKit.U(290);
            _btnAccept.Bounds = new Rectangle(bx, by, bw, UiKit.U(34));
            _btnDecline.Bounds = new Rectangle(bx + bw + UiKit.U(8), by, bw, UiKit.U(34));
            _btnBlock.Bounds = new Rectangle(bx + (bw + UiKit.U(8)) * 2, by, bw, UiKit.U(34));

            _btnCopyBig.Bounds = new Rectangle(w - pad - UiKit.U(132), UiKit.U(84), UiKit.U(132), UiKit.U(34));
            _myCode.Bounds = new Rectangle(UiKit.U(24), UiKit.U(82), _btnCopyBig.Left - UiKit.U(30), UiKit.U(38));
            _btnAsk.Bounds = new Rectangle(w - pad - UiKit.U(132), UiKit.U(188), UiKit.U(132), UiKit.U(30));
            _codeBox.Bounds = new Rectangle(pad, UiKit.U(189), _btnAsk.Left - pad - UiKit.U(8), UiKit.U(28));
            _askResult.Bounds = new Rectangle(pad, UiKit.U(224), inner, UiKit.U(40));
            _sentRows.Bounds = new Rectangle(pad, UiKit.U(296), inner, h - UiKit.U(296) - pad);

            _groupTitle.Bounds = new Rectangle(pad, UiKit.U(18), inner, UiKit.U(30));
            _btnRename.Bounds = new Rectangle(w - pad - UiKit.U(90), UiKit.U(58), UiKit.U(90), UiKit.U(30));
            _groupHint.Bounds = new Rectangle(pad, UiKit.U(98), inner, UiKit.U(20));
            _btnGroupBack.Bounds = new Rectangle(pad, h - pad - UiKit.U(34), UiKit.U(110), UiKit.U(34));
            _btnGroupMain.Bounds = new Rectangle(w - pad - UiKit.U(190), h - pad - UiKit.U(34), UiKit.U(190), UiKit.U(34));
            _groupRows.Bounds = new Rectangle(pad, UiKit.U(124), inner, _btnGroupBack.Top - UiKit.U(136));

            _confirmTitle.Bounds = new Rectangle(pad, UiKit.U(150), inner, UiKit.U(32));
            int textHeight = Math.Max(UiKit.U(70), TextRenderer.MeasureText(_confirmText.Text, _confirmText.Font, new Size(inner, 0), TextFormatFlags.WordBreak).Height + UiKit.U(18));
            _confirmText.Bounds = new Rectangle(pad, UiKit.U(190), inner, textHeight);
            _btnYes.Bounds = new Rectangle(w / 2 - UiKit.U(156), _confirmText.Bottom + UiKit.U(10), UiKit.U(150), UiKit.U(34));
            _btnNo.Bounds = new Rectangle(w / 2 + UiKit.U(6), _btnYes.Top, UiKit.U(150), UiKit.U(34));
        }

        // ---------------------------------------------------------------------
        // Pages
        // ---------------------------------------------------------------------
        private void Open(Page page)
        {
            if (_thread != null && _page == Page.Chat) _thread.Draft = _composer.InputText;
            _page = page;
            _list.Chosen = page == Page.AddFriend || page == Page.NewGroup || page == Page.Request ? null : _thread;
            _list.ChosenRequest = page == Page.Request ? _request : null;
            _chatPage.Visible = page == Page.Chat;
            _requestPage.Visible = page == Page.Request;
            _addPage.Visible = page == Page.AddFriend;
            _groupPage.Visible = page == Page.NewGroup || page == Page.Members || page == Page.AddMembers;
            _confirmPage.Visible = page == Page.Confirm;
            Reload();
        }

        public void OpenThread(ChatThread t)
        {
            if (_thread != null && _page == Page.Chat) _thread.Draft = _composer.InputText;
            _page = Page.Request;           // so that Open does not store the old text with the new conversation
            _thread = t;
            _composer.InputText = t.Draft;
            _composer.InnerBox.SelectionStart = _composer.InnerBox.TextLength;
            Open(Page.Chat);
            if (_composer.Visible) _composer.FocusInput();
        }

        public void OpenRequest(FriendRequest r)
        {
            if (!_hub.Requests.Contains(r)) return;
            _request = r;
            _requestText.Text = r.Name + " muốn kết bạn với bạn.\nMã: " + FriendIdentity.ShowCode(r.Code);
            Open(Page.Request);
            _requestPage.Invalidate();
        }

        public void OpenAddFriend()
        {
            _askResult.Text = "";
            Open(Page.AddFriend);
            _codeBox.Focus();
        }

        // What the user most likely came for.
        public void OpenNews()
        {
            if (_hub.Requests.Count > 0) { OpenRequest(_hub.Requests[0]); return; }
            ChatThread best = null;
            foreach (ChatThread t in _hub.Threads) if (t.Unread > 0 && (best == null || t.LastUtc > best.LastUtc)) best = t;
            if (best != null) OpenThread(best);
        }

        private void OpenNewGroup()
        {
            _groupName.Text = "";
            _groupRows.Ticked.Clear();
            Open(Page.NewGroup);
            _groupName.Focus();
        }

        private void OpenMembers()
        {
            if (!_hub.Threads.Contains(_thread)) { OpenAddFriend(); return; }
            _groupName.Text = _thread.Group.Name;
            Open(Page.Members);
        }

        private void AskFirst(string title, string text, string yes, Action whenYes, Action whenNo)
        {
            _confirmTitle.Text = title;
            _confirmText.Text = text;
            _btnYes.Text = yes;
            UiKit.Paint(_btnYes, UiKit.End);
            _btnNo.Text = "Không";
            _whenYes = whenYes;
            _whenNo = whenNo;
            Open(Page.Confirm);
            Arrange();
            _btnNo.Focus();
        }

        public void Reload()
        {
            if (IsDisposed) return;
            _myName.Text = _state.PlayerNickname;
            bool on = _hub.IsConnected;
            _online.Text = on ? "● Đã kết nối" : "Đang kết nối...";
            _online.ForeColor = on ? UiKit.Good : UiKit.Quiet;
            _meCard.Invalidate();
            _list.Reload();

            if (_page == Page.Chat)
            {
                if (_thread == null || !_hub.Threads.Contains(_thread)) { _thread = null; OpenAddFriend(); return; }
                if (Visible && _inFront) _hub.MarkRead(_thread);
                bool open = _thread.CanWrite;
                _composer.Visible = open;
                _composer.CanWrite = open;
                _closed.Visible = !open;
                _closed.Text = _thread.Group == null ? "Hai bạn không còn là bạn bè nên không nhắn tin được."
                    : _thread.Group.Gone ? "Bạn không còn trong nhóm này." : "Nhóm chưa có ai khác. Hãy thêm thành viên.";
                _btnInvite.Visible = open;
                _btnMore.Text = _thread.Group != null ? "Nhóm ▾" : "Tùy chọn ▾";
                _chatHead.Invalidate();
                _view.Show(_thread);
            }
            else if (_page == Page.Request)
            {
                if (!_hub.Requests.Contains(_request)) LeavePage();
            }
            else if (_page == Page.AddFriend)
            {
                _myCode.Text = FriendIdentity.ShowCode(_hub.MyCode);
                List<PeopleRows.Row> rows = new List<PeopleRows.Row>();
                foreach (SentRequest r in _hub.SentRequests)
                    rows.Add(new PeopleRows.Row { Tag = r, NoPicture = true, Name = r.Code == "" ? r.Name : FriendIdentity.ShowCode(r.Code), Below = "Đã gửi " + ChatTimes.Short(r.Utc).ToLower() + ", chưa trả lời", Action = "Hủy lời mời" });
                _sentRows.SetRows(rows);
            }
            else if (_page == Page.NewGroup || _page == Page.Members || _page == Page.AddMembers) RefreshGroupPage();
        }

        private void LeavePage()
        {
            if (_hub.Requests.Count > 0 && _page == Page.Request) OpenRequest(_hub.Requests[0]);
            else if (_thread != null && _hub.Threads.Contains(_thread)) OpenThread(_thread);
            else OpenAddFriend();
        }

        private void RefreshGroupPage()
        {
            bool members = _page == Page.Members;
            if (_page != Page.NewGroup && !_hub.Threads.Contains(_thread)) { LeavePage(); return; }
            FriendGroup g = _page == Page.NewGroup ? null : _thread.Group;
            bool owner = g != null && _hub.IsOwner(g);
            List<PeopleRows.Row> rows = new List<PeopleRows.Row>();
            if (members)
            {
                foreach (GroupMember m in g.Members)
                {
                    bool me = _hub.IsMe(m.Code);
                    FriendContact f = _hub.FindFriend(m.Code);
                    rows.Add(new PeopleRows.Row
                    {
                        Tag = m.Code,
                        Name = me ? _state.PlayerNickname + " (bạn)" : m.Name,
                        Below = m.Code == g.OwnerCode ? "Trưởng nhóm" : f != null && !f.Gone ? ChatTimes.Presence(f) : me ? "" : "Chưa kết bạn",
                        Mascot = me ? _state.ActiveMascot : f != null ? f.Mascot : MascotKind.Dragon,
                        Star = me ? _state.GetFormStar(_state.ActiveMascot) : f != null ? f.Star : 1,
                        NoPicture = !me && f == null,
                        Action = owner && !me ? "Mời ra" : null
                    });
                }
            }
            else
            {
                foreach (FriendContact f in _hub.Friends)
                    if (!f.Gone && (g == null || g.Find(f.Code) == null))
                        rows.Add(new PeopleRows.Row { Tag = f, Name = f.Name, Below = ChatTimes.Presence(f), Mascot = f.Mascot, Star = f.Star });
            }
            _groupRows.CanTick = !members;
            _groupRows.WhenEmpty = g == null ? "Bạn chưa có bạn bè nào. Hãy kết bạn trước rồi tạo nhóm." : "Tất cả bạn bè của bạn đã ở trong nhóm.";
            _groupRows.SetRows(rows);

            int ticked = _groupRows.Ticked.Count, room = FriendHub.MaxGroup - (g == null ? 1 : g.Members.Count);
            _groupTitle.Text = _page == Page.NewGroup ? "Tạo nhóm mới" : members ? "Thành viên nhóm" : "Thêm vào nhóm " + g.Name;
            _groupName.Visible = _page != Page.AddMembers;
            _groupName.ReadOnly = members && !owner;
            _btnRename.Visible = members && owner;
            _groupName.Bounds = new Rectangle(UiKit.U(24), UiKit.U(59), (_btnRename.Visible ? _btnRename.Left - UiKit.U(8) : _groupPage.Width - UiKit.U(24)) - UiKit.U(24), UiKit.U(28));
            _groupHint.Text = members ? g.Members.Count + " thành viên" + (owner ? "" : ". Chỉ trưởng nhóm được đổi tên và thêm người.")
                : ticked > room ? "Mỗi nhóm có tối đa " + FriendHub.MaxGroup + " người. Hãy bỏ bớt " + (ticked - room) + " người."
                : ticked == 0 ? "Chọn bạn bè để thêm vào nhóm." : "Đã chọn " + ticked + " người.";
            _groupHint.ForeColor = ticked > room && !members ? UiKit.Bad : UiKit.Quiet;
            _btnGroupMain.Text = _page == Page.NewGroup ? "Tạo nhóm" : members ? "+ Thêm thành viên" : "Thêm vào nhóm";
            _btnGroupMain.Visible = !members || owner;
            _groupReady = members ? room > 0 : ticked > 0 && ticked <= room;
            UiKit.Paint(_btnGroupMain, UiKit.Go, _groupReady);
        }

        // ---------------------------------------------------------------------
        // Actions
        // ---------------------------------------------------------------------
        private void BeginNaming()
        {
            _nameBox.Text = _state.PlayerNickname;
            _nameBox.Visible = true;
            _myName.Visible = _online.Visible = false;
            _btnName.Text = "Lưu";
            _nameBox.Focus();
            _nameBox.SelectAll();
        }

        private void EndNaming(bool save)
        {
            string name = FriendHub.CleanName(_nameBox.Text, "");
            if (save && name != "" && name != _state.PlayerNickname)
            {
                _state.PlayerNickname = name;
                _state.Save();
                _hub.TellProfile();
                if (ProfileChanged != null) ProfileChanged();
            }
            _nameBox.Visible = false;
            _myName.Visible = _online.Visible = true;
            _btnName.Text = "Đổi tên";
            Reload();
        }

        private void CopyMyCode(Button b)
        {
            Copy(FriendIdentity.ShowCode(_hub.MyCode));
            string normal = b.Text;
            if (normal.StartsWith("✓")) return;
            b.Text = "✓ Đã sao chép";
            Timer back = new Timer { Interval = 1600 };
            back.Tick += delegate
            {
                back.Dispose();
                if (!b.IsDisposed) b.Text = normal;
            };
            back.Start();
        }

        private void Ask()
        {
            if (_codeBox.Text.Trim() == "")
            {
                Answer("Hãy dán mã kết bạn vào ô phía trên.", UiKit.Quiet);
                _codeBox.Focus();
                return;
            }
            string code = FriendIdentity.FindCode(_codeBox.Text);
            AddFriendResult r = _hub.AddByCode(_codeBox.Text);
            switch (r)
            {
                case AddFriendResult.BadCode: Answer("Mã không đúng. Hãy kiểm tra lại: mã có 16 chữ và số, chia thành 4 nhóm.", UiKit.Bad); return;
                case AddFriendResult.OwnCode: Answer("Đây là mã của chính bạn. Hãy nhập mã của người khác.", UiKit.Bad); return;
                case AddFriendResult.TooMany: Answer("Danh sách bạn bè hoặc lời mời đã đầy. Hãy xóa bớt rồi thử lại.", UiKit.Bad); return;
                case AddFriendResult.Sent: Answer("Đã gửi lời mời. Khi người đó đồng ý, cuộc trò chuyện sẽ hiện ở bên trái.", UiKit.Good); break;
                case AddFriendResult.AlreadyFriends:
                case AddFriendResult.Accepted:
                    _codeBox.Text = "";
                    OpenThread(_hub.ThreadOf(_hub.FindFriend(code)));
                    return;
            }
            _codeBox.Text = "";
            Reload();
        }

        private void Answer(string text, Color color)
        {
            _askResult.Text = text;
            _askResult.ForeColor = color;
        }

        private void Refuse(bool block)
        {
            _hub.Decline(_request, block);
            LeavePage();
        }

        private void Send()
        {
            if (_thread == null || !_hub.SendText(_thread, _composer.InputText)) return;
            _composer.InputText = "";
            Reload();
            _composer.FocusInput();
        }

        private void InviteToRoom()
        {
            if (_room.InRoom && !_room.IsOnlineRelay)
            {
                ChatThread back = _thread;
                AskFirst("Bạn đang ở phòng mạng LAN", "Lời mời qua tin nhắn cần một phòng Internet. Rời phòng LAN và tạo phòng Internet mới?", "Tạo phòng mới", delegate { OpenThread(back); InviteToNewRoom(); }, delegate { OpenThread(back); });
                return;
            }
            if (_room.InRoom) _hub.SendRoomInvite(_thread, _room.RoomCode);
            else InviteToNewRoom();
            Reload();
        }

        private void InviteToNewRoom()
        {
            _room.HostOrJoinOnlineRoom(RoomKeys.NewCode(), true);
            _hub.SendRoomInvite(_thread, _room.RoomCode);
            Reload();
        }

        private void OnMore()
        {
            ChatThread thread = _thread;
            Action back = delegate { OpenThread(thread); };
            ContextMenuStrip menu = UiKit.Menu();
            if (thread.Group != null)
            {
                if (!thread.Group.Gone) menu.Items.Add("Thành viên và tên nhóm").Click += delegate { OpenMembers(); };
                menu.Items.Add(thread.Group.Gone ? "Xóa cuộc trò chuyện" : "Rời nhóm").Click += delegate
                {
                    AskFirst(thread.Group.Gone ? "Xóa cuộc trò chuyện?" : "Rời nhóm " + thread.Title + "?", "Tin nhắn của nhóm trên máy này sẽ bị xóa.", thread.Group.Gone ? "Xóa" : "Rời nhóm", delegate { _hub.LeaveGroup(thread); _thread = null; LeavePage(); }, back);
                };
            }
            else
            {
                string name = thread.Friend.Name;
                menu.Items.Add("Kiểm tra bảo mật").Click += delegate { ShowSafety(thread); };
                menu.Items.Add(thread.Friend.Gone ? "Xóa cuộc trò chuyện" : "Hủy kết bạn").Click += delegate
                {
                    AskFirst(thread.Friend.Gone ? "Xóa cuộc trò chuyện?" : "Hủy kết bạn với " + name + "?", "Tin nhắn với " + name + " trên máy này sẽ bị xóa.", thread.Friend.Gone ? "Xóa" : "Hủy kết bạn", delegate { _hub.RemoveFriend(thread.Friend, false); _thread = null; LeavePage(); }, back);
                };
                menu.Items.Add("Chặn người này").Click += delegate
                {
                    AskFirst("Chặn " + name + "?", "Hai bạn sẽ không còn là bạn bè và " + name + " không gửi được gì cho bạn nữa. Muốn bỏ chặn, hãy nhập lại mã kết bạn của người đó.", "Chặn", delegate { _hub.RemoveFriend(thread.Friend, true); _thread = null; LeavePage(); }, back);
                };
            }
            menu.Show(_btnMore, new Point(0, _btnMore.Height + 2));
        }

        private void ShowSafety(ChatThread thread)
        {
            FriendContact f = thread.Friend;
            bool done = _hub.IsChecked(f);
            string text = _hub.SafetyNumber(f) + "\n\nGọi điện hoặc gặp " + f.Name + " và đọc các số này cho nhau. Giống hệt nhau nghĩa là không có ai đứng giữa đọc lén."
                + (_hub.HasSession(f) ? "" : "\n\nTin nhắn đã được mã hóa. Khi " + f.Name + " mở bản mới nhất, mỗi tin sẽ có thêm khóa riêng.");
            AskFirst((done ? "✓ Đã kiểm tra: " : "Mã an toàn với ") + f.Name, text, done ? "Bỏ đánh dấu" : "Các số giống nhau", delegate { _hub.SetChecked(f, !done); OpenThread(thread); }, delegate { OpenThread(thread); });
            UiKit.Paint(_btnYes, done ? UiKit.Plain : UiKit.Go);
            _btnNo.Text = "Quay lại";
        }

        private bool _groupReady;

        private void OnGroupMain()
        {
            if (!_groupReady) return;
            if (_page == Page.Members)
            {
                _groupRows.Ticked.Clear();
                Open(Page.AddMembers);
                return;
            }
            List<FriendContact> chosen = new List<FriendContact>();
            foreach (object o in _groupRows.Ticked) chosen.Add((FriendContact)o);
            _groupRows.Ticked.Clear();
            if (_page == Page.NewGroup)
            {
                ChatThread t = _hub.CreateGroup(_groupName.Text, chosen);
                if (t != null) OpenThread(t);
            }
            else
            {
                _hub.AddToGroup(_thread, chosen);
                OpenThread(_thread);
            }
        }

        // Is the user looking at this conversation right now?
        public bool IsReading(ChatThread t)
        {
            return Visible && _inFront && _page == Page.Chat && _thread == t;
        }

        private bool _inFront;

        protected override void OnActivated(EventArgs e)
        {
            base.OnActivated(e);
            _inFront = true;
            Reload();
        }

        protected override void OnDeactivate(EventArgs e)
        {
            base.OnDeactivate(e);
            _inFront = false;
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (e.CloseReason == CloseReason.UserClosing)
            {
                e.Cancel = true;            // Alt+F4 hides it, like the other windows' ✕
                Hide();
            }
            base.OnFormClosing(e);
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys key)
        {
            if (key == Keys.Escape && !_nameBox.Focused)
            {
                Hide();
                return true;
            }
            return base.ProcessCmdKey(ref msg, key);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            UiKit.PaintWindowBackdrop(e.Graphics, this, UiKit.Gold);
            UiKit.PaintWindowFrame(e.Graphics, this, UiKit.Gold, 12);
        }
    }
}
