using System;
using System.Collections.Generic;
using System.Linq;

namespace DesktopTodo
{
    internal sealed class MovePeer
    {
        internal string Name;
        internal double X, Y, Width, Height;
        internal double GapX = 16, GapY = 16;
    }
    internal sealed class MoveSnap
    {
        internal const double Gap = 16, NearbyDistance = 64;
        readonly MovePeer[] peers;
        readonly double width, height;
        readonly SnapAxis horizontal, vertical;
        internal SnapTarget Horizontal { get { return horizontal.Target; } }
        internal SnapTarget Vertical { get { return vertical.Target; } }
        internal MoveSnap(IEnumerable<MovePeer> peers, double x, double y, double width, double height)
        { this.peers = peers.ToArray(); this.width = width; this.height = height; horizontal = new SnapAxis(x); vertical = new SnapAxis(y); }
        static bool Nearby(double first, double length, double second, double otherLength)
        { return first <= second + otherLength + NearbyDistance && second <= first + length + NearbyDistance; }
        static SnapTarget Target(MovePeer peer, double value, int edge, string hint)
        { return new SnapTarget { Name = peer.Name, Value = value, Edge = edge, Hint = hint }; }
        internal void Apply(double rawX, double rawY, long now, bool bypass, out double x, out double y)
        {
            var xs = new List<SnapTarget>(); var ys = new List<SnapTarget>();
            foreach (var peer in peers)
            {
                if (Nearby(rawY, height, peer.Y, peer.Height))
                {
                    xs.Add(Target(peer, peer.X, 0, "左侧对齐")); xs.Add(Target(peer, peer.X + peer.Width - width, 1, "右侧对齐"));
                    xs.Add(Target(peer, peer.X + peer.Width + peer.GapX, 0, "右侧相邻")); xs.Add(Target(peer, peer.X - width - peer.GapX, 1, "左侧相邻"));
                }
                if (Nearby(rawX, width, peer.X, peer.Width))
                {
                    ys.Add(Target(peer, peer.Y, 0, "顶部对齐")); ys.Add(Target(peer, peer.Y + peer.Height - height, 1, "底部对齐"));
                    ys.Add(Target(peer, peer.Y + peer.Height + peer.GapY, 0, "下方相邻")); ys.Add(Target(peer, peer.Y - height - peer.GapY, 1, "上方相邻"));
                }
            }
            x = horizontal.Resolve(rawX, now, bypass, xs); y = vertical.Resolve(rawY, now, bypass, ys);
        }
    }
}
