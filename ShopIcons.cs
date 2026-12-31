using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;

namespace DesktopDragon3D
{
    // =========================================================================
    // PICTURES OF THE SHOP: every item, worn by the mascot, taken with the real renderer.
    // Three sheets of 8 x 7 tiles: with the dragon, the phoenix and Ngộ Không as model.
    // =========================================================================
    internal static class ShopAtlasGenerator
    {
        private const int S = 320;      // a tile is painted at twice its size
        private const int Cell = 160;
        private const int Cols = 8;
        private const int Rows = 7;
        private const float Dt = 1f / 60f;

        public static void GenerateBoth(DragonAssetBundle assets, string assetsDir)
        {
            GearModels.Fine = true;
            Generate(assets, MascotKind.Dragon, Path.Combine(assetsDir, "shop_icons_atlas.png"));
            Generate(assets, MascotKind.Phoenix, Path.Combine(assetsDir, "shop_icons_phoenix.png"));
            GenerateWukong(assets, assetsDir);
        }

        public static void GenerateWukong(DragonAssetBundle assets, string assetsDir)
        {
            Generate(assets, MascotKind.Wukong, Path.Combine(assetsDir, "shop_icons_wukong.png"));
        }

        private static void Generate(DragonAssetBundle assets, MascotKind model, string outPath)
        {
            using (Bitmap atlas = new Bitmap(Cols * Cell, Rows * Cell, PixelFormat.Format32bppArgb))
            using (Graphics ga = Graphics.FromImage(atlas))
            {
                ga.CompositingMode = CompositingMode.SourceCopy;
                foreach (ShopItemDef item in ShopCatalog.Items)
                {
                    int i = item.AtlasIndex;
                    if (!ShopCatalog.IsWornBy(item.Category, model)) continue;
                    using (Bitmap tile = RenderTile(assets, item, model))
                    using (Bitmap sharp = ScaledSpriteCache.ResizeAndSharpenArgb(tile, Cell, Cell, 0.34f))
                        ga.DrawImage(sharp, new Rectangle(i % Cols * Cell, i / Cols * Cell, Cell, Cell));
                }
                atlas.Save(outPath, ImageFormat.Png);
            }
        }

        // One of the goat's coats. These are made while the app runs, so that they take no room in it.
        public static Bitmap RenderFurTile(DragonAssetBundle assets, ShopItemDef item)
        {
            return RenderTile(assets, item, MascotKind.Goat);
        }

        // ------------------------------------------------------------ frame around every picture

        private static Bitmap RenderTile(DragonAssetBundle assets, ShopItemDef item, MascotKind model)
        {
            Bitmap bmp = new Bitmap(S, S, PixelFormat.Format32bppArgb);
            using (Graphics g = Graphics.FromImage(bmp))
            using (GraphicsPath outer = UiDraw.RoundRect(5f, 5f, S - 10f, S - 10f, 35f))
            using (GraphicsPath inner = UiDraw.RoundRect(14f, 14f, S - 28f, S - 28f, 26f))
            {
                g.SmoothingMode = SmoothingMode.HighQuality;
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;

                Rectangle all = new Rectangle(0, 0, S, S);
                using (LinearGradientBrush b = new LinearGradientBrush(all, Color.FromArgb(62, 50, 82), Color.FromArgb(20, 16, 30), LinearGradientMode.ForwardDiagonal))
                    g.FillPath(b, outer);
                using (LinearGradientBrush b = new LinearGradientBrush(all, Color.FromArgb(30, 24, 48), Color.FromArgb(10, 8, 17), LinearGradientMode.Vertical))
                    g.FillPath(b, inner);

                GraphicsState clip = g.Save();
                g.SetClip(inner);
                Aura(g, S * 0.52f, S * 0.50f, S * 0.56f, item.AccentColor, 105);
                if (item.Id == "skin_rainbow" || item.Id == "plume_rainbow" || item.Id == "goatfur_rainbow" || item.Id == "breath_cosmic" || item.Id == "eye_divine" || item.Id == "whisker_galaxy")
                {
                    Aura(g, S * 0.30f, S * 0.34f, S * 0.36f, Color.FromArgb(80, 235, 255), 85);
                    Aura(g, S * 0.74f, S * 0.68f, S * 0.38f, Color.FromArgb(255, 195, 70), 85);
                }
                Random rng = new Random(1000 + item.AtlasIndex * 37);
                for (int m = 0; m < 12; m++)
                {
                    float r = 1.5f + (float)rng.NextDouble() * 4.5f;
                    Aura(g, 26f + (float)rng.NextDouble() * (S - 52f), 26f + (float)rng.NextDouble() * (S - 52f), r * 2.2f, Mix(item.AccentColor, Color.White, 0.6f), 110);
                }

                if (model == MascotKind.Phoenix) DrawPhoenix(g, assets, item);
                else if (model == MascotKind.Wukong) DrawWukong(g, assets, item);
                else if (model == MascotKind.Goat) MascotRoomForm.DrawFitted(g, assets.GetGoatPortrait(GoatCatalog.MaxStar, item.VisualCode), new RectangleF(26f, 24f, S - 52f, S - 48f));
                else DrawDragon(g, assets, item);
                if (item.Id == "skin_auto" || item.Id == "plume_natural" || item.Id == "wk_outfit_star" || item.Id == "goatfur_natural") DrawStars(g);

                using (Pen shade = new Pen(Color.FromArgb(115, 6, 4, 12), 10f)) g.DrawPath(shade, inner);
                g.Restore(clip);

                Color bright = Mix(item.AccentColor, Color.White, 0.42f), dark = Mix(item.AccentColor, Color.Black, 0.48f);
                using (LinearGradientBrush metal = new LinearGradientBrush(all, bright, dark, LinearGradientMode.ForwardDiagonal))
                using (Pen rim = new Pen(metal, 5.5f))
                using (Pen line = new Pen(Color.FromArgb(215, bright), 2.4f))
                using (Pen glint = new Pen(Color.FromArgb(145, 255, 255, 245), 1.4f))
                {
                    g.DrawPath(rim, outer);
                    g.DrawPath(line, inner);
                    g.DrawArc(glint, 15f, 15f, 52f, 52f, 180f, 90f);
                }
                for (int k = 0; k < 4; k++) UiDraw.DrawGemIcon(g, k % 2 == 0 ? 20f : S - 20f, k < 2 ? 20f : S - 20f, 6.2f, bright);
            }
            return bmp;
        }

        // "Grows with the star": five of them under the mascot.
        private static void DrawStars(Graphics g)
        {
            for (int i = 0; i < 5; i++)
            {
                float cx = S * 0.5f + (i - 2) * 36f, cy = S - 42f, r = 12f + i * 1.4f;
                PointF[] p = new PointF[10];
                for (int k = 0; k < 10; k++)
                {
                    double a = -Math.PI / 2 + k * Math.PI / 5;
                    float d = k % 2 == 0 ? r : r * 0.44f;
                    p[k] = new PointF(cx + (float)Math.Cos(a) * d, cy + (float)Math.Sin(a) * d);
                }
                Aura(g, cx, cy, r * 2f, Color.FromArgb(255, 190, 70), 130);
                using (LinearGradientBrush b = new LinearGradientBrush(new RectangleF(cx - r, cy - r, r * 2f, r * 2f), Color.FromArgb(255, 246, 190), Color.FromArgb(232, 140, 24), LinearGradientMode.Vertical))
                using (Pen e = new Pen(Color.FromArgb(120, 62, 8), 1.6f))
                {
                    g.FillPolygon(b, p);
                    g.DrawPolygon(e, p);
                }
            }
        }

        // Feathers, armor and crowns of the phoenix go where the dragon has its skin, armor and hats.
        private static EquipCategory ModelCategory(EquipCategory cat)
        {
            return cat == EquipCategory.PhoenixPlumage ? EquipCategory.Skin
                : cat == EquipCategory.PhoenixArmor ? EquipCategory.Armor
                : cat == EquipCategory.PhoenixCrown ? EquipCategory.Hat : cat;
        }

        private static DragonVisualLoadout Wear(ShopItemDef item)
        {
            DragonVisualLoadout gear = new DragonVisualLoadout();
            gear.PaletteIdx = 1;
            int c = item.VisualCode;
            switch (ModelCategory(item.Category))
            {
                case EquipCategory.Skin: gear.SkinCode = Math.Max(0, c); gear.PaletteIdx = Math.Max(0, c); break;
                case EquipCategory.Breath: gear.BreathCode = c; break;
                case EquipCategory.Armor: gear.ArmorCode = c; break;
                case EquipCategory.Robe: gear.RobeCode = c; break;
                case EquipCategory.Hat: gear.HatCode = c; break;
                case EquipCategory.Eyes: gear.EyeCode = c; break;
                case EquipCategory.Whiskers: gear.WhiskerCode = c; break;
                case EquipCategory.Claws: gear.ClawCode = c; break;
            }
            return gear;
        }

        // ------------------------------------------------------------ dragon

        private static void DrawDragon(Graphics g, DragonAssetBundle assets, ShopItemDef item)
        {
            DragonVisualLoadout gear = Wear(item);
            float scale, headAng = -4f, heat = 0.1f;
            int joints;
            PointF[] pose;
            switch (item.Category)
            {
                case EquipCategory.Breath:
                    using (Dragon3DRenderer r = new Dragon3DRenderer(assets))
                    {
                        r.UseStarRegaliaDefaults = false;
                        r.ResetPose(84f, 184f);
                        for (int i = 0; i < 40; i++)
                        {
                            r.StepPreviewPose(0.022f, 84f, 180f, -9f, 0.92f, 18, 0, false, new PointF(84f, 180f));
                            if (i >= 8) r.StreamContinuous3DBreath(0.022f, gear.BreathCode, 0.92f, 0f, 0f, new PointF(302f, 128f));
                        }
                        r.RenderDragon(g, 0, 0, S, S, DragonStateData.Realms[1], gear, 0.92f, 18, 210f, false, 0.95f);
                    }
                    return;
                case EquipCategory.Armor:
                    scale = 1.38f; joints = 18; headAng = -12f;
                    pose = new PointF[] { new PointF(262f, 70f), new PointF(190f, 128f), new PointF(104f, 158f), new PointF(6f, 212f) };
                    break;
                case EquipCategory.Hat:
                    scale = 1.28f; joints = 14; headAng = 5f;
                    pose = new PointF[] { new PointF(132f, 218f), new PointF(68f, 262f), new PointF(12f, 308f) };
                    break;
                case EquipCategory.Eyes:
                    scale = 1.72f; joints = 12; headAng = 5f; heat = gear.EyeCode > 0 ? 0.95f : 0f;
                    pose = new PointF[] { new PointF(100f, 190f), new PointF(18f, 250f), new PointF(-50f, 306f) };
                    break;
                case EquipCategory.Whiskers:
                    scale = 1.40f; joints = 14; headAng = 4f;
                    pose = new PointF[] { new PointF(142f, 128f), new PointF(62f, 172f), new PointF(-16f, 236f) };
                    break;
                case EquipCategory.Claws:
                    scale = 1.75f; joints = 16; headAng = -14f;
                    pose = new PointF[] { new PointF(290f, 0f), new PointF(178f, 84f), new PointF(74f, 98f), new PointF(-60f, 170f) };
                    break;
                default:
                    scale = item.Category == EquipCategory.Robe ? 0.88f : 0.92f; joints = 28; headAng = -3f; heat = 0.15f;
                    pose = new PointF[] { new PointF(180f, 118f), new PointF(122f, 148f), new PointF(68f, 196f), new PointF(128f, 250f), new PointF(216f, 244f), new PointF(264f, 188f) };
                    break;
            }
            using (Dragon3DRenderer r = new Dragon3DRenderer(assets))
            {
                r.UseStarRegaliaDefaults = false;
                r.SetSculptedPortraitPose(pose, joints, headAng, 1f, scale, gear.WhiskerCode);
                RealmInfo look = new RealmInfo(1, 5, item.Name, gear.PaletteIdx, item.AccentColor, item.AccentColor, joints);
                r.RenderDragon(g, 0, 0, S, S, look, gear, scale, joints, 220f, false, heat);
            }
        }

        // ------------------------------------------------------------ phoenix

        private static void DrawPhoenix(Graphics g, DragonAssetBundle assets, ShopItemDef item)
        {
            DragonVisualLoadout gear = Wear(item);
            // headX, headY: where the neck joint of the bird stands in the picture. beats: how long it flies first, decides where the wings are.
            float scale, headX, headY, streak = 100f, heat = 0f;
            int star = 3, frames = 150;
            switch (ModelCategory(item.Category))
            {
                case EquipCategory.Skin: star = 5; frames = 172; scale = 0f; headX = headY = 0f; break;
                case EquipCategory.Robe: star = 3; scale = 0f; headX = headY = 0f; break;
                case EquipCategory.Breath: scale = 0.95f; headX = 92f; headY = 178f; heat = 0.95f; break;
                case EquipCategory.Armor: scale = 1.45f; headX = 214f; headY = 128f; break;
                case EquipCategory.Hat: scale = 2.6f; headX = 122f; headY = 272f; frames = 128; break;
                case EquipCategory.Eyes: scale = 2.9f; headX = 94f; headY = 262f; frames = 80; streak = 260f; heat = gear.EyeCode > 0 ? 0.95f : 0f; break;
                case EquipCategory.Whiskers: scale = 1.75f; headX = 206f; headY = 250f; frames = 126; break;
                default: scale = 2.7f; headX = 262f; headY = 6f; break;
            }
            using (PhoenixRenderer r = new PhoenixRenderer(assets))
            {
                r.Star = star;
                r.FacingSign = 1f;
                RectangleF box = r.GetFlightBox();
                if (scale == 0f)
                {
                    scale = (S - 40f) / Math.Max(box.Width, box.Height);
                    headX = S * 0.5f - (box.Left + box.Right) * 0.5f * scale;
                    headY = S * 0.5f - (box.Top + box.Bottom) * 0.5f * scale;
                }
                RealmInfo look = PhoenixCatalog.Get(star).Look;
                r.ResetPose(headX, headY);
                bool firing = item.Category == EquipCategory.Breath;
                float x = headX;
                for (int i = 0; i < frames; i++)
                {
                    float move = firing ? 0f : 260f;
                    x += move * Dt;
                    r.FacingSign = 1f;
                    r.StepKinematics(Dt, x, headY, firing ? -9f : 0f, scale, PhoenixRenderer.BodyPoints, move, gear.WhiskerCode, new PointF(x, headY), look);
                    if (firing && i > 90) r.StreamContinuous3DBreath(Dt, gear.BreathCode, scale, 0f, 0f, new PointF(310f, 128f));
                }
                r.RenderDragon(g, (int)Math.Round(x - headX), 0, S, S, look, gear, scale, PhoenixRenderer.BodyPoints, streak, false, heat);
            }
        }

        // ------------------------------------------------------------ Ngộ Không

        private static void DrawWukong(Graphics g, DragonAssetBundle assets, ShopItemDef item)
        {
            DragonVisualLoadout gear = new DragonVisualLoadout();
            int c = item.VisualCode, star = 4, frames = 110;
            // x, y: the middle of him in the tile; what he is seen by decides how near he is.
            float scale = 0.92f, x = S * 0.47f, y = S * 0.55f;
            WukongClip pose = WukongMoves.Ride;
            float at = 0.6f;
            switch (item.Category)
            {
                case EquipCategory.WukongOutfit: gear.SkinCode = c; scale = 1.05f; x = S * 0.50f; y = S * 0.60f; break;
                case EquipCategory.Breath: gear.BreathCode = c; scale = 1.32f; x = S * 0.70f; y = S * 0.62f; break;
                case EquipCategory.WukongCrown: gear.HatCode = c; scale = c == 2 ? 1.75f : 2.9f; x = S * (c == 2 ? 0.52f : 0.42f); y = S * (c == 2 ? 1.22f : 1.40f); break;
                case EquipCategory.Robe: gear.RobeCode = c; scale = 1.15f; pose = WukongMoves.Fly; x = S * 0.62f; y = S * 0.60f; break;
                case EquipCategory.Eyes: gear.EyeCode = c; scale = 4.4f; x = S * 0.36f; y = S * 1.86f; break;
                default: gear.CloudCode = c; scale = 0.94f; x = S * 0.52f; y = S * 0.24f; break;
            }
            using (WukongRenderer r = new WukongRenderer(assets))
            {
                r.FormStar = star;
                r.FacingSign = 1f;
                r.ResetPose(x, y);
                RealmInfo look = WukongCatalog.Get(star).Look;
                r.PoseForPicture(pose, at, frames, scale, item.Category == EquipCategory.Robe ? 300f : 0f, look, gear);
                r.RenderDragon(g, 0, 0, S, S, look, gear, scale, look.SpineCount, 0f, false, 0f);
            }
        }

        // ------------------------------------------------------------ colours

        private static void Aura(Graphics g, float cx, float cy, float radius, Color c, int alpha)
        {
            using (GraphicsPath p = new GraphicsPath())
            {
                p.AddEllipse(cx - radius, cy - radius, radius * 2f, radius * 2f);
                using (PathGradientBrush b = new PathGradientBrush(p))
                {
                    b.CenterPoint = new PointF(cx, cy);
                    b.CenterColor = Color.FromArgb(alpha, c);
                    b.SurroundColors = new Color[] { Color.FromArgb(0, c) };
                    g.FillPath(b, p);
                }
            }
        }

        private static Color Mix(Color a, Color b, float t)
        {
            return Color.FromArgb((int)(a.R + (b.R - a.R) * t), (int)(a.G + (b.G - a.G) * t), (int)(a.B + (b.B - a.B) * t));
        }
    }
}
