using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Windows.Controls;
using System.Windows.Input;
using DeskTools;

namespace DesktopTodo
{
    // Pure geometry. Only the dragged edges change; constraints use the same
    // source-of-truth function as the existing live resize, before target choice.
    internal sealed class CompanionResizeSnap
    {
        private readonly CardPeer own;
        private readonly IList<CardPeer> peers;
        private readonly Native.Rect anchor;
        private readonly double scale;
        private readonly string direction;
        private readonly System.Drawing.Rectangle work;
        private readonly bool left, right, top, bottom;
        private readonly SnapAxis horizontal, vertical;
        internal bool WidthSnapped { get { return horizontal.Target != null; } }
        internal bool HeightSnapped { get { return vertical.Target != null; } }
        internal CompanionResizeSnap(CardPeer own, IList<CardPeer> peers, Native.Rect anchor, double scale,
            System.Drawing.Rectangle work, string direction)
        {
            this.own=own; this.peers=peers; this.anchor=anchor; this.scale=scale; this.work=work; this.direction=direction;
            left=direction.Contains("Left"); right=direction.Contains("Right"); top=direction.Contains("Top"); bottom=direction.Contains("Bottom");
            horizontal=new SnapAxis((left ? anchor.Left : anchor.Right)/scale);
            vertical=new SnapAxis((top ? anchor.Top : anchor.Bottom)/scale);
        }
        private Native.Rect Normalize(Native.Rect value)
        {
            Native.Point cursor=new Native.Point { X=left ? value.Left-anchor.Left : right ? value.Right-anchor.Right : 0,
                Y=top ? value.Top-anchor.Top : bottom ? value.Bottom-anchor.Bottom : 0 };
            return TodoWindow.ResizeGeometry(anchor,new Native.Point(),cursor,scale,work,direction);
        }
        private Native.Rect SetX(Native.Rect rect, double x)
        { if(left) rect.Left=(int)Math.Round(x); else rect.Right=(int)Math.Round(x); return Normalize(rect); }
        private Native.Rect SetY(Native.Rect rect, double y)
        { if(top) rect.Top=(int)Math.Round(y); else rect.Bottom=(int)Math.Round(y); return Normalize(rect); }
        private static bool Nearby(double start, double end, double otherStart, double otherEnd, double distance)
        { return start<=otherEnd+distance && otherStart<=end+distance; }
        private void AddX(List<SnapTarget> choices, Native.Rect rect, double edge, string hint)
        {
            Native.Rect constrained=SetX(rect,edge);
            if(Math.Abs((left ? constrained.Left : constrained.Right)-edge)<.51)
                choices.Add(new SnapTarget { Name="DeskShelf",Hint=hint,Value=edge/scale,Edge=left ? 0 : 1 });
        }
        private void AddY(List<SnapTarget> choices, Native.Rect rect, double edge, string hint)
        {
            Native.Rect constrained=SetY(rect,edge);
            if(Math.Abs((top ? constrained.Top : constrained.Bottom)-edge)<.51)
                choices.Add(new SnapTarget { Name="DeskShelf",Hint=hint,Value=edge/scale,Edge=top ? 0 : 1 });
        }
        internal Native.Rect Apply(Native.Rect raw, long milliseconds, bool bypass)
        {
            if(bypass || peers.Count==0)
            {
                horizontal.Resolve((left ? raw.Left : raw.Right)/scale,milliseconds,true,new SnapTarget[0]);
                vertical.Resolve((top ? raw.Top : raw.Bottom)/scale,milliseconds,true,new SnapTarget[0]);
                return raw;
            }
            Native.Rect result=raw;
            // Height first: the existing readable-width rule can reduce width
            // when height shrinks. Width targets are then filtered against that
            // actual height, preventing two axes fighting at their limits.
            if(top || bottom)
            {
                var choices=new List<SnapTarget>();
                foreach(CardPeer peer in peers)
                {
                    if(!Nearby(raw.Left,raw.Right,peer.Left,peer.Left+peer.Width,64*scale)) continue;
                    double height=peer.VisibleBottom-peer.VisibleTop+own.InsetTop+own.InsetBottom;
                    AddY(choices,raw,top ? anchor.Bottom-height : anchor.Top+height,"同高");
                    AddY(choices,raw,peer.VisibleTop+(top ? -own.InsetTop : own.InsetBottom),"顶部齐平");
                    AddY(choices,raw,peer.VisibleBottom+(top ? -own.InsetTop : own.InsetBottom),"底部齐平");
                }
                double y=vertical.Resolve((top ? raw.Top : raw.Bottom)/scale,milliseconds,false,choices);
                if(vertical.Target!=null) result=SetY(result,y*scale);
            }
            if(left || right)
            {
                var choices=new List<SnapTarget>();
                foreach(CardPeer peer in peers)
                {
                    if(!Nearby(result.Top,result.Bottom,peer.Top,peer.Top+peer.Height,64*scale)) continue;
                    double width=peer.VisibleRight-peer.VisibleLeft+own.InsetLeft+own.InsetRight;
                    AddX(choices,result,left ? anchor.Right-width : anchor.Left+width,"同宽");
                    AddX(choices,result,peer.VisibleLeft+(left ? -own.InsetLeft : own.InsetRight),"左侧齐平");
                    AddX(choices,result,peer.VisibleRight+(left ? -own.InsetLeft : own.InsetRight),"右侧齐平");
                }
                double x=horizontal.Resolve((left ? result.Left : result.Right)/scale,milliseconds,false,choices);
                if(horizontal.Target!=null) result=SetX(result,x*scale);
            }
            return result;
        }
    }

    public sealed partial class TodoWindow
    {
        private CardPeer resizeOwnCard;
        private List<CardPeer> resizePeers=new List<CardPeer>();
        private CompanionResizeSnap resizeSnap;
        private readonly Stopwatch resizeSnapClock=new Stopwatch();
        private void BeginCompanionResize()
        {
            resizeSnapClock.Restart(); resizeSnap=null;
            resizeOwnCard=CrossAppCards.ReadOwn(Window,Control<Border>("Card"),resizeScale);
            try
            {
                resizePeers=Native.TestSurface!=IntPtr.Zero ? new List<CardPeer>() : CrossAppCards.Discover("DeskShelf",2,delegate(IntPtr handle) {
                    Native.Rect rect; return Native.PhysicalWindowRect(handle,out rect) ? Native.MonitorScale(Native.MonitorFor(rect).Handle) : 1;
                });
            }
            catch(Exception error)
            {
                resizePeers=new List<CardPeer>();
                if(Desktop.Log!=null) Desktop.Log("Companion resize geometry unavailable: "+error.GetType().Name);
            }
        }
        private Native.Rect ApplyCompanionResize(Native.Rect raw)
        {
            if(resizeOwnCard==null || resizePeers.Count==0) return raw;
            int removed=resizePeers.RemoveAll(peer=>!CrossAppCards.Alive(peer));
            if(resizeSnap==null || removed>0) resizeSnap=new CompanionResizeSnap(resizeOwnCard,resizePeers,resizeRect,resizeScale,resizeWork,resizeDirection);
            return resizeSnap.Apply(raw,resizeSnapClock.ElapsedMilliseconds,(Keyboard.Modifiers & ModifierKeys.Alt)!=0);
        }
        private void EndCompanionResize() { resizeSnap=null; resizeOwnCard=null; resizePeers.Clear(); resizeSnapClock.Stop(); }
    }
}
