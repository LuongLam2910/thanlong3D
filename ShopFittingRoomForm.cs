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
        private Dragon3DRenderer _previewRenderer;
        private MascotKind _mascot = MascotKind.Dragon;
        private readonly Pikachu25DRenderer _pikachuPreviewRenderer;

        private DragonVisualLoadout _previewLoadout;
        private bool _previewSleeping = false;
        private bool _showPikachu = false;
        private float _previewFireTimer = 0.0f;
        private bool _mouseAiming = false;
        private Point _aimPt;
        private double _time = 0.0;
        private float _backOff = 0.0f;      // 0..1, how far the phoenix has moved back to make room for its fire
        private string _tryingLabel = "Giữ chuột kéo trong khung để thử hướng Phun Lửa 3D!";

        public DragonFittingStageControl(DragonStateData state, DragonAssetBundle assets)
        {
            _state = state;
            _assets = assets;
            _dragonRenderer = new Dragon3DRenderer(assets);
            _phoenixRenderer = new PhoenixRenderer(assets);
            _previewRenderer = _dragonRenderer;
            _pikachuPreviewRenderer = new Pikachu25DRenderer(assets);

            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true);
            BackColor = Color.FromArgb(16, 13, 24);
            Cursor = Cursors.Cross;

            ResetToActualEquipped();
            InitGracefulStagePose(200f, 145f, 0.70f);
            Resize += delegate
            {
                if (Width > 40 && Height > 40)
                {
                    if (_mascot == MascotKind.Phoenix) _previewRenderer.ResetPose(Width * 0.5f, Height * 0.5f);
                    else InitGracefulStagePose(Width * 0.44f + 36f * StageScale, Height * 0.54f, StageScale);
                }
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

        // Chooses who stands on the stage and at which Star (1★..5★) for BOTH Dragon and Phoenix!
        public void SetMascot(MascotKind kind, int star)
        {
            int clamped = Math.Max(1, Math.Min(5, star));
            bool changedKind = (kind != _mascot);
            bool changedDragonStar = (kind == MascotKind.Dragon && _dragonRenderer.DragonStar != clamped);
            _phoenixRenderer.Star = clamped;
            _dragonRenderer.DragonStar = clamped;
            _mascot = kind;
            _previewRenderer = kind == MascotKind.Phoenix ? _phoenixRenderer : _dragonRenderer;
            if (changedKind || changedDragonStar)
            {
                _previewRenderer.Particles.Clear();
                if (kind == MascotKind.Phoenix) _previewRenderer.ResetPose(Width * 0.5f, Height * 0.5f);
                else InitGracefulStagePose(Width * 0.44f + 36f * StageScale, Height * 0.54f, StageScale);
            }
        }

        // Previews a specific 1★..5★ evolution form of either Dragon or Phoenix on the 3D stage!
        public void PreviewMascotStar(MascotKind kind, int star)
        {
            int clamped = Math.Max(1, Math.Min(5, star));
            _previewSleeping = false;
            DragonVisualLoadout activeGear = _state.GetActiveLoadout();
            if (kind == MascotKind.Dragon && clamped != _state.GetDragonStar())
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
            _showPikachu = false;
            SetMascot(kind, clamped);
            if (kind == MascotKind.Dragon)
                InitGracefulStagePose(Width * 0.44f + 36f * StageScale, Height * 0.54f, StageScale);
        }

        public void PreviewPikachu()
        {
            _previewSleeping = false;
            _showPikachu = true;
        }

        public string Caption
        {
            set { _tryingLabel = value; }
        }

        private RealmInfo StageLook
        {
            get
            {
                return _mascot == MascotKind.Phoenix
                    ? PhoenixCatalog.Get(_phoenixRenderer.Star).Look
                    : DragonCatalog.Get(_dragonRenderer.DragonStar).Look;
            }
        }

        private int StageJoints
        {
            get
            {
                return _mascot == MascotKind.Phoenix
                    ? PhoenixRenderer.BodyPoints
                    : DragonCatalog.Get(_dragonRenderer.DragonStar).SpineCount;
            }
        }

        private float StageScale
        {
            get
            {
                if (_mascot != MascotKind.Phoenix)
                {
                    float baseScale = (Height < 230) ? 0.56f : 0.74f;
                    float starFrac = (_dragonRenderer.DragonStar - 1) / 4.0f; // 0.0 at 1★ -> 1.0 at 5★
                    return baseScale * (0.58f + 0.46f * starFrac);
                }
                // Fit the whole bird, tail included, then keep small stars visibly smaller.
                RectangleF box = _phoenixRenderer.GetFlightBox();
                float fit = Math.Min(Width * 0.93f / box.Width, (Height - 30f) * 0.96f / box.Height);
                return Math.Min(fit, 1.15f * (float)Math.Sqrt(PhoenixCatalog.Get(_phoenixRenderer.Star).Scale) * Height / 254f);
            }
        }

        private SizeF GetCloudSize()
        {
            float cw = Math.Min(210f, Width * 0.58f);
            return new SizeF(cw, cw * ((float)_assets.CloudNest.Height / (float)_assets.CloudNest.Width));
        }

        public bool PreviewSleeping
        {
            get { return _previewSleeping; }
            set { _previewSleeping = value; }
        }

        public void SetPreviewLoadout(Dictionary<EquipCategory, string> previewMap, string lastTriedName)
        {
            _showPikachu = false;       // shop gear is for the dragon
            _previewLoadout = DragonVisualLoadout.FromDictionary(previewMap, _state.GetCurrentRealm());
            if (!string.IsNullOrEmpty(lastTriedName))
                _tryingLabel = "Đang thử: " + lastTriedName;
            else
                _tryingLabel = "Đang hiển thị trang bị hiện tại";
        }

        public void ResetToActualEquipped()
        {
            _showPikachu = false;
            _previewLoadout = _state.GetActiveLoadout();
            _tryingLabel = "Kéo chuột thử Lửa hoặc bấm thẻ để mặc thử!";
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
            _previewFireTimer = _showPikachu ? 2.8f : 1.25f;
        }

        public void StepPreview(float dt)
        {
            _time += dt;
            if (_previewFireTimer > 0f) _previewFireTimer = Math.Max(0f, _previewFireTimer - dt);

            float cx = Width * 0.44f;
            float cy = Height * 0.54f;

            float scale = StageScale;
            int joints = StageJoints;

            float headX, headY, headAng;
            if (_mascot == MascotKind.Phoenix)
            {
                bool firing = !_previewSleeping && (_mouseAiming || _previewFireTimer > 0f);
                _backOff += ((firing ? 1f : 0f) - _backOff) * Math.Min(1f, dt * 4f);
                PlacePhoenixHead(scale, out headX, out headY);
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

            if (_showPikachu)
            {
                float pScale = (Height < 230) ? 0.84f : 1.08f;
                float px = Width * 0.5f;
                float py = _previewSleeping ? (cy + 34f * pScale) : (cy + 46f * pScale);
                float facing = 1f;
                PikachuAction act = _previewSleeping ? PikachuAction.Sleep : PikachuAction.WaveHappy;
                PointF? tgt = null;
                if (!_previewSleeping && (_mouseAiming || _previewFireTimer > 0f))
                {
                    act = PikachuAction.Thunderbolt;
                    px = Width * 0.36f;
                    tgt = _mouseAiming
                        ? (PointF?)new PointF(_aimPt.X, _aimPt.Y)
                        : new PointF(Width * 0.86f, py - 58f * pScale);
                    facing = (tgt.Value.X >= px) ? 1f : -1f;
                }
                _pikachuPreviewRenderer.StepVisuals(dt, act, px, py, 0f, 0f, facing, pScale, tgt, 2.8f, _mouseAiming);
                Invalidate();
                return;
            }

            _previewRenderer.PerchBlend += ((_previewSleeping ? 1f : 0f) - _previewRenderer.PerchBlend) * Math.Min(1f, dt * 5f);
            _previewRenderer.SleepBlend += ((_previewSleeping ? 1f : 0f) - _previewRenderer.SleepBlend) * Math.Min(1f, dt * 5f);
            // Gentle aerial breeze keeps the hovering 3D mannequin dragon gracefully extended in an S-wave!
            if (!_previewSleeping && _mascot == MascotKind.Dragon)
            {
                for (int i = 1; i < joints; i++)
                {
                    _previewRenderer.Jx[i] -= _previewRenderer.FacingSign * 42f * scale * dt;
                }
            }
            _previewRenderer.StepKinematics(dt, headX, headY, headAng, scale, joints, _previewSleeping ? 5f : 180f, _previewLoadout.WhiskerCode, new PointF(Width * 0.5f, cy + 16f * scale), StageLook);

            if (!_previewSleeping && (_mouseAiming || _previewFireTimer > 0f))
            {
                PointF? targetPt = _mouseAiming ? (PointF?)new PointF(_aimPt.X, _aimPt.Y) : null;
                _previewRenderer.StreamContinuous3DBreath(dt, _previewLoadout.BreathCode, scale, 0f, 0f, targetPt);
            }

            Invalidate();
        }

        private void PlacePhoenixHead(float scale, out float headX, out float headY)
        {
            float midX = Width * 0.5f;
            float cy = Height * 0.54f;
            if (_previewSleeping)
            {
                SizeF cloud = GetCloudSize();
                PointF rest = _phoenixRenderer.GetPerchHeadOffset(scale);
                _phoenixRenderer.FacingSign = 1.0f;
                headX = midX + rest.X;
                headY = cy + cloud.Height * 0.10f + rest.Y;
                return;
            }

            _phoenixRenderer.FacingSign = (_mouseAiming && _aimPt.X < midX) ? -1.0f : 1.0f;

            // Center the bird on the stage; when it breathes fire it backs off to leave room for the flames.
            RectangleF box = _phoenixRenderer.GetFlightBox();
            float centerX = (box.Left + box.Right) * 0.5f * scale, centerY = (box.Top + box.Bottom) * 0.5f * scale;
            PointF sway = _phoenixRenderer.GetHoverSway(_time, scale);
            headX = midX - _phoenixRenderer.FacingSign * (centerX + Width * 0.14f * _backOff) + sway.X * 0.25f;
            headY = 15f + Height * 0.5f - centerY + sway.Y * 0.45f;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _dragonRenderer.Dispose();
                _phoenixRenderer.Dispose();
                _pikachuPreviewRenderer.Dispose();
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
                float cloudY = _previewSleeping ? (cy - ch * 0.22f) : (Height - ch * 0.78f);
                g.DrawImage(_assets.CloudNest, cx - cw * 0.5f, cloudY, cw, ch);
            }

            // Render either the Live Anime Pikachu Skin OR the 3D Articulated Dragon!
            if (_showPikachu)
            {
                float pScale = (Height < 230) ? 0.84f : 1.08f;
                float px = (!_previewSleeping && (_mouseAiming || _previewFireTimer > 0f)) ? (Width * 0.36f) : (Width * 0.5f);
                float py = _previewSleeping ? (cy + 34f * pScale) : (cy + 46f * pScale);
                float facing = 1f;
                PikachuAction act = _previewSleeping ? PikachuAction.Sleep : PikachuAction.WaveHappy;
                if (!_previewSleeping && (_mouseAiming || _previewFireTimer > 0f))
                {
                    act = PikachuAction.Thunderbolt;
                    if (_mouseAiming && _aimPt.X < px) facing = -1f;
                }
                _pikachuPreviewRenderer.RenderPikachuScene(g, 0f, 0f, px, py, facing, pScale, act, 0f, _previewSleeping);
            }
            else
            {
                _previewRenderer.RenderDragon(
                    g, 0, 0, Width, Height,
                    realm, _previewLoadout, StageScale, StageJoints,
                    _previewSleeping ? 8f : 180f,
                    _previewSleeping, 0.35f);
            }

            // Stage Frame & Title Banner
            using (Pen borderPen = new Pen(Color.FromArgb(150, 255, 208, 85), 1.4f))
            {
                g.DrawRectangle(borderPen, 1, 1, Width - 3, Height - 3);
            }

            using (Font fHdr = new Font("Segoe UI", 8.2f, FontStyle.Bold))
            using (SolidBrush bHdr = new SolidBrush(Color.FromArgb(240, 255, 222, 115)))
            using (SolidBrush bTagBg = new SolidBrush(Color.FromArgb(185, 16, 12, 24)))
            {
                g.FillRectangle(bTagBg, 6, 6, Width - 12, 21);
                g.DrawString("XEM THỬ • " + _tryingLabel, fHdr, bHdr, 10f, 8f);
            }
        }
    }

    // =========================================================================
    // OWNER-DRAWN VISUAL RPG SHOP ITEM CARD WITH 3D ARTWORK THUMBNAIL
    // =========================================================================
    internal sealed class VisualShopCardControl : Control
    {
        private readonly ShopItemDef _item;
        private Bitmap _thumb;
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

            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true);
            Size = new Size(286, 100);
            Margin = new Padding(5);
            Cursor = Cursors.Hand;
        }

        public ShopItemDef Item { get { return _item; } }

        public string EquipText = "Mặc Ngay";
        public string EquippedText = "✓ Đang Mặc";

        public Bitmap Thumb
        {
            set { _thumb = value; }
        }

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
                    g.DrawString("ĐANG THỬ", bf, bt, badgeRc, sfc);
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
                    if (g.MeasureString(_item.Name, fProbe).Width <= textW + 6f) break;
                }
                namePt -= 0.3f;
            }
            using (Font fName = new Font("Segoe UI", namePt, FontStyle.Bold))
            using (SolidBrush bName = new SolidBrush(_item.AccentColor))
            {
                StringFormat sfNoWrap = new StringFormat(StringFormatFlags.NoWrap);
                sfNoWrap.Trimming = StringTrimming.None;
                g.DrawString(_item.Name, fName, bName, new RectangleF(textLeft, 10f, textW + 10f, 20f), sfNoWrap);
            }

            using (Font fDesc = new Font("Segoe UI", 7.6f, FontStyle.Regular))
            using (SolidBrush bDesc = new SolidBrush(Color.FromArgb(204, 200, 222)))
            {
                g.DrawString(_item.Description, fDesc, bDesc, new RectangleF(textLeft, 29f, textW + 2f, 44f));
            }

            // RPG PvP Combat Stat Pill on every Shop Card (auto-fits font size so ZERO letters ever clip into buttons!)
            string statBadge = CombatStatsCalculator.GetShopCardStatBadge(_item);
            if (!string.IsNullOrEmpty(statBadge))
            {
                float sPt = 6.9f;
                while (sPt > 5.7f)
                {
                    using (Font fProbe = new Font("Segoe UI", sPt, FontStyle.Bold))
                    {
                        if (g.MeasureString(statBadge, fProbe).Width <= textW + 4f) break;
                    }
                    sPt -= 0.25f;
                }
                using (Font fStat = new Font("Segoe UI", sPt, FontStyle.Bold))
                using (SolidBrush bStat = new SolidBrush(Color.FromArgb(255, 225, 110)))
                {
                    StringFormat sfStat = new StringFormat(StringFormatFlags.NoWrap);
                    sfStat.Trimming = StringTrimming.None;
                    g.DrawString(statBadge, fStat, bStat, new RectangleF(textLeft, 75f, textW + 6f, 16f), sfStat);
                }
            }

            // 3. Right Buttons: Top [Xem Thử] + Bottom [Đổi Điểm / Mặc Ngay / Đang Mặc]
            _rcTryBtn = new RectangleF(btnLeft, 12f, btnW, 27f);
            Color tryBg = _isPreviewing
                ? Color.FromArgb(88, 66, 125)
                : (_tryHovered ? Color.FromArgb(62, 52, 92) : Color.FromArgb(42, 36, 64));
            Color tryBd = _isPreviewing ? Color.FromArgb(215, 185, 255) : Color.FromArgb(120, 110, 155);
            DrawButtonPill(g, _rcTryBtn, _isPreviewing ? "✓ Đang Thử" : "Xem Thử", tryBg, tryBd, Color.FromArgb(240, 235, 255), false, 0);

            _rcBuyBtn = new RectangleF(btnLeft, 45f, btnW, 42f);
            if (_isEquipped)
            {
                DrawButtonPill(g, _rcBuyBtn, EquippedText, Color.FromArgb(30, 112, 76), Color.FromArgb(95, 245, 175), Color.FromArgb(220, 255, 235), false, 0);
            }
            else if (_isOwned)
            {
                Color eqBg = _buyHovered ? Color.FromArgb(118, 90, 28) : Color.FromArgb(92, 70, 22);
                DrawButtonPill(g, _rcBuyBtn, EquipText, eqBg, Color.FromArgb(255, 215, 95), Color.FromArgb(255, 245, 195), false, 0);
            }
            else
            {
                Color buyBg = _canAfford
                    ? (_buyHovered ? Color.FromArgb(172, 112, 22) : Color.FromArgb(142, 90, 18))
                    : Color.FromArgb(40, 36, 52);
                Color buyBd = _canAfford ? Color.FromArgb(255, 222, 95) : Color.FromArgb(75, 70, 92);
                Color buyFg = _canAfford ? Color.FromArgb(255, 248, 205) : Color.FromArgb(150, 145, 168);
                DrawButtonPill(g, _rcBuyBtn, "Đổi Điểm", buyBg, buyBd, buyFg, true, _item.Cost);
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

        // "Linh Thú" tab: choose the mascot and inspect 1★ -> 5★ forms for BOTH Dragon and Phoenix!
        private bool _mascotTab = true;
        private MascotKind _viewKind;
        private bool _viewPikachu;
        private bool _knownPikachuAlone;
        private int _viewStar;
        private int _knownDragonStar;
        private int _knownPhoenixStar;
        private Button _btnMascotTab;
        private VisualShopCardControl _cardDragon;
        private VisualShopCardControl _cardPhoenix;
        private VisualShopCardControl _cardPikachu;
        private MascotGrowthControl _growth;

        // Custom Header & Top Stats
        private Panel _headerPanel;
        private Label _lblTitle;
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
        private FlowLayoutPanel _cardsFlow;
        private readonly List<VisualShopCardControl> _activeCards = new List<VisualShopCardControl>();

        // Live 3D Fitting Room Stage + Controls
        private Panel _stageContainer;
        private DragonFittingStageControl _fittingStage;
        private Button _btnTestFire;
        private Button _btnTestSleep;
        private Button _btnResetPreview;

        private Panel _slidersPanel;
        private GoldenSliderControl _sldDragon;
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
        public event Action OpenMultiplayerRequested;
        public event Action MascotChanged;

        public DragonShopForm(DragonStateData state, DragonAssetBundle assets, Icon appIcon, bool startCompact)
        {
            _state = state;
            _assets = assets;
            _state.ShopCompactMode = startCompact;

            CopyEquippedToPreview();

            Text = "Thần Long Bảo Các — Cửa Hàng Trang Bị & Xem Thử 3D";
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
            _knownPikachuAlone = _state.IsPikachuAlone;
            ShowDeployed();
            ApplyViewModeLayout(true);
            RefreshHeaderStats();
            PopulateCategoryCards();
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

        // Breath fits every mascot. All other gear is drawn for the dragon, so the dragon models it at its current Star.
        private void PutOnStage(ShopItemDef item)
        {
            bool dragonOnly = item != null && item.Category != EquipCategory.Breath;
            MascotKind targetKind = dragonOnly ? MascotKind.Dragon : _state.ActiveMascot;
            _fittingStage.SetMascot(targetKind, _state.GetMascotStar(targetKind));
        }

        private string GetStageLabel(ShopItemDef item)
        {
            bool notWorn = _state.ActiveMascot != MascotKind.Dragon && item.Category != EquipCategory.Breath;
            return notWorn ? item.Name + " (đồ của Rồng)" : item.Name;
        }

        // Back from the mascot tab: show the gear being tried on again.
        private void PutGearOnStage()
        {
            ShopItemDef tried = _lastTriedItemId == "" ? null : ShopCatalog.Find(_lastTriedItemId);
            if (tried != null) _fittingStage.SetPreviewLoadout(_previewMap, GetStageLabel(tried));
            else _fittingStage.ResetToActualEquipped();
            PutOnStage(tried);
        }

        private void ShowDeployed()
        {
            if (_state.IsPikachuAlone) ShowPikachu();
            else ShowMascot(_state.ActiveMascot, _state.GetMascotStar(_state.ActiveMascot));
        }

        private void ShowPikachu()
        {
            _viewPikachu = true;
            _fittingStage.PreviewPikachu();
            _fittingStage.Caption = "Pikachu • Giữ chuột trong khung để phóng điện";
            _growth.Visible = false;    // Pikachu has no star forms
            RefreshMascotTab();
        }

        private void DeployPikachu()
        {
            bool changed = !_state.IsPikachuAlone;
            _state.PetMode = PetDisplayMode.PikachuOnly;
            _knownPikachuAlone = true;
            ShowPikachu();
            if (!changed) return;
            _state.Save();
            if (MascotChanged != null) MascotChanged();
        }

        private void ShowMascot(MascotKind kind, int star)
        {
            _viewPikachu = false;
            _growth.Visible = true;
            _viewKind = kind;
            _viewStar = Math.Max(1, Math.Min(5, star));
            _knownDragonStar = _state.GetDragonStar();
            _knownPhoenixStar = _state.GetPhoenixStar();
            _fittingStage.PreviewMascotStar(kind, _viewStar);
            _fittingStage.Caption = kind == MascotKind.Phoenix
                ? string.Format("Phượng Hoàng Lửa {0}★ • {1}", _viewStar, PhoenixCatalog.Get(_viewStar).Look.Name)
                : string.Format("Thần Long {0}★ • {1}", _viewStar, DragonCatalog.Get(_viewStar).Look.Name);
            _growth.SetView(kind, _viewStar);
            RefreshMascotTab();
        }

        private void DeployMascot(MascotKind kind)
        {
            bool changed = _state.ActiveMascot != kind || _state.PetMode != PetDisplayMode.DragonOnly;
            _state.DeployMainMascot(kind);
            _knownPikachuAlone = false;
            _knownMascot = kind;
            ShowMascot(kind, _state.GetMascotStar(kind));
            if (!changed) return;
            _state.Save();
            if (MascotChanged != null) MascotChanged();
        }

        private void RefreshMascotTab()
        {
            int dStar = _state.GetDragonStar();
            int pStar = _state.GetPhoenixStar();
            if (dStar != _knownDragonStar || pStar != _knownPhoenixStar)
            {
                bool followingDragon = !_viewPikachu && _viewKind == MascotKind.Dragon && _viewStar == _knownDragonStar && dStar != _knownDragonStar;
                bool followingPhoenix = !_viewPikachu && _viewKind == MascotKind.Phoenix && _viewStar == _knownPhoenixStar && pStar != _knownPhoenixStar;
                _knownDragonStar = dStar;
                _knownPhoenixStar = pStar;
                if (followingDragon) { ShowMascot(MascotKind.Dragon, dStar); return; }
                if (followingPhoenix) { ShowMascot(MascotKind.Phoenix, pStar); return; }
            }

            RealmInfo dLook = DragonCatalog.Get(dStar).Look;
            RealmInfo pLook = PhoenixCatalog.Get(pStar).Look;
            bool phoenixOut = _state.ActiveMascot == MascotKind.Phoenix;
            _cardDragon.Item.Name = string.Format("Thần Long • {0}★ (Lv.{1})", dStar, _state.GetCurrentLevel());
            _cardDragon.Item.AccentColor = dLook.PrimaryColor;
            _cardDragon.Thumb = _assets.GetDragonPortrait(dStar);
            _cardDragon.UpdateCardState(true, !phoenixOut && !_state.IsPikachuAlone, !_viewPikachu && _viewKind == MascotKind.Dragon, true);

            _cardPhoenix.Item.Name = string.Format("Phượng Hoàng Lửa • {0}★", pStar);
            _cardPhoenix.Item.AccentColor = pLook.PrimaryColor;
            _cardPhoenix.Thumb = _assets.GetPhoenixPortrait(pStar);
            _cardPhoenix.UpdateCardState(true, phoenixOut && !_state.IsPikachuAlone, !_viewPikachu && _viewKind == MascotKind.Phoenix, true);
            _cardPikachu.UpdateCardState(true, _state.IsPikachuAlone, _viewPikachu, true);
            _growth.Invalidate();
        }

        private VisualShopCardControl MakeMascotCard(MascotKind kind, string description)
        {
            ShopItemDef info = new ShopItemDef(0, "mascot_" + kind, EquipCategory.Skin, "", description, 0, 0, Color.White);
            VisualShopCardControl card = new VisualShopCardControl(info, null);
            card.EquipText = "Xuất Chiến";
            card.EquippedText = "✓ Đang Dùng";
            card.TryClicked += delegate { ShowMascot(kind, _state.GetMascotStar(kind)); };
            card.ActionClicked += delegate { DeployMascot(kind); };
            return card;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                // These leave the card list while another tab is open, so the form does not own them then.
                _cardDragon.Dispose();
                _cardPhoenix.Dispose();
                _cardPikachu.Dispose();
                _growth.Dispose();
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
            RealmInfo realm = _state.GetCurrentRealm();
            using (Pen outer = new Pen(Color.FromArgb(215, realm.PrimaryColor), 2f))
            {
                e.Graphics.DrawRectangle(outer, 1, 1, Width - 3, Height - 3);
            }
        }

        private void BuildAllControls()
        {
            // 1. Custom Draggable Royal Titlebar
            _headerPanel = new Panel();
            _headerPanel.BackColor = Color.FromArgb(28, 22, 40);
            _headerPanel.MouseDown += OnHeaderMouseDown;
            _headerPanel.MouseMove += OnHeaderMouseMove;
            _headerPanel.MouseUp += OnHeaderMouseUp;

            _lblTitle = new Label();
            _lblTitle.Text = "★ THẦN LONG BẢO CÁC — ĐỔI ĐIỂM & MẶC THỬ 3D";
            _lblTitle.Font = new Font("Segoe UI", 9.8f, FontStyle.Bold);
            _lblTitle.ForeColor = Color.FromArgb(255, 218, 90);
            _lblTitle.Location = new Point(14, 9);
            _lblTitle.AutoSize = true;
            _lblTitle.UseMnemonic = false;
            _lblTitle.MouseDown += OnHeaderMouseDown;
            _lblTitle.MouseMove += OnHeaderMouseMove;
            _lblTitle.MouseUp += OnHeaderMouseUp;
            _headerPanel.Controls.Add(_lblTitle);

            _btnOpenArena = MakeFlatBtn("⚔ Đấu Trường & Chat", new Point(0, 5), new Size(156, 28), Color.FromArgb(176, 38, 46));
            _btnOpenArena.FlatAppearance.BorderColor = Color.FromArgb(255, 225, 105);
            _btnOpenArena.Click += delegate
            {
                if (OpenMultiplayerRequested != null) OpenMultiplayerRequested();
            };
            _headerPanel.Controls.Add(_btnOpenArena);

            _btnSwitchCompact = MakeFlatBtn("", new Point(0, 5), new Size(146, 28), Color.FromArgb(62, 48, 92));
            _btnSwitchCompact.Click += delegate
            {
                SetCompactMode(!_state.ShopCompactMode, true);
            };
            _headerPanel.Controls.Add(_btnSwitchCompact);

            _btnClose = MakeFlatBtn("✕", new Point(0, 5), new Size(34, 28), Color.FromArgb(88, 28, 38));
            _btnClose.Click += delegate { Hide(); };
            _headerPanel.Controls.Add(_btnClose);
            Controls.Add(_headerPanel);

            // 2. Unified Stats & Level Bar
            _statsBar = new Panel();
            _statsBar.BackColor = Color.FromArgb(23, 18, 33);
            _statsBar.Paint += delegate(object s, PaintEventArgs pe)
            {
                pe.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                UiDraw.DrawGemIcon(pe.Graphics, _lblPoints.Left - 9f, 18f, 6.0f, Color.FromArgb(95, 245, 195));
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

            // 3. Mascot tab + 8 Visual Category Tabs (each tab has a mini 3D thumbnail!)
            _tabsPanel = new Panel();
            _tabsPanel.BackColor = Color.FromArgb(20, 16, 29);
            _btnMascotTab = MakeTabButton("Linh Thú", _assets.GetPhoenixPortrait(PhoenixCatalog.MaxStar));
            _btnMascotTab.Click += delegate
            {
                if (_mascotTab) return;
                _mascotTab = true;
                UpdateTabVisuals();
                PopulateCategoryCards();
                ShowDeployed();
            };
            Array cats = Enum.GetValues(typeof(EquipCategory));
            foreach (EquipCategory cat in cats)
            {
                EquipCategory captured = cat;
                Button tb = MakeTabButton(ShopCatalog.GetCategoryTitle(captured),
                    _assets.ItemTabThumbs[ShopCatalog.GetCategoryRepresentativeAtlasIndex(captured)]);
                tb.Tag = captured;
                tb.Click += delegate
                {
                    if (_mascotTab)
                    {
                        _mascotTab = false;
                        PutGearOnStage();
                    }
                    _activeTab = captured;
                    UpdateTabVisuals();
                    PopulateCategoryCards();
                };
                _tabBtns.Add(tb);
            }
            Controls.Add(_tabsPanel);

            _cardDragon = MakeMascotCard(MascotKind.Dragon, "Tiến hóa 1★ → 5★, Long Lân PvP & mặc 8 món Bảo Các. Xuất chiến +1 EXP.");
            _cardPhoenix = MakeMascotCard(MascotKind.Phoenix, "Thần điểu tiến hóa 1★ → 5★, có Niết Bàn PvP. Xuất chiến gõ/click +1 EXP.");
            _cardPikachu = new VisualShopCardControl(new ShopItemDef(0, "mascot_Pikachu", EquipCategory.Skin, "Pikachu",
                "Chạy theo chuột, phóng 10 Vạn Vôn. Miễn phí, không tính sao. Bật cùng Rồng/Phượng ở Menu > Cả Hai.",
                0, 0, Color.FromArgb(255, 224, 52)), _assets.PikachuIdle);
            _cardPikachu.EquipText = "Xuất Chiến";
            _cardPikachu.EquippedText = "✓ Đang Dùng";
            _cardPikachu.TryClicked += delegate { ShowPikachu(); };
            _cardPikachu.ActionClicked += delegate { DeployPikachu(); };
            _growth = new MascotGrowthControl(_state, _assets);
            _growth.Margin = new Padding(5);
            _growth.StarClicked += delegate(int star) { ShowMascot(_viewKind, star); };

            // 4. Scrollable Visual Item Cards Flow
            _cardsFlow = new FlowLayoutPanel();
            _cardsFlow.AutoScroll = true;
            _cardsFlow.BackColor = Color.FromArgb(18, 15, 26);
            _cardsFlow.Padding = new Padding(8, 6, 8, 10);
            Controls.Add(_cardsFlow);

            // 5. Live 3D Dragon Fitting Room Stage + Action Buttons
            _stageContainer = new Panel();
            _stageContainer.BackColor = Color.FromArgb(22, 18, 32);

            _fittingStage = new DragonFittingStageControl(_state, _assets);
            _stageContainer.Controls.Add(_fittingStage);

            _btnTestFire = MakeFlatBtn("Phun Lửa Thử", new Point(0, 0), new Size(110, 28), Color.FromArgb(128, 52, 24));
            _btnTestFire.Click += delegate { _fittingStage.TriggerPreviewBreath(); };
            _stageContainer.Controls.Add(_btnTestFire);

            _btnTestSleep = MakeFlatBtn("Ngủ / Thức", new Point(0, 0), new Size(96, 28), Color.FromArgb(64, 48, 102));
            _btnTestSleep.Click += delegate
            {
                _fittingStage.PreviewSleeping = !_fittingStage.PreviewSleeping;
            };
            _stageContainer.Controls.Add(_btnTestSleep);

            _btnResetPreview = MakeFlatBtn("Mặc Lại Đồ Gốc", new Point(0, 0), new Size(118, 28), Color.FromArgb(46, 42, 64));
            _btnResetPreview.Click += delegate
            {
                CopyEquippedToPreview();
                _fittingStage.ResetToActualEquipped();
                if (_mascotTab) ShowDeployed();
                else PutOnStage(null);
                RefreshCardStates();
            };
            _stageContainer.Controls.Add(_btnResetPreview);
            Controls.Add(_stageContainer);

            // 6. Custom Golden Sliders & Quick Toggles Panel
            _slidersPanel = new Panel();
            _slidersPanel.BackColor = Color.FromArgb(25, 20, 36);

            Label lD = new Label();
            lD.Text = "Linh Vật:";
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

            Label lN = new Label();
            lN.Text = "Cỡ Tổ Mây:";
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

                _lblTitle.Text = "★ BẢO CÁC 3D";
                _btnSwitchCompact.Text = "» Mở Rộng";
                _headerPanel.Bounds = new Rectangle(2, 2, W - 4, 38);
                _btnClose.Location = new Point(W - 42, 5);
                _btnSwitchCompact.Size = new Size(104, 28);
                _btnSwitchCompact.Location = new Point(W - 150, 5);
                _btnOpenArena.Text = "⚔ Đấu Trường & Chat";
                _btnOpenArena.Size = new Size(152, 28);
                _btnOpenArena.Location = new Point(W - 306, 5);

                _statsBar.Bounds = new Rectangle(2, 40, W - 4, 46);
                _lblLevelRealm.Location = new Point(12, 4);
                _lblUnifiedTotal.Location = new Point(12, 25);
                _lblPoints.Location = new Point(W - 140, 5);
                _expTrack.Bounds = new Rectangle(W - 184, 29, 170, 8);
                _expFill.Height = 8;

                // Top 3D Fitting Room Stage in Compact Mode!
                _stageContainer.Bounds = new Rectangle(8, 88, W - 16, 168);
                _fittingStage.Bounds = new Rectangle(0, 0, W - 16, 136);
                _btnTestFire.Bounds = new Rectangle(4, 139, 138, 26);
                _btnTestSleep.Bounds = new Rectangle(148, 139, 134, 26);
                _btnResetPreview.Bounds = new Rectangle(288, 139, W - 308, 26);

                // Compact Sliders Strip
                _slidersPanel.Bounds = new Rectangle(8, 259, W - 16, 60);
                _sldDragon.Bounds = new Rectangle(80, 5, 132, 22);
                _lblDragonPct.Location = new Point(214, 8);
                _sldNest.Bounds = new Rectangle(80, 32, 132, 22);
                _lblNestPct.Location = new Point(214, 35);
                _btnHideNest.Bounds = new Rectangle(262, 5, W - 286, 24);
                _btnFollowToggle.Bounds = new Rectangle(262, 32, W - 286, 24);

                // Mascot tab across the top, then 2 Rows x 4 Columns Category Tabs
                _tabsPanel.Bounds = new Rectangle(6, 322, W - 12, 95);
                int tw = (W - 28) / 4;
                _btnMascotTab.Text = "   Linh Thú (Thần Long & Phượng Hoàng 1★→5★)";
                _btnMascotTab.Bounds = new Rectangle(4, 3, tw * 4 + 6, 28);
                for (int i = 0; i < _tabBtns.Count; i++)
                {
                    int r = i / 4;
                    int c = i % 4;
                    _tabBtns[i].Bounds = new Rectangle(4 + c * (tw + 2), 33 + r * 30, tw, 28);
                }

                // 1-Column Wide Visual Cards
                int cardsTop = 419;
                _cardsFlow.Bounds = new Rectangle(6, cardsTop, W - 12, H - cardsTop - 6);
                foreach (VisualShopCardControl card in _activeCards)
                    card.Width = W - 44;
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

                _lblTitle.Text = "★ THẦN LONG BẢO CÁC — CỬA HÀNG ĐỔI ĐIỂM & PHÒNG MẶC THỬ RỒNG 3D";
                _btnSwitchCompact.Text = "« Thu Nhỏ Ô Cạnh";
                _headerPanel.Bounds = new Rectangle(2, 2, W - 4, 38);
                _btnClose.Location = new Point(W - 42, 5);
                _btnSwitchCompact.Size = new Size(144, 28);
                _btnSwitchCompact.Location = new Point(W - 192, 5);
                _btnOpenArena.Text = "⚔ Đấu Trường & Chat";
                _btnOpenArena.Size = new Size(154, 28);
                _btnOpenArena.Location = new Point(W - 352, 5);

                _statsBar.Bounds = new Rectangle(2, 40, W - 4, 52);
                _lblLevelRealm.Location = new Point(16, 6);
                _lblUnifiedTotal.Location = new Point(310, 9);
                _lblPoints.Location = new Point(W - 210, 7);
                _expTrack.Bounds = new Rectangle(16, 33, W - 32, 10);
                _expFill.Height = 10;

                // 1 Row across Top: mascot tab + 8 Visual Category Tabs
                _tabsPanel.Bounds = new Rectangle(8, 96, W - 16, 38);
                int tw = (W - 38) / 9;
                _btnMascotTab.Text = "   Linh Thú";
                _btnMascotTab.Bounds = new Rectangle(4, 4, tw, 30);
                for (int i = 0; i < _tabBtns.Count; i++)
                {
                    _tabBtns[i].Bounds = new Rectangle(4 + (i + 1) * (tw + 2), 4, tw, 30);
                }

                // Left Side (676px): 2-Column Wide Visual RPG Cards Gallery (318px per card — full titles)!
                int contentTop = 138;
                int leftW = 678;
                _cardsFlow.Bounds = new Rectangle(8, contentTop, leftW, H - contentTop - 10);
                foreach (VisualShopCardControl card in _activeCards)
                    card.Width = 318;

                // Right Side (378px): Large Live 3D Dragon Fitting Room Stage + Sliders!
                int rightX = leftW + 14;
                int rightW = W - rightX - 10;
                int slidersH = 106;
                int stageH = H - contentTop - slidersH - 16;

                _stageContainer.Bounds = new Rectangle(rightX, contentTop, rightW, stageH);
                _fittingStage.Bounds = new Rectangle(0, 0, rightW, stageH - 36);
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

            ResumeLayout(true);
            RefreshHeaderStats();
            Invalidate();
        }

        private Button MakeTabButton(string title, Bitmap thumb)
        {
            Button tb = new Button();
            tb.UseMnemonic = false;
            tb.Text = "   " + title;
            tb.FlatStyle = FlatStyle.Flat;
            tb.FlatAppearance.BorderSize = 1;
            tb.Font = new Font("Segoe UI", 8.2f, FontStyle.Bold);
            tb.ForeColor = Color.White;
            tb.TextAlign = ContentAlignment.MiddleCenter;
            tb.Cursor = Cursors.Hand;
            tb.Paint += delegate(object sender, PaintEventArgs pe)
            {
                if (thumb == null) return;
                bool exactSize = thumb.Width == 22 && thumb.Height == 22;    // item pictures are pre-filtered for 1:1 drawing
                pe.Graphics.InterpolationMode = exactSize ? InterpolationMode.NearestNeighbor : InterpolationMode.HighQualityBicubic;
                pe.Graphics.PixelOffsetMode = PixelOffsetMode.Half;
                MascotRoomForm.DrawFitted(pe.Graphics, thumb, new RectangleF(5f, (tb.Height - 22) / 2, 22f, 22f));
            };
            _tabsPanel.Controls.Add(tb);
            return tb;
        }

        public static Button MakeFlatBtn(string text, Point loc, Size sz, Color bg)
        {
            Button b = new Button();
            b.UseMnemonic = false;
            b.Text = text;
            b.Location = loc;
            b.Size = sz;
            b.FlatStyle = FlatStyle.Flat;
            b.FlatAppearance.BorderSize = 1;
            b.FlatAppearance.BorderColor = Color.FromArgb(130, 255, 212, 95);
            b.BackColor = bg;
            b.ForeColor = Color.White;
            b.Font = new Font("Segoe UI", 8.2f, FontStyle.Bold);
            b.Cursor = Cursors.Hand;
            return b;
        }

        public void SyncSlidersAndToggles()
        {
            _syncing = true;
            int dVal = Math.Max(35, Math.Min(200, (int)Math.Round(_state.UserDragonScale * 100f)));
            int nVal = Math.Max(40, Math.Min(165, (int)Math.Round(_state.NestScale * 100f)));
            _sldDragon.Value = dVal;
            _lblDragonPct.Text = dVal + "%";
            _sldNest.Value = nVal;
            _lblNestPct.Text = nVal + "%";

            _btnHideNest.Text = _state.NestHidden ? "Hiện Lại Tổ Mây" : "Ẩn Tổ Mây Đi";
            _btnHideNest.BackColor = _state.NestHidden ? Color.FromArgb(115, 68, 22) : Color.FromArgb(54, 42, 78);

            _btnFollowToggle.Text = _state.FollowMouseMode ? "Đang: Theo Chuột" : "Đang: Ngủ Tại Tổ";
            _btnFollowToggle.BackColor = _state.FollowMouseMode ? Color.FromArgb(28, 95, 68) : Color.FromArgb(72, 50, 110);
            _syncing = false;

            if (_knownMascot != _state.ActiveMascot || _knownPikachuAlone != _state.IsPikachuAlone)
            {
                _knownMascot = _state.ActiveMascot;
                _knownPikachuAlone = _state.IsPikachuAlone;
                if (_mascotTab) ShowDeployed();
                else PutOnStage(null);
            }
        }

        private void UpdateTabVisuals()
        {
            PaintTab(_btnMascotTab, _mascotTab);
            foreach (Button b in _tabBtns) PaintTab(b, !_mascotTab && (EquipCategory)b.Tag == _activeTab);
        }

        private static void PaintTab(Button b, bool active)
        {
            b.BackColor = active ? Color.FromArgb(132, 90, 22) : Color.FromArgb(34, 28, 48);
            b.FlatAppearance.BorderColor = active ? Color.FromArgb(255, 225, 95) : Color.FromArgb(72, 64, 96);
        }

        public void RefreshHeaderStats()
        {
            if (IsDisposed) return;
            int lv = _state.GetCurrentLevel();
            int dStar = _state.GetDragonStar();
            RealmInfo realm = _state.GetCurrentRealm();
            long nextReq = DragonStateData.GetRequiredExpForLevel(lv + 1);

            _lblLevelRealm.ForeColor = realm.PrimaryColor;

            if (_state.ShopCompactMode)
            {
                _lblLevelRealm.Text = string.Format("★ Long {0}★ — {1}", dStar, realm.Name);
                _lblUnifiedTotal.Text = string.Format("Cấp {0} • Tổng tích lũy: {1:N0} / {2:N0} lượt", lv, _state.TotalExp, nextReq);
                _lblPoints.Text = string.Format("{0:N0} Điểm", _state.AvailablePoints);
            }
            else
            {
                _lblLevelRealm.Text = string.Format("★ Long {0}★ ({1}) • Lv.{2}", dStar, realm.Name, lv);
                _lblUnifiedTotal.Text = string.Format("Tổng tích lũy: {0:N0} lượt (Hôm nay: {1:N0})  •  Cần {2:N0} lượt lên Lv.{3}",
                    _state.TotalExp, _state.TodayTotal, Math.Max(0L, nextReq - _state.TotalExp), lv + 1);
                _lblUnifiedTotal.Location = new Point(Math.Max(316, _lblLevelRealm.Right + 18), 9);
                _lblPoints.Text = string.Format("{0:N0} Điểm Đổi Quà", _state.AvailablePoints);
            }

            float prog = _state.GetLevelProgress01();
            _expFill.Width = Math.Max(6, (int)Math.Round(_expTrack.Width * prog));
            _expFill.BackColor = realm.PrimaryColor;
            _statsBar.Invalidate();
            if (_mascotTab) RefreshMascotTab();
        }

        public void PopulateCategoryCards()
        {
            _cardsFlow.SuspendLayout();
            _cardsFlow.Controls.Clear();
            _activeCards.Clear();

            if (_mascotTab)
            {
                if (_state.ShopCompactMode)
                {
                    int wide = Width - 44;
                    _cardDragon.Width = wide;
                    _cardPhoenix.Width = wide;
                    _cardPikachu.Width = wide;
                    _growth.Size = new Size(wide, 192);
                }
                else
                {
                    // Full View: Show Thần Long & Phượng Hoàng Lửa SIDE-BY-SIDE on Row 1,
                    // and the full 1★ -> 5★ Phoenix Evolution & Niết Bàn PvP Showcase right below on Row 2 (zero scrolling needed)!
                    _cardDragon.Width = 318;
                    _cardPhoenix.Width = 318;
                    _cardPikachu.Width = 646;
                    _growth.Size = new Size(646, 184);
                }
                _cardsFlow.Controls.AddRange(new Control[] { _cardDragon, _cardPhoenix, _cardPikachu, _growth });
                RefreshMascotTab();
                _cardsFlow.AutoScrollPosition = new Point(0, 0);
                _cardsFlow.ResumeLayout();
                return;
            }

            List<ShopItemDef> list = ShopCatalog.GetByCategory(_activeTab);
            int cardWidth = _state.ShopCompactMode ? (Width - 44) : 318;

            foreach (ShopItemDef item in list)
            {
                Bitmap thumb = _assets.ItemCardThumbs[item.AtlasIndex] ?? _assets.ItemThumbnails[item.AtlasIndex];
                VisualShopCardControl card = new VisualShopCardControl(item, thumb);
                card.Width = cardWidth;
                card.TryClicked += OnCardTryClicked;
                card.ActionClicked += OnCardBuyOrEquipClicked;
                _activeCards.Add(card);
                _cardsFlow.Controls.Add(card);
            }

            RefreshCardStates();
            _cardsFlow.AutoScrollPosition = new Point(0, 0);
            _cardsFlow.ResumeLayout();
        }

        private void RefreshCardStates()
        {
            ShopItemDef realEq = _state.GetEquippedItem(_activeTab);
            string prevId;
            _previewMap.TryGetValue(_activeTab, out prevId);

            foreach (VisualShopCardControl card in _activeCards)
            {
                ShopItemDef it = card.Item;
                bool owned = _state.OwnedItems.Contains(it.Id) || it.Cost == 0;
                bool equipped = (realEq != null && realEq.Id == it.Id);
                bool previewing = (prevId == it.Id && (!equipped || _lastTriedItemId == it.Id));
                bool afford = _state.AvailablePoints >= it.Cost;
                card.UpdateCardState(owned, equipped, previewing, afford);
            }
        }

        private void OnCardTryClicked(ShopItemDef item)
        {
            _previewMap[item.Category] = item.Id;
            _lastTriedItemId = item.Id;
            _fittingStage.SetPreviewLoadout(_previewMap, GetStageLabel(item));
            PutOnStage(item);
            if (item.Category == EquipCategory.Breath)
            {
                _fittingStage.TriggerPreviewBreath();
            }
            RefreshCardStates();
        }

        private void OnCardBuyOrEquipClicked(ShopItemDef item)
        {
            bool owned = _state.OwnedItems.Contains(item.Id) || item.Cost == 0;
            if (!owned)
            {
                if (_state.AvailablePoints < item.Cost) return;
                _state.SpentPoints += item.Cost;
                _state.OwnedItems.Add(item.Id);
            }

            _state.Equipped[item.Category] = item.Id;
            _previewMap[item.Category] = item.Id;
            _lastTriedItemId = item.Id;
            _state.Save();

            _fittingStage.SetPreviewLoadout(_previewMap, GetStageLabel(item));
            PutOnStage(item);
            if (item.Category == EquipCategory.Breath)
                _fittingStage.TriggerPreviewBreath();

            RefreshHeaderStats();
            RefreshCardStates();
            if (SettingsOrEquipChanged != null) SettingsOrEquipChanged();
            if (RealItemEquipped != null) RealItemEquipped(item);
        }

        public void SelectCategoryForQa(EquipCategory cat)
        {
            _mascotTab = false;
            PutGearOnStage();
            _activeTab = cat;
            UpdateTabVisuals();
            PopulateCategoryCards();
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
