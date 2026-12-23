using System;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Globalization;
using WButton=System.Windows.Controls.Button;

namespace KeyLit {
    sealed partial class PanelApp {
        Window Panel(string title,int width,StackPanel body) {
            var w=new Window {Owner=Window,Title=title,ShowInTaskbar=false,WindowStyle=WindowStyle.None,
                ResizeMode=ResizeMode.NoResize,WindowStartupLocation=WindowStartupLocation.CenterOwner,
                Width=width,SizeToContent=SizeToContent.Height,Background=BrushOf("#191C22"),Foreground=Brushes.White,
                FontFamily=new FontFamily("Segoe UI"),FontSize=14};
            w.Resources.MergedDictionaries.Add(Window.Resources);
            var container=new StackPanel();
            var top=new Grid {Margin=new Thickness(0,0,0,18),Background=Brushes.Transparent};
            top.Children.Add(new TextBlock {Text=title,FontSize=18,FontWeight=FontWeights.SemiBold});
            var close=new WButton {Content="×",Width=30,Height=28,Padding=new Thickness(0),FontSize=17,HorizontalAlignment=HorizontalAlignment.Right};
            close.Click+=delegate{w.Close();};
            top.Children.Add(close);
            top.MouseLeftButtonDown+=delegate{w.DragMove();};
            container.Children.Add(top);container.Children.Add(body);
            w.Content=new Border {Background=w.Background,Child=container,BorderBrush=BrushOf("#545C66"),BorderThickness=new Thickness(1),Padding=new Thickness(21)};
            w.PreviewKeyDown+=delegate(object s,KeyEventArgs e){if(e.Key==Key.Escape)w.Close();};
            return w;
        }
        static TextBox Field(int width,string label) {
            var f=new TextBox{Width=width,Height=34,Padding=new Thickness(6,3,6,3),VerticalContentAlignment=VerticalAlignment.Center,Background=BrushOf("#11151B"),BorderBrush=BrushOf("#434952"),Foreground=Brushes.White,CaretBrush=Brushes.White,ToolTip=label};
            System.Windows.Automation.AutomationProperties.SetName(f,label);
            f.GotKeyboardFocus+=delegate{f.SelectAll();};
            return f;
        }
        static Brush Contrast(int c) {
            return ((c>>16)*.269+((c>>8)&255)*.62+(c&255)*.111)>139?BrushOf("#111821"):Brushes.White;
        }
        static WButton ActionButton(string label,Action act,bool primary=false) {
            var b=new WButton {Content=label,Height=36,Margin=new Thickness(3,0,3,0)};
            if(primary){b.Background=BrushOf(Lime);b.BorderBrush=b.Background;b.Foreground=BrushOf("#141D08");}
            b.Click+=delegate {act();};return b;
        }
        static System.Windows.Controls.Primitives.UniformGrid Row(int n) {
            return new System.Windows.Controls.Primitives.UniformGrid{Columns=n,Rows=1,Margin=new Thickness(-3,12,-3,0)};
        }
        static TextBlock Label(string title) {return new TextBlock {Text=title,FontSize=13,Foreground=BrushOf("#B4BDCA"),Margin=new Thickness(0,9,0,5)};}
        void Choose(int zone) {
            var original=(int[])opt.Current.Clone();int prev=opt.Palette;var priorCustom=opt.Custom;
            int start=original[Math.Max(0,zone)],chosen=start;
            double h,s,v;ColorMath.Split(start,out h,out s,out v);
            var stack=new StackPanel();var w=Panel(zone<0?"All zones":"Color for zone "+(zone+1),396,stack);
            var square=new Grid{Height=176,Cursor=Cursors.Cross,ClipToBounds=true};
            var sv=new LinearGradientBrush(Colors.White,Colors.Red,0);
            square.Background=sv;
            square.Children.Add(new Rectangle{Fill=new LinearGradientBrush(Colors.Transparent,Colors.Black,90)});
            var marker=new Ellipse{Width=15,Height=15,StrokeThickness=2.5,Stroke=Brushes.White,
                HorizontalAlignment=HorizontalAlignment.Left,VerticalAlignment=VerticalAlignment.Top,IsHitTestVisible=false,
                Effect=new System.Windows.Media.Effects.DropShadowEffect{BlurRadius=4,ShadowDepth=0,Opacity=.95}};
            square.Children.Add(marker);stack.Children.Add(square);
            var spectrum=new LinearGradientBrush {StartPoint=new Point(0,0),EndPoint=new Point(1,0)};
            for(int i=0;i<=6;i++)spectrum.GradientStops.Add(new GradientStop(Hex(ColorMath.HSV(i*60,1,1)).Color,i/6.0));
            var hue=new Grid {Height=21,Margin=new Thickness(0,12,0,3),Background=spectrum,Cursor=Cursors.Hand,ClipToBounds=true};
            var bar=new Border {BorderBrush=Brushes.White,BorderThickness=new Thickness(2),Width=8,HorizontalAlignment=HorizontalAlignment.Left};
            hue.Children.Add(bar);stack.Children.Add(hue);
            var fields=new StackPanel {Orientation=Orientation.Horizontal};
            var input=new TextBox[4];
            for(int i=0;i<4;i++){
                string key=new[]{"HEX","R","G","B"}[i];
                var group=new StackPanel{Margin=new Thickness(i==0?0:8,0,0,0)};
                group.Children.Add(Label(key));input[i]=Field(i==0?118:70,key);group.Children.Add(input[i]);fields.Children.Add(group);
            }
            stack.Children.Add(fields);
            var colors=Row(2);
            var cancel=ActionButton("Original",delegate{});
            var current=ActionButton("Selected",delegate{});
            colors.Children.Add(cancel);colors.Children.Add(current);stack.Children.Add(colors);
            cancel.Background=Hex(start);cancel.Foreground=Contrast(start);
            cancel.ToolTip="Restore the original color";
            var shortcuts=Row(10);
            var done=ActionButton("Apply",delegate {w.DialogResult=true;},true);done.IsDefault=true;
            bool syncing=false;
            Action<int> paint=delegate(int except){
                syncing=true;
                sv.GradientStops[1].Color=Hex(ColorMath.HSV(h,1,1)).Color;
                marker.Margin=new Thickness(Math.Max(0,s*(square.ActualWidth-15)),Math.Max(0,(1-v)*(square.ActualHeight-15)),0,0);
                bar.Margin=new Thickness(Math.Max(0,h/360*(hue.ActualWidth-8)),0,0,0);
                current.Background=Hex(chosen);current.Foreground=Contrast(chosen);current.Content="#"+chosen.ToString("X6");
                string[] values={"#"+chosen.ToString("X6"),(chosen>>16).ToString(),((chosen>>8)&255).ToString(),(chosen&255).ToString()};
                for(int i=0;i<4;i++) {if(i!=except)input[i].Text=values[i];input[i].BorderBrush=BrushOf("#434952");}
                done.IsEnabled=true;
                if(except!=-2){
                    var next=(int[])original.Clone();
                    for(int i=0;i<4;i++)if(zone<0||zone==i)next[i]=chosen;
                    opt.Custom=next;opt.Palette=5;palette.SelectedIndex=5;UpdateColors();
                }
                syncing=false;
            };
            Action<int> pick=delegate(int c){chosen=c;ColorMath.Split(c,out h,out s,out v);paint(-1);};
            cancel.Click+=delegate{pick(start);};
            current.Click+=delegate {try{Clipboard.SetText("#"+chosen.ToString("X6"));}catch{}};
            current.ToolTip="Copy HEX code";
            foreach(int c in new[]{0xff3b47,0xff8a23,0xffdf36,0x50e775,0x21e5d6,0x277bff,0xa65bff,0xff4ebe,0xffffff,0}){
                int val=c;var b=ActionButton("",delegate{pick(val);});
                b.Height=28;b.Padding=new Thickness(0);b.Background=Hex(c);b.ToolTip="#"+val.ToString("X6");shortcuts.Children.Add(b);
            }
            stack.Children.Add(shortcuts);
            foreach(Grid grid in new[]{square,hue}) {
                var surface=grid;
                Action<Point> edit=delegate(Point p) {
                    double x=Math.Max(0,Math.Min(1,p.X/surface.ActualWidth));
                    if(surface==hue)h=x*360;else {s=x;v=Math.Max(0,Math.Min(1,1-p.Y/surface.ActualHeight));}
                    chosen=ColorMath.HSV(h,s,v);paint(-1);
                };
                surface.MouseLeftButtonDown+=delegate(object sender,MouseButtonEventArgs e){surface.CaptureMouse();edit(e.GetPosition(surface));};
                surface.MouseMove+=delegate(object sender,MouseEventArgs e){if(surface.IsMouseCaptured)edit(e.GetPosition(surface));};
                surface.MouseLeftButtonUp+=delegate{surface.ReleaseMouseCapture();};
            }
            for(int j=0;j<4;j++){
                int k=j;
                input[j].TextChanged+=delegate{
                    if(syncing)return;
                    int c=0;bool ok=true;
                    if(k==0){
                        string raw=input[0].Text.Trim().TrimStart('#');
                        ok=raw.Length==6 && int.TryParse(raw,NumberStyles.HexNumber,CultureInfo.InvariantCulture,out c);
                    } else {
                        for(int i=1;i<4;i++) {
                            byte n;
                            if(!byte.TryParse(input[i].Text,out n))ok=false;
                            c=(c<<8)|n;
                        }
                    }
                    if(!ok) {input[k].BorderBrush=BrushOf("#F57175");done.IsEnabled=false;return;}
                    chosen=c;ColorMath.Split(c,out h,out s,out v);paint(k);
                };
            }
            var bottom=Row(2);bottom.Children.Add(ActionButton("Cancel",delegate {w.Close();}));bottom.Children.Add(done);stack.Children.Add(bottom);
            w.Loaded+=delegate{paint(-2);};
            if(testing||smokeTest){
                w.Dispatcher.BeginInvoke(new Action(delegate{
                    if(zone==1){
                        var holder=(Border)w.Content;holder.UpdateLayout();
                        System.IO.File.WriteAllBytes("picker.png",Art.Png(holder,(int)holder.ActualWidth,(int)holder.ActualHeight,1));
                    }
                    input[0].Text="#F2A145";
                    if(opt.Current[zone<0?3:zone]!=0xf2a145)throw new Exception("Live hex input");
                    input[1].Text="28";if(chosen!=0x1ca145)throw new Exception("RGB field");
                    w.DialogResult=zone<0;
                }),System.Windows.Threading.DispatcherPriority.ApplicationIdle);
                w.Opacity=0;
            }
            bool? applied=w.ShowDialog();
            if(applied!=true){opt.Custom=priorCustom;opt.Palette=prev;palette.SelectedIndex=prev;}
            else pick(chosen);
            UpdateColors();
        }
    }
}
