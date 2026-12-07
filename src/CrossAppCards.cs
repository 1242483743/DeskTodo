using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Threading;

namespace DeskTools
{
    // Only window geometry is shared. No files, task contents, network, timers,
    // cross-process messages or background process scans are used.
    internal sealed class CardPeer
    {
        internal IntPtr Handle;
        internal double Left, Top, Width, Height, InsetLeft, InsetTop, InsetRight, InsetBottom;
        internal double VisibleLeft { get { return Left + InsetLeft; } }
        internal double VisibleTop { get { return Top + InsetTop; } }
        internal double VisibleRight { get { return Left + Width - InsetRight; } }
        internal double VisibleBottom { get { return Top + Height - InsetBottom; } }
        internal Projection Project(double ownLeft, double ownTop, double ownRight, double ownBottom, double scale)
        {
            // Project the peer's visible rectangle into the moving window's
            // outer-rectangle coordinates, including asymmetric/high-DPI gutters.
            return new Projection {
                X = (VisibleLeft - ownLeft) / scale, Y = (VisibleTop - ownTop) / scale,
                Width = (VisibleRight - VisibleLeft + ownLeft + ownRight) / scale,
                Height = (VisibleBottom - VisibleTop + ownTop + ownBottom) / scale,
                GapX = 16 - (ownLeft + ownRight) / scale,
                GapY = 16 - (ownTop + ownBottom) / scale
            };
        }
    }
    internal sealed class Projection { internal double X, Y, Width, Height, GapX, GapY; }
    internal static class CrossAppCards
    {
        const string KindKey = "DeskTools.Card.Kind.v1";
        static readonly string[] Insets = { "DeskTools.Card.Left.v1", "DeskTools.Card.Top.v1", "DeskTools.Card.Right.v1", "DeskTools.Card.Bottom.v1" };
        [StructLayout(LayoutKind.Sequential)] struct Rect { internal int Left, Top, Right, Bottom; }
        delegate bool EnumProc(IntPtr handle, IntPtr arg);
        [DllImport("user32.dll")] static extern bool EnumWindows(EnumProc callback, IntPtr arg);
        [DllImport("user32.dll")] static extern bool EnumChildWindows(IntPtr parent, EnumProc callback, IntPtr arg);
        [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr handle, out Rect rect);
        [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr handle);
        [DllImport("user32.dll")] static extern bool IsWindow(IntPtr handle);
        [DllImport("user32.dll")] static extern bool IsIconic(IntPtr handle);
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr handle, out uint pid);
        [DllImport("user32.dll", CharSet=CharSet.Unicode)] static extern int GetClassName(IntPtr handle, StringBuilder name, int length);
        [DllImport("user32.dll", CharSet=CharSet.Unicode)] static extern int GetWindowText(IntPtr handle, StringBuilder text, int length);
        [DllImport("user32.dll", CharSet=CharSet.Unicode)] static extern IntPtr GetProp(IntPtr handle, string key);
        [DllImport("user32.dll", CharSet=CharSet.Unicode)] static extern bool SetProp(IntPtr handle, string key, IntPtr value);
        [DllImport("user32.dll")] static extern IntPtr SetThreadDpiAwarenessContext(IntPtr context);
        [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr handle, int attribute, out int value, int size);
        internal static bool Eligible(int kind, int expectedKind, string className, string title, bool visible, bool minimized, bool cloaked)
        {
            if (!visible || minimized || cloaked) return false;
            if (kind == expectedKind) return true;
            if (kind != 0 || !className.StartsWith("HwndWrapper[", StringComparison.Ordinal)) return false;
            return expectedKind == 2 ? title.EndsWith(" · DeskShelf", StringComparison.Ordinal) : title == "DeskTodo";
        }
        static string Class(IntPtr handle) { StringBuilder value = new StringBuilder(256); GetClassName(handle, value, value.Capacity); return value.ToString(); }
        static bool Cloaked(IntPtr handle)
        { try { int value; return DwmGetWindowAttribute(handle, 14, out value, 4) == 0 && value != 0; } catch (DllNotFoundException) { return false; } }
        static bool PhysicalRect(IntPtr handle, out Rect rect)
        {
            IntPtr before = SetThreadDpiAwarenessContext(new IntPtr(-4));
            try { return GetWindowRect(handle, out rect); }
            finally { if (before != IntPtr.Zero) SetThreadDpiAwarenessContext(before); }
        }
        internal static bool Alive(CardPeer peer) { return IsWindow(peer.Handle) && IsWindowVisible(peer.Handle) && !IsIconic(peer.Handle); }
        internal static CardPeer ReadOwn(Window window, Border card, double fallbackScale)
        {
            IntPtr handle = new WindowInteropHelper(window).Handle; Rect rect;
            if (handle == IntPtr.Zero || !PhysicalRect(handle, out rect)) return null;
            CardPeer peer = new CardPeer { Handle=handle, Left=rect.Left, Top=rect.Top, Width=rect.Right-rect.Left, Height=rect.Bottom-rect.Top };
            double gutter = Math.Round(8 * fallbackScale);
            peer.InsetLeft=peer.InsetTop=peer.InsetRight=peer.InsetBottom=gutter;
            if (card.IsLoaded && card.ActualWidth > 0 && card.ActualHeight > 0)
            {
                try {
                    Point first = card.PointToScreen(new Point()), last = card.PointToScreen(new Point(card.ActualWidth, card.ActualHeight));
                    double l=first.X-rect.Left, t=first.Y-rect.Top, r=rect.Right-last.X, b=rect.Bottom-last.Y;
                    if (ValidInsets(peer.Width, peer.Height, l,t,r,b)) { peer.InsetLeft=Math.Round(l); peer.InsetTop=Math.Round(t); peer.InsetRight=Math.Round(r); peer.InsetBottom=Math.Round(b); }
                } catch (InvalidOperationException) { }
            }
            return peer;
        }
        internal static bool ValidInsets(double width, double height, double l, double t, double r, double b)
        { return width>0 && height>0 && l>=0 && t>=0 && r>=0 && b>=0 && l<=128 && t<=128 && r<=128 && b<=128 && l+r<width && t+b<height; }
        internal static void Attach(Window window, Border card, int kind)
        {
            bool queued=false, closed=false;
            Action update = delegate {
                if (closed || !window.IsVisible) return;
                CardPeer own = ReadOwn(window, card, 1); if (own == null) return;
                double[] values = { own.InsetLeft, own.InsetTop, own.InsetRight, own.InsetBottom };
                for (int i=0;i<4;i++) { IntPtr value=new IntPtr((int)values[i]+1); if(GetProp(own.Handle,Insets[i])!=value) SetProp(own.Handle,Insets[i],value); }
                if(GetProp(own.Handle,KindKey).ToInt64()!=kind) SetProp(own.Handle,KindKey,new IntPtr(kind));
            };
            Action request = delegate {
                if (closed || queued || window.Dispatcher.HasShutdownStarted) return;
                queued=true; window.Dispatcher.BeginInvoke(DispatcherPriority.Loaded,new Action(delegate { queued=false; update(); }));
            };
            window.Loaded += delegate { request(); }; window.SizeChanged += delegate { request(); };
            card.SizeChanged += delegate { request(); }; window.DpiChanged += delegate { request(); };
            window.IsVisibleChanged += delegate { if(window.IsVisible) request(); };
            window.Closed += delegate { closed=true; };
        }
        internal static List<CardPeer> Discover(string processName, int expectedKind, Func<IntPtr,double> scale)
        {
            HashSet<uint> ids = new HashSet<uint>();
            foreach(Process process in Process.GetProcessesByName(processName)) using(process) { try { ids.Add((uint)process.Id); } catch(InvalidOperationException) { } }
            List<CardPeer> result=new List<CardPeer>(); if(ids.Count==0) return result;
            HashSet<IntPtr> seen=new HashSet<IntPtr>();
            EnumProc visit=delegate(IntPtr handle,IntPtr arg) {
                if(!seen.Add(handle)) return true;
                uint pid; GetWindowThreadProcessId(handle,out pid); if(!ids.Contains(pid)) return true;
                int kind=(int)GetProp(handle,KindKey).ToInt64();
                StringBuilder title=new StringBuilder(256); if(kind==0) GetWindowText(handle,title,title.Capacity);
                if(!Eligible(kind,expectedKind,Class(handle),title.ToString(),IsWindowVisible(handle),IsIconic(handle),Cloaked(handle))) return true;
                Rect rect; if(!PhysicalRect(handle,out rect) || rect.Right<=rect.Left || rect.Bottom<=rect.Top) return true;
                double gutter=Math.Round(8*scale(handle));
                CardPeer peer=new CardPeer { Handle=handle,Left=rect.Left,Top=rect.Top,Width=rect.Right-rect.Left,Height=rect.Bottom-rect.Top,
                    InsetLeft=gutter,InsetTop=gutter,InsetRight=gutter,InsetBottom=gutter };
                long[] inset=new long[4]; for(int i=0;i<4;i++) inset[i]=GetProp(handle,Insets[i]).ToInt64()-1;
                if(ValidInsets(peer.Width,peer.Height,inset[0],inset[1],inset[2],inset[3]))
                { peer.InsetLeft=inset[0]; peer.InsetTop=inset[1]; peer.InsetRight=inset[2]; peer.InsetBottom=inset[3]; }
                result.Add(peer); return true;
            };
            EnumWindows(delegate(IntPtr handle,IntPtr arg) {
                visit(handle,arg); string name=Class(handle);
                if(name=="Progman" || name=="WorkerW") EnumChildWindows(handle,visit,IntPtr.Zero);
                return true;
            },IntPtr.Zero);
            return result;
        }
    }
}

