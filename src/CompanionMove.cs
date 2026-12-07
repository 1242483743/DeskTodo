using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Windows.Controls;
using System.Windows.Input;
using DeskTools;

namespace DesktopTodo
{
    public sealed partial class TodoWindow
    {
        private List<CardPeer> companionCards = new List<CardPeer>();
        private CardPeer companionOwn;
        private MoveSnap companionSnap;
        private readonly Stopwatch companionClock = new Stopwatch();
        private double companionScale;
        private int companionWidth, companionHeight;
        private void EndCompanionSnap() { companionSnap=null; companionCards.Clear(); companionOwn=null; companionClock.Stop(); }
        private void BeginCompanionSnap()
        {
            companionSnap = null; companionClock.Restart();
            companionOwn = CrossAppCards.ReadOwn(Window, Control<Border>("Card"), dragScale);
            try
            {
                // Existing desktop integration fixtures never inspect real peers.
                companionCards = Native.TestSurface != IntPtr.Zero ? new List<CardPeer>() :
                    CrossAppCards.Discover("DeskShelf", 2, delegate(IntPtr handle) {
                        Native.Rect rect; return Native.PhysicalWindowRect(handle, out rect) ? Native.MonitorScale(Native.MonitorFor(rect).Handle) : 1;
                    });
            }
            catch (Exception error)
            {
                companionCards = new List<CardPeer>();
                if (Desktop.Log != null) Desktop.Log("Companion window geometry unavailable: " + error.GetType().Name);
            }
        }
        private Native.Rect ApplyCompanionSnap(Native.Rect raw, Native.MonitorArea display)
        {
            if (companionOwn == null || companionCards.Count == 0) return raw;
            int removed = companionCards.RemoveAll(peer => !CrossAppCards.Alive(peer));
            double scale; if (!dragDisplayScales.TryGetValue(display.Handle, out scale)) scale = Native.MonitorScale(display.Handle);
            int width = raw.Right - raw.Left, height = raw.Bottom - raw.Top;
            if (companionSnap == null || removed > 0 || companionScale != scale || companionWidth != width || companionHeight != height)
            {
                double ratio = scale / dragScale;
                var peers = companionCards.Select(peer => {
                    Projection p = peer.Project(Math.Round(companionOwn.InsetLeft * ratio), Math.Round(companionOwn.InsetTop * ratio),
                        Math.Round(companionOwn.InsetRight * ratio), Math.Round(companionOwn.InsetBottom * ratio), scale);
                    return new MovePeer { Name = "DeskShelf", X=p.X, Y=p.Y, Width=p.Width, Height=p.Height, GapX=p.GapX, GapY=p.GapY };
                }).ToArray();
                companionSnap = new MoveSnap(peers, raw.Left / scale, raw.Top / scale, width / scale, height / scale);
                companionScale = scale; companionWidth = width; companionHeight = height;
            }
            double x, y;
            companionSnap.Apply(raw.Left / scale, raw.Top / scale, companionClock.ElapsedMilliseconds,
                (Keyboard.Modifiers & ModifierKeys.Alt) != 0, out x, out y);
            int left = (int)Math.Round(x * scale), top = (int)Math.Round(y * scale);
            return new Native.Rect { Left=left, Top=top, Right=left+width, Bottom=top+height };
        }
    }
}
