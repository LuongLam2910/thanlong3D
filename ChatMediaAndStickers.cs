using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;
using Timer = System.Windows.Forms.Timer;

namespace DesktopDragon3D
{
    // =========================================================================
    // REAL MULTI-FRAME ANIMATED ONLINE GIF & TRANSPARENT TIKTOK STICKER ITEM
    // =========================================================================
    internal sealed class OnlineGifItem
    {
        public string Title;
        public string GifUrl;           // Full animated .gif HTTPS URL sent in chat (200w.gif / 512.gif)
        public string PreviewUrl;       // Fast 100w.gif thumbnail URL for instant 60fps picker grid
        public bool IsSticker;          // True for transparent TikTok/Giphy Stickers & 3D Animated Emojis
        public DragonStickerDef Local;  // Non-null only for built-in offline 3D mascot stickers
    }

    internal sealed class AnimatedGifReel : IDisposable
    {
        public Bitmap[] Frames;
        public int[] DelayMs;
        public int TotalDurationMs;
        public Size NaturalSize;
        public bool Failed;
        public volatile bool Loading;

        public Bitmap FrameAt(int nowTickMs)
        {
            Bitmap[] f = Frames;
            if (f == null || f.Length == 0) return null;
            if (f.Length == 1 || TotalDurationMs <= 0) return f[0];
            int t = ((nowTickMs % TotalDurationMs) + TotalDurationMs) % TotalDurationMs;
            int acc = 0;
            for (int i = 0; i < f.Length; i++)
            {
                acc += DelayMs[i];
                if (t < acc) return f[i];
            }
            return f[f.Length - 1];
        }

        public void Dispose()
        {
            if (Frames != null)
            {
                for (int i = 0; i < Frames.Length; i++)
                    if (Frames[i] != null) Frames[i].Dispose();
                Frames = null;
            }
        }
    }

    // =========================================================================
    // GIPHY + NOTO 3D TIKTOK GIF & STICKER ENGINE
    // Powered by live Giphy Trending/Search GIFs & Transparent Animated Stickers
    // (the exact provider powering TikTok comments & DMs) + Google Noto 3D Emojis!
    // =========================================================================
    internal static class OnlineGifService
    {
        private const string GifWireTag = "#gif:";
        private const string StickerWireTag = "#stk:";
        private const int MaxDownloadBytes = 4 * 1024 * 1024;
        private const int MaxExtractedFrames = 26;
        private const int MaxCachedReels = 84;

        // Verified working public Giphy Web SDK keys with automatic failover
        private static readonly string[] GiphyKeys = new string[]
        {
            "GlVGYHkr3WSBnllca54iNt0yFbjz7L65",
            "sXpGFDGZs0Dv1mmNFvYaGUvYwKX0PWIh"
        };

        public sealed class SubChip
        {
            public readonly string Query;
            public readonly string Label;
            public SubChip(string query, string label) { Query = query; Label = label; }
        }

        // Clean Vietnamese sub-category filter pills (zero broken GDI stick emojis!)
        public static readonly SubChip[] FilterChips = new SubChip[]
        {
            new SubChip("",                   "Xu hướng"),
            new SubChip("funny meme laugh",   "Hài / Meme"),
            new SubChip("love heart cute",    "Thả tim"),
            new SubChip("funny cat dog cute", "Mèo & Cún"),
            new SubChip("dance party vibe",   "Quẩy"),
            new SubChip("shocked omg slap",   "Cà khịa"),
            new SubChip("crying sad mood",    "Khóc / Dỗi"),
            new SubChip("thumbs up clap win", "Quá đỉnh")
        };

        // 24 Official Google Noto Full-Color 3D Animated Emojis + Quick Bar Icons
        public sealed class NotoEmojiDef
        {
            public readonly string Code;
            public readonly string CharText;
            public readonly string Title;
            public readonly Color FallbackColor;

            public NotoEmojiDef(string code, string charText, string title, Color col)
            {
                Code = code; CharText = charText; Title = title; FallbackColor = col;
            }

            public string Png72Url { get { return "https://fonts.gstatic.com/s/e/notoemoji/latest/" + Code + "/72.png"; } }
            public string Gif512Url { get { return "https://fonts.gstatic.com/s/e/notoemoji/latest/" + Code + "/512.gif"; } }
        }

        public static readonly NotoEmojiDef[] Noto3DEmojis = new NotoEmojiDef[]
        {
            new NotoEmojiDef("1f602",     "😂", "Cười ra nước mắt",  Color.FromArgb(255, 204, 48)),
            new NotoEmojiDef("2764_fe0f", "❤️", "Trái tim đập",      Color.FromArgb(255, 58, 96)),
            new NotoEmojiDef("1f525",     "🔥", "Cháy rực lửa",      Color.FromArgb(255, 118, 32)),
            new NotoEmojiDef("1f923",     "🤣", "Cười lăn lộn",      Color.FromArgb(255, 196, 42)),
            new NotoEmojiDef("1f60d",     "😍", "Mắt trái tim",      Color.FromArgb(255, 112, 156)),
            new NotoEmojiDef("1f62d",     "😭", "Khóc thành sông",   Color.FromArgb(86, 188, 255)),
            new NotoEmojiDef("1f60e",     "😎", "Đeo kính cực ngầu", Color.FromArgb(98, 218, 255)),
            new NotoEmojiDef("1f97a",     "🥺", "Mắt long lanh",     Color.FromArgb(255, 196, 98)),
            new NotoEmojiDef("1f44d",     "👍", "Tuyệt vời (Like)",  Color.FromArgb(255, 212, 72)),
            new NotoEmojiDef("1f973",     "🥳", "Tiệc ăn mừng",      Color.FromArgb(196, 116, 255)),
            new NotoEmojiDef("1f618",     "😘", "Hôn gió thả tim",   Color.FromArgb(255, 96, 148)),
            new NotoEmojiDef("1f92f",     "🤯", "Nổ tung đầu",       Color.FromArgb(255, 144, 68)),
            new NotoEmojiDef("1f621",     "😡", "Nổi giận đùng đùng",Color.FromArgb(255, 72, 68)),
            new NotoEmojiDef("1f929",     "🤩", "Mắt ngôi sao",      Color.FromArgb(255, 224, 78)),
            new NotoEmojiDef("1f631",     "😱", "Hoảng hồn bất ngờ", Color.FromArgb(132, 196, 255)),
            new NotoEmojiDef("1f914",     "🤔", "Suy tư cà khịa",    Color.FromArgb(255, 196, 64)),
            new NotoEmojiDef("1f44f",     "👏", "Vỗ tay tán thưởng", Color.FromArgb(255, 208, 86)),
            new NotoEmojiDef("1f4af",     "💯", "100 điểm chuẩn",    Color.FromArgb(255, 64, 88)),
            new NotoEmojiDef("1f389",     "🎉", "Pháo giấy mừng",    Color.FromArgb(146, 118, 255)),
            new NotoEmojiDef("1f634",     "😴", "Ngủ gật khò khò",   Color.FromArgb(124, 168, 255)),
            new NotoEmojiDef("1f64f",     "🙏", "Cảm ơn / Đa tạ",    Color.FromArgb(255, 206, 102)),
            new NotoEmojiDef("1f4aa",     "💪", "Quá mạnh mẽ",       Color.FromArgb(255, 182, 74)),
            new NotoEmojiDef("1f440",     "👀", "Hóng biến căng",    Color.FromArgb(196, 228, 255)),
            new NotoEmojiDef("1f480",     "💀", "Cười xỉu ngang",    Color.FromArgb(210, 218, 240))
        };

        // Smart Vietnamese -> Global Meme Query Expansion
        private static readonly string[,] VnSearchMap = new string[,]
        {
            { "mèo", "funny cat meme" }, { "meo", "funny cat meme" },
            { "chó", "funny dog" }, { "cho", "funny dog" }, { "cún", "cute puppy" },
            { "cười", "laughing meme funny" }, { "cuoi", "laughing meme funny" }, { "haha", "laughing meme" }, { "hài", "funny meme" },
            { "khóc", "crying meme sad" }, { "khoc", "crying meme sad" }, { "buồn", "sad cry" }, { "dỗi", "pout sulk cute" },
            { "yêu", "love heart cute" }, { "yeu", "love heart cute" }, { "tim", "heart love" }, { "ôm", "hug cute" }, { "hôn", "kiss love" },
            { "nhảy", "dance party vibe" }, { "nhay", "dance party vibe" }, { "quẩy", "party dance" }, { "quay", "party dance" },
            { "vỗ tay", "applause clap" }, { "chúc mừng", "celebrate party" }, { "thắng", "victory win" }, { "đỉnh", "goat awesome" },
            { "giận", "angry rage" }, { "tức", "angry mad" }, { "đánh", "slap bonk" }, { "tát", "slap funny" }, { "cà khịa", "smirk troll" },
            { "ngủ", "sleepy tired" }, { "ngu", "sleepy cat" },
            { "chào", "hello wave cute" }, { "hello", "hello wave" }, { "hi", "hi wave cute" },
            { "bất ngờ", "shocked omg" }, { "wow", "mind blown wow" }, { "hóng", "popcorn watching" },
            { "ngầu", "cool sunglasses boss" }, { "ok", "thumbs up ok" }, { "like", "thumbs up" }, { "cảm ơn", "thank you bow" }
        };

        private static readonly Dictionary<string, AnimatedGifReel> _reels = new Dictionary<string, AnimatedGifReel>();
        private static readonly Queue<string> _reelOrder = new Queue<string>();
        private static readonly Dictionary<string, List<OnlineGifItem>> _searchCache = new Dictionary<string, List<OnlineGifItem>>();
        private static readonly Dictionary<string, Bitmap> _emojiIcons = new Dictionary<string, Bitmap>();
        private static readonly HashSet<string> _emojiLoading = new HashSet<string>();
        private static int _activeDownloads = 0;

        public static event Action MediaUpdated;

        static OnlineGifService()
        {
            try { ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072; } catch { }
            try { ServicePointManager.DefaultConnectionLimit = Math.Max(12, ServicePointManager.DefaultConnectionLimit); } catch { }
        }

        public static int NowTickMs { get { return Environment.TickCount & 0x7FFFFFFF; } }

        public static string EncodeWire(string url, string title, bool isSticker = false)
        {
            string cleanTitle = string.IsNullOrEmpty(title)
                ? (isSticker ? "Sticker" : "GIF")
                : title.Replace("]", "").Replace("|", " ").Trim();
            if (cleanTitle.Length > 26) cleanTitle = cleanTitle.Substring(0, 26);
            string prefix = isSticker ? "[Sticker: " : "[GIF: ";
            string tag = isSticker ? StickerWireTag : GifWireTag;
            return prefix + cleanTitle + "] " + tag + url.Trim();
        }

        public static bool IsSafeHttpsGifUrl(string url)
        {
            if (string.IsNullOrEmpty(url) || url.Length > 380) return false;
            Uri u;
            if (!Uri.TryCreate(url, UriKind.Absolute, out u)) return false;
            if (!string.Equals(u.Scheme, "https", StringComparison.OrdinalIgnoreCase)) return false;
            return !u.IsLoopback;
        }

        public static bool TryParseMedia(string text, out string url, out bool isSticker)
        {
            url = null;
            isSticker = false;
            if (string.IsNullOrEmpty(text)) return false;
            string trimmed = text.Trim();

            int stkIdx = trimmed.IndexOf(StickerWireTag, StringComparison.Ordinal);
            if (stkIdx >= 0)
            {
                string cand = SliceToken(trimmed.Substring(stkIdx + StickerWireTag.Length));
                if (IsSafeHttpsGifUrl(cand)) { url = cand; isSticker = true; return true; }
            }

            int gifIdx = trimmed.IndexOf(GifWireTag, StringComparison.Ordinal);
            if (gifIdx >= 0)
            {
                string cand = SliceToken(trimmed.Substring(gifIdx + GifWireTag.Length));
                if (IsSafeHttpsGifUrl(cand))
                {
                    url = cand;
                    isSticker = cand.IndexOf("notoemoji", StringComparison.OrdinalIgnoreCase) >= 0;
                    return true;
                }
            }

            if (trimmed.StartsWith("https://", StringComparison.OrdinalIgnoreCase) &&
                trimmed.IndexOf(' ') < 0 &&
                (trimmed.EndsWith(".gif", StringComparison.OrdinalIgnoreCase) || trimmed.IndexOf(".gif?", StringComparison.OrdinalIgnoreCase) > 0) &&
                IsSafeHttpsGifUrl(trimmed))
            {
                url = trimmed;
                isSticker = trimmed.IndexOf("notoemoji", StringComparison.OrdinalIgnoreCase) >= 0;
                return true;
            }
            return false;
        }

        public static bool TryParseUrl(string text, out string url)
        {
            bool unused;
            return TryParseMedia(text, out url, out unused);
        }

        private static string SliceToken(string s)
        {
            string cand = (s ?? "").Trim();
            int end = cand.IndexOfAny(new char[] { ' ', '\r', '\n', '\t' });
            return end > 0 ? cand.Substring(0, end) : cand;
        }

        public static string PreviewLabel(string rawText)
        {
            string url;
            bool isSticker;
            if (TryParseMedia(rawText, out url, out isSticker))
                return isSticker ? "[Sticker động]" : "[GIF động]";
            return DragonStickerBook.PreviewLabel(rawText);
        }

        // Returns cached full-color 72x72 3D Noto Emoji PNG (downloading asynchronously on first request).
        public static Bitmap GetColorEmojiIcon(NotoEmojiDef def)
        {
            if (def == null) return null;
            lock (_emojiIcons)
            {
                Bitmap bmp;
                if (_emojiIcons.TryGetValue(def.Code, out bmp)) return bmp;
                if (_emojiLoading.Contains(def.Code)) return null;
                _emojiLoading.Add(def.Code);
            }

            ThreadPool.QueueUserWorkItem(delegate
            {
                Bitmap loaded = null;
                try
                {
                    byte[] bytes = HttpGetBytes(def.Png72Url, 131072, 6000);
                    if (bytes != null && bytes.Length > 32)
                    {
                        using (MemoryStream ms = new MemoryStream(bytes))
                        using (Image src = Image.FromStream(ms, false, true))
                            loaded = new Bitmap(src);
                    }
                }
                catch { }
                lock (_emojiIcons)
                {
                    _emojiLoading.Remove(def.Code);
                    if (loaded != null) _emojiIcons[def.Code] = loaded;
                }
                if (loaded != null) NotifyUpdated();
            });
            return null;
        }

        public static void WarmQuickEmojiIcons()
        {
            for (int i = 0; i < Math.Min(10, Noto3DEmojis.Length); i++)
                GetColorEmojiIcon(Noto3DEmojis[i]);
        }

        // Gets or starts downloading/decoding an animated GIF reel asynchronously. Never blocks UI!
        public static AnimatedGifReel GetOrLoadReel(string url, int maxDim = 180)
        {
            if (!IsSafeHttpsGifUrl(url)) return null;
            string key = url + "|" + (maxDim <= 116 ? "S" : "M");
            int targetDim = maxDim <= 116 ? 114 : 210;
            AnimatedGifReel reel;
            lock (_reels)
            {
                if (_reels.TryGetValue(key, out reel)) return reel;
                if (_activeDownloads >= 8) return null;
                reel = new AnimatedGifReel { Loading = true };
                while (_reelOrder.Count >= MaxCachedReels)
                {
                    string oldKey = _reelOrder.Dequeue();
                    AnimatedGifReel old;
                    if (_reels.TryGetValue(oldKey, out old))
                    {
                        _reels.Remove(oldKey);
                        old.Dispose();
                    }
                }
                _reels[key] = reel;
                _reelOrder.Enqueue(key);
                Interlocked.Increment(ref _activeDownloads);
            }

            ThreadPool.QueueUserWorkItem(delegate
            {
                try
                {
                    byte[] raw = HttpGetBytes(url, MaxDownloadBytes, 8000);
                    if (raw == null || raw.Length < 32 || !DecodeGifBytes(raw, targetDim, reel))
                        reel.Failed = true;
                }
                catch
                {
                    reel.Failed = true;
                }
                finally
                {
                    reel.Loading = false;
                    Interlocked.Decrement(ref _activeDownloads);
                    NotifyUpdated();
                }
            });
            return reel;
        }

        // tabMode: 0 = Giphy GIFs, 1 = Giphy Transparent Stickers, 2 = 3D Animated Emojis, 3 = Local 3D Mascots
        public static void QueryTabAsync(int tabMode, string rawQuery, Action<List<OnlineGifItem>> callback)
        {
            if (tabMode == 3)
            {
                List<OnlineGifItem> local = new List<OnlineGifItem>();
                foreach (DragonStickerDef d in DragonStickerBook.All)
                    local.Add(new OnlineGifItem { Title = d.Title, Local = d, IsSticker = true });
                callback(local);
                return;
            }

            if (tabMode == 2)
            {
                string q = (rawQuery ?? "").Trim().ToLowerInvariant();
                List<OnlineGifItem> emojis = BuildNoto3DList(q);
                callback(emojis);
                return;
            }

            bool stickers = (tabMode == 1);
            string cleanQ = (rawQuery ?? "").Trim();
            string cacheKey = (stickers ? "stk:" : "gif:") + cleanQ.ToLowerInvariant();
            lock (_searchCache)
            {
                List<OnlineGifItem> cached;
                if (_searchCache.TryGetValue(cacheKey, out cached) && cached.Count > 0)
                {
                    callback(new List<OnlineGifItem>(cached));
                    return;
                }
            }

            ThreadPool.QueueUserWorkItem(delegate
            {
                List<OnlineGifItem> results = new List<OnlineGifItem>();
                try
                {
                    string expanded = ExpandQuery(cleanQ);
                    FetchGiphy(stickers, expanded, 24, results);
                    if (results.Count < 6 && !stickers)
                    {
                        FetchOpenverse(expanded.Length > 0 ? expanded : "funny meme reaction", 14, results);
                    }
                }
                catch { }

                if (results.Count == 0)
                {
                    results.AddRange(BuildNoto3DList(""));
                }
                else
                {
                    lock (_searchCache)
                    {
                        if (_searchCache.Count > 40) _searchCache.Clear();
                        _searchCache[cacheKey] = new List<OnlineGifItem>(results);
                    }
                }
                callback(results);
            });
        }

        private static string ExpandQuery(string rawQuery)
        {
            string q = (rawQuery ?? "").Trim();
            if (q.Length == 0) return "";
            string lower = q.ToLowerInvariant();
            int mapLen = VnSearchMap.GetLength(0);
            for (int i = 0; i < mapLen; i++)
            {
                if (lower == VnSearchMap[i, 0] || lower.Contains(VnSearchMap[i, 0]))
                    return VnSearchMap[i, 1];
            }
            return q;
        }

        private static List<OnlineGifItem> BuildNoto3DList(string filterLower)
        {
            List<OnlineGifItem> list = new List<OnlineGifItem>();
            for (int i = 0; i < Noto3DEmojis.Length; i++)
            {
                NotoEmojiDef e = Noto3DEmojis[i];
                if (!string.IsNullOrEmpty(filterLower) &&
                    e.Title.ToLowerInvariant().IndexOf(filterLower, StringComparison.Ordinal) < 0 &&
                    e.CharText != filterLower)
                    continue;
                list.Add(new OnlineGifItem
                {
                    Title = e.Title,
                    GifUrl = e.Gif512Url,
                    PreviewUrl = e.Gif512Url,
                    IsSticker = true
                });
            }
            if (list.Count == 0 && !string.IsNullOrEmpty(filterLower))
                return BuildNoto3DList("");
            return list;
        }

        private static void FetchGiphy(bool stickers, string query, int limit, List<OnlineGifItem> outList)
        {
            string kindPath = stickers ? "stickers" : "gifs";
            bool isTrending = string.IsNullOrEmpty(query);

            for (int k = 0; k < GiphyKeys.Length; k++)
            {
                try
                {
                    string endpoint = isTrending
                        ? ("https://api.giphy.com/v1/" + kindPath + "/trending?api_key=" + GiphyKeys[k] + "&limit=" + limit + "&rating=pg-13")
                        : ("https://api.giphy.com/v1/" + kindPath + "/search?api_key=" + GiphyKeys[k] + "&q=" + Uri.EscapeDataString(query) + "&limit=" + limit + "&rating=pg-13&lang=vi");

                    byte[] bytes = HttpGetBytes(endpoint, 262144, 6500);
                    if (bytes == null || bytes.Length < 40) continue;
                    string json = Encoding.UTF8.GetString(bytes);

                    // Match each Giphy item's clean alphanumeric ID + title
                    MatchCollection matches = Regex.Matches(
                        json,
                        "\"type\"\\s*:\\s*\"(?:gif|sticker)\"\\s*,\\s*\"id\"\\s*:\\s*\"([A-Za-z0-9_-]{6,40})\"[^{}]*?\"title\"\\s*:\\s*\"([^\"]*)\"",
                        RegexOptions.IgnoreCase);

                    foreach (Match m in matches)
                    {
                        string id = m.Groups[1].Value;
                        string rawTitle = UnescapeJson(m.Groups[2].Value);
                        rawTitle = Regex.Replace(rawTitle, "\\s*(?:GIF|Sticker)(?:\\s+by\\s+.*)?$", "", RegexOptions.IgnoreCase).Trim();
                        if (rawTitle.Length == 0) rawTitle = stickers ? "Sticker" : "GIF";

                        string previewUrl = "https://i.giphy.com/media/" + id + "/100w.gif";
                        string fullUrl = "https://i.giphy.com/media/" + id + "/200w.gif";
                        if (!ContainsUrl(outList, fullUrl))
                        {
                            outList.Add(new OnlineGifItem
                            {
                                Title = rawTitle,
                                GifUrl = fullUrl,
                                PreviewUrl = previewUrl,
                                IsSticker = stickers
                            });
                        }
                    }

                    if (outList.Count > 0) return;
                }
                catch { }
            }
        }

        private static void FetchOpenverse(string query, int limit, List<OnlineGifItem> outList)
        {
            try
            {
                string url = "https://api.openverse.org/v1/images/?q=" + Uri.EscapeDataString(query)
                           + "&extension=gif&mature=false&page_size=" + Math.Max(2, Math.Min(20, limit));
                byte[] bytes = HttpGetBytes(url, 196608, 6500);
                if (bytes == null) return;
                string json = Encoding.UTF8.GetString(bytes);

                foreach (Match item in Regex.Matches(json, "\\{[^{}]*\"filetype\"\\s*:\\s*\"gif\"[^{}]*\\}", RegexOptions.IgnoreCase))
                {
                    string block = item.Value;
                    Match mSize = Regex.Match(block, "\"filesize\"\\s*:\\s*(\\d+)");
                    long fsize = 0;
                    if (mSize.Success && long.TryParse(mSize.Groups[1].Value, out fsize) && fsize > 3800000L) continue;

                    Match mUrl = Regex.Match(block, "\"url\"\\s*:\\s*\"(https://[^\"]+\\.gif(?:\\?[^\"]*)?)\"", RegexOptions.IgnoreCase);
                    if (!mUrl.Success) continue;
                    string gifUrl = UnescapeJson(mUrl.Groups[1].Value);
                    if (!IsSafeHttpsGifUrl(gifUrl) || ContainsUrl(outList, gifUrl)) continue;

                    Match mTitle = Regex.Match(block, "\"title\"\\s*:\\s*\"([^\"]*)\"");
                    string title = mTitle.Success ? UnescapeJson(mTitle.Groups[1].Value) : query;
                    outList.Add(new OnlineGifItem { Title = title, GifUrl = gifUrl, PreviewUrl = gifUrl, IsSticker = false });
                }
            }
            catch { }
        }

        private static bool ContainsUrl(List<OnlineGifItem> list, string url)
        {
            for (int i = 0; i < list.Count; i++)
                if (string.Equals(list[i].GifUrl, url, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        private static string UnescapeJson(string s)
        {
            return (s ?? "").Replace("\\/", "/").Replace("\\\"", "\"").Replace("\\u0026", "&").Trim();
        }

        private static byte[] HttpGetBytes(string url, int maxBytes, int timeoutMs)
        {
            HttpWebRequest req = (HttpWebRequest)WebRequest.Create(url);
            req.Method = "GET";
            req.UserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) ThanLong3D/1.16";
            req.Accept = "application/json, image/gif, image/png, */*";
            req.Timeout = timeoutMs;
            req.ReadWriteTimeout = timeoutMs;
            req.AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate;

            using (WebResponse resp = req.GetResponse())
            {
                if (resp.ContentLength > maxBytes) return null;
                using (Stream st = resp.GetResponseStream())
                using (MemoryStream ms = new MemoryStream())
                {
                    byte[] buf = new byte[8192];
                    int read;
                    while ((read = st.Read(buf, 0, buf.Length)) > 0)
                    {
                        if (ms.Length + read > maxBytes) return null;
                        ms.Write(buf, 0, read);
                    }
                    return ms.ToArray();
                }
            }
        }

        private static bool DecodeGifBytes(byte[] raw, int maxDim, AnimatedGifReel target)
        {
            using (MemoryStream ms = new MemoryStream(raw))
            using (Image img = Image.FromStream(ms, false, true))
            {
                if (img.Width <= 0 || img.Height <= 0 || img.Width > 4096 || img.Height > 4096) return false;
                float ratio = Math.Min(1f, Math.Min(maxDim / (float)img.Width, maxDim / (float)img.Height));
                int w = Math.Max(24, (int)Math.Round(img.Width * ratio));
                int h = Math.Max(24, (int)Math.Round(img.Height * ratio));
                target.NaturalSize = new Size(img.Width, img.Height);

                int rawCount = 1;
                FrameDimension dim = FrameDimension.Time;
                try
                {
                    Guid[] dims = img.FrameDimensionsList;
                    if (dims != null && dims.Length > 0)
                    {
                        dim = new FrameDimension(dims[0]);
                        rawCount = Math.Max(1, img.GetFrameCount(dim));
                    }
                }
                catch { rawCount = 1; }

                byte[] delayProp = null;
                try
                {
                    foreach (int pid in img.PropertyIdList)
                    {
                        if (pid == 0x5100) { delayProp = img.GetPropertyItem(0x5100).Value; break; }
                    }
                }
                catch { }

                int outCount = Math.Min(MaxExtractedFrames, rawCount);
                Bitmap[] frames = new Bitmap[outCount];
                int[] delays = new int[outCount];
                int totalMs = 0;

                for (int i = 0; i < outCount; i++)
                {
                    int srcIdx = outCount == rawCount ? i : (i * rawCount / outCount);
                    int nextSrcIdx = outCount == rawCount ? (i + 1) : ((i + 1) * rawCount / outCount);
                    if (rawCount > 1) img.SelectActiveFrame(dim, srcIdx);

                    Bitmap frameBmp = new Bitmap(w, h, PixelFormat.Format32bppPArgb);
                    using (Graphics g = Graphics.FromImage(frameBmp))
                    {
                        g.Clear(Color.Transparent);
                        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                        g.SmoothingMode = SmoothingMode.AntiAlias;
                        g.DrawImage(img, new Rectangle(0, 0, w, h));
                    }
                    frames[i] = frameBmp;

                    int sumDelayMs = 0;
                    for (int k = srcIdx; k < nextSrcIdx; k++)
                    {
                        int cs = (delayProp != null && (k + 1) * 4 <= delayProp.Length)
                            ? BitConverter.ToInt32(delayProp, k * 4)
                            : 8;
                        sumDelayMs += Math.Max(40, Math.Min(1000, cs * 10));
                    }
                    delays[i] = Math.Max(45, sumDelayMs);
                    totalMs += delays[i];
                }

                target.Frames = frames;
                target.DelayMs = delays;
                target.TotalDurationMs = Math.Max(60, totalMs);
                return true;
            }
        }

        private static void NotifyUpdated()
        {
            Action handler = MediaUpdated;
            if (handler != null) handler();
        }
    }

    // =========================================================================
    // BUILT-IN OFFLINE ANIMATED MASCOT STICKER ENGINE ("LINH THÚ" TAB)
    // =========================================================================
    internal enum StickerMood
    {
        Roar, Laugh, Love, Cool, Challenge, Sleep, Cry, Rich, WukongBonk, PhoenixShine, PikaShock, GoatCharge
    }

    internal sealed class DragonStickerDef
    {
        public readonly string Id, Title, Badge;
        public readonly StickerMood Mood;
        public readonly MascotKind Mascot;
        public readonly int Star;
        public readonly Color Accent;

        public DragonStickerDef(string id, string title, string badge, StickerMood mood, MascotKind mascot, int star, Color accent)
        {
            Id = id; Title = title; Badge = badge; Mood = mood; Mascot = mascot; Star = star; Accent = accent;
        }
    }

    internal static class DragonStickerBook
    {
        public const int FrameCount = 16;
        private const string WireTag = "#tl:";

        public static readonly DragonStickerDef[] All = new DragonStickerDef[]
        {
            new DragonStickerDef("roar",     "Rồng Phun Lửa",      "CHÁY QUÁ!",  StickerMood.Roar,         MascotKind.Dragon,  4, Color.FromArgb(255, 112, 42)),
            new DragonStickerDef("lol",      "Rồng Cười Xỉu",      "HAHA!",      StickerMood.Laugh,        MascotKind.Dragon,  2, Color.FromArgb(255, 214, 72)),
            new DragonStickerDef("love",     "Rồng Thả Tim",       "YÊU LUÔN!",  StickerMood.Love,         MascotKind.Dragon,  1, Color.FromArgb(255, 98, 152)),
            new DragonStickerDef("cool",     "Đế Long Ngầu Lòi",   "ĐỈNH!",      StickerMood.Cool,         MascotKind.Dragon,  5, Color.FromArgb(110, 232, 255)),
            new DragonStickerDef("pk",       "Rồng Khiêu Chiến",   "SOLO PK!",   StickerMood.Challenge,    MascotKind.Dragon,  5, Color.FromArgb(255, 76, 86)),
            new DragonStickerDef("sleep",    "Rồng Ngủ Khò",       "NGỦ THÔI",   StickerMood.Sleep,        MascotKind.Dragon,  1, Color.FromArgb(156, 184, 255)),
            new DragonStickerDef("cry",      "Rồng Khóc Ròng",     "HU HU...",   StickerMood.Cry,          MascotKind.Dragon,  1, Color.FromArgb(92, 194, 255)),
            new DragonStickerDef("vip",      "Hoàng Long Tặng Lộc","ĐẠI GIA!",   StickerMood.Rich,         MascotKind.Dragon,  4, Color.FromArgb(98, 245, 190)),
            new DragonStickerDef("wk_bonk",  "Đại Thánh Gõ Gậy",   "ĂN GẬY!",    StickerMood.WukongBonk,   MascotKind.Wukong,  5, Color.FromArgb(255, 196, 72)),
            new DragonStickerDef("phx_gg",   "Phượng Hoàng Rực Rỡ","TUYỆT VỜI!", StickerMood.PhoenixShine, MascotKind.Phoenix, 5, Color.FromArgb(255, 148, 68)),
            new DragonStickerDef("pika_wow", "Pikachu Phóng Điện", "BẤT NGỜ!",   StickerMood.PikaShock,    MascotKind.Pikachu, 4, Color.FromArgb(255, 232, 76)),
            new DragonStickerDef("goat_go",  "Xích Dương Húc Bay", "LÊN LUÔN!",  StickerMood.GoatCharge,   MascotKind.Goat,    5, Color.FromArgb(255, 118, 84))
        };

        private static readonly Dictionary<string, Bitmap[]> _cache = new Dictionary<string, Bitmap[]>();

        public static int CurrentTick { get { return (int)((Environment.TickCount & 0x7FFFFFFF) / 55); } }

        public static DragonStickerDef Find(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            for (int i = 0; i < All.Length; i++)
                if (string.Equals(All[i].Id, id, StringComparison.OrdinalIgnoreCase)) return All[i];
            return null;
        }

        public static string EncodeWire(DragonStickerDef def)
        {
            return "[Sticker: " + def.Title + "] " + WireTag + def.Id;
        }

        public static bool TryParse(string text, out DragonStickerDef def)
        {
            def = null;
            if (string.IsNullOrEmpty(text)) return false;
            string trimmed = text.Trim();
            def = Find(trimmed);
            if (def != null) return true;
            int idx = trimmed.IndexOf(WireTag, StringComparison.Ordinal);
            if (idx < 0) return false;
            string id = trimmed.Substring(idx + WireTag.Length).Trim();
            int sp = id.IndexOfAny(new char[] { ' ', '\n', '\r', '\t', ']' });
            if (sp > 0) id = id.Substring(0, sp);
            def = Find(id);
            return def != null;
        }

        public static string PreviewLabel(string rawText)
        {
            DragonStickerDef def;
            if (TryParse(rawText, out def)) return "[Sticker: " + def.Title + "]";
            return rawText;
        }

        public static void DrawAnimated(Graphics g, DragonAssetBundle assets, DragonStickerDef def, Rectangle rc, int tick)
        {
            if (def == null || assets == null || rc.Width < 16 || rc.Height < 16) return;
            int size = Math.Max(64, Math.Min(128, ((Math.Max(rc.Width, rc.Height) + 15) / 16) * 16));
            string key = def.Id + "|" + size;
            Bitmap[] frames;
            lock (_cache)
            {
                if (!_cache.TryGetValue(key, out frames))
                {
                    if (_cache.Count > 24)
                    {
                        foreach (Bitmap[] arr in _cache.Values)
                            for (int i = 0; i < arr.Length; i++) if (arr[i] != null) arr[i].Dispose();
                        _cache.Clear();
                    }
                    frames = BuildFrames(assets, def, size);
                    _cache[key] = frames;
                }
            }
            Bitmap frame = frames[((tick % FrameCount) + FrameCount) % FrameCount];
            InterpolationMode prev = g.InterpolationMode;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.DrawImage(frame, rc);
            g.InterpolationMode = prev;
        }

        private static Bitmap GetBaseArt(DragonAssetBundle assets, DragonStickerDef def)
        {
            if (def.Mascot == MascotKind.Dragon)
            {
                if (def.Mood == StickerMood.Sleep) return assets.Palettes[0].HeadSleep;
                if (def.Mood == StickerMood.Roar || def.Mood == StickerMood.Laugh || def.Mood == StickerMood.Challenge)
                    return assets.Palettes[def.Star >= 4 ? 2 : 1].HeadRoar;
                return assets.Palettes[def.Star >= 4 ? 2 : (def.Mood == StickerMood.Cry ? 6 : 1)].HeadAwake;
            }
            if (def.Mascot == MascotKind.Phoenix) return assets.GetPhoenixPortrait(def.Star, 0);
            if (def.Mascot == MascotKind.Wukong) return assets.GetWukongPortrait(def.Star);
            if (def.Mascot == MascotKind.Pikachu) return assets.GetPikachuPortrait(def.Star);
            return assets.GetGoatPortrait(def.Star, 0);
        }

        private static Bitmap[] BuildFrames(DragonAssetBundle assets, DragonStickerDef def, int size)
        {
            Bitmap art = GetBaseArt(assets, def);
            Bitmap[] frames = new Bitmap[FrameCount];
            for (int f = 0; f < FrameCount; f++)
            {
                float t = f / (float)FrameCount, ang = (float)(t * Math.PI * 2.0);
                Bitmap bmp = new Bitmap(size, size, PixelFormat.Format32bppPArgb);
                using (Graphics g = Graphics.FromImage(bmp))
                {
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                    RenderStickerFrame(g, art, def, size, t, ang);
                }
                frames[f] = bmp;
            }
            return frames;
        }

        private static void RenderStickerFrame(Graphics g, Bitmap art, DragonStickerDef def, int s, float t, float ang)
        {
            float cx = s * 0.5f, cy = s * 0.45f;
            float pulse = (float)Math.Sin(ang), pulse2 = (float)Math.Sin(ang * 2f);
            float auraR = s * (0.39f + 0.03f * pulse);
            using (GraphicsPath gp = new GraphicsPath())
            {
                gp.AddEllipse(cx - auraR, cy - auraR, auraR * 2f, auraR * 2f);
                using (PathGradientBrush pgb = new PathGradientBrush(gp))
                {
                    pgb.CenterColor = Color.FromArgb(105, def.Accent);
                    pgb.SurroundColors = new Color[] { Color.FromArgb(0, def.Accent) };
                    g.FillPath(pgb, gp);
                }
            }

            float dx = 0f, dy = pulse * s * 0.03f, rot = 0f, sx = 1.02f, sy = 1.02f;
            if (def.Mood == StickerMood.Laugh) { dy = -Math.Abs(pulse2) * s * 0.07f; rot = pulse2 * 9f; }
            else if (def.Mood == StickerMood.Roar) { dx = -s * 0.05f; rot = -6f + pulse * 4f; }
            else if (def.Mood == StickerMood.Cry) { dx = (float)Math.Sin(ang * 4f) * s * 0.02f; }

            if (art != null)
            {
                GraphicsState st = g.Save();
                g.TranslateTransform(cx + dx, cy + dy);
                g.RotateTransform(rot);
                g.ScaleTransform(sx, sy);
                float box = s * 0.74f, aspect = art.Width / (float)Math.Max(1, art.Height);
                float w = aspect >= 1f ? box : box * aspect, h = aspect >= 1f ? box / aspect : box;
                g.DrawImage(art, -w * 0.5f, -h * 0.5f, w, h);
                g.Restore(st);
            }

            if (def.Mood == StickerMood.Roar)
            {
                for (int i = 0; i < 4; i++)
                {
                    float p = (t * 2f + i * 0.25f) % 1f, fr = s * (0.07f + p * 0.08f) * (1f - p * 0.4f);
                    int fa = (int)(230 * (1f - p * 0.75f));
                    using (SolidBrush b1 = new SolidBrush(Color.FromArgb(fa, 255, 86, 22)))
                    using (SolidBrush b2 = new SolidBrush(Color.FromArgb(fa, 255, 232, 96)))
                    {
                        float fx = cx + s * (0.12f + p * 0.28f), fy = cy + s * (0.04f - p * 0.11f);
                        g.FillEllipse(b1, fx - fr, fy - fr * 0.8f, fr * 2f, fr * 1.6f);
                        g.FillEllipse(b2, fx - fr * 0.5f, fy - fr * 0.4f, fr, fr * 0.8f);
                    }
                }
            }
            else if (def.Mood == StickerMood.Love)
            {
                for (int i = 0; i < 3; i++)
                {
                    float p = (t + i / 3f) % 1f;
                    int ha = (int)(245 * Math.Sin(p * Math.PI));
                    DrawHeart(g, cx + (i - 1) * s * 0.24f, cy + s * 0.14f - p * s * 0.42f, s * 0.09f, Color.FromArgb(Math.Max(0, Math.Min(255, ha)), 255, 74, 132));
                }
            }

            float badgeH = Math.Max(15f, s * 0.185f);
            RectangleF badgeRc = new RectangleF(s * 0.06f, s - badgeH - s * 0.03f, s * 0.88f, badgeH);
            using (GraphicsPath bp = UiDraw.RoundRect(badgeRc.X, badgeRc.Y, badgeRc.Width, badgeRc.Height, badgeH * 0.48f))
            using (SolidBrush bb = new SolidBrush(Color.FromArgb(238, 22, 17, 38)))
            using (Pen bPen = new Pen(Color.FromArgb(230, def.Accent), Math.Max(1.2f, s * 0.016f)))
            using (Font bf = new Font("Segoe UI", Math.Max(8f, badgeH * 0.58f), FontStyle.Bold, GraphicsUnit.Pixel))
            using (SolidBrush bTxt = new SolidBrush(Color.FromArgb(255, 250, 240)))
            using (StringFormat sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center, FormatFlags = StringFormatFlags.NoWrap })
            {
                g.FillPath(bb, bp);
                g.DrawPath(bPen, bp);
                g.DrawString(def.Badge, bf, bTxt, badgeRc, sf);
            }
        }

        internal static void DrawHeart(Graphics g, float cx, float cy, float r, Color col)
        {
            if (r <= 1f || col.A < 8) return;
            using (GraphicsPath p = new GraphicsPath())
            using (SolidBrush b = new SolidBrush(col))
            {
                p.AddBezier(cx, cy + r * 0.85f, cx - r * 1.35f, cy + r * 0.05f, cx - r * 0.75f, cy - r * 0.95f, cx, cy - r * 0.30f);
                p.AddBezier(cx, cy - r * 0.30f, cx + r * 0.75f, cy - r * 0.95f, cx + r * 1.35f, cy + r * 0.05f, cx, cy + r * 0.85f);
                g.FillPath(b, p);
            }
        }
    }

    // =========================================================================
    // TIKTOK-STYLE GIPHY GIF, TRANSPARENT STICKER & 3D COLOR EMOJI POPOVER
    // =========================================================================
    internal sealed class StickerPickerPopup : Form
    {
        private static readonly string[] MainTabTitles = new string[] { "GIF Hot", "Sticker", "3D Emoji", "Linh thú" };
        private static readonly UiGlyph[] MainTabGlyphs = new UiGlyph[] { UiGlyph.GifBadge, UiGlyph.Spark, UiGlyph.Sticker, UiGlyph.Dragon };

        private sealed class GifGridView : DarkScroll
        {
            public DragonAssetBundle Assets;
            public List<OnlineGifItem> Items = new List<OnlineGifItem>();
            public bool Loading;
            public int TabMode; // 0 = GIFs (3 cols), 1 = Stickers (4 cols), 2 = 3D Emojis (4 cols), 3 = Mascots (3 cols)
            public event Action<OnlineGifItem> ItemClicked;

            private int Cols { get { return (TabMode == 1 || TabMode == 2) ? 4 : 3; } }
            private int CellW { get { return Math.Max(56, (Width - UiKit.U(22) - UiKit.U(6) * (Cols - 1)) / Cols); } }
            private int CellH { get { return (TabMode == 1 || TabMode == 2) ? CellW : UiKit.U(90); } }

            public GifGridView()
            {
                BackColor = Color.FromArgb(13, 16, 30);
            }

            public void SetItems(List<OnlineGifItem> items, bool loading, int tabMode)
            {
                TabMode = tabMode;
                Items = items ?? new List<OnlineGifItem>();
                Loading = loading;
                int cols = Cols;
                int rows = (Items.Count + cols - 1) / cols;
                ContentHeight = UiKit.U(10) + rows * (CellH + UiKit.U(6));
                Scroll = 0;
                Invalidate();
            }

            private Rectangle CellAt(int i, int top)
            {
                int cols = Cols, cw = CellW, ch = CellH, gap = UiKit.U(6), pad = UiKit.U(8);
                return new Rectangle(pad + (i % cols) * (cw + gap), top + UiKit.U(6) + (i / cols) * (ch + gap), cw, ch);
            }

            private int HitIndex(Point pt)
            {
                for (int i = 0; i < Items.Count; i++)
                    if (CellAt(i, -Scroll).Contains(pt)) return i;
                return -1;
            }

            protected override void OnMouseMove(MouseEventArgs e)
            {
                base.OnMouseMove(e);
                Cursor = HitIndex(e.Location) >= 0 ? Cursors.Hand : Cursors.Default;
            }

            protected override void OnPressed(MouseEventArgs e)
            {
                if (e.Button != MouseButtons.Left) return;
                int idx = HitIndex(e.Location);
                if (idx >= 0 && idx < Items.Count && ItemClicked != null) ItemClicked(Items[idx]);
            }

            protected override void PaintContent(Graphics g, int top)
            {
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                int nowMs = OnlineGifService.NowTickMs;
                int tick = DragonStickerBook.CurrentTick;

                if (Loading && Items.Count == 0)
                {
                    TextRenderer.DrawText(g, "Đang tải kho GIF & Sticker TikTok...", UiKit.Text(13f, true),
                        new Rectangle(0, UiKit.U(70), Width, UiKit.U(40)), UiKit.Cyan,
                        TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
                    return;
                }
                if (Items.Count == 0)
                {
                    TextRenderer.DrawText(g, "Không tìm thấy kết quả. Hãy thử từ khóa khác!", UiKit.Text(12.5f),
                        new Rectangle(UiKit.U(16), UiKit.U(70), Width - UiKit.U(32), UiKit.U(50)), UiKit.Quiet,
                        TextFormatFlags.HorizontalCenter | TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
                    return;
                }

                for (int i = 0; i < Items.Count; i++)
                {
                    Rectangle cell = CellAt(i, top);
                    if (cell.Y > Height) break;
                    if (cell.Bottom < 0) continue;

                    OnlineGifItem item = Items[i];
                    bool hot = cell.Contains(Mouse);

                    // Stickers & 3D Emojis float cleanly on subtle glass tiles; GIFs fill edge-to-edge!
                    Color tileBg = item.IsSticker
                        ? (hot ? Color.FromArgb(40, 48, 84) : Color.FromArgb(20, 24, 44))
                        : (hot ? UiKit.CardHot : UiKit.Surface);
                    UiKit.FillRound(g, cell, UiKit.U(9), tileBg);

                    if (item.Local != null)
                    {
                        int pad = hot ? UiKit.U(2) : UiKit.U(4);
                        int side = Math.Min(cell.Width, cell.Height) - pad * 2;
                        Rectangle sq = new Rectangle(cell.X + (cell.Width - side) / 2, cell.Y + (cell.Height - side) / 2, side, side);
                        DragonStickerBook.DrawAnimated(g, Assets, item.Local, sq, tick + i * 2);
                    }
                    else
                    {
                        AnimatedGifReel reel = OnlineGifService.GetOrLoadReel(item.PreviewUrl ?? item.GifUrl, 114);
                        Bitmap frame = reel != null ? reel.FrameAt(nowMs) : null;
                        if (frame != null)
                        {
                            GraphicsState st = g.Save();
                            using (GraphicsPath clip = UiDraw.RoundRect(cell.X + 1, cell.Y + 1, cell.Width - 2, cell.Height - 2, UiKit.U(8.5f)))
                            {
                                g.SetClip(clip);
                                float pad = item.IsSticker ? (hot ? 4f : 8f) : 2f;
                                float scale = item.IsSticker
                                    ? Math.Min((cell.Width - pad * 2f) / frame.Width, (cell.Height - pad * 2f) / frame.Height)
                                    : Math.Max((cell.Width - 2f) / frame.Width, (cell.Height - 2f) / frame.Height);
                                float dw = frame.Width * scale, dh = frame.Height * scale;
                                g.DrawImage(frame, cell.X + (cell.Width - dw) * 0.5f, cell.Y + (cell.Height - dh) * 0.5f, dw, dh);
                            }
                            g.Restore(st);
                        }
                        else
                        {
                            int pulseA = 32 + (int)(24 * Math.Sin(nowMs * 0.008 + i));
                            UiKit.FillRound(g, new Rectangle(cell.X + 3, cell.Y + 3, cell.Width - 6, cell.Height - 6), UiKit.U(7), Color.FromArgb(pulseA, 86, 198, 255));
                            TextRenderer.DrawText(g, reel != null && reel.Failed ? "GIF" : "•••", UiKit.Text(10.5f, true), cell, UiKit.Quiet,
                                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
                        }
                    }

                    Color rim = hot ? UiKit.Cyan : Color.FromArgb(item.IsSticker ? 44 : 68, 76, 90, 142);
                    UiKit.StrokeRound(g, cell, UiKit.U(9), rim, hot ? 1.6f : 1f);
                }
            }
        }

        private readonly CueTextBox _searchBox;
        private readonly Button _btnSearch;
        private readonly GifGridView _grid;
        private readonly Timer _animTimer;
        private int _activeTab = 0;     // 0 = GIF Hot, 1 = Sticker, 2 = 3D Emoji, 3 = Linh thú
        private int _activeChip = 0;    // Index in OnlineGifService.FilterChips
        private int _hoverTab = -1;
        private int _hoverChip = -1;
        private int _hoverEmoji = -1;
        private int _querySerial = 0;

        public event Action<OnlineGifItem> GifSelected;
        public event Action<DragonStickerDef> StickerSelected;
        public event Action<string> EmojiSelected;

        public StickerPickerPopup(DragonAssetBundle assets)
        {
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            TopMost = true;
            KeyPreview = true;
            DoubleBuffered = true;
            BackColor = UiKit.Back;
            Size = new Size(UiKit.U(416), UiKit.U(468));
            UiKit.ApplyRoundedWindow(this, 12);

            OnlineGifService.WarmQuickEmojiIcons();

            _searchBox = new CueTextBox
            {
                Cue = "Tìm GIF & Sticker TikTok (mèo, haha, nhảy, tim...)",
                MaxLength = 80,
                BorderStyle = BorderStyle.None,
                BackColor = Color.FromArgb(20, 25, 46),
                ForeColor = UiKit.White,
                Font = UiKit.Text(13f),
                Bounds = UiKit.R(22, 74, 304, 20)
            };
            _searchBox.KeyDown += delegate(object s, KeyEventArgs e)
            {
                if (e.KeyCode != Keys.Enter) return;
                e.SuppressKeyPress = e.Handled = true;
                RunSearch();
            };
            Controls.Add(_searchBox);

            _btnSearch = UiKit.Button("Tìm", UiKit.Main);
            _btnSearch.Bounds = UiKit.R(338, 69, 66, 30);
            _btnSearch.Click += delegate { RunSearch(); };
            Controls.Add(_btnSearch);

            _grid = new GifGridView { Assets = assets };
            Controls.Add(_grid);
            _grid.ItemClicked += delegate(OnlineGifItem item)
            {
                Hide();
                if (item.Local != null)
                {
                    if (StickerSelected != null) StickerSelected(item.Local);
                }
                else if (GifSelected != null)
                {
                    GifSelected(item);
                }
            };

            UpdateGridBounds();

            _animTimer = new Timer { Interval = 55 };
            _animTimer.Tick += delegate { if (Visible) _grid.Invalidate(); };
            VisibleChanged += delegate
            {
                _animTimer.Enabled = Visible;
                if (Visible && _grid.Items.Count == 0) LoadCurrentSelection();
            };
            OnlineGifService.MediaUpdated += OnMediaUpdated;
            Deactivate += delegate { Hide(); };
        }

        private bool ShowChipsRow { get { return _activeTab == 0 || _activeTab == 1; } }

        private void UpdateGridBounds()
        {
            int gridTop = ShowChipsRow ? UiKit.U(194) : UiKit.U(140);
            _grid.Bounds = new Rectangle(UiKit.U(6), gridTop, Width - UiKit.U(12), Height - gridTop - UiKit.U(6));
        }

        private void OnMediaUpdated()
        {
            if (IsDisposed || !Visible) return;
            if (InvokeRequired)
            {
                try { BeginInvoke(new Action(delegate { if (!IsDisposed && Visible) { Invalidate(); _grid.Invalidate(); } })); } catch { }
                return;
            }
            Invalidate();
            _grid.Invalidate();
        }

        // Opens aligned cleanly above the right side of the chat composer bar (just like TikTok Web / Messenger!).
        public void ShowAbove(Control anchor, int initialTab = -1)
        {
            if (anchor == null) return;
            if (initialTab >= 0 && initialTab <= 3 && (_activeTab != initialTab || _grid.Items.Count == 0))
            {
                _activeTab = initialTab;
                _activeChip = 0;
                _searchBox.Text = "";
                UpdateGridBounds();
                LoadCurrentSelection();
            }
            Point screen = anchor.PointToScreen(Point.Empty);
            Rectangle wa = Screen.FromControl(anchor).WorkingArea;
            // Align right edge of popup near the right-side icon cluster!
            int x = Math.Max(wa.Left + 8, Math.Min(wa.Right - Width - 8, screen.X + anchor.Width - Width + UiKit.U(44)));
            int y = screen.Y - Height - UiKit.U(8);
            if (y < wa.Top + 8) y = screen.Y + anchor.Height + UiKit.U(8);
            Location = new Point(x, y);
            Show();
            Activate();
            _searchBox.Focus();
        }

        private void RunSearch()
        {
            string q = _searchBox.Text.Trim();
            if (q.Length == 0)
            {
                _activeChip = 0;
                LoadCurrentSelection();
                return;
            }
            if (_activeTab == 3) _activeTab = 0;
            _activeChip = -1;
            UpdateGridBounds();
            Invalidate();
            FetchForCurrentTab(q);
        }

        private void LoadCurrentSelection()
        {
            UpdateGridBounds();
            Invalidate();
            string q = "";
            if (ShowChipsRow && _activeChip >= 0 && _activeChip < OnlineGifService.FilterChips.Length)
                q = OnlineGifService.FilterChips[_activeChip].Query;
            FetchForCurrentTab(q);
        }

        private void FetchForCurrentTab(string query)
        {
            int serial = ++_querySerial;
            int tab = _activeTab;
            _grid.SetItems(new List<OnlineGifItem>(), true, tab);
            OnlineGifService.QueryTabAsync(tab, query, delegate(List<OnlineGifItem> res)
            {
                if (IsDisposed) return;
                try
                {
                    BeginInvoke(new Action(delegate
                    {
                        if (!IsDisposed && serial == _querySerial) _grid.SetItems(res, false, tab);
                    }));
                }
                catch { }
            });
        }

        private Rectangle TabRect(int idx)
        {
            int pad = UiKit.U(10), gap = UiKit.U(5);
            int w = (Width - pad * 2 - gap * (MainTabTitles.Length - 1)) / MainTabTitles.Length;
            return new Rectangle(pad + idx * (w + gap), UiKit.U(34), w, UiKit.U(28));
        }

        private Rectangle EmojiRect(int idx)
        {
            int count = 10;
            int pad = UiKit.U(10), gap = UiKit.U(4);
            int w = (Width - pad * 2 - gap * (count - 1)) / count;
            return new Rectangle(pad + idx * (w + gap), UiKit.U(106), w, UiKit.U(28));
        }

        private Rectangle ChipRect(int idx)
        {
            int row = idx / 4, col = idx % 4;
            int pad = UiKit.U(10), gap = UiKit.U(5);
            int w = (Width - pad * 2 - gap * 3) / 4;
            return new Rectangle(pad + col * (w + gap), UiKit.U(139) + row * UiKit.U(25), w, UiKit.U(22));
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            int ht = -1, he = -1, hc = -1;
            for (int i = 0; i < MainTabTitles.Length; i++) if (TabRect(i).Contains(e.Location)) { ht = i; break; }
            if (ht < 0)
            {
                for (int i = 0; i < 10; i++) if (EmojiRect(i).Contains(e.Location)) { he = i; break; }
            }
            if (ht < 0 && he < 0 && ShowChipsRow)
            {
                for (int i = 0; i < OnlineGifService.FilterChips.Length; i++) if (ChipRect(i).Contains(e.Location)) { hc = i; break; }
            }
            Cursor = (ht >= 0 || he >= 0 || hc >= 0) ? Cursors.Hand : Cursors.Default;
            if (ht != _hoverTab || he != _hoverEmoji || hc != _hoverChip)
            {
                _hoverTab = ht;
                _hoverEmoji = he;
                _hoverChip = hc;
                Invalidate();
            }
        }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            base.OnMouseClick(e);
            if (e.Button != MouseButtons.Left) return;

            for (int i = 0; i < MainTabTitles.Length; i++)
            {
                if (TabRect(i).Contains(e.Location))
                {
                    if (_activeTab != i)
                    {
                        _activeTab = i;
                        _activeChip = 0;
                        _searchBox.Text = "";
                        LoadCurrentSelection();
                    }
                    return;
                }
            }
            for (int i = 0; i < 10; i++)
            {
                if (EmojiRect(i).Contains(e.Location))
                {
                    string em = OnlineGifService.Noto3DEmojis[i].CharText;
                    Hide();
                    if (EmojiSelected != null) EmojiSelected(em);
                    return;
                }
            }
            if (ShowChipsRow)
            {
                for (int i = 0; i < OnlineGifService.FilterChips.Length; i++)
                {
                    if (ChipRect(i).Contains(e.Location))
                    {
                        _activeChip = i;
                        _searchBox.Text = "";
                        LoadCurrentSelection();
                        return;
                    }
                }
            }
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == Keys.Escape) { Hide(); return true; }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;

            UiKit.PaintWindowBackdrop(g, this, UiKit.Cyan);
            UiKit.PaintHeaderBar(g, new Rectangle(0, 0, Width, UiKit.U(30)), UiKit.Cyan);
            UiKit.DrawGlyph(g, UiGlyph.TikTok, UiKit.U(18), UiKit.U(15), UiKit.U(7.5f), Color.White);
            TextRenderer.DrawText(g, "GIPHY • Kho GIF, Sticker & 3D Emoji Chuẩn TikTok", UiKit.Text(12f, true),
                new Rectangle(UiKit.U(32), 0, Width - UiKit.U(44), UiKit.U(30)), UiKit.White,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);

            // 1. Top 4 Main Mode Tabs (GIF Hot | Sticker | 3D Emoji | Linh thú)
            for (int i = 0; i < MainTabTitles.Length; i++)
            {
                Rectangle tr = TabRect(i);
                bool active = i == _activeTab, hot = i == _hoverTab;
                if (active)
                {
                    using (GraphicsPath gp = UiDraw.RoundRect(tr.X, tr.Y, tr.Width, tr.Height, UiKit.U(8)))
                    using (LinearGradientBrush br = new LinearGradientBrush(tr, Color.FromArgb(32, 148, 214), Color.FromArgb(98, 52, 196), LinearGradientMode.Horizontal))
                        g.FillPath(br, gp);
                    UiKit.StrokeRound(g, tr, UiKit.U(8), UiKit.Cyan, 1.35f);
                }
                else
                {
                    UiKit.FillRound(g, tr, UiKit.U(8), hot ? UiKit.CardHot : UiKit.Surface);
                    UiKit.StrokeRound(g, tr, UiKit.U(8), hot ? Color.FromArgb(120, UiKit.Cyan) : UiKit.Line, 1f);
                }
                Color fg = active ? Color.White : (hot ? UiKit.White : UiKit.Quiet);
                Color ic = active ? UiKit.Gold : (i == 0 ? UiKit.Cyan : UiKit.GoldSoft);
                UiKit.DrawGlyph(g, MainTabGlyphs[i], tr.X + UiKit.U(14), tr.Y + tr.Height * 0.5f, UiKit.U(6.4f), ic);
                TextRenderer.DrawText(g, MainTabTitles[i], UiKit.Text(11.5f, true),
                    new Rectangle(tr.X + UiKit.U(27), tr.Y, tr.Width - UiKit.U(29), tr.Height), fg,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
            }

            // 2. Rounded Glass Search Capsule
            Rectangle searchPill = UiKit.R(10, 69, 322, 30);
            UiKit.FillRound(g, searchPill, UiKit.U(10), _searchBox.BackColor);
            UiKit.StrokeRound(g, searchPill, UiKit.U(10), _searchBox.Focused ? UiKit.Cyan : UiKit.Line, _searchBox.Focused ? 1.5f : 1f);

            // 3. Full-Color 3D Quick Emoji Strip (ZERO monochrome Win32 GDI outline emojis!)
            for (int i = 0; i < 10; i++)
            {
                Rectangle er = EmojiRect(i);
                bool hot = i == _hoverEmoji;
                UiKit.FillRound(g, er, UiKit.U(7), hot ? UiKit.CardHot : UiKit.Surface);
                if (hot) UiKit.StrokeRound(g, er, UiKit.U(7), UiKit.Gold, 1.2f);

                OnlineGifService.NotoEmojiDef ed = OnlineGifService.Noto3DEmojis[i];
                Bitmap iconBmp = OnlineGifService.GetColorEmojiIcon(ed);
                int pad = hot ? UiKit.U(2) : UiKit.U(4);
                int sz = Math.Min(er.Width, er.Height) - pad * 2;
                Rectangle irc = new Rectangle(er.X + (er.Width - sz) / 2, er.Y + (er.Height - sz) / 2, sz, sz);
                if (iconBmp != null)
                {
                    g.DrawImage(iconBmp, irc);
                }
                else
                {
                    DrawGlossyFallbackOrb(g, irc, ed.FallbackColor, i);
                }
            }

            // 4. Clean Sub-Category Filter Chips (when on GIF Hot or Sticker tab)
            if (ShowChipsRow)
            {
                for (int i = 0; i < OnlineGifService.FilterChips.Length; i++)
                {
                    Rectangle cr = ChipRect(i);
                    bool active = i == _activeChip, hot = i == _hoverChip;
                    Color bg = active ? UiKit.Main : (hot ? UiKit.CardHot : UiKit.Surface);
                    UiKit.FillRound(g, cr, cr.Height / 2f, bg);
                    UiKit.StrokeRound(g, cr, cr.Height / 2f, active ? UiKit.Gold : Color.FromArgb(68, 78, 124), active ? 1.3f : 1f);
                    TextRenderer.DrawText(g, OnlineGifService.FilterChips[i].Label, UiKit.Text(11f, active), cr,
                        active ? Color.White : UiKit.White,
                        TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
                }
            }

            UiKit.PaintWindowFrame(g, this, UiKit.Cyan, 12);
        }

        private static void DrawGlossyFallbackOrb(Graphics g, Rectangle rc, Color col, int idx)
        {
            if (idx == 1)
            {
                DragonStickerBook.DrawHeart(g, rc.X + rc.Width * 0.5f, rc.Y + rc.Height * 0.52f, rc.Width * 0.42f, col);
                return;
            }
            using (LinearGradientBrush br = new LinearGradientBrush(rc, ControlPaint.Light(col, 0.35f), col, LinearGradientMode.Vertical))
                g.FillEllipse(br, rc);
            using (SolidBrush eye = new SolidBrush(Color.FromArgb(210, 42, 24, 12)))
            {
                float ex = rc.Width * 0.16f, ey = rc.Height * 0.16f;
                g.FillEllipse(eye, rc.X + rc.Width * 0.28f, rc.Y + rc.Height * 0.34f, ex, ey);
                g.FillEllipse(eye, rc.X + rc.Width * 0.56f, rc.Y + rc.Height * 0.34f, ex, ey);
            }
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
    }

    // =========================================================================
    // TIKTOK-STYLE GLASS PILL CHAT COMPOSER WITH RIGHT-ALIGNED ACTION ICONS
    // [ Nhắn tin...                                  (😊)  (GIF)  (🖼️) ] [ ➤ ]
    // =========================================================================
    internal sealed class ChatComposerBar : Control
    {
        private readonly CueTextBox _box;
        private int _hoverIcon = -1;    // 0 = Sticker/Emoji, 1 = GIF, 2 = Image, 3 = Send
        private int _pressIcon = -1;
        private bool _canWrite = true;

        public event Action SendClicked;
        public event Action<int> OpenMediaTabClicked;   // 0 = GIF Hot, 1 = Sticker
        public event Action PickImageClicked;

        public ChatComposerBar(string cue, int maxLength, bool multiline)
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            BackColor = UiKit.Panel;

            _box = new CueTextBox
            {
                Cue = cue,
                AccessibleName = cue,
                MaxLength = maxLength,
                Multiline = multiline,
                BorderStyle = BorderStyle.None,
                BackColor = Color.FromArgb(18, 22, 40),
                ForeColor = UiKit.White,
                Font = UiKit.Text(13.5f)
            };
            _box.KeyDown += delegate(object s, KeyEventArgs e)
            {
                if (e.KeyCode != Keys.Enter || (multiline && e.Shift)) return;
                e.SuppressKeyPress = e.Handled = true;
                if (_canWrite && SendClicked != null) SendClicked();
            };
            _box.GotFocus += delegate { Invalidate(); };
            _box.LostFocus += delegate { Invalidate(); };
            Controls.Add(_box);
        }

        public CueTextBox InnerBox { get { return _box; } }

        public string InputText
        {
            get { return _box.Text; }
            set { _box.Text = value ?? ""; }
        }

        public string Cue
        {
            get { return _box.Cue; }
            set { _box.Cue = value ?? ""; _box.Invalidate(); }
        }

        public bool CanWrite
        {
            get { return _canWrite; }
            set
            {
                _canWrite = value;
                _box.ReadOnly = !value;
                Invalidate();
            }
        }

        public void FocusInput()
        {
            if (_box.Visible && _canWrite) _box.Focus();
        }

        public void InsertAtCaret(string s)
        {
            if (string.IsNullOrEmpty(s) || !_canWrite) return;
            int at = Math.Max(0, Math.Min(_box.TextLength, _box.SelectionStart));
            string next = _box.Text.Substring(0, at) + s + _box.Text.Substring(at + _box.SelectionLength);
            if (next.Length <= _box.MaxLength)
            {
                _box.Text = next;
                _box.SelectionStart = at + s.Length;
            }
            _box.Focus();
        }

        private bool CompactSend { get { return Width < UiKit.U(420); } }

        private Rectangle SendRect
        {
            get
            {
                int sw = CompactSend ? UiKit.U(42) : UiKit.U(74);
                return new Rectangle(Width - sw - 1, 1, sw, Height - 2);
            }
        }

        private Rectangle PillRect
        {
            get { return new Rectangle(1, 1, Math.Max(80, SendRect.Left - UiKit.U(7)), Height - 2); }
        }

        // Right-side TikTok icon cluster inside the input pill: [😊 Sticker] [GIF] [🖼️ Ảnh]
        private Rectangle IconRect(int idx)
        {
            Rectangle pill = PillRect;
            int cy = pill.Y + pill.Height / 2;
            int ih = Math.Min(pill.Height - UiKit.U(6), UiKit.U(28));
            int imgW = UiKit.U(30), gifW = UiKit.U(38), stkW = UiKit.U(30), gap = UiKit.U(3);
            int rightEdge = pill.Right - UiKit.U(6);
            Rectangle rImg = new Rectangle(rightEdge - imgW, cy - ih / 2, imgW, ih);
            Rectangle rGif = new Rectangle(rImg.Left - gap - gifW, cy - ih / 2, gifW, ih);
            Rectangle rStk = new Rectangle(rGif.Left - gap - stkW, cy - ih / 2, stkW, ih);
            return idx == 0 ? rStk : (idx == 1 ? rGif : rImg);
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            LayoutBox();
        }

        private void LayoutBox()
        {
            if (Width <= 40 || Height <= 16) return;
            Rectangle pill = PillRect;
            Rectangle firstIcon = IconRect(0);
            int padLeft = UiKit.U(14);
            int boxW = Math.Max(40, firstIcon.Left - pill.X - padLeft - UiKit.U(6));
            int boxH = _box.Multiline ? Math.Max(_box.Font.Height + 2, pill.Height - UiKit.U(12)) : _box.Font.Height + 2;
            int boxY = pill.Y + (pill.Height - boxH) / 2;
            _box.Bounds = new Rectangle(pill.X + padLeft, boxY, boxW, boxH);
        }

        private int HitButton(Point pt)
        {
            if (!_canWrite) return -1;
            for (int i = 0; i < 3; i++) if (IconRect(i).Contains(pt)) return i;
            if (SendRect.Contains(pt)) return 3;
            return -1;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            int h = HitButton(e.Location);
            Cursor = h >= 0 ? Cursors.Hand : (PillRect.Contains(e.Location) ? Cursors.IBeam : Cursors.Default);
            if (h != _hoverIcon) { _hoverIcon = h; Invalidate(); }
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            _hoverIcon = -1;
            _pressIcon = -1;
            Invalidate();
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;
            _pressIcon = HitButton(e.Location);
            if (_pressIcon < 0 && PillRect.Contains(e.Location)) _box.Focus();
            Invalidate();
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            int pressed = _pressIcon;
            _pressIcon = -1;
            Invalidate();
            if (e.Button != MouseButtons.Left || pressed < 0 || HitButton(e.Location) != pressed) return;

            if (pressed == 0 && OpenMediaTabClicked != null) OpenMediaTabClicked(1);        // Sticker & Emoji tab
            else if (pressed == 1 && OpenMediaTabClicked != null) OpenMediaTabClicked(0);   // Trending TikTok GIFs tab
            else if (pressed == 2 && PickImageClicked != null) PickImageClicked();          // Send Photo
            else if (pressed == 3 && SendClicked != null) SendClicked();                    // Send Text
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Color clear = Parent != null && Parent.BackColor.A == 255 ? Parent.BackColor : UiKit.Panel;
            g.Clear(clear);
            g.SmoothingMode = SmoothingMode.AntiAlias;

            // 1. Unified Rounded Frosted-Glass Input Pill
            Rectangle pill = PillRect;
            float pillRad = Math.Min(UiKit.U(18), pill.Height * 0.48f);
            UiKit.FillRound(g, pill, pillRad, _box.BackColor);
            Color pillRim = _box.Focused ? UiKit.Cyan : Color.FromArgb(145, 76, 88, 142);
            UiKit.StrokeRound(g, pill, pillRad, pillRim, _box.Focused ? 1.5f : 1.05f);

            // Subtle divider separating text area from right-side TikTok media icons
            Rectangle rStk = IconRect(0), rGif = IconRect(1), rImg = IconRect(2);
            using (Pen sep = new Pen(Color.FromArgb(55, 130, 145, 210), 1f))
                g.DrawLine(sep, rStk.Left - UiKit.U(4), pill.Y + UiKit.U(8), rStk.Left - UiKit.U(4), pill.Bottom - UiKit.U(8));

            // Right Icon 0: Sticker / Emoji Smile
            DrawPillIcon(g, rStk, _hoverIcon == 0, _pressIcon == 0, Color.FromArgb(255, 212, 86), UiGlyph.Sticker);

            // Right Icon 1: Iconic TikTok Neon [GIF] Pill Badge
            bool gifHot = _hoverIcon == 1;
            using (GraphicsPath gp = UiDraw.RoundRect(rGif.X, rGif.Y + UiKit.U(2), rGif.Width, rGif.Height - UiKit.U(4), UiKit.U(6.5f)))
            {
                using (LinearGradientBrush gb = new LinearGradientBrush(rGif,
                    gifHot ? Color.FromArgb(46, 0, 242, 234) : Color.FromArgb(28, 36, 46, 82),
                    gifHot ? Color.FromArgb(46, 255, 0, 92) : Color.FromArgb(28, 28, 34, 62),
                    LinearGradientMode.Horizontal))
                    g.FillPath(gb, gp);
                using (Pen gPen = new Pen(gifHot ? UiKit.Cyan : Color.FromArgb(200, 96, 226, 255), gifHot ? 1.4f : 1.1f))
                    g.DrawPath(gPen, gp);
            }
            TextRenderer.DrawText(g, "GIF", UiKit.Text(10.5f, true), rGif, gifHot ? Color.White : UiKit.Cyan,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);

            // Right Icon 2: Send Photo / Image
            DrawPillIcon(g, rImg, _hoverIcon == 2, _pressIcon == 2, UiKit.Good, UiGlyph.Image);

            // 2. Far-Right Glowing Gradient Send Button
            Rectangle sr = SendRect;
            float sRad = Math.Min(UiKit.U(16), sr.Height * 0.46f);
            bool sHot = _hoverIcon == 3 && _canWrite;
            Color sTop = !_canWrite ? UiKit.Card : (sHot ? Color.FromArgb(255, 76, 136) : Color.FromArgb(242, 44, 108));
            Color sBot = !_canWrite ? UiKit.Surface : (sHot ? Color.FromArgb(142, 64, 235) : Color.FromArgb(112, 48, 206));
            using (GraphicsPath sp = UiDraw.RoundRect(sr.X + 0.5f, sr.Y + 0.5f, sr.Width - 1.5f, sr.Height - 1.5f, sRad))
            using (LinearGradientBrush sb = new LinearGradientBrush(sr, sTop, sBot, LinearGradientMode.Horizontal))
            using (Pen sPen = new Pen(sHot ? UiKit.Cyan : Color.FromArgb(180, 255, 140, 195), sHot ? 1.4f : 1f))
            {
                g.FillPath(sb, sp);
                g.DrawPath(sPen, sp);
            }
            if (CompactSend)
            {
                UiKit.DrawGlyph(g, UiGlyph.Send, sr.X + sr.Width * 0.52f, sr.Y + sr.Height * 0.5f, UiKit.U(8f), Color.White);
            }
            else
            {
                UiKit.DrawGlyph(g, UiGlyph.Send, sr.X + UiKit.U(18), sr.Y + sr.Height * 0.5f, UiKit.U(7.2f), Color.White);
                TextRenderer.DrawText(g, "Gửi", UiKit.Text(12.5f, true),
                    new Rectangle(sr.X + UiKit.U(26), sr.Y, sr.Width - UiKit.U(28), sr.Height), Color.White,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            }
        }

        private static void DrawPillIcon(Graphics g, Rectangle rc, bool hot, bool pressed, Color activeCol, UiGlyph glyph)
        {
            if (hot || pressed)
            {
                UiKit.FillRound(g, rc, rc.Height / 2f, Color.FromArgb(pressed ? 70 : 42, activeCol));
            }
            UiKit.DrawGlyph(g, glyph, rc.X + rc.Width * 0.5f, rc.Y + rc.Height * 0.5f, UiKit.U(7.8f), hot ? activeCol : UiKit.Mix(activeCol, UiKit.Quiet, 0.25f));
        }
    }

    // =========================================================================
    // SAFE IMAGE COMPRESSION, CHUNK REASSEMBLY, THUMBNAIL CACHE & LIGHTBOX
    // =========================================================================
    internal static class ChatImageCodec
    {
        public const int MaxBytes = 42000;
        public const int MaxDimension = 600;
        public const int ChunkBytes = 13500;

        public static byte[] EncodeFromFile(string path)
        {
            try
            {
                if (string.IsNullOrEmpty(path) || !File.Exists(path)) return null;
                FileInfo fi = new FileInfo(path);
                if (fi.Length <= 0 || fi.Length > 25L * 1024L * 1024L) return null;
                using (FileStream fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                using (Image img = Image.FromStream(fs, false, true))
                {
                    return EncodeImage(img);
                }
            }
            catch { return null; }
        }

        public static byte[] EncodeImage(Image src)
        {
            if (src == null || src.Width <= 0 || src.Height <= 0) return null;
            try
            {
                float ratio = Math.Min(1f, Math.Min(MaxDimension / (float)src.Width, MaxDimension / (float)src.Height));
                int w = Math.Max(16, (int)Math.Round(src.Width * ratio));
                int h = Math.Max(16, (int)Math.Round(src.Height * ratio));

                ImageCodecInfo jpeg = FindJpegEncoder();
                int[] qualities = new int[] { 78, 66, 54, 42 };
                for (int pass = 0; pass < 2; pass++)
                {
                    using (Bitmap flat = new Bitmap(w, h, PixelFormat.Format24bppRgb))
                    {
                        using (Graphics g = Graphics.FromImage(flat))
                        {
                            g.Clear(Color.FromArgb(18, 22, 38));
                            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                            g.SmoothingMode = SmoothingMode.HighQuality;
                            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                            g.DrawImage(src, new Rectangle(0, 0, w, h));
                        }
                        foreach (int q in qualities)
                        {
                            using (MemoryStream ms = new MemoryStream())
                            {
                                if (jpeg != null)
                                {
                                    using (EncoderParameters ep = new EncoderParameters(1))
                                    {
                                        ep.Param[0] = new EncoderParameter(System.Drawing.Imaging.Encoder.Quality, (long)q);
                                        flat.Save(ms, jpeg, ep);
                                    }
                                }
                                else flat.Save(ms, ImageFormat.Jpeg);

                                if (ms.Length <= MaxBytes) return ms.ToArray();
                            }
                        }
                    }
                    w = Math.Max(160, (int)(w * 0.75f));
                    h = Math.Max(160, (int)(h * 0.75f));
                }
            }
            catch { }
            return null;
        }

        public static byte[] PickImageWithDialog(IWin32Window owner, out string directGifPath)
        {
            directGifPath = null;
            using (OpenFileDialog dlg = new OpenFileDialog())
            {
                dlg.Title = "Chọn ảnh để gửi";
                dlg.Filter = "Tệp hình ảnh (*.png;*.jpg;*.jpeg;*.gif;*.bmp)|*.png;*.jpg;*.jpeg;*.gif;*.bmp|Tất cả tệp (*.*)|*.*";
                if (dlg.ShowDialog(owner) != DialogResult.OK) return null;
                return EncodeFromFile(dlg.FileName);
            }
        }

        public static byte[] TryReadFromClipboard()
        {
            try
            {
                if (Clipboard.ContainsImage())
                {
                    using (Image img = Clipboard.GetImage())
                        return EncodeImage(img);
                }
                if (Clipboard.ContainsFileDropList())
                {
                    StringCollection files = Clipboard.GetFileDropList();
                    foreach (string f in files)
                    {
                        byte[] encoded = EncodeFromFile(f);
                        if (encoded != null) return encoded;
                    }
                }
            }
            catch { }
            return null;
        }

        public static byte[] TryReadFromDrag(IDataObject data)
        {
            if (data == null) return null;
            try
            {
                if (data.GetDataPresent(DataFormats.FileDrop))
                {
                    string[] files = data.GetData(DataFormats.FileDrop) as string[];
                    if (files != null)
                    {
                        foreach (string f in files)
                        {
                            byte[] encoded = EncodeFromFile(f);
                            if (encoded != null) return encoded;
                        }
                    }
                }
                if (data.GetDataPresent(DataFormats.Bitmap))
                {
                    Image img = data.GetData(DataFormats.Bitmap) as Image;
                    if (img != null) return EncodeImage(img);
                }
            }
            catch { }
            return null;
        }

        public static Bitmap DecodeSafe(byte[] raw)
        {
            if (raw == null || raw.Length < 24 || raw.Length > 262144) return null;
            try
            {
                using (MemoryStream ms = new MemoryStream(raw))
                using (Image src = Image.FromStream(ms, false, true))
                {
                    if (src.Width <= 0 || src.Height <= 0 || src.Width > 4096 || src.Height > 4096) return null;
                    return new Bitmap(src);
                }
            }
            catch { return null; }
        }

        public static Bitmap DecodeBase64Safe(string base64)
        {
            if (string.IsNullOrEmpty(base64) || base64.Length > 350000) return null;
            try { return DecodeSafe(Convert.FromBase64String(base64)); }
            catch { return null; }
        }

        private static ImageCodecInfo FindJpegEncoder()
        {
            foreach (ImageCodecInfo c in ImageCodecInfo.GetImageEncoders())
                if (c.FormatID == ImageFormat.Jpeg.Guid) return c;
            return null;
        }
    }

    internal static class ChatImageCache
    {
        public sealed class Entry
        {
            public Bitmap Full;
            public Bitmap Thumb;
            public Size ThumbSize;
        }

        private static readonly Dictionary<string, Entry> _entries = new Dictionary<string, Entry>();
        private static readonly Queue<string> _order = new Queue<string>();

        public static Entry Get(string key, string base64, int maxW, int maxH)
        {
            if (string.IsNullOrEmpty(key) || string.IsNullOrEmpty(base64)) return null;
            string cacheKey = key + "|" + maxW + "x" + maxH;
            lock (_entries)
            {
                Entry found;
                if (_entries.TryGetValue(cacheKey, out found)) return found;
            }

            Bitmap full = ChatImageCodec.DecodeBase64Safe(base64);
            if (full == null) return null;

            float ratio = Math.Min(1f, Math.Min(maxW / (float)full.Width, maxH / (float)full.Height));
            int tw = Math.Max(48, (int)Math.Round(full.Width * ratio));
            int th = Math.Max(36, (int)Math.Round(full.Height * ratio));
            Bitmap thumb = MakeRoundedThumb(full, tw, th, UiKit.U(10));

            Entry entry = new Entry { Full = full, Thumb = thumb, ThumbSize = new Size(tw, th) };
            lock (_entries)
            {
                if (_entries.ContainsKey(cacheKey))
                {
                    full.Dispose();
                    thumb.Dispose();
                    return _entries[cacheKey];
                }
                while (_order.Count >= 48)
                {
                    string oldKey = _order.Dequeue();
                    Entry old;
                    if (_entries.TryGetValue(oldKey, out old))
                    {
                        _entries.Remove(oldKey);
                        if (old.Thumb != null) old.Thumb.Dispose();
                        if (old.Full != null) old.Full.Dispose();
                    }
                }
                _entries[cacheKey] = entry;
                _order.Enqueue(cacheKey);
            }
            return entry;
        }

        private static Bitmap MakeRoundedThumb(Bitmap src, int w, int h, float radius)
        {
            Bitmap dst = new Bitmap(w, h, PixelFormat.Format32bppPArgb);
            using (Graphics g = Graphics.FromImage(dst))
            using (GraphicsPath path = UiDraw.RoundRect(0.5f, 0.5f, w - 1f, h - 1f, radius))
            using (Bitmap resized = ResizeExact(src, w, h))
            using (TextureBrush tb = new TextureBrush(resized))
            using (Pen rim = new Pen(Color.FromArgb(110, 255, 255, 255), 1f))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.FillPath(tb, path);
                g.DrawPath(rim, path);
            }
            return dst;
        }

        private static Bitmap ResizeExact(Bitmap src, int w, int h)
        {
            Bitmap b = new Bitmap(w, h, PixelFormat.Format32bppPArgb);
            using (Graphics g = Graphics.FromImage(b))
            {
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.DrawImage(src, new Rectangle(0, 0, w, h));
            }
            return b;
        }
    }

    internal sealed class ChatImageAssembler
    {
        private sealed class Partial
        {
            public byte[][] Parts;
            public int Got;
            public int TotalBytes;
            public DateTime StartedUtc;
        }

        private readonly Dictionary<string, Partial> _pending = new Dictionary<string, Partial>();

        public byte[] AddChunk(string transferKey, int index, int total, byte[] chunk)
        {
            if (string.IsNullOrEmpty(transferKey) || chunk == null || chunk.Length == 0 || chunk.Length > 20000) return null;
            if (total <= 0 || total > 8 || index < 0 || index >= total) return null;

            DateTime now = DateTime.UtcNow;
            if (_pending.Count > 24)
            {
                List<string> stale = new List<string>();
                foreach (KeyValuePair<string, Partial> kv in _pending)
                    if ((now - kv.Value.StartedUtc).TotalSeconds > 45) stale.Add(kv.Key);
                foreach (string k in stale) _pending.Remove(k);
                if (_pending.Count > 24) _pending.Clear();
            }

            Partial p;
            if (!_pending.TryGetValue(transferKey, out p) || p.Parts.Length != total)
            {
                p = new Partial { Parts = new byte[total][], StartedUtc = now };
                _pending[transferKey] = p;
            }
            if (p.Parts[index] == null)
            {
                if (p.TotalBytes + chunk.Length > 96000) { _pending.Remove(transferKey); return null; }
                p.Parts[index] = chunk;
                p.TotalBytes += chunk.Length;
                p.Got++;
            }
            if (p.Got < total) return null;

            _pending.Remove(transferKey);
            byte[] full = new byte[p.TotalBytes];
            int pos = 0;
            for (int i = 0; i < total; i++)
            {
                Buffer.BlockCopy(p.Parts[i], 0, full, pos, p.Parts[i].Length);
                pos += p.Parts[i].Length;
            }
            return full;
        }
    }

    // =========================================================================
    // PRO DARK-GLASS LIGHTBOX IMAGE & ANIMATED GIF VIEWER
    // =========================================================================
    internal sealed class ImagePreviewForm : Form
    {
        private readonly Bitmap _image;
        private readonly AnimatedGifReel _reel;
        private readonly Timer _gifTimer;
        private readonly Panel _header = new Panel();
        private readonly Label _title;
        private readonly Button _btnCopy;
        private readonly Button _btnSave;
        private readonly Button _btnClose;
        private float _zoom = 1f;
        private PointF _pan = PointF.Empty;
        private bool _dragging;
        private Point _dragFrom;

        public static void ShowImage(IWin32Window owner, string base64, string senderName)
        {
            Bitmap bmp = ChatImageCodec.DecodeBase64Safe(base64);
            if (bmp == null) return;
            ImagePreviewForm viewer = new ImagePreviewForm(bmp, null, senderName);
            viewer.Show(owner);
        }

        public static void ShowOnlineGif(IWin32Window owner, string gifUrl, string senderName)
        {
            AnimatedGifReel reel = OnlineGifService.GetOrLoadReel(gifUrl, 240);
            if (reel == null || reel.Frames == null || reel.Frames.Length == 0) return;
            ImagePreviewForm viewer = new ImagePreviewForm(null, reel, senderName);
            viewer.Show(owner);
        }

        private ImagePreviewForm(Bitmap bmp, AnimatedGifReel reel, string senderName)
        {
            _image = bmp;
            _reel = reel;
            Size nat = bmp != null ? bmp.Size : (reel.NaturalSize.Width > 0 ? reel.NaturalSize : reel.Frames[0].Size);

            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            TopMost = true;
            KeyPreview = true;
            DoubleBuffered = true;
            BackColor = UiKit.Back;
            Text = reel != null ? "Xem GIF" : "Xem ảnh";

            Rectangle wa = DisplayMonitorHelper.GetActiveUserWorkingArea();
            int w = Math.Min(wa.Width - 40, Math.Max(UiKit.U(500), Math.Min(UiKit.U(860), nat.Width + UiKit.U(80))));
            int h = Math.Min(wa.Height - 40, Math.Max(UiKit.U(400), Math.Min(UiKit.U(680), nat.Height + UiKit.U(110))));
            Size = new Size(w, h);
            Location = new Point(wa.Left + (wa.Width - w) / 2, wa.Top + (wa.Height - h) / 2);
            UiKit.ApplyRoundedWindow(this, 12);

            _header.Bounds = new Rectangle(2, 2, Width - 4, UiKit.U(42));
            _header.BackColor = Color.FromArgb(20, 25, 44);
            _header.Paint += delegate(object s, PaintEventArgs e) { UiKit.PaintHeaderBar(e.Graphics, _header.ClientRectangle, UiKit.Cyan); };
            string kind = reel != null ? "GIF / Sticker từ " : "Ảnh từ ";
            _title = UiKit.Label(string.IsNullOrEmpty(senderName) ? Text : kind + senderName, 14f, true, UiKit.White);
            _title.Bounds = UiKit.R(14, 10, 280, 22);
            _header.Controls.Add(_title);

            _btnClose = UiKit.Button("", UiKit.End, UiGlyph.Close);
            _btnClose.Bounds = new Rectangle(_header.Width - UiKit.U(40), UiKit.U(6), UiKit.U(34), UiKit.U(30));
            _btnClose.Click += delegate { Close(); };
            _header.Controls.Add(_btnClose);

            _btnSave = UiKit.Button("Lưu ảnh", UiKit.Go);
            _btnSave.Bounds = new Rectangle(_btnClose.Left - UiKit.U(96), UiKit.U(6), UiKit.U(90), UiKit.U(30));
            _btnSave.Click += delegate { SaveImage(this, CurrentBitmap); };
            _header.Controls.Add(_btnSave);

            _btnCopy = UiKit.Button("Sao chép", UiKit.Plain, UiGlyph.Copy);
            _btnCopy.Bounds = new Rectangle(_btnSave.Left - UiKit.U(108), UiKit.U(6), UiKit.U(102), UiKit.U(30));
            _btnCopy.Click += delegate
            {
                CopyImage(CurrentBitmap);
                _btnCopy.Text = "Đã chép";
            };
            _header.Controls.Add(_btnCopy);

            UiKit.DragBy(this, _header, _title);
            Controls.Add(_header);

            if (_reel != null)
            {
                _gifTimer = new Timer { Interval = 55, Enabled = true };
                _gifTimer.Tick += delegate { if (Visible) Invalidate(); };
            }
        }

        private Bitmap CurrentBitmap
        {
            get { return _image ?? (_reel != null ? _reel.FrameAt(OnlineGifService.NowTickMs) : null); }
        }

        public static void CopyImage(Bitmap bmp)
        {
            if (bmp == null) return;
            try { Clipboard.SetImage(bmp); } catch { }
        }

        public static void SaveImage(IWin32Window owner, Bitmap bmp)
        {
            if (bmp == null) return;
            using (SaveFileDialog dlg = new SaveFileDialog())
            {
                dlg.Title = "Lưu ảnh";
                dlg.Filter = "Ảnh PNG (*.png)|*.png|Ảnh JPEG (*.jpg)|*.jpg";
                dlg.FileName = "ThanLong3D_" + DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".png";
                if (dlg.ShowDialog(owner) != DialogResult.OK) return;
                try
                {
                    ImageFormat fmt = dlg.FileName.EndsWith(".jpg", StringComparison.OrdinalIgnoreCase) ? ImageFormat.Jpeg : ImageFormat.Png;
                    bmp.Save(dlg.FileName, fmt);
                }
                catch { }
            }
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == Keys.Escape) { Close(); return true; }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            float factor = e.Delta > 0 ? 1.15f : (1f / 1.15f);
            _zoom = Math.Max(0.5f, Math.Min(4.0f, _zoom * factor));
            if (_zoom <= 1.02f) _pan = PointF.Empty;
            Invalidate();
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button == MouseButtons.Left && e.Y > _header.Bottom)
            {
                _dragging = true;
                _dragFrom = e.Location;
                Cursor = Cursors.SizeAll;
            }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (_dragging)
            {
                _pan = new PointF(_pan.X + (e.X - _dragFrom.X), _pan.Y + (e.Y - _dragFrom.Y));
                _dragFrom = e.Location;
                Invalidate();
            }
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            _dragging = false;
            Cursor = Cursors.Default;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;

            UiKit.PaintWindowBackdrop(g, this, UiKit.Cyan);
            Rectangle view = new Rectangle(UiKit.U(12), _header.Bottom + UiKit.U(10), Width - UiKit.U(24), Height - _header.Bottom - UiKit.U(32));
            UiKit.FillRound(g, view, UiKit.U(10), Color.FromArgb(9, 11, 20));
            UiKit.StrokeRound(g, view, UiKit.U(10), UiKit.Line, 1f);

            Bitmap cur = CurrentBitmap;
            if (cur != null)
            {
                GraphicsState st = g.Save();
                g.SetClip(view);
                float maxFit = _reel != null ? 2.0f : 1f;
                float fit = Math.Min(maxFit, Math.Min((view.Width - 16f) / cur.Width, (view.Height - 16f) / cur.Height));
                float dw = cur.Width * fit * _zoom;
                float dh = cur.Height * fit * _zoom;
                float dx = view.X + (view.Width - dw) * 0.5f + _pan.X;
                float dy = view.Y + (view.Height - dh) * 0.5f + _pan.Y;
                g.DrawImage(cur, dx, dy, dw, dh);
                g.Restore(st);
            }

            TextRenderer.DrawText(g, "Lăn chuột để phóng to / thu nhỏ  •  Kéo chuột để di chuyển  •  Esc để đóng",
                UiKit.Text(11.5f), new Rectangle(0, Height - UiKit.U(22), Width, UiKit.U(18)), UiKit.Quiet,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);

            UiKit.PaintWindowFrame(g, this, UiKit.Cyan, 12);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                if (_gifTimer != null) _gifTimer.Dispose();
                if (_image != null) _image.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
