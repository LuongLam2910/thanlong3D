using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace DesktopDragon3D
{
    // =========================================================================
    // LIVE 60-FPS 3D DRAGON FITTING ROOM STAGE (PREVIEW ANY SKIN & GEAR!)
    // =========================================================================
    internal sealed class DragonFittingStageControl : Control
    {
        private readonly DragonStateData _state;
        private readonly DragonAssetBundle _assets;
        private readonly Dragon3DRenderer _dragonRenderer;
        private readonly PhoenixRenderer _phoenixRenderer;
        private readonly GoatRenderer _goatRenderer;
        private readonly PikachuRenderer _pikachuRenderer;
        private readonly WukongRenderer _wukongRenderer;
        private readonly RavenRenderer _ravenRenderer;
        private readonly DemonRenderer _demonRenderer;
        private Dragon3DRenderer _previewRenderer;      // the one of the mascot on the stage
        private MascotKind _mascot = MascotKind.Dragon;

        private DragonVisualLoadout _previewLoadout;
        private bool _previewSleeping = false;
        private float _previewFireTimer = 0.0f;
        private bool _mouseAiming = false;
        private Point _aimPt;
        private double _time = 0.0;
        private const float HeadPlace = 0.475f;     // where the dragon's head hovers, so that its tail stays inside too
        private float _backOff = 0.0f;      // 0..1, how far a mascot other than the dragon has moved back to make room for its fire
        private string _tryingLabel = "giữ chuột và kéo trong khung để tung chiêu";

        public DragonFittingStageControl(DragonStateData state, DragonAssetBundle assets)
        {
            _state = state;
            _assets = assets;
            _dragonRenderer = new Dragon3DRenderer(assets);
            _phoenixRenderer = new PhoenixRenderer(assets);
            _goatRenderer = new GoatRenderer(assets);
            _pikachuRenderer = new PikachuRenderer(assets);
            _wukongRenderer = new WukongRenderer(assets);
            _ravenRenderer = new RavenRenderer(assets);
            _demonRenderer = new DemonRenderer(assets);
            _previewRenderer = _dragonRenderer;

            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true);
            BackColor = Color.FromArgb(16, 13, 24);
            Cursor = Cursors.Cross;

            ResetToActualEquipped();
            InitGracefulStagePose(200f, 145f, 0.70f);
            Resize += delegate
            {
                if (Width > 40 && Height > 40) PutInPlace();
            };

            MouseDown += delegate(object s, MouseEventArgs e)
            {
                if (e.Button == MouseButtons.Left || e.Button == MouseButtons.Middle)
                {
                    _mouseAiming = true;
                    _previewSleeping = false;
                    _aimPt = e.Location;
                }
            };
            MouseMove += delegate(object s, MouseEventArgs e)
            {
                if (_mouseAiming) _aimPt = e.Location;
            };
            MouseUp += delegate { _mouseAiming = false; };
        }

        // The dragon is laid out along a curve; the others are placed by their own shape.
        private void PutInPlace()
        {
            if (_mascot != MascotKind.Dragon) _previewRenderer.ResetPose(Width * 0.5f, Height * 0.5f);
            else InitGracefulStagePose(Width * HeadPlace + 36f * StageScale, Height * 0.54f, StageScale);
        }

        // Chooses who stands on the stage and at which Star (1★..5★).
        public void SetMascot(MascotKind kind, int star)
        {
            int clamped = Math.Max(1, Math.Min(MascotCatalog.MaxStar, star));
            bool changedKind = (kind != _mascot);
            bool changedDragonStar = (kind == MascotKind.Dragon && _dragonRenderer.DragonStar != clamped);
            _mascot = kind;
            _previewRenderer = kind == MascotKind.Goat ? _goatRenderer : kind == MascotKind.Pikachu ? _pikachuRenderer
                : kind == MascotKind.Wukong ? _wukongRenderer : kind == MascotKind.Raven ? _ravenRenderer : kind == MascotKind.Demon ? _demonRenderer : kind == MascotKind.Phoenix ? _phoenixRenderer : _dragonRenderer;
            _previewRenderer.FormStar = clamped;
            if (changedKind || changedDragonStar)
            {
                _previewRenderer.Particles.Clear();
                PutInPlace();
            }
        }

        // Previews a specific 1★..5★ evolution form of a mascot on the 3D stage!
        public void PreviewMascotStar(MascotKind kind, int star)
        {
            int clamped = Math.Max(1, Math.Min(5, star));
            _previewSleeping = false;
            DragonVisualLoadout activeGear = _state.GetLoadout(kind);
            if (kind == MascotKind.Dragon && clamped != _state.GetFormStar(MascotKind.Dragon))
            {
                // Showcase the pure iconic 1★..5★ Dragon evolution form while keeping the user's Breath element!
                DragonStage stg = DragonCatalog.Get(clamped);
                _previewLoadout = new DragonVisualLoadout
                {
                    PaletteIdx = stg.Look.DefaultPaletteIndex,
                    BreathCode = activeGear.BreathCode,
                    ArmorCode = 0,
                    RobeCode = 0,
                    HatCode = 0,
                    EyeCode = 0,
                    WhiskerCode = 0,
                    ClawCode = 0
                };
            }
            else
            {
                _previewLoadout = activeGear;
            }
            SetMascot(kind, clamped);
            if (kind == MascotKind.Dragon)
                InitGracefulStagePose(Width * HeadPlace + 36f * StageScale, Height * 0.54f, StageScale);
        }

        public string Caption
        {
            set { _tryingLabel = value; }
        }

        private RealmInfo StageLook
        {
            get
            {
                return MascotCatalog.GetLook(_mascot, _previewRenderer.FormStar, _previewLoadout.SkinCode);
            }
        }

        private int StageJoints
        {
            get
            {
                return _mascot != MascotKind.Dragon
                    ? StageLook.SpineCount
                    : DragonCatalog.Get(_dragonRenderer.DragonStar).SpineCount;
            }
        }

        // Smaller while it rests, when it is too tall to stand on the cloud.
        private float StageScale
        {
            get
            {
                float scale = AwakeScale, tall = _previewRenderer.RestingHeight * scale;
                if (tall <= 0f) return scale;
                return scale * (1f - _previewRenderer.PerchBlend * Math.Max(0f, 1f - (LowestCushion - CaptionRoom) / tall));
            }
        }

        private const float CaptionRoom = 32f;
        private float LowestCushion { get { return Height - GetCloudSize().Height * 0.46f; } }

        // Where the feet are while it rests: in the middle, or as far down as its head needs.
        private float CushionY
        {
            get
            {
                float usual = Height * 0.54f + GetCloudSize().Height * 0.10f, tall = _previewRenderer.RestingHeight * StageScale;
                return tall <= 0f ? usual : Math.Max(usual, Math.Min(LowestCushion, CaptionRoom + tall));
            }
        }

        private float AwakeScale
        {
            get
            {
                if (_mascot == MascotKind.Dragon)
                {
                    float baseScale = Height < 230 ? 0.56f : Math.Min(0.86f, Math.Max(0.74f, Height / 440f));
                    float starFrac = (_dragonRenderer.DragonStar - 1) / 4.0f; // 0.0 at 1★ -> 1.0 at 5★
                    return baseScale * (0.58f + 0.46f * starFrac);
                }
                // Fit the whole animal, tail included, then keep small stars visibly smaller.
                RectangleF box = _previewRenderer.GetFlightBox();
                float tall = Math.Min(Height, Width * 0.84f);
                float fit = Math.Min(Width * 0.93f / box.Width, (tall - 30f) * 0.96f / box.Height);
                float grown = _mascot == MascotKind.Goat
                    ? 0.82f * (float)Math.Sqrt(GoatCatalog.Get(_goatRenderer.Star).Scale)
                    : _mascot == MascotKind.Pikachu ? (float)Math.Sqrt(PikachuCatalog.Get(_pikachuRenderer.FormStar).Scale)
                    : _mascot == MascotKind.Wukong ? (float)Math.Sqrt(WukongCatalog.Get(_wukongRenderer.FormStar).Scale)
                    : _mascot == MascotKind.Raven ? (float)Math.Sqrt(RavenCatalog.Get(_ravenRenderer.FormStar).Scale)
                    : _mascot == MascotKind.Demon ? (float)Math.Sqrt(DemonCatalog.Get(_demonRenderer.FormStar).Scale)
                    : 1.15f * (float)Math.Sqrt(PhoenixCatalog.Get(_phoenixRenderer.Star).Scale);
                return Math.Min(fit, grown * tall / 254f);
            }
        }

        private SizeF GetCloudSize()
        {
            float cw = Math.Min(Math.Min(210f, Width * 0.58f), Height * 1.05f);
            return new SizeF(cw, cw * ((float)_assets.CloudNest.Height / (float)_assets.CloudNest.Width));
        }

        public bool PreviewSleeping
        {
            get { return _previewSleeping; }
            set { _previewSleeping = value; }
        }

        public void SetPreviewLoadout(Dictionary<EquipCategory, string> previewMap, string lastTriedName)
        {
            _previewLoadout = DragonVisualLoadout.FromDictionary(previewMap, _state.GetCurrentRealm(), _mascot);
            if (!string.IsNullOrEmpty(lastTriedName))
                _tryingLabel = lastTriedName;
            else
                _tryingLabel = "trang bị đang mặc";
        }

        public void ResetToActualEquipped()
        {
            _previewLoadout = _state.GetLoadout(_mascot);
            _tryingLabel = _mascot == MascotKind.Wukong ? "bấm một món để mặc thử, kéo chuột để vung gậy" : _mascot == MascotKind.Raven ? "bấm một món để mặc thử, kéo chuột để vung liềm" : _mascot == MascotKind.Demon ? "bấm một món để mặc thử, kéo chuột để vung đao" : "bấm một món để mặc thử, kéo chuột để phun lửa";
            _previewSleeping = false;
        }

        private void InitGracefulStagePose(float hx, float hy, float scale)
        {
            int joints = StageJoints;
            float span = 0.55f + 0.45f * ((_dragonRenderer.DragonStar - 1) / 4.0f);
            PointF[] stageCurve = new PointF[]
            {
                new PointF(hx, hy),
                new PointF(hx - 48f * scale * span, hy + 18f * scale),
                new PointF(hx - 108f * scale * span, hy - 14f * scale),
                new PointF(hx - 168f * scale * span, hy + 16f * scale),
                new PointF(hx - 222f * scale * span, hy - 8f * scale)
            };
            _previewRenderer.SetSculptedPortraitPose(stageCurve, joints, -3f, 1.0f, scale, _previewLoadout.WhiskerCode);
        }

        public void TriggerPreviewBreath()
        {
            _previewSleeping = false;
            _previewFireTimer = 1.25f;
        }

        public void StepPreview(float dt)
        {
            _time += dt;
            if (_previewFireTimer > 0f) _previewFireTimer = Math.Max(0f, _previewFireTimer - dt);

            float cx = Width * HeadPlace;
            float cy = Height * 0.54f;

            float scale = StageScale;
            int joints = StageJoints;

            float headX, headY, headAng;
            if (_mascot != MascotKind.Dragon)
            {
                bool firing = !_previewSleeping && (_mouseAiming || _previewFireTimer > 0f);
                _backOff += ((firing ? 1f : 0f) - _backOff) * Math.Min(1f, dt * 4f);
                PlaceHead(scale, out headX, out headY);
                float pitch = _previewSleeping ? 0f : -10f;
                if (_mouseAiming)
                    pitch = (float)(Math.Atan2(_aimPt.Y - headY, Math.Max(24f, Math.Abs(_aimPt.X - headX))) * 180.0 / Math.PI);
                headAng = _previewRenderer.FacingSign >= 0f ? pitch : 180f - pitch;
            }
            else if (_previewSleeping)
            {
                headX = Width * 0.52f + 12f * scale + (float)Math.Sin(_time * 1.3) * 4f;
                headY = cy - 6f * scale + (float)Math.Cos(_time * 1.3) * 4f;
                headAng = 8f;
                _previewRenderer.FacingSign = 1.0f;
            }
            else if (_mouseAiming)
            {
                headX = Width * 0.40f;
                headY = cy + 8f * scale;
                float dx = _aimPt.X - headX;
                float dy = _aimPt.Y - headY;
                _previewRenderer.FacingSign = (dx >= -10f) ? 1.0f : -1.0f;
                float fwdDx = Math.Max(24f, dx * _previewRenderer.FacingSign);
                float localPitch = (float)(Math.Atan2(dy, fwdDx) * 180.0 / Math.PI);
                if (localPitch < -58f) localPitch = -58f;
                if (localPitch > 6f) localPitch = 6f;
                headAng = (_previewRenderer.FacingSign >= 0f) ? localPitch : (180f - localPitch);
            }
            else if (_previewFireTimer > 0f)
            {
                headX = cx + 34f * scale;
                headY = cy + 4f * scale + (float)Math.Sin(_time * 3.2) * 6f * scale;
                headAng = -13f;
                _previewRenderer.FacingSign = 1.0f;
            }
            else
            {
                headX = cx + 36f * scale + (float)Math.Cos(_time * 1.6) * 16f * scale;
                headY = cy - 4f * scale + (float)Math.Sin(_time * 3.2) * 10f * scale;
                headAng = (float)Math.Cos(_time * 3.2) * 6f - 4f;
                _previewRenderer.FacingSign = 1.0f;
            }

            _previewRenderer.PerchBlend += ((_previewSleeping ? 1f : 0f) - _previewRenderer.PerchBlend) * Math.Min(1f, dt * 5f);
            _previewRenderer.SleepBlend += ((_previewSleeping ? 1f : 0f) - _previewRenderer.SleepBlend) * Math.Min(1f, dt * 5f);
            // Gentle aerial breeze keeps the hovering 3D mannequin dragon gracefully extended in an S-wave!
            _previewRenderer.Breeze = !_previewSleeping && _mascot == MascotKind.Dragon ? 42f * scale : 0f;
            _previewRenderer.StepKinematics(dt, headX, headY, headAng, scale, joints, _previewSleeping ? 5f : 180f, _previewLoadout.WhiskerCode, new PointF(Width * 0.5f, cy + 16f * scale), StageLook);

            if (!_previewSleeping && (_mouseAiming || _previewFireTimer > 0f))
            {
                PointF? targetPt = _mouseAiming ? (PointF?)new PointF(_aimPt.X, _aimPt.Y) : null;
                _previewRenderer.StreamContinuous3DBreath(dt, _previewLoadout.BreathCode, scale, 0f, 0f, targetPt);
            }

            Invalidate();
        }

        // Where the head of any mascot but the dragon goes, so that the whole animal stands in the middle.
        private void PlaceHead(float scale, out float headX, out float headY)
        {
            float midX = Width * 0.5f;
            if (_previewSleeping)
            {
                PointF rest = _previewRenderer.GetPerchHeadOffset(scale);
                _previewRenderer.FacingSign = 1.0f;
                headX = midX + rest.X;
                headY = CushionY + rest.Y;
                return;
            }

            _previewRenderer.FacingSign = (_mouseAiming && _aimPt.X < midX) ? -1.0f : 1.0f;

            // Center the animal on the stage; when it breathes fire it backs off to leave room for the flames.
            RectangleF box = _previewRenderer.GetFlightBox();
            float centerX = (box.Left + box.Right) * 0.5f * scale, centerY = (box.Top + box.Bottom) * 0.5f * scale;
            PointF sway = _previewRenderer.GetHoverSway(_time, scale);
            headX = midX - _previewRenderer.FacingSign * (centerX + Width * 0.14f * _backOff) + sway.X * 0.25f;
            headY = 15f + Height * 0.5f - centerY + sway.Y * 0.45f;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _dragonRenderer.Dispose();
                _phoenixRenderer.Dispose();
                _goatRenderer.Dispose();
                _pikachuRenderer.Dispose();
                _wukongRenderer.Dispose();
            }
            base.Dispose(disposing);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.InterpolationMode = InterpolationMode.Bilinear;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;

            RealmInfo realm = StageLook;

            // Rich celestial sanctuary stage background
            using (LinearGradientBrush bg = new LinearGradientBrush(
                ClientRectangle,
                Color.FromArgb(26, 20, 40),
                Color.FromArgb(13, 10, 20),
                LinearGradientMode.Vertical))
            {
                g.FillRectangle(bg, ClientRectangle);
            }

            // Radial spotlight behind the 3D mannequin dragon
            float cx = Width * 0.5f;
            float cy = Height * 0.54f;
            float rad = Math.Min(Width, Height) * 0.46f;
            if (rad > 10f)
            {
                using (GraphicsPath gp = new GraphicsPath())
                {
                    gp.AddEllipse(cx - rad, cy - rad * 0.75f, rad * 2f, rad * 1.5f);
                    using (PathGradientBrush pgb = new PathGradientBrush(gp))
                    {
                        pgb.CenterColor = Color.FromArgb(65, realm.PrimaryColor);
                        pgb.SurroundColors = new Color[] { Color.FromArgb(0, realm.PrimaryColor) };
                        g.FillPath(pgb, gp);
                    }
                }
            }

            // Miniature 3D Cloud Nest pedestal at bottom of stage
            if (_assets.CloudNest != null)
            {
                float cw = GetCloudSize().Width;
                float ch = GetCloudSize().Height;
                float cloudY = _previewSleeping ? (CushionY - ch * 0.32f) : (Height - ch * 0.91f);
                g.DrawImage(_assets.CloudNest, cx - cw * 0.5f, cloudY, cw, ch);
            }

            // Render the Live 3D Articulated Dragon wearing the Preview Loadout!
            _previewRenderer.RenderDragon(
                g, 0, 0, Width, Height,
                realm, _previewLoadout, StageScale, StageJoints,
                _previewSleeping ? 8f : 180f,
                _previewSleeping, 0.35f);

            // Sleek Rounded Stage Frame & Translucent Pill Caption Banner
            UiKit.StrokeRound(g, new Rectangle(1, 1, Width - 2, Height - 2), 10f, Color.FromArgb(165, 255, 208, 85), 1.4f);

            string cap = "Xem thử: " + _tryingLabel;
            using (Font fHdr = new Font("Segoe UI", 8.2f, FontStyle.Bold))
            using (SolidBrush bHdr = new SolidBrush(Color.FromArgb(245, 255, 224, 120)))
            {
                float capW = Math.Min(Width - 16f, g.MeasureString(cap, fHdr).Width + 18f);
                RectangleF pill = new RectangleF(8f, 7f, Math.Max(60f, capW), 22f);
                using (GraphicsPath pp = UiDraw.RoundRect(pill.X, pill.Y, pill.Width, pill.Height, 7.5f))
                using (SolidBrush bTagBg = new SolidBrush(Color.FromArgb(205, 16, 13, 28)))
                using (Pen pRim = new Pen(Color.FromArgb(120, 255, 214, 98), 1f))
                using (StringFormat sf = new StringFormat(StringFormatFlags.NoWrap) { LineAlignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter })
                {
                    g.FillPath(bTagBg, pp);
                    g.DrawPath(pRim, pp);
                    g.DrawString(cap, fHdr, bHdr, new RectangleF(pill.X + 9f, pill.Y, pill.Width - 14f, pill.Height), sf);
                }
            }
        }
    }

    // =========================================================================
    // OWNER-DRAWN VISUAL RPG SHOP ITEM CARD WITH 3D ARTWORK THUMBNAIL
    // =========================================================================
    internal sealed class VisualShopCardControl : Control
    {
        private readonly ShopItemDef _item;
        private readonly Bitmap _thumb;
        private bool _isOwned;
        private bool _isEquipped;
        private bool _isPreviewing;
        private bool _canAfford;

        private bool _cardHovered = false;
        private bool _tryHovered = false;
        private bool _buyHovered = false;

        private RectangleF _rcTryBtn;
        private RectangleF _rcBuyBtn;

        public event Action<ShopItemDef> TryClicked;
        public event Action<ShopItemDef> ActionClicked;

        public VisualShopCardControl(ShopItemDef item, Bitmap thumb)
        {
            _item = item;
            _thumb = thumb;
            Title = item.Name;
            Description = item.Description;

            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true);
            Size = new Size(286, 100);
            Margin = new Padding(5);
            Cursor = Cursors.Hand;
        }

        public ShopItemDef Item { get { return _item; } }

        public string Title, Description;       // as the chosen mascot calls the item
        public bool Lent;                        // not bought: a gift code lets the user wear it for a while

        public void UpdateCardState(bool owned, bool equipped, bool previewing, bool canAfford)
        {
            _isOwned = owned;
            _isEquipped = equipped;
            _isPreviewing = previewing;
            _canAfford = canAfford;
            Invalidate();
        }

        protected override void OnMouseEnter(EventArgs e) { _cardHovered = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e)
        {
            _cardHovered = false;
            _tryHovered = false;
            _buyHovered = false;
            Invalidate();
            base.OnMouseLeave(e);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            bool th = _rcTryBtn.Contains(e.Location);
            bool bh = _rcBuyBtn.Contains(e.Location);
            if (th != _tryHovered || bh != _buyHovered)
            {
                _tryHovered = th;
                _buyHovered = bh;
                Invalidate();
            }
            base.OnMouseMove(e);
        }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            base.OnMouseClick(e);
            if (e.Button != MouseButtons.Left) return;

            if (_rcBuyBtn.Contains(e.Location))
            {
                if (ActionClicked != null) ActionClicked(_item);
                return;
            }
            // Clicking [Xem Thử] OR clicking anywhere on the visual card tries it on the 3D Dragon!
            if (TryClicked != null) TryClicked(_item);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;

            Color bgTop = _isEquipped
                ? Color.FromArgb(34, 52, 42)
                : (_isPreviewing ? Color.FromArgb(44, 36, 64) : (_cardHovered ? Color.FromArgb(38, 32, 54) : Color.FromArgb(28, 23, 40)));
            Color bgBot = _isEquipped
                ? Color.FromArgb(22, 34, 28)
                : Color.FromArgb(19, 16, 28);

            using (GraphicsPath cardPath = UiDraw.RoundRect(1, 1, Width - 3, Height - 3, 10f))
            {
                using (LinearGradientBrush bgBr = new LinearGradientBrush(ClientRectangle, bgTop, bgBot, LinearGradientMode.Vertical))
                {
                    g.FillPath(bgBr, cardPath);
                }

                Color borderCol = _isEquipped
                    ? Color.FromArgb(230, 85, 240, 165)
                    : (_isPreviewing ? Color.FromArgb(245, 255, 218, 90) : (_cardHovered ? Color.FromArgb(195, _item.AccentColor) : Color.FromArgb(85, 78, 110)));
                float bw = (_isEquipped || _isPreviewing) ? 1.8f : 1.1f;
                using (Pen bPen = new Pen(borderCol, bw))
                {
                    g.DrawPath(bPen, cardPath);
                }
            }

            // 1. 80x80 Pre-Sharpened 1:1 Pixel-Exact 3D Artwork Thumbnail on Left!
            if (_cardHovered || _isPreviewing || _isEquipped)
            {
                Color glowCol = _isEquipped ? Color.FromArgb(80, 245, 170) : _item.AccentColor;
                using (GraphicsPath gp = UiDraw.RoundRect(8f, 8f, 84f, 84f, 11f))
                using (Pen glowPen = new Pen(Color.FromArgb(_isEquipped || _isPreviewing ? 165 : 110, glowCol), 1.6f))
                {
                    g.DrawPath(glowPen, gp);
                }
            }
            if (_thumb != null)
            {
                if (_thumb.Width != 80 || _thumb.Height != 80)
                {
                    MascotRoomForm.DrawFitted(g, _thumb, new RectangleF(10f, 10f, 80f, 80f));
                }
                else
                {
                    InterpolationMode prevInterp = g.InterpolationMode;
                    PixelOffsetMode prevOffset = g.PixelOffsetMode;
                    g.InterpolationMode = InterpolationMode.NearestNeighbor;
                    g.PixelOffsetMode = PixelOffsetMode.Half;
                    g.DrawImage(_thumb, new Rectangle(10, 10, 80, 80));
                    g.InterpolationMode = prevInterp;
                    g.PixelOffsetMode = prevOffset;
                }
            }

            if (_isPreviewing)
            {
                RectangleF badgeRc = new RectangleF(13f, 72f, 74f, 16f);
                using (GraphicsPath bp = UiDraw.RoundRect(badgeRc.X, badgeRc.Y, badgeRc.Width, badgeRc.Height, 5f))
                using (SolidBrush bb = new SolidBrush(Color.FromArgb(228, 130, 84, 16)))
                using (Font bf = new Font("Segoe UI", 6.5f, FontStyle.Bold))
                using (SolidBrush bt = new SolidBrush(Color.FromArgb(255, 248, 195)))
                {
                    g.FillPath(bb, bp);
                    StringFormat sfc = new StringFormat();
                    sfc.Alignment = StringAlignment.Center;
                    sfc.LineAlignment = StringAlignment.Center;
                    g.DrawString("Đang thử", bf, bt, badgeRc, sfc);
                }
            }

            // 2. Item Name & Description in Middle (auto-fits font size so ZERO item names ever truncate!)
            float textLeft = 96f;
            float btnW = 79f;
            float btnLeft = Width - btnW - 8f;
            float textW = Math.Max(84f, btnLeft - textLeft - 4f);

            float namePt = 9.0f;
            while (namePt > 7.4f)
            {
                using (Font fProbe = new Font("Segoe UI", namePt, FontStyle.Bold))
                {
                    if (g.MeasureString(Title, fProbe).Width <= textW + 6f) break;
                }
                namePt -= 0.3f;
            }
            using (Font fName = new Font("Segoe UI", namePt, FontStyle.Bold))
            using (SolidBrush bName = new SolidBrush(_item.AccentColor))
            {
                StringFormat sfNoWrap = new StringFormat(StringFormatFlags.NoWrap);
                sfNoWrap.Trimming = StringTrimming.None;
                g.DrawString(Title, fName, bName, new RectangleF(textLeft, 10f, textW + 10f, 20f), sfNoWrap);
            }

            using (Font fDesc = new Font("Segoe UI", 7.6f, FontStyle.Regular))
            using (SolidBrush bDesc = new SolidBrush(Color.FromArgb(204, 200, 222)))
            {
                g.DrawString(Description, fDesc, bDesc, new RectangleF(textLeft, 29f, textW + 2f, 44f));
            }

            // RPG PvP Combat Stats at the bottom of every Shop Card, on two lines when one would run into the buttons
            string statBadge = CombatStatsCalculator.GetShopCardStatBadge(_item);
            if (!string.IsNullOrEmpty(statBadge))
            {
                using (Font fStat = new Font("Segoe UI", 6.9f, FontStyle.Bold))
                using (SolidBrush bStat = new SolidBrush(Color.FromArgb(255, 225, 110)))
                using (StringFormat atBottom = new StringFormat())
                {
                    atBottom.LineAlignment = StringAlignment.Far;
                    g.DrawString(statBadge, fStat, bStat, new RectangleF(textLeft, 58f, textW + 4f, 33f), atBottom);
                }
            }

            // 3. Right Buttons: Top [Xem Thử] + Bottom [Đổi Điểm / Mặc Ngay / Đang Mặc]
            _rcTryBtn = new RectangleF(btnLeft, 12f, btnW, 27f);
            Color tryBg = _isPreviewing
                ? Color.FromArgb(88, 66, 125)
                : (_tryHovered ? Color.FromArgb(62, 52, 92) : Color.FromArgb(42, 36, 64));
            Color tryBd = _isPreviewing ? Color.FromArgb(215, 185, 255) : Color.FromArgb(120, 110, 155);
            DrawButtonPill(g, _rcTryBtn, _isPreviewing ? "✓ Đang thử" : "Xem thử", tryBg, tryBd, Color.FromArgb(240, 235, 255), false, 0);

            _rcBuyBtn = new RectangleF(btnLeft, 45f, btnW, 42f);
            string lentMark = Lent ? "\n(dùng thử)" : "";
            if (_isEquipped)
            {
                DrawButtonPill(g, _rcBuyBtn, "✓ Đang mặc" + lentMark, Color.FromArgb(30, 112, 76), Color.FromArgb(95, 245, 175), Color.FromArgb(220, 255, 235), false, 0);
            }
            else if (_isOwned)
            {
                Color eqBg = _buyHovered ? Color.FromArgb(118, 90, 28) : Color.FromArgb(92, 70, 22);
                DrawButtonPill(g, _rcBuyBtn, "Mặc ngay" + lentMark, eqBg, Color.FromArgb(255, 215, 95), Color.FromArgb(255, 245, 195), false, 0);
            }
            else
            {
                Color buyBg = _canAfford
                    ? (_buyHovered ? Color.FromArgb(172, 112, 22) : Color.FromArgb(142, 90, 18))
                    : Color.FromArgb(40, 36, 52);
                Color buyBd = _canAfford ? Color.FromArgb(255, 222, 95) : Color.FromArgb(75, 70, 92);
                Color buyFg = _canAfford ? Color.FromArgb(255, 248, 205) : Color.FromArgb(150, 145, 168);
                DrawButtonPill(g, _rcBuyBtn, "Đổi điểm", buyBg, buyBd, buyFg, true, _item.Cost);
            }
        }

        private static void DrawButtonPill(Graphics g, RectangleF rc, string label, Color bg, Color border, Color fg, bool showCost, long cost)
        {
            using (GraphicsPath p = UiDraw.RoundRect(rc.X, rc.Y, rc.Width, rc.Height, 7f))
            using (SolidBrush b = new SolidBrush(bg))
            using (Pen pen = new Pen(border, 1.1f))
            {
                g.FillPath(b, p);
                g.DrawPath(pen, p);
            }

            StringFormat sf = new StringFormat();
            sf.Alignment = StringAlignment.Center;
            sf.LineAlignment = StringAlignment.Center;

            if (!showCost)
            {
                using (Font f = new Font("Segoe UI", 7.8f, FontStyle.Bold))
                using (SolidBrush tb = new SolidBrush(fg))
                {
                    g.DrawString(label, f, tb, rc, sf);
                }
            }
            else
            {
                using (Font fTop = new Font("Segoe UI", 7.2f, FontStyle.Bold))
                using (Font fCost = new Font("Segoe UI", 7.8f, FontStyle.Bold))
                using (SolidBrush tb = new SolidBrush(fg))
                {
                    g.DrawString(label, fTop, tb, new RectangleF(rc.X, rc.Y + 2f, rc.Width, 16f), sf);
                    string cStr = string.Format("{0:N0}", cost);
                    SizeF csz = g.MeasureString(cStr, fCost);
                    float totalW = csz.Width + 11f;
                    float startX = rc.X + (rc.Width - totalW) * 0.5f;
                    UiDraw.DrawGemIcon(g, startX + 4.5f, rc.Y + 27f, 4.2f, Color.FromArgb(95, 240, 195));
                    g.DrawString(cStr, fCost, tb, startX + 10.5f, rc.Y + 19.5f);
                }
            }
        }
    }

    // =========================================================================
    // WHAT A MASCOT WEARS NOW: ONE TILE PER GEAR SLOT, CLICK TO CHANGE IT
    // =========================================================================
    internal sealed class WornGearControl : Control
    {
        private const int Columns = 4;
        private const float TileHeight = 46f, Gap = 6f, FirstRow = 27f;
        private readonly DragonStateData _state;
        private readonly DragonAssetBundle _assets;
        private EquipCategory[] _slots = new EquipCategory[0];
        private MascotKind _kind;
        private int _hoverSlot = -1;

        public event Action<EquipCategory> SlotClicked;

        public WornGearControl(DragonStateData state, DragonAssetBundle assets)
        {
            _state = state;
            _assets = assets;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true);
            BackColor = Color.FromArgb(25, 20, 36);
        }

        public void SetView(MascotKind kind)
        {
            _kind = kind;
            _slots = ShopCatalog.GetCategories(kind);
            Height = HeightFor(kind);
            Invalidate();
        }

        public static int HeightFor(MascotKind kind)
        {
            int rows = (ShopCatalog.GetCategories(kind).Length + Columns - 1) / Columns;
            return (int)(FirstRow + rows * (TileHeight + Gap) + 4f);
        }

        private RectangleF GetTile(int slot)
        {
            float w = (Width - 20f - Gap * (Columns - 1)) / Columns;
            return new RectangleF(10f + slot % Columns * (w + Gap), FirstRow + slot / Columns * (TileHeight + Gap), w, TileHeight);
        }

        private int HitSlot(Point p)
        {
            for (int i = 0; i < _slots.Length; i++)
                if (GetTile(i).Contains(p)) return i;
            return -1;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            int slot = HitSlot(e.Location);
            if (slot != _hoverSlot) { _hoverSlot = slot; Cursor = slot >= 0 ? Cursors.Hand : Cursors.Default; Invalidate(); }
            base.OnMouseMove(e);
        }

        protected override void OnMouseLeave(EventArgs e) { _hoverSlot = -1; Invalidate(); base.OnMouseLeave(e); }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            int slot = HitSlot(e.Location);
            if (e.Button == MouseButtons.Left && slot >= 0 && SlotClicked != null) SlotClicked(_slots[slot]);
            base.OnMouseClick(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;

            using (Font fHead = new Font("Segoe UI", 8.6f, FontStyle.Bold))
            using (Font fSlot = new Font("Segoe UI", 7.8f, FontStyle.Bold))
            using (Font fItem = new Font("Segoe UI", 7.4f, FontStyle.Regular))
            using (SolidBrush gold = new SolidBrush(Color.FromArgb(255, 218, 110)))
            using (SolidBrush light = new SolidBrush(Color.FromArgb(232, 228, 244)))
            using (Pen edge = new Pen(Color.FromArgb(80, 74, 104), 1.1f))
            using (StringFormat oneLine = new StringFormat(StringFormatFlags.NoWrap))
            {
                oneLine.Trimming = StringTrimming.EllipsisCharacter;
                g.DrawString("Trang bị đang mặc (bấm để đổi)", fHead, gold, 9f, 6f);
                for (int i = 0; i < _slots.Length; i++)
                {
                    RectangleF rc = GetTile(i);
                    ShopItemDef item = _state.GetEquippedItem(_slots[i]);
                    using (GraphicsPath p = UiDraw.RoundRect(rc.X, rc.Y, rc.Width, rc.Height, 8f))
                    using (SolidBrush bg = new SolidBrush(i == _hoverSlot ? Color.FromArgb(48, 40, 68) : Color.FromArgb(30, 25, 43)))
                    {
                        g.FillPath(bg, p);
                        g.DrawPath(edge, p);
                    }
                    MascotRoomForm.DrawFitted(g, _assets.GetItemCard(item, _kind), new RectangleF(rc.X + 4f, rc.Y + 4f, 38f, 38f));
                    using (SolidBrush accent = new SolidBrush(item.AccentColor))
                    {
                        g.DrawString(ShopCatalog.GetCategoryTitle(_slots[i], _kind), fSlot, light, rc.X + 45f, rc.Y + 7f);
                        g.DrawString(ShopCatalog.NameFor(item, _kind), fItem, accent, new RectangleF(rc.X + 45f, rc.Y + 24f, rc.Width - 47f, 16f), oneLine);
                    }
                }
            }
        }
    }

    // =========================================================================
    // VISUAL SHOP & 3D FITTING ROOM FORM (SUPPORTS COMPACT SIDE BOX & FULL VIEW!)
    // =========================================================================
    internal sealed class DragonShopForm : Form
    {
        private readonly DragonStateData _state;
        private readonly DragonAssetBundle _assets;

        private EquipCategory _activeTab = EquipCategory.Skin;
        private readonly Dictionary<EquipCategory, string> _previewMap = new Dictionary<EquipCategory, string>();
        private string _lastTriedItemId = "";
        private MascotKind _knownMascot;

        // The menu goes: choose a mascot, then one of its tabs (its evolution, or a kind of gear it can wear).
        private MascotKind _viewKind;
        private readonly List<MascotCardControl> _mascotCards = new List<MascotCardControl>();
        private bool _growthTab = true;
        private Button _btnGrowthTab;
        private int _viewStar;
        private int _knownStar;
        private MascotGrowthControl _growth;
        private WornGearControl _wornGear;

        // Custom Header & Top Stats
        private Panel _headerPanel;
        private Label _lblTitle;
        private Button _btnTikTok;
        private Button _btnGiftCode;
        private Button _btnFriends;
        private Button _btnOpenArena;
        private Button _btnSwitchCompact;
        private Button _btnClose;

        private Panel _statsBar;
        private Label _lblLevelRealm;
        private Label _lblUnifiedTotal;
        private Label _lblPoints;
        private Panel _expTrack;
        private Panel _expFill;

        // Category Tabs & Cards Grid
        private Panel _tabsPanel;
        private readonly List<Button> _tabBtns = new List<Button>();
        private readonly Font _narrowTabFont = new Font("Segoe UI", 7.5f, FontStyle.Bold);
        private FlowLayoutPanel _cardsFlow;
        private readonly List<VisualShopCardControl> _activeCards = new List<VisualShopCardControl>();

        // Live 3D Fitting Room Stage + Controls
        private Panel _stageContainer;
        private DragonFittingStageControl _fittingStage;
        private Button _btnTestFire;
        private Button _btnTestSleep;
        private Button _btnResetPreview;
        private Button _btnBringOut;

        private Panel _slidersPanel;
        private GoldenSliderControl _sldDragon;
        private Label _lblSizeNote;             // in its place while the level decides the size
        private Label _lblDragonPct;
        private GoldenSliderControl _sldNest;
        private Label _lblNestPct;
        private Button _btnHideNest;
        private Button _btnFollowToggle;

        private bool _draggingHeader = false;
        private Point _dragStartScreen;
        private Point _dragStartForm;
        private bool _syncing = false;

        public event Action SettingsOrEquipChanged;
        public event Action<ShopItemDef> RealItemEquipped;
        public event Action GiftCodeRequested;
        public event Action OpenMultiplayerRequested;
        public event Action OpenFriendsRequested;
        public event Action OpenTikTokRequested;
        public event Action MascotChanged;

        public DragonShopForm(DragonStateData state, DragonAssetBundle assets, Icon appIcon, bool startCompact)
        {
            _state = state;
            _assets = assets;
            _state.ShopCompactMode = startCompact;

            CopyEquippedToPreview();

            Text = "Cửa hàng — Thần Long 3D";
            Icon = appIcon;
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            TopMost = true;
            BackColor = Color.FromArgb(18, 15, 26);
            ForeColor = Color.FromArgb(242, 238, 248);
            Font = new Font("Segoe UI", 9f, FontStyle.Regular);
            DoubleBuffered = true;

            BuildAllControls();
            _knownMascot = _state.ActiveMascot;
            _viewKind = _state.ActiveMascot;
            _knownStar = _state.GetFormStar(_viewKind);
            ApplyViewModeLayout(true);
            OpenTab(null);
        }

        private void CopyEquippedToPreview()
        {
            _previewMap.Clear();
            foreach (KeyValuePair<EquipCategory, string> kv in _state.Equipped)
            {
                _previewMap[kv.Key] = kv.Value;
            }
            _lastTriedItemId = "";
        }

        // The chosen mascot stands on the stage in the gear being tried on, or in what it wears when nothing is.
        private void PutGearOnStage()
        {
            _fittingStage.SetMascot(_viewKind, _state.GetFormStar(_viewKind));
            ShopItemDef tried = _lastTriedItemId == "" ? null : ShopCatalog.Find(_lastTriedItemId);
            if (tried != null) _fittingStage.SetPreviewLoadout(_previewMap, ShopCatalog.NameFor(tried, _viewKind));
            else _fittingStage.ResetToActualEquipped();
            RefreshBringOutButton();
        }

        // Gear on the stage that the chosen mascot does not wear yet. The evolution tab shows it in its own gear.
        private List<ShopItemDef> GetTriedGear()
        {
            List<ShopItemDef> tried = new List<ShopItemDef>();
            if (_growthTab) return tried;
            foreach (EquipCategory cat in ShopCatalog.GetCategories(_viewKind))
            {
                string id;
                ShopItemDef item = _previewMap.TryGetValue(cat, out id) ? ShopCatalog.Find(id) : null;
                if (item != null && item != _state.GetEquippedItem(cat)) tried.Add(item);
            }
            return tried;
        }

        private bool IsStarOutOfReach { get { return _growthTab && _viewStar > _state.GetMascotStar(_viewKind); } }

        private bool IsLocked(List<ShopItemDef> gear)
        {
            return gear.Exists(delegate(ShopItemDef item) { return !_state.CanWear(item); });
        }

        private bool IsStageOnDesktop(List<ShopItemDef> tried)
        {
            return tried.Count == 0 && _viewKind == _state.ActiveMascot && (!_growthTab || _viewStar == _state.GetFormStar(_viewKind));
        }

        private void RefreshBringOutButton()
        {
            List<ShopItemDef> tried = GetTriedGear();
            string text = "Mang ra màn hình";
            Color color = Color.FromArgb(150, 98, 20);
            if (IsStarOutOfReach)
            {
                text = "Chưa đạt " + _viewStar + "★";
                color = Color.FromArgb(46, 42, 64);
            }
            else if (IsLocked(tried))
            {
                text = "Nhập mã để mang ra";
                color = Color.FromArgb(28, 104, 78);
            }
            else if (IsStageOnDesktop(tried))
            {
                text = "✓ Đang trên màn hình";
                color = Color.FromArgb(46, 42, 64);
            }
            if (_btnBringOut.Text != text) _btnBringOut.Text = text;
            _btnBringOut.BackColor = color;
        }

        // The mascot on the desktop becomes what the stage shows: the mascot, its star form and all gear being tried on.
        private void BringOut()
        {
            List<ShopItemDef> tried = GetTriedGear();
            if (IsStarOutOfReach || IsStageOnDesktop(tried)) return;
            if (IsLocked(tried))
            {
                if (GiftCodeRequested != null) GiftCodeRequested();
                return;
            }

            foreach (ShopItemDef item in tried) _state.Wear(item);
            bool otherForm = _growthTab && _viewStar != _state.GetFormStar(_viewKind);
            if (otherForm)
            {
                _state.SetPickStarOn(_viewKind, true);
                _state.PickedStar[(int)_viewKind] = _viewStar;
            }
            _state.Save();

            if (_viewKind != _state.ActiveMascot) DeployMascot(_viewKind);
            else if (otherForm) OnFormPicked();
            if (_growthTab) ShowStar(_viewStar);
            else PutGearOnStage();
            RefreshHeaderStats();
            RefreshCardStates();
            if (tried.Count == 0) return;
            if (SettingsOrEquipChanged != null) SettingsOrEquipChanged();
            if (RealItemEquipped != null) RealItemEquipped(tried.Find(delegate(ShopItemDef item) { return item.Id == _lastTriedItemId; }) ?? tried[0]);
        }

        // Shows the chosen mascot's 1★..5★ form on the stage.
        private void ShowStar(int star)
        {
            _viewStar = Math.Max(1, Math.Min(5, star));
            _fittingStage.PreviewMascotStar(_viewKind, _viewStar);
            _fittingStage.Caption = string.Format("{0} {1}★ • {2}", GetMascotName(_viewKind), _viewStar, MascotCatalog.GetLook(_viewKind, _viewStar).Name);
            _growth.SetView(_viewKind, _viewStar);
            RefreshBringOutButton();
        }

        // Opens a tab of the chosen mascot: a kind of gear, or null for its evolution.
        private void OpenTab(EquipCategory? gear)
        {
            _growthTab = gear == null;
            if (gear != null) _activeTab = gear.Value;
            if (_growthTab) ShowStar(_state.GetFormStar(_viewKind));
            else PutGearOnStage();
            UpdateTabVisuals();
            PopulateCategoryCards();
        }

        // Turns the menu to another mascot, which has its own tabs. It does not deploy it.
        private void ViewMascot(MascotKind kind)
        {
            if (kind == _viewKind) return;
            _viewKind = kind;
            _knownStar = _state.GetFormStar(kind);
            CopyEquippedToPreview();
            EquipCategory gear = ShopCatalog.IsWornBy(_activeTab, kind) ? _activeTab : ShopCatalog.GetCategories(kind)[0];
            SuspendLayout();
            LayOutMenu();
            ResumeLayout(true);
            OpenTab(_growthTab ? (EquipCategory?)null : gear);
            RefreshMascotCards();
            _btnGrowthTab.Invalidate();
        }

        private void DeployMascot(MascotKind kind)
        {
            bool changed = _state.ActiveMascot != kind;
            _state.ActiveMascot = kind;
            _knownMascot = kind;
            ViewMascot(kind);
            if (!changed) return;
            _state.Save();
            RefreshHeaderStats();
            Invalidate();
            if (MascotChanged != null) MascotChanged();
        }

        // Another star form was picked, or picking was turned on or off.
        private void OnFormPicked()
        {
            _knownStar = _state.GetFormStar(_viewKind);
            _state.SaveInBackground();
            RefreshHeaderStats();
            Invalidate();
            if (_viewKind == _state.ActiveMascot && MascotChanged != null) MascotChanged();
        }

        private MascotCardControl MakeMascotCard(MascotKind kind)
        {
            MascotCardControl card = new MascotCardControl(kind, true);
            card.Chosen += delegate { ViewMascot(kind); };
            card.DeployClicked += delegate { DeployMascot(kind); };
            Controls.Add(card);
            return card;
        }

        private void RefreshMascotCards()
        {
            foreach (MascotCardControl card in _mascotCards)
            {
                string name = card.IsNarrow ? MascotCatalog.GetShortName(card.Kind) : card.IsTiny ? MascotCatalog.GetName(card.Kind) : GetMascotName(card.Kind);
                card.UpdateCard(_assets.GetPortrait(_state, card.Kind, _state.GetFormStar(card.Kind)), name,
                    string.Format("{0} Lv.{1}", _state.GetStarText(card.Kind), _state.GetMascotLevel(card.Kind)),
                    _state.GetMascotLook(card.Kind).PrimaryColor, _state.ActiveMascot == card.Kind, _viewKind == card.Kind);
            }
        }

        private static string GetMascotName(MascotKind kind)
        {
            return MascotCatalog.GetName(kind);
        }

        // The mascot may evolve while its page is open.
        private void FollowEvolution()
        {
            int star = _state.GetFormStar(_viewKind);
            if (star != _knownStar)
            {
                bool following = _viewStar == _knownStar;
                _knownStar = star;
                if (!_growthTab) PutGearOnStage();
                else if (following) ShowStar(star);
            }
            if (_growthTab) _growth.RefreshExp();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                // These leave the card list while another tab is open, so the form does not own them then.
                _growth.Dispose();
                _wornGear.Dispose();
                _narrowTabFont.Dispose();
            }
            base.Dispose(disposing);
        }

        public void StepShopAnimation(float dt)
        {
            if (Visible && _fittingStage != null)
            {
                _fittingStage.StepPreview(dt);
            }
        }

        public void SetCompactMode(bool compact, bool reposition)
        {
            _state.ShopCompactMode = compact;
            _state.Save();
            ApplyViewModeLayout(reposition);
            PopulateCategoryCards();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            RealmInfo realm = _state.GetActiveLook();
            UiKit.PaintWindowBackdrop(e.Graphics, this, realm.PrimaryColor);
            UiKit.PaintWindowFrame(e.Graphics, this, realm.PrimaryColor, 12);
        }

        private void BuildAllControls()
        {
            // 1. Custom Draggable Royal Titlebar
            _headerPanel = new Panel();
            _headerPanel.BackColor = Color.FromArgb(28, 22, 40);
            _headerPanel.Paint += delegate(object s, PaintEventArgs pe)
            {
                UiKit.PaintHeaderBar(pe.Graphics, _headerPanel.ClientRectangle, _state.GetActiveLook().PrimaryColor);
            };
            _headerPanel.MouseDown += OnHeaderMouseDown;
            _headerPanel.MouseMove += OnHeaderMouseMove;
            _headerPanel.MouseUp += OnHeaderMouseUp;

            _lblTitle = new Label();
            _lblTitle.Text = "Cửa hàng & Phòng thử đồ 3D";
            _lblTitle.Font = new Font("Segoe UI", 10.2f, FontStyle.Bold);
            _lblTitle.ForeColor = Color.FromArgb(255, 218, 90);
            _lblTitle.BackColor = Color.Transparent;
            _lblTitle.Location = new Point(14, 9);
            _lblTitle.AutoSize = true;
            _lblTitle.UseMnemonic = false;
            _lblTitle.MouseDown += OnHeaderMouseDown;
            _lblTitle.MouseMove += OnHeaderMouseMove;
            _lblTitle.MouseUp += OnHeaderMouseUp;
            _headerPanel.Controls.Add(_lblTitle);

            _btnTikTok = MakeFlatBtn("TikTok", new Point(0, 5), new Size(96, 28), UiKit.TikTokTone, UiGlyph.TikTok);
            _btnTikTok.Click += delegate { if (OpenTikTokRequested != null) OpenTikTokRequested(); };
            _headerPanel.Controls.Add(_btnTikTok);

            _btnGiftCode = MakeFlatBtn("", new Point(0, 5), new Size(150, 28), Color.FromArgb(28, 104, 78), UiGlyph.Gift);
            _btnGiftCode.Click += delegate { if (GiftCodeRequested != null) GiftCodeRequested(); };
            _headerPanel.Controls.Add(_btnGiftCode);

            _btnOpenArena = MakeFlatBtn("Phòng đấu", new Point(0, 5), new Size(156, 28), Color.FromArgb(164, 40, 48), UiGlyph.Swords);
            _btnOpenArena.Click += delegate
            {
                if (OpenMultiplayerRequested != null) OpenMultiplayerRequested();
            };
            _headerPanel.Controls.Add(_btnOpenArena);

            _btnFriends = MakeFlatBtn("Bạn bè", new Point(0, 5), new Size(110, 28), Color.FromArgb(28, 104, 78), UiGlyph.Friends);
            _btnFriends.Click += delegate { if (OpenFriendsRequested != null) OpenFriendsRequested(); };
            _headerPanel.Controls.Add(_btnFriends);

            _btnSwitchCompact = MakeFlatBtn("", new Point(0, 5), new Size(146, 28), Color.FromArgb(62, 48, 92), UiGlyph.Compact);
            _btnSwitchCompact.Click += delegate
            {
                SetCompactMode(!_state.ShopCompactMode, true);
            };
            _headerPanel.Controls.Add(_btnSwitchCompact);

            _btnClose = MakeFlatBtn("✕", new Point(0, 5), new Size(34, 28), Color.FromArgb(124, 38, 50), UiGlyph.Close);
            _btnClose.Click += delegate { Hide(); };
            _headerPanel.Controls.Add(_btnClose);
            Controls.Add(_headerPanel);

            // 2. Unified Stats & Level Bar
            _statsBar = new Panel();
            _statsBar.BackColor = Color.FromArgb(22, 18, 34);
            _statsBar.Paint += delegate(object s, PaintEventArgs pe)
            {
                pe.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                UiDraw.DrawGemIcon(pe.Graphics, _lblPoints.Left - 9f, 18f, 6.0f, Color.FromArgb(95, 245, 195));
                using (Pen line = new Pen(UiKit.Line, 1f))
                    pe.Graphics.DrawLine(line, 8, _statsBar.Height - 1, _statsBar.Width - 8, _statsBar.Height - 1);
            };

            _lblLevelRealm = new Label();
            _lblLevelRealm.Font = new Font("Segoe UI", 10.5f, FontStyle.Bold);
            _lblLevelRealm.ForeColor = Color.FromArgb(255, 212, 85);
            _lblLevelRealm.Location = new Point(14, 6);
            _lblLevelRealm.AutoSize = true;
            _statsBar.Controls.Add(_lblLevelRealm);

            _lblUnifiedTotal = new Label();
            _lblUnifiedTotal.Font = new Font("Segoe UI", 8.5f, FontStyle.Regular);
            _lblUnifiedTotal.ForeColor = Color.FromArgb(215, 210, 232);
            _lblUnifiedTotal.AutoSize = true;
            _statsBar.Controls.Add(_lblUnifiedTotal);

            _lblPoints = new Label();
            _lblPoints.Font = new Font("Segoe UI", 10.5f, FontStyle.Bold);
            _lblPoints.ForeColor = Color.FromArgb(105, 245, 195);
            _lblPoints.AutoSize = true;
            _statsBar.Controls.Add(_lblPoints);

            _expTrack = new Panel();
            _expTrack.BackColor = Color.FromArgb(45, 38, 62);
            _expFill = new Panel();
            _expFill.Location = new Point(0, 0);
            _expFill.BackColor = Color.FromArgb(250, 185, 55);
            _expTrack.Controls.Add(_expFill);
            _statsBar.Controls.Add(_expTrack);
            Controls.Add(_statsBar);

            // 3. Mascot picker, then the chosen mascot's own tabs (each tab has a mini 3D thumbnail!)
            foreach (MascotKind kind in MascotCatalog.All) _mascotCards.Add(MakeMascotCard(kind));

            _tabsPanel = new Panel();
            _tabsPanel.BackColor = Color.FromArgb(20, 16, 29);
            _btnGrowthTab = MakeTabButton(delegate { return "Tiến hóa"; }, delegate { return _assets.GetPortrait(_state, _viewKind, DragonCatalog.MaxStar); });
            _btnGrowthTab.Click += delegate { OpenTab(null); };
            Array cats = Enum.GetValues(typeof(EquipCategory));
            foreach (EquipCategory cat in cats)
            {
                EquipCategory captured = cat;
                Button tb = MakeTabButton(delegate { return ShopCatalog.GetCategoryTitle(captured, _viewKind); }, delegate { return _assets.GetCategoryThumb(captured, _viewKind); });
                tb.Tag = captured;
                tb.Click += delegate { OpenTab(captured); };
                _tabBtns.Add(tb);
            }
            Controls.Add(_tabsPanel);

            _growth = new MascotGrowthControl(_state, _assets);
            _growth.Margin = new Padding(5);
            _growth.StarClicked += delegate(int star) { ShowStar(star); };
            _growth.FormPicked += OnFormPicked;
            _wornGear = new WornGearControl(_state, _assets);
            _wornGear.Margin = new Padding(5);
            _wornGear.SlotClicked += delegate(EquipCategory cat) { OpenTab(cat); };

            // 4. Scrollable Visual Item Cards Flow
            _cardsFlow = new FlowLayoutPanel();
            _cardsFlow.AutoScroll = true;
            _cardsFlow.BackColor = Color.FromArgb(18, 15, 26);
            _cardsFlow.Padding = new Padding(8, 3, 8, 3);
            Controls.Add(_cardsFlow);

            // 5. Live 3D Dragon Fitting Room Stage + Action Buttons
            _stageContainer = new Panel();
            _stageContainer.BackColor = Color.FromArgb(22, 18, 32);

            _fittingStage = new DragonFittingStageControl(_state, _assets);
            _stageContainer.Controls.Add(_fittingStage);

            _btnTestFire = MakeFlatBtn("Thử tấn công", new Point(0, 0), new Size(110, 28), Color.FromArgb(128, 52, 24));
            _btnTestFire.Click += delegate { _fittingStage.TriggerPreviewBreath(); };
            _stageContainer.Controls.Add(_btnTestFire);

            _btnTestSleep = MakeFlatBtn("Ngủ / thức", new Point(0, 0), new Size(96, 28), Color.FromArgb(64, 48, 102));
            _btnTestSleep.Click += delegate
            {
                _fittingStage.PreviewSleeping = !_fittingStage.PreviewSleeping;
            };
            _stageContainer.Controls.Add(_btnTestSleep);

            _btnResetPreview = MakeFlatBtn("Bỏ đồ đang thử", new Point(0, 0), new Size(118, 28), Color.FromArgb(46, 42, 64));
            _btnResetPreview.Click += delegate
            {
                CopyEquippedToPreview();
                if (_growthTab) ShowStar(_state.GetFormStar(_viewKind));
                else PutGearOnStage();
                RefreshCardStates();
            };
            _stageContainer.Controls.Add(_btnResetPreview);

            _btnBringOut = MakeFlatBtn("", new Point(0, 0), new Size(144, 28), Color.FromArgb(150, 98, 20));
            _btnBringOut.Click += delegate { BringOut(); };
            _stageContainer.Controls.Add(_btnBringOut);
            Controls.Add(_stageContainer);

            // 6. Custom Golden Sliders & Quick Toggles Panel
            _slidersPanel = new Panel();
            _slidersPanel.BackColor = Color.FromArgb(25, 20, 36);
            _slidersPanel.Paint += delegate(object s, PaintEventArgs pe)
            {
                UiKit.PaintCard(pe.Graphics, _slidersPanel.ClientRectangle, 9f, _slidersPanel.BackColor, UiKit.Line, 1f);
            };

            Label lD = new Label();
            lD.Text = "Linh thú:";
            lD.Font = new Font("Segoe UI", 8.4f, FontStyle.Bold);
            lD.Location = new Point(10, 10);
            lD.Size = new Size(64, 20);
            _slidersPanel.Controls.Add(lD);

            _sldDragon = new GoldenSliderControl();
            _sldDragon.Minimum = 35;
            _sldDragon.Maximum = 200;
            _sldDragon.ValueChanged += delegate
            {
                if (_syncing) return;
                _state.UserDragonScale = _sldDragon.Value / 100f;
                _lblDragonPct.Text = _sldDragon.Value + "%";
                _state.Save();
                if (SettingsOrEquipChanged != null) SettingsOrEquipChanged();
            };
            _slidersPanel.Controls.Add(_sldDragon);

            _lblDragonPct = new Label();
            _lblDragonPct.Font = new Font("Segoe UI", 8.4f, FontStyle.Bold);
            _lblDragonPct.ForeColor = Color.FromArgb(255, 215, 90);
            _lblDragonPct.Size = new Size(42, 20);
            _slidersPanel.Controls.Add(_lblDragonPct);

            _lblSizeNote = new Label();
            _lblSizeNote.Text = "theo cấp khi ở trong phòng";
            _lblSizeNote.Font = new Font("Segoe UI", 8.4f);
            _lblSizeNote.ForeColor = Color.FromArgb(196, 186, 214);
            _lblSizeNote.Visible = false;
            _slidersPanel.Controls.Add(_lblSizeNote);

            Label lN = new Label();
            lN.Text = "Tổ mây:";
            lN.Font = new Font("Segoe UI", 8.4f, FontStyle.Bold);
            lN.Location = new Point(10, 38);
            lN.Size = new Size(68, 20);
            _slidersPanel.Controls.Add(lN);

            _sldNest = new GoldenSliderControl();
            _sldNest.Minimum = 40;
            _sldNest.Maximum = 165;
            _sldNest.ValueChanged += delegate
            {
                if (_syncing) return;
                _state.NestScale = _sldNest.Value / 100f;
                _lblNestPct.Text = _sldNest.Value + "%";
                _state.Save();
                if (SettingsOrEquipChanged != null) SettingsOrEquipChanged();
            };
            _slidersPanel.Controls.Add(_sldNest);

            _lblNestPct = new Label();
            _lblNestPct.Font = new Font("Segoe UI", 8.4f, FontStyle.Bold);
            _lblNestPct.ForeColor = Color.FromArgb(255, 215, 90);
            _lblNestPct.Size = new Size(42, 20);
            _slidersPanel.Controls.Add(_lblNestPct);

            _btnHideNest = MakeFlatBtn("", new Point(10, 68), new Size(165, 28), Color.FromArgb(54, 42, 78));
            _btnHideNest.Click += delegate
            {
                _state.NestHidden = !_state.NestHidden;
                _state.Save();
                SyncSlidersAndToggles();
                if (SettingsOrEquipChanged != null) SettingsOrEquipChanged();
            };
            _slidersPanel.Controls.Add(_btnHideNest);

            _btnFollowToggle = MakeFlatBtn("", new Point(182, 68), new Size(165, 28), Color.FromArgb(30, 92, 68));
            _btnFollowToggle.Click += delegate
            {
                _state.FollowMouseMode = !_state.FollowMouseMode;
                _state.Save();
                SyncSlidersAndToggles();
                if (SettingsOrEquipChanged != null) SettingsOrEquipChanged();
            };
            _slidersPanel.Controls.Add(_btnFollowToggle);

            Controls.Add(_slidersPanel);

            SyncSlidersAndToggles();
            UpdateTabVisuals();
        }

        // New messages and friend requests are counted on the button.
        public void ShowUnread(int count)
        {
            string text = count > 0 ? "Bạn bè (" + (count > 99 ? "99+" : count.ToString()) + ")" : "Bạn bè";
            if (_btnFriends.Text == text) return;
            _btnFriends.Text = text;
            _btnFriends.BackColor = count > 0 ? Color.FromArgb(150, 98, 20) : Color.FromArgb(28, 104, 78);
        }

        private void ApplyViewModeLayout(bool repositionWindow)
        {
            SuspendLayout();
            Rectangle wa = DisplayMonitorHelper.GetActiveUserWorkingArea();

            if (_state.ShopCompactMode)
            {
                // =============================================================
                // MODE B: Ô NHỎ BÊN CẠNH (COMPACT SIDE-DOCKED DRAWER: 472 x 740)
                // =============================================================
                int W = 472;
                int H = Math.Min(740, wa.Height - 20);
                Size = new Size(W, H);
                if (repositionWindow)
                {
                    Location = new Point(wa.Right - W - 64, Math.Max(wa.Top + 10, wa.Bottom - H - 12));
                }

                _lblTitle.Text = "Cửa hàng";
                _btnSwitchCompact.Text = "Mở rộng";
                ProButton pbCompA = _btnSwitchCompact as ProButton;
                if (pbCompA != null) pbCompA.Glyph = UiGlyph.Expand;
                _headerPanel.Bounds = new Rectangle(2, 2, W - 4, 38);
                _btnClose.Location = new Point(W - 42, 5);
                _btnSwitchCompact.Size = new Size(104, 28);
                _btnSwitchCompact.Location = new Point(W - 150, 5);
                _btnOpenArena.Text = "Phòng đấu";
                _btnOpenArena.Size = new Size(92, 28);
                _btnOpenArena.Location = new Point(W - 246, 5);
                _btnFriends.Size = new Size(98, 28);
                _btnFriends.Location = new Point(W - 348, 5);
                _btnTikTok.Visible = false;
                _btnGiftCode.Visible = false;       // no room; the menu has the same button

                _statsBar.Bounds = new Rectangle(2, 40, W - 4, 46);
                _lblLevelRealm.Location = new Point(12, 4);
                _lblUnifiedTotal.Location = new Point(12, 25);
                _lblPoints.Location = new Point(W - 140, 5);
                _expTrack.Bounds = new Rectangle(W - 184, 29, 170, 8);
                _expFill.Height = 8;

                // Top 3D Fitting Room Stage in Compact Mode!
                _stageContainer.Bounds = new Rectangle(8, 88, W - 16, 168);
                _fittingStage.Bounds = new Rectangle(0, 0, W - 16, 136);
                _btnTestFire.Bounds = new Rectangle(4, 139, 94, 26);
                _btnTestSleep.Bounds = new Rectangle(102, 139, 78, 26);
                _btnResetPreview.Bounds = new Rectangle(184, 139, 112, 26);
                _btnBringOut.Bounds = new Rectangle(300, 139, W - 320, 26);

                // Compact Sliders Strip
                _slidersPanel.Bounds = new Rectangle(8, 259, W - 16, 60);
                _sldDragon.Bounds = new Rectangle(80, 5, 132, 22);
                _lblDragonPct.Location = new Point(214, 8);
                _sldNest.Bounds = new Rectangle(80, 32, 132, 22);
                _lblNestPct.Location = new Point(214, 35);
                _btnHideNest.Bounds = new Rectangle(262, 5, W - 286, 24);
                _btnFollowToggle.Bounds = new Rectangle(262, 32, W - 286, 24);

            }
            else
            {
                // =============================================================
                // MODE A: MỞ TO ĐẦY ĐỦ (FULL STUDIO VIEW: 1084 x 684)
                // =============================================================
                int W = 1084;
                int H = 684;
                Size = new Size(W, H);
                if (repositionWindow)
                {
                    Location = new Point(
                        wa.Left + (wa.Width - W) / 2,
                        wa.Top + (wa.Height - H) / 2);
                }

                _lblTitle.Text = "Cửa hàng & Phòng thử đồ 3D";
                _btnSwitchCompact.Text = "Thu nhỏ";
                ProButton pbCompB = _btnSwitchCompact as ProButton;
                if (pbCompB != null) pbCompB.Glyph = UiGlyph.Compact;
                _headerPanel.Bounds = new Rectangle(2, 2, W - 4, 38);
                _btnClose.Location = new Point(W - 42, 5);
                _btnSwitchCompact.Size = new Size(110, 28);
                _btnSwitchCompact.Location = new Point(W - 156, 5);
                _btnOpenArena.Text = "Phòng đấu";
                _btnOpenArena.Size = new Size(110, 28);
                _btnOpenArena.Location = new Point(W - 270, 5);
                _btnFriends.Size = new Size(110, 28);
                _btnFriends.Location = new Point(W - 384, 5);
                _btnGiftCode.Location = new Point(W - 538, 5);
                _btnGiftCode.Visible = true;
                _btnTikTok.Location = new Point(W - 640, 5);
                _btnTikTok.Visible = true;

                _statsBar.Bounds = new Rectangle(2, 40, W - 4, 52);
                _lblLevelRealm.Location = new Point(16, 6);
                _lblUnifiedTotal.Location = new Point(310, 9);
                _lblPoints.Location = new Point(W - 210, 7);
                _expTrack.Bounds = new Rectangle(16, 33, W - 32, 10);
                _expFill.Height = 10;

                // Right Side (378px): Large Live 3D Fitting Room Stage + Sliders! (The menu fills the left side.)
                int contentTop = 96;
                int rightX = FullMenuWidth + 14;
                int rightW = W - rightX - 10;
                int slidersH = 106;
                int stageH = H - contentTop - slidersH - 16;

                _stageContainer.Bounds = new Rectangle(rightX, contentTop, rightW, stageH);
                _fittingStage.Bounds = new Rectangle(0, 0, rightW, stageH - 72);
                _btnBringOut.Bounds = new Rectangle(2, stageH - 68, rightW - 4, 32);
                int bw = (rightW - 12) / 3;
                _btnTestFire.Bounds = new Rectangle(2, stageH - 32, bw, 30);
                _btnTestSleep.Bounds = new Rectangle(6 + bw, stageH - 32, bw, 30);
                _btnResetPreview.Bounds = new Rectangle(10 + bw * 2, stageH - 32, rightW - (12 + bw * 2), 30);

                _slidersPanel.Bounds = new Rectangle(rightX, contentTop + stageH + 6, rightW, slidersH);
                _sldDragon.Bounds = new Rectangle(84, 8, rightW - 140, 24);
                _lblDragonPct.Location = new Point(rightW - 50, 11);
                _sldNest.Bounds = new Rectangle(84, 36, rightW - 140, 24);
                _lblNestPct.Location = new Point(rightW - 50, 39);
                int halfBtn = (rightW - 26) / 2;
                _btnHideNest.Bounds = new Rectangle(10, 68, halfBtn, 30);
                _btnFollowToggle.Bounds = new Rectangle(16 + halfBtn, 68, halfBtn, 30);
            }

            UiKit.ApplyRoundedWindow(this, 12);
            LayOutMenu();
            ResumeLayout(true);
            RefreshHeaderStats();
            Invalidate();
        }

        private const int FullMenuWidth = 678;

        // From top to bottom: the mascot picker, the chosen mascot's tabs, and the cards of the open tab.
        private void LayOutMenu()
        {
            const int left = 8, tabsPerRow = 5;
            bool compact = _state.ShopCompactMode;
            int top = compact ? 322 : 96;
            int wide = compact ? Width - 16 : FullMenuWidth;

            const int pickGap = 5;
            int pickH = compact ? 50 : 56, pickW = (wide - pickGap * (_mascotCards.Count - 1)) / _mascotCards.Count;
            for (int i = 0; i < _mascotCards.Count; i++)
                _mascotCards[i].Bounds = new Rectangle(left + i * (pickW + pickGap), top, pickW, pickH);

            int tabH = compact ? 28 : 30, tabW = (wide - 6 - 2 * (tabsPerRow - 1)) / tabsPerRow;
            _btnGrowthTab.Bounds = new Rectangle(3, 3, tabW, tabH);
            EquipCategory[] worn = ShopCatalog.GetCategories(_viewKind);
            foreach (Button tab in _tabBtns)
            {
                int place = 1 + Array.IndexOf(worn, (EquipCategory)tab.Tag);
                tab.Visible = place > 0;
                if (place > 0) tab.Bounds = new Rectangle(3 + place % tabsPerRow * (tabW + 2), 3 + place / tabsPerRow * (tabH + 2), tabW, tabH);
            }
            int rows = (worn.Length + tabsPerRow) / tabsPerRow;
            _tabsPanel.Bounds = new Rectangle(left, top + pickH + 3, wide, rows * (tabH + 2) + 4);

            int cardsTop = _tabsPanel.Bottom + 3;
            _cardsFlow.Bounds = new Rectangle(left, cardsTop, wide, Height - cardsTop - 8);
        }

        // Name and picture of a tab follow the chosen mascot, painted as a sleek rounded glass pill.
        private Button MakeTabButton(Func<string> getTitle, Func<Bitmap> getThumb)
        {
            Button tb = new Button();
            tb.FlatStyle = FlatStyle.Flat;
            tb.FlatAppearance.BorderSize = 0;
            tb.Font = new Font("Segoe UI", 8.2f, FontStyle.Bold);
            tb.ForeColor = Color.White;
            tb.Cursor = Cursors.Hand;
            tb.Paint += delegate(object sender, PaintEventArgs pe)
            {
                Graphics g = pe.Graphics;
                g.Clear(_tabsPanel.BackColor);
                g.SmoothingMode = SmoothingMode.AntiAlias;
                bool active = tb.BackColor.R > 90;
                Color top = active ? Color.FromArgb(156, 102, 24) : Color.FromArgb(38, 32, 56);
                Color bot = active ? Color.FromArgb(112, 72, 18) : Color.FromArgb(26, 22, 40);
                Color rim = active ? Color.FromArgb(245, 255, 220, 95) : Color.FromArgb(80, 72, 108);
                using (GraphicsPath path = UiDraw.RoundRect(0.6f, 0.6f, tb.Width - 2.2f, tb.Height - 2.2f, 6.5f))
                using (LinearGradientBrush fill = new LinearGradientBrush(new Rectangle(0, 0, Math.Max(2, tb.Width), Math.Max(2, tb.Height)), top, bot, LinearGradientMode.Vertical))
                using (Pen pen = new Pen(rim, active ? 1.35f : 1f))
                {
                    g.FillPath(fill, path);
                    g.DrawPath(pen, path);
                }

                Bitmap thumb = getThumb();
                string title = getTitle();
                bool exactSize = thumb.Width == 22 && thumb.Height == 22;
                Font font = tb.Width < 100 ? _narrowTabFont : tb.Font;
                Size text = TextRenderer.MeasureText(g, title, font, Size.Empty, TextFormatFlags.NoPadding);
                int x = Math.Max(4, (tb.Width - 22 - 4 - text.Width) / 2);
                g.InterpolationMode = exactSize ? InterpolationMode.NearestNeighbor : InterpolationMode.HighQualityBicubic;
                g.PixelOffsetMode = PixelOffsetMode.Half;
                MascotRoomForm.DrawFitted(g, thumb, new RectangleF(x, (tb.Height - 22) / 2f, 22f, 22f));
                TextRenderer.DrawText(g, title, font, new Point(x + 25, (tb.Height - text.Height) / 2), active ? Color.FromArgb(255, 248, 220) : tb.ForeColor, TextFormatFlags.NoPadding);
            };
            _tabsPanel.Controls.Add(tb);
            return tb;
        }

        public static Button MakeFlatBtn(string text, Point loc, Size sz, Color bg, UiGlyph glyph = UiGlyph.None)
        {
            ProButton b = new ProButton();
            b.UseMnemonic = false;
            if (text == "✕")
            {
                b.Text = "";
                b.Glyph = UiGlyph.Close;
                b.AccessibleName = "Đóng";
            }
            else
            {
                b.Text = text;
                b.Glyph = glyph;
            }
            b.CornerRadius = 6.5f;
            b.Location = loc;
            b.Size = sz;
            b.Tone = bg;
            b.BackColor = bg;
            b.ForeColor = Color.White;
            b.Font = new Font("Segoe UI", 8.2f, FontStyle.Bold);
            b.Cursor = Cursors.Hand;
            return b;
        }

        private void ShowSizeLock()
        {
            _lblSizeNote.Bounds = new Rectangle(_sldDragon.Left + 4, _lblDragonPct.Top, _lblDragonPct.Right - _sldDragon.Left - 4, 20);
            _lblSizeNote.Visible = _state.InRoom;
            _sldDragon.Visible = _lblDragonPct.Visible = !_state.InRoom;
        }

        public void SyncSlidersAndToggles()
        {
            ShowSizeLock();
            _syncing = true;
            int dVal = Math.Max(35, Math.Min(200, (int)Math.Round(_state.UserDragonScale * 100f)));
            int nVal = Math.Max(40, Math.Min(165, (int)Math.Round(_state.NestScale * 100f)));
            _sldDragon.Value = dVal;
            _lblDragonPct.Text = dVal + "%";
            _sldNest.Value = nVal;
            _lblNestPct.Text = nVal + "%";

            _btnHideNest.Text = _state.NestHidden ? "Hiện tổ mây" : "Ẩn tổ mây";
            _btnHideNest.BackColor = _state.NestHidden ? Color.FromArgb(115, 68, 22) : Color.FromArgb(54, 42, 78);

            _btnFollowToggle.Text = _state.FollowMouseMode ? "Đang bay theo chuột" : "Đang ở tổ";
            _btnFollowToggle.BackColor = _state.FollowMouseMode ? Color.FromArgb(28, 95, 68) : Color.FromArgb(72, 50, 110);
            _syncing = false;

            if (_knownMascot != _state.ActiveMascot)
            {
                _knownMascot = _state.ActiveMascot;
                ViewMascot(_state.ActiveMascot);
                RefreshHeaderStats();
                Invalidate();
            }
        }

        private void UpdateTabVisuals()
        {
            PaintTab(_btnGrowthTab, _growthTab);
            foreach (Button b in _tabBtns)
            {
                EquipCategory cat = (EquipCategory)b.Tag;
                b.AccessibleName = ShopCatalog.GetCategoryTitle(cat, _viewKind);
                PaintTab(b, !_growthTab && cat == _activeTab);
            }
        }

        private static void PaintTab(Button b, bool active)
        {
            b.BackColor = active ? Color.FromArgb(132, 90, 22) : Color.FromArgb(34, 28, 48);
            b.FlatAppearance.BorderColor = active ? Color.FromArgb(255, 225, 95) : Color.FromArgb(72, 64, 96);
            b.Invalidate();
        }

        // The header belongs to the deployed mascot: its name, star, level and EXP.
        public void RefreshHeaderStats()
        {
            if (IsDisposed) return;
            ShowSizeLock();
            MascotKind kind = _state.ActiveMascot;
            RealmInfo look = _state.GetActiveLook();
            string name = GetMascotName(kind);
            string star = _state.GetStarText(kind);
            int lv = _state.GetMascotLevel(kind);
            long exp = _state.GetOwnExp(kind);
            string next = _state.IsStarLent(kind) ? "Đang mượn " + _state.GetMascotStar(kind) + "★ bằng mã"
                : lv >= DragonStateData.MaxLevel
                ? "Đã đạt cấp tối đa"
                : string.Format("Cần {0:N0} lượt lên Lv.{1}", DragonStateData.GetRequiredExpForLevel(lv + 1) - exp, lv + 1);

            _lblLevelRealm.ForeColor = look.PrimaryColor;
            if (_state.ShopCompactMode)
            {
                _lblLevelRealm.Text = string.Format("{0} {1} • Lv.{2}", name, star, lv);
                _lblUnifiedTotal.Text = string.Format("{0:N0} EXP • {1}", exp, next);
                _lblPoints.Text = string.Format("{0:N0} điểm", _state.AvailablePoints);
            }
            else
            {
                _lblLevelRealm.Text = string.Format("{0} {1} ({2}) • Lv.{3}", name, star, look.Name, lv);
                _lblUnifiedTotal.Text = string.Format("EXP: {0:N0}  •  {1}  •  Hôm nay: {2:N0}", exp, next, _state.TodayTotal);
                _lblUnifiedTotal.Location = new Point(_lblLevelRealm.Right + 14, 9);
                _lblPoints.Text = string.Format("{0:N0} điểm", _state.AvailablePoints);
            }

            _btnGiftCode.Text = _state.IsTrialActive ? "Dùng thử: " + GiftCodes.FormatLeft(_state.TrialLeft) : "Nhập mã quà tặng";
            _expFill.Width = Math.Max(6, (int)Math.Round(_expTrack.Width * _state.GetMascotLevelProgress01(kind)));
            _expFill.BackColor = look.PrimaryColor;
            _statsBar.Invalidate();
            RefreshMascotCards();
            FollowEvolution();
            RefreshBringOutButton();
        }

        public void PopulateCategoryCards()
        {
            _cardsFlow.AutoScroll = false;      // a scroll bar left from a longer list would squeeze the cards into one column
            _cardsFlow.SuspendLayout();
            _cardsFlow.Controls.Clear();
            foreach (VisualShopCardControl old in _activeCards) old.Dispose();
            _activeCards.Clear();

            if (_growthTab)
            {
                bool compact = _state.ShopCompactMode;
                int wide = compact ? Width - 44 : 646;
                int room = _cardsFlow.Height - _cardsFlow.Padding.Vertical - _growth.Margin.Vertical;
                if (!compact) room -= WornGearControl.HeightFor(_viewKind) + _wornGear.Margin.Vertical;
                _growth.Size = new Size(wide, Math.Max(218, Math.Min(326, room)));
                _cardsFlow.Controls.Add(_growth);
                if (!compact)
                {
                    _wornGear.Width = wide;
                    _wornGear.SetView(_viewKind);
                    _cardsFlow.Controls.Add(_wornGear);
                }
                _cardsFlow.ResumeLayout(true);
                _cardsFlow.AutoScroll = true;
                _cardsFlow.AutoScrollPosition = new Point(0, 0);
                return;
            }

            List<ShopItemDef> list = ShopCatalog.GetByCategory(_activeTab);
            // Two cards side by side, a little narrower when a long list needs room for the scroll bar.
            bool scrolls = (list.Count + 1) / 2 * 110 + _cardsFlow.Padding.Vertical > _cardsFlow.Height;
            int cardWidth = _state.ShopCompactMode ? Width - 60 : (scrolls ? 310 : 318);

            foreach (ShopItemDef item in list)
            {
                VisualShopCardControl card = new VisualShopCardControl(item, _assets.GetItemCard(item, _viewKind));
                card.Title = ShopCatalog.NameFor(item, _viewKind);
                card.Description = ShopCatalog.DescriptionFor(item, _viewKind);
                card.Width = cardWidth;
                card.TryClicked += OnCardTryClicked;
                card.ActionClicked += OnCardBuyOrEquipClicked;
                _activeCards.Add(card);
                _cardsFlow.Controls.Add(card);
            }

            RefreshCardStates();
            _cardsFlow.ResumeLayout(true);
            _cardsFlow.AutoScroll = true;
            _cardsFlow.AutoScrollPosition = new Point(0, 0);
        }

        private void RefreshCardStates()
        {
            ShopItemDef realEq = _state.GetEquippedItem(_activeTab);
            string prevId;
            _previewMap.TryGetValue(_activeTab, out prevId);

            foreach (VisualShopCardControl card in _activeCards)
            {
                ShopItemDef it = card.Item;
                card.Lent = !_state.Owns(it) && _state.CanWear(it);
                bool owned = _state.CanWear(it);
                bool equipped = (realEq != null && realEq.Id == it.Id);
                bool previewing = (prevId == it.Id && (!equipped || _lastTriedItemId == it.Id));
                bool afford = _state.AvailablePoints >= it.Cost;
                card.UpdateCardState(owned, equipped, previewing, afford);
            }
        }

        // A gift code was used, or its time is over.
        public void OnTrialChanged()
        {
            if (!_state.IsTrialActive) CopyEquippedToPreview();      // a code that was just used keeps what is being tried on
            if (_growthTab) ShowStar(_viewStar);
            else PutGearOnStage();
            RefreshHeaderStats();
            RefreshCardStates();
            _wornGear.Invalidate();
            Invalidate();
        }

        private void OnCardTryClicked(ShopItemDef item)
        {
            _previewMap[item.Category] = item.Id;
            _lastTriedItemId = item.Id;
            PutGearOnStage();
            if (item.Category == EquipCategory.Breath)
            {
                _fittingStage.TriggerPreviewBreath();
            }
            RefreshCardStates();
        }

        private void OnCardBuyOrEquipClicked(ShopItemDef item)
        {
            if (!_state.CanWear(item))
            {
                if (_state.AvailablePoints < item.Cost) return;
                _state.SpentPoints += item.Cost;
                _state.OwnedItems.Add(item.Id);
            }

            _state.Wear(item);
            _previewMap[item.Category] = item.Id;
            _lastTriedItemId = item.Id;
            _state.Save();

            PutGearOnStage();
            if (item.Category == EquipCategory.Breath)
                _fittingStage.TriggerPreviewBreath();

            RefreshHeaderStats();
            RefreshCardStates();
            if (SettingsOrEquipChanged != null) SettingsOrEquipChanged();
            if (RealItemEquipped != null) RealItemEquipped(item);
        }

        public void SelectCategoryForQa(EquipCategory cat)
        {
            foreach (MascotKind kind in MascotCatalog.All)
                if (!ShopCatalog.IsWornBy(cat, _viewKind) && ShopCatalog.IsWornBy(cat, kind)) ViewMascot(kind);
            OpenTab(cat);
            for (int k = 0; k < 12; k++) StepShopAnimation(0.025f);
        }

        private void OnHeaderMouseDown(object sender, MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
            {
                _draggingHeader = true;
                NativeMethods.POINT pt;
                NativeMethods.GetCursorPos(out pt);
                _dragStartScreen = new Point(pt.X, pt.Y);
                _dragStartForm = Location;
            }
        }

        private void OnHeaderMouseMove(object sender, MouseEventArgs e)
        {
            if (!_draggingHeader) return;
            NativeMethods.POINT pt;
            NativeMethods.GetCursorPos(out pt);
            Location = new Point(_dragStartForm.X + (pt.X - _dragStartScreen.X), _dragStartForm.Y + (pt.Y - _dragStartScreen.Y));
        }

        private void OnHeaderMouseUp(object sender, MouseEventArgs e)
        {
            _draggingHeader = false;
        }
    }
}
