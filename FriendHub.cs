using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading;

namespace DesktopDragon3D
{
    internal sealed class FriendContact
    {
        public byte[] Public;
        public string Code;
        public string Name;
        public MascotKind Mascot;
        public int Star = 1;
        public bool Gone;                   // one of the two ended the friendship; the messages are still here
        public DateTime LastSeenUtc;        // MinValue: never

        // Known only while the app runs
        public DateTime HeardUtc;           // last sign of life, MinValue once the friend said goodbye
        public TimeSpan ClockGap;           // how far the friend's clock is behind this one
        public Guid HelloId;                // our last hello; its answer proves the friend is here right now
        public DateTime HelloUtc;

        public bool IsOnline { get { return !Gone && (DateTime.UtcNow - HeardUtc).TotalSeconds < 150; } }
    }

    internal sealed class GroupMember
    {
        public byte[] Public;
        public string Code;
        public string Name;
    }

    internal sealed class FriendGroup
    {
        public Guid Id;
        public string Name;
        public string OwnerCode;
        public int Version;                 // goes up with every change the owner makes
        public bool Gone;                   // the user left or was taken out
        public List<GroupMember> Members = new List<GroupMember>();     // the user is one of them

        public GroupMember Find(string code)
        {
            return Members.Find(delegate(GroupMember m) { return m.Code == code; });
        }
    }

    internal enum ChatLineKind { Text = 0, RoomInvite = 1, Note = 2, Sticker = 3, Image = 4 }

    internal sealed class ChatLine
    {
        public Guid Id;
        public ChatLineKind Kind;
        public string FromCode = "";        // "" = the user
        public string FromName = "";
        public string Text = "";            // for an invite: the room code
        public DateTime Utc;
        public int Wanted;                  // people it goes to
        public int Got;                     // people whose app confirmed it
        public bool Sent;                   // a relay has it
        public bool Failed;                 // given up after two weeks

        public bool IsMine { get { return FromCode == "" && Kind != ChatLineKind.Note; } }
    }

    // One conversation: with a friend, or in a group.
    internal sealed class ChatThread
    {
        public FriendContact Friend;
        public FriendGroup Group;
        public List<ChatLine> Lines = new List<ChatLine>();
        public int Unread;
        public DateTime LastUtc;
        public string Draft = "";

        public string Title { get { return Group != null ? Group.Name : Friend.Name; } }
        public bool CanWrite { get { return Group != null ? !Group.Gone && Group.Members.Count > 1 : !Friend.Gone; } }
    }

    internal sealed class FriendRequest
    {
        public Guid Id;
        public byte[] Public;
        public string Code;
        public string Name;
        public MascotKind Mascot;
        public int Star = 1;
        public DateTime Utc;
    }

    // A request the user sent. Code is "" when it went to somebody in a battle room.
    internal sealed class SentRequest
    {
        public Guid Id;
        public string Code;
        public string Name;
        public DateTime Utc;
        public DateTime NextTryUtc;
        public int Tries;
    }

    internal enum AddFriendResult { Sent, BadCode, OwnCode, AlreadyFriends, Accepted, TooMany }

    // =========================================================================
    // FRIENDS, GROUPS AND THEIR MESSAGES, WITHOUT ANY ROOM
    // There is no server of our own: each message goes to every reader separately, and stays in
    // the sender's outbox until the reader's app confirms it. Everything here runs on the window
    // thread; what the wire brings in waits in a queue until Step.
    // =========================================================================
    internal sealed class FriendHub : IDisposable
    {
        public const int MaxText = 1000;
        public const int MaxName = 24;
        public const int MaxGroup = 20;
        private const int MaxFriends = 200;
        private const int MaxGroups = 50;
        private const int MaxRequests = 50;
        private const int MaxLines = 300;
        private const int FileVersion = 1;
        private const int KeepDays = 14;

        private enum Say : byte { Accept = 1, Ack = 2, Hello = 3, Here = 4, Beat = 5, Bye = 6, Unfriend = 7, Chat = 8, GroupInfo = 9, GroupLeave = 10,
            Locked = 11,                    // one of 7 to 10 (or 13), locked with a key of its own (since 1.7.0)
            Keys = 12,                      // the two agree on where those keys start
            ImageChunk = 13                 // encrypted photo part
        }

        private enum KeyStep : byte { Ask = 0, Offer = 1, Answer = 2 }

        private sealed class KeyOffer
        {
            public byte[] Private;
            public long Time;
        }

        // What the user shares with one other person. The one whose code sorts first leads: only the leader
        // starts a session, always with a fresh offer of the follower, so the two cannot disagree about it.
        private sealed class PersonKeys
        {
            public string Code;
            public byte[] Public;
            public Ratchet Session;         // null: none yet, or an app from before 1.7.0
            public long TheirTime;          // of the newest offer or answer taken from them
            public long MyTime;
            public List<KeyOffer> Offers = new List<KeyOffer>();        // follower: not answered yet
            public bool Checked;            // the user has compared the safety number

            // Known only while the app runs
            public bool Asked;
            public DateTime TroubleUtc;     // since when something cannot be read; MinValue: nothing
            public DateTime NextRepairUtc;
        }

        private sealed class OutLetter
        {
            public Guid Id;
            public Say Type;
            public string ToCode;
            public byte[] ToPublic;
            public byte[] Body;
            public byte[] Locked;           // the body as it travels; every repeat is the same
            public byte[] LockedWith;       // the session it was locked in
            public Guid Group;              // the group it belongs to, or empty
            public DateTime Utc;
            public DateTime NextTryUtc;
            public int Tries;
        }

        private readonly DragonStateData _state;
        private readonly IFriendWire _wire;
        private readonly string _path;      // null: nothing is kept on disk
        private FriendIdentity _me;
        private FriendKeys _myBox;
        private bool _open;

        private readonly List<OutLetter> _outbox = new List<OutLetter>();
        private readonly HashSet<string> _blocked = new HashSet<string>();
        private readonly HashSet<Guid> _seen = new HashSet<Guid>();
        private readonly Queue<Guid> _seenOrder = new Queue<Guid>();
        private readonly Dictionary<Guid, DateTime> _ackedUtc = new Dictionary<Guid, DateTime>();
        private readonly Dictionary<string, FriendKeys> _keysOut = new Dictionary<string, FriendKeys>();
        private readonly Dictionary<string, FriendKeys> _keysIn = new Dictionary<string, FriendKeys>();
        private readonly Dictionary<string, FriendKeys> _boxes = new Dictionary<string, FriendKeys>();

        private readonly Dictionary<string, PersonKeys> _people = new Dictionary<string, PersonKeys>();
        private readonly ChatImageAssembler _imageAssembler = new ChatImageAssembler();

        private readonly Queue<byte[]> _arrived = new Queue<byte[]>();
        private readonly Queue<Guid> _taken = new Queue<Guid>();
        private bool _connectedAgain;

        private bool _notify = true;
        private bool _changed;
        private bool _dirty;
        private DateTime _dirtySinceUtc;
        private DateTime _nextPumpUtc;
        private DateTime _nextBeatUtc;

        public readonly List<FriendContact> Friends = new List<FriendContact>();
        public readonly List<ChatThread> Threads = new List<ChatThread>();
        public readonly List<FriendRequest> Requests = new List<FriendRequest>();
        public readonly List<SentRequest> SentRequests = new List<SentRequest>();

        public event Action Changed;
        public event Action<ChatThread, ChatLine> MessageArrived;
        public event Action<FriendRequest> RequestArrived;
        public event Action<FriendContact> FriendAdded;

        public FriendHub(DragonStateData state, IFriendWire wire, string path)
        {
            _state = state;
            _wire = wire;
            _path = path;
            _wire.Received += delegate(byte[] packet)
            {
                lock (_arrived) { if (_arrived.Count < 1000) _arrived.Enqueue(packet); }
            };
            _wire.Connected += delegate { lock (_arrived) _connectedAgain = true; };
            Load();
            if (_me != null) OpenMailbox();
        }

        public static string DefaultPath { get { return Path.Combine(DragonSecurityVault.VaultDirectory, "friends_v1.tlvault"); } }

        public bool IsConnected { get { return _open && _wire.IsConnected; } }
        public string MyCode { get { return _me == null ? "" : _me.Code; } }

        public bool Notify
        {
            get { return _notify; }
            set { _notify = value; Touch(); }
        }

        public int Unread
        {
            get
            {
                int n = Requests.Count;
                foreach (ChatThread t in Threads) n += t.Unread;
                return n;
            }
        }

        // The user gets a code, and a mailbox on the relays, only once friends are wanted.
        public void Join()
        {
            if (_me != null) return;
            _me = FriendIdentity.Create();
            OpenMailbox();
            Touch();
        }

        private void OpenMailbox()
        {
            _myBox = FriendIdentity.BoxKeys(_me.Code);
            _open = true;
            _wire.Open(FriendIdentity.TopicOf(_me.Code), _me.MailboxClientId);
        }

        private string MyName { get { return CleanName(_state.PlayerNickname, "Người chơi"); } }

        // ---------------------------------------------------------------------
        // What the windows ask for
        // ---------------------------------------------------------------------
        public AddFriendResult AddByCode(string typed)
        {
            Join();
            string code = FriendIdentity.FindCode(typed);
            if (code == null) return AddFriendResult.BadCode;
            if (code == _me.Code) return AddFriendResult.OwnCode;
            FriendContact known = FindFriend(code);
            if (known != null && !known.Gone) return AddFriendResult.AlreadyFriends;
            _blocked.Remove(code);
            FriendRequest theirs = Requests.Find(delegate(FriendRequest r) { return r.Code == code; });
            if (theirs != null)
            {
                Accept(theirs);
                return AddFriendResult.Accepted;
            }
            if (Friends.Count >= MaxFriends || SentRequests.Count >= MaxRequests) return AddFriendResult.TooMany;

            SentRequest mine = SentRequests.Find(delegate(SentRequest r) { return r.Code == code; });
            if (mine == null)
            {
                mine = new SentRequest { Id = Guid.NewGuid(), Code = code, Name = "" };
                SentRequests.Add(mine);
            }
            mine.Utc = DateTime.UtcNow;
            mine.NextTryUtc = DateTime.MinValue;
            mine.Tries = 0;
            Touch();
            Pump();
            return AddFriendResult.Sent;
        }

        // For somebody met in a battle room: the text to hand them there. Null when it is not needed.
        public string MakeRoomRequest(string name)
        {
            Join();
            if (SentRequests.Count >= MaxRequests) return null;
            SentRequest mine = new SentRequest { Id = Guid.NewGuid(), Code = "", Name = CleanName(name, "Người chơi"), Utc = DateTime.UtcNow, NextTryUtc = DateTime.MaxValue };
            SentRequests.RemoveAll(delegate(SentRequest r) { return r.Code == "" && r.Name == mine.Name; });
            SentRequests.Add(mine);
            Touch();
            return Convert.ToBase64String(WriteRequest(mine.Id));
        }

        public void TakeRoomRequest(string text)
        {
            try
            {
                Join();
                ReadRequest(Convert.FromBase64String(text));
            }
            catch (FormatException) { }
        }

        public void CancelRequest(SentRequest r)
        {
            SentRequests.Remove(r);
            Touch();
        }

        public ChatThread Accept(FriendRequest r)
        {
            Requests.RemoveAll(delegate(FriendRequest other) { return other.Code == r.Code; });
            MarkSeen(r.Id);
            if (Friends.Count >= MaxFriends) return null;
            ChatThread thread = Befriend(r.Public, r.Name, r.Mascot, r.Star);
            Post(Say.Accept, Guid.NewGuid(), r.Public, r.Code, Guid.Empty, delegate(BinaryWriter bw)
            {
                WriteId(bw, r.Id);
                WriteProfile(bw);
            });
            SendKeys(KeysOf(r.Code, r.Public));     // always: the other one may have forgotten the old session
            SayHello(thread.Friend);
            return thread;
        }

        public void Decline(FriendRequest r, bool block)
        {
            Requests.Remove(r);
            MarkSeen(r.Id);
            if (block) _blocked.Add(r.Code);
            Touch();
        }

        public void RemoveFriend(FriendContact f, bool block)
        {
            if (!f.Gone) Post(Say.Unfriend, Guid.NewGuid(), f.Public, f.Code, Guid.Empty, null);
            if (block) _blocked.Add(f.Code);
            f.Gone = true;
            Friends.Remove(f);
            Threads.RemoveAll(delegate(ChatThread t) { return t.Friend == f; });
            _outbox.RemoveAll(delegate(OutLetter o) { return o.ToCode == f.Code && o.Type == Say.Chat && o.Group == Guid.Empty; });
            Touch();
        }

        public ChatThread ThreadOf(FriendContact f)
        {
            return Threads.Find(delegate(ChatThread t) { return t.Friend == f; });
        }

        public FriendContact FindFriend(string code)
        {
            return Friends.Find(delegate(FriendContact f) { return f.Code == code; });
        }

        public bool SendText(ChatThread thread, string text)
        {
            string clean = CleanText(text);
            if (clean.Length == 0) return false;
            DragonStickerDef sticker;
            if (DragonStickerBook.TryParse(clean, out sticker)) return SendSticker(thread, sticker);
            return SendLine(thread, ChatLineKind.Text, clean, clean);
        }

        public bool SendOnlineGif(ChatThread thread, OnlineGifItem item)
        {
            if (thread == null || item == null || !OnlineGifService.IsSafeHttpsGifUrl(item.GifUrl)) return false;
            string wire = OnlineGifService.EncodeWire(item.GifUrl, item.Title, item.IsSticker);
            return SendLine(thread, ChatLineKind.Text, wire, wire);
        }

        public bool SendSticker(ChatThread thread, DragonStickerDef sticker)
        {
            if (sticker == null) return false;
            return SendLine(thread, ChatLineKind.Sticker, sticker.Id, DragonStickerBook.EncodeWire(sticker));
        }

        public bool SendImage(ChatThread thread, byte[] jpegBytes)
        {
            if (thread == null || !thread.CanWrite || jpegBytes == null || jpegBytes.Length == 0 || jpegBytes.Length > 64000)
                return false;

            Guid imgId = Guid.NewGuid();
            string base64 = Convert.ToBase64String(jpegBytes);
            ChatLine line = new ChatLine { Id = imgId, Kind = ChatLineKind.Image, FromName = MyName, Text = base64, Utc = DateTime.UtcNow };
            Guid group = thread.Group == null ? Guid.Empty : thread.Group.Id;

            int chunkSize = ChatImageCodec.ChunkBytes;
            int total = (jpegBytes.Length + chunkSize - 1) / chunkSize;
            if (total <= 0 || total > 8) return false;

            List<GroupMember> readers = thread.Group == null ? null : OthersIn(thread.Group);
            line.Wanted = thread.Group == null ? 1 : readers.Count;
            AddLine(thread, line);

            for (int idx = 0; idx < total; idx++)
            {
                int offset = idx * chunkSize;
                int len = Math.Min(chunkSize, jpegBytes.Length - offset);
                byte[] part = new byte[len];
                Buffer.BlockCopy(jpegBytes, offset, part, 0, len);
                int capturedIdx = idx;
                // The last chunk carries line.Id so delivery & read receipts mark the photo line automatically!
                Guid letterId = (idx == total - 1) ? imgId : Guid.NewGuid();
                Action<BinaryWriter> body = delegate(BinaryWriter bw)
                {
                    WriteId(bw, group);
                    WriteId(bw, imgId);
                    bw.Write((byte)capturedIdx);
                    bw.Write((byte)total);
                    bw.Write(MyName);
                    bw.Write((ushort)part.Length);
                    bw.Write(part);
                };
                if (thread.Group == null)
                    Post(Say.ImageChunk, letterId, thread.Friend.Public, thread.Friend.Code, group, body);
                else
                    foreach (GroupMember m in readers) Post(Say.ImageChunk, letterId, m.Public, m.Code, group, body);
            }
            Pump();
            return true;
        }

        public bool SendRoomInvite(ChatThread thread, string roomCode)
        {
            return SendLine(thread, ChatLineKind.RoomInvite, roomCode, roomCode);
        }

        private bool SendLine(ChatThread thread, ChatLineKind kind, string localText, string wireText)
        {
            if (!thread.CanWrite) return false;
            ChatLine line = new ChatLine { Id = Guid.NewGuid(), Kind = kind, FromName = MyName, Text = localText, Utc = DateTime.UtcNow };
            Guid group = thread.Group == null ? Guid.Empty : thread.Group.Id;
            Action<BinaryWriter> body = delegate(BinaryWriter bw)
            {
                WriteId(bw, group);
                bw.Write((byte)kind);
                bw.Write(wireText);
                bw.Write(MyName);
            };
            if (thread.Group == null)
            {
                line.Wanted = 1;
                AddLine(thread, line);
                Post(Say.Chat, line.Id, thread.Friend.Public, thread.Friend.Code, group, body);
            }
            else
            {
                List<GroupMember> readers = OthersIn(thread.Group);
                line.Wanted = readers.Count;
                AddLine(thread, line);
                foreach (GroupMember m in readers) Post(Say.Chat, line.Id, m.Public, m.Code, group, body);
            }
            Pump();
            return true;
        }

        public void MarkRead(ChatThread thread)
        {
            if (thread.Unread == 0) return;
            thread.Unread = 0;
            Touch();
        }

        // The user has a new name or another mascot.
        public void TellProfile()
        {
            foreach (FriendContact f in Friends)
                if (f.IsOnline) Whisper(Say.Beat, Guid.NewGuid(), f, WriteProfile);
        }

        // ---------------------------------------------------------------------
        // Groups. Only the owner changes one; everybody else can leave.
        // ---------------------------------------------------------------------
        public ChatThread CreateGroup(string name, List<FriendContact> friends)
        {
            Join();
            if (friends.Count == 0 || friends.Count >= MaxGroup || CountGroups() >= MaxGroups) return null;
            FriendGroup g = new FriendGroup { Id = Guid.NewGuid(), Name = CleanName(name, "Nhóm mới"), OwnerCode = _me.Code, Version = 1 };
            g.Members.Add(new GroupMember { Public = _me.Public, Code = _me.Code, Name = MyName });
            foreach (FriendContact f in friends) g.Members.Add(new GroupMember { Public = f.Public, Code = f.Code, Name = f.Name });
            ChatThread thread = new ChatThread { Group = g };
            Threads.Add(thread);
            AddNote(thread, "Bạn đã tạo nhóm với " + JoinNames(OthersIn(g)) + ".");
            SendGroupInfo(g, OthersIn(g));
            return thread;
        }

        public bool IsOwner(FriendGroup g) { return !g.Gone && _me != null && g.OwnerCode == _me.Code; }
        public bool IsMe(string code) { return _me != null && code == _me.Code; }

        public void RenameGroup(ChatThread thread, string name)
        {
            FriendGroup g = thread.Group;
            string clean = CleanName(name, "");
            if (!IsOwner(g) || clean == "" || clean == g.Name) return;
            g.Name = clean;
            AddNote(thread, "Bạn đã đổi tên nhóm thành “" + clean + "”.");
            SendGroupInfo(g, OthersIn(g));
        }

        public void AddToGroup(ChatThread thread, List<FriendContact> friends)
        {
            FriendGroup g = thread.Group;
            if (!IsOwner(g)) return;
            List<GroupMember> added = new List<GroupMember>();
            foreach (FriendContact f in friends)
            {
                if (g.Find(f.Code) != null || g.Members.Count >= MaxGroup) continue;
                GroupMember m = new GroupMember { Public = f.Public, Code = f.Code, Name = f.Name };
                g.Members.Add(m);
                added.Add(m);
            }
            if (added.Count == 0) return;
            AddNote(thread, "Bạn đã thêm " + JoinNames(added) + " vào nhóm.");
            SendGroupInfo(g, OthersIn(g));
        }

        public void RemoveFromGroup(ChatThread thread, string code)
        {
            FriendGroup g = thread.Group;
            GroupMember m = g.Find(code);
            if (!IsOwner(g) || m == null || IsMe(code)) return;
            List<GroupMember> toTell = OthersIn(g);
            g.Members.Remove(m);
            ForgetLetters(g.Id, code);
            AddNote(thread, "Bạn đã mời " + m.Name + " ra khỏi nhóm.");
            SendGroupInfo(g, toTell);
        }

        // Leaving also deletes the messages here. A leaving owner hands the group to the next member.
        public void LeaveGroup(ChatThread thread)
        {
            FriendGroup g = thread.Group;
            if (!g.Gone)
            {
                bool owner = IsOwner(g);
                List<GroupMember> others = OthersIn(g);
                g.Members.RemoveAll(delegate(GroupMember m) { return IsMe(m.Code); });
                ForgetLetters(g.Id, null);
                if (owner && others.Count > 0)
                {
                    g.OwnerCode = others[0].Code;
                    SendGroupInfo(g, others);
                }
                else
                {
                    foreach (GroupMember m in others)
                        Post(Say.GroupLeave, Guid.NewGuid(), m.Public, m.Code, g.Id, delegate(BinaryWriter bw) { WriteId(bw, g.Id); });
                }
                g.Gone = true;
            }
            Threads.Remove(thread);
            Touch();
        }

        private int CountGroups()
        {
            return Threads.FindAll(delegate(ChatThread t) { return t.Group != null; }).Count;
        }

        private List<GroupMember> OthersIn(FriendGroup g)
        {
            return g.Members.FindAll(delegate(GroupMember m) { return !IsMe(m.Code); });
        }

        private void SendGroupInfo(FriendGroup g, List<GroupMember> toTell)
        {
            g.Version++;
            foreach (GroupMember m in toTell)
            {
                _outbox.RemoveAll(delegate(OutLetter o) { return o.Type == Say.GroupInfo && o.Group == g.Id && o.ToCode == m.Code; });
                Post(Say.GroupInfo, Guid.NewGuid(), m.Public, m.Code, g.Id, delegate(BinaryWriter bw) { WriteGroup(bw, g); });
            }
            Touch();
            Pump();
        }

        private void ForgetLetters(Guid group, string code)
        {
            _outbox.RemoveAll(delegate(OutLetter o) { return o.Group == group && (o.Type == Say.Chat || o.Type == Say.ImageChunk) && (code == null || o.ToCode == code); });
        }

        // ---------------------------------------------------------------------
        // The clock of the hub
        // ---------------------------------------------------------------------
        public void Step()
        {
            if (!_open) return;
            DateTime now = DateTime.UtcNow;
            bool again;
            lock (_arrived)
            {
                again = _connectedAgain;
                _connectedAgain = false;
                while (_taken.Count > 0) OnTaken(_taken.Dequeue());
            }
            if (again)
            {
                foreach (FriendContact f in Friends)
                {
                    SayHello(f);
                    if (!f.Gone) WantSession(f.Code, f.Public);
                }
                foreach (OutLetter o in _outbox) if (o.Tries > 0) o.NextTryUtc = Earlier(o.NextTryUtc, now.AddSeconds(5));
                _nextPumpUtc = now;
                _nextBeatUtc = now.AddSeconds(60);
                _changed = true;
            }
            for (int i = 0; i < 40; i++)
            {
                byte[] packet;
                lock (_arrived)
                {
                    if (_arrived.Count == 0) break;
                    packet = _arrived.Dequeue();
                }
                Receive(packet);
            }
            if (now >= _nextBeatUtc)
            {
                _nextBeatUtc = now.AddSeconds(60);
                TellProfile();
                _changed = true;            // online marks go out by themselves
            }
            if (now >= _nextPumpUtc) Pump();
            if (_dirty && (now - _dirtySinceUtc).TotalSeconds > 1) Save(false);
            if (_changed)
            {
                _changed = false;
                if (Changed != null) Changed();
            }
        }

        private static DateTime Earlier(DateTime a, DateTime b) { return a < b ? a : b; }

        private void Touch()
        {
            _changed = true;
            if (!_dirty) _dirtySinceUtc = DateTime.UtcNow;
            _dirty = true;
        }

        // The relay keeps a letter for a friend who is away, so the later tries are only a safety net.
        private static double SecondsToNextTry(int tries)
        {
            return tries <= 1 ? 20 : tries == 2 ? 120 : tries == 3 ? 900 : 6 * 3600;
        }

        private void Pump()
        {
            DateTime now = DateTime.UtcNow;
            _nextPumpUtc = now.AddSeconds(1);
            if (!IsConnected) return;
            foreach (PersonKeys p in _people.Values)
            {
                if (p.TroubleUtc == DateTime.MinValue || (now - p.TroubleUtc).TotalSeconds < 10 || now < p.NextRepairUtc) continue;
                p.TroubleUtc = DateTime.MinValue;
                p.NextRepairUtc = now.AddSeconds(60);
                SendKeys(p);
            }
            int budget = 60;
            for (int i = 0; i < _outbox.Count && budget > 0; i++)
            {
                OutLetter o = _outbox[i];
                if (o.NextTryUtc > now) continue;
                if ((now - o.Utc).TotalDays > KeepDays)
                {
                    _outbox.RemoveAt(i--);
                    ChatLine lost = FindLine(o.Id);
                    if (lost != null && lost.Got == 0) lost.Failed = true;
                    Touch();
                    continue;
                }
                budget--;
                o.Tries++;
                o.NextTryUtc = now.AddSeconds(SecondsToNextTry(o.Tries));
                Guid id = o.Id;
                byte[] locked = Lock(o);
                SendSealed(o.ToPublic, o.ToCode, locked == null ? o.Type : Say.Locked, o.Id, o.Utc, locked ?? o.Body, true, delegate(bool taken)
                {
                    if (taken) lock (_arrived) _taken.Enqueue(id);
                });
            }
            foreach (SentRequest r in SentRequests)
            {
                if (r.NextTryUtc > now || (now - r.Utc).TotalDays > KeepDays) continue;
                r.Tries++;
                r.NextTryUtc = now.AddSeconds(SecondsToNextTry(r.Tries));
                _wire.Send(FriendIdentity.TopicOf(r.Code), BoxOf(r.Code).Seal(SecureBox.Pad(WriteRequest(r.Id), AroundPrivate)), true, null);
            }
        }

        private void OnTaken(Guid id)
        {
            ChatLine line = FindLine(id);
            if (line == null || line.Sent) return;
            line.Sent = true;
            Touch();
        }

        private ChatLine FindLine(Guid id)
        {
            foreach (ChatThread t in Threads)
                for (int i = t.Lines.Count - 1; i >= 0; i--)
                    if (t.Lines[i].Id == id) return t.Lines[i];
            return null;
        }

        // ---------------------------------------------------------------------
        // Sending
        // ---------------------------------------------------------------------
        private static byte[] Write(Action<BinaryWriter> body)
        {
            using (MemoryStream ms = new MemoryStream())
            using (BinaryWriter bw = new BinaryWriter(ms, Encoding.UTF8))
            {
                if (body != null) body(bw);
                bw.Flush();
                return ms.ToArray();
            }
        }

        private static void WriteId(BinaryWriter bw, Guid id) { bw.Write(id.ToByteArray()); }

        private static Guid ReadId(BinaryReader br)
        {
            byte[] b = br.ReadBytes(16);
            if (b.Length != 16) throw new EndOfStreamException();
            return new Guid(b);
        }

        private void WriteProfile(BinaryWriter bw)
        {
            bw.Write(MyName);
            bw.Write((byte)_state.ActiveMascot);
            bw.Write((byte)_state.GetFormStar(_state.ActiveMascot));
        }

        private byte[] WriteRequest(Guid id)
        {
            return Write(delegate(BinaryWriter bw)
            {
                bw.Write((byte)0);          // 0 = a request, readable by whoever has the code; 1 = locked for the friend alone
                bw.Write(_me.Public);
                WriteId(bw, id);
                WriteProfile(bw);
            });
        }

        // Goes into the outbox until the reader confirms it.
        private void Post(Say type, Guid id, byte[] toPublic, string toCode, Guid group, Action<BinaryWriter> body)
        {
            if (type == Say.Chat || type == Say.GroupInfo || type == Say.ImageChunk) WantSession(toCode, toPublic);
            _outbox.Add(new OutLetter { Id = id, Type = type, ToPublic = toPublic, ToCode = toCode, Body = Write(body), Group = group, Utc = DateTime.UtcNow });
            _nextPumpUtc = DateTime.MinValue;
            Touch();
        }

        // Only worth something now, so nobody repeats or keeps it.
        private void Whisper(Say type, Guid id, FriendContact to, Action<BinaryWriter> body)
        {
            if (IsConnected) SendSealed(to.Public, to.Code, type, id, DateTime.UtcNow, Write(body), false, null);
        }

        private void SayHello(FriendContact f)
        {
            if (f.Gone || !IsConnected) return;
            f.HelloId = Guid.NewGuid();
            f.HelloUtc = DateTime.UtcNow;
            Whisper(Say.Hello, f.HelloId, f, WriteProfile);
        }

        // ---------------------------------------------------------------------
        // Keys of their own for every message (Ratchet). Friends with an app from before 1.7.0 never
        // answer an offer, and keep getting what they can read.
        // ---------------------------------------------------------------------
        private PersonKeys KeysOf(string code, byte[] publicKey)
        {
            PersonKeys p;
            if (!_people.TryGetValue(code, out p)) _people[code] = p = new PersonKeys { Code = code, Public = publicKey };
            return p;
        }

        private bool Leads(PersonKeys p) { return string.CompareOrdinal(_me.Code, p.Code) < 0; }

        private void WantSession(string code, byte[] publicKey)
        {
            PersonKeys p = KeysOf(code, publicKey);
            if (p.Session == null && !p.Asked) SendKeys(p);
        }

        // Start over: the leader asks for an offer, the follower makes one.
        private void SendKeys(PersonKeys p)
        {
            p.Asked = true;
            if (Leads(p)) PostKeys(p, KeyStep.Ask, 0, new byte[FriendIdentity.PublicSize], new byte[FriendIdentity.PublicSize]);
            else MakeOffer(p);
        }

        private void MakeOffer(PersonKeys p)
        {
            KeyOffer offer = new KeyOffer { Private = SecureBox.NewPrivateKey(), Time = NextTime(p) };
            p.Offers.Add(offer);
            if (p.Offers.Count > 4) p.Offers.RemoveAt(0);
            PostKeys(p, KeyStep.Offer, offer.Time, SecureBox.PublicOf(offer.Private), new byte[FriendIdentity.PublicSize]);
        }

        private static long NextTime(PersonKeys p)
        {
            return p.MyTime = Math.Max(DateTime.UtcNow.Ticks, p.MyTime + 1);
        }

        private void PostKeys(PersonKeys p, KeyStep step, long time, byte[] key, byte[] answerTo)
        {
            _outbox.RemoveAll(delegate(OutLetter o) { return o.Type == Say.Keys && o.ToCode == p.Code; });
            Post(Say.Keys, Guid.NewGuid(), p.Public, p.Code, Guid.Empty, delegate(BinaryWriter bw)
            {
                bw.Write((byte)step);
                bw.Write(time);
                bw.Write(key);
                bw.Write(answerTo);
            });
            // Ahead of the messages that need these keys, but after the letter that makes the two friends.
            OutLetter keys = _outbox[_outbox.Count - 1];
            _outbox.RemoveAt(_outbox.Count - 1);
            _outbox.Insert(_outbox.FindLastIndex(delegate(OutLetter o) { return o.Type == Say.Accept && o.ToCode == p.Code; }) + 1, keys);
        }

        private void TakeKeys(PersonKeys p, BinaryReader br)
        {
            KeyStep step = (KeyStep)br.ReadByte();
            long time = br.ReadInt64();
            byte[] key = br.ReadBytes(FriendIdentity.PublicSize), answerTo = br.ReadBytes(FriendIdentity.PublicSize);
            if (answerTo.Length != FriendIdentity.PublicSize) return;
            if (step == KeyStep.Ask)
            {
                if (Leads(p)) return;
                p.Asked = true;
                KeyOffer last = p.Offers.Count == 0 ? null : p.Offers[p.Offers.Count - 1];
                if (last == null) MakeOffer(p);
                else PostKeys(p, KeyStep.Offer, last.Time, SecureBox.PublicOf(last.Private), new byte[FriendIdentity.PublicSize]);
                return;
            }
            if (time <= p.TheirTime) return;            // an old one, late
            if (step == KeyStep.Offer && Leads(p))
            {
                byte[] answer = SecureBox.NewPrivateKey();
                StartSession(p, Ratchet.Lead(_me.PrivateBlob, p.Public, answer, key), time);
                PostKeys(p, KeyStep.Answer, NextTime(p), SecureBox.PublicOf(answer), key);
            }
            else if (step == KeyStep.Answer && !Leads(p))
            {
                KeyOffer mine = p.Offers.Find(delegate(KeyOffer o) { return SecureBox.Same(SecureBox.PublicOf(o.Private), answerTo); });
                if (mine == null) return;
                StartSession(p, Ratchet.Follow(_me.PrivateBlob, p.Public, mine.Private, key), time);
                p.Offers.RemoveAll(delegate(KeyOffer o) { return o.Time <= mine.Time; });
            }
        }

        private void StartSession(PersonKeys p, Ratchet session, long time)
        {
            p.Session = session;
            p.TheirTime = time;
            p.TroubleUtc = DateTime.MinValue;
            foreach (OutLetter o in _outbox)
                if (o.ToCode == p.Code && MustLock(o.Type) && o.Tries > 0) o.NextTryUtc = DateTime.MinValue;     // the old lock may be unreadable now
            _nextPumpUtc = DateTime.MinValue;
            Touch();
        }

        private static bool MustLock(Say type) { return (type >= Say.Unfriend && type <= Say.GroupLeave) || type == Say.ImageChunk; }

        // Null when the letter goes without a lock of its own.
        private byte[] Lock(OutLetter o)
        {
            PersonKeys p;
            if (!MustLock(o.Type) || !_people.TryGetValue(o.ToCode, out p) || p.Session == null) return null;
            if (o.Locked == null || !SecureBox.Same(o.LockedWith, p.Session.Id))
            {
                o.Locked = p.Session.Seal(SecureBox.Join(new byte[] { (byte)o.Type }, o.Body));
                o.LockedWith = p.Session.Id;
                Touch();
            }
            return Write(delegate(BinaryWriter bw) { bw.Write(o.Locked.Length); bw.Write(o.Locked); });
        }

        private bool TakeLocked(PersonKeys p, Guid id, byte[] from, FriendContact friend, DateTime written, BinaryReader br)
        {
            int size = br.ReadInt32();
            if (size < 0 || size > 32768) return true;
            Ratchet after = null;
            byte[] plain = p.Session == null ? null : p.Session.Open(br.ReadBytes(size), out after);
            if (plain == null || plain.Length == 0)
            {
                if (p.TroubleUtc == DateTime.MinValue) p.TroubleUtc = DateTime.UtcNow;      // Pump asks for new keys if this lasts
                return false;
            }
            p.TroubleUtc = DateTime.MinValue;
            using (BinaryReader inside = new BinaryReader(new MemoryStream(plain), Encoding.UTF8))
            {
                Say type = (Say)inside.ReadByte();
                if (MustLock(type) && !Take(type, id, from, p.Code, friend, written, inside)) return false;     // comes again, so its key stays
            }
            p.Session = after;
            return true;
        }

        // Every message to and from this friend has a key of its own.
        public bool HasSession(FriendContact f)
        {
            PersonKeys p;
            return _people.TryGetValue(f.Code, out p) && p.Session != null;
        }

        public string SafetyNumber(FriendContact f) { return _me.SafetyNumber(f.Public); }

        public bool IsChecked(FriendContact f)
        {
            PersonKeys p;
            return _people.TryGetValue(f.Code, out p) && p.Checked;
        }

        public void SetChecked(FriendContact f, bool yes)
        {
            KeysOf(f.Code, f.Public).Checked = yes;
            Touch();
        }

        private const int AroundPrivate = 1 + FriendIdentity.PublicSize + 48;       // what SendSealed puts around the padded part

        private void SendSealed(byte[] toPublic, string toCode, Say type, Guid id, DateTime utc, byte[] body, bool keep, Action<bool> done)
        {
            FriendKeys keys;
            if (!_keysOut.TryGetValue(toCode, out keys)) _keysOut[toCode] = keys = _me.KeysFor(toPublic, true);
            byte[] inner = keys.Seal(SecureBox.Pad(Write(delegate(BinaryWriter bw)
            {
                bw.Write((byte)type);
                WriteId(bw, id);
                bw.Write(utc.Ticks);
                bw.Write(DateTime.UtcNow.Ticks);
                bw.Write(body);
            }), 0));
            byte[] outer = BoxOf(toCode).Seal(Write(delegate(BinaryWriter bw)
            {
                bw.Write((byte)1);
                bw.Write(_me.Public);
                bw.Write(inner);
            }));
            _wire.Send(FriendIdentity.TopicOf(toCode), outer, keep, done);
        }

        private FriendKeys BoxOf(string code)
        {
            FriendKeys box;
            if (!_boxes.TryGetValue(code, out box)) _boxes[code] = box = FriendIdentity.BoxKeys(code);
            return box;
        }

        // ---------------------------------------------------------------------
        // Receiving. Whatever arrives may have been written by anybody who knows the user's code.
        // ---------------------------------------------------------------------
        private void Receive(byte[] packet)
        {
            byte[] plain = _myBox.Open(packet);
            if (plain == null || plain.Length < 1 + FriendIdentity.PublicSize) return;
            try
            {
                if (plain[0] == 0) ReadRequest(plain);
                else if (plain[0] == 1) ReadPrivate(plain);
            }
            catch (IOException) { }
            catch (ArgumentException) { }
            catch (System.Security.Cryptography.CryptographicException) { }
        }

        private void ReadRequest(byte[] plain)
        {
            FriendRequest r = new FriendRequest();
            using (BinaryReader br = new BinaryReader(new MemoryStream(plain), Encoding.UTF8))
            {
                if (br.ReadByte() != 0) return;
                r.Public = br.ReadBytes(FriendIdentity.PublicSize);
                if (r.Public.Length != FriendIdentity.PublicSize) return;
                r.Id = ReadId(br);
                r.Name = CleanName(br.ReadString(), "Người chơi");
                r.Mascot = MascotCatalog.FromSaved(br.ReadByte());
                r.Star = Math.Max(1, Math.Min(MascotCatalog.MaxStar, (int)br.ReadByte()));
            }
            r.Code = FriendIdentity.CodeOf(r.Public);
            r.Utc = DateTime.UtcNow;
            if (r.Code == _me.Code || _blocked.Contains(r.Code) || _seen.Contains(r.Id)) return;

            FriendContact known = FindFriend(r.Code);
            bool wanted = SentRequests.Exists(delegate(SentRequest s) { return s.Code == r.Code; });
            if (wanted || (known != null && !known.Gone))
            {
                Accept(r);                  // both asked, or they are friends here already
                if (wanted && FriendAdded != null) FriendAdded(FindFriend(r.Code));
                return;
            }
            FriendRequest old = Requests.Find(delegate(FriendRequest x) { return x.Code == r.Code; });
            if (old != null)
            {
                old.Id = r.Id;
                old.Name = r.Name;
                return;
            }
            if (Requests.Count >= MaxRequests) return;
            Requests.Add(r);
            Touch();
            if (RequestArrived != null) RequestArrived(r);
        }

        private void ReadPrivate(byte[] plain)
        {
            byte[] from = new byte[FriendIdentity.PublicSize];
            Buffer.BlockCopy(plain, 1, from, 0, from.Length);
            string code = FriendIdentity.CodeOf(from);
            if (code == _me.Code) return;
            FriendContact friend = FindFriend(code);
            bool owesAnswer = Owes(code);
            bool blocked = _blocked.Contains(code);
            if (blocked && !owesAnswer) return;
            bool known = friend != null || owesAnswer || InSomeGroup(code);
            if (!known && SentRequests.Count == 0) return;

            FriendKeys keys;
            if (!_keysIn.TryGetValue(code, out keys))
            {
                keys = _me.KeysFor(from, false);
                if (known) _keysIn[code] = keys;
            }
            byte[] sealedPart = new byte[plain.Length - 1 - from.Length];
            Buffer.BlockCopy(plain, 1 + from.Length, sealedPart, 0, sealedPart.Length);
            byte[] body = keys.Open(sealedPart);
            if (body == null) return;

            using (BinaryReader br = new BinaryReader(new MemoryStream(body), Encoding.UTF8))
            {
                Say type = (Say)br.ReadByte();
                Guid id = ReadId(br);
                DateTime written = new DateTime(Math.Max(0, Math.Min(DateTime.MaxValue.Ticks, br.ReadInt64())), DateTimeKind.Utc);
                DateTime sent = new DateTime(Math.Max(0, Math.Min(DateTime.MaxValue.Ticks, br.ReadInt64())), DateTimeKind.Utc);

                switch (type)
                {
                    case Say.Hello:
                    case Say.Here:
                    case Say.Beat:
                    case Say.Bye:
                        if (friend != null && !friend.Gone) OnPresence(friend, type, id, sent, br);
                        return;
                    case Say.Ack:
                        for (int n = Math.Min(200, br.ReadInt32()); n > 0; n--) OnConfirmed(ReadId(br), code);
                        return;
                }
                if (blocked) return;

                // The rest is repeated until confirmed. False: not understood yet, so it should come again.
                bool isNew = !_seen.Contains(id);
                if (isNew)
                {
                    PersonKeys p = known ? KeysOf(code, from) : null;
                    // Once somebody writes with keys of their own, a message without one is not believed.
                    if (MustLock(type) && p != null && p.Session != null && p.Session.Confirmed) return;
                    if (type == Say.Keys || type == Say.Locked)
                    {
                        if (p == null) return;                  // not friends yet; it comes again
                        if (type == Say.Keys) TakeKeys(p, br);
                        else if (!TakeLocked(p, id, from, friend, written, br)) return;
                    }
                    else if (!Take(type, id, from, code, friend, written, br)) return;
                    MarkSeen(id);
                    Touch();
                }
                DateTime last;
                if (!isNew && _ackedUtc.TryGetValue(id, out last) && (DateTime.UtcNow - last).TotalSeconds < 5) return;     // the other relay's copy
                if (_ackedUtc.Count > 500) _ackedUtc.Clear();
                _ackedUtc[id] = DateTime.UtcNow;
                byte[] ack = Write(delegate(BinaryWriter bw) { bw.Write(1); WriteId(bw, id); });
                SendSealed(from, code, Say.Ack, Guid.NewGuid(), DateTime.UtcNow, ack, true, null);
            }
        }

        private bool Take(Say type, Guid id, byte[] from, string code, FriendContact friend, DateTime written, BinaryReader br)
        {
            DateTime now = DateTime.UtcNow;
            if (type == Say.Accept)
            {
                Guid requestId = ReadId(br);
                SentRequest mine = SentRequests.Find(delegate(SentRequest r) { return r.Id == requestId && (r.Code == "" || r.Code == code); });
                if (mine == null) return friend != null;
                SentRequests.Remove(mine);
                ChatThread made = Befriend(from, "", MascotKind.Dragon, 1);
                ReadProfile(made.Friend, br);
                SayHello(made.Friend);
                if (FriendAdded != null) FriendAdded(made.Friend);
                return true;
            }
            if (type == Say.Unfriend)
            {
                if (friend != null && !friend.Gone)
                {
                    friend.Gone = true;
                    foreach (OutLetter o in _outbox)
                    {
                        ChatLine unread = o.ToCode == code && o.Type == Say.Chat && o.Group == Guid.Empty ? FindLine(o.Id) : null;
                        if (unread != null) unread.Failed = true;
                    }
                    _outbox.RemoveAll(delegate(OutLetter o) { return o.ToCode == code && o.Type == Say.Chat && o.Group == Guid.Empty; });
                    ChatThread t = ThreadOf(friend);
                    if (t != null) AddNote(t, friend.Name + " đã hủy kết bạn.");
                }
                return true;
            }
            if (type == Say.Chat)
            {
                Guid groupId = ReadId(br);
                ChatLine line = new ChatLine { Id = id, FromCode = code };
                byte rawKind = br.ReadByte();
                string rawText = CleanText(br.ReadString());
                line.FromName = CleanName(br.ReadString(), "Người chơi");
                line.Utc = written > now || (now - written).TotalDays > KeepDays + 1 ? now : written;
                if (rawText.Length == 0) return true;

                DragonStickerDef sticker;
                if (rawKind == (byte)ChatLineKind.RoomInvite)
                {
                    line.Kind = ChatLineKind.RoomInvite;
                    line.Text = rawText;
                    if (line.Text.Length > 10 || !IsLettersAndDigits(line.Text)) return true;
                }
                else if (rawKind == (byte)ChatLineKind.Sticker || DragonStickerBook.TryParse(rawText, out sticker))
                {
                    if (!DragonStickerBook.TryParse(rawText, out sticker)) return true;
                    line.Kind = ChatLineKind.Sticker;
                    line.Text = sticker.Id;
                }
                else
                {
                    line.Kind = ChatLineKind.Text;
                    line.Text = rawText;
                }

                ChatThread thread;
                if (groupId == Guid.Empty)
                {
                    if (friend == null || friend.Gone) return false;
                    thread = ThreadOf(friend);
                    friend.Name = line.FromName;
                }
                else
                {
                    thread = FindGroup(groupId);
                    GroupMember writer = thread == null ? null : thread.Group.Find(code);
                    if (writer == null) return false;
                    if (thread.Group.Gone) return true;
                    writer.Name = line.FromName;
                }
                AddLine(thread, line);
                thread.Unread++;
                if (MessageArrived != null) MessageArrived(thread, line);
                return true;
            }
            if (type == Say.ImageChunk)
            {
                Guid groupId = ReadId(br);
                Guid imgId = ReadId(br);
                int idx = br.ReadByte();
                int total = br.ReadByte();
                string fromName = CleanName(br.ReadString(), "Người chơi");
                int len = br.ReadUInt16();
                if (len <= 0 || len > 20000) return true;
                byte[] chunk = br.ReadBytes(len);
                if (chunk.Length != len) return true;

                ChatThread thread;
                if (groupId == Guid.Empty)
                {
                    if (friend == null || friend.Gone) return false;
                    thread = ThreadOf(friend);
                    friend.Name = fromName;
                }
                else
                {
                    thread = FindGroup(groupId);
                    GroupMember writer = thread == null ? null : thread.Group.Find(code);
                    if (writer == null) return false;
                    if (thread.Group.Gone) return true;
                    writer.Name = fromName;
                }

                byte[] full = _imageAssembler.AddChunk(code + "|" + imgId.ToString("N"), idx, total, chunk);
                if (full != null)
                {
                    using (System.Drawing.Bitmap check = ChatImageCodec.DecodeSafe(full))
                    {
                        if (check == null) return true;
                    }
                    ChatLine line = new ChatLine
                    {
                        Id = imgId,
                        FromCode = code,
                        FromName = fromName,
                        Kind = ChatLineKind.Image,
                        Text = Convert.ToBase64String(full),
                        Utc = written > now || (now - written).TotalDays > KeepDays + 1 ? now : written
                    };
                    AddLine(thread, line);
                    thread.Unread++;
                    if (MessageArrived != null) MessageArrived(thread, line);
                }
                return true;
            }
            if (type == Say.GroupInfo) return TakeGroupInfo(code, friend, br);
            if (type == Say.GroupLeave)
            {
                ChatThread thread = FindGroup(ReadId(br));
                GroupMember gone = thread == null ? null : thread.Group.Find(code);
                if (gone == null) return true;
                thread.Group.Members.Remove(gone);
                ForgetLetters(thread.Group.Id, code);
                AddNote(thread, gone.Name + " đã rời nhóm.");
                if (IsOwner(thread.Group)) SendGroupInfo(thread.Group, OthersIn(thread.Group));
                return true;
            }
            return true;                    // from a newer version: nothing to do with it here
        }

        // A group is made by a friend, and afterwards changed by its owner alone.
        private bool TakeGroupInfo(string fromCode, FriendContact friend, BinaryReader br)
        {
            FriendGroup news = ReadGroup(br);
            ChatThread thread = FindGroup(news.Id);
            bool inside = news.Find(_me.Code) != null;
            if (thread == null)
            {
                if (!inside) return true;
                if (friend == null || friend.Gone) return false;
                if (news.OwnerCode != fromCode || CountGroups() >= MaxGroups) return true;
                thread = new ChatThread { Group = news };
                Threads.Add(thread);
                AddNote(thread, friend.Name + " đã thêm bạn vào nhóm.");
                thread.Unread = 1;
                if (MessageArrived != null) MessageArrived(thread, thread.Lines[0]);
                return true;
            }

            FriendGroup g = thread.Group;
            if (g.OwnerCode != fromCode || news.Version <= g.Version) return true;
            string owner = NameIn(g, fromCode);
            List<GroupMember> added = news.Members.FindAll(delegate(GroupMember m) { return g.Find(m.Code) == null; });
            List<GroupMember> gone = g.Members.FindAll(delegate(GroupMember m) { return news.Find(m.Code) == null; });
            string oldName = g.Name;
            string oldOwner = g.OwnerCode;
            bool wasGone = g.Gone;
            g.Name = news.Name;
            g.Version = news.Version;
            g.OwnerCode = news.OwnerCode;
            g.Members = news.Members;
            g.Gone = !inside;
            foreach (GroupMember m in gone) ForgetLetters(g.Id, m.Code);
            if (!inside)
            {
                ForgetLetters(g.Id, null);
                if (!wasGone) AddNote(thread, "Bạn không còn trong nhóm này.");
                return true;
            }
            added.RemoveAll(delegate(GroupMember m) { return IsMe(m.Code); });
            if (wasGone) AddNote(thread, owner + " đã thêm bạn vào nhóm.");
            if (added.Count > 0) AddNote(thread, owner + " đã thêm " + JoinNames(added) + " vào nhóm.");
            foreach (GroupMember m in gone)
                AddNote(thread, m.Code == oldOwner ? m.Name + " đã rời nhóm." : owner + " đã mời " + m.Name + " ra khỏi nhóm.");
            if (g.OwnerCode != oldOwner) AddNote(thread, (IsMe(g.OwnerCode) ? "Bạn" : NameIn(g, g.OwnerCode)) + " là trưởng nhóm mới.");
            if (g.Name != oldName) AddNote(thread, owner + " đã đổi tên nhóm thành “" + g.Name + "”.");
            return true;
        }

        private void OnPresence(FriendContact f, Say type, Guid id, DateTime sent, BinaryReader br)
        {
            DateTime now = DateTime.UtcNow;
            bool wasOnline = f.IsOnline;
            bool answersNow = type == Say.Here && ReadId(br) == f.HelloId && f.HelloId != Guid.Empty;
            if (answersNow) f.ClockGap = now - sent;
            bool fresh = answersNow || Math.Abs((now - sent - f.ClockGap).TotalSeconds) < 120;     // relays may deliver old ones late

            if (type == Say.Bye)
            {
                if (fresh) f.HeardUtc = DateTime.MinValue;
            }
            else
            {
                if (type == Say.Hello) Whisper(Say.Here, Guid.NewGuid(), f, delegate(BinaryWriter bw) { WriteId(bw, id); WriteProfile(bw); });
                if (fresh)
                {
                    f.HeardUtc = f.LastSeenUtc = now;
                    ReadProfile(f, br);
                }
                else if ((now - f.HelloUtc).TotalSeconds > 60) SayHello(f);     // an old one, or a clock that is wrong: ask
            }
            if (f.IsOnline == wasOnline) return;
            Touch();
            if (!f.IsOnline) return;
            foreach (OutLetter o in _outbox)
                if (o.ToCode == f.Code && o.Tries > 0) o.NextTryUtc = Earlier(o.NextTryUtc, now.AddSeconds(3));
        }

        private void OnConfirmed(Guid id, string byCode)
        {
            int n = _outbox.RemoveAll(delegate(OutLetter o) { return o.Id == id && o.ToCode == byCode; });
            if (n == 0) return;
            ChatLine line = FindLine(id);
            if (line != null)
            {
                line.Got++;
                line.Sent = true;
                line.Failed = false;
            }
            Touch();
        }

        private void ReadProfile(FriendContact f, BinaryReader br)
        {
            string name = CleanName(br.ReadString(), f.Name == "" ? "Người chơi" : f.Name);
            MascotKind mascot = MascotCatalog.FromSaved(br.ReadByte());
            int star = Math.Max(1, Math.Min(MascotCatalog.MaxStar, (int)br.ReadByte()));
            if (name == f.Name && mascot == f.Mascot && star == f.Star) return;
            f.Name = name;
            f.Mascot = mascot;
            f.Star = star;
            Touch();
        }

        private ChatThread Befriend(byte[] publicKey, string name, MascotKind mascot, int star)
        {
            string code = FriendIdentity.CodeOf(publicKey);
            FriendContact f = FindFriend(code);
            if (f == null)
            {
                f = new FriendContact { Public = publicKey, Code = code, Name = name };
                Friends.Add(f);
            }
            bool isNew = f.Gone || ThreadOf(f) == null;
            f.Gone = false;
            if (name != "") f.Name = name;
            f.Mascot = mascot;
            f.Star = star;
            _blocked.Remove(code);
            SentRequests.RemoveAll(delegate(SentRequest r) { return r.Code == code; });
            Requests.RemoveAll(delegate(FriendRequest r) { return r.Code == code; });
            ChatThread thread = ThreadOf(f);
            if (thread == null)
            {
                thread = new ChatThread { Friend = f };
                Threads.Add(thread);
            }
            if (isNew) AddNote(thread, "Hai bạn đã là bạn bè. Gửi lời chào nhé!");
            Touch();
            return thread;
        }

        private ChatThread FindGroup(Guid id)
        {
            return Threads.Find(delegate(ChatThread t) { return t.Group != null && t.Group.Id == id; });
        }

        private static string NameIn(FriendGroup g, string code)
        {
            GroupMember m = g.Find(code);
            return m == null ? "Trưởng nhóm" : m.Name;
        }

        private static string JoinNames(List<GroupMember> members)
        {
            List<string> names = new List<string>();
            foreach (GroupMember m in members) names.Add(m.Name);
            if (names.Count > 4) return string.Join(", ", names.GetRange(0, 3).ToArray()) + " và " + (names.Count - 3) + " người khác";
            if (names.Count < 2) return string.Join("", names.ToArray());
            return string.Join(", ", names.GetRange(0, names.Count - 1).ToArray()) + " và " + names[names.Count - 1];
        }

        private void AddNote(ChatThread thread, string text)
        {
            AddLine(thread, new ChatLine { Id = Guid.NewGuid(), Kind = ChatLineKind.Note, Text = text, Utc = DateTime.UtcNow });
        }

        private void AddLine(ChatThread thread, ChatLine line)
        {
            thread.Lines.Add(line);
            if (thread.Lines.Count > MaxLines) thread.Lines.RemoveAt(0);
            if (line.Kind == ChatLineKind.Image)
            {
                int images = 0;
                for (int i = thread.Lines.Count - 1; i >= 0; i--)
                {
                    if (thread.Lines[i].Kind != ChatLineKind.Image) continue;
                    images++;
                    if (images > 32)
                    {
                        thread.Lines[i].Kind = ChatLineKind.Note;
                        thread.Lines[i].Text = "[Ảnh cũ đã được dọn bộ nhớ]";
                    }
                }
            }
            thread.LastUtc = DateTime.UtcNow;
            Touch();
        }

        private void MarkSeen(Guid id)
        {
            if (!_seen.Add(id)) return;
            _seenOrder.Enqueue(id);
            if (_seenOrder.Count > 5000) _seen.Remove(_seenOrder.Dequeue());
        }

        // Names and texts come from other people: nothing invisible, nothing that turns the writing direction around.
        private static bool IsHarmless(char c)
        {
            return !char.IsControl(c) && !(c >= '\u200E' && c <= '\u200F') && !(c >= '\u202A' && c <= '\u202E') && !(c >= '\u2066' && c <= '\u2069');
        }

        public static string CleanName(string s, string whenEmpty)
        {
            StringBuilder sb = new StringBuilder();
            foreach (char c in s ?? "") if (IsHarmless(c)) sb.Append(c);
            string name = Cut(sb.ToString().Trim(), MaxName);
            return name == "" ? whenEmpty : name;
        }

        public static string CleanText(string s)
        {
            StringBuilder sb = new StringBuilder();
            foreach (char c in (s ?? "").Replace("\r\n", "\n")) if (c == '\n' || IsHarmless(c)) sb.Append(c);
            return Cut(sb.ToString().Trim(), MaxText);
        }

        private static string Cut(string s, int max)
        {
            if (s.Length <= max) return s;
            return s.Substring(0, char.IsHighSurrogate(s[max - 1]) ? max - 1 : max).Trim();
        }

        private static bool IsLettersAndDigits(string s)
        {
            foreach (char c in s) if (!char.IsLetterOrDigit(c)) return false;
            return true;
        }

        // ---------------------------------------------------------------------
        // Groups and the file
        // ---------------------------------------------------------------------
        private static void WriteGroup(BinaryWriter bw, FriendGroup g)
        {
            WriteId(bw, g.Id);
            bw.Write(g.Name);
            bw.Write(g.OwnerCode);
            bw.Write(g.Version);
            bw.Write((byte)g.Members.Count);
            foreach (GroupMember m in g.Members)
            {
                bw.Write(m.Public);
                bw.Write(m.Name);
            }
        }

        private static FriendGroup ReadGroup(BinaryReader br)
        {
            FriendGroup g = new FriendGroup();
            g.Id = ReadId(br);
            g.Name = CleanName(br.ReadString(), "Nhóm");
            g.OwnerCode = br.ReadString();
            g.Version = br.ReadInt32();
            int count = br.ReadByte();
            if (count > MaxGroup) throw new InvalidDataException();
            for (int i = 0; i < count; i++)
            {
                byte[] key = br.ReadBytes(FriendIdentity.PublicSize);
                if (key.Length != FriendIdentity.PublicSize) throw new EndOfStreamException();
                string code = FriendIdentity.CodeOf(key);
                string name = CleanName(br.ReadString(), "Người chơi");
                if (g.Find(code) == null) g.Members.Add(new GroupMember { Public = key, Code = code, Name = name });
            }
            return g;
        }

        private byte[] Serialize()
        {
            return Write(delegate(BinaryWriter bw)
            {
                bw.Write(FileVersion);
                bw.Write(_me.PrivateBlob.Length);
                bw.Write(_me.PrivateBlob);
                bw.Write(_notify);
                bw.Write(Friends.Count);
                foreach (FriendContact f in Friends)
                {
                    bw.Write(f.Public);
                    bw.Write(f.Name);
                    bw.Write((byte)f.Mascot);
                    bw.Write((byte)f.Star);
                    bw.Write(f.Gone);
                    bw.Write(f.LastSeenUtc.Ticks);
                }
                bw.Write(Threads.Count);
                foreach (ChatThread t in Threads)
                {
                    bw.Write(t.Group != null);
                    if (t.Group != null)
                    {
                        WriteGroup(bw, t.Group);
                        bw.Write(t.Group.Gone);
                    }
                    else bw.Write(t.Friend.Code);
                    bw.Write(t.Unread);
                    bw.Write(t.LastUtc.Ticks);
                    bw.Write(t.Lines.Count);
                    foreach (ChatLine l in t.Lines)
                    {
                        WriteId(bw, l.Id);
                        bw.Write((byte)l.Kind);
                        bw.Write(l.FromCode);
                        bw.Write(l.FromName);
                        bw.Write(l.Text);
                        bw.Write(l.Utc.Ticks);
                        bw.Write((byte)l.Wanted);
                        bw.Write((byte)l.Got);
                        bw.Write((byte)((l.Sent ? 1 : 0) | (l.Failed ? 2 : 0)));
                    }
                }
                bw.Write(Requests.Count);
                foreach (FriendRequest r in Requests)
                {
                    WriteId(bw, r.Id);
                    bw.Write(r.Public);
                    bw.Write(r.Name);
                    bw.Write((byte)r.Mascot);
                    bw.Write((byte)r.Star);
                    bw.Write(r.Utc.Ticks);
                }
                bw.Write(SentRequests.Count);
                foreach (SentRequest r in SentRequests)
                {
                    WriteId(bw, r.Id);
                    bw.Write(r.Code);
                    bw.Write(r.Name);
                    bw.Write(r.Utc.Ticks);
                }
                bw.Write(_outbox.Count);
                foreach (OutLetter o in _outbox)
                {
                    WriteId(bw, o.Id);
                    bw.Write((byte)o.Type);
                    bw.Write(o.ToPublic);
                    WriteId(bw, o.Group);
                    bw.Write(o.Utc.Ticks);
                    bw.Write(o.Body.Length);
                    bw.Write(o.Body);
                }
                bw.Write(_blocked.Count);
                foreach (string code in _blocked) bw.Write(code);
                bw.Write(_seenOrder.Count);
                foreach (Guid id in _seenOrder) WriteId(bw, id);

                // Since 1.7.0. Older versions stop reading before this.
                bw.Write(_people.Count);
                foreach (PersonKeys p in _people.Values)
                {
                    bw.Write(p.Public);
                    bw.Write(p.Checked);
                    bw.Write(p.TheirTime);
                    bw.Write(p.MyTime);
                    bw.Write(p.Offers.Count);
                    foreach (KeyOffer o in p.Offers)
                    {
                        bw.Write(o.Time);
                        bw.Write(o.Private.Length);
                        bw.Write(o.Private);
                    }
                    bw.Write(p.Session != null);
                    if (p.Session != null) p.Session.Write(bw);
                }
                foreach (OutLetter o in _outbox)
                {
                    bw.Write(o.Locked != null);
                    if (o.Locked == null) continue;
                    bw.Write(o.LockedWith.Length);
                    bw.Write(o.LockedWith);
                    bw.Write(o.Locked.Length);
                    bw.Write(o.Locked);
                }
            });
        }

        private void Deserialize(byte[] data)
        {
            using (BinaryReader br = new BinaryReader(new MemoryStream(data), Encoding.UTF8))
            {
                if (br.ReadInt32() != FileVersion) throw new InvalidDataException();
                FriendIdentity me = new FriendIdentity(br.ReadBytes(br.ReadInt32()));
                _notify = br.ReadBoolean();
                for (int n = br.ReadInt32(); n > 0; n--)
                {
                    FriendContact f = new FriendContact { Public = br.ReadBytes(FriendIdentity.PublicSize) };
                    f.Code = FriendIdentity.CodeOf(f.Public);
                    f.Name = br.ReadString();
                    f.Mascot = MascotCatalog.FromSaved(br.ReadByte());
                    f.Star = br.ReadByte();
                    f.Gone = br.ReadBoolean();
                    f.LastSeenUtc = new DateTime(br.ReadInt64(), DateTimeKind.Utc);
                    Friends.Add(f);
                }
                for (int n = br.ReadInt32(); n > 0; n--)
                {
                    ChatThread t = new ChatThread();
                    if (br.ReadBoolean())
                    {
                        t.Group = ReadGroup(br);
                        t.Group.Gone = br.ReadBoolean();
                    }
                    else t.Friend = FindFriend(br.ReadString());
                    t.Unread = br.ReadInt32();
                    t.LastUtc = new DateTime(br.ReadInt64(), DateTimeKind.Utc);
                    for (int k = br.ReadInt32(); k > 0; k--)
                    {
                        ChatLine l = new ChatLine { Id = ReadId(br), Kind = (ChatLineKind)br.ReadByte(), FromCode = br.ReadString(), FromName = br.ReadString(), Text = br.ReadString() };
                        l.Utc = new DateTime(br.ReadInt64(), DateTimeKind.Utc);
                        l.Wanted = br.ReadByte();
                        l.Got = br.ReadByte();
                        int flags = br.ReadByte();
                        l.Sent = (flags & 1) != 0;
                        l.Failed = (flags & 2) != 0;
                        t.Lines.Add(l);
                    }
                    if (t.Group != null || t.Friend != null) Threads.Add(t);
                }
                for (int n = br.ReadInt32(); n > 0; n--)
                {
                    FriendRequest r = new FriendRequest { Id = ReadId(br), Public = br.ReadBytes(FriendIdentity.PublicSize), Name = br.ReadString() };
                    r.Code = FriendIdentity.CodeOf(r.Public);
                    r.Mascot = MascotCatalog.FromSaved(br.ReadByte());
                    r.Star = br.ReadByte();
                    r.Utc = new DateTime(br.ReadInt64(), DateTimeKind.Utc);
                    Requests.Add(r);
                }
                for (int n = br.ReadInt32(); n > 0; n--)
                {
                    SentRequest r = new SentRequest { Id = ReadId(br), Code = br.ReadString(), Name = br.ReadString(), Utc = new DateTime(br.ReadInt64(), DateTimeKind.Utc) };
                    if (r.Code == "") r.NextTryUtc = DateTime.MaxValue;     // that room is long gone
                    SentRequests.Add(r);
                }
                for (int n = br.ReadInt32(); n > 0; n--)
                {
                    OutLetter o = new OutLetter { Id = ReadId(br), Type = (Say)br.ReadByte(), ToPublic = br.ReadBytes(FriendIdentity.PublicSize), Group = ReadId(br) };
                    o.ToCode = FriendIdentity.CodeOf(o.ToPublic);
                    o.Utc = new DateTime(br.ReadInt64(), DateTimeKind.Utc);
                    o.Body = br.ReadBytes(br.ReadInt32());
                    _outbox.Add(o);
                }
                for (int n = br.ReadInt32(); n > 0; n--) _blocked.Add(br.ReadString());
                for (int n = br.ReadInt32(); n > 0; n--) MarkSeen(ReadId(br));
                if (br.BaseStream.Position < br.BaseStream.Length) ReadPeople(br);
                _me = me;
            }
        }

        private void ReadPeople(BinaryReader br)
        {
            for (int n = br.ReadInt32(); n > 0; n--)
            {
                PersonKeys p = new PersonKeys { Public = br.ReadBytes(FriendIdentity.PublicSize), Checked = br.ReadBoolean(), TheirTime = br.ReadInt64(), MyTime = br.ReadInt64() };
                p.Code = FriendIdentity.CodeOf(p.Public);
                for (int k = br.ReadInt32(); k > 0; k--) p.Offers.Add(new KeyOffer { Time = br.ReadInt64(), Private = br.ReadBytes(br.ReadInt32()) });
                if (br.ReadBoolean()) p.Session = Ratchet.Read(br);
                // Keys of people the user has nothing to do with any more are forgotten.
                if (FindFriend(p.Code) != null || Owes(p.Code) || InSomeGroup(p.Code)) _people[p.Code] = p;
            }
            foreach (OutLetter o in _outbox)
            {
                if (!br.ReadBoolean()) continue;
                o.LockedWith = br.ReadBytes(br.ReadInt32());
                o.Locked = br.ReadBytes(br.ReadInt32());
            }
        }

        private bool Owes(string code) { return _outbox.Exists(delegate(OutLetter o) { return o.ToCode == code; }); }

        private bool InSomeGroup(string code)
        {
            return Threads.Exists(delegate(ChatThread t) { return t.Group != null && t.Group.Find(code) != null; });
        }

        private void Load()
        {
            if (_path == null) return;
            foreach (string file in new string[] { _path, _path + ".bak" })
            {
                try
                {
                    byte[] plain;
                    if (!File.Exists(file) || !DragonSecurityVault.TryUnsealBytesFromCurrentMachine(File.ReadAllBytes(file), out plain)) continue;
                    Deserialize(plain);
                    return;
                }
                catch (Exception)
                {
                    Friends.Clear();
                    Threads.Clear();
                    Requests.Clear();
                    SentRequests.Clear();
                    _outbox.Clear();
                    _people.Clear();
                    _blocked.Clear();
                    _seen.Clear();
                    _seenOrder.Clear();
                }
            }
            // Unreadable, not absent: put aside rather than overwritten.
            try { if (File.Exists(_path)) File.Copy(_path, _path + ".unreadable", true); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        private readonly object _fileGate = new object();
        private int _saveOrder;
        private int _savedOrder;

        private void Save(bool wait)
        {
            _dirty = false;
            if (_path == null || _me == null) return;
            byte[] plain = Serialize();
            int order = ++_saveOrder;
            if (wait) WriteFile(plain, order);
            else ThreadPool.QueueUserWorkItem(delegate { WriteFile(plain, order); });
        }

        private void WriteFile(byte[] plain, int order)
        {
            lock (_fileGate)
            {
                if (order < _savedOrder) return;
                _savedOrder = order;
                try
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(_path));
                    File.WriteAllBytes(_path + ".tmp", DragonSecurityVault.SealBytesForCurrentMachine(plain));
                    if (File.Exists(_path)) File.Replace(_path + ".tmp", _path, _path + ".bak");
                    else File.Move(_path + ".tmp", _path);
                }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
                catch (System.Security.Cryptography.CryptographicException) { }
            }
        }

        public void Dispose()
        {
            if (_open)
            {
                foreach (FriendContact f in Friends) if (f.IsOnline) Whisper(Say.Bye, Guid.NewGuid(), f, null);
            }
            if (_dirty) Save(true);
            _wire.Dispose();
        }

        // ---------------------------------------------------------------------
        // Self-test: people who only exist in memory talk to each other
        // ---------------------------------------------------------------------
        public static string RunSelfTest()
        {
            string fault = SecureBox.SelfTest() ?? Ratchet.SelfTest();
            if (fault != null) return fault;
            LocalFriendWire.Post post = new LocalFriendWire.Post();
            string folder = Path.Combine(Path.GetTempPath(), "tl3d_friends_" + Guid.NewGuid().ToString("N"));
            Func<string, FriendHub> open = delegate(string name)
            {
                DragonStateData st = new DragonStateData { EphemeralQaMode = true, PlayerNickname = name };
                return new FriendHub(st, new LocalFriendWire(post), Path.Combine(folder, name));
            };
            FriendHub an = open("An"), binh = open("Bình"), chi = open("Chi");
            List<FriendHub> all = new List<FriendHub> { an, binh, chi };
            Action settle = delegate { for (int i = 0; i < 12; i++) foreach (FriendHub h in all) h.Step(); };
            try
            {
                foreach (FriendHub h in all) h.Join();
                string shown = "Mã của mình nè bạn ơi " + FriendIdentity.ShowCode(binh.MyCode).ToLowerInvariant() + " nhé";
                if (FriendIdentity.FindCode(shown) != binh.MyCode) return "FAIL: Friends: code not found in a sentence";
                char[] typo = binh.MyCode.ToCharArray();
                typo[3] = typo[3] == '7' ? '8' : '7';
                if (an.AddByCode(new string(typo)) != AddFriendResult.BadCode) return "FAIL: Friends: typing mistake accepted";
                if (an.AddByCode(an.MyCode) != AddFriendResult.OwnCode) return "FAIL: Friends: own code accepted";

                an.AddByCode(shown);
                settle();
                if (binh.Requests.Count != 1 || binh.Requests[0].Name != "An" || binh.Friends.Count != 0) return "FAIL: Friends: request did not arrive once";
                binh.Accept(binh.Requests[0]);
                settle();
                if (an.Friends.Count != 1 || an.Friends[0].Name != "Bình" || !an.Friends[0].IsOnline || !binh.Friends[0].IsOnline) return "FAIL: Friends: accepting did not connect both";

                an.SendText(an.Threads[0], "Chào Bình!\nTối đấu không?");
                settle();
                ChatLine got = binh.Threads[0].Lines[binh.Threads[0].Lines.Count - 1];
                ChatLine sent = an.Threads[0].Lines[an.Threads[0].Lines.Count - 1];
                if (got.Text != "Chào Bình!\nTối đấu không?" || binh.Threads[0].Unread != 1 || sent.Got != 1) return "FAIL: Friends: message or its confirmation got lost";

                // Both have the same session and the same safety number, and a stolen identity opens no message.
                PersonKeys ka = an._people[binh.MyCode], kb = binh._people[an.MyCode];
                if (ka.Session == null || kb.Session == null || !SecureBox.Same(ka.Session.Id, kb.Session.Id)) return "FAIL: Friends: no common session";
                if (an.SafetyNumber(an.Friends[0]) != binh.SafetyNumber(binh.Friends[0])) return "FAIL: Friends: safety numbers differ";
                an.SendText(an.Threads[0], "Chào");
                byte[] outer = FriendIdentity.BoxKeys(binh.MyCode).Open(post.Last);
                byte[] envelope = binh._me.KeysFor(an._me.Public, false).Open(SecureBox.Part(outer, 65, outer.Length - 65));
                if (envelope == null || (Say)envelope[0] != Say.Locked) return "FAIL: Friends: message without a key of its own";
                int size = post.Last.Length;
                an.SendText(an.Threads[0], "Một câu dài hơn hẳn để xem độ dài có lộ ra ngoài hay không");
                if (post.Last.Length != size) return "FAIL: Friends: the size tells how much was written";
                settle();

                // Either side loses its keys, as after a crash: new ones are agreed on and nothing gets lost.
                foreach (FriendHub loser in new FriendHub[] { an, binh })
                {
                    loser._people.Clear();
                    foreach (FriendHub writer in new FriendHub[] { an, binh })
                    {
                        writer.SendText(writer.Threads[0], "Vẫn tới");
                        settle();
                    }
                    foreach (FriendHub h in all)
                        foreach (PersonKeys p in h._people.Values)
                            if (p.TroubleUtc != DateTime.MinValue) p.TroubleUtc = DateTime.UtcNow.AddMinutes(-1);
                    foreach (FriendHub h in all) h._nextPumpUtc = DateTime.MinValue;
                    settle();
                    if (an._outbox.Count + binh._outbox.Count > 0) return "FAIL: Friends: lost keys were not replaced";
                    if (!SecureBox.Same(an._people[binh.MyCode].Session.Id, binh._people[an.MyCode].Session.Id)) return "FAIL: Friends: different sessions after a repair";
                }
                if (binh.Threads[0].Unread != 5 || an.Threads[0].Unread != 2) return "FAIL: Friends: message lost or doubled while keys were replaced";
                binh.MarkRead(binh.Threads[0]);
                binh.Threads[0].Unread = 1;

                // Bình closes the app; An writes; Bình comes back and finds everything.
                all.Remove(binh);
                binh.Dispose();
                settle();
                if (an.Friends[0].IsOnline) return "FAIL: Friends: goodbye not noticed";
                an.SendText(an.Threads[0], "Khi nào mở máy thì đọc nhé");
                settle();
                if (an.Threads[0].Lines[an.Threads[0].Lines.Count - 1].Got != 0) return "FAIL: Friends: confirmed by nobody";
                binh = open("Bình");
                all.Add(binh);
                if (!binh.HasSession(binh.Friends[0])) return "FAIL: Friends: keys were not saved";
                settle();
                got = binh.Threads[0].Lines[binh.Threads[0].Lines.Count - 1];
                if (got.Text != "Khi nào mở máy thì đọc nhé" || binh.Threads[0].Unread != 2) return "FAIL: Friends: message for a closed app got lost";
                if (an.Threads[0].Lines[an.Threads[0].Lines.Count - 1].Got != 1) return "FAIL: Friends: late confirmation got lost";

                // The network swallows a message; it is sent again.
                post.LoseEverything = true;
                an.SendText(an.Threads[0], "Tin bị rơi");
                settle();
                post.LoseEverything = false;
                foreach (OutLetter o in an._outbox) o.NextTryUtc = DateTime.MinValue;
                an._nextPumpUtc = DateTime.MinValue;
                settle();
                if (binh.Threads[0].Lines[binh.Threads[0].Lines.Count - 1].Text != "Tin bị rơi") return "FAIL: Friends: lost message was not repeated";

                // A group whose members do not all know each other.
                chi.AddByCode(an.MyCode);
                settle();
                an.Accept(an.Requests[0]);
                settle();
                ChatThread ga = an.CreateGroup("Hội đấu", new List<FriendContact>(an.Friends));
                settle();
                ChatThread gb = binh.FindGroup(ga.Group.Id), gc = chi.FindGroup(ga.Group.Id);
                if (gb == null || gc == null || gc.Group.Members.Count != 3) return "FAIL: Friends: group did not reach its members";
                chi.SendText(gc, "Chào cả nhóm");
                settle();
                if (gb.Lines[gb.Lines.Count - 1].Text != "Chào cả nhóm" || ga.Lines[ga.Lines.Count - 1].FromName != "Chi" || gc.Lines[gc.Lines.Count - 1].Got != 2) return "FAIL: Friends: group message did not reach everybody";
                if (binh.Friends.Count != 1) return "FAIL: Friends: sharing a group must not make friends";
                binh.RenameGroup(gb, "Chiếm quyền");
                settle();
                if (ga.Group.Name != "Hội đấu") return "FAIL: Friends: only the owner may rename a group";
                an.RemoveFromGroup(ga, chi.MyCode);
                settle();
                if (!gc.Group.Gone || gb.Group.Members.Count != 2 || chi.SendText(gc, "Còn ai không")) return "FAIL: Friends: removed member is still in the group";
                an.LeaveGroup(ga);
                settle();
                if (!binh.IsOwner(gb.Group) || gb.Group.Members.Count != 1) return "FAIL: Friends: group was not handed over";

                // Asking somebody met in a room, and saying no.
                binh.TakeRoomRequest(chi.MakeRoomRequest("Bình"));
                if (binh.Requests.Count != 1) return "FAIL: Friends: room request did not arrive";
                FriendRequest no = binh.Requests[0];
                binh.Decline(no, true);
                chi.AddByCode(binh.MyCode);
                settle();
                if (binh.Requests.Count != 0) return "FAIL: Friends: blocked person came through";

                an.RemoveFriend(an.FindFriend(binh.MyCode), false);
                settle();
                if (!binh.Friends[0].Gone || binh.SendText(binh.Threads[0], "Ơ kìa")) return "FAIL: Friends: ended friendship is still open";
                foreach (FriendHub h in all) if (h._outbox.Count > 0) return "FAIL: Friends: outbox not empty";
                return "PASS: Friends, AES-256-GCM, key ratchet and repair, offline messages, repeats, groups, blocking and saved history verified!";
            }
            finally
            {
                foreach (FriendHub h in all) h.Dispose();
                try { Directory.Delete(folder, true); } catch (IOException) { }
            }
        }
    }
}
