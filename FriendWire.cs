using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace DesktopDragon3D
{
    // =========================================================================
    // WHO THE USER IS TO FRIENDS: A KEY PAIR, AND A SHORT CODE MADE FROM ITS PUBLIC HALF
    // The code is all a friend needs to find this mailbox. Messages are locked with a
    // secret that only the two key pairs can work out, so the relays never see their text.
    // =========================================================================
    internal sealed class FriendIdentity
    {
        public const int PublicSize = SecureBox.PublicSize;
        private const string CodeLetters = "0123456789ABCDEFGHJKMNPQRSTVWXYZ";      // no I, L, O, U: they are misread

        public readonly byte[] PrivateBlob;
        public readonly byte[] Public;
        public readonly string Code;

        public FriendIdentity(byte[] privateBlob)
        {
            PrivateBlob = privateBlob;
            CngKey.Import(privateBlob, CngKeyBlobFormat.EccPrivateBlob).Dispose();      // throws when it is damaged
            Public = SecureBox.PublicOf(privateBlob);
            Code = CodeOf(Public);
        }

        public static FriendIdentity Create()
        {
            return new FriendIdentity(SecureBox.NewPrivateKey());
        }

        // Only this user can know it, so nobody else can empty the mailbox.
        public string MailboxClientId
        {
            get { return "TL3DF_" + Hex(Hash("TL3D_FRIEND_MAILBOX_V1|", PrivateBlob), 12); }
        }

        // The envelope between two people. Its keys never change: they prove who wrote, and hide everything
        // that is not a message. The messages inside have keys of their own, see Ratchet.
        public FriendKeys KeysFor(byte[] otherPublic, bool sending)
        {
            byte[] secret = SecureBox.Agree(PrivateBlob, otherPublic);
            byte[] from = sending ? Public : otherPublic, to = sending ? otherPublic : Public;
            return new FriendKeys(Hash("TL3D_FRIEND_AES_V1|", secret, from, to), Hash("TL3D_FRIEND_MAC_V1|", secret, from, to));
        }

        // Forty digits that are the same on both sides only when nobody stands in between.
        public string SafetyNumber(byte[] otherPublic)
        {
            bool first = string.CompareOrdinal(Code, CodeOf(otherPublic)) < 0;
            byte[] h = Hash("TL3D_SAFETY_NUMBER_V1|", first ? Public : otherPublic, first ? otherPublic : Public);
            StringBuilder sb = new StringBuilder();
            for (int i = 0; i < 8; i++)
            {
                if (i > 0) sb.Append(i == 4 ? "\n" : "  ");
                sb.Append((BitConverter.ToUInt32(h, i * 4) % 100000).ToString("00000"));
            }
            return sb.ToString();
        }

        // Fifteen letters of hash and one that catches typing mistakes.
        public static string CodeOf(byte[] publicKey)
        {
            byte[] h = Hash("TL3D_FRIEND_CODE_V1|", publicKey);
            StringBuilder code = new StringBuilder(16);
            for (int i = 0; i < 15; i++)
            {
                int bit = i * 5, value = (h[bit / 8] << 8) | h[bit / 8 + 1];
                code.Append(CodeLetters[(value >> (11 - bit % 8)) & 31]);
            }
            code.Append(CheckLetter(code.ToString()));
            return code.ToString();
        }

        private static char CheckLetter(string first15)
        {
            return CodeLetters[Hash("TL3D_FRIEND_CHECK_V1|", Encoding.ASCII.GetBytes(first15))[0] & 31];
        }

        // Finds a friend code in what was typed or pasted, even inside a sentence. Null when there is none.
        public static string FindCode(string text)
        {
            string clean = (text ?? "").ToUpperInvariant();
            foreach (Match m in Regex.Matches(clean, "(?<![0-9A-Z])(?=([0-9A-Z]{4}(?:[-\\s]?[0-9A-Z]{4}){3})(?![0-9A-Z]))"))
            {
                string code = Regex.Replace(m.Groups[1].Value, "[-\\s]", "").Replace('O', '0').Replace('I', '1').Replace('L', '1');
                if (code[15] == CheckLetter(code.Substring(0, 15))) return code;
            }
            return null;
        }

        public static string ShowCode(string code)
        {
            return code.Length != 16 ? code : code.Substring(0, 4) + "-" + code.Substring(4, 4) + "-" + code.Substring(8, 4) + "-" + code.Substring(12, 4);
        }

        public static string TopicOf(string code)
        {
            return "tl3d/v6/u/" + Hex(Hash("ThanLong3D_FriendBox_v1|", Encoding.ASCII.GetBytes(code)), 12);
        }

        // Everyone who has the code can use these: they hide who is writing from the relays, not from the code's holders.
        public static FriendKeys BoxKeys(string code)
        {
            byte[] c = Encoding.ASCII.GetBytes(code);
            return new FriendKeys(Hash("TL3D_FRIEND_BOX_AES_V1|", c), Hash("TL3D_FRIEND_BOX_MAC_V1|", c));
        }

        private static byte[] Hash(string label, params byte[][] parts)
        {
            using (SHA256Managed sha = new SHA256Managed())
            {
                byte[] l = Encoding.ASCII.GetBytes(label);
                sha.TransformBlock(l, 0, l.Length, null, 0);
                foreach (byte[] p in parts) sha.TransformBlock(p, 0, p.Length, null, 0);
                sha.TransformFinalBlock(l, 0, 0);
                return sha.Hash;
            }
        }

        private static string Hex(byte[] data, int count)
        {
            StringBuilder sb = new StringBuilder(count * 2);
            for (int i = 0; i < count; i++) sb.Append(data[i].ToString("x2"));
            return sb.ToString();
        }
    }

    internal sealed class FriendKeys
    {
        private readonly byte[] _aes;
        private readonly byte[] _mac;

        public FriendKeys(byte[] aes, byte[] mac)
        {
            _aes = aes;
            _mac = mac;
        }

        public byte[] Seal(byte[] plain) { return RoomPacketCrypto.Seal(_aes, _mac, plain); }
        public byte[] Open(byte[] packet) { return RoomPacketCrypto.Open(_aes, _mac, packet); }
    }

    // =========================================================================
    // THE WAY MESSAGES TRAVEL. EVENTS COME FROM OTHER THREADS.
    // =========================================================================
    internal interface IFriendWire : IDisposable
    {
        event Action<byte[]> Received;
        event Action Connected;         // connected, or connected again
        bool IsConnected { get; }
        void Open(string topic, string clientId);
        // keep: hold it for a friend who is away. done tells whether a relay took it.
        void Send(string topic, byte[] packet, bool keep, Action<bool> done);
    }

    // A mailbox on both relays at once: friends meet even when one of them is down or blocked. Everything then
    // arrives twice, which the hub sorts out.
    internal sealed class RelayFriendWire : IFriendWire
    {
        private sealed class Letter
        {
            public string Topic;
            public byte[] Packet;
            public bool Keep;
            public Action<bool> Done;
        }

        private readonly List<MqttTlsRelayClient> _relays = new List<MqttTlsRelayClient>();
        private readonly Queue<Letter> _letters = new Queue<Letter>();
        private Thread _sender;
        private bool _closing;

        public event Action<byte[]> Received;
        public event Action Connected;

        public bool IsConnected
        {
            get { return _relays.Exists(delegate(MqttTlsRelayClient r) { return r.IsConnected; }); }
        }

        public void Open(string topic, string clientId)
        {
            foreach (string host in MqttTlsRelayClient.RelayHosts)
            {
                MqttTlsRelayClient relay = MqttTlsRelayClient.OpenMailbox(host, topic, clientId);
                relay.PayloadReceived += delegate(byte[] packet) { if (Received != null) Received(packet); };
                relay.ConnectionStateChanged += delegate(bool on, string status) { if (on && Connected != null) Connected(); };
                _relays.Add(relay);
            }
            foreach (MqttTlsRelayClient relay in _relays) relay.Start();
            _sender = new Thread(SendLetters);
            _sender.IsBackground = true;
            _sender.Name = "TL3D_FriendSender";
            _sender.Start();
        }

        public void Send(string topic, byte[] packet, bool keep, Action<bool> done)
        {
            lock (_letters)
            {
                if (_closing) return;
                _letters.Enqueue(new Letter { Topic = topic, Packet = packet, Keep = keep, Done = done });
                Monitor.Pulse(_letters);
            }
        }

        // A slow network must hold up neither the mascot nor the windows.
        private void SendLetters()
        {
            while (true)
            {
                Letter letter;
                lock (_letters)
                {
                    while (_letters.Count == 0)
                    {
                        if (_closing) return;
                        Monitor.Wait(_letters);
                    }
                    letter = _letters.Dequeue();
                }
                bool taken = false;
                foreach (MqttTlsRelayClient relay in _relays) taken |= relay.Publish(letter.Topic, letter.Packet, letter.Keep);
                if (letter.Done != null) letter.Done(taken);
            }
        }

        public void Dispose()
        {
            lock (_letters)
            {
                _closing = true;
                Monitor.Pulse(_letters);
            }
            if (_sender != null) _sender.Join(700);     // the last goodbyes
            foreach (MqttTlsRelayClient relay in _relays) relay.Dispose();
        }
    }

    // Mailboxes in memory, for the self-test: a closed one keeps what arrives, like the relays do.
    internal sealed class LocalFriendWire : IFriendWire
    {
        internal sealed class Post
        {
            public readonly Dictionary<string, LocalFriendWire> Open = new Dictionary<string, LocalFriendWire>();
            public readonly Dictionary<string, List<byte[]>> Waiting = new Dictionary<string, List<byte[]>>();
            public int Copies = 2;          // as if both relays delivered
            public bool LoseEverything;
            public byte[] Last;
        }

        private readonly Post _post;
        private string _topic;

        public event Action<byte[]> Received;
        public event Action Connected;

        public LocalFriendWire(Post post) { _post = post; }
        public bool IsConnected { get { return _topic != null; } }

        public void Open(string topic, string clientId)
        {
            _topic = topic;
            _post.Open[topic] = this;
            Connected();
            List<byte[]> waiting;
            if (!_post.Waiting.TryGetValue(topic, out waiting)) return;
            _post.Waiting.Remove(topic);
            foreach (byte[] packet in waiting) Received(packet);
        }

        public void Send(string topic, byte[] packet, bool keep, Action<bool> done)
        {
            LocalFriendWire to;
            _post.Last = packet;
            if (!_post.LoseEverything)
            {
                if (_post.Open.TryGetValue(topic, out to))
                {
                    for (int i = 0; i < _post.Copies; i++) to.Received(packet);
                }
                else if (keep)
                {
                    if (!_post.Waiting.ContainsKey(topic)) _post.Waiting[topic] = new List<byte[]>();
                    _post.Waiting[topic].Add(packet);
                }
            }
            if (done != null) done(true);
        }

        public void Dispose()
        {
            if (_topic != null) _post.Open.Remove(_topic);
            _topic = null;
        }
    }
}
