using System;
using System.Drawing;
using System.Windows.Forms;

namespace DesktopDragon3D
{
    // =========================================================================
    // GIFT CODES: typed by the user, each one works once on a machine
    // =========================================================================
    internal sealed class GiftCode
    {
        public readonly string Code;
        public readonly string Title;
        public readonly TimeSpan Lasts;
        public readonly int LentStar;                // every mascot has at least this star while the code lasts, and with it the skills; 0 = no stars
        public readonly EquipCategory[] Unlocks;     // everything of these kinds can be worn while the code lasts

        public GiftCode(string code, string title, TimeSpan lasts, int lentStar, params EquipCategory[] unlocks)
        {
            Code = code;
            Title = title;
            Lasts = lasts;
            LentStar = lentStar;
            Unlocks = unlocks;
        }
    }

    internal enum GiftResult { Accepted, Unknown, AlreadyUsed, TrialRunning }

    internal static class GiftCodes
    {
        private static readonly EquipCategory[] AllGear = (EquipCategory[])Enum.GetValues(typeof(EquipCategory));

        // To add a code, add a line here.
        private static readonly GiftCode[] All = new GiftCode[]
        {
            new GiftCode("DATFREE2h", "Dùng thử 2 tiếng mọi skin và trang bị", TimeSpan.FromHours(2), 0, AllGear),
            new GiftCode("ADMIN01", "Mở khóa 1 giờ mọi cấp sao, chiêu và trang bị", TimeSpan.FromHours(1), MascotCatalog.MaxStar, AllGear),
            new GiftCode("BTSOFT-THUONGTET", "Mở khóa 3 ngày mọi skin, trang bị và cấp 4 sao", TimeSpan.FromDays(3), 4, AllGear)
        };

        // Upper and lower case do not matter, nor do spaces around the code.
        public static GiftCode Find(string typed)
        {
            string wanted = (typed ?? "").Trim();
            foreach (GiftCode gift in All)
                if (string.Equals(gift.Code, wanted, StringComparison.OrdinalIgnoreCase)) return gift;
            return null;
        }

        // "1:59:07", or "2 ngày 23 giờ" while more than a day is left
        public static string FormatLeft(TimeSpan left)
        {
            long seconds = Math.Max(0L, (long)Math.Ceiling(left.TotalSeconds));
            if (seconds >= 86400) return string.Format("{0} ngày {1} giờ", seconds / 86400, seconds / 3600 % 24);
            return string.Format("{0}:{1:00}:{2:00}", seconds / 3600, seconds / 60 % 60, seconds % 60);
        }
    }

    internal sealed class GiftCodeForm : Form
    {
        private static readonly Color Quiet = Color.FromArgb(190, 184, 210);
        private static readonly Color Good = Color.FromArgb(105, 245, 195);
        private static readonly Color Bad = Color.FromArgb(255, 140, 120);

        private readonly DragonStateData _state;
        private readonly TextBox _code;
        private readonly Label _message;
        private readonly Label _left;
        private Point _dragOffset;

        public event Action Redeemed;

        public GiftCodeForm(DragonStateData state, Icon icon)
        {
            _state = state;
            Text = "Nhập mã quà tặng — Thần Long 3D";
            Icon = icon;
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            TopMost = true;
            BackColor = Color.FromArgb(18, 15, 26);
            ForeColor = Color.FromArgb(242, 238, 248);
            Font = new Font("Segoe UI", 9f, FontStyle.Regular);
            Size = new Size(372, 198);
            Rectangle wa = DisplayMonitorHelper.GetActiveUserWorkingArea();
            Location = new Point(wa.Left + (wa.Width - Width) / 2, wa.Top + (wa.Height - Height) / 2);

            Panel header = new Panel();
            header.BackColor = Color.FromArgb(28, 22, 40);
            header.Bounds = new Rectangle(2, 2, Width - 4, 36);
            Label title = MakeLabel("Nhập mã quà tặng", new Rectangle(12, 8, 280, 22), 9.8f, FontStyle.Bold, Color.FromArgb(255, 218, 90));
            foreach (Control c in new Control[] { header, title })
            {
                c.MouseDown += delegate { _dragOffset = new Point(Cursor.Position.X - Left, Cursor.Position.Y - Top); };
                c.MouseMove += delegate(object s, MouseEventArgs e)
                {
                    if (e.Button == MouseButtons.Left)
                        Location = new Point(Cursor.Position.X - _dragOffset.X, Cursor.Position.Y - _dragOffset.Y);
                };
            }
            Button close = DragonShopForm.MakeFlatBtn("✕", new Point(Width - 42, 4), new Size(34, 28), Color.FromArgb(88, 28, 38));
            close.TabStop = false;
            close.Click += delegate { Close(); };
            header.Controls.Add(close);
            header.Controls.Add(title);
            Controls.Add(header);

            _code = new TextBox();
            _code.AccessibleName = "Mã quà tặng";
            _code.MaxLength = 40;
            _code.BorderStyle = BorderStyle.FixedSingle;
            _code.BackColor = Color.FromArgb(36, 30, 52);
            _code.ForeColor = Color.White;
            _code.Font = new Font("Segoe UI", 12.5f, FontStyle.Bold);
            _code.Bounds = new Rectangle(14, 52, 228, 30);
            Controls.Add(_code);

            Button use = DragonShopForm.MakeFlatBtn("Dùng mã", new Point(250, 52), new Size(108, _code.Height), Color.FromArgb(28, 110, 78));
            use.Click += delegate { UseCode(); };
            Controls.Add(use);
            AcceptButton = use;

            _message = MakeLabel("Gõ mã rồi bấm Dùng mã. Mỗi mã dùng được một lần trên máy này.", new Rectangle(14, 92, 344, 66), 8.8f, FontStyle.Regular, Quiet);
            Controls.Add(_message);
            _left = MakeLabel("", new Rectangle(14, 166, 344, 20), 9f, FontStyle.Bold, Good);
            Controls.Add(_left);
            RefreshTimeLeft();
        }

        private static Label MakeLabel(string text, Rectangle bounds, float size, FontStyle style, Color color)
        {
            Label l = new Label();
            l.UseMnemonic = false;
            l.Text = text;
            l.Bounds = bounds;
            l.Font = new Font("Segoe UI", size, style);
            l.ForeColor = color;
            return l;
        }

        private void UseCode()
        {
            if (_code.Text.Trim().Length == 0)
            {
                _code.Focus();
                return;
            }
            GiftResult result = _state.Redeem(_code.Text, DateTime.UtcNow);
            if (result == GiftResult.Accepted)
            {
                _state.Save();
                _code.Clear();
                Say("Nhận mã thành công: " + GiftCodes.Find(_state.TrialCode).Title + ".\nMở Cửa hàng, bấm Xem thử những món bạn thích rồi bấm Mang ra màn hình.", Good);
                if (Redeemed != null) Redeemed();
            }
            else
            {
                Say(result == GiftResult.Unknown ? "Mã không đúng. Bạn kiểm tra lại từng chữ và số nhé."
                    : result == GiftResult.TrialRunning ? "Bạn đang dùng thử một mã khác. Hết giờ rồi nhập mã này nhé."
                    : "Mã này đã dùng trên máy này rồi. Mỗi mã chỉ dùng được một lần.", Bad);
                _code.SelectAll();
            }
            _code.Focus();
            RefreshTimeLeft();
        }

        private void Say(string text, Color color)
        {
            _message.Text = text;
            _message.ForeColor = color;
        }

        public void RefreshTimeLeft()
        {
            string text = _state.IsTrialActive ? "Đang dùng thử, còn " + GiftCodes.FormatLeft(_state.TrialLeft) : "";
            if (_left.Text != text) _left.Text = text;
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == Keys.Escape)
            {
                Close();
                return true;
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            using (Pen outer = new Pen(Color.FromArgb(215, 255, 212, 95), 2f)) e.Graphics.DrawRectangle(outer, 1, 1, Width - 3, Height - 3);
        }
    }
}
