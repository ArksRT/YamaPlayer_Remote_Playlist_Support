using VRC.SDKBase;
using Yamadev.YamaStream;

namespace Serif.Gimmick
{
    // The patched player exposes instance methods with these signatures. On stock beta.7
    // C# selects these extensions, which populate the same native Playlist fields.
    public static class RemotePlaylistCompatibility
    {
        public static void SetPlaylistName(this Playlist playlist, string name)
        {
            playlist.SetProgramVariable("_playlistName", name);
        }

        public static void RebuildTracks(this Playlist playlist, VideoPlayerType[] types, string[] titles, VRCUrl[] urls)
        {
            playlist.SetProgramVariable("_videoPlayerTypes", types);
            playlist.SetProgramVariable("_titles", titles);
            playlist.SetProgramVariable("_urls", urls);
            // Stock Playlist.TrackCount / Tracks rebuild the cache lazily on the next read.
            playlist.SetProgramVariable("_initialized", false);
        }
    }
}
