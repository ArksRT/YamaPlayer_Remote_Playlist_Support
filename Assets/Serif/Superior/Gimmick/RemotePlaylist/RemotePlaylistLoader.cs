using UdonSharp;
using UnityEngine;
using UnityEngine.UI;
using VRC.SDKBase;
using VRC.SDK3.StringLoading;
using VRC.Udon.Common.Interfaces;
using TMPro;
using Yamadev.YamaStream;

namespace Serif.Gimmick
{
    /// <summary>
    /// Downloads one shared remote playlist text and rebuilds YamaPlayer native Playlists.
    ///
    /// Line format: playlistName|globalDlinkId|title
    /// Example: 钢琴|1|钢琴曲1  /  地雷系|1025|…
    ///   - playlistName: display name (first-seen order maps to Slot_1, Slot_2, …)
    ///   - globalDlinkId: global dlink id → globalDlinkUrls[id - globalDlinkStart]
    ///   - title: track title (updated on every Refresh)
    ///
    /// Fixed capacity (Editor bake only — NOT derived from remote txt):
    ///   totalDlinks = playlistSlotCount × dlinksPerSlot  (e.g. 16×512 = 8192)
    /// Runtime only rewrites playlist names + titles; never creates new VRCUrls.
    ///
    /// Load once on Start; call Refresh() / _Refresh from UI. No auto poll.
    /// </summary>
    [UdonBehaviourSyncMode(BehaviourSyncMode.Manual)]
    public class RemotePlaylistLoader : YamaPlayerModule
    {
        [Header("YamaPlayer")]
        [Tooltip("YamaPlayer Controller used to refresh native playlist UI listeners.")]
        public Controller controller;

        [Header("Remote list (shared by all playlists)")]
        [Tooltip("Any fixed URL returning plain text. Format: name|globalDlinkId|title")]
        public VRCUrl listUrl;

        [Tooltip("Slots in order of first appearance of playlist names in the remote txt.")]
        public RemotePlaylistSlot[] slots;

        [Header("Fixed capacity (Editor bake)")]
        [Tooltip("How many playlist placeholders were baked. Runtime cannot add more than this.")]
        public int playlistSlotCount = 16;

        [Tooltip("Capacity unit: total global dlinks = playlistSlotCount × dlinksPerSlot (e.g. 16×512=8192).")]
        public int dlinksPerSlot = 512;

        [Tooltip("Base URL used by Editor generator, e.g. https://host:port/dlink?v=")]
        public string dlinkBase = "https://example.com/dlink?v=";

        [Tooltip("Global dlink id for globalDlinkUrls[0] (usually 1).")]
        public int globalDlinkStart = 1;

        [Tooltip("Full pre-baked pool: length = playlistSlotCount × dlinksPerSlot. globalId → [id - start].")]
        public VRCUrl[] globalDlinkUrls = new VRCUrl[0];

        [Header("Refresh")]
        [Tooltip("Min seconds between manual Refresh calls (VRChat string download rate limit).")]
        public float refreshCooldown = 5f;

        [Tooltip("Log download/parse failures.")]
        public bool logLoadErrors = true;

        [Header("Status (optional)")]
        [Tooltip("Optional TMP status elsewhere in the world.")]
        public TextMeshProUGUI statusText;

        [Tooltip("Refresh button label(s) at end of playlist list — also show load status.")]
        public Text[] statusLabels;

        [Tooltip("Idle / ready caption on the refresh button.")]
        public string statusIdle = "刷新在线歌单";
        public string statusLoading = "加载中…";
        public string statusOk = "已更新 · 点击刷新";
        public string statusFail = "加载失败 · 点击重试";
        public string statusCooldown = "请稍候…";

        private bool _loading;
        private float _lastLoadTime = -999f;
        private bool _lastResultOk;
        private bool _tooManyNames;
        private bool _hasContent;

        // Each line is parsed once, then assigned to a slot by its first-seen name.
        private string[] _cachedName;
        private int[] _cachedId;
        private string[] _cachedTitle;
        private int _cachedCount;

        // Unique playlist names in first-seen order (parallel to slots)
        private string[] _playlistNames;
        private int _playlistNameCount;

        public override void Start()
        {
            if (!Utilities.IsValid(_controller)) _controller = controller;
            base.Start();
            if (!Utilities.IsValid(_controller)) return;
            controller = _controller;
            EnsureSlots();
            SetStatus(statusIdle);
            // Hide empty remote placeholders immediately (before string download finishes)
            ClearRemoteSlotTracks();
            BeginLoad(false);
        }

        /// <summary>Wire to UI Button OnClick → UdonBehaviour.SendCustomEvent("Refresh").</summary>
        public void Refresh()
        {
            BeginLoad(true);
        }

        public void _Refresh()
        {
            Refresh();
        }

        private void EnsureSlots()
        {
            if (slots != null && slots.Length > 0) return;
            slots = GetComponentsInChildren<RemotePlaylistSlot>();
        }

        /// <summary>
        /// Clear all remote-backed playlists so TrackCount=0 and the native list hides them
        /// until remote txt is applied.
        /// </summary>
        private void ClearRemoteSlotTracks()
        {
            if (slots == null) return;
            bool any = false;
            for (int i = 0; i < slots.Length; i++)
            {
                RemotePlaylistSlot slot = slots[i];
                if (slot == null) continue;
                Playlist pl = slot.ResolvePlaylist();
                if (pl == null) continue;
                slot.targetPlaylist = pl;
                pl.RebuildTracks(new VideoPlayerType[0], new string[0], new VRCUrl[0]);
                any = true;
            }
            if (any) NotifyUi();
        }

        private bool HasUrl()
        {
            if (listUrl == null) return false;
            string u = listUrl.Get();
            return u != null && u.Length > 0;
        }

        private void BeginLoad(bool manual)
        {
            if (!gameObject.activeInHierarchy) return;
            if (!HasUrl())
            {
                if (logLoadErrors)
                    Debug.LogWarning("[RemotePlaylist] listUrl is empty.");
                SetStatus(statusFail);
                return;
            }

            if (_loading)
            {
                if (manual)
                {
                    SetStatus(statusLoading);
                    if (logLoadErrors)
                        Debug.LogWarning("[RemotePlaylist] Refresh ignored: already loading.");
                }
                return;
            }

            if (manual && Time.time - _lastLoadTime < refreshCooldown)
            {
                SetStatus(statusCooldown);
                SendCustomEventDelayedSeconds(nameof(RestoreRefreshStatus), Mathf.Max(0.1f, refreshCooldown - (Time.time - _lastLoadTime)));
                if (logLoadErrors)
                    Debug.LogWarning("[RemotePlaylist] Refresh ignored: cooldown " + refreshCooldown + "s.");
                return;
            }

            EnsureSlots();
            if (slots == null || slots.Length == 0)
            {
                if (logLoadErrors)
                    Debug.LogWarning("[RemotePlaylist] No RemotePlaylistSlot configured.");
                SetStatus(statusFail);
                return;
            }

            _loading = true;
            _lastLoadTime = Time.time;
            SetStatus(statusLoading);
            if (logLoadErrors && manual)
                Debug.Log("[RemotePlaylist] Refresh: downloading listUrl…");
            VRCStringDownloader.LoadUrl(listUrl, (IUdonEventReceiver)this);
        }

        public void RestoreRefreshStatus()
        {
            if (!_loading && gameObject.activeInHierarchy) SetStatus(_lastResultOk ? statusOk : statusFail);
        }

        public override void OnStringLoadSuccess(IVRCStringDownload result)
        {
            _loading = false;
            if (!gameObject.activeInHierarchy) return;
            string raw = result != null ? result.Result : null;
            if (ApplyRemoteText(raw))
            {
                _lastResultOk = true;
                SetStatus(statusOk);
                NotifyUi();
                if (logLoadErrors)
                    Debug.Log("[RemotePlaylist] Applied remote playlists (" + _playlistNameCount + " names).");
            }
            else
            {
                _lastResultOk = false;
                SetStatus(statusFail);
            }
        }

        public override void OnStringLoadError(IVRCStringDownload result)
        {
            _loading = false;
            if (logLoadErrors)
            {
                string code = result != null ? result.ErrorCode.ToString() : "?";
                string err = result != null ? result.Error : "";
                Debug.LogError("[RemotePlaylist] download failed: " + code + " " + err);
            }
            _lastResultOk = false;
            if (gameObject.activeInHierarchy) SetStatus(statusFail);
        }

        /// <summary>
        /// Parse name|globalDlinkId|title. Unique names (first-seen order) map to slots[0], slots[1], …
        /// </summary>
        public bool ApplyRemoteText(string raw)
        {
            EnsureSlots();
            if (slots == null || slots.Length == 0) return false;

            if (raw == null || globalDlinkUrls == null || globalDlinkUrls.Length == 0) return false;
            CacheLines(raw);
            if (_hasContent && _cachedCount == 0)
            {
                _cachedName = null;
                _cachedTitle = null;
                _cachedId = null;
                return false;
            }
            BuildPlaylistNameList();

            int slotCount = slots.Length;
            if (playlistSlotCount > 0 && playlistSlotCount < slotCount)
                slotCount = playlistSlotCount;

            bool any = false;
            for (int s = 0; s < slotCount; s++)
            {
                string name = (s < _playlistNameCount) ? _playlistNames[s] : "";
                if (ApplySlotByName(s, slots[s], name))
                    any = true;
            }

            if (_tooManyNames && logLoadErrors)
                Debug.LogWarning("[RemotePlaylist] More playlist names than configured slots (" + slotCount + "). Extra names were ignored.");

            _cachedName = null;
            _cachedTitle = null;
            _cachedId = null;

            return any;
        }

        /// <summary>Collect unique first-column names in order of first appearance.</summary>
        private void BuildPlaylistNameList()
        {
            int cap = 0;
            if (slots != null) cap = slots.Length;
            if (playlistSlotCount > 0 && (cap == 0 || playlistSlotCount < cap))
                cap = playlistSlotCount;
            if (cap < 1) cap = 1;

            _tooManyNames = false;
            _playlistNames = new string[cap];
            _playlistNameCount = 0;
            for (int i = 0; i < _cachedCount; i++)
            {
                string name = _cachedName[i];
                if (name == null || name.Length == 0) continue;
                if (IndexOfName(name) >= 0) continue;
                if (_playlistNameCount >= cap) { _tooManyNames = true; break; }
                _playlistNames[_playlistNameCount] = name;
                _playlistNameCount++;
            }
        }

        private int IndexOfName(string name)
        {
            for (int i = 0; i < _playlistNameCount; i++)
            {
                if (_playlistNames[i] == name) return i;
            }
            return -1;
        }

        private bool ApplySlotByName(int slotIndex, RemotePlaylistSlot slot, string playlistName)
        {
            if (slot == null)
            {
                if (logLoadErrors)
                    Debug.LogWarning("[RemotePlaylist] slot " + (slotIndex + 1) + " is null.");
                return false;
            }

            Playlist pl = slot.ResolvePlaylist();
            if (pl == null)
            {
                if (logLoadErrors)
                    Debug.LogWarning("[RemotePlaylist] slot " + (slotIndex + 1) +
                        " missing playlist. Assign playlistObject under YamaPlayer/Controller/Playlists.");
                return false;
            }
            slot.targetPlaylist = pl;

            // No remote name for this slot → clear tracks (UI hides empty playlists)
            if (playlistName == null || playlistName.Length == 0)
            {
                pl.RebuildTracks(new VideoPlayerType[0], new string[0], new VRCUrl[0]);
                return true;
            }

            // Display name from remote txt
            slot.playlistName = playlistName;
            pl.SetPlaylistName(playlistName);

            // Fixed global pool only (Editor: N × M urls). Remote never changes pool size.
            int urlCount = globalDlinkUrls != null ? globalDlinkUrls.Length : 0;
            int start = globalDlinkStart < 1 ? 1 : globalDlinkStart;

            if (urlCount < 1)
            {
                if (logLoadErrors)
                    Debug.LogWarning("[RemotePlaylist] globalDlinkUrls empty; Generate fixed pool in Editor (slots × dlinksPerSlot).");
                pl.RebuildTracks(new VideoPlayerType[0], new string[0], new VRCUrl[0]);
                return true;
            }

            int count = 0;
            for (int i = 0; i < _cachedCount; i++)
            {
                if (_cachedName[i] != playlistName) continue;
                int local = _cachedId[i] - start;
                if (local < 0 || local >= urlCount) continue;
                count++;
            }

            VideoPlayerType[] types = new VideoPlayerType[count];
            string[] titles = new string[count];
            VRCUrl[] urls = new VRCUrl[count];
            int w = 0;
            for (int i = 0; i < _cachedCount && w < count; i++)
            {
                if (_cachedName[i] != playlistName) continue;
                int local = _cachedId[i] - start;
                if (local < 0 || local >= urlCount) continue;
                types[w] = slot.playerType;
                titles[w] = _cachedTitle[i];
                urls[w] = globalDlinkUrls[local];
                w++;
            }

            if (count == 0 && logLoadErrors)
            {
                Debug.LogWarning("[RemotePlaylist] slot " + (slotIndex + 1) + " \"" + playlistName +
                    "\": no tracks in pool range " + start + ".." + (start + urlCount - 1) + ".");
            }
            else if (logLoadErrors)
            {
                Debug.Log("[RemotePlaylist] slot " + (slotIndex + 1) + " \"" + playlistName + "\": " + count + " track(s).");
            }

            // Empty track list is fine: UIController hides playlists with TrackCount==0
            pl.RebuildTracks(types, titles, urls);
            return true;
        }

        private void CacheLines(string raw)
        {
            if (raw == null) raw = "";
            if (raw.Length > 0 && raw[0] == '\uFEFF') raw = raw.Substring(1);
            raw = raw.Replace("\r\n", "\n").Replace("\r", "\n");
            string[] lines = raw.Split(new char[] { '\n' });
            _cachedName = new string[lines.Length];
            _cachedId = new int[lines.Length];
            _cachedTitle = new string[lines.Length];
            _cachedCount = 0;
            _hasContent = false;
            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i].Trim();
                if (line.Length == 0 || line.StartsWith("#")) continue;
                _hasContent = true;
                string name;
                int id;
                string title;
                if (!TryParseLine(line, out name, out id, out title)) continue;
                _cachedName[_cachedCount] = name;
                _cachedId[_cachedCount] = id;
                _cachedTitle[_cachedCount] = title;
                _cachedCount++;
            }
        }

        private bool TryParseLine(string line, out string playlistName, out int index, out string title)
        {
            playlistName = "";
            index = -1;
            title = "";


            int bar1 = line.IndexOf('|');
            if (bar1 < 0) return false;
            int bar2 = -1;
            for (int i = bar1 + 1; i < line.Length; i++)
            {
                if (line[i] == '|') { bar2 = i; break; }
            }
            if (bar2 < 0) return false;

            playlistName = line.Substring(0, bar1).Trim();
            string iStr = line.Substring(bar1 + 1, bar2 - bar1 - 1).Trim();
            title = line.Substring(bar2 + 1).Trim();

            if (playlistName.Length == 0) return false;
            index = ParsePositiveInt(iStr);
            if (index < 1) return false;
            return true;
        }

        private int ParsePositiveInt(string s)
        {
            if (s == null || s.Length == 0) return -1;
            int v = 0;
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                if (c < '0' || c > '9') return -1;
                int digit = c - '0';
                if (v > (2147483647 - digit) / 10) return -1;
                v = v * 10 + digit;
            }
            return v;
        }

        private void NotifyUi()
        {
            if (!Utilities.IsValid(controller)) return;
            controller.SendCustomVideoEvent("AfterPlaylistsUpdated");
        }

        private void SetStatus(string msg)
        {
            if (msg == null) msg = "";
            if (statusText != null) statusText.text = msg;

            // Dual-purpose: playlist-list footer button shows the same status string
            if (statusLabels == null) return;
            for (int i = 0; i < statusLabels.Length; i++)
            {
                if (statusLabels[i] != null)
                    statusLabels[i].text = msg;
            }
        }
    }
}
