using System;
using DeskTools;
namespace DesktopTodo
{
    internal static class ResizeAlignmentTests54
    {
        static Native.Rect Rect(double x,double y,double width,double height)
        { return new Native.Rect { Left=(int)Math.Round(x),Top=(int)Math.Round(y),Right=(int)Math.Round(x+width),Bottom=(int)Math.Round(y+height) }; }
        static Native.Rect Draft(Native.Rect anchor,double dx,double dy,double scale,System.Drawing.Rectangle work,string direction)
        { return TodoWindow.ResizeGeometry(anchor,new Native.Point(),new Native.Point{X=(int)Math.Round(dx),Y=(int)Math.Round(dy)},scale,work,direction); }
        internal static void Run(Action<bool,string> check)
        {
            string[] directions={"Left","Right","Top","Bottom","TopLeft","TopRight","BottomLeft","BottomRight"};
            foreach(double scale in new[]{1.0,1.25,1.5,1.75,2.0})
            foreach(double peerScale in new[]{1.0,1.25,1.5,2.0})
            foreach(string direction in directions)
            {
                double g=Math.Round(8*scale),pg=Math.Round(8*peerScale);
                Native.Rect anchor=Rect(1000*scale,100*scale,500*scale,900*scale);
                var work=System.Drawing.Rectangle.FromLTRB(0,0,(int)(4000*scale),(int)(3200*scale));
                CardPeer own=new CardPeer{InsetLeft=g,InsetTop=g,InsetRight=g,InsetBottom=g};
                CardPeer peer=new CardPeer{Left=anchor.Left+100*scale,Top=anchor.Top+140*scale,Width=440*scale+2*pg,Height=640*scale+2*pg,
                    InsetLeft=pg,InsetTop=pg,InsetRight=pg,InsetBottom=pg};
                bool horizontal=direction.Contains("Left") || direction.Contains("Right"),vertical=direction.Contains("Top") || direction.Contains("Bottom");
                double width=440*scale+2*g,height=640*scale+2*g;
                double dx=direction.Contains("Left") ? (anchor.Right-anchor.Left)-width+3*scale : direction.Contains("Right") ? width-(anchor.Right-anchor.Left)+3*scale : 0;
                double dy=direction.Contains("Top") ? (anchor.Bottom-anchor.Top)-height+3*scale : direction.Contains("Bottom") ? height-(anchor.Bottom-anchor.Top)+3*scale : 0;
                Native.Rect raw=Draft(anchor,dx,dy,scale,work,direction);
                var snap=new CompanionResizeSnap(own,new[]{peer},anchor,scale,work,direction);
                Native.Rect result=snap.Apply(raw,0,false);
                check((!horizontal || Math.Abs(result.Right-result.Left-2*g-(peer.VisibleRight-peer.VisibleLeft))<.6) &&
                    (!vertical || Math.Abs(result.Bottom-result.Top-2*g-(peer.VisibleBottom-peer.VisibleTop))<.6),
                    "visible dimensions match "+direction+" DPI "+scale+"/"+peerScale);
                check((!direction.Contains("Left") || result.Right==anchor.Right) && (!direction.Contains("Right") || result.Left==anchor.Left) &&
                    (!direction.Contains("Top") || result.Bottom==anchor.Bottom) && (!direction.Contains("Bottom") || result.Top==anchor.Top),
                    "opposite resize anchors remain fixed "+direction+" DPI "+scale+"/"+peerScale);
                check(Valid(result,work,scale),"snapped resize respects work area and readable width "+direction+" DPI "+scale+"/"+peerScale);
                Native.Rect free=snap.Apply(raw,20,true);
                check(Same(free,raw) && !snap.WidthSnapped && !snap.HeightSnapped,"Alt immediately bypasses resize "+direction+" DPI "+scale+"/"+peerScale);
            }
            foreach(string direction in directions)
            {
                var work=System.Drawing.Rectangle.FromLTRB(-3000,-1800,1000,1500);
                Native.Rect anchor=Rect(-1700,-1000,400,800);
                CardPeer own=new CardPeer { InsetLeft=8,InsetTop=8,InsetRight=8,InsetBottom=8 };
                CardPeer peer=new CardPeer { Left=-1590,Top=-860,Width=360,Height=480,InsetLeft=8,InsetTop=8,InsetRight=8,InsetBottom=8 };
                double wantX=direction.Contains("Left") ? peer.VisibleLeft-8 : peer.VisibleRight+8;
                double wantY=direction.Contains("Top") ? peer.VisibleTop-8 : peer.VisibleBottom+8;
                double dx=direction.Contains("Left") ? wantX-anchor.Left+3 : direction.Contains("Right") ? wantX-anchor.Right+3 : 0;
                double dy=direction.Contains("Top") ? wantY-anchor.Top+3 : direction.Contains("Bottom") ? wantY-anchor.Bottom+3 : 0;
                Native.Rect raw=Draft(anchor,dx,dy,1,work,direction);
                var snap=new CompanionResizeSnap(own,new[]{peer},anchor,1,work,direction);
                Native.Rect result=snap.Apply(raw,0,false);
                // Some requested top/left edges would violate minimum size;
                // allowed edges must still match, forbidden targets stay bounded.
                check(Valid(result,work,1),"negative-screen edge matching stays within bounds "+direction);
                check(!direction.Contains("Right") || Math.Abs(result.Right-wantX)<.6,"dragged right edge aligns with visible peer edge "+direction);
                check(!direction.Contains("Bottom") || Math.Abs(result.Bottom-wantY)<.6,"dragged bottom edge aligns with visible peer edge "+direction);
            }
            {
                Native.Rect anchor=Rect(100,100,400,800); var work=new System.Drawing.Rectangle(0,0,1300,1000);
                CardPeer own=new CardPeer{InsetLeft=8,InsetTop=8,InsetRight=8,InsetBottom=8};
                CardPeer folded=new CardPeer{Left=150,Top=100,Width=440,Height=94,InsetLeft=8,InsetTop=8,InsetRight=8,InsetBottom=8};
                var snap=new CompanionResizeSnap(own,new[]{folded},anchor,1,work,"BottomRight");
                Native.Rect raw=Draft(anchor,42,-705,1,work,"BottomRight"),result=snap.Apply(raw,0,false);
                check(result.Bottom-result.Top>=360 && !snap.HeightSnapped,"folded peer cannot force todo below minimum height");
                CardPeer huge=new CardPeer{Left=100,Top=100,Width=1600,Height=1700};
                snap=new CompanionResizeSnap(own,new[]{huge},anchor,1,work,"BottomRight");
                raw=Draft(anchor,1200,900,1,work,"BottomRight");result=snap.Apply(raw,0,false);
                check(Valid(result,work,1) && !snap.WidthSnapped && !snap.HeightSnapped,"out-of-range width/height targets are rejected before snapping");
                snap=new CompanionResizeSnap(own,new CardPeer[0],anchor,1,work,"BottomRight");
                check(Same(raw,snap.Apply(raw,0,false)),"no companion leaves resize geometry untouched");
                CardPeer far=new CardPeer{Left=4000,Top=4000,Width=500,Height=800};
                snap=new CompanionResizeSnap(own,new[]{far},anchor,1,work,"BottomRight");
                check(Same(raw,snap.Apply(raw,0,false)) && !snap.WidthSnapped && !snap.HeightSnapped,"far-away card does not attract resize");
                CardPeer peer=new CardPeer{Left=250,Top=180,Width=440,Height=700,InsetLeft=8,InsetTop=8,InsetRight=8,InsetBottom=8};
                snap=new CompanionResizeSnap(own,new[]{peer},anchor,1,work,"Right");
                raw=Draft(anchor,43,0,1,work,"Right");result=snap.Apply(raw,0,false);
                check(result.Right-result.Left==440 && snap.WidthSnapped,"matching size captures near the line");
                raw=Draft(anchor,69,0,1,work,"Right");result=snap.Apply(raw,100,false);
                check(result.Right-result.Left==440,"resize has the same short detent as movement");
                result=snap.Apply(raw,250,false);
                check(Same(result,raw) && !snap.WidthSnapped,"deliberate resizing releases after the detent");
                // A narrower height can make a previously held width illegal.
                // It must release rather than repeatedly snap/clamp each frame.
                peer=new CardPeer{Left=200,Top=100,Width=540,Height=700,InsetLeft=8,InsetTop=8,InsetRight=8,InsetBottom=8};
                snap=new CompanionResizeSnap(own,new[]{peer},anchor,1,work,"BottomRight");
                raw=Draft(anchor,143,-80,1,work,"BottomRight"); result=snap.Apply(raw,0,false);
                check(snap.WidthSnapped && result.Right-result.Left==540,"corner resize initially captures a feasible width");
                raw=Draft(anchor,143,-300,1,work,"BottomRight"); result=snap.Apply(raw,100,false);
                check(Valid(result,work,1) && !snap.WidthSnapped,"aspect constraint invalidates a held width without snap/clamp oscillation");
                // A tiny movement followed by mouse-up at the same raw rectangle
                // must keep the final snapped size, not jump back to the draft.
                snap=new CompanionResizeSnap(own,new[]{peer},anchor,1,work,"Right");
                raw=Draft(anchor,143,0,1,work,"Right"); Native.Rect first=snap.Apply(raw,0,false);
                check(Same(first,snap.Apply(raw,20,false)),"re-sampling the release retains snapped size");
            }
            Random random=new Random(54053);
            for(int i=0;i<200;i++)
            {
                double scale=new[]{1.0,1.25,1.5,1.75,2.0}[i%5],g=Math.Round(8*scale);
                var work=System.Drawing.Rectangle.FromLTRB(-2000,-1000,-2000+(int)(1920*scale),-1000+(int)(1080*scale));
                Native.Rect anchor=Rect(work.Left+random.Next(0,800)*scale,work.Top+random.Next(0,200)*scale,400*scale,700*scale);
                string direction=directions[i%8];
                CardPeer own=new CardPeer{InsetLeft=g,InsetTop=g,InsetRight=g,InsetBottom=g};
                CardPeer peer=new CardPeer{Left=work.Left+random.Next(0,1200)*scale,Top=work.Top+random.Next(0,600)*scale,
                    Width=random.Next(220,1000)*scale,Height=random.Next(94,1500)*scale,InsetLeft=g,InsetTop=g,InsetRight=g,InsetBottom=g};
                Native.Rect raw=Draft(anchor,random.Next(-500,800)*scale,random.Next(-700,800)*scale,scale,work,direction);
                var snap=new CompanionResizeSnap(own,new[]{peer},anchor,scale,work,direction);
                Native.Rect result=snap.Apply(raw,0,false);
                check(Valid(result,work,scale),"seeded resize preserves bounds and ratio #"+i);
            }
        }
        static bool Same(Native.Rect a,Native.Rect b) { return a.Left==b.Left && a.Top==b.Top && a.Right==b.Right && a.Bottom==b.Bottom; }
        static bool Valid(Native.Rect r,System.Drawing.Rectangle work,double scale)
        { return r.Left>=work.Left && r.Top>=work.Top && r.Right<=work.Right && r.Bottom<=work.Bottom &&
            r.Right-r.Left>=Math.Min(320*scale,work.Width)-1 && r.Bottom-r.Top>=Math.Min(360*scale,work.Height)-1 &&
            r.Right-r.Left<=Math.Min(900*scale,work.Width)+1 && r.Bottom-r.Top<=Math.Min(1300*scale,work.Height)+1 &&
            r.Right-r.Left<=Math.Max(Math.Min(320*scale,work.Width),Math.Round((r.Bottom-r.Top)*.8))+1; }
    }
}
