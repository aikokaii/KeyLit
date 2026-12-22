using System;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace KeyLit {
    sealed class Keyboard : FrameworkElement {
        static Color Tone(int rgb,byte a) {return Color.FromArgb(a,(byte)(rgb>>16),(byte)(rgb>>8),(byte)rgb);}
        static SolidColorBrush Brush(int rgb,byte a=255) {return new SolidColorBrush(Tone(rgb,a));}
        static Pen Line(int rgb, byte a, double w) {return new Pen(Brush(rgb,a),w);}
        static readonly Typeface font=new Typeface(new FontFamily("Segoe UI"),FontStyles.Normal,FontWeights.SemiBold,FontStretches.Normal);
        static void Round(DrawingContext d, Brush fill, Pen edge, double x,double y, double w,double h,double r) {
            d.DrawRoundedRectangle(fill,edge,new Rect(x,y,w,h),r,r);
        }
        const double U=34.5, V=26.2, X=64.4, Y=14;
        const double Length=19.3;
        int[] palette;
        readonly SolidColorBrush[,] tint=new SolidColorBrush[4,4];
        readonly GradientStop[] halo=new GradientStop[4];
        DrawingGroup neutral;
        DrawingGroup[] parts;
        double[] opacity={1,1,1,1};
        public Keyboard(){Width=796;Height=180;IsHitTestVisible=false;}
        public void ShowColors(int[] colors, int[] frame,int brightness) {
            if(palette==null) {
                palette=new int[4];
                neutral=Draw(-1);
                parts=new DrawingGroup[4];
                for(int i=0;i<4;i++){
                    for(int j=0;j<4;j++)tint[i,j]=Brush(0);
                    parts[i]=Draw(i);
                    palette[i]=-1;
                }
            }
            for(int i=0;i<4;i++) {
                int raw=frame==null?colors[i]:frame[i];
                int high=Max(raw);
                int c=high==0?0:(((raw>>16)*255/high)<<16)|((((raw>>8)&255)*255/high)<<8)|((raw&255)*255/high);
                if(palette[i]!=c){
                    palette[i]=c;
                    halo[i].Color=Tone(c,82);
                    tint[i,0].Color=Tone(c,45);tint[i,1].Color=Tone(c,198);
                    tint[i,2].Color=Tone(c,110);tint[i,3].Color=Tone(c,255);
                }
                double strength=high/255.0*(frame==null?brightness*.01:1);
                opacity[i]=Math.Min(1,Math.Pow(strength,.63)*1.09);
            }
            InvalidateVisual();
        }
        static int Max(int c) { return Math.Max((c>>16)&255, Math.Max((c>>8)&255,c&255));}
        DrawingGroup Draw(int zone) {
            var g=new DrawingGroup();
            using(var d=g.Open()) {
                if(zone<0) {
                    Round(d,Brush(0x090A0D),Line(0x575F73,85,1),X-8,Y-6,Length*U+16,6*V+8,9);
                } else {
                    var glow=new RadialGradientBrush(Tone(palette[zone],82),Tone(palette[zone],0));
                    halo[zone]=glow.GradientStops[0];
                    d.DrawRectangle(glow,null,new Rect(X+(zone*.25-.16)*Length*U,-8,Length*U*.57,194));
                }
                Row(d,zone,0,0,"Esc:1.25 F1 F2 F3 F4 F5 F6 F7 F8 F9 F10 F11 F12 Ins Del:0.75");
                Row(d,zone,1,0,"~ 1 2 3 4 5 6 7 8 9 0 - + ←:2");
                Row(d,zone,2,0,@"Tab:1.5 Q W E R T Y U I O P [ ] \:1.5");
                Row(d,zone,3,0,"Caps:1.8 A S D F G H J K L ; ' Enter:2.2");
                Row(d,zone,4,0,"Shift:2 Z X C V B N M , . / Shift ↑ End");
                Row(d,zone,5,0,"Ctrl:1.25 Fn ⊞ Alt _:5.5 Alt Ctrl:1.25 ← ↓ →");
                Row(d,zone,0,15.30,"Prt ScL Pause Home");
                Row(d,zone,1,15.30,"Num / × −");
                Row(d,zone,2,15.30,"7 8 9 +");
                Row(d,zone,3,15.30,"4 5 6 ↵");
                Row(d,zone,4,15.30,"1 2 3 PgUp");
                Row(d,zone,5,15.30,"0:2 . PgDn");
            }
            if(zone<0)g.Freeze();return g;
        }
        void Row(DrawingContext d,int part,int row,double pos,string keys) {
            foreach(string slot in keys.Split(' ')) {
                string[] pair=slot.Split(':');string label=pair[0];
                double units=pair.Length==1?1:double.Parse(pair[1],CultureInfo.InvariantCulture);
                double x=X+U*pos,y=Y+V*row,w=U*units-3.6,h=V-3.5;
                int zone=Math.Min(3,(int)((pos+units*.5)*4/Length));
                pos+=units;
                if(part!=-1 && part!=zone)continue;
                bool fg=part>=0;
                int c=fg?palette[part]:0x70798C;
                Round(d,fg?tint[part,0]:Brush(0x181B23),fg?new Pen(tint[part,1],1.04):Line(c,55,1.04),x,y,w,h,3.7);
                if(fg) {
                    d.DrawLine(new Pen(tint[part,2],1.25),new Point(x+4,y+h+.4),new Point(x+w-4,y+h+.4));
                    Round(d,Brush(0x0A0E1A,116),null,x+1.3,y+1.2,w-2.6,h-2.6,2.8);
                }
                var ink=fg?tint[part,3]:Brush(0x454B56);
                if(label=="_") {
                    Round(d,ink,null,x+w/2-14,y+h*.60,28,1.4,.7);
                    continue;
                }
                var text=new FormattedText(label,CultureInfo.InvariantCulture,FlowDirection.LeftToRight,font,label.Length>1?9:11.5,ink,VisualTreeHelper.GetDpi(this).PixelsPerDip);
                d.DrawText(text,new Point(x+(w-text.Width)*.5,y+(h-text.Height)*.5-.5));
            }
        }
        protected override void OnRender(DrawingContext d) {
            if(neutral==null)return;
            d.DrawDrawing(neutral);
            for(int i=0;i<4;i++){d.PushOpacity(opacity[i]);d.DrawDrawing(parts[i]);d.Pop();}
        }
    }
    static class Art {
        public static byte[] Png(Visual v,int w,int h,double scale) {
            var render=new RenderTargetBitmap((int)(w*scale),(int)(h*scale),96*scale,96*scale,PixelFormats.Pbgra32);
            render.Render(v);
            PngBitmapEncoder e=new PngBitmapEncoder();e.Frames.Add(BitmapFrame.Create(render));
            using(var m=new MemoryStream()) {e.Save(m);return m.ToArray();}
        }
        public static void SaveIcon(string path) {
            var v=new DrawingVisual();
            using(var d=v.RenderOpen()) {
                d.DrawRoundedRectangle(new SolidColorBrush(Color.FromRgb(198,248,119)),null,new Rect(3,3,122,122),33,33);
                var pen=new Pen(new SolidColorBrush(Color.FromRgb(19,30,13)),11){StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round};
                int[] lengths={10,26,41,17,29};
                for(int i=0;i<5;i++) d.DrawLine(pen,new Point(24+20*i,64-lengths[i]),new Point(24+20*i,64+lengths[i]));
            }
            var sizes=new[]{16,24,32,48,64,128,256};
            using(var f=new BinaryWriter(File.Create(path))) {
                f.Write((short)0);f.Write((short)1);f.Write((short)sizes.Length);
                int offset=6+16*sizes.Length;
                var data=new byte[sizes.Length][];
                for(int i=0;i<sizes.Length;i++){
                    int sz=sizes[i];data[i]=Png(v,128,128,sz/128.0);
                    f.Write((byte)sz);f.Write((byte)sz);f.Write((short)0);f.Write((short)1);f.Write((short)32);
                    f.Write(data[i].Length);f.Write(offset);offset+=data[i].Length;
                }
                foreach(var bytes in data) f.Write(bytes);
            }
        }
    }
}
