using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using System.Security.Principal;
using System.Text;
using Microsoft.Win32;

namespace DesktopDragon3D
{
    // =========================================================================
    // ANTI-AUTOCLICKER & MACRO RATE-LIMITER FOR FAIR GRINDING
    // =========================================================================
    internal sealed class InputAntiCheatGuard
    {
        private readonly Stopwatch _clock = Stopwatch.StartNew();
        private readonly Queue<long> _clickTimestampsMs = new Queue<long>();
        private readonly Queue<long> _keyTimestampsMs = new Queue<long>();
        private readonly HashSet<int> _heldKeys = new HashSet<int>();

        private long _lastClickMs = -1000;
        private const int MaxClicksPerSecond = 15;
        private const int MinClickIntervalMs = 38;
        private const int MaxKeysPerSecond = 18;

        public bool AllowMouseClick()
        {
            long now = _clock.ElapsedMilliseconds;
            if (now - _lastClickMs < MinClickIntervalMs)
            {
                return false; // Rejects inhuman 50-500 CPS auto-clicker bursts
            }

            while (_clickTimestampsMs.Count > 0 && now - _clickTimestampsMs.Peek() > 1000)
                _clickTimestampsMs.Dequeue();

            if (_clickTimestampsMs.Count >= MaxClicksPerSecond)
                return false;

            _lastClickMs = now;
            _clickTimestampsMs.Enqueue(now);
            return true;
        }

        public bool AllowKeyDown(int vKey)
        {
            // Block holding down 1 key infinitely from auto-farming points! Must release key first.
            if (_heldKeys.Contains(vKey))
                return false;

            if (_heldKeys.Count > 32) _heldKeys.Clear();
            _heldKeys.Add(vKey);

            long now = _clock.ElapsedMilliseconds;
            while (_keyTimestampsMs.Count > 0 && now - _keyTimestampsMs.Peek() > 1000)
                _keyTimestampsMs.Dequeue();

            if (_keyTimestampsMs.Count >= MaxKeysPerSecond)
                return false;

            _keyTimestampsMs.Enqueue(now);
            return true;
        }

        public void NotifyKeyUp(int vKey)
        {
            _heldKeys.Remove(vKey);
        }
    }

    // =========================================================================
    // HARDWARE-BOUND CRYPTOGRAPHIC SAVE VAULT (DPAPI + AES-256 + HMAC-SHA256)
    // + REGISTRY MONOTONIC ANTI-ROLLBACK SEAL & LEGACY .CFG AUTO-MIGRATION
    // =========================================================================
    internal static class DragonSecurityVault
    {
        private const uint VaultMagic = 0x36564C54; // "TLV6"
        private const int VaultVersion = 6;
        private const string RegSealSubKey = @"Software\ThanLong3D\VaultSeal";
        private const string RegSealValue = "AnchorV6";

        public static string VaultDirectory
        {
            get
            {
                string baseDir = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
                if (string.IsNullOrEmpty(baseDir)) baseDir = AppDomain.CurrentDomain.BaseDirectory;
                return Path.Combine(baseDir, "ThanLong3D");
            }
        }

        public static string PrimaryVaultPath
        {
            get { return Path.Combine(VaultDirectory, "dragon_vault_v6.tlvault"); }
        }

        public static string BackupVaultPath
        {
            get { return Path.Combine(VaultDirectory, "dragon_vault_v6.bak"); }
        }

        public static string LegacyPlainCfgPath
        {
            get { return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "dragon_3d_save.cfg"); }
        }

        // Runtime-synthesized machine + OS user + non-ASCII dynamic S-box entropy (no plaintext key strings in binary)
        private static byte[] ComputeHardwareEntropy()
        {
            string machGuid = "";
            try
            {
                using (RegistryKey rk = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Cryptography"))
                {
                    if (rk != null)
                    {
                        object v = rk.GetValue("MachineGuid");
                        if (v != null) machGuid = v.ToString();
                    }
                }
            }
            catch { }

            string userSid = "";
            try
            {
                WindowsIdentity wi = WindowsIdentity.GetCurrent();
                if (wi != null && wi.User != null) userSid = wi.User.Value;
            }
            catch { }

            byte[] sbox = new byte[32];
            uint acc = 0x9E3779B9u;
            for (int i = 0; i < 32; i++)
            {
                acc ^= (acc << 13);
                acc ^= (acc >> 17);
                acc ^= (acc << 5);
                acc += (uint)(i * 0x45D9F3Bu + 0x29103D06u);
                sbox[i] = (byte)((acc >> ((i & 3) * 8)) & 0xFFu);
            }

            byte[] idBytes = Encoding.UTF8.GetBytes(machGuid + "|" + userSid + "|" + Environment.MachineName);
            using (SHA256Managed sha = new SHA256Managed())
            {
                byte[] combined = new byte[sbox.Length + idBytes.Length];
                Buffer.BlockCopy(sbox, 0, combined, 0, sbox.Length);
                Buffer.BlockCopy(idBytes, 0, combined, sbox.Length, idBytes.Length);
                return sha.ComputeHash(combined);
            }
        }

        private static void DeriveAesAndMacKeys(byte[] salt, byte[] hwEntropy, out byte[] aesKey, out byte[] macKey)
        {
            using (Rfc2898DeriveBytes kdf = new Rfc2898DeriveBytes(hwEntropy, salt, 6000))
            {
                aesKey = kdf.GetBytes(32);
                macKey = kdf.GetBytes(32);
            }
        }

        public static byte[] SealBytesForCurrentMachine(byte[] plainPayload)
        {
            byte[] hw = ComputeHardwareEntropy();
            byte[] salt = new byte[16];
            byte[] iv = new byte[16];
            using (RNGCryptoServiceProvider rng = new RNGCryptoServiceProvider())
            {
                rng.GetBytes(salt);
                rng.GetBytes(iv);
            }

            byte[] aesKey, macKey;
            DeriveAesAndMacKeys(salt, hw, out aesKey, out macKey);

            byte[] aesCipher;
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
                    aesCipher = enc.TransformFinalBlock(plainPayload, 0, plainPayload.Length);
                }
            }

            // Wrap with Windows OS Kernel/LSA DPAPI bound to CurrentUser + Hardware Entropy!
            byte[] dpapiBlob = ProtectedData.Protect(aesCipher, hw, DataProtectionScope.CurrentUser);

            using (MemoryStream ms = new MemoryStream())
            using (BinaryWriter bw = new BinaryWriter(ms))
            {
                bw.Write(VaultMagic);
                bw.Write(VaultVersion);
                bw.Write(salt);
                bw.Write(iv);
                bw.Write(dpapiBlob.Length);
                bw.Write(dpapiBlob);
                bw.Flush();

                byte[] body = ms.ToArray();
                byte[] tag;
                using (HMACSHA256 hmac = new HMACSHA256(macKey))
                {
                    tag = hmac.ComputeHash(body);
                }

                byte[] full = new byte[body.Length + tag.Length];
                Buffer.BlockCopy(body, 0, full, 0, body.Length);
                Buffer.BlockCopy(tag, 0, full, body.Length, tag.Length);
                return full;
            }
        }

        public static bool TryUnsealBytesFromCurrentMachine(byte[] fullFileBytes, out byte[] plainPayload)
        {
            plainPayload = null;
            if (fullFileBytes == null || fullFileBytes.Length < 4 + 4 + 16 + 16 + 4 + 16 + 32)
                return false;

            try
            {
                int bodyLen = fullFileBytes.Length - 32;
                byte[] givenTag = new byte[32];
                Buffer.BlockCopy(fullFileBytes, bodyLen, givenTag, 0, 32);

                byte[] salt = new byte[16];
                byte[] iv = new byte[16];
                byte[] dpapiBlob;

                using (MemoryStream ms = new MemoryStream(fullFileBytes, 0, bodyLen))
                using (BinaryReader br = new BinaryReader(ms))
                {
                    uint magic = br.ReadUInt32();
                    int ver = br.ReadInt32();
                    if (magic != VaultMagic || ver != VaultVersion) return false;

                    salt = br.ReadBytes(16);
                    iv = br.ReadBytes(16);
                    int blobLen = br.ReadInt32();
                    if (blobLen <= 0 || blobLen > bodyLen) return false;
                    dpapiBlob = br.ReadBytes(blobLen);
                    if (dpapiBlob.Length != blobLen) return false;
                }

                byte[] hw = ComputeHardwareEntropy();
                byte[] aesKey, macKey;
                DeriveAesAndMacKeys(salt, hw, out aesKey, out macKey);

                // Constant-time HMAC-SHA256 verification BEFORE touching decryption!
                byte[] expectedTag;
                using (HMACSHA256 hmac = new HMACSHA256(macKey))
                {
                    expectedTag = hmac.ComputeHash(fullFileBytes, 0, bodyLen);
                }
                int diff = 0;
                for (int i = 0; i < 32; i++) diff |= (givenTag[i] ^ expectedTag[i]);
                if (diff != 0) return false;

                // Unwrap OS DPAPI (fails immediately if copied from another PC or another Windows account!)
                byte[] aesCipher = ProtectedData.Unprotect(dpapiBlob, hw, DataProtectionScope.CurrentUser);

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
                        plainPayload = dec.TransformFinalBlock(aesCipher, 0, aesCipher.Length);
                        return true;
                    }
                }
            }
            catch
            {
                plainPayload = null;
                return false;
            }
        }

        // Enforce strict economic & logical invariants so tampered item unlocks or negative spent points are impossible
        public static void EnforceAntiCheatInvariants(DragonStateData st)
        {
            if (st.TotalClicks < 0) st.TotalClicks = 0;
            if (st.TotalKeys < 0) st.TotalKeys = 0;
            if (st.TodayClicks < 0) st.TodayClicks = 0;
            if (st.TodayKeys < 0) st.TodayKeys = 0;
            if (st.SpentPoints < 0) st.SpentPoints = 0;
            // One mascot EXP per counted key/click, so together they can never exceed the total.
            st.PhoenixExp = Math.Max(0L, Math.Min(st.TotalExp, st.PhoenixExp));
            st.GoatExp = Math.Max(0L, Math.Min(st.TotalExp - st.PhoenixExp, st.GoatExp));
            st.PikachuExp = Math.Max(0L, Math.Min(st.TotalExp - st.PhoenixExp - st.GoatExp, st.PikachuExp));
            st.WukongExp = Math.Max(0L, Math.Min(st.TotalExp - st.PhoenixExp - st.GoatExp - st.PikachuExp, st.WukongExp));
            st.RavenExp = Math.Max(0L, Math.Min(st.TotalExp - st.PhoenixExp - st.GoatExp - st.PikachuExp - st.WukongExp, st.RavenExp));
            st.DemonExp = Math.Max(0L, Math.Min(st.TotalExp - st.PhoenixExp - st.GoatExp - st.PikachuExp - st.WukongExp - st.RavenExp, st.DemonExp));

            if (string.IsNullOrEmpty(st.PlayerUid))
            {
                st.PlayerUid = Guid.NewGuid().ToString("N").Substring(0, 10).ToUpperInvariant();
            }
            if (string.IsNullOrEmpty(st.PlayerNickname))
            {
                string envUser = Environment.UserName;
                if (string.IsNullOrEmpty(envUser)) envUser = "Người chơi";
                if (envUser.Length > 14) envUser = envUser.Substring(0, 14);
                st.PlayerNickname = envUser;
            }

            // Ensure free base items are always owned
            foreach (ShopItemDef item in ShopCatalog.Items)
            {
                if (item.Cost == 0) st.OwnedItems.Add(item.Id);
            }

            // Verify SpentPoints covers all non-free OwnedItems, and SpentPoints <= TotalExp!
            if (st.SpentPoints > st.TotalExp)
            {
                st.SpentPoints = st.TotalExp;
            }
            if (st.PhoenixExp < 0) st.PhoenixExp = 0;
            if (st.PhoenixExp > st.TotalExp) st.PhoenixExp = st.TotalExp;

            long requiredCost = 0;
            List<ShopItemDef> paidOwned = new List<ShopItemDef>();
            foreach (string id in st.OwnedItems)
            {
                ShopItemDef def = ShopCatalog.Find(id);
                if (def != null && def.Cost > 0)
                {
                    requiredCost += def.Cost;
                    paidOwned.Add(def);
                }
            }

            if (requiredCost > st.SpentPoints)
            {
                // Strip unpurchased/injected items highest-cost-first until valid!
                paidOwned.Sort(delegate(ShopItemDef a, ShopItemDef b) { return b.Cost.CompareTo(a.Cost); });
                foreach (ShopItemDef unauth in paidOwned)
                {
                    if (requiredCost <= st.SpentPoints) break;
                    st.OwnedItems.Remove(unauth.Id);
                    requiredCost -= unauth.Cost;
                }
            }

            // Ensure every equipped item is actually owned, or lent by a gift code that is still running!
            st.TakeOffForbiddenGear();
        }

        // Without any code used this takes 25 bytes.
        private static void WriteGiftTrial(BinaryWriter bw, DragonStateData st)
        {
            bw.Write(st.TrialCode);
            bw.Write(st.TrialEndUtc);
            bw.Write(st.TrialClockUtc);
            bw.Write(st.UsedCodes.Count);
            foreach (string code in st.UsedCodes) bw.Write(code);
            bw.Write(st.WornBeforeTrial.Count);
            foreach (KeyValuePair<EquipCategory, string> kv in st.WornBeforeTrial)
            {
                bw.Write((int)kv.Key);
                bw.Write(kv.Value);
            }
        }

        private static void ReadGiftTrial(BinaryReader br, DragonStateData st)
        {
            st.TrialCode = br.ReadString();
            st.TrialEndUtc = br.ReadInt64();
            st.TrialClockUtc = br.ReadInt64();
            st.UsedCodes.Clear();
            for (int n = br.ReadInt32(); n > 0; n--) st.UsedCodes.Add(br.ReadString());
            st.WornBeforeTrial.Clear();
            for (int n = br.ReadInt32(); n > 0; n--)
            {
                int cat = br.ReadInt32();
                st.WornBeforeTrial[(EquipCategory)cat] = br.ReadString();
            }
        }

        // Four bits per mascot, so there is room for eight of them: the picked star, and 8 while picking is on.
        private static int PackStarPicks(DragonStateData st)
        {
            int packed = 0;
            for (int i = 0; i < st.PickedStar.Length; i++)
                packed |= ((st.PickedStar[i] & 7) | (st.PickStarOn[i] ? 8 : 0)) << (i * 4);
            return packed;
        }

        private static void UnpackStarPicks(int packed, DragonStateData st)
        {
            for (int i = 0; i < st.PickedStar.Length; i++)
            {
                int bits = packed >> (i * 4);
                st.PickedStar[i] = Math.Min(MascotCatalog.MaxStar, bits & 7);
                st.PickStarOn[i] = (bits & 8) != 0 && st.PickedStar[i] >= 1;
            }
        }

        private static byte[] SerializeStateBinary(DragonStateData st)
        {
            EnforceAntiCheatInvariants(st);
            using (MemoryStream ms = new MemoryStream())
            using (BinaryWriter bw = new BinaryWriter(ms, Encoding.UTF8))
            {
                bw.Write(VaultVersion);
                bw.Write(st.VaultSequence);
                bw.Write(st.PlayerUid ?? "");
                bw.Write(st.PlayerNickname ?? "Người chơi");
                bw.Write(st.TotalClicks);
                bw.Write(st.TotalKeys);
                bw.Write(st.TodayClicks);
                bw.Write(st.TodayKeys);
                bw.Write(st.TodayDateStr ?? "");
                bw.Write(st.SpentPoints);

                bw.Write(st.FollowMouseMode);
                bw.Write(st.MiddleDragFireEnabled);
                bw.Write(st.NestHidden);
                bw.Write(st.ShowHudAlways);
                bw.Write(st.ShopCompactMode);
                bw.Write(st.IdleReturnSeconds);
                bw.Write(st.SpeedMultiplier);
                bw.Write(st.UserDragonScale);
                bw.Write(st.NestScale);
                bw.Write(st.DragonOpacity);
                bw.Write(st.NestX);
                bw.Write(st.NestY);
                bw.Write(st.OrbX);
                bw.Write(st.OrbY);

                List<string> owned = new List<string>(st.OwnedItems);
                bw.Write(owned.Count);
                for (int i = 0; i < owned.Count; i++) bw.Write(owned[i]);

                bw.Write(st.Equipped.Count);
                foreach (KeyValuePair<EquipCategory, string> kv in st.Equipped)
                {
                    bw.Write((int)kv.Key);
                    bw.Write(kv.Value ?? "");
                }

                // Mascot fields come last: vaults sealed before they existed simply end here.
                bw.Write((int)st.ActiveMascot);
                bw.Write(st.PhoenixExp);
                bw.Write(st.TargetFpsMode);
                bw.Write(st.GoatExp);
                bw.Write(PackStarPicks(st));
                WriteGiftTrial(bw, st);
                bw.Write(st.PikachuExp);
                bw.Write(st.WukongExp);
                bw.Write(st.RavenExp);
                bw.Write(st.DemonExp);

                bw.Flush();
                return ms.ToArray();
            }
        }

        private static bool TryDeserializeStateBinary(byte[] raw, DragonStateData st)
        {
            try
            {
                using (MemoryStream ms = new MemoryStream(raw))
                using (BinaryReader br = new BinaryReader(ms, Encoding.UTF8))
                {
                    int ver = br.ReadInt32();
                    if (ver != VaultVersion) return false;

                    st.VaultSequence = br.ReadInt64();
                    st.PlayerUid = br.ReadString();
                    st.PlayerNickname = br.ReadString();
                    st.TotalClicks = Math.Max(0L, br.ReadInt64());
                    st.TotalKeys = Math.Max(0L, br.ReadInt64());
                    st.TodayClicks = Math.Max(0L, br.ReadInt64());
                    st.TodayKeys = Math.Max(0L, br.ReadInt64());
                    st.TodayDateStr = br.ReadString();
                    st.SpentPoints = Math.Max(0L, br.ReadInt64());

                    st.FollowMouseMode = br.ReadBoolean();
                    st.MiddleDragFireEnabled = br.ReadBoolean();
                    st.NestHidden = br.ReadBoolean();
                    st.ShowHudAlways = br.ReadBoolean();
                    st.ShopCompactMode = br.ReadBoolean();
                    st.IdleReturnSeconds = Math.Max(0f, Math.Min(120f, br.ReadSingle()));
                    st.SpeedMultiplier = Math.Max(0.4f, Math.Min(3.0f, br.ReadSingle()));
                    st.UserDragonScale = Math.Max(0.35f, Math.Min(2.00f, br.ReadSingle()));
                    st.NestScale = Math.Max(0.40f, Math.Min(1.65f, br.ReadSingle()));
                    st.DragonOpacity = br.ReadByte();
                    if (st.DragonOpacity < 80) st.DragonOpacity = 80;
                    st.NestX = br.ReadInt32();
                    st.NestY = br.ReadInt32();
                    st.OrbX = br.ReadInt32();
                    st.OrbY = br.ReadInt32();

                    int ownedCount = br.ReadInt32();
                    if (ownedCount < 0 || ownedCount > 500) return false;
                    st.OwnedItems.Clear();
                    for (int i = 0; i < ownedCount; i++) st.OwnedItems.Add(br.ReadString());

                    int eqCount = br.ReadInt32();
                    if (eqCount < 0 || eqCount > 32) return false;
                    for (int i = 0; i < eqCount; i++)
                    {
                        int cInt = br.ReadInt32();
                        string itemId = br.ReadString();
                        if (Enum.IsDefined(typeof(EquipCategory), cInt) && ShopCatalog.Find(itemId) != null)
                        {
                            st.Equipped[(EquipCategory)cInt] = itemId;
                        }
                    }

                    if (ms.Length - ms.Position >= 12)
                    {
                        st.ActiveMascot = MascotCatalog.FromSaved(br.ReadInt32());
                        st.PhoenixExp = br.ReadInt64();
                    }
                    if (ms.Length - ms.Position >= 4)
                    {
                        st.TargetFpsMode = Math.Max(0, Math.Min(3, br.ReadInt32()));
                    }
                    if (ms.Length - ms.Position >= 8) st.GoatExp = br.ReadInt64();
                    if (ms.Length - ms.Position >= 4) UnpackStarPicks(br.ReadInt32(), st);
                    if (ms.Position < ms.Length) ReadGiftTrial(br, st);
                    if (ms.Length - ms.Position >= 8) st.PikachuExp = br.ReadInt64();
                    if (ms.Length - ms.Position >= 8) st.WukongExp = br.ReadInt64();
                    if (ms.Length - ms.Position >= 8) st.RavenExp = br.ReadInt64();
                    if (ms.Length - ms.Position >= 8) st.DemonExp = br.ReadInt64();
                    st.FollowTrialClock(DateTime.UtcNow);       // the time the app was closed counts too

                    st.EnsureTodayDate();
                    EnforceAntiCheatInvariants(st);
                    return true;
                }
            }
            catch
            {
                return false;
            }
        }

        private static byte[] SerializeRegistrySeal(DragonStateData st)
        {
            using (MemoryStream ms = new MemoryStream())
            using (BinaryWriter bw = new BinaryWriter(ms, Encoding.UTF8))
            {
                bw.Write(st.VaultSequence);
                bw.Write(st.PlayerUid ?? "");
                bw.Write(st.SpentPoints);
                bw.Write(st.TotalClicks + st.TotalKeys);
                bw.Flush();
                return ms.ToArray();
            }
        }

        private static void WriteRegistrySeal(byte[] seal)
        {
            try
            {
                byte[] sealedAnchor = SealBytesForCurrentMachine(seal);
                using (RegistryKey rk = Registry.CurrentUser.CreateSubKey(RegSealSubKey))
                {
                    if (rk != null) rk.SetValue(RegSealValue, sealedAnchor, RegistryValueKind.Binary);
                }
            }
            catch { }
        }

        private static void VerifyAgainstRegistryRollbackSeal(DragonStateData st)
        {
            try
            {
                using (RegistryKey rk = Registry.CurrentUser.OpenSubKey(RegSealSubKey))
                {
                    if (rk == null) return;
                    byte[] blob = rk.GetValue(RegSealValue) as byte[];
                    if (blob == null) return;

                    byte[] plain;
                    if (!TryUnsealBytesFromCurrentMachine(blob, out plain)) return;

                    using (MemoryStream ms = new MemoryStream(plain))
                    using (BinaryReader br = new BinaryReader(ms, Encoding.UTF8))
                    {
                        long regSeq = br.ReadInt64();
                        string regUid = br.ReadString();
                        long regSpent = br.ReadInt64();
                        long regTotal = br.ReadInt64();

                        // If someone swapped an older backup file after spending points (rollback exploit!),
                        // enforce the higher monotonic SpentPoints & VaultSequence from the OS Registry seal!
                        if (regUid == st.PlayerUid && regSeq > st.VaultSequence)
                        {
                            st.VaultSequence = regSeq;
                            if (regSpent > st.SpentPoints)
                            {
                                st.SpentPoints = Math.Min(st.TotalExp, regSpent);
                            }
                            EnforceAntiCheatInvariants(st);
                        }
                    }
                }
            }
            catch { }
        }

        public static void SaveSecure(DragonStateData st)
        {
            PendingSave save = TakeSnapshot(st);
            if (save != null) WriteSnapshot(save);
        }

        // Copies the state now and encrypts and writes it on another thread.
        public static void SaveSecureInBackground(DragonStateData st)
        {
            PendingSave save = TakeSnapshot(st);
            if (save != null) System.Threading.ThreadPool.QueueUserWorkItem(delegate { WriteSnapshot(save); });
        }

        private sealed class PendingSave
        {
            public long Order;
            public byte[] Plain;
            public byte[] Seal;
        }

        private static readonly object _writeGate = new object();
        private static long _lastOrder;         // snapshots taken so far
        private static long _writtenOrder;      // the newest snapshot on disk

        private static PendingSave TakeSnapshot(DragonStateData st)
        {
            if (st == null || st.EphemeralQaMode) return null;
            try
            {
                st.EnsureTodayDate();
                st.VaultSequence++;
                PendingSave save = new PendingSave();
                save.Plain = SerializeStateBinary(st);
                save.Seal = SerializeRegistrySeal(st);
                save.Order = System.Threading.Interlocked.Increment(ref _lastOrder);
                return save;
            }
            catch { return null; }
        }

        private static void WriteSnapshot(PendingSave save)
        {
            lock (_writeGate)
            {
                if (save.Order < _writtenOrder) return;     // a newer save got here first
                _writtenOrder = save.Order;
                WriteVaultFiles(save);
            }
        }

        private static void WriteVaultFiles(PendingSave save)
        {
            try
            {
                byte[] encrypted = SealBytesForCurrentMachine(save.Plain);

                string dir = VaultDirectory;
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);

                string tmpPath = PrimaryVaultPath + ".tmp";
                File.WriteAllBytes(tmpPath, encrypted);

                if (File.Exists(PrimaryVaultPath))
                {
                    try { File.Copy(PrimaryVaultPath, BackupVaultPath, true); } catch { }
                    File.Delete(PrimaryVaultPath);
                }
                File.Move(tmpPath, PrimaryVaultPath);

                WriteRegistrySeal(save.Seal);

                // Ensure no plaintext .cfg ever lingers next to the executable!
                if (File.Exists(LegacyPlainCfgPath))
                {
                    SecureShredFile(LegacyPlainCfgPath);
                }
            }
            catch { }
        }

        public static void LoadSecureOrMigrate(DragonStateData st)
        {
            if (st == null || st.EphemeralQaMode) return;

            // 1. Try Primary Encrypted Vault first, then Encrypted Backup Vault
            string[] candidates = new string[] { PrimaryVaultPath, BackupVaultPath };
            for (int i = 0; i < candidates.Length; i++)
            {
                string path = candidates[i];
                if (!File.Exists(path)) continue;
                try
                {
                    byte[] enc = File.ReadAllBytes(path);
                    byte[] plain;
                    if (TryUnsealBytesFromCurrentMachine(enc, out plain) && TryDeserializeStateBinary(plain, st))
                    {
                        VerifyAgainstRegistryRollbackSeal(st);
                        // Delete any plaintext .cfg someone tried placing back into the exe directory!
                        if (File.Exists(LegacyPlainCfgPath)) SecureShredFile(LegacyPlainCfgPath);
                        return;
                    }
                }
                catch { }
            }

            // 2. First-run One-Time Migration from Legacy Plaintext dragon_3d_save.cfg (ONLY if no Registry Seal exists yet!)
            bool hasExistingSeal = false;
            try
            {
                using (RegistryKey rk = Registry.CurrentUser.OpenSubKey(RegSealSubKey))
                {
                    if (rk != null && rk.GetValue(RegSealValue) != null) hasExistingSeal = true;
                }
            }
            catch { }

            if (!hasExistingSeal && File.Exists(LegacyPlainCfgPath))
            {
                TryImportLegacyPlainCfgOnce(st, LegacyPlainCfgPath);
                EnforceAntiCheatInvariants(st);
                SaveSecure(st); // Seals into encrypted vault AND shreds dragon_3d_save.cfg!
                return;
            }

            // 3. If a user deleted/corrupted their encrypted vault after a seal existed, start clean fresh Lv.1!
            if (File.Exists(LegacyPlainCfgPath)) SecureShredFile(LegacyPlainCfgPath);
            EnforceAntiCheatInvariants(st);
            SaveSecure(st);
        }

        private static void SecureShredFile(string path)
        {
            try
            {
                if (!File.Exists(path)) return;
                long len = new FileInfo(path).Length;
                if (len > 0 && len < 1024 * 1024)
                {
                    byte[] zeros = new byte[(int)len];
                    File.WriteAllBytes(path, zeros);
                }
                File.Delete(path);
            }
            catch
            {
                try { File.Delete(path); } catch { }
            }
        }

        private static void TryImportLegacyPlainCfgOnce(DragonStateData st, string legacyPath)
        {
            try
            {
                string[] lines = File.ReadAllLines(legacyPath);
                foreach (string raw in lines)
                {
                    string line = raw.Trim();
                    if (line.Length == 0 || line.StartsWith("#")) continue;
                    int eq = line.IndexOf('=');
                    if (eq <= 0) continue;
                    string k = line.Substring(0, eq).Trim();
                    string v = line.Substring(eq + 1).Trim();
                    long lv; int iv; float fv; bool bv;

                    // Sanity-cap migrated clicks/keys to legitimate human range (<= 5,000,000)
                    if (k == "TotalClicks" && long.TryParse(v, out lv)) st.TotalClicks = Math.Max(0L, Math.Min(5000000L, lv));
                    else if (k == "TotalKeys" && long.TryParse(v, out lv)) st.TotalKeys = Math.Max(0L, Math.Min(5000000L, lv));
                    else if (k == "TodayClicks" && long.TryParse(v, out lv)) st.TodayClicks = Math.Max(0L, Math.Min(500000L, lv));
                    else if (k == "TodayKeys" && long.TryParse(v, out lv)) st.TodayKeys = Math.Max(0L, Math.Min(500000L, lv));
                    else if (k == "TodayDateStr") st.TodayDateStr = v;
                    else if (k == "SpentPoints" && long.TryParse(v, out lv)) st.SpentPoints = Math.Max(0L, lv);
                    else if (k == "ActiveMascot") st.ActiveMascot = (v == "Phoenix") ? MascotKind.Phoenix : MascotKind.Dragon;
                    else if (k == "PhoenixExp" && long.TryParse(v, out lv)) st.PhoenixExp = Math.Max(0L, lv);
                    else if (k == "FollowMouseMode" && bool.TryParse(v, out bv)) st.FollowMouseMode = bv;
                    else if (k == "MiddleDragFireEnabled" && bool.TryParse(v, out bv)) st.MiddleDragFireEnabled = bv;
                    else if (k == "NestHidden" && bool.TryParse(v, out bv)) st.NestHidden = bv;
                    else if (k == "ShowHudAlways" && bool.TryParse(v, out bv)) st.ShowHudAlways = bv;
                    else if (k == "ShopCompactMode" && bool.TryParse(v, out bv)) st.ShopCompactMode = bv;
                    else if (k == "IdleReturnSeconds" && float.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out fv)) st.IdleReturnSeconds = Math.Max(0f, Math.Min(120f, fv));
                    else if (k == "SpeedMultiplier" && float.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out fv)) st.SpeedMultiplier = Math.Max(0.4f, Math.Min(3.0f, fv));
                    else if (k == "UserDragonScale" && float.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out fv)) st.UserDragonScale = Math.Max(0.35f, Math.Min(2.00f, fv));
                    else if (k == "NestScale" && float.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out fv)) st.NestScale = Math.Max(0.40f, Math.Min(1.65f, fv));
                    else if (k == "DragonOpacity" && int.TryParse(v, out iv)) st.DragonOpacity = (byte)Math.Max(80, Math.Min(255, iv));
                    else if (k == "NestX" && int.TryParse(v, out iv)) st.NestX = iv;
                    else if (k == "NestY" && int.TryParse(v, out iv)) st.NestY = iv;
                    else if (k == "OrbX" && int.TryParse(v, out iv)) st.OrbX = iv;
                    else if (k == "OrbY" && int.TryParse(v, out iv)) st.OrbY = iv;
                    else if (k == "OwnedItems")
                    {
                        string[] parts = v.Split(new char[] { ',' }, StringSplitOptions.RemoveEmptyEntries);
                        foreach (string p in parts) st.OwnedItems.Add(p.Trim());
                    }
                    else if (k.StartsWith("Equip_"))
                    {
                        string catName = k.Substring(6);
                        EquipCategory cat;
                        if (Enum.TryParse<EquipCategory>(catName, out cat) && ShopCatalog.Find(v) != null)
                            st.Equipped[cat] = v;
                    }
                }
                st.EnsureTodayDate();
            }
            catch { }
        }

        // Automated self-test to verify encryption, 1-bit tamper rejection, and anti-cheat invariants!
        public static string RunVaultSelfTest()
        {
            DragonStateData orig = new DragonStateData();
            orig.EphemeralQaMode = true;
            orig.PlayerUid = "TEST99AA11";
            orig.PlayerNickname = "Long Vương";
            orig.TotalClicks = 4200;
            orig.TotalKeys = 5800;
            orig.SpentPoints = 2900;
            orig.OwnedItems.Add("skin_crimson"); // 400
            orig.OwnedItems.Add("skin_gold");    // 2500
            orig.OwnedItems.Add("skin_rainbow"); // Injected unpurchased 160,000 item -> should be stripped!
            orig.ActiveMascot = MascotKind.Goat;
            orig.PhoenixExp = 1200;
            orig.GoatExp = 3400;
            orig.PikachuExp = 1600;
            orig.WukongExp = 1700;
            orig.PickStarOn[(int)MascotKind.Goat] = true;
            orig.PickedStar[(int)MascotKind.Goat] = 1;
            orig.PickedStar[(int)MascotKind.Dragon] = 2;
            orig.PickedStar[(int)MascotKind.Pikachu] = 1;
            orig.PickStarOn[(int)MascotKind.Wukong] = true;
            orig.PickedStar[(int)MascotKind.Wukong] = 1;

            byte[] raw = SerializeStateBinary(orig);
            byte[] enc = SealBytesForCurrentMachine(raw);

            // 1. Verify valid unseal + unpurchased item stripping
            byte[] dec;
            if (!TryUnsealBytesFromCurrentMachine(enc, out dec))
                return "FAIL: Valid vault failed to unseal";

            DragonStateData loaded = new DragonStateData();
            loaded.EphemeralQaMode = true;
            if (!TryDeserializeStateBinary(dec, loaded))
                return "FAIL: Valid binary failed to deserialize";
            if (loaded.OwnedItems.Contains("skin_rainbow"))
                return "FAIL: Unpurchased injected item was NOT stripped!";
            if (!loaded.OwnedItems.Contains("skin_gold"))
                return "FAIL: Legitimate purchased item was lost!";
            if (loaded.ActiveMascot != MascotKind.Goat || loaded.PhoenixExp != 1200 || loaded.GoatExp != 3400 || loaded.PikachuExp != 1600
                || loaded.WukongExp != 1700 || loaded.DragonExp != 2100)
                return "FAIL: Mascot EXP was not kept!";
            if (loaded.GetMascotStar(MascotKind.Pikachu) != 2 || loaded.PickedStar[(int)MascotKind.Pikachu] != 1 || loaded.GetMascotStar(MascotKind.Goat) != 2 || loaded.GetFormStar(MascotKind.Goat) != 1
                || loaded.GetMascotStar(MascotKind.Wukong) != 2 || loaded.GetFormStar(MascotKind.Wukong) != 1 || loaded.PickStarOn[(int)MascotKind.Pikachu]
                || loaded.PickStarOn[(int)MascotKind.Dragon] || loaded.PickedStar[(int)MascotKind.Dragon] != 2 || loaded.PickStarOn[(int)MascotKind.Phoenix])
                return "FAIL: Picked star forms were not kept!";

            // A vault from before Quỷ Vương ends 8 bytes earlier, one from before Biên PT another 8, one from before Ngộ Không another 8, one from before Pikachu another 8, one from before gift codes
            // 25 more, one from before star forms could be picked another 4, and one from before the goat another 8.
            byte[] fourfold = new byte[raw.Length - 24];
            Array.Copy(raw, fourfold, fourfold.Length);
            DragonStateData monkeyless = new DragonStateData();
            monkeyless.EphemeralQaMode = true;
            if (!TryDeserializeStateBinary(fourfold, monkeyless) || monkeyless.WukongExp != 0 || monkeyless.PikachuExp != 1600 || monkeyless.DragonExp != 3800)
                return "FAIL: Vault without Ngộ Không was not read correctly!";

            byte[] threefold = new byte[raw.Length - 32];
            Array.Copy(raw, threefold, threefold.Length);
            DragonStateData early = new DragonStateData();
            early.EphemeralQaMode = true;
            if (!TryDeserializeStateBinary(threefold, early) || early.PikachuExp != 0 || early.GoatExp != 3400 || early.DragonExp != 5400)
                return "FAIL: Vault without Pikachu was not read correctly!";

            byte[] codeless = new byte[raw.Length - 57];
            Array.Copy(raw, codeless, codeless.Length);
            DragonStateData giftless = new DragonStateData();
            giftless.EphemeralQaMode = true;
            if (!TryDeserializeStateBinary(codeless, giftless) || giftless.GetFormStar(MascotKind.Goat) != 1 || giftless.TrialCode != "" || giftless.UsedCodes.Count != 0)
                return "FAIL: Vault without gift codes was not read correctly!";

            byte[] unpicked = new byte[raw.Length - 61];
            Array.Copy(raw, unpicked, unpicked.Length);
            DragonStateData automatic = new DragonStateData();
            automatic.EphemeralQaMode = true;
            if (!TryDeserializeStateBinary(unpicked, automatic) || automatic.GoatExp != 3400 || automatic.GetFormStar(MascotKind.Goat) != 2)
                return "FAIL: Vault without picked star forms was not read correctly!";

            byte[] older = new byte[raw.Length - 69];
            Array.Copy(raw, older, older.Length);
            DragonStateData upgraded = new DragonStateData();
            upgraded.EphemeralQaMode = true;
            if (!TryDeserializeStateBinary(older, upgraded) || upgraded.GoatExp != 0 || upgraded.PhoenixExp != 1200 || upgraded.DragonExp != 8800)
                return "FAIL: Vault without goat EXP was not read correctly!";

            string giftFault = TestGiftTrial(raw);
            if (giftFault != null) return "FAIL: " + giftFault;

            // 2. Verify 1-bit tamper detection across body & MAC tag
            byte[] tamperedBody = (byte[])enc.Clone();
            tamperedBody[tamperedBody.Length / 2] ^= 0x01;
            byte[] dummy;
            if (TryUnsealBytesFromCurrentMachine(tamperedBody, out dummy))
                return "FAIL: 1-bit body tamper was NOT rejected!";

            byte[] tamperedMac = (byte[])enc.Clone();
            tamperedMac[tamperedMac.Length - 3] ^= 0x04;
            if (TryUnsealBytesFromCurrentMachine(tamperedMac, out dummy))
                return "FAIL: 1-bit HMAC tamper was NOT rejected!";

            return "PASS: Vault AES-256+DPAPI+HMAC & Anti-Cheat Invariants 100% verified (" + enc.Length + " bytes sealed)";
        }

        // Saves the state and reads it back, as closing and opening the app does.
        private static DragonStateData Reopen(DragonStateData st)
        {
            DragonStateData copy = new DragonStateData();
            copy.EphemeralQaMode = true;
            return TryDeserializeStateBinary(SerializeStateBinary(st), copy) ? copy : new DragonStateData();
        }

        // The state in raw owns skin_gold but not skin_rainbow. Returns what went wrong, or null.
        private static string TestGiftTrial(byte[] raw)
        {
            ShopItemDef gold = ShopCatalog.Find("skin_gold"), rainbow = ShopCatalog.Find("skin_rainbow"), ice = ShopCatalog.Find("plume_ice");
            DateTime now = DateTime.UtcNow;
            DragonStateData st = new DragonStateData();
            st.EphemeralQaMode = true;
            if (!TryDeserializeStateBinary(raw, st)) return "Vault was not read for the gift test!";
            st.Wear(gold);

            if (st.CanWear(rainbow) || st.Redeem("DATFREE3h", now) != GiftResult.Unknown || st.CanWear(rainbow)) return "A wrong gift code unlocked something!";
            if (st.Redeem("  datfree2H ", now) != GiftResult.Accepted || st.TrialLeft != TimeSpan.FromHours(2) || st.LentStar != 0) return "The gift code was not accepted for two hours!";
            foreach (ShopItemDef item in ShopCatalog.Items)
                if (!st.CanWear(item)) return "The trial does not lend " + item.Id + "!";
            st.Wear(rainbow);
            st.Wear(ice);

            st = Reopen(st);
            if (st.GetEquippedItem(EquipCategory.Skin) != rainbow || st.GetEquippedItem(EquipCategory.PhoenixPlumage) != ice) return "Trial gear was lost when the app was reopened!";
            if (st.Owns(rainbow) || st.SpentPoints != 2900) return "Trial gear was kept as bought!";
            if (st.TrialLeft > TimeSpan.FromHours(2) || st.TrialLeft < TimeSpan.FromMinutes(119)) return "The trial time was not kept!";
            if (st.Redeem("DATFREE2h", now) != GiftResult.AlreadyUsed) return "A gift code worked twice!";

            TimeSpan left = st.TrialLeft;
            st.FollowTrialClock(now.AddHours(-5));
            if (st.TrialLeft > left) return "Turning the clock back made the trial longer!";
            st.FollowTrialClock(now.AddHours(-5) + left - TimeSpan.FromSeconds(1));
            if (!st.IsTrialActive) return "The trial ended too early!";
            st.FollowTrialClock(now.AddHours(-5) + left);
            if (st.IsTrialActive) return "The trial did not end!";

            st = Reopen(st);
            if (st.GetEquippedItem(EquipCategory.Skin) != gold || st.GetEquippedItem(EquipCategory.PhoenixPlumage).Cost != 0) return "Own gear was not put back after the trial!";
            st.EndTrial();
            st = Reopen(st);
            if (st.TrialCode != "" || st.CanWear(rainbow) || st.Redeem("DATFREE2h", now) != GiftResult.AlreadyUsed) return "The code could be used again after the trial!";
            return TestLentStars(raw);
        }

        // In raw the dragon, goat, Pikachu and Ngộ Không have reached 2★ and the phoenix 1★; the goat and Ngộ Không ride out in 1★.
        private static string TestLentStars(byte[] raw)
        {
            ShopItemDef rainbow = ShopCatalog.Find("skin_rainbow");
            DateTime now = DateTime.UtcNow;
            DragonStateData st = new DragonStateData();
            st.EphemeralQaMode = true;
            if (!TryDeserializeStateBinary(raw, st)) return "Vault was not read for the star test!";
            st.SetPickStarOn(MascotKind.Pikachu, true);
            st.PickedStar[(int)MascotKind.Pikachu] = 2;
            int level = st.GetActiveLevel();
            int[] stars = Array.ConvertAll(MascotCatalog.All, st.GetMascotStar), forms = Array.ConvertAll(MascotCatalog.All, st.GetFormStar);

            if (st.Redeem(" admin01 ", now) != GiftResult.Accepted || st.TrialLeft != TimeSpan.FromHours(1)) return "ADMIN01 was not accepted for one hour!";
            for (int round = 0; round < 2; round++, st = Reopen(st))
            {
                // Who has all five stars of his own needs none lent.
                foreach (MascotKind kind in MascotCatalog.All)
                    if (st.GetMascotStar(kind) != MascotCatalog.MaxStar || st.IsStarLent(kind) != (stars[Array.IndexOf(MascotCatalog.All, kind)] < MascotCatalog.MaxStar) || st.GetMascotLevel(kind) < st.GetLevelInStar(kind, MascotCatalog.MaxStar)) return "ADMIN01 does not lend the stars of " + kind + "!";
                foreach (ShopItemDef item in ShopCatalog.Items)
                    if (!st.CanWear(item)) return "ADMIN01 does not lend " + item.Id + "!";
                if (st.GetFormStar(MascotKind.Goat) != 1 || st.GetFormStar(MascotKind.Pikachu) != MascotCatalog.MaxStar || st.GetFormStar(MascotKind.Phoenix) != MascotCatalog.MaxStar) return "ADMIN01 mixed up the picked star forms!";
                if (st.PhoenixExp != 1200 || st.GoatExp != 3400 || st.PikachuExp != 1600 || st.WukongExp != 1700 || st.DragonExp != 2100 || st.TotalExp != 10000 || st.SpentPoints != 2900 || st.Owns(rainbow)) return "ADMIN01 changed what was earned!";
            }

            st.FollowTrialClock(now.AddMinutes(59));
            if (st.LentStar != MascotCatalog.MaxStar) return "ADMIN01 ended too early!";
            st.FollowTrialClock(now.AddHours(1));
            for (int round = 0; round < 2; round++, st.EndTrial(), st = Reopen(st))
                for (int i = 0; i < stars.Length; i++)
                    if (st.GetMascotStar(MascotCatalog.All[i]) != stars[i] || st.GetFormStar(MascotCatalog.All[i]) != forms[i] || st.GetActiveLevel() != level) return "The stars were not given back after ADMIN01!";
            if (st.CanWear(rainbow) || st.Redeem("ADMIN01", now) != GiftResult.AlreadyUsed) return "ADMIN01 could be used again!";

            // Four stars for three days; a mascot that has reached five itself keeps them.
            long earned = MascotCatalog.GetRequiredExp(MascotKind.Phoenix, MascotCatalog.MaxStar) - st.PhoenixExp;
            st.PhoenixExp += earned;
            st.TotalKeys += earned;
            stars[Array.IndexOf(MascotCatalog.All, MascotKind.Phoenix)] = MascotCatalog.MaxStar;
            if (st.Redeem("btsoft-thuongtet", now) != GiftResult.Accepted || st.TrialLeft != TimeSpan.FromDays(3)) return "BTSOFT-THUONGTET was not accepted for three days!";
            for (int round = 0; round < 2; round++, st = Reopen(st))
            {
                foreach (MascotKind kind in MascotCatalog.All)
                {
                    int own = stars[Array.IndexOf(MascotCatalog.All, kind)];
                    if (st.GetMascotStar(kind) != Math.Max(own, 4) || st.IsStarLent(kind) != (own < 4)) return "BTSOFT-THUONGTET lends the wrong star to " + kind + "!";
                }
                foreach (ShopItemDef item in ShopCatalog.Items)
                    if (!st.CanWear(item)) return "BTSOFT-THUONGTET does not lend " + item.Id + "!";
                if (st.Redeem("DATFREE2h", now) == GiftResult.Accepted) return "Two gift codes ran at once!";
            }
            st.FollowTrialClock(now.AddDays(3).AddSeconds(-1));
            if (st.LentStar != 4) return "BTSOFT-THUONGTET ended too early!";
            st.FollowTrialClock(now.AddDays(3));
            st.EndTrial();
            for (int i = 0; i < stars.Length; i++)
                if (st.GetMascotStar(MascotCatalog.All[i]) != stars[i]) return "The stars were not given back after BTSOFT-THUONGTET!";
            if (st.CanWear(rainbow) || st.Redeem("BTSOFT-THUONGTET", now) != GiftResult.AlreadyUsed) return "BTSOFT-THUONGTET could be used again!";
            return null;
        }
    }
}
