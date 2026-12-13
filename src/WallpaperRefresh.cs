using System;

namespace DesktopTodo
{
    // Invalidation marks the data stale, never clears a successfully decoded image.
    // Access stays on the dispatcher; only the wallpaper decoding runs off-thread.
    internal sealed class WallpaperRefresh<T>
    {
        internal T[] Tiles { get; private set; }
        internal int Revision { get; private set; }
        int attempted = -1;
        internal bool NeedsLoad { get { return attempted != Revision; } }
        internal void Invalidate() { Revision++; }
        internal bool Complete(int request, T[] result)
        {
            if (request != Revision) return false;
            attempted = request;
            if (result != null && result.Length != 0) Tiles = result;
            return true;
        }
        internal void Clear() { Tiles = null; Invalidate(); }
    }
}
