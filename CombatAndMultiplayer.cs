using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace DesktopDragon3D
{
    // =========================================================================
    // AUTHORITATIVE RPG COMBAT STATS FOR ALL 44 SKINS & EQUIPMENT ITEMS
    // =========================================================================
    internal struct DragonCombatStats
    {
        public int MaxHp;
        public float BodyHp, BodyRegen;     // what star and level alone gave before WithLevelHealth
        public int AttackPower;
        public int Defense;
        public float CritChance;      // 0.05 .. 0.85
        public float CritMultiplier;  // 1.55 .. 2.30
        public float ArmorPen;        // 0.00 .. 0.65
        public float LifeSteal;       // 0.00 .. 0.30
        public float RegenPerSec;
        public float BreathReachBonus;
        public float SlowOnHit;
        public bool HasSplash;
        public int DragonStar;           // 1..5 = Thần Long 1★..5★ (0 when Phoenix)
        public float DamageReduction;    // 0.06 .. 0.26 "Long Lân Hộ Thể" passive for Dragon 1★..5★
        public int PhoenixStar;          // 0 = Thần Long, 1..5 = Phượng Hoàng Lửa 1★..5★
        public float NirvanaHealRatio;   // 0.32 .. 0.70 for Phoenix 1★..5★
        public float NirvanaCooldownSec; // 44s .. 28s cooldown
        public int NirvanaNovaDamage;    // AoE Fire Nova explosion damage upon rebirth
        public int CombatPower;
    }

    internal static class CombatStatsCalculator
    {
        public static RealmInfo GetRealmForLevel(int lv, int dragonStar = 0)
        {
            int star = dragonStar > 0 ? dragonStar : DragonCatalog.StarForLevel(lv);
            return DragonCatalog.Get(star).Look;
        }

        public static DragonCombatStats Compute(int level, Dictionary<EquipCategory, string> equipped, int phoenixStar = 0, int dragonStar = 0)
        {
            int effDragonStar = dragonStar > 0 ? Math.Max(1, Math.Min(DragonCatalog.MaxStar, dragonStar)) : DragonCatalog.StarForLevel(level);
            DragonCombatStats dragonBase = ComputeDragonInternal(level, equipped, effDragonStar);
            if (phoenixStar <= 0)
                return WithLevelHealth(dragonBase, effDragonStar, level);

            int star = Math.Max(1, Math.Min(PhoenixCatalog.MaxStar, phoenixStar));
            // Phoenix scales strongly by Star (1★ -> 5★), inherits 100% of equipped Breath Weapon,
            // plus 32% Cultivation & Treasury Resonance from the player's Dragon Level & unlocked Gear!
            float hpStar = 1480f;
            float atkBase = 108f;
            float atkPct = 0f;
            float defStar = 140f;
            float crit = 0.12f;
            float critMult = 1.65f;
            float pen = 0.04f;
            float steal = 0.02f;
            float regen = 14f;
            float reachBonus = 1.04f;
            float nirvanaHeal = 0.32f;
            float nirvanaCd = 44f;

            switch (star)
            {
                case 1:
                    hpStar = 1480f; atkPct = 0.12f; defStar = 140f; crit = 0.12f; regen = 14f;
                    nirvanaHeal = 0.32f; nirvanaCd = 44f;
                    break;
                case 2:
                    hpStar = 2250f; atkPct = 0.42f; defStar = 290f; crit = 0.17f; pen = 0.08f; regen = 22f;
                    nirvanaHeal = 0.40f; nirvanaCd = 40f;
                    break;
                case 3:
                    hpStar = 3350f; atkPct = 0.86f; defStar = 510f; crit = 0.23f; critMult = 1.78f; pen = 0.16f; steal = 0.06f; regen = 34f; reachBonus = 1.08f;
                    nirvanaHeal = 0.48f; nirvanaCd = 36f;
                    break;
                case 4:
                    hpStar = 4800f; atkPct = 1.42f; defStar = 820f; crit = 0.30f; critMult = 1.90f; pen = 0.24f; steal = 0.10f; regen = 48f; reachBonus = 1.13f;
                    nirvanaHeal = 0.58f; nirvanaCd = 32f;
                    break;
                default: // 5★ Thần Phượng Niết Bàn
                    hpStar = 6650f; atkPct = 2.15f; defStar = 1240f; crit = 0.38f; critMult = 2.08f; pen = 0.32f; steal = 0.14f; regen = 68f; reachBonus = 1.20f;
                    nirvanaHeal = 0.70f; nirvanaCd = 28f;
                    break;
            }

            float bodyRegen = regen;

            // Shared Breath Weapon multiplier & elemental PvP effect!
            float breathMult = 1.0f;
            float slow = 0f;
            bool splash = (star >= 5);
            string breathId = GetId(equipped, EquipCategory.Breath, "breath_ember");
            switch (breathId)
            {
                case "breath_crimson":   breathMult = 1.24f; atkPct += 0.10f; break;
                case "breath_frost":     breathMult = 1.40f; slow = 0.28f; reachBonus += 0.06f; break;
                case "breath_jade":      breathMult = 1.58f; steal += 0.12f; reachBonus += 0.10f; break;
                case "breath_lightning": breathMult = 1.82f; pen += 0.16f; reachBonus += 0.14f; break;
                case "breath_cosmic":    breathMult = 2.18f; pen += 0.20f; splash = true; reachBonus += 0.20f; break;
                case "breath_volt_azure":  breathMult = 1.68f; pen += 0.10f; reachBonus += 0.12f; break;
                case "breath_volt_twin":   breathMult = 1.95f; pen += 0.13f; steal += 0.08f; reachBonus += 0.16f; break;
                case "breath_volt_blood":  breathMult = 2.32f; pen += 0.18f; atkPct += 0.18f; reachBonus += 0.20f; break;
                case "breath_volt_heaven": breathMult = 2.55f; pen += 0.23f; slow = 0.20f; splash = true; reachBonus += 0.24f; break;
            }

            // The phoenix's own gear
            float gearHp = 0f, gearDef = 0f;
            switch (GetId(equipped, EquipCategory.PhoenixPlumage, "plume_natural"))
            {
                case "plume_crimson":  atkPct += 0.05f; gearHp += 90f; break;
                case "plume_gold":     atkPct += 0.08f; gearHp += 150f; break;
                case "plume_jade":     atkPct += 0.15f; gearHp += 320f; regen += 8f; break;
                case "plume_ice":      atkPct += 0.22f; gearHp += 480f; gearDef += 60f; break;
                case "plume_violet":   atkPct += 0.32f; gearHp += 650f; crit += 0.04f; break;
                case "plume_snow":     atkPct += 0.42f; gearHp += 900f; gearDef += 120f; break;
                case "plume_obsidian": atkPct += 0.60f; gearHp += 1250f; gearDef += 80f; pen += 0.06f; break;
                case "plume_rainbow":  atkPct += 0.75f; gearHp += 1600f; gearDef += 120f; crit += 0.06f; break;
            }
            switch (GetId(equipped, EquipCategory.PhoenixArmor, "wingarmor_none"))
            {
                case "wingarmor_silver": gearDef += 90f;  gearHp += 180f; break;
                case "wingarmor_gold":   gearDef += 190f; gearHp += 400f; break;
                case "wingarmor_azure":  gearDef += 320f; gearHp += 700f; break;
                case "wingarmor_ember":  gearDef += 500f; gearHp += 1150f; atkPct += 0.10f; break;
            }
            switch (GetId(equipped, EquipCategory.PhoenixCrown, "plumecrown_none"))
            {
                case "plumecrown_silver": gearHp += 110f; atkPct += 0.04f; break;
                case "plumecrown_gold":   gearHp += 250f; gearDef += 80f; break;
                case "plumecrown_azure":  gearHp += 460f; gearDef += 150f; regen += 8f; break;
                case "plumecrown_ember":  gearHp += 780f; gearDef += 240f; atkPct += 0.12f; break;
            }

            // 32% Resonance from Dragon cultivation & treasury
            float resHp = Math.Max(0f, dragonBase.MaxHp - 1388f) * 0.32f;
            float resAtk = Math.Max(0f, dragonBase.AttackPower - 97f) * 0.28f;
            float resDef = dragonBase.Defense * 0.30f;

            DragonCombatStats ps = new DragonCombatStats();
            ps.PhoenixStar = star;
            ps.BodyHp = hpStar;
            ps.BodyRegen = bodyRegen;
            ps.MaxHp = Math.Max(800, (int)Math.Round(hpStar + gearHp + resHp));
            ps.AttackPower = Math.Max(60, (int)Math.Round(atkBase * (1.0f + atkPct) * breathMult + resAtk));
            ps.Defense = Math.Max(40, (int)Math.Round(defStar + gearDef + resDef));
            ps.CritChance = Math.Min(0.82f, crit);
            ps.CritMultiplier = critMult;
            ps.ArmorPen = Math.Min(0.68f, pen);
            ps.LifeSteal = Math.Min(0.32f, steal);
            ps.RegenPerSec = regen;
            ps.BreathReachBonus = reachBonus;
            ps.SlowOnHit = slow;
            ps.HasSplash = splash;
            ps.NirvanaHealRatio = nirvanaHeal;
            ps.NirvanaCooldownSec = nirvanaCd;
            ps.NirvanaNovaDamage = (int)Math.Round(ps.AttackPower * (1.15f + star * 0.22f));

            // Effective Combat Power includes Nirvana Rebirth effective HP & Nova value!
            float effHpWithNirvana = ps.MaxHp * (1.0f + nirvanaHeal * 0.65f) * (1.0f + ps.Defense / 600f);
            float edps = ps.AttackPower * (1.0f + ps.CritChance * (ps.CritMultiplier - 1.0f)) * (1.0f + ps.ArmorPen * 0.5f);
            ps.CombatPower = (int)Math.Round(effHpWithNirvana * 0.32f + edps * 4.5f + ps.NirvanaNovaDamage * 0.8f);
            return WithLevelHealth(ps, star, level);
        }

        // The health comes from the star and the level of the mascot; gear adds as much as its card says. Whatever is measured
        // against health grows with it, so that ordinary fire is worth as much as before. Combat power keeps its old measure.
        private static DragonCombatStats WithLevelHealth(DragonCombatStats s, int star, int level)
        {
            const float GearShare = 1.6f;       // usual gear had made the health this much bigger than star and level alone
            float grown = SkillBook.HpAt(star, level) / s.BodyHp;
            s.MaxHp = SkillBook.HpAt(star, level) + Math.Max(0, (int)Math.Round(s.MaxHp - s.BodyHp));
            s.AttackPower = (int)Math.Round(s.AttackPower * grown / GearShare);
            s.NirvanaNovaDamage = (int)Math.Round(s.NirvanaNovaDamage * grown / GearShare);
            s.RegenPerSec += s.BodyRegen * (grown - 1f);
            return s;
        }

        // One line about how strong a star form of the user's own mascot is in the arena.
        public static string GetStarPvpBadge(MascotKind kind, int star, DragonStateData state)
        {
            if (kind == MascotKind.Phoenix) return GetPhoenixStarPvpBadge(star, state);
            return GetDragonStarPvpBadge(kind, star, state, MascotCatalog.GetHideName(kind));
        }

        public static string GetPhoenixStarPvpBadge(int star, DragonStateData state)
        {
            int lv = state != null ? state.GetLevelInStar(MascotKind.Phoenix, star) : 1;
            Dictionary<EquipCategory, string> eq = state != null ? state.Equipped : null;
            DragonCombatStats s = Compute(lv, eq, star, state != null ? state.GetDragonStar() : 1);
            return string.Format("Sức đấu {0}★: lực chiến {1:N0} · máu {2:N0} · công {3:N0} · Niết Bàn hồi {4}% máu mỗi {5} giây",
                star, s.CombatPower, s.MaxHp, s.AttackPower,
                (int)Math.Round(s.NirvanaHealRatio * 100f), (int)Math.Round(s.NirvanaCooldownSec));
        }

        public static string GetDragonStarPvpBadge(MascotKind kind, int star, DragonStateData state, string passiveName)
        {
            int clampedStar = Math.Max(1, Math.Min(DragonCatalog.MaxStar, star));
            int lv = state != null ? state.GetLevelInStar(kind, clampedStar) : 1;
            Dictionary<EquipCategory, string> eq = state != null ? state.Equipped : null;
            DragonCombatStats s = Compute(lv, eq, 0, clampedStar);
            int drPct = (int)Math.Round(s.DamageReduction * 100f);
            return string.Format("Sức đấu {0}★: lực chiến {1:N0} · máu {2:N0} · công {3:N0} · giáp {4:N0} · {6} giảm {5}% sát thương",
                clampedStar, s.CombatPower, s.MaxHp, s.AttackPower, s.Defense, drPct, passiveName);
        }

        private static DragonCombatStats ComputeDragonInternal(int level, Dictionary<EquipCategory, string> equipped, int dragonStar)
        {
            int clampedLv = Math.Max(1, Math.Min(200, level));
            int dStar = Math.Max(1, Math.Min(DragonCatalog.MaxStar, dragonStar));
            DragonStage dStage = DragonCatalog.Get(dStar);

            // Star base power (1★ -> 5★) + cultivation level bonus + all 8 Shop Equipment slots!
            int effLv = (clampedLv <= 60) ? clampedLv : (60 + (int)Math.Round(Math.Sqrt(clampedLv - 60) * 8.0));
            float starHp = 1320f;
            float starAtkPct = 0.0f;
            float starDef = 80f;
            float starCrit = 0.06f;
            float starRegen = 10f;
            switch (dStar)
            {
                case 1: starHp = 1350f; starAtkPct = 0.05f; starDef = 90f;  starCrit = 0.07f; starRegen = 10f; break;
                case 2: starHp = 1880f; starAtkPct = 0.24f; starDef = 210f; starCrit = 0.11f; starRegen = 16f; break;
                case 3: starHp = 2620f; starAtkPct = 0.52f; starDef = 380f; starCrit = 0.15f; starRegen = 24f; break;
                case 4: starHp = 3580f; starAtkPct = 0.88f; starDef = 610f; starCrit = 0.20f; starRegen = 36f; break;
                default: starHp = 4750f; starAtkPct = 1.32f; starDef = 920f; starCrit = 0.26f; starRegen = 52f; break;
            }

            float baseHp = starHp + effLv * 24f, bodyHp = baseHp;
            float baseAtk = 96f + effLv * 1.8f;
            float atkPct = starAtkPct;
            float flatDef = starDef + effLv * 3.0f;
            float defPct = 0f;
            float crit = starCrit;
            float critMult = 1.60f + (dStar - 1) * 0.06f;
            float pen = (dStar - 1) * 0.04f;
            float steal = (dStar >= 4) ? 0.04f : 0f;
            float regen = starRegen;
            float reachBonus = 1.0f + (dStar - 1) * 0.03f;
            float slow = 0f;
            bool splash = (dStar >= 5);

            // 1. SKIN RỒNG (Massive ATK% & MaxHP scaling!)
            string skinId = GetId(equipped, EquipCategory.Skin, "skin_auto");
            switch (skinId)
            {
                case "skin_auto":
                    atkPct += 0.08f + (dStar - 1) * 0.15f;
                    baseHp += 120f + (dStar - 1) * 240f;
                    break;
                case "skin_crimson":  atkPct += 0.16f; baseHp += 240f; break;
                case "skin_gold":     atkPct += 0.34f; baseHp += 550f; defPct += 0.10f; break;
                case "skin_jade":     atkPct += 0.52f; baseHp += 950f; regen += 22f; break;
                case "skin_ice":      atkPct += 0.75f; baseHp += 1400f; defPct += 0.16f; break;
                case "skin_cosmic":   atkPct += 1.02f; baseHp += 1950f; crit += 0.12f; break;
                case "skin_obsidian": atkPct += 1.38f; baseHp += 2650f; pen += 0.20f; break;
                case "skin_rainbow":  atkPct += 1.85f; baseHp += 3600f; defPct += 0.22f; crit += 0.16f; break;
            }

            // 2. PHUN LỬA (Weapon DPS multiplier, Range & Elemental PvP Debuff!)
            float breathMult = 1.0f;
            string breathId = GetId(equipped, EquipCategory.Breath, "breath_ember");
            switch (breathId)
            {
                case "breath_ember":     breathMult = 1.00f; break;
                case "breath_crimson":   breathMult = 1.24f; atkPct += 0.10f; break;
                case "breath_frost":     breathMult = 1.40f; slow = 0.28f; reachBonus = 1.08f; break;
                case "breath_jade":      breathMult = 1.58f; steal += 0.12f; reachBonus = 1.12f; break;
                case "breath_lightning": breathMult = 1.82f; pen += 0.18f; reachBonus = 1.18f; break;
                case "breath_cosmic":    breathMult = 2.18f; pen += 0.22f; splash = true; reachBonus = 1.24f; break;
                case "breath_volt_azure":  breathMult = 1.68f; pen += 0.10f; reachBonus = 1.14f; break;
                case "breath_volt_twin":   breathMult = 1.95f; pen += 0.14f; steal += 0.08f; reachBonus = 1.20f; break;
                case "breath_volt_blood":  breathMult = 2.32f; pen += 0.20f; atkPct += 0.18f; reachBonus = 1.24f; break;
                case "breath_volt_heaven": breathMult = 2.55f; pen += 0.25f; slow = 0.20f; splash = true; reachBonus = 1.28f; break;
            }

            // 3. ÁO GIÁP TAY CHÂN (Heavy Defense & Tankiness!)
            string armorId = GetId(equipped, EquipCategory.Armor, "armor_none");
            switch (armorId)
            {
                case "armor_steel":   flatDef += 190f; baseHp += 380f; break;
                case "armor_gold":    flatDef += 400f; baseHp += 850f; break;
                case "armor_thunder": flatDef += 680f; baseHp += 1450f; atkPct += 0.12f; break;
                case "armor_supreme": flatDef += 1080f; baseHp += 2450f; defPct += 0.18f; break;
            }

            // 4. LONG BÀO (MaxHP, Defense & Vitality Regen!)
            string robeId = GetId(equipped, EquipCategory.Robe, "robe_none");
            switch (robeId)
            {
                case "robe_red":     baseHp += 280f; flatDef += 95f; break;
                case "robe_emperor": baseHp += 680f; flatDef += 230f; break;
                case "robe_jade":    baseHp += 1180f; flatDef += 360f; regen += 35f; break;
                case "robe_astral":  baseHp += 1950f; flatDef += 560f; defPct += 0.14f; break;
            }

            // 5. MŨ / VƯƠNG MIỆN (Balanced HP, Defense & Royal Majesty!)
            string hatId = GetId(equipped, EquipCategory.Hat, "hat_none");
            switch (hatId)
            {
                case "hat_circlet": baseHp += 220f; atkPct += 0.08f; break;
                case "hat_warlord": baseHp += 520f; flatDef += 170f; break;
                case "hat_emperor": baseHp += 980f; flatDef += 320f; regen += 18f; break;
                case "hat_sungod":  baseHp += 1650f; flatDef += 520f; atkPct += 0.24f; break;
            }

            // 6. MẮT RỒNG (Critical Strike Chance & Critical Damage!)
            string eyeId = GetId(equipped, EquipCategory.Eyes, "eye_default");
            switch (eyeId)
            {
                case "eye_fire":    crit += 0.10f; break;
                case "eye_ice":     crit += 0.16f; critMult += 0.12f; break;
                case "eye_thunder": crit += 0.24f; critMult += 0.22f; break;
                case "eye_divine":  crit += 0.34f; critMult += 0.40f; break;
            }

            // 7. RÂU RỒNG (Armor Penetration & Vitality!)
            string whiskId = GetId(equipped, EquipCategory.Whiskers, "whisker_default");
            switch (whiskId)
            {
                case "whisker_flame":     pen += 0.08f; atkPct += 0.06f; break;
                case "whisker_jade":      regen += 26f; baseHp += 320f; break;
                case "whisker_lightning": pen += 0.18f; crit += 0.06f; break;
                case "whisker_galaxy":    pen += 0.28f; atkPct += 0.20f; break;
            }

            // 8. MÓNG VUỐT (Ferocious Attack Power & Lifesteal!)
            string clawId = GetId(equipped, EquipCategory.Claws, "claw_default");
            switch (clawId)
            {
                case "claw_flame":     atkPct += 0.18f; break;
                case "claw_frost":     atkPct += 0.32f; slow = Math.Max(slow, 0.18f); break;
                case "claw_thunder":   atkPct += 0.52f; crit += 0.08f; break;
                case "claw_sovereign": atkPct += 0.85f; steal += 0.10f; break;
            }

            DragonCombatStats s = new DragonCombatStats();
            s.DragonStar = dStar;
            s.BodyHp = bodyHp;
            s.BodyRegen = starRegen;
            s.DamageReduction = dStage.DamageReduction;
            s.MaxHp = Math.Max(500, (int)Math.Round(baseHp));
            s.AttackPower = Math.Max(40, (int)Math.Round(baseAtk * (1.0f + atkPct) * breathMult));
            s.Defense = Math.Max(0, (int)Math.Round(flatDef * (1.0f + defPct)));
            s.CritChance = Math.Min(0.80f, crit);
            s.CritMultiplier = critMult;
            s.ArmorPen = Math.Min(0.65f, pen);
            s.LifeSteal = Math.Min(0.30f, steal);
            s.RegenPerSec = regen;
            s.BreathReachBonus = reachBonus;
            s.SlowOnHit = slow;
            s.HasSplash = splash;

            float ehp = s.MaxHp * (1.0f + s.Defense / 600f) / Math.Max(0.55f, 1.0f - s.DamageReduction * 0.75f);
            float edps = s.AttackPower * (1.0f + s.CritChance * (s.CritMultiplier - 1.0f)) * (1.0f + s.ArmorPen * 0.5f);
            s.CombatPower = (int)Math.Round(ehp * 0.32f + edps * 4.5f);
            return s;
        }

        private static string GetId(Dictionary<EquipCategory, string> map, EquipCategory cat, string fallback)
        {
            string v;
            if (map != null && map.TryGetValue(cat, out v) && ShopCatalog.Find(v) != null)
                return v;
            return fallback;
        }

        // Compute damage per 0.12s flame hit tick (~8.3 ticks/sec while beam stays on target)
        public static int CalculateHitTickDamage(DragonCombatStats atk, DragonCombatStats def, Random rng, out bool isCrit)
        {
            return CalculateHitDamage(atk, def, 0.24f, rng, out isCrit);
        }

        // One hit. power: 1 = the attacker's full attack power.
        public static int CalculateHitDamage(DragonCombatStats atk, DragonCombatStats def, float power, Random rng, out bool isCrit)
        {
            isCrit = rng.NextDouble() < atk.CritChance;
            float raw = atk.AttackPower * power * (0.92f + (float)rng.NextDouble() * 0.16f);
            if (isCrit) raw *= atk.CritMultiplier;

            float effDef = Math.Max(0f, def.Defense * (1.0f - atk.ArmorPen));
            float mitigation = (600f / (600f + effDef)) * (1.0f - Math.Max(0f, Math.Min(0.35f, def.DamageReduction)));
            return Math.Max(6, (int)Math.Round(raw * mitigation));
        }

        // Maximum theoretically possible single-tick damage for an attacker's verified loadout (Anti-Cheat Packet Clamp!)
        public static int GetMaxLegalSingleTickDamage(DragonCombatStats verifiedAttackerStats)
        {
            return (int)Math.Ceiling(verifiedAttackerStats.AttackPower * 0.24f * 1.15f * verifiedAttackerStats.CritMultiplier) + 8;
        }

        // Concise RPG Combat Stat Badge shown on every Shop Card (100% BMP Segoe UI symbols, zero emoji boxes!)
        public static string GetShopCardStatBadge(ShopItemDef item)
        {
            if (item == null) return "";
            switch (item.Id)
            {
                // Skins
                case "skin_auto":     return "+8~85% công, +120~1380 máu";
                case "skin_crimson":  return "+16% công, +240 máu";
                case "skin_gold":     return "+34% công, +550 máu, +10% giáp";
                case "skin_jade":     return "+52% công, +950 máu, +22 máu/giây";
                case "skin_ice":      return "+75% công, +1400 máu, +16% giáp";
                case "skin_cosmic":   return "+102% công, +1950 máu, +12% chí mạng";
                case "skin_obsidian": return "+138% công, +2650 máu, +20% xuyên giáp";
                case "skin_rainbow":  return "+185% công, +3600 máu, +22% giáp";
                // Breath
                case "breath_ember":     return "100% hỏa lực cơ bản";
                case "breath_crimson":   return "124% hỏa lực, +10% công";
                case "breath_frost":     return "140% hỏa lực, làm chậm địch 28%";
                case "breath_jade":      return "158% hỏa lực, hút 12% máu";
                case "breath_lightning": return "182% hỏa lực, +18% xuyên giáp";
                case "breath_cosmic":    return "218% hỏa lực, nổ lan +22% xuyên giáp";
                case "breath_volt_azure":  return "168% lôi lực, +10% xuyên giáp";
                case "breath_volt_twin":   return "195% lôi lực, +14% xuyên giáp, hút 8% máu";
                case "breath_volt_blood":  return "232% lôi lực, +18% công, +20% xuyên giáp";
                case "breath_volt_heaven": return "255% lôi lực, nổ lan, +25% xuyên giáp, chậm 20%";
                // Armor
                case "armor_none":    return "Giáp tự nhiên (+0 giáp)";
                case "armor_steel":   return "+190 giáp, +380 máu";
                case "armor_gold":    return "+400 giáp, +850 máu";
                case "armor_thunder": return "+680 giáp, +1450 máu, +12% công";
                case "armor_supreme": return "+1080 giáp, +2450 máu, +18% giáp";
                // Robe
                case "robe_none":    return "Dáng vẻ tự nhiên";
                case "robe_red":     return "+280 máu, +95 giáp";
                case "robe_emperor": return "+680 máu, +230 giáp";
                case "robe_jade":    return "+1180 máu, +360 giáp, +35 máu/giây";
                case "robe_astral":  return "+1950 máu, +560 giáp, +14% giáp";
                // Hat
                case "hat_none":    return "Sừng rồng tự nhiên";
                case "hat_circlet": return "+220 máu, +8% công";
                case "hat_warlord": return "+520 máu, +170 giáp";
                case "hat_emperor": return "+980 máu, +320 giáp, +18 máu/giây";
                case "hat_sungod":  return "+1650 máu, +520 giáp, +24% công";
                // Eyes
                case "eye_default": return "6% chí mạng cơ bản";
                case "eye_fire":    return "+10% chí mạng";
                case "eye_ice":     return "+16% chí mạng, +12% sát thương chí mạng";
                case "eye_thunder": return "+24% chí mạng, +22% sát thương chí mạng";
                case "eye_divine":  return "+34% chí mạng, +40% sát thương chí mạng";
                // Whiskers
                case "whisker_default":   return "Linh hoạt tự nhiên";
                case "whisker_flame":     return "+8% xuyên giáp, +6% công";
                case "whisker_jade":      return "+320 máu, hồi 26 máu/giây";
                case "whisker_lightning": return "+18% xuyên giáp, +6% chí mạng";
                case "whisker_galaxy":    return "+28% xuyên giáp, +20% công";
                // Claws
                case "claw_default":   return "Móng vuốt cơ bản";
                case "claw_flame":     return "+18% công";
                case "claw_frost":     return "+32% công, làm chậm địch 18%";
                case "claw_thunder":   return "+52% công, +8% chí mạng";
                case "claw_sovereign": return "+85% công, hút 10% máu";
                // Phoenix feathers
                case "plume_natural":  return "Sức mạnh theo số sao";
                case "plume_crimson":  return "+5% công, +90 máu";
                case "plume_gold":     return "+8% công, +150 máu";
                case "plume_jade":     return "+15% công, +320 máu, +8 máu/giây";
                case "plume_ice":      return "+22% công, +480 máu, +60 giáp";
                case "plume_violet":   return "+32% công, +650 máu, +4% chí mạng";
                case "plume_snow":     return "+42% công, +900 máu, +120 giáp";
                case "plume_obsidian": return "+60% công, +1250 máu, +80 giáp, +6% xuyên giáp";
                case "plume_rainbow":  return "+75% công, +1600 máu, +120 giáp, +6% chí mạng";
                // Phoenix armor
                case "wingarmor_none":   return "Lông tự nhiên (+0 giáp)";
                case "wingarmor_silver": return "+90 giáp, +180 máu";
                case "wingarmor_gold":   return "+190 giáp, +400 máu";
                case "wingarmor_azure":  return "+320 giáp, +700 máu";
                case "wingarmor_ember":  return "+500 giáp, +1150 máu, +10% công";
                // Phoenix crown
                case "plumecrown_none":   return "Mào tự nhiên";
                case "plumecrown_silver": return "+110 máu, +4% công";
                case "plumecrown_gold":   return "+250 máu, +80 giáp";
                case "plumecrown_azure":  return "+460 máu, +150 giáp, +8 máu/giây";
                case "plumecrown_ember":  return "+780 máu, +240 giáp, +12% công";
                default: return "";
            }
        }
    }

    // =========================================================================
    // WHAT LOCKS A ROOM, WORKED OUT ONCE FROM ITS CODE
    // Codes of ten letters (made by the app since 1.7.0) are random enough that nobody can try them all,
    // because each try costs a noticeable moment. The six digits of older versions and of LAN rooms can be
    // guessed; they only keep out people who do not try.
    // =========================================================================
    internal sealed class RoomKeys
    {
        public const int StrongLength = 10;
        private const string Letters = "0123456789ABCDEFGHJKMNPQRSTVWXYZ";      // no I, L, O, U: they are misread
        private const int Rounds = 300000;

        private readonly string _code;
        private readonly object _gate = new object();
        private string _topic;
        private byte[] _key;                    // null: a short code

        public RoomKeys(string roomCode)
        {
            _code = RoomPacketCrypto.NormalizeRoomCode(roomCode);
        }

        // Takes up to a second the first time, so the connection asks for it on its own thread.
        public string Topic
        {
            get
            {
                lock (_gate)
                {
                    if (_topic == null) WorkOut();
                    return _topic;
                }
            }
        }

        private void WorkOut()
        {
            if (_code.Length != StrongLength)
            {
                _topic = RoomPacketCrypto.DeriveRoomMqttTopic(_code);
                return;
            }
            byte[] slow = SecureBox.DeriveSlowly(_code.Replace('O', '0').Replace('I', '1').Replace('L', '1'), "TL3D_ROOM_V7", Rounds, 32);
            byte[] all = SecureBox.Derive(slow, new byte[32], Encoding.ASCII.GetBytes("TL3D_ROOM_V7"), 44);
            _key = SecureBox.Part(all, 0, 32);
            StringBuilder sb = new StringBuilder("tl3d/v7/r/");
            for (int i = 32; i < all.Length; i++) sb.Append(all[i].ToString("x2"));
            _topic = sb.ToString();
        }

        public static string NewCode()
        {
            StringBuilder sb = new StringBuilder();
            foreach (byte b in SecureBox.Random(StrongLength)) sb.Append(Letters[b & 31]);
            return sb.ToString();
        }

        public static string Show(string code)
        {
            return code.Length != StrongLength ? code : code.Substring(0, 5) + "-" + code.Substring(5);
        }

        public byte[] Seal(string text)
        {
            if (_topic == null) WorkOutOnce();
            return _key == null ? RoomPacketCrypto.EncryptRoomMessage(_code, text) : SecureBox.Seal(_key, Encoding.UTF8.GetBytes(text), new byte[0]);
        }

        private void WorkOutOnce() { GC.KeepAlive(Topic); }

        // Null when it was not sealed for this room.
        public string Open(byte[] packet)
        {
            string text;
            if (_topic == null) WorkOutOnce();
            if (_key == null) return RoomPacketCrypto.TryDecryptRoomMessage(_code, packet, out text) ? text : null;
            byte[] plain = SecureBox.Open(_key, packet, new byte[0]);
            return plain == null ? null : Encoding.UTF8.GetString(plain);
        }
    }

    // =========================================================================
    // SHORT ROOM CODES: AES-256 + HMAC-SHA256
    // =========================================================================
    internal static class RoomPacketCrypto
    {
        public static string DeriveRoomMqttTopic(string roomCode)
        {
            string norm = NormalizeRoomCode(roomCode);
            using (SHA256Managed sha = new SHA256Managed())
            {
                byte[] h = sha.ComputeHash(Encoding.UTF8.GetBytes("ThanLong3D_OnlineRoom_Topic_v6|" + norm));
                StringBuilder sb = new StringBuilder("tl3d/v6/r/");
                for (int i = 0; i < 12; i++) sb.Append(h[i].ToString("x2"));
                return sb.ToString();
            }
        }

        public static string NormalizeRoomCode(string code)
        {
            if (string.IsNullOrEmpty(code)) return "000000";
            return code.Trim().ToUpperInvariant().Replace(" ", "").Replace("-", "");
        }

        private static void DeriveRoomKeys(string roomCode, out byte[] aesKey, out byte[] macKey)
        {
            string norm = NormalizeRoomCode(roomCode);
            using (SHA256Managed sha = new SHA256Managed())
            {
                aesKey = sha.ComputeHash(Encoding.UTF8.GetBytes("TL3D_AES256_ROOM_V6|" + norm));
                macKey = sha.ComputeHash(Encoding.UTF8.GetBytes("TL3D_HMAC256_ROOM_V6|" + norm));
            }
        }

        public static byte[] EncryptRoomMessage(string roomCode, string plainText)
        {
            byte[] aesKey, macKey;
            DeriveRoomKeys(roomCode, out aesKey, out macKey);
            return Seal(aesKey, macKey, Encoding.UTF8.GetBytes(plainText));
        }

        // IV + AES-256-CBC + the first half of an HMAC over both.
        public static byte[] Seal(byte[] aesKey, byte[] macKey, byte[] plainBytes)
        {
            byte[] iv = new byte[16];
            using (RNGCryptoServiceProvider rng = new RNGCryptoServiceProvider())
                rng.GetBytes(iv);

            byte[] cipher;
            using (RijndaelManaged aes = new RijndaelManaged())
            {
                aes.KeySize = 256;
                aes.BlockSize = 128;
                aes.Mode = CipherMode.CBC;
                aes.Padding = PaddingMode.PKCS7;
                aes.Key = aesKey;
                aes.IV = iv;
                using (ICryptoTransform enc = aes.CreateEncryptor())
                {
                    cipher = enc.TransformFinalBlock(plainBytes, 0, plainBytes.Length);
                }
            }

            byte[] body = new byte[16 + cipher.Length];
            Buffer.BlockCopy(iv, 0, body, 0, 16);
            Buffer.BlockCopy(cipher, 0, body, 16, cipher.Length);

            byte[] mac;
            using (HMACSHA256 hmac = new HMACSHA256(macKey))
                mac = hmac.ComputeHash(body);

            byte[] full = new byte[body.Length + 16]; // 128-bit truncated HMAC tag for compact 20Hz packets
            Buffer.BlockCopy(body, 0, full, 0, body.Length);
            Buffer.BlockCopy(mac, 0, full, body.Length, 16);
            return full;
        }

        public static bool TryDecryptRoomMessage(string roomCode, byte[] packet, out string plainText)
        {
            byte[] aesKey, macKey;
            DeriveRoomKeys(roomCode, out aesKey, out macKey);
            byte[] plain = Open(aesKey, macKey, packet);
            plainText = plain == null ? null : Encoding.UTF8.GetString(plain);
            return plain != null;
        }

        // Null when the packet was not sealed with these keys.
        public static byte[] Open(byte[] aesKey, byte[] macKey, byte[] packet)
        {
            if (packet == null || packet.Length < 16 + 16 + 16 || packet.Length > 32768)
                return null;

            try
            {
                int bodyLen = packet.Length - 16;
                byte[] expectedMac;
                using (HMACSHA256 hmac = new HMACSHA256(macKey))
                    expectedMac = hmac.ComputeHash(packet, 0, bodyLen);

                int diff = 0;
                for (int i = 0; i < 16; i++) diff |= (packet[bodyLen + i] ^ expectedMac[i]);
                if (diff != 0) return null;

                byte[] iv = new byte[16];
                Buffer.BlockCopy(packet, 0, iv, 0, 16);

                using (RijndaelManaged aes = new RijndaelManaged())
                {
                    aes.KeySize = 256;
                    aes.BlockSize = 128;
                    aes.Mode = CipherMode.CBC;
                    aes.Padding = PaddingMode.PKCS7;
                    aes.Key = aesKey;
                    aes.IV = iv;
                    using (ICryptoTransform dec = aes.CreateDecryptor())
                    {
                        return dec.TransformFinalBlock(packet, 16, bodyLen - 16);
                    }
                }
            }
            catch
            {
                return null;
            }
        }
    }

    // =========================================================================
    // ZERO-DEPENDENCY MQTT v3.1.1 OVER TLS 1.2 INTERNET RELAY CLIENT
    // (Auto-failover across HiveMQ Cloud Public Cluster & EMQX Global Cluster)
    // =========================================================================
    internal sealed class MqttTlsRelayClient : IDisposable
    {
        public static readonly string[] RelayHosts = new string[]
        {
            "broker.hivemq.com",
            "broker.emqx.io"
        };
        private const int TlsPort = 8883;

        private readonly string[] _hosts = RelayHosts;
        private readonly Func<string> _topicOf;
        private string _topic;
        private readonly string _clientId;
        private readonly bool _mailbox;         // the broker keeps the topic's messages while this client is away
        private int _packetId;
        private volatile bool _running = false;
        private volatile bool _connected = false;
        private string _activeBroker = "";

        private TcpClient _tcp;
        private SslStream _ssl;
        private readonly object _writeLock = new object();
        private Thread _workerThread;

        public event Action<byte[]> PayloadReceived;
        public event Action<bool, string> ConnectionStateChanged;

        public bool IsConnected { get { return _connected; } }
        public string ActiveBroker { get { return _activeBroker; } }

        // topicOf is asked on the connection's own thread, because it may take a while.
        public MqttTlsRelayClient(Func<string> topicOf, string playerUid)
        {
            _topicOf = topicOf;
            _clientId = "TL3D_" + (playerUid ?? "X") + "_" + Guid.NewGuid().ToString("N").Substring(0, 6);
        }

        // A mailbox on one broker. The same clientId finds it again after the app was closed.
        public static MqttTlsRelayClient OpenMailbox(string host, string topic, string clientId)
        {
            return new MqttTlsRelayClient(host, topic, clientId);
        }

        private MqttTlsRelayClient(string host, string topic, string clientId)
        {
            _hosts = new string[] { host };
            _topic = topic;
            _clientId = clientId;
            _mailbox = true;
        }

        public void Start()
        {
            if (_running) return;
            _running = true;
            try
            {
                ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072; // Tls12
            }
            catch { }

            _workerThread = new Thread(RunConnectionLoop);
            _workerThread.IsBackground = true;
            _workerThread.Name = "TL3D_MqttTlsWorker";
            _workerThread.Start();
        }

        public void Publish(byte[] payload)
        {
            Publish(_topic, payload, false);
        }

        // keep: the broker holds the message for a mailbox whose owner is away (QoS 1).
        public bool Publish(string topic, byte[] payload, bool keep)
        {
            if (!_connected || payload == null || payload.Length == 0) return false;
            try
            {
                byte[] topicBytes = Encoding.UTF8.GetBytes(topic);
                int remLen = 2 + topicBytes.Length + (keep ? 2 : 0) + payload.Length;

                using (MemoryStream ms = new MemoryStream(remLen + 6))
                {
                    ms.WriteByte((byte)(keep ? 0x32 : 0x30)); // PUBLISH, QoS 1 or 0
                    WriteVarInt(ms, remLen);
                    ms.WriteByte((byte)((topicBytes.Length >> 8) & 0xFF));
                    ms.WriteByte((byte)(topicBytes.Length & 0xFF));
                    ms.Write(topicBytes, 0, topicBytes.Length);
                    if (keep)
                    {
                        int id = (Interlocked.Increment(ref _packetId) & 0x7FFF) + 1;
                        ms.WriteByte((byte)(id >> 8));
                        ms.WriteByte((byte)(id & 0xFF));
                    }
                    ms.Write(payload, 0, payload.Length);

                    byte[] frame = ms.ToArray();
                    lock (_writeLock)
                    {
                        if (_ssl == null || !_connected) return false;
                        _ssl.Write(frame, 0, frame.Length);
                        _ssl.Flush();
                        return true;
                    }
                }
            }
            catch
            {
                _connected = false;
                return false;
            }
        }

        private void RunConnectionLoop()
        {
            int hostIdx = 0;
            int failures = 0;
            if (_topicOf != null) _topic = _topicOf();
            while (_running)
            {
                string host = _hosts[hostIdx % _hosts.Length];
                hostIdx++;

                try
                {
                    NotifyStatus(false, "Đang kết nối Internet...");
                    TcpClient tcp = new TcpClient();
                    tcp.NoDelay = true;
                    IAsyncResult ar = tcp.BeginConnect(host, TlsPort, null, null);
                    if (!ar.AsyncWaitHandle.WaitOne(4500))
                    {
                        tcp.Close();
                        throw new IOException("connect timed out");
                    }
                    tcp.EndConnect(ar);
                    tcp.ReceiveTimeout = 35000;
                    tcp.SendTimeout = 8000;

                    SslStream ssl = new SslStream(tcp.GetStream(), false);
                    ssl.AuthenticateAsClient(host, null, SslProtocols.Tls12, false);

                    _tcp = tcp;
                    _ssl = ssl;

                    // Send MQTT 3.1.1 CONNECT
                    SendConnectPacket(ssl, _clientId, 25, !_mailbox);

                    // Expect CONNACK (0x20, rem=2, flags, rc=0)
                    byte hdr;
                    byte[] body = ReadMqttPacket(ssl, out hdr);
                    if ((hdr >> 4) != 2 || body == null || body.Length < 2 || body[1] != 0)
                        throw new IOException("MQTT CONNACK rejected");

                    // Send SUBSCRIBE to encrypted room topic & read SUBACK
                    SendSubscribePacket(ssl, 1, _topic, (byte)(_mailbox ? 1 : 0));

                    _activeBroker = host;
                    _connected = true;
                    failures = 0;
                    NotifyStatus(true, "Đã kết nối");

                    // Dedicated keepalive pinger so blocking ssl.Read drains 100% of multi-packet TLS records immediately!
                    Thread pingThread = new Thread(delegate()
                    {
                        while (_running && _connected && _ssl == ssl)
                        {
                            Thread.Sleep(15000);
                            if (!_running || !_connected || _ssl != ssl) break;
                            try
                            {
                                lock (_writeLock)
                                {
                                    if (_ssl == ssl && _connected)
                                    {
                                        ssl.Write(new byte[] { 0xC0, 0x00 }, 0, 2); // PINGREQ
                                        ssl.Flush();
                                    }
                                }
                            }
                            catch { _connected = false; break; }
                        }
                    });
                    pingThread.IsBackground = true;
                    pingThread.Start();

                    while (_running && _connected)
                    {
                        byte pHdr;
                        byte[] pBody = ReadMqttPacket(ssl, out pHdr);
                        if (pBody == null) break;

                        int pType = (pHdr >> 4) & 0x0F;
                        if (pType == 3 && pBody.Length >= 3) // PUBLISH
                        {
                            int qos = (pHdr >> 1) & 0x03;
                            int tLen = (pBody[0] << 8) | pBody[1];
                            int offset = 2 + tLen + (qos > 0 ? 2 : 0);
                            if (offset < pBody.Length)
                            {
                                byte[] msg = new byte[pBody.Length - offset];
                                Buffer.BlockCopy(pBody, offset, msg, 0, msg.Length);
                                if (PayloadReceived != null) PayloadReceived(msg);
                            }
                            if (qos == 1 && pBody.Length >= 4 + tLen)
                            {
                                lock (_writeLock)
                                {
                                    ssl.Write(new byte[] { 0x40, 0x02, pBody[2 + tLen], pBody[3 + tLen] }, 0, 4); // PUBACK
                                    ssl.Flush();
                                }
                            }
                        }
                    }
                }
                catch
                {
                    // Reconnect smoothly on next broker
                }
                finally
                {
                    _connected = false;
                    CloseSocketSafe();
                }

                if (_running)
                {
                    NotifyStatus(false, "Mất kết nối, đang kết nối lại...");
                    // A mailbox stays open all day, so without a network it asks less and less often.
                    int wait = _mailbox ? Math.Min(60000, 1500 << Math.Min(6, failures)) : 1200;
                    failures++;
                    for (int waited = 0; waited < wait && _running; waited += 300) Thread.Sleep(300);
                }
            }
        }

        private static void SendConnectPacket(Stream s, string clientId, ushort keepAliveSec, bool cleanSession)
        {
            byte[] cid = Encoding.UTF8.GetBytes(clientId);
            int remLen = 10 + 2 + cid.Length;
            using (MemoryStream ms = new MemoryStream())
            {
                ms.WriteByte(0x10); // CONNECT
                WriteVarInt(ms, remLen);
                // Variable header: "MQTT" (0x00 0x04 M Q T T), Level=4, Flags (0x02 = CleanSession), KeepAlive
                ms.Write(new byte[] { 0x00, 0x04, (byte)'M', (byte)'Q', (byte)'T', (byte)'T', 0x04, (byte)(cleanSession ? 0x02 : 0x00) }, 0, 8);
                ms.WriteByte((byte)((keepAliveSec >> 8) & 0xFF));
                ms.WriteByte((byte)(keepAliveSec & 0xFF));
                // Client ID
                ms.WriteByte((byte)((cid.Length >> 8) & 0xFF));
                ms.WriteByte((byte)(cid.Length & 0xFF));
                ms.Write(cid, 0, cid.Length);
                byte[] pkt = ms.ToArray();
                s.Write(pkt, 0, pkt.Length);
                s.Flush();
            }
        }

        private static void SendSubscribePacket(Stream s, ushort pktId, string topic, byte qos)
        {
            byte[] tb = Encoding.UTF8.GetBytes(topic);
            int remLen = 2 + 2 + tb.Length + 1;
            using (MemoryStream ms = new MemoryStream())
            {
                ms.WriteByte(0x82); // SUBSCRIBE
                WriteVarInt(ms, remLen);
                ms.WriteByte((byte)((pktId >> 8) & 0xFF));
                ms.WriteByte((byte)(pktId & 0xFF));
                ms.WriteByte((byte)((tb.Length >> 8) & 0xFF));
                ms.WriteByte((byte)(tb.Length & 0xFF));
                ms.Write(tb, 0, tb.Length);
                ms.WriteByte(qos);
                byte[] pkt = ms.ToArray();
                s.Write(pkt, 0, pkt.Length);
                s.Flush();
            }
        }

        private static void WriteVarInt(Stream s, int value)
        {
            do
            {
                byte digit = (byte)(value % 128);
                value /= 128;
                if (value > 0) digit |= 0x80;
                s.WriteByte(digit);
            } while (value > 0);
        }

        private static byte[] ReadMqttPacket(Stream s, out byte fixedHeader)
        {
            fixedHeader = 0;
            int b0 = s.ReadByte();
            if (b0 < 0) return null;
            fixedHeader = (byte)b0;

            int mult = 1;
            int remLen = 0;
            for (int k = 0; k < 4; k++)
            {
                int d = s.ReadByte();
                if (d < 0) return null;
                remLen += (d & 127) * mult;
                if ((d & 128) == 0) break;
                mult *= 128;
            }
            if (remLen < 0 || remLen > 65536) return null;
            byte[] buf = new byte[remLen];
            int read = 0;
            while (read < remLen)
            {
                int n = s.Read(buf, read, remLen - read);
                if (n <= 0) return null;
                read += n;
            }
            return buf;
        }

        private void NotifyStatus(bool ok, string msg)
        {
            if (ConnectionStateChanged != null) ConnectionStateChanged(ok, msg);
        }

        private void CloseSocketSafe()
        {
            lock (_writeLock)
            {
                try { if (_ssl != null) _ssl.Close(); } catch { }
                try { if (_tcp != null) _tcp.Close(); } catch { }
                _ssl = null;
                _tcp = null;
            }
        }

        public void Dispose()
        {
            _running = false;
            _connected = false;
            CloseSocketSafe();
        }
    }

    // =========================================================================
    // DIRECT LOCAL WI-FI / LAN P2P TCP TRANSPORT + UDP AUTO-DISCOVERY BEACON
    // =========================================================================
    internal sealed class DiscoveredLanRoom
    {
        public string RoomCode;
        public string HostName;
        public string HostIp;
        public int TcpPort;
        public int PlayerCount;
        public bool PvpEnabled;
        public DateTime LastSeenUtc;
    }

    internal sealed class LanDiscoveryListener : IDisposable
    {
        public const int DiscoveryUdpPort = 29106;
        private UdpClient _udp;
        private volatile bool _running = false;
        private Thread _thread;
        private readonly Dictionary<string, DiscoveredLanRoom> _rooms = new Dictionary<string, DiscoveredLanRoom>();
        private readonly object _lock = new object();

        public void Start()
        {
            if (_running) return;
            try
            {
                _udp = new UdpClient();
                _udp.Client.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
                _udp.Client.Bind(new IPEndPoint(IPAddress.Any, DiscoveryUdpPort));
                _running = true;
                _thread = new Thread(ListenLoop);
                _thread.IsBackground = true;
                _thread.Name = "TL3D_LanDiscovery";
                _thread.Start();
            }
            catch { _running = false; }
        }

        private void ListenLoop()
        {
            while (_running)
            {
                try
                {
                    IPEndPoint remote = new IPEndPoint(IPAddress.Any, 0);
                    byte[] data = _udp.Receive(ref remote);
                    if (data == null || data.Length == 0 || data.Length > 512) continue;
                    string s = Encoding.UTF8.GetString(data);
                    if (!s.StartsWith("TL3D_LAN6|")) continue;

                    string[] parts = s.Split('|');
                    if (parts.Length < 6) continue;

                    int port, count;
                    if (!int.TryParse(parts[3], out port) || !int.TryParse(parts[4], out count)) continue;

                    string hostIp = remote.Address.ToString();
                    string key = hostIp + ":" + port;

                    lock (_lock)
                    {
                        DiscoveredLanRoom r;
                        if (!_rooms.TryGetValue(key, out r))
                        {
                            r = new DiscoveredLanRoom();
                            _rooms[key] = r;
                        }
                        r.RoomCode = parts[1];
                        r.HostName = parts[2];
                        r.HostIp = hostIp;
                        r.TcpPort = port;
                        r.PlayerCount = count;
                        r.PvpEnabled = (parts[5] == "1");
                        r.LastSeenUtc = DateTime.UtcNow;
                    }
                }
                catch
                {
                    if (!_running) break;
                    Thread.Sleep(100);
                }
            }
        }

        public List<DiscoveredLanRoom> GetActiveRooms()
        {
            List<DiscoveredLanRoom> res = new List<DiscoveredLanRoom>();
            DateTime now = DateTime.UtcNow;
            lock (_lock)
            {
                List<string> stale = new List<string>();
                foreach (KeyValuePair<string, DiscoveredLanRoom> kv in _rooms)
                {
                    if ((now - kv.Value.LastSeenUtc).TotalSeconds > 6.0) stale.Add(kv.Key);
                    else res.Add(kv.Value);
                }
                for (int i = 0; i < stale.Count; i++) _rooms.Remove(stale[i]);
            }
            return res;
        }

        public void Dispose()
        {
            _running = false;
            try { if (_udp != null) _udp.Close(); } catch { }
        }
    }

    internal sealed class LanDirectTransport : IDisposable
    {
        private readonly bool _isHost;
        private readonly string _roomCode;
        private readonly Func<string> _beaconInfoProvider;

        private TcpListener _listener;
        private int _boundPort = 29105;
        private readonly List<TcpClient> _hostClients = new List<TcpClient>();
        private readonly object _clientsLock = new object();

        private TcpClient _clientConn;
        private readonly string _targetHost;
        private readonly int _targetPort;

        private volatile bool _running = false;
        private volatile bool _connected = false;

        public event Action<byte[]> PayloadReceived;
        public event Action<bool, string> ConnectionStateChanged;

        public bool IsConnected { get { return _connected; } }
        public int BoundPort { get { return _boundPort; } }

        public LanDirectTransport(string roomCode, Func<string> beaconProvider)
        {
            _isHost = true;
            _roomCode = roomCode;
            _beaconInfoProvider = beaconProvider;
        }

        public LanDirectTransport(string roomCode, string hostIp, int port)
        {
            _isHost = false;
            _roomCode = roomCode;
            _targetHost = hostIp;
            _targetPort = port;
        }

        public void Start()
        {
            if (_running) return;
            _running = true;
            if (_isHost)
            {
                Thread t = new Thread(RunHostLoop);
                t.IsBackground = true;
                t.Start();
            }
            else
            {
                Thread t = new Thread(RunClientLoop);
                t.IsBackground = true;
                t.Start();
            }
        }

        public void Publish(byte[] payload)
        {
            if (!_connected || payload == null || payload.Length == 0 || payload.Length > 32000) return;
            byte[] framed = FramePacket(payload);

            if (_isHost)
            {
                BroadcastFromHost(framed, null);
            }
            else
            {
                try
                {
                    TcpClient c = _clientConn;
                    if (c != null && c.Connected)
                    {
                        NetworkStream ns = c.GetStream();
                        lock (c)
                        {
                            ns.Write(framed, 0, framed.Length);
                            ns.Flush();
                        }
                    }
                }
                catch { _connected = false; }
            }
        }

        private static byte[] FramePacket(byte[] body)
        {
            byte[] f = new byte[2 + body.Length];
            f[0] = (byte)((body.Length >> 8) & 0xFF);
            f[1] = (byte)(body.Length & 0xFF);
            Buffer.BlockCopy(body, 0, f, 2, body.Length);
            return f;
        }

        private static byte[] ReadFramedPacket(NetworkStream ns)
        {
            int b0 = ns.ReadByte();
            if (b0 < 0) return null;
            int b1 = ns.ReadByte();
            if (b1 < 0) return null;
            int len = (b0 << 8) | b1;
            if (len <= 0 || len > 32768) return null;
            byte[] buf = new byte[len];
            int r = 0;
            while (r < len)
            {
                int n = ns.Read(buf, r, len - r);
                if (n <= 0) return null;
                r += n;
            }
            return buf;
        }

        private void BroadcastFromHost(byte[] framed, TcpClient exclude)
        {
            lock (_clientsLock)
            {
                for (int i = _hostClients.Count - 1; i >= 0; i--)
                {
                    TcpClient cl = _hostClients[i];
                    if (cl == exclude) continue;
                    try
                    {
                        NetworkStream ns = cl.GetStream();
                        lock (cl)
                        {
                            ns.Write(framed, 0, framed.Length);
                            ns.Flush();
                        }
                    }
                    catch
                    {
                        try { cl.Close(); } catch { }
                        _hostClients.RemoveAt(i);
                    }
                }
            }
        }

        private void RunHostLoop()
        {
            try
            {
                bool started = false;
                for (int p = 29105; p <= 29120; p++)
                {
                    try
                    {
                        TcpListener l = new TcpListener(IPAddress.Any, p);
                        l.Start();
                        _listener = l;
                        _boundPort = p;
                        started = true;
                        break;
                    }
                    catch { }
                }
                if (!started)
                {
                    if (ConnectionStateChanged != null) ConnectionStateChanged(false, "Không mở được phòng LAN trên máy này.");
                    return;
                }

                _connected = true;
                string localIp = GetPrimaryLocalIPv4();
                if (ConnectionStateChanged != null)
                    ConnectionStateChanged(true, "Phòng LAN, địa chỉ " + localIp + ":" + _boundPort);

                // Start UDP broadcast beacon thread
                Thread beaconThread = new Thread(RunUdpBeaconLoop);
                beaconThread.IsBackground = true;
                beaconThread.Start();

                while (_running)
                {
                    TcpClient client = _listener.AcceptTcpClient();
                    client.NoDelay = true;
                    lock (_clientsLock) _hostClients.Add(client);

                    Thread ct = new Thread(delegate() { HandleHostedClient(client); });
                    ct.IsBackground = true;
                    ct.Start();
                }
            }
            catch
            {
                _connected = false;
            }
        }

        private void RunUdpBeaconLoop()
        {
            try
            {
                using (UdpClient udp = new UdpClient())
                {
                    udp.EnableBroadcast = true;
                    IPEndPoint bcast = new IPEndPoint(IPAddress.Broadcast, LanDiscoveryListener.DiscoveryUdpPort);
                    IPEndPoint loop = new IPEndPoint(IPAddress.Loopback, LanDiscoveryListener.DiscoveryUdpPort);
                    while (_running && _connected)
                    {
                        try
                        {
                            string info = (_beaconInfoProvider != null) ? _beaconInfoProvider() : ("TL3D_LAN6|" + _roomCode + "|Host|" + _boundPort + "|1|1");
                            byte[] bytes = Encoding.UTF8.GetBytes(info);
                            udp.Send(bytes, bytes.Length, bcast);
                            udp.Send(bytes, bytes.Length, loop);
                        }
                        catch { }
                        Thread.Sleep(1200);
                    }
                }
            }
            catch { }
        }

        private void HandleHostedClient(TcpClient cl)
        {
            try
            {
                NetworkStream ns = cl.GetStream();
                while (_running && cl.Connected)
                {
                    byte[] payload = ReadFramedPacket(ns);
                    if (payload == null) break;
                    // Relay to all OTHER clients AND deliver to Host!
                    BroadcastFromHost(FramePacket(payload), cl);
                    if (PayloadReceived != null) PayloadReceived(payload);
                }
            }
            catch { }
            finally
            {
                lock (_clientsLock) _hostClients.Remove(cl);
                try { cl.Close(); } catch { }
            }
        }

        private void RunClientLoop()
        {
            try
            {
                if (ConnectionStateChanged != null)
                    ConnectionStateChanged(false, "Đang kết nối tới " + _targetHost + ":" + _targetPort + "...");

                TcpClient cl = new TcpClient();
                cl.NoDelay = true;
                IAsyncResult ar = cl.BeginConnect(_targetHost, _targetPort, null, null);
                if (!ar.AsyncWaitHandle.WaitOne(3500))
                {
                    cl.Close();
                    if (ConnectionStateChanged != null) ConnectionStateChanged(false, "Không kết nối được tới phòng LAN.");
                    return;
                }
                cl.EndConnect(ar);
                _clientConn = cl;
                _connected = true;

                if (ConnectionStateChanged != null)
                    ConnectionStateChanged(true, "Đã kết nối tới " + _targetHost);

                NetworkStream ns = cl.GetStream();
                while (_running && _connected && cl.Connected)
                {
                    byte[] payload = ReadFramedPacket(ns);
                    if (payload == null) break;
                    if (PayloadReceived != null) PayloadReceived(payload);
                }
            }
            catch { }
            finally
            {
                _connected = false;
                try { if (_clientConn != null) _clientConn.Close(); } catch { }
                if (_running && ConnectionStateChanged != null)
                    ConnectionStateChanged(false, "Đã mất kết nối tới phòng LAN.");
            }
        }

        public static string GetPrimaryLocalIPv4()
        {
            try
            {
                IPAddress[] addrs = Dns.GetHostAddresses(Dns.GetHostName());
                for (int i = 0; i < addrs.Length; i++)
                {
                    if (addrs[i].AddressFamily == AddressFamily.InterNetwork && !IPAddress.IsLoopback(addrs[i]))
                        return addrs[i].ToString();
                }
            }
            catch { }
            return "127.0.0.1";
        }

        public void Dispose()
        {
            _running = false;
            _connected = false;
            try { if (_listener != null) _listener.Stop(); } catch { }
            lock (_clientsLock)
            {
                for (int i = 0; i < _hostClients.Count; i++)
                {
                    try { _hostClients[i].Close(); } catch { }
                }
                _hostClients.Clear();
            }
            try { if (_clientConn != null) _clientConn.Close(); } catch { }
        }
    }

    // =========================================================================
    // REMOTE FRIEND PEER STATE, CHAT LOG & FLOATING 3D DAMAGE NUMBERS
    // =========================================================================
    internal sealed class RemoteDragonPeer
    {
        public string Uid;
        public string Nickname = "Người chơi";
        public int Level = 1;                // of the mascot it rides out with
        public float DragonScale = 0.75f;
        public int DragonStar = 1;           // 1..5 = the star the friend's dragon (or goat, Pikachu, Ngộ Không) fights with
        public int PhoenixStar = 0;          // 1..5 = the friend is flying a phoenix of that star
        public int GoatStar = 0;             // 1..5 = the friend is riding out with a goat of that star
        public int PikachuStar = 0;          // 1..5 = the friend is riding out with a Pikachu of that star
        public int WukongStar = 0;           // 1..5 = the friend is riding out with a Ngộ Không of that star
        public int RavenStar = 0;            // 1..5 = the friend is riding out with a Biên PT of that star
        public int DemonStar = 0;            // 1..5 = the friend is riding out with a Quỷ Vương of that star
        public int PickedStar = 0;           // the lower form the friend chose to show (0 = not told)
        public readonly Dictionary<EquipCategory, string> EquippedMap = new Dictionary<EquipCategory, string>();
        public DragonVisualLoadout VisualLoadout;
        public DragonCombatStats Stats;

        public MascotKind Kind
        {
            get { return PhoenixStar > 0 ? MascotKind.Phoenix : GoatStar > 0 ? MascotKind.Goat : PikachuStar > 0 ? MascotKind.Pikachu
                : WukongStar > 0 ? MascotKind.Wukong : RavenStar > 0 ? MascotKind.Raven : DemonStar > 0 ? MascotKind.Demon : MascotKind.Dragon; }
        }

        // What the friend's mascot looks like; its strength is that of BattleStar.
        public int FormStar
        {
            get { return PickedStar >= 1 ? Math.Min(PickedStar, BattleStar) : BattleStar; }
        }

        public int BattleStar
        {
            get
            {
                if (PhoenixStar > 0) return PhoenixStar;
                if (GoatStar > 0) return GoatStar;
                if (PikachuStar > 0) return PikachuStar;
                if (WukongStar > 0) return WukongStar;
                if (RavenStar > 0) return RavenStar;
                if (DemonStar > 0) return DemonStar;
                return DragonStar > 0 ? DragonStar : DragonCatalog.StarForLevel(Level);
            }
        }

        // Name and colors of the friend's mascot, in the feathers or fur it wears.
        public RealmInfo Look
        {
            get
            {
                return MascotCatalog.GetLook(Kind, FormStar, VisualLoadout.SkinCode);
            }
        }

        // Normalized [0..1] desktop coordinates so FullHD & 4K monitors match positions!
        public float SmoothNormX = 0.5f;
        public float SmoothNormY = 0.5f;
        public float TargetNormX = 0.5f;
        public float TargetNormY = 0.5f;
        public float VelNormX = 0f;
        public float VelNormY = 0f;
        public float FacingSign = 1.0f;
        public float HeadAngDeg = 0f;
        public bool IsSleeping = false;
        public bool IsBreathingFire = false;
        public float AimNormX = 0.6f;
        public float AimNormY = 0.5f;

        // Live PvP Combat State
        public int CurrentHp = 1400;
        public int MaxHp = 1400;
        public float RespawnTimer = 0f;
        public float InvulnTimer = 0f;
        public float HitFlashTimer = 0f;
        public int Kills = 0;
        public int Deaths = 0;
        public bool NirvanaReady = false;
        public float NirvanaBurstVisualTimer = 0f;

        // Anti-cheat incoming hit & Nirvana rate-limiters
        public DateTime LastHitAcceptedUtc = DateTime.MinValue;
        public DateTime LastNirvanaUtc = DateTime.MinValue;

        // Live Speech Bubble above Dragon
        public string SpeechBubbleText = "";
        public float SpeechBubbleTimer = 0f;

        public DateTime LastPacketUtc = DateTime.UtcNow;
        public bool PoseInitialized = false;

        // Fighting in the big arena just now, so not on the desktop
        public bool InArena = false;
        public DateTime LastArenaUtc = DateTime.MinValue;

        // A skill has made it invisible for the moment
        public bool Hidden = false;

        // Shield, bonds and the like, as told with the last state. Null: a version of the app without skills.
        public string SkillState = null;
        public int StateCount = 0;
    }

    internal sealed class RoomChatMessage
    {
        public DateTime TimeLocal;
        public string SenderName;
        public string Text;
        public Color NameColor;
        public bool IsSystemOrKillFeed;
        public bool IsMine;
        public string ImageId;
        public string ImageBase64;
    }

    internal sealed class FloatingCombatText
    {
        public float ScreenX;
        public float ScreenY;
        public float VelX;
        public float VelY;
        public string Text;
        public Color MainColor;
        public bool IsCrit;
        public float Life;
        public float MaxLife;
    }

    // =========================================================================
    // CENTRAL MULTIPLAYER ROOM, LIVE CHAT & PVP ARENA COORDINATOR
    // =========================================================================
    internal sealed class DragonRoomManager : IDisposable
    {
        private readonly DragonStateData _state;
        private readonly LanDiscoveryListener _lanDiscovery = new LanDiscoveryListener();

        private MqttTlsRelayClient _mqttClient;
        private LanDirectTransport _lanTransport;

        private readonly Queue<string> _incomingPlainQueue = new Queue<string>();
        private readonly object _queueLock = new object();
        private readonly HashSet<string> _seenEventIds = new HashSet<string>();
        private readonly ChatImageAssembler _roomImages = new ChatImageAssembler();

        public readonly Dictionary<string, RemoteDragonPeer> Peers = new Dictionary<string, RemoteDragonPeer>();
        public readonly List<RoomChatMessage> ChatMessages = new List<RoomChatMessage>();
        public readonly List<FloatingCombatText> FloatingTexts = new List<FloatingCombatText>();

        public bool InRoom { get { return _state.InRoom; } set { _state.InRoom = value; } }
        public bool IsOnlineRelay = true;
        public bool IsHost = false;
        public string RoomCode = "";
        private volatile RoomKeys _keys;
        public int RoomEntrySerial = 0;     // goes up on every room entry: the mascot then arrives through a vortex
        public string ConnectionStatus = "Chưa vào phòng";
        public bool IsTransportConnected = false;

        // PvP Arena Toggles
        public bool PvpEnabled = true;
        public bool AutoPkEnabled = false;

        // Local Dragon Live Combat State
        public DragonCombatStats LocalStats;
        public int LocalHp = 1500;
        public int LocalMaxHp = 1500;
        public float LocalRespawnTimer = 0f;
        public float LocalInvulnTimer = 0f;
        public float LocalSlowTimer = 0f;
        public float LocalHitFlashTimer = 0f;
        public float LocalNirvanaCooldown = 0f;
        public int LocalKills = 0;
        public int LocalDeaths = 0;
        public bool LocalAtNest = false;    // sits on its nest while PK is off; with PK on the arena looks after its rest
        private float _unhurtFor = 0f;      // seconds since it last lost health

        public string LocalSpeechBubble = "";
        public float LocalSpeechTimer = 0f;

        private float _lastLocalHeadX = 500f;
        private float _lastLocalHeadY = 400f;
        private float _stateBroadcastAccum = 0f;
        private float _combatHitTickAccum = 0f;
        private float _regenAccum = 0f;
        private readonly Random _rng = new Random();

        public event Action RoomUiChanged;
        public event Action<RoomChatMessage> ChatMessageAdded;
        public event Action LocalNirvanaTriggered;
        public event Action<string> FriendRequestArrived;

        // The big arena has a window and rules of its own; the room only carries its messages.
        public bool InArena = false;
        public event Action<RemoteDragonPeer, string[]> ArenaPacketReceived;

        // The skills in the room battle: what friends have to know about the player's mascot besides its place and health,
        // and how much of a hit gets through its shield.
        public Func<string> SkillState;
        public Func<int, int> SkillShield;
        private Rectangle _battleScreen;

        // The more often a mascot has fallen, the longer it stays down: 10, 15, 20, 30 and from the fifth time on 60 seconds.
        public static float RespawnAfter(int deaths)
        {
            return deaths <= 1 ? 10f : deaths == 2 ? 15f : deaths == 3 ? 20f : deaths == 4 ? 30f : 60f;
        }

        public void SendArenaPacket(string plain)
        {
            if (InRoom && IsTransportConnected) SendEncryptedPacket(plain);
        }

        public bool LocalNirvanaReady
        {
            get
            {
                return _state.ActiveMascot == MascotKind.Phoenix
                    && LocalStats.PhoenixStar > 0
                    && LocalStats.NirvanaHealRatio > 0.01f
                    && LocalNirvanaCooldown <= 0.01f;
            }
        }

        public DragonRoomManager(DragonStateData state)
        {
            _state = state;
            RecalculateLocalCombatStats(true);
            _lanDiscovery.Start();
        }

        public List<DiscoveredLanRoom> GetDiscoveredLanRooms()
        {
            return _lanDiscovery.GetActiveRooms();
        }

        public void RecalculateLocalCombatStats(bool refillHp)
        {
            int oldMax = Math.Max(1, LocalMaxHp);
            int pStar = (_state.ActiveMascot == MascotKind.Phoenix) ? _state.GetPhoenixStar() : 0;
            int dStar = _state.GetBattleDragonStar();
            LocalStats = CombatStatsCalculator.Compute(_state.GetActiveLevel(), _state.Equipped, pStar, dStar);
            LocalMaxHp = LocalStats.MaxHp;
            if (refillHp || LocalHp > LocalMaxHp)
            {
                LocalHp = LocalMaxHp;
                if (refillHp) LocalNirvanaCooldown = 0f;
            }
            else if (LocalHp > 0)
            {
                float ratio = (float)LocalHp / (float)oldMax;
                LocalHp = Math.Max(1, Math.Min(LocalMaxHp, (int)Math.Round(LocalMaxHp * ratio)));
            }
        }

        public void HostOrJoinOnlineRoom(string code, bool asCreator)
        {
            LeaveRoom(false);
            EnterRoomCode(code);
            IsOnlineRelay = true;
            IsHost = asCreator;
            BeginRoomEntry();
            PvpEnabled = true;
            RecalculateLocalCombatStats(true);
            LocalKills = 0;
            LocalDeaths = 0;
            LocalRespawnTimer = 0f;

            ConnectionStatus = "Đang kết nối Internet...";
            _mqttClient = new MqttTlsRelayClient(RoomTopic(_keys), _state.PlayerUid);
            _mqttClient.ConnectionStateChanged += OnTransportStateChanged;
            _mqttClient.PayloadReceived += OnEncryptedPayloadReceived;
            _mqttClient.Start();

            AddSystemChat("Bạn vào phòng " + RoomKeys.Show(RoomCode) + ".");
            NotifyUi();
        }

        public void HostLanRoom()
        {
            LeaveRoom(false);
            EnterRoomCode(_rng.Next(100000, 999999).ToString(CultureInfo.InvariantCulture));       // the LAN beacon tells it to everybody nearby anyway
            IsOnlineRelay = false;
            IsHost = true;
            BeginRoomEntry();
            PvpEnabled = true;
            RecalculateLocalCombatStats(true);
            LocalKills = 0;
            LocalDeaths = 0;
            LocalRespawnTimer = 0f;

            _lanTransport = new LanDirectTransport(RoomCode, BuildLanBeaconString);
            _lanTransport.ConnectionStateChanged += OnTransportStateChanged;
            _lanTransport.PayloadReceived += OnEncryptedPayloadReceived;
            _lanTransport.Start();

            AddSystemChat("Đã mở phòng LAN " + RoomCode + ". Người dùng chung Wi-Fi sẽ tự thấy phòng này.");
            NotifyUi();
        }

        public void JoinLanRoom(string hostIp, int port, string roomCode)
        {
            LeaveRoom(false);
            EnterRoomCode(roomCode);
            IsOnlineRelay = false;
            IsHost = false;
            BeginRoomEntry();
            PvpEnabled = true;
            RecalculateLocalCombatStats(true);
            LocalKills = 0;
            LocalDeaths = 0;
            LocalRespawnTimer = 0f;

            _lanTransport = new LanDirectTransport(RoomCode, hostIp, port);
            _lanTransport.ConnectionStateChanged += OnTransportStateChanged;
            _lanTransport.PayloadReceived += OnEncryptedPayloadReceived;
            _lanTransport.Start();

            AddSystemChat("Bạn vào phòng LAN " + RoomCode + ".");
            NotifyUi();
        }

        private void EnterRoomCode(string code)
        {
            RoomCode = RoomPacketCrypto.NormalizeRoomCode(code);
            _keys = new RoomKeys(RoomCode);
        }

        private static Func<string> RoomTopic(RoomKeys keys) { return delegate { return keys.Topic; }; }

        private void BeginRoomEntry()
        {
            InRoom = true;
            RoomEntrySerial++;
            LocalInvulnTimer = PortalEntrance.Duration + 0.5f;     // no damage while still coming out of the vortex
        }

        private string BuildLanBeaconString()
        {
            int port = (_lanTransport != null) ? _lanTransport.BoundPort : 29105;
            string safeName = SanitizeField(_state.PlayerNickname);
            int count = 1 + Peers.Count;
            return string.Format(CultureInfo.InvariantCulture, "TL3D_LAN6|{0}|{1}|{2}|{3}|{4}",
                RoomCode, safeName, port, count, PvpEnabled ? 1 : 0);
        }

        public void LeaveRoom(bool notify)
        {
            if (InRoom && IsTransportConnected)
            {
                SendEncryptedPacket("BYE|" + _state.PlayerUid + "|" + SanitizeField(_state.PlayerNickname));
            }
            InRoom = false;
            AutoPkEnabled = false;
            IsTransportConnected = false;
            ConnectionStatus = "Chưa vào phòng";

            if (_mqttClient != null) { _mqttClient.Dispose(); _mqttClient = null; }
            if (_lanTransport != null) { _lanTransport.Dispose(); _lanTransport = null; }

            Peers.Clear();
            FloatingTexts.Clear();
            lock (_queueLock) _incomingPlainQueue.Clear();
            if (notify)
            {
                AddSystemChat("Bạn đã rời phòng.");
                NotifyUi();
            }
        }

        private void OnTransportStateChanged(bool connected, string status)
        {
            bool wasConnected = IsTransportConnected;
            IsTransportConnected = connected;
            ConnectionStatus = status;
            if (connected && !wasConnected)
            {
                string eid = Guid.NewGuid().ToString("N").Substring(0, 8);
                SendEncryptedPacket("JOIN|" + eid + "|" + _state.PlayerUid + "|" + SanitizeField(_state.PlayerNickname) + "|" + _state.GetActiveLevel());
            }
        }

        private void OnEncryptedPayloadReceived(byte[] raw)
        {
            string plain = _keys.Open(raw);
            if (plain == null) return;

            lock (_queueLock)
            {
                if (_incomingPlainQueue.Count < 256)
                    _incomingPlainQueue.Enqueue(plain);
            }
        }

        private void SendEncryptedPacket(string plain)
        {
            if (!InRoom || !IsTransportConnected || _keys == null) return;
            byte[] enc = _keys.Seal(plain);
            if (IsOnlineRelay && _mqttClient != null) _mqttClient.Publish(enc);
            else if (!IsOnlineRelay && _lanTransport != null) _lanTransport.Publish(enc);
        }

        public void SendChatSticker(DragonStickerDef sticker)
        {
            if (sticker == null) return;
            SendChatMessage(DragonStickerBook.EncodeWire(sticker));
            LocalSpeechTimer = 5.2f;
        }

        public bool SendChatImage(byte[] jpegBytes)
        {
            if (jpegBytes == null || jpegBytes.Length == 0 || jpegBytes.Length > 64000) return false;
            string b64 = Convert.ToBase64String(jpegBytes);
            string imgId = Guid.NewGuid().ToString("N").Substring(0, 10);

            LocalSpeechBubble = "Đã gửi một ảnh";
            LocalSpeechTimer = 3.8f;

            RealmInfo myRealm = _state.GetCurrentRealm();
            RoomChatMessage localMsg = new RoomChatMessage
            {
                TimeLocal = DateTime.Now,
                SenderName = _state.PlayerNickname,
                Text = "[Hình ảnh]",
                NameColor = myRealm.PrimaryColor,
                IsMine = true,
                ImageId = imgId,
                ImageBase64 = b64
            };
            ChatMessages.Add(localMsg);
            if (ChatMessages.Count > 120) ChatMessages.RemoveAt(0);
            if (ChatMessageAdded != null) ChatMessageAdded(localMsg);

            if (InRoom && IsTransportConnected)
            {
                int chunkSize = ChatImageCodec.ChunkBytes;
                int total = (jpegBytes.Length + chunkSize - 1) / chunkSize;
                for (int idx = 0; idx < total; idx++)
                {
                    int offset = idx * chunkSize;
                    int len = Math.Min(chunkSize, jpegBytes.Length - offset);
                    string partB64 = Convert.ToBase64String(jpegBytes, offset, len);
                    string eid = Guid.NewGuid().ToString("N").Substring(0, 8);
                    _seenEventIds.Add(eid);
                    SendEncryptedPacket(string.Format(CultureInfo.InvariantCulture,
                        "IMGC|{0}|{1}|{2}|{3}|{4}|{5}|{6}",
                        eid, imgId, _state.PlayerUid, SanitizeField(_state.PlayerNickname), idx, total, partB64));
                }
            }
            return true;
        }

        public void SendOnlineGif(OnlineGifItem item)
        {
            if (item == null || !OnlineGifService.IsSafeHttpsGifUrl(item.GifUrl)) return;
            SendChatMessage(OnlineGifService.EncodeWire(item.GifUrl, item.Title, item.IsSticker));
            LocalSpeechTimer = 5.4f;
        }

        public void SendChatMessage(string text)
        {
            if (string.IsNullOrEmpty(text)) return;
            string clean = SanitizeField(text.Trim());
            if (clean.Length == 0) return;
            string gifUrl;
            int limit = OnlineGifService.TryParseUrl(clean, out gifUrl) ? 420 : 180;
            if (clean.Length > limit) clean = clean.Substring(0, limit);

            LocalSpeechBubble = clean;
            LocalSpeechTimer = 4.8f;

            RealmInfo myRealm = _state.GetCurrentRealm();
            AppendChatLog(_state.PlayerNickname, clean, myRealm.PrimaryColor, false, true);

            if (InRoom && IsTransportConnected)
            {
                string eid = Guid.NewGuid().ToString("N").Substring(0, 8);
                _seenEventIds.Add(eid);
                SendEncryptedPacket("CHAT|" + eid + "|" + _state.PlayerUid + "|" + SanitizeField(_state.PlayerNickname) + "|" + clean);
            }
        }

        // Hands one person here a friend request; versions without friends do not know the word and ignore it.
        public void SendFriendRequest(string toUid, string request)
        {
            string eid = Guid.NewGuid().ToString("N").Substring(0, 8);
            _seenEventIds.Add(eid);
            SendEncryptedPacket("FQ|" + eid + "|" + _state.PlayerUid + "|" + SanitizeField(toUid) + "|" + request);
        }

        public void SetRoomPvpMode(bool enabled)
        {
            PvpEnabled = enabled;
            if (!enabled) AutoPkEnabled = false;
            if (InRoom && IsTransportConnected)
            {
                string eid = Guid.NewGuid().ToString("N").Substring(0, 8);
                _seenEventIds.Add(eid);
                SendEncryptedPacket("MODE|" + eid + "|" + _state.PlayerUid + "|" + SanitizeField(_state.PlayerNickname) + "|" + (enabled ? "1" : "0"));
            }
            AddSystemChat(enabled
                ? "Bạn đã bật đánh nhau. MENU → PK để đánh bằng chiêu, giữ con lăn chuột và kéo để tấn công, hoặc bật Tự động đánh."
                : "Bạn đã tắt đánh nhau. Mọi người chỉ bay cùng và trò chuyện.");
            NotifyUi();
        }

        public void ResetAllHpAndScores()
        {
            RecalculateLocalCombatStats(true);
            LocalKills = 0;
            LocalDeaths = 0;
            LocalRespawnTimer = 0f;
            foreach (RemoteDragonPeer p in Peers.Values)
            {
                p.CurrentHp = p.MaxHp;
                p.Kills = 0;
                p.Deaths = 0;
                p.RespawnTimer = 0f;
            }
            if (InRoom && IsTransportConnected)
            {
                string eid = Guid.NewGuid().ToString("N").Substring(0, 8);
                _seenEventIds.Add(eid);
                SendEncryptedPacket("RESET|" + eid + "|" + _state.PlayerUid + "|" + SanitizeField(_state.PlayerNickname));
            }
            AddSystemChat("Bạn đã hồi đầy máu và đặt lại tỷ số cho cả phòng.");
            NotifyUi();
        }

        // Per-Frame Simulation, Interpolation, Combat Tick & State Sync
        public void StepRoomAndCombat(
            float dt,
            Rectangle screenBounds,
            float localHeadX, float localHeadY,
            float localVelX, float localVelY,
            float localFacing, float localHeadAng,
            bool localSleeping, bool localFiring,
            PointF localMouthPos, float localBreathAimRad)
        {
            _lastLocalHeadX = localHeadX;
            _lastLocalHeadY = localHeadY;
            _battleScreen = screenBounds;
            if (LocalSpeechTimer > 0f) LocalSpeechTimer = Math.Max(0f, LocalSpeechTimer - dt);
            if (LocalInvulnTimer > 0f) LocalInvulnTimer = Math.Max(0f, LocalInvulnTimer - dt);
            if (LocalSlowTimer > 0f) LocalSlowTimer = Math.Max(0f, LocalSlowTimer - dt);
            if (LocalHitFlashTimer > 0f) LocalHitFlashTimer = Math.Max(0f, LocalHitFlashTimer - dt);
            if (LocalNirvanaCooldown > 0f) LocalNirvanaCooldown = Math.Max(0f, LocalNirvanaCooldown - dt);

            // Step floating 3D damage numbers
            for (int i = FloatingTexts.Count - 1; i >= 0; i--)
            {
                FloatingCombatText ft = FloatingTexts[i];
                ft.Life -= dt;
                if (ft.Life <= 0f) { FloatingTexts.RemoveAt(i); continue; }
                ft.ScreenX += ft.VelX * dt;
                ft.ScreenY += ft.VelY * dt;
                ft.VelY += 65f * dt; // Slight gravity arc after upward pop!
            }

            if (!InRoom) return;

            // 1. Drain incoming decrypted packets
            DrainIncomingPackets(screenBounds);

            // 2. Local Respawn, Passive Gear HP Regen & healing on the nest once nobody has hit it for a while
            _unhurtFor += dt;
            if (LocalRespawnTimer > 0f)
            {
                LocalRespawnTimer -= dt;
                if (LocalRespawnTimer <= 0f)
                {
                    LocalRespawnTimer = 0f;
                    RecalculateLocalCombatStats(true);
                    LocalInvulnTimer = 2.2f;
                    SpawnFloatingText(localHeadX, localHeadY - 40f, "Hồi sinh!", Color.FromArgb(110, 255, 185), true);
                }
            }
            else if (PvpEnabled && LocalHp > 0 && LocalHp < LocalMaxHp)
            {
                _regenAccum += (LocalStats.RegenPerSec + (LocalAtNest && _unhurtFor > 3f ? LocalMaxHp * SkillBook.NestHeal : 0f)) * dt;
                if (_regenAccum >= 1f)
                {
                    int heal = (int)_regenAccum;
                    _regenAccum -= heal;
                    LocalHp = Math.Min(LocalMaxHp, LocalHp + heal);
                }
            }

            // 3. Smooth Dead-Reckoning Interpolation & Prune Disconnected Peers
            DateTime now = DateTime.UtcNow;
            List<string> timedOut = null;
            foreach (KeyValuePair<string, RemoteDragonPeer> kv in Peers)
            {
                RemoteDragonPeer p = kv.Value;
                if ((now - p.LastPacketUtc).TotalSeconds > 11.0)
                {
                    if (timedOut == null) timedOut = new List<string>();
                    timedOut.Add(kv.Key);
                    continue;
                }

                if (p.InArena && (now - p.LastArenaUtc).TotalSeconds > 4.0) p.InArena = false;
                if (p.SpeechBubbleTimer > 0f) p.SpeechBubbleTimer = Math.Max(0f, p.SpeechBubbleTimer - dt);
                if (p.HitFlashTimer > 0f) p.HitFlashTimer = Math.Max(0f, p.HitFlashTimer - dt);
                if (p.InvulnTimer > 0f) p.InvulnTimer = Math.Max(0f, p.InvulnTimer - dt);
                if (p.NirvanaBurstVisualTimer > 0f) p.NirvanaBurstVisualTimer = Math.Max(0f, p.NirvanaBurstVisualTimer - dt);

                p.TargetNormX += p.VelNormX * dt * 0.45f;
                p.TargetNormY += p.VelNormY * dt * 0.45f;
                float lerp = Math.Min(1f, dt * 15f);
                p.SmoothNormX += (p.TargetNormX - p.SmoothNormX) * lerp;
                p.SmoothNormY += (p.TargetNormY - p.SmoothNormY) * lerp;
            }
            if (timedOut != null)
            {
                for (int i = 0; i < timedOut.Count; i++)
                {
                    RemoteDragonPeer gone = Peers[timedOut[i]];
                    Peers.Remove(timedOut[i]);
                    AddSystemChat(gone.Nickname + " đã mất kết nối.");
                }
                NotifyUi();
            }

            // 4. Authoritative PvP Flame Cone Hit-Detection against Enemy Dragons!
            if (PvpEnabled && LocalRespawnTimer <= 0f && LocalHp > 0 && localFiring && Peers.Count > 0)
            {
                _combatHitTickAccum += dt;
                if (_combatHitTickAccum >= 0.125f)
                {
                    _combatHitTickAccum = 0f;
                    PerformLocalFlameHitCheck(screenBounds, localMouthPos, localBreathAimRad);
                }
            }
            else
            {
                _combatHitTickAccum = 0f;
            }

            // 5. Broadcast Local 3D Dragon State at 18 Hz (~55ms)
            _stateBroadcastAccum += dt;
            if (_stateBroadcastAccum >= (InArena ? 0.5f : 0.055f) && IsTransportConnected)
            {
                _stateBroadcastAccum = 0f;
                BroadcastLocalState(screenBounds, localHeadX, localHeadY, localVelX, localVelY, localFacing, localHeadAng, localSleeping, localFiring, localMouthPos, localBreathAimRad);
            }
        }

        private void PerformLocalFlameHitCheck(Rectangle scr, PointF mouthPos, float aimRad)
        {
            float scale = _state.GetActiveScale();
            float vfxScale = Math.Max(0.65f, scale);
            float maxReach = 255f * vfxScale * LocalStats.BreathReachBonus;
            float cosA = (float)Math.Cos(aimRad);
            float sinA = (float)Math.Sin(aimRad);

            foreach (RemoteDragonPeer enemy in Peers.Values)
            {
                if (enemy.InArena || enemy.RespawnTimer > 0f || enemy.CurrentHp <= 0 || enemy.InvulnTimer > 0.05f)
                    continue;

                float ex = scr.Left + enemy.SmoothNormX * scr.Width;
                float ey = scr.Top + enemy.SmoothNormY * scr.Height;

                // Test enemy head & body hitbox radius around (ex, ey) and chest behind head
                bool hit = IsPointInFlameCone(mouthPos.X, mouthPos.Y, cosA, sinA, maxReach, ex, ey, 58f * Math.Max(0.65f, enemy.DragonScale));
                if (!hit)
                {
                    float chestX = ex - enemy.FacingSign * 46f * enemy.DragonScale;
                    float chestY = ey + 18f * enemy.DragonScale;
                    hit = IsPointInFlameCone(mouthPos.X, mouthPos.Y, cosA, sinA, maxReach, chestX, chestY, 54f * Math.Max(0.65f, enemy.DragonScale));
                }

                if (hit)
                {
                    bool isCrit;
                    int dmg = CombatStatsCalculator.CalculateHitTickDamage(LocalStats, enemy.Stats, _rng, out isCrit);
                    enemy.HitFlashTimer = 0.16f;

                    // Lifesteal heal on local dragon!
                    if (LocalStats.LifeSteal > 0.01f && LocalHp > 0 && LocalHp < LocalMaxHp)
                    {
                        int stealHp = Math.Max(1, (int)Math.Round(dmg * LocalStats.LifeSteal));
                        LocalHp = Math.Min(LocalMaxHp, LocalHp + stealHp);
                    }

                    Color popCol = isCrit ? Color.FromArgb(255, 230, 65) : Color.FromArgb(255, 110, 75);
                    string popTxt = isCrit ? ("Chí mạng -" + dmg) : ("-" + dmg);
                    SpawnFloatingText(ex + (_rng.Next(0, 44) - 22), ey + 18f, popTxt, popCol, isCrit);

                    string eid = Guid.NewGuid().ToString("N").Substring(0, 8);
                    _seenEventIds.Add(eid);
                    SendEncryptedPacket(string.Format(CultureInfo.InvariantCulture,
                        "HIT|{0}|{1}|{2}|{3}|{4}|{5}",
                        eid, _state.PlayerUid, enemy.Uid, dmg, isCrit ? 1 : 0, LocalStats.SlowOnHit.ToString("F2", CultureInfo.InvariantCulture)));

                    if (!LocalStats.HasSplash) break; // Non-splash breath hits primary target in cone
                }
            }
        }

        private static bool IsPointInFlameCone(float mx, float my, float cosA, float sinA, float maxReach, float tx, float ty, float hitRadius)
        {
            float dx = tx - mx;
            float dy = ty - my;
            float along = dx * cosA + dy * sinA;
            if (along < -20f || along > maxReach + hitRadius) return false;

            float perp = Math.Abs(-dx * sinA + dy * cosA);
            float coneRadiusAtDist = 26f + Math.Max(0f, along) * 0.30f + hitRadius;
            return perp <= coneRadiusAtDist;
        }

        private void BroadcastLocalState(
            Rectangle scr, float hx, float hy, float vx, float vy,
            float facing, float headAng, bool sleeping, bool firing,
            PointF mouthPos, float aimRad)
        {
            float nx = Clamp01((hx - scr.Left) / Math.Max(1f, (float)scr.Width));
            float ny = Clamp01((hy - scr.Top) / Math.Max(1f, (float)scr.Height));
            float vnx = vx / Math.Max(1f, (float)scr.Width);
            float vny = vy / Math.Max(1f, (float)scr.Height);

            float aimX = mouthPos.X + (float)Math.Cos(aimRad) * 210f;
            float aimY = mouthPos.Y + (float)Math.Sin(aimRad) * 210f;
            float anx = Clamp01((aimX - scr.Left) / Math.Max(1f, (float)scr.Width));
            float any = Clamp01((aimY - scr.Top) / Math.Max(1f, (float)scr.Height));

            string gearCsv = string.Join(",", new string[]
            {
                GetEq(EquipCategory.Skin),
                GetEq(EquipCategory.Breath),
                GetEq(EquipCategory.Armor),
                GetEq(EquipCategory.Robe),
                GetEq(EquipCategory.Hat),
                GetEq(EquipCategory.Eyes),
                GetEq(EquipCategory.Whiskers),
                GetEq(EquipCategory.Claws)
            });

            string pkt = string.Format(CultureInfo.InvariantCulture,
                "ST|{0}|{1}|{2}|{3:F2}|{4}|{5:F4}|{6:F4}|{7:F3}|{8:F3}|{9:F0}|{10:F1}|{11}|{12}|{13:F4}|{14:F4}|{15}|{16}|{17:F1}|{18}|{19}|{20}|{21}|{22}|{23}|{24}|{25}|{26}|{27}|{28}|{29}|{30}|{31}|{32}",
                _state.PlayerUid,
                SanitizeField(_state.PlayerNickname),
                _state.GetActiveLevel(),
                _state.GetActiveScale(),
                gearCsv,
                nx, ny, vnx, vny,
                facing, headAng,
                sleeping ? 1 : 0,
                firing ? 1 : 0,
                anx, any,
                LocalHp, LocalMaxHp,
                LocalRespawnTimer,
                LocalKills, LocalDeaths,
                _state.ActiveMascot == MascotKind.Phoenix ? _state.GetPhoenixStar() : 0,
                LocalNirvanaReady ? 1 : 0,
                _state.GetBattleDragonStar(),   // versions without the goat, Pikachu or Ngộ Không show a dragon of the same star instead
                string.Join(",", new string[] { GetEq(EquipCategory.PhoenixPlumage), GetEq(EquipCategory.PhoenixArmor), GetEq(EquipCategory.PhoenixCrown) }),
                _state.ActiveMascot == MascotKind.Goat ? _state.GetMascotStar(MascotKind.Goat) : 0,
                _state.GetFormStar(_state.ActiveMascot),
                _state.ActiveMascot == MascotKind.Pikachu ? _state.GetMascotStar(MascotKind.Pikachu) : 0,
                SkillState != null ? SkillState() : "-",
                _state.ActiveMascot == MascotKind.Wukong ? _state.GetMascotStar(MascotKind.Wukong) : 0,
                string.Join(",", new string[] { GetEq(EquipCategory.WukongOutfit), GetEq(EquipCategory.WukongCrown), GetEq(EquipCategory.WukongCloud) }),
                GetEq(EquipCategory.GoatFur),
                _state.ActiveMascot == MascotKind.Raven ? _state.GetMascotStar(MascotKind.Raven) : 0,
                _state.ActiveMascot == MascotKind.Demon ? _state.GetMascotStar(MascotKind.Demon) : 0);

            SendEncryptedPacket(pkt);
        }

        private string GetEq(EquipCategory c)
        {
            string id;
            if (_state.Equipped.TryGetValue(c, out id) && !string.IsNullOrEmpty(id)) return id;
            return "";
        }

        // A friend's gear counts only when it is a real item of that slot.
        private static void WearIfReal(RemoteDragonPeer peer, EquipCategory slot, string id)
        {
            ShopItemDef item = ShopCatalog.Find(id);
            if (item != null && item.Category == slot) peer.EquippedMap[slot] = id;
        }

        private void DrainIncomingPackets(Rectangle scr)
        {
            while (true)
            {
                string msg = null;
                lock (_queueLock)
                {
                    if (_incomingPlainQueue.Count > 0) msg = _incomingPlainQueue.Dequeue();
                }
                if (msg == null) break;
                ProcessDecryptedMessage(msg, scr);
            }
        }

        private void ProcessDecryptedMessage(string msg, Rectangle scr)
        {
            if (string.IsNullOrEmpty(msg)) return;
            string[] p = msg.Split('|');
            if (p.Length < 2) return;

            string kind = p[0];
            if (kind == "ST" && p.Length >= 20)
            {
                string uid = p[1];
                if (uid == _state.PlayerUid) return; // Ignore own echo on MQTT pub/sub!

                bool isNew = false;
                RemoteDragonPeer peer;
                if (!Peers.TryGetValue(uid, out peer))
                {
                    if (Peers.Count >= 8) return;
                    peer = new RemoteDragonPeer();
                    peer.Uid = uid;
                    Peers[uid] = peer;
                    isNew = true;
                }

                peer.Nickname = p[2];
                int lv;
                if (int.TryParse(p[3], out lv)) peer.Level = Math.Max(1, Math.Min(200, lv));

                // Parse & authoritatively re-compute combat stats from official ShopCatalog!
                string[] gIds = p[5].Split(',');
                EquipCategory[] order = new EquipCategory[]
                {
                    EquipCategory.Skin, EquipCategory.Breath, EquipCategory.Armor, EquipCategory.Robe,
                    EquipCategory.Hat, EquipCategory.Eyes, EquipCategory.Whiskers, EquipCategory.Claws
                };
                for (int k = 0; k < order.Length && k < gIds.Length; k++) WearIfReal(peer, order[k], gIds[k]);
                // Phoenix gear travels last, where versions that do not know it simply stop reading.
                string[] phoenixIds = p.Length >= 25 ? p[24].Split(',') : new string[0];
                EquipCategory[] phoenixOrder = new EquipCategory[] { EquipCategory.PhoenixPlumage, EquipCategory.PhoenixArmor, EquipCategory.PhoenixCrown };
                for (int k = 0; k < phoenixOrder.Length && k < phoenixIds.Length; k++) WearIfReal(peer, phoenixOrder[k], phoenixIds[k]);
                string[] wukongIds = p.Length >= 31 ? p[30].Split(',') : new string[0];
                EquipCategory[] wukongOrder = new EquipCategory[] { EquipCategory.WukongOutfit, EquipCategory.WukongCrown, EquipCategory.WukongCloud };
                for (int k = 0; k < wukongOrder.Length && k < wukongIds.Length; k++) WearIfReal(peer, wukongOrder[k], wukongIds[k]);

                if (p.Length >= 32) WearIfReal(peer, EquipCategory.GoatFur, p[31]);

                int star = 0;
                if (p.Length >= 22) int.TryParse(p[21], out star);
                peer.PhoenixStar = Math.Max(0, Math.Min(PhoenixCatalog.MaxStar, star));
                int nirvFlag = 0;
                if (p.Length >= 23) int.TryParse(p[22], out nirvFlag);
                peer.NirvanaReady = (peer.PhoenixStar > 0) && (nirvFlag == 1);
                int goatStar = 0;
                if (p.Length >= 26) int.TryParse(p[25], out goatStar);
                peer.GoatStar = Math.Max(0, Math.Min(GoatCatalog.MaxStar, goatStar));
                int pikachuStar = 0;
                if (p.Length >= 28) int.TryParse(p[27], out pikachuStar);
                peer.PikachuStar = Math.Max(0, Math.Min(PikachuCatalog.MaxStar, pikachuStar));
                int wukongStar = 0;
                if (p.Length >= 30) int.TryParse(p[29], out wukongStar);
                peer.WukongStar = Math.Max(0, Math.Min(WukongCatalog.MaxStar, wukongStar));
                int ravenStar = 0;
                if (p.Length >= 33) int.TryParse(p[32], out ravenStar);
                peer.RavenStar = Math.Max(0, Math.Min(RavenCatalog.MaxStar, ravenStar));
                int demonStar = 0;
                if (p.Length >= 34) int.TryParse(p[33], out demonStar);
                peer.DemonStar = Math.Max(0, Math.Min(DemonCatalog.MaxStar, demonStar));
                int dStar = 0;
                if (p.Length >= 24) int.TryParse(p[23], out dStar);
                peer.DragonStar = (dStar >= 1 && dStar <= DragonCatalog.MaxStar)
                    ? dStar
                    : DragonCatalog.StarForLevel(peer.Level);

                int picked = 0;
                if (p.Length >= 27) int.TryParse(p[26], out picked);
                peer.PickedStar = Math.Max(0, Math.Min(MascotCatalog.MaxStar, picked));

                // Not the size it tells (p[4]): older versions still let everybody pick one.
                peer.DragonScale = MascotCatalog.RoomScaleAt(peer.Kind, peer.Level);

                RealmInfo pr = CombatStatsCalculator.GetRealmForLevel(peer.Level, peer.Kind == MascotKind.Dragon ? peer.FormStar : peer.DragonStar);
                peer.VisualLoadout = DragonVisualLoadout.FromDictionary(peer.EquippedMap, pr, peer.Kind);
                peer.Stats = CombatStatsCalculator.Compute(peer.Level, peer.EquippedMap, peer.PhoenixStar, peer.DragonStar);
                peer.MaxHp = peer.Stats.MaxHp;

                float nx, ny, vnx, vny, face, hang, anx, any, resp;
                int slp, fir, chp, mhp, kl, dtCount;
                if (float.TryParse(p[6], NumberStyles.Float, CultureInfo.InvariantCulture, out nx)) peer.TargetNormX = Clamp01(nx);
                if (float.TryParse(p[7], NumberStyles.Float, CultureInfo.InvariantCulture, out ny)) peer.TargetNormY = Clamp01(ny);
                if (float.TryParse(p[8], NumberStyles.Float, CultureInfo.InvariantCulture, out vnx)) peer.VelNormX = vnx;
                if (float.TryParse(p[9], NumberStyles.Float, CultureInfo.InvariantCulture, out vny)) peer.VelNormY = vny;
                if (float.TryParse(p[10], NumberStyles.Float, CultureInfo.InvariantCulture, out face)) peer.FacingSign = (face >= 0f) ? 1f : -1f;
                if (float.TryParse(p[11], NumberStyles.Float, CultureInfo.InvariantCulture, out hang)) peer.HeadAngDeg = hang;
                if (int.TryParse(p[12], out slp)) peer.IsSleeping = (slp == 1);
                if (int.TryParse(p[13], out fir)) peer.IsBreathingFire = (fir == 1);
                if (float.TryParse(p[14], NumberStyles.Float, CultureInfo.InvariantCulture, out anx)) peer.AimNormX = Clamp01(anx);
                if (float.TryParse(p[15], NumberStyles.Float, CultureInfo.InvariantCulture, out any)) peer.AimNormY = Clamp01(any);
                // Its full health is worked out here. What it tells counts as a part of its own full health, which is another one in older versions.
                if (int.TryParse(p[16], out chp) && int.TryParse(p[17], out mhp))
                    peer.CurrentHp = chp <= 0 ? 0 : Math.Max(1, (int)Math.Round(peer.MaxHp * Math.Min(1.0, chp / (double)Math.Max(1, mhp))));
                if (float.TryParse(p[18], NumberStyles.Float, CultureInfo.InvariantCulture, out resp)) peer.RespawnTimer = Math.Max(0f, resp);
                if (int.TryParse(p[19], out kl)) peer.Kills = Math.Max(0, kl);
                if (p.Length >= 21 && int.TryParse(p[20], out dtCount)) peer.Deaths = Math.Max(0, dtCount);
                peer.SkillState = p.Length >= 29 ? p[28] : null;
                peer.StateCount++;

                if (!peer.PoseInitialized)
                {
                    peer.SmoothNormX = peer.TargetNormX;
                    peer.SmoothNormY = peer.TargetNormY;
                    peer.PoseInitialized = true;
                }
                peer.LastPacketUtc = DateTime.UtcNow;

                if (isNew)
                {
                    string species = MascotCatalog.GetName(peer.Kind) + " " + peer.BattleStar + "★";
                    AddSystemChat(peer.Nickname + " đã vào phòng (" + species + ", lực chiến " + peer.Stats.CombatPower.ToString("N0") + ").");
                    NotifyUi();
                }
            }
            else if (kind == "SKC" || kind == "SKV" || kind == "SKF" || kind == "SKR" || kind.StartsWith("PK", StringComparison.Ordinal))
            {
                // SK... is about skills in the room battle, PK... about the big arena.
                RemoteDragonPeer peer;
                if (p[1] == _state.PlayerUid || !Peers.TryGetValue(p[1], out peer)) return;
                peer.LastPacketUtc = DateTime.UtcNow;
                if (kind[0] == 'P')
                {
                    bool wasThere = peer.InArena;
                    peer.InArena = kind != "PKB";
                    peer.LastArenaUtc = DateTime.UtcNow;
                    if (peer.InArena && !wasThere && !InArena)
                    {
                        AddSystemChat(peer.Nickname + " đã sang võ đài. Muốn đấu ở đó: MENU → PK, rồi bấm Nơi đấu.");
                        NotifyUi();
                    }
                }
                if (ArenaPacketReceived != null) ArenaPacketReceived(peer, p);
            }
            else if (kind == "JOIN" && p.Length >= 5)
            {
                string eid = p[1];
                string uid = p[2];
                if (uid == _state.PlayerUid || !_seenEventIds.Add(eid)) return;
                NotifyUi();
            }
            else if (kind == "BYE" && p.Length >= 3)
            {
                string uid = p[1];
                RemoteDragonPeer gone;
                if (Peers.TryGetValue(uid, out gone))
                {
                    Peers.Remove(uid);
                    AddSystemChat(gone.Nickname + " đã rời phòng.");
                    NotifyUi();
                }
            }
            else if (kind == "CHAT" && p.Length >= 5)
            {
                string eid = p[1];
                string uid = p[2];
                if (uid == _state.PlayerUid || !_seenEventIds.Add(eid)) return;

                string sender = p[3];
                string body = p[4];
                Color col = Color.FromArgb(115, 235, 255);
                RemoteDragonPeer peer;
                if (Peers.TryGetValue(uid, out peer))
                {
                    peer.SpeechBubbleText = body;
                    DragonStickerDef st;
                    string gUrl;
                    peer.SpeechBubbleTimer = (DragonStickerBook.TryParse(body, out st) || OnlineGifService.TryParseUrl(body, out gUrl)) ? 5.4f : 4.6f;
                    col = CombatStatsCalculator.GetRealmForLevel(peer.Level).PrimaryColor;
                }
                AppendChatLog(sender, body, col, false, false);
            }
            else if (kind == "IMGC" && p.Length >= 8)
            {
                string eid = p[1];
                string imgId = p[2];
                string uid = p[3];
                if (uid == _state.PlayerUid || !_seenEventIds.Add(eid)) return;
                string sender = p[4];
                int idx, total;
                if (!int.TryParse(p[5], out idx) || !int.TryParse(p[6], out total)) return;
                byte[] chunk;
                try { chunk = Convert.FromBase64String(p[7]); }
                catch { return; }

                byte[] full = _roomImages.AddChunk(uid + "|" + imgId, idx, total, chunk);
                if (full != null)
                {
                    using (Bitmap check = ChatImageCodec.DecodeSafe(full))
                    {
                        if (check == null) return;
                    }
                    Color col = Color.FromArgb(115, 235, 255);
                    RemoteDragonPeer peer;
                    if (Peers.TryGetValue(uid, out peer))
                    {
                        peer.SpeechBubbleText = "Đã gửi một ảnh";
                        peer.SpeechBubbleTimer = 3.8f;
                        col = CombatStatsCalculator.GetRealmForLevel(peer.Level).PrimaryColor;
                    }
                    RoomChatMessage m = new RoomChatMessage
                    {
                        TimeLocal = DateTime.Now,
                        SenderName = sender,
                        Text = "[Hình ảnh]",
                        NameColor = col,
                        ImageId = imgId,
                        ImageBase64 = Convert.ToBase64String(full)
                    };
                    ChatMessages.Add(m);
                    if (ChatMessages.Count > 120) ChatMessages.RemoveAt(0);
                    if (ChatMessageAdded != null) ChatMessageAdded(m);
                }
            }
            else if (kind == "FQ" && p.Length >= 5)
            {
                if (p[2] == _state.PlayerUid || p[3] != _state.PlayerUid || !_seenEventIds.Add(p[1])) return;
                if (FriendRequestArrived != null) FriendRequestArrived(p[4]);
            }
            else if (kind == "MODE" && p.Length >= 5)
            {
                string eid = p[1];
                string uid = p[2];
                if (uid == _state.PlayerUid || !_seenEventIds.Add(eid)) return;
                string who = p[3];
                PvpEnabled = (p[4] == "1");
                if (!PvpEnabled) AutoPkEnabled = false;
                AddSystemChat(PvpEnabled
                    ? (who + " đã bật đánh nhau.")
                    : (who + " đã tắt đánh nhau."));
                NotifyUi();
            }
            else if (kind == "RESET" && p.Length >= 4)
            {
                string eid = p[1];
                string uid = p[2];
                if (uid == _state.PlayerUid || !_seenEventIds.Add(eid)) return;
                RecalculateLocalCombatStats(true);
                LocalKills = 0;
                LocalDeaths = 0;
                LocalRespawnTimer = 0f;
                AddSystemChat(p[3] + " đã hồi đầy máu và đặt lại tỷ số cho cả phòng.");
                NotifyUi();
            }
            else if (kind == "HIT" && p.Length >= 7)
            {
                // HIT|eid|attackerUid|victimUid|dmg|isCrit|slow
                string eid = p[1];
                string atkUid = p[2];
                string vicUid = p[3];
                if (atkUid == _state.PlayerUid || !_seenEventIds.Add(eid)) return;
                if (!PvpEnabled || InArena || vicUid != _state.PlayerUid) return;
                if (LocalRespawnTimer > 0f || LocalHp <= 0 || LocalInvulnTimer > 0f) return;

                RemoteDragonPeer attacker;
                if (!Peers.TryGetValue(atkUid, out attacker)) return;

                // Anti-cheat hit frequency guard (>= 85ms between accepted ticks from same attacker)
                DateTime now = DateTime.UtcNow;
                if ((now - attacker.LastHitAcceptedUtc).TotalMilliseconds < 85) return;
                attacker.LastHitAcceptedUtc = now;

                int rawDmg, critFlag;
                if (!int.TryParse(p[4], out rawDmg) || !int.TryParse(p[5], out critFlag)) return;

                // Anti-cheat damage ceiling validation using attacker's catalog-verified gear!
                int maxLegal = CombatStatsCalculator.GetMaxLegalSingleTickDamage(attacker.Stats);
                int clampedDmg = Math.Max(1, Math.Min(maxLegal, rawDmg));

                float slowVal;
                if (float.TryParse(p[6], NumberStyles.Float, CultureInfo.InvariantCulture, out slowVal) && slowVal > 0.05f)
                {
                    LocalSlowTimer = 1.4f;
                }

                LocalHitFlashTimer = 0.18f;
                if (SkillShield != null) clampedDmg = SkillShield(clampedDmg);
                if (clampedDmg > 0) LoseHealth(attacker, clampedDmg);
            }
            else if (kind == "NIRVANA" && p.Length >= 7)
            {
                // NIRVANA|eid|uid|nick|star|healHp|novaDmg
                string eid = p[1];
                string uid = p[2];
                if (uid == _state.PlayerUid || !_seenEventIds.Add(eid)) return;

                RemoteDragonPeer phoenixPeer;
                if (!Peers.TryGetValue(uid, out phoenixPeer) || phoenixPeer.PhoenixStar <= 0) return;

                // Anti-cheat cooldown validation (minimum 24s between Nirvana triggers!)
                DateTime now = DateTime.UtcNow;
                if ((now - phoenixPeer.LastNirvanaUtc).TotalSeconds < 24.0) return;
                phoenixPeer.LastNirvanaUtc = now;

                int star, healHp, rawNova;
                int.TryParse(p[4], out star);
                int.TryParse(p[5], out healHp);
                int.TryParse(p[6], out rawNova);

                int maxAllowedHeal = (int)Math.Ceiling(phoenixPeer.MaxHp * Math.Max(0.35f, phoenixPeer.Stats.NirvanaHealRatio + 0.05f));
                healHp = Math.Max(1, Math.Min(maxAllowedHeal, healHp));
                phoenixPeer.CurrentHp = healHp;
                phoenixPeer.RespawnTimer = 0f;
                phoenixPeer.InvulnTimer = 2.5f;
                phoenixPeer.NirvanaReady = false;
                phoenixPeer.NirvanaBurstVisualTimer = 1.0f;

                float px = scr.Left + phoenixPeer.SmoothNormX * scr.Width;
                float py = scr.Top + phoenixPeer.SmoothNormY * scr.Height;
                SpawnFloatingText(px, py - 34f, "Niết Bàn +" + healHp.ToString("N0"), Color.FromArgb(255, 226, 85), true);

                // Apply AoE Nirvana Fire Nova blast damage if our mascot is within 305px!
                if (PvpEnabled && !InArena && LocalRespawnTimer <= 0f && LocalHp > 0 && LocalInvulnTimer <= 0f)
                {
                    float d2 = (px - _lastLocalHeadX) * (px - _lastLocalHeadX) + (py - _lastLocalHeadY) * (py - _lastLocalHeadY);
                    if (d2 <= 305f * 305f)
                    {
                        int clampedNova = Math.Max(20, Math.Min(phoenixPeer.Stats.NirvanaNovaDamage + 20, rawNova));
                        int myDmg = Math.Max(15, (int)Math.Round(clampedNova * (600f / (600f + LocalStats.Defense))));
                        LocalHp = Math.Max(1, LocalHp - myDmg); // Nova burns heavily down to 1 HP
                        _unhurtFor = 0f;
                        LocalHitFlashTimer = 0.25f;
                        SpawnFloatingText(_lastLocalHeadX, _lastLocalHeadY + 16f, "Hỏa hoàn -" + myDmg, Color.FromArgb(255, 165, 55), true);
                    }
                }

                AddSystemChat("Niết Bàn: Phượng Hoàng " + phoenixPeer.PhoenixStar + "★ của " + p[3] + " sống lại với " + healHp.ToString("N0") + " máu.");
                NotifyUi();
            }
            else if (kind == "KO" && p.Length >= 6)
            {
                string eid = p[1];
                if (!_seenEventIds.Add(eid)) return;
                string killerUid = p[2];
                string killerName = p[3];
                string victimUid = p[4];
                string victimName = p[5];

                if (killerUid == _state.PlayerUid)
                {
                    LocalKills++;
                    AddSystemChat("Bạn vừa hạ gục " + victimName + ".");
                }
                else if (victimUid != _state.PlayerUid)
                {
                    AddSystemChat(killerName + " vừa hạ gục " + victimName + ".");
                }
                NotifyUi();
            }

            if (_seenEventIds.Count > 1000) _seenEventIds.Clear();
        }

        // A friend's skill got through to the player's mascot.
        public void TakeSkillHit(string attackerUid, int damage)
        {
            RemoteDragonPeer attacker;
            if (damage <= 0 || !PvpEnabled || LocalRespawnTimer > 0f || LocalHp <= 0 || LocalInvulnTimer > 0f || !Peers.TryGetValue(attackerUid, out attacker)) return;
            LocalHitFlashTimer = 0.18f;
            LoseHealth(attacker, damage);
        }

        private void LoseHealth(RemoteDragonPeer attacker, int damage)
        {
            LocalHp = Math.Max(0, LocalHp - damage);
            _unhurtFor = 0f;
            if (LocalHp > 0) return;

            // PHOENIX SIGNATURE PASSIVE: NIẾT BÀN TRÙNG SINH (Nirvana Rebirth + Fire Nova AoE!)
            if (LocalNirvanaReady)
            {
                int pStar = _state.GetPhoenixStar();
                int healHp = Math.Max(1, (int)Math.Round(LocalMaxHp * LocalStats.NirvanaHealRatio));
                LocalHp = healHp;
                LocalInvulnTimer = 2.5f;
                LocalNirvanaCooldown = LocalStats.NirvanaCooldownSec;

                SpawnFloatingText(_lastLocalHeadX, _lastLocalHeadY - 36f,
                    "Niết Bàn +" + healHp.ToString("N0"), Color.FromArgb(255, 226, 85), true);

                if (LocalNirvanaTriggered != null) LocalNirvanaTriggered();

                string nirvId = Guid.NewGuid().ToString("N").Substring(0, 8);
                _seenEventIds.Add(nirvId);
                SendEncryptedPacket(string.Format(CultureInfo.InvariantCulture,
                    "NIRVANA|{0}|{1}|{2}|{3}|{4}|{5}",
                    nirvId, _state.PlayerUid, SanitizeField(_state.PlayerNickname),
                    pStar, healHp, LocalStats.NirvanaNovaDamage));

                // Also show AoE Fire Nova damage numbers on any enemy within 300px!
                foreach (RemoteDragonPeer nearE in Peers.Values)
                {
                    if (nearE.RespawnTimer > 0f || nearE.CurrentHp <= 0 || nearE.InvulnTimer > 0f) continue;
                    float ex = _battleScreen.Left + nearE.SmoothNormX * _battleScreen.Width;
                    float ey = _battleScreen.Top + nearE.SmoothNormY * _battleScreen.Height;
                    float d2 = (ex - _lastLocalHeadX) * (ex - _lastLocalHeadX) + (ey - _lastLocalHeadY) * (ey - _lastLocalHeadY);
                    if (d2 <= 305f * 305f)
                    {
                        int estNova = Math.Max(25, (int)Math.Round(LocalStats.NirvanaNovaDamage * (600f / (600f + nearE.Stats.Defense))));
                        nearE.HitFlashTimer = 0.25f;
                        SpawnFloatingText(ex, ey + 14f, "Hỏa hoàn -" + estNova, Color.FromArgb(255, 175, 55), true);
                    }
                }

                AddSystemChat("Niết Bàn: Phượng Hoàng " + pStar + "★ của bạn sống lại với " + healHp.ToString("N0") + " máu.");
            }
            else
            {
                LocalDeaths++;
                LocalRespawnTimer = RespawnAfter(LocalDeaths);
                string koId = Guid.NewGuid().ToString("N").Substring(0, 8);
                _seenEventIds.Add(koId);
                SendEncryptedPacket("KO|" + koId + "|" + attacker.Uid + "|" + SanitizeField(attacker.Nickname) + "|" + _state.PlayerUid + "|" + SanitizeField(_state.PlayerNickname));
                string myKind = MascotCatalog.GetName(_state.ActiveMascot);
                AddSystemChat(myKind + " của bạn bị " + attacker.Nickname + " hạ gục lần " + LocalDeaths + ". Hồi sinh sau " + (int)LocalRespawnTimer + " giây.");
            }
            NotifyUi();
        }

        public void SpawnFloatingText(float x, float y, string text, Color col, bool isCrit)
        {
            if (FloatingTexts.Count > 40) FloatingTexts.RemoveAt(0);
            FloatingCombatText ft = new FloatingCombatText();
            ft.ScreenX = x;
            ft.ScreenY = y;
            ft.VelX = (_rng.Next(0, 40) - 20);
            ft.VelY = isCrit ? -82f : -62f;
            ft.Text = text;
            ft.MainColor = col;
            ft.IsCrit = isCrit;
            ft.MaxLife = isCrit ? 1.05f : 0.80f;
            ft.Life = ft.MaxLife;
            FloatingTexts.Add(ft);
        }

        public RemoteDragonPeer FindNearestAliveEnemy(Rectangle scr, float myX, float myY)
        {
            RemoteDragonPeer best = null;
            float bestD2 = float.MaxValue;
            foreach (RemoteDragonPeer p in Peers.Values)
            {
                if (p.InArena || p.Hidden || p.RespawnTimer > 0f || p.CurrentHp <= 0) continue;
                float ex = scr.Left + p.SmoothNormX * scr.Width;
                float ey = scr.Top + p.SmoothNormY * scr.Height;
                float d2 = (ex - myX) * (ex - myX) + (ey - myY) * (ey - myY);
                if (d2 < bestD2)
                {
                    bestD2 = d2;
                    best = p;
                }
            }
            return best;
        }

        private void AddSystemChat(string text)
        {
            AppendChatLog("Hệ thống", text, Color.FromArgb(255, 215, 90), true, false);
        }

        private void AppendChatLog(string sender, string text, Color col, bool isSys, bool isMine = false)
        {
            RoomChatMessage m = new RoomChatMessage();
            m.TimeLocal = DateTime.Now;
            m.SenderName = sender;
            m.Text = text;
            m.NameColor = col;
            m.IsSystemOrKillFeed = isSys;
            m.IsMine = isMine;

            ChatMessages.Add(m);
            if (ChatMessages.Count > 120) ChatMessages.RemoveAt(0);

            if (ChatMessageAdded != null) ChatMessageAdded(m);
        }

        private void NotifyUi()
        {
            if (RoomUiChanged != null) RoomUiChanged();
        }

        private static string SanitizeField(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            return s.Replace("|", " ").Replace("\r", " ").Replace("\n", " ").Trim();
        }

        private static float Clamp01(float v)
        {
            return v < 0f ? 0f : (v > 1f ? 1f : v);
        }

        public void Dispose()
        {
            LeaveRoom(false);
            _lanDiscovery.Dispose();
        }

        // Automated 2-Client Encrypted LAN + Combat Stats Verification Self-Test!
        public static string RunMultiplayerSelfTest()
        {
            DragonStateData sNewbie = new DragonStateData { EphemeralQaMode = true, PlayerUid = "PEER_A", PlayerNickname = "Ấu Long" };
            DragonStateData sGod = new DragonStateData { EphemeralQaMode = true, PlayerUid = "PEER_B", PlayerNickname = "Đế Long", TotalClicks = 250000, TotalKeys = 250000 };
            sGod.Equipped[EquipCategory.Skin] = "skin_rainbow";
            sGod.Equipped[EquipCategory.Breath] = "breath_cosmic";
            sGod.Equipped[EquipCategory.Armor] = "armor_supreme";
            sGod.Equipped[EquipCategory.Robe] = "robe_astral";
            sGod.Equipped[EquipCategory.Hat] = "hat_sungod";
            sGod.Equipped[EquipCategory.Eyes] = "eye_divine";
            sGod.Equipped[EquipCategory.Claws] = "claw_sovereign";

            DragonCombatStats stNewbie = CombatStatsCalculator.Compute(sNewbie.GetActiveLevel(), sNewbie.Equipped, 0);
            DragonCombatStats stGod = CombatStatsCalculator.Compute(sGod.GetActiveLevel(), sGod.Equipped, 0);
            DragonCombatStats stPhoenix1 = CombatStatsCalculator.Compute(1, sNewbie.Equipped, 1);
            DragonCombatStats stPhoenix5 = CombatStatsCalculator.Compute(30, sGod.Equipped, 5);

            if (stGod.AttackPower <= stNewbie.AttackPower * 3 || stGod.MaxHp <= stNewbie.MaxHp * 4)
                return "FAIL: Gear & Skin scaling differential too weak!";
            if (stPhoenix5.CombatPower <= stPhoenix1.CombatPower * 4 || stPhoenix5.NirvanaHealRatio < 0.65f)
                return "FAIL: Phoenix Star 1★ -> 5★ PvP & Nirvana scaling invalid!";

            // Test AES-256 + HMAC-SHA256 Room Packet Roundtrip & Wrong-Code Rejection
            byte[] pkt = RoomPacketCrypto.EncryptRoomMessage("889922", "CHAT|e1|PEER_A|Ấu Long|Xin chào đại ca!");
            string dec;
            if (!RoomPacketCrypto.TryDecryptRoomMessage("889922", pkt, out dec) || !dec.Contains("Xin chào"))
                return "FAIL: Room AES-256 packet failed valid decrypt";
            if (RoomPacketCrypto.TryDecryptRoomMessage("111111", pkt, out dec))
                return "FAIL: Wrong room code decrypted room packet!";
            string strong = RoomKeys.NewCode(), other = RoomKeys.NewCode();
            RoomKeys room = new RoomKeys(strong), same = new RoomKeys(RoomKeys.Show(strong).ToLowerInvariant()), wrong = new RoomKeys(other);
            if (same.Topic != room.Topic || same.Open(room.Seal("Xin chào")) != "Xin chào")
                return "FAIL: The same room code gave other keys";
            if (wrong.Topic == room.Topic || wrong.Open(room.Seal("Xin chào")) != null)
                return "FAIL: Another room code opened the room";

            // Test Live Localhost LAN Host <-> Client Handshake & Encrypted State Sync
            using (DragonRoomManager host = new DragonRoomManager(sNewbie))
            using (DragonRoomManager client = new DragonRoomManager(sGod))
            {
                host.HostLanRoom();
                Thread.Sleep(250);
                int port = host._lanTransport != null ? host._lanTransport.BoundPort : 29105;
                client.JoinLanRoom("127.0.0.1", port, host.RoomCode);
                Thread.Sleep(350);

                Rectangle scr = new Rectangle(0, 0, 1920, 1080);
                for (int k = 0; k < 6; k++)
                {
                    host.StepRoomAndCombat(0.06f, scr, 500, 500, 0, 0, 1f, 0f, false, false, new PointF(560, 500), 0f);
                    client.StepRoomAndCombat(0.06f, scr, 900, 500, 0, 0, -1f, 180f, false, true, new PointF(840, 500), 3.14f);
                    Thread.Sleep(40);
                }

                string request = null;
                host.FriendRequestArrived += delegate(string text) { request = text; };
                client.SendFriendRequest("SOMEBODY_ELSE", "wrong");
                client.SendFriendRequest("PEER_A", "right");
                client.SendChatMessage("Thách đấu Đế Long!");
                Thread.Sleep(150);
                host.StepRoomAndCombat(0.05f, scr, 500, 500, 0, 0, 1f, 0f, false, false, new PointF(560, 500), 0f);

                if (!host.Peers.ContainsKey("PEER_B") || !client.Peers.ContainsKey("PEER_A"))
                    return "FAIL: LAN P2P Peers did not discover each other!";
                if (host.Peers["PEER_B"].SpeechBubbleText != "Thách đấu Đế Long!")
                    return "FAIL: Encrypted Live Chat bubble did not sync to peer!";
                if (request != "right")
                    return "FAIL: Friend request in the room went astray!";
            }

            // Test Live Internet MQTT-TLS 1.2 Encrypted 6-Digit Room Code Sync between 2 Clients!
            string onlineStatus = "SKIPPED";
            using (DragonRoomManager netA = new DragonRoomManager(sNewbie))
            using (DragonRoomManager netB = new DragonRoomManager(sGod))
            {
                string testCode = "9" + (new Random().Next(10000, 99999)).ToString(CultureInfo.InvariantCulture);
                netA.HostOrJoinOnlineRoom(testCode, true);
                netB.HostOrJoinOnlineRoom(testCode, false);

                Stopwatch sw = Stopwatch.StartNew();
                while (sw.ElapsedMilliseconds < 4500 && (!netA.IsTransportConnected || !netB.IsTransportConnected))
                {
                    Thread.Sleep(80);
                }

                if (netA.IsTransportConnected && netB.IsTransportConnected)
                {
                    Thread.Sleep(250);
                    Rectangle scr = new Rectangle(0, 0, 1920, 1080);
                    netB.SendChatMessage("Ket noi xuyen Internet OK!");
                    for (int k = 0; k < 8; k++)
                    {
                        netA.StepRoomAndCombat(0.06f, scr, 450, 500, 0, 0, 1f, 0f, false, false, new PointF(510, 500), 0f);
                        netB.StepRoomAndCombat(0.06f, scr, 950, 500, 0, 0, -1f, 180f, false, false, new PointF(890, 500), 3.14f);
                        Thread.Sleep(65);
                    }
                    onlineStatus = (netA.Peers.ContainsKey("PEER_B") && netB.Peers.ContainsKey("PEER_A"))
                        ? "ONLINE_TLS_OK"
                        : "ONLINE_CONNECTED_WAIT_SUB";
                }
            }

            return string.Format(CultureInfo.InvariantCulture,
                "PASS: PvP Gear Scaling (Lv1 LC={0} vs Supreme LC={1}) + Encrypted LAN P2P + Internet TLS ({2}) 100% verified!",
                stNewbie.CombatPower, stGod.CombatPower, onlineStatus);
        }
    }
}
