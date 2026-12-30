using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;

// Windows libraries are only taken from the Windows folder, never from the folder the app was started in.
[assembly: DefaultDllImportSearchPaths(DllImportSearchPath.System32)]

namespace DesktopDragon3D
{
    // =========================================================================
    // THE BUILDING BLOCKS, ALL FROM WINDOWS ITSELF (CNG): AES-256-GCM, ECDH P-256, PBKDF2, AND HKDF ON TOP
    // =========================================================================
    internal static unsafe class SecureBox
    {
        public const int NonceSize = 12;
        public const int TagSize = 16;
        public const int PublicSize = 64;
        private const int BlobHeader = 8;
        private static readonly byte[] PublicBlobStart = new byte[] { 0x45, 0x43, 0x4B, 0x31, 32, 0, 0, 0 };    // "ECK1", 32 bytes per coordinate

        [StructLayout(LayoutKind.Sequential)]
        private struct CipherInfo
        {
            public int Size;
            public int Version;
            public byte* Nonce;
            public int NonceLength;
            public byte* Extra;
            public int ExtraLength;
            public byte* Tag;
            public int TagLength;
            public byte* MacContext;
            public int MacContextLength;
            public int ExtraTotal;
            public long DataTotal;
            public int Flags;
        }

        [DllImport("bcrypt.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
        private static extern int BCryptOpenAlgorithmProvider(out IntPtr algorithm, string id, string provider, int flags);

        [DllImport("bcrypt.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
        private static extern int BCryptSetProperty(IntPtr handle, string name, string value, int size, int flags);

        [DllImport("bcrypt.dll", ExactSpelling = true)]
        private static extern int BCryptGenerateSymmetricKey(IntPtr algorithm, out IntPtr key, IntPtr room, int roomSize, byte[] secret, int secretSize, int flags);

        [DllImport("bcrypt.dll", ExactSpelling = true)]
        private static extern int BCryptDestroyKey(IntPtr key);

        [DllImport("bcrypt.dll", ExactSpelling = true)]
        private static extern int BCryptEncrypt(IntPtr key, byte* input, int inputSize, ref CipherInfo info, IntPtr iv, int ivSize, byte* output, int outputSize, out int written, int flags);

        [DllImport("bcrypt.dll", ExactSpelling = true)]
        private static extern int BCryptDecrypt(IntPtr key, byte* input, int inputSize, ref CipherInfo info, IntPtr iv, int ivSize, byte* output, int outputSize, out int written, int flags);

        [DllImport("bcrypt.dll", ExactSpelling = true)]
        private static extern int BCryptDeriveKeyPBKDF2(IntPtr prf, byte[] password, int passwordSize, byte[] salt, int saltSize, long iterations, byte[] key, int keySize, int flags);

        private static readonly IntPtr AesGcm = OpenAesGcm();
        private static readonly IntPtr HmacSha256 = OpenAlgorithm("SHA256", 8);     // 8: as HMAC

        private static IntPtr OpenAlgorithm(string id, int flags)
        {
            IntPtr handle;
            Check(BCryptOpenAlgorithmProvider(out handle, id, null, flags));
            return handle;
        }

        private static IntPtr OpenAesGcm()
        {
            const string mode = "ChainingModeGCM";
            IntPtr handle = OpenAlgorithm("AES", 0);
            Check(BCryptSetProperty(handle, "ChainingMode", mode, (mode.Length + 1) * 2, 0));
            return handle;
        }

        private static void Check(int status)
        {
            if (status < 0) throw new CryptographicException(status);
        }

        public static byte[] Random(int size)
        {
            byte[] b = new byte[size];
            using (RNGCryptoServiceProvider rng = new RNGCryptoServiceProvider()) rng.GetBytes(b);
            return b;
        }

        // nonce + ciphertext + tag. extra is not hidden, but cannot be changed either.
        public static byte[] Seal(byte[] key, byte[] plain, byte[] extra)
        {
            return Seal(key, Random(NonceSize), plain, extra);
        }

        private static byte[] Seal(byte[] key, byte[] nonce, byte[] plain, byte[] extra)
        {
            byte[] packet = new byte[NonceSize + plain.Length + TagSize];
            Buffer.BlockCopy(nonce, 0, packet, 0, NonceSize);
            Check(Run(true, key, packet, plain, extra));
            return packet;
        }

        // Null when it was not sealed with this key and this extra.
        public static byte[] Open(byte[] key, byte[] packet, byte[] extra)
        {
            if (packet == null || packet.Length < NonceSize + TagSize) return null;
            byte[] plain = new byte[packet.Length - NonceSize - TagSize];
            return Run(false, key, packet, plain, extra) < 0 ? null : plain;
        }

        private static int Run(bool seal, byte[] key, byte[] packet, byte[] plain, byte[] extra)
        {
            IntPtr handle;
            Check(BCryptGenerateSymmetricKey(AesGcm, out handle, IntPtr.Zero, 0, key, key.Length, 0));
            try
            {
                // An empty array has no address, so those are lent one byte.
                fixed (byte* box = packet, text = plain.Length == 0 ? new byte[1] : plain, more = extra.Length == 0 ? new byte[1] : extra)
                {
                    CipherInfo info = new CipherInfo();
                    info.Size = sizeof(CipherInfo);
                    info.Version = 1;
                    info.Nonce = box;
                    info.NonceLength = NonceSize;
                    info.Extra = more;
                    info.ExtraLength = extra.Length;
                    info.Tag = box + NonceSize + plain.Length;
                    info.TagLength = TagSize;
                    int written;
                    return seal
                        ? BCryptEncrypt(handle, text, plain.Length, ref info, IntPtr.Zero, 0, box + NonceSize, plain.Length, out written, 0)
                        : BCryptDecrypt(handle, box + NonceSize, plain.Length, ref info, IntPtr.Zero, 0, text, plain.Length, out written, 0);
                }
            }
            finally { BCryptDestroyKey(handle); }
        }

        public static byte[] Hmac(byte[] key, params byte[][] parts)
        {
            using (HMACSHA256 h = new HMACSHA256(key)) return h.ComputeHash(Join(parts));
        }

        // HKDF (RFC 5869)
        public static byte[] Derive(byte[] secret, byte[] salt, byte[] purpose, int size)
        {
            byte[] prk = Hmac(salt, secret), block = new byte[0], result = new byte[size];
            for (int done = 0, n = 1; done < size; done += block.Length, n++)
            {
                block = Hmac(prk, block, purpose, new byte[] { (byte)n });
                Buffer.BlockCopy(block, 0, result, done, Math.Min(block.Length, size - done));
            }
            Array.Clear(prk, 0, prk.Length);
            return result;
        }

        // Makes guessing a short secret expensive.
        public static byte[] DeriveSlowly(string secret, string purpose, int rounds, int size)
        {
            byte[] s = Encoding.UTF8.GetBytes(secret), p = Encoding.UTF8.GetBytes(purpose), key = new byte[size];
            Check(BCryptDeriveKeyPBKDF2(HmacSha256, s, s.Length, p, p.Length, rounds, key, size, 0));
            return key;
        }

        public static byte[] NewPrivateKey()
        {
            CngKeyCreationParameters how = new CngKeyCreationParameters();
            how.ExportPolicy = CngExportPolicies.AllowPlaintextExport;
            using (CngKey key = CngKey.Create(CngAlgorithm.ECDiffieHellmanP256, null, how))
                return key.Export(CngKeyBlobFormat.EccPrivateBlob);
        }

        public static byte[] PublicOf(byte[] privateKey)
        {
            return Part(privateKey, BlobHeader, PublicSize);
        }

        // The secret two people share. Windows refuses a public key that is not a point of the curve.
        public static byte[] Agree(byte[] privateKey, byte[] otherPublic)
        {
            using (CngKey mine = CngKey.Import(privateKey, CngKeyBlobFormat.EccPrivateBlob))
            using (CngKey other = CngKey.Import(Join(PublicBlobStart, otherPublic), CngKeyBlobFormat.EccPublicBlob))
            using (ECDiffieHellmanCng dh = new ECDiffieHellmanCng(mine))
            {
                dh.KeyDerivationFunction = ECDiffieHellmanKeyDerivationFunction.Hash;
                dh.HashAlgorithm = CngAlgorithm.Sha256;
                return dh.DeriveKeyMaterial(other);
            }
        }

        public static byte[] Join(params byte[][] parts)
        {
            int size = 0, at = 0;
            foreach (byte[] p in parts) size += p.Length;
            byte[] all = new byte[size];
            foreach (byte[] p in parts)
            {
                Buffer.BlockCopy(p, 0, all, at, p.Length);
                at += p.Length;
            }
            return all;
        }

        public static byte[] Part(byte[] data, int start, int size)
        {
            byte[] part = new byte[size];
            Buffer.BlockCopy(data, start, part, 0, size);
            return part;
        }

        public static bool Same(byte[] a, byte[] b)
        {
            if (a == null || b == null || a.Length != b.Length) return false;
            int diff = 0;
            for (int i = 0; i < a.Length; i++) diff |= a[i] ^ b[i];
            return diff == 0;
        }

        // Only a few sizes ever travel, so the length of a letter does not tell how much was written.
        public static byte[] Pad(byte[] data, int around)
        {
            int size = 512;
            while (size < data.Length) size = size < 4096 ? size * 2 : size + 4096;
            byte[] padded = new byte[size + around];
            Buffer.BlockCopy(data, 0, padded, 0, data.Length);
            return padded;
        }

        private static byte[] Bytes(string hex)
        {
            byte[] b = new byte[hex.Length / 2];
            for (int i = 0; i < b.Length; i++) b[i] = Convert.ToByte(hex.Substring(i * 2, 2), 16);
            return b;
        }

        // The published answers of NIST (GCM), RFC 5869 (HKDF) and the usual PBKDF2-SHA256 test.
        public static string SelfTest()
        {
            byte[] key = Bytes("feffe9928665731c6d6a8f9467308308feffe9928665731c6d6a8f9467308308");
            byte[] plain = Bytes("d9313225f88406e5a55909c5aff5269a86a7a9531534f7da2e4c303d8a318a721c3c0c95956809532fcf0e2449a6b525b16aedf5aa0de657ba637b39");
            byte[] extra = Bytes("feedfacedeadbeeffeedfacedeadbeefabaddad2");
            byte[] box = Seal(key, Bytes("cafebabefacedbaddecaf888"), plain, extra);
            if (!Same(box, Bytes("cafebabefacedbaddecaf888" + "522dc1f099567d07f47f37a32a84427d643a8cdcbfe5c0c97598a2bd2555d1aa8cb08e48590dbb3da7b08b1056828838c5f61e6393ba7a0abcc9f662" + "76fc6ece0f4e1768cddf8853bb2d551b")))
                return "FAIL: AES-256-GCM gives another answer than NIST";
            if (!Same(Open(key, box, extra), plain)) return "FAIL: AES-256-GCM does not open its own packet";
            for (int i = 0; i < box.Length; i++)
            {
                box[i] ^= 1;
                if (Open(key, box, extra) != null) return "FAIL: AES-256-GCM accepted a changed packet";
                box[i] ^= 1;
            }
            extra[0] ^= 1;
            if (Open(key, box, extra) != null) return "FAIL: AES-256-GCM accepted a changed header";
            if (Open(key, Seal(key, new byte[0], new byte[0]), new byte[0]).Length != 0) return "FAIL: AES-256-GCM cannot seal nothing";

            byte[] ikm = new byte[22];
            for (int i = 0; i < ikm.Length; i++) ikm[i] = 0x0b;
            if (!Same(Derive(ikm, Bytes("000102030405060708090a0b0c"), Bytes("f0f1f2f3f4f5f6f7f8f9"), 42), Bytes("3cb25f25faacd57a90434f64d0362f2a2d2d0a90cf1a5a4c5db02d56ecc4c5bf34007208d5b887185865")))
                return "FAIL: HKDF gives another answer than RFC 5869";
            if (!Same(DeriveSlowly("password", "salt", 4096, 32), Bytes("c5e478d59288c841aa530db6845c4c8d962893a001ce4e11a4963873aa98134a")))
                return "FAIL: PBKDF2 gives another answer than published";
            return null;
        }
    }

    // =========================================================================
    // DOUBLE RATCHET: EVERY LETTER HAS A KEY OF ITS OWN, FORGOTTEN ONCE USED
    // Stealing today's keys opens none of yesterday's letters, and as soon as both have written
    // again, none of tomorrow's. The leader is the one whose friend code sorts first.
    // =========================================================================
    internal sealed class Ratchet
    {
        private const int IdSize = 8;
        private const int HeaderSize = IdSize + SecureBox.PublicSize + 8;
        private const int MaxSkip = 1000;           // letters that may be missing in a row
        private const int MaxKept = 2000;
        private const int KeepDays = 16;            // a little longer than a sender repeats a letter

        private sealed class Kept
        {
            public byte[] Public;
            public int Number;
            public byte[] Key;
            public DateTime Utc;
        }

        public byte[] Id;
        public bool Confirmed;                      // the other side has used it
        private byte[] _root;
        private byte[] _mine;                       // private key of this side's current step
        private byte[] _theirs;                     // public key of the other side's current step
        private byte[] _sendChain;                  // null: nothing to write with yet
        private byte[] _readChain;
        private int _sent;
        private int _sentBefore;
        private int _read;
        private List<Kept> _kept = new List<Kept>();

        private Ratchet() { }

        // Leader: answer is a new private key. Everything needed later is inside, so forget it afterwards.
        public static Ratchet Lead(byte[] myIdentity, byte[] theirIdentity, byte[] answer, byte[] theirOffer)
        {
            Ratchet r = Begin(SecureBox.Agree(myIdentity, theirIdentity), SecureBox.Agree(myIdentity, theirOffer), SecureBox.Agree(answer, theirIdentity), SecureBox.Agree(answer, theirOffer),
                SecureBox.PublicOf(myIdentity), theirIdentity, SecureBox.PublicOf(answer), theirOffer);
            r._theirs = theirOffer;
            r.NewStep();
            return r;
        }

        public static Ratchet Follow(byte[] myIdentity, byte[] theirIdentity, byte[] offer, byte[] theirAnswer)
        {
            Ratchet r = Begin(SecureBox.Agree(myIdentity, theirIdentity), SecureBox.Agree(offer, theirIdentity), SecureBox.Agree(myIdentity, theirAnswer), SecureBox.Agree(offer, theirAnswer),
                theirIdentity, SecureBox.PublicOf(myIdentity), theirAnswer, SecureBox.PublicOf(offer));
            r._mine = offer;
            r._theirs = theirAnswer;
            r._sendChain = r._readChain;            // the follower writes with the chain the leader reads
            r._readChain = null;
            return r;
        }

        private static Ratchet Begin(byte[] ii, byte[] io, byte[] ai, byte[] ao, byte[] leader, byte[] follower, byte[] answer, byte[] offer)
        {
            byte[] secret = SecureBox.Join(ii, io, ai, ao);
            byte[] all = SecureBox.Derive(secret, new byte[32], SecureBox.Join(Encoding.ASCII.GetBytes("TL3D_RATCHET_V1|"), leader, follower, answer, offer), 64 + IdSize);
            Array.Clear(secret, 0, secret.Length);
            Ratchet r = new Ratchet();
            r._root = SecureBox.Part(all, 0, 32);
            r._readChain = SecureBox.Part(all, 32, 32);
            r.Id = SecureBox.Part(all, 64, IdSize);
            return r;
        }

        private byte[] TurnRoot()
        {
            byte[] both = SecureBox.Derive(SecureBox.Agree(_mine, _theirs), _root, Encoding.ASCII.GetBytes("TL3D_RATCHET_STEP_V1"), 64);
            _root = SecureBox.Part(both, 0, 32);
            return SecureBox.Part(both, 32, 32);
        }

        private void NewStep()
        {
            _mine = SecureBox.NewPrivateKey();
            _sendChain = TurnRoot();
            _sentBefore = _sent;
            _sent = 0;
        }

        private static byte[] TakeKey(ref byte[] chain)
        {
            byte[] key = SecureBox.Hmac(chain, new byte[] { 1 });
            chain = SecureBox.Hmac(chain, new byte[] { 2 });
            return key;
        }

        public byte[] Seal(byte[] plain)
        {
            byte[] header = SecureBox.Join(Id, SecureBox.PublicOf(_mine), BitConverter.GetBytes(_sentBefore), BitConverter.GetBytes(_sent));
            byte[] key = TakeKey(ref _sendChain);
            _sent++;
            byte[] packet = SecureBox.Join(header, SecureBox.Seal(key, plain, header));
            Array.Clear(key, 0, key.Length);
            return packet;
        }

        // Null when it cannot be read. This object stays as it was: after stands for the state once the
        // letter has really been taken, so one that has to come again can still be read then.
        public byte[] Open(byte[] packet, out Ratchet after)
        {
            after = null;
            if (packet == null || packet.Length < HeaderSize) return null;
            byte[] header = SecureBox.Part(packet, 0, HeaderSize);
            if (!SecureBox.Same(SecureBox.Part(header, 0, IdSize), Id)) return null;
            byte[] theirs = SecureBox.Part(header, IdSize, SecureBox.PublicSize);
            int before = BitConverter.ToInt32(header, IdSize + SecureBox.PublicSize), number = BitConverter.ToInt32(header, IdSize + SecureBox.PublicSize + 4);
            if (before < 0 || number < 0) return null;

            Ratchet next = (Ratchet)MemberwiseClone();
            next._kept = new List<Kept>(_kept);
            byte[] key;
            Kept old = next._kept.Find(delegate(Kept k) { return k.Number == number && SecureBox.Same(k.Public, theirs); });
            if (old != null)
            {
                next._kept.Remove(old);
                key = old.Key;
            }
            else
            {
                if (!SecureBox.Same(theirs, next._theirs))
                {
                    if (!next.SkipTo(before)) return null;
                    next._theirs = theirs;
                    next._readChain = next.TurnRoot();
                    next._read = 0;
                    next.NewStep();
                }
                if (next._readChain == null || number < next._read || !next.SkipTo(number)) return null;
                key = TakeKey(ref next._readChain);
                next._read++;
            }
            byte[] plain = SecureBox.Open(key, SecureBox.Part(packet, HeaderSize, packet.Length - HeaderSize), header);
            if (plain == null) return null;
            DateTime now = DateTime.UtcNow;
            next._kept.RemoveAll(delegate(Kept k) { return (now - k.Utc).TotalDays > KeepDays; });
            if (next._kept.Count > MaxKept) next._kept.RemoveRange(0, next._kept.Count - MaxKept);
            next.Confirmed = true;
            after = next;
            return plain;
        }

        private bool SkipTo(int number)
        {
            if (_readChain == null) return true;
            if (number - _read > MaxSkip) return false;
            for (; _read < number; _read++) _kept.Add(new Kept { Public = _theirs, Number = _read, Key = TakeKey(ref _readChain), Utc = DateTime.UtcNow });
            return true;
        }

        private static void WriteOptional(BinaryWriter bw, byte[] b)
        {
            bw.Write(b != null);
            if (b != null) bw.Write(b);
        }

        private static byte[] ReadExactly(BinaryReader br, int size)
        {
            byte[] b = br.ReadBytes(size);
            if (b.Length != size) throw new EndOfStreamException();
            return b;
        }

        public void Write(BinaryWriter bw)
        {
            bw.Write(Id);
            bw.Write(Confirmed);
            bw.Write(_root);
            bw.Write(_mine.Length);
            bw.Write(_mine);
            bw.Write(_theirs);
            WriteOptional(bw, _sendChain);
            WriteOptional(bw, _readChain);
            bw.Write(_sent);
            bw.Write(_sentBefore);
            bw.Write(_read);
            bw.Write(_kept.Count);
            foreach (Kept k in _kept)
            {
                bw.Write(k.Public);
                bw.Write(k.Number);
                bw.Write(k.Key);
                bw.Write(k.Utc.Ticks);
            }
        }

        public static Ratchet Read(BinaryReader br)
        {
            Ratchet r = new Ratchet();
            r.Id = ReadExactly(br, IdSize);
            r.Confirmed = br.ReadBoolean();
            r._root = ReadExactly(br, 32);
            r._mine = ReadExactly(br, br.ReadInt32());
            r._theirs = ReadExactly(br, SecureBox.PublicSize);
            if (br.ReadBoolean()) r._sendChain = ReadExactly(br, 32);
            if (br.ReadBoolean()) r._readChain = ReadExactly(br, 32);
            r._sent = br.ReadInt32();
            r._sentBefore = br.ReadInt32();
            r._read = br.ReadInt32();
            for (int n = br.ReadInt32(); n > 0; n--)
                r._kept.Add(new Kept { Public = ReadExactly(br, SecureBox.PublicSize), Number = br.ReadInt32(), Key = ReadExactly(br, 32), Utc = new DateTime(br.ReadInt64(), DateTimeKind.Utc) });
            return r;
        }

        private Ratchet Copy()
        {
            using (MemoryStream ms = new MemoryStream())
            {
                Write(new BinaryWriter(ms));
                ms.Position = 0;
                return Read(new BinaryReader(ms));
            }
        }

        // Two people write in random order; letters get lost, come late, come twice, and both restart now and then.
        public static string SelfTest()
        {
            byte[] a = SecureBox.NewPrivateKey(), b = SecureBox.NewPrivateKey(), answer = SecureBox.NewPrivateKey(), offer = SecureBox.NewPrivateKey();
            Ratchet[] side = new Ratchet[]
            {
                Lead(a, SecureBox.PublicOf(b), answer, SecureBox.PublicOf(offer)),
                Follow(b, SecureBox.PublicOf(a), offer, SecureBox.PublicOf(answer))
            };
            Random rng = new Random(20);
            List<byte[]>[] way = new List<byte[]>[] { new List<byte[]>(), new List<byte[]>() };
            List<byte[]> texts = new List<byte[]>(), used = new List<byte[]>();
            int read = 0;
            for (int i = 0; i < 600; i++)
            {
                int who = rng.Next(2), other = 1 - who;
                if (rng.Next(2) == 0)
                {
                    byte[] text = Encoding.UTF8.GetBytes("Tin số " + i);
                    way[other].Add(side[who].Seal(SecureBox.Join(BitConverter.GetBytes(texts.Count), text)));
                    texts.Add(text);
                    continue;
                }
                if (way[who].Count == 0) continue;
                int at = rng.Next(3) == 0 ? rng.Next(way[who].Count) : 0;
                byte[] packet = way[who][at];
                way[who].RemoveAt(at);
                if (rng.Next(12) == 0) continue;            // lost
                Ratchet after;
                packet[packet.Length - 1] ^= 4;
                if (side[who].Open(packet, out after) != null) return "FAIL: Ratchet accepted a changed letter";
                packet[packet.Length - 1] ^= 4;
                byte[] plain = side[who].Open(packet, out after);
                if (plain == null || !SecureBox.Same(SecureBox.Part(plain, 4, plain.Length - 4), texts[BitConverter.ToInt32(plain, 0)])) return "FAIL: Ratchet lost a letter";
                side[who] = rng.Next(4) == 0 ? after.Copy() : after;
                read++;
                if (side[who].Open(packet, out after) != null) return "FAIL: Ratchet read a letter twice";
                if (who == 1) used.Add(packet);
            }
            // Whoever steals everything the reader has now still opens none of the old letters.
            Ratchet none;
            foreach (byte[] packet in used) if (side[1].Copy().Open(packet, out none) != null) return "FAIL: Ratchet kept an old key";
            return read < 150 ? "FAIL: Ratchet test did not read enough" : null;
        }
    }
}
