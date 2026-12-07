using System;
using DeskTools;
namespace DesktopTodo
{
    internal static class SnapAlignmentTests53
    {
        internal static void Run(Action<bool,string> check)
        {
            foreach(double ownScale in new[]{1.0,1.25,1.5,1.75,2.0})
            foreach(double peerScale in new[]{1.0,1.25,1.5,2.0})
            {
                CardPeer peer=new CardPeer { Left=-800, Top=200, Width=300*ownScale+200*peerScale, Height=350*ownScale+180*peerScale,
                    InsetLeft=Math.Round(8*peerScale),InsetTop=Math.Round(8*peerScale),InsetRight=Math.Round(8*peerScale),InsetBottom=Math.Round(8*peerScale) };
                double g=Math.Round(8*ownScale), w=300*ownScale, h=350*ownScale;
                Projection p=peer.Project(g,g,g,g,ownScale);
                MovePeer target=new MovePeer { Name="Companion", X=p.X,Y=p.Y,Width=p.Width,Height=p.Height,GapX=p.GapX,GapY=p.GapY };
                double x,y;
                MoveSnap snap=new MoveSnap(new[]{target},0,0,w/ownScale,h/ownScale);
                snap.Apply(p.X+3,p.Y+3,0,false,out x,out y);
                check(Math.Abs(x*ownScale+g-peer.VisibleLeft)<.01 && Math.Abs(y*ownScale+g-peer.VisibleTop)<.01,
                    "visible left/top align at DPI "+ownScale+"/"+peerScale);
                snap=new MoveSnap(new[]{target},0,0,w/ownScale,h/ownScale);
                snap.Apply(p.X+p.Width-w/ownScale+3,p.Y+p.Height-h/ownScale+3,0,false,out x,out y);
                check(Math.Abs(x*ownScale+w-g-peer.VisibleRight)<.01 && Math.Abs(y*ownScale+h-g-peer.VisibleBottom)<.01,
                    "different-sized visible right/bottom align at DPI "+ownScale+"/"+peerScale);
                snap=new MoveSnap(new[]{target},0,0,w/ownScale,h/ownScale);
                snap.Apply(p.X+p.Width+p.GapX+3,p.Y+3,0,false,out x,out y);
                check(Math.Abs(x*ownScale+g-peer.VisibleRight-16*ownScale)<.01 && Math.Abs(y*ownScale+g-peer.VisibleTop)<.01,
                    "adjacent cards retain 16-DIP visible gap at DPI "+ownScale+"/"+peerScale);
                snap.Apply(p.X+p.Width+p.GapX+29,p.Y+29,100,false,out x,out y);
                check(snap.Horizontal!=null && snap.Vertical!=null,"short detent holds both axes "+ownScale+"/"+peerScale);
                snap.Apply(p.X+p.Width+p.GapX+29,p.Y+29,250,false,out x,out y);
                check(snap.Horizontal==null && snap.Vertical==null,"deliberate movement releases both axes "+ownScale+"/"+peerScale);
                snap.Apply(p.X+1,p.Y+1,260,true,out x,out y);
                check(x==p.X+1 && y==p.Y+1 && snap.Horizontal==null && snap.Vertical==null,"Alt bypass preserves raw pointer geometry "+ownScale+"/"+peerScale);
            }
            CardPeer asymmetric=new CardPeer { Left=100,Top=-900,Width=600,Height=180,InsetLeft=11,InsetTop=17,InsetRight=14,InsetBottom=13 };
            Projection a=asymmetric.Project(5,9,7,4,1.25);
            check(a.X*1.25+5==111 && a.Y*1.25+9==-883 &&
                (a.X+a.Width)*1.25-7==686 && (a.Y+a.Height)*1.25-4==-733,"asymmetric gutters and negative coordinates use actual visible edges");
            check(CrossAppCards.Eligible(2,2,"anything","",true,false,false),"explicit pane marker is recognized");
            check(!CrossAppCards.Eligible(2,2,"anything","",false,false,false),"hidden pane excluded");
            check(!CrossAppCards.Eligible(2,2,"anything","",true,true,false),"minimized pane excluded");
            check(!CrossAppCards.Eligible(2,2,"anything","",true,false,true),"cloaked virtual-desktop pane excluded");
            check(!CrossAppCards.Eligible(1,2,"HwndWrapper[x]","Box · DeskShelf",true,false,false),"wrong marker cannot masquerade as another app");
            check(CrossAppCards.Eligible(0,2,"HwndWrapper[x]","Box · DeskShelf",true,false,false),"legacy shelf collection supported");
            check(!CrossAppCards.Eligible(0,2,"HwndWrapper[x]","DeskShelf 设置",true,false,false),"shelf settings dialog excluded");
            check(CrossAppCards.Eligible(0,1,"HwndWrapper[x]","DeskTodo",true,false,false),"legacy todo main card supported");
            check(!CrossAppCards.Eligible(0,1,"HwndWrapper[x]","DeskTodo 提醒",true,false,false),"reminder popup excluded");
            check(CrossAppCards.ValidInsets(300,200,8,8,8,8) && !CrossAppCards.ValidInsets(300,200,-1,8,8,8) &&
                !CrossAppCards.ValidInsets(300,200,200,8,8,8) && !CrossAppCards.ValidInsets(10,10,8,8,8,8),"invalid shared geometry rejected");
            double freeX,freeY;
            MoveSnap empty=new MoveSnap(new MovePeer[0],0,0,300,400);
            empty.Apply(-1100,-800,0,false,out freeX,out freeY);
            check(freeX==-1100 && freeY==-800,"no companion leaves motion unchanged");
            MoveSnap distant=new MoveSnap(new[]{new MovePeer{Name="Far",X=500,Y=300,Width=360,Height=420}},0,0,300,350);
            distant.Apply(503,1700,0,false,out freeX,out freeY);
            check(freeX==503 && freeY==1700,"unrelated distant rows do not attract the moving window");
        }
    }
}

