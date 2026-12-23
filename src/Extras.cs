using System;
using System.IO;
using System.Linq;
using System.Diagnostics;
using System.Windows;
using System.Windows.Input;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Controls.Primitives;
using WButton=System.Windows.Controls.Button;
using FilePath=System.IO.Path;

namespace KeyLit {
    sealed partial class PanelApp {
        readonly WButton[] sceneKeys=new WButton[Motion.Names.Length];
        readonly Stopwatch previewTime=Stopwatch.StartNew();
        Motion previewFx;
        bool syncing, ready;
        string[] clips=new string[0];
        ComboBox C(string name){return Find<ComboBox>(name);}
        Slider S(string name){return Find<Slider>(name);}
        void Show(string key,bool show){Find<FrameworkElement>(key).Visibility=show?Visibility.Visible:Visibility.Collapsed;}
        static readonly int[][] accents={
            new[]{0xC6F877,0xC6F877,0xC6F877,0xC6F877},
            new[]{0x22EBE1,0x5491FF,0xA46BFF,0xFF54AF},new[]{0x775092,0xAF6DCA,0xE198EC,0xB478EA},
            new[]{0x00D6CC,0x21C9E8,0x49ACF5,0x7D82FF},new[]{0xFF526B,0xFFF57C,0x4DE892,0x7493FF},
            new[]{0x505769,0xffed80,0xffca55,0x505769},new[]{0xC390FA,0xee76b6,0xF2B675,0x5AE1E0},
            new[]{0x9280FF,0x707CFF,0x88CAFF,0x68FAE1},new[]{0xD76C9A,0xf1755e,0xFFAB63,0xffda93},
            new[]{0x44D8E1,0xA877EC,0xe8ee57,0xff639c},new[]{0xe44451,0x3BDA82,0xf8c63e,0x5c93ff},
            new[]{0xE4EEFF,0xACC2DC,0x678296,0x45515e},new[]{0x297497,0x3AE8D8,0x3AE8D8,0x297497},
            new[]{0x32cd91,0xCED961,0xffa56a,0xf85e50},new[]{0xe3e8f8,0xb989ec,0xff63a7,0x5de7ed}};
        public void Launch(Command c) {
            if(c.Profile!=null) Apply(c.Profile);
            if(c.Hidden||c.Profile!=null)Window.ContentRendered+=delegate {
                if(c.Hidden&&Window.IsVisible)B("Tray").RaiseEvent(new RoutedEventArgs(WButton.ClickEvent));
                if(c.Profile!=null&&!player.Running)B("Start").RaiseEvent(new RoutedEventArgs(WButton.ClickEvent));
            };
        }
        void SetupExtras(){
            var list=Find<StackPanel>("SceneList");
            for(int i=0;i<sceneKeys.Length;i++){
                int ix=i;
                var b=new WButton {Padding=new Thickness(0),Height=32,Margin=new Thickness(0,1,0,1),ToolTip=Motion.Tips[i]};
                var row=new StackPanel{Orientation=Orientation.Horizontal,Width=160,Margin=new Thickness(8,0,0,0)};
                for(int k=0;k<4;k++) row.Children.Add(new Rectangle{Width=4,Height=i==0?new[]{6,14,10,17}[k]:13,RadiusX=1.5,RadiusY=1.5,Margin=new Thickness(0,0,2,0),Fill=Hex(accents[i][k]),VerticalAlignment=VerticalAlignment.Center});
                row.Children.Add(new TextBlock{Text=Motion.Names[i],FontSize=14,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(10,0,0,0)});
                System.Windows.Automation.AutomationProperties.SetName(b,Motion.Names[i]);
                b.Content=row;b.Click+=delegate {SelectScene(ix);};
                list.Children.Add(b);sceneKeys[i]=b;
                if(ix==0||ix==13)list.Children.Add(new Rectangle{Height=1,Margin=new Thickness(8,5,8,5),Fill=BrushOf("#343842")});
            }
            C("Direction").ItemsSource=new[]{"Left","Right"};
            C("Swipe").ItemsSource=new[]{"Change","Fill"};
            C("Swipe").SelectionChanged+=delegate {Adjust();};
            C("Direction").SelectionChanged+=delegate {Adjust();};
            Find<CheckBox>("Black").Click+=delegate {Adjust();};
            foreach(string key in new[]{"Speed","Boost","Fps"})S(key).ValueChanged+=delegate {Adjust();};
            B("Profiles").Click+=delegate {Try(Profiles);};
            B("Global").Click+=delegate {Choose(-1);};
            B("ImportClip").Click+=delegate{Try(delegate{
                var file=PickFile(false,"");if(file==null)return;
                var clip=Library.ParseClip(Library.Read(file));
                if(clip.name=="Custom effect")clip.name=FilePath.GetFileNameWithoutExtension(file);
                string path=Library.SafeName(clip.name,true);
                if(File.Exists(path)&&!Yes("Replace effect "+clip.name+"?"))return;
                Library.Save(path,Library.Text(clip));opt.Track=clip;LoadClips();
            });};
            B("ExportClip").Click+=delegate{Try(delegate{
                string f=PickFile(true,"KeyLit effect");if(f!=null)Library.Save(f,Library.Text(opt.Track));
            });};
            B("RemoveClip").Click+=delegate{Try(delegate{
                int i=C("Tracks").SelectedIndex-1;
                if(i<0||i>=clips.Length||!Yes("Delete effect "+opt.Track.name+" from the local library?"))return;
                File.Delete(clips[i]);opt.Track=Clip.Example();LoadClips();
            });};
            C("Tracks").SelectionChanged+=delegate{
                if(syncing)return;
                int i=C("Tracks").SelectedIndex;
                Try(delegate{
                    if(i==0)opt.Track=Clip.Example();
                    else if(i>0&&i<=clips.Length)opt.Track=Library.ParseClip(Library.Read(clips[i-1]));
                    TrackDetail();
                });
            };
            Window.PreviewKeyDown+=delegate(object sender,KeyEventArgs e){
                if(!player.Running||opt.Scene!=12)return;
                int key=(int)e.Key;
                int z=key>=(int)Key.NumPad0 && key<=(int)Key.Divide?3:1;
                string typed=e.Key.ToString();
                if(typed.Length==1) {
                    if("QWERASDFZXC".Contains(typed))z=0;
                    else if("TYUIGHJKVBNM".Contains(typed))z=1;
                    else z=2;
                }else if(e.Key==Key.Enter||e.Key==Key.Back||e.Key==Key.OemSemicolon)z=2;
                else if(e.Key==Key.Tab||e.Key==Key.LeftShift||e.Key==Key.LeftCtrl)z=0;
                Activity.Local(z);
            };
            ready=true;LoadClips();
        }
        void SelectScene(int f){
            if(!ready)return;
            opt.Scene=f;syncing=true;
            for(int i=0;i<sceneKeys.Length;i++) {
                bool selected=i==f;
                sceneKeys[i].Background=BrushOf(selected?"#2B3724":"Transparent");
                sceneKeys[i].Foreground=BrushOf(selected?Lime:"#D7DCE4");
                sceneKeys[i].BorderBrush=BrushOf(selected?"#84A65D":"Transparent");
            }
            Show("MusicPane",f==0);Show("RGBPane",f!=0);
            T("FxTitle").Text=Motion.Names[f];T("FxHelp").Text=Motion.Tips[f];
            Show("SpeedRow",Motion.WithSpeed(f));Show("DirectionRow",Motion.Directional(f));
            Show("SweepRow",f==7||f==8);Show("AmbientRow",f==6);Show("ClipRow",f==14);
            Show("FixedRow",f==1||f==13);
            S("Speed").Maximum=Motion.MaxSpeed(f);S("Speed").Value=Math.Min(opt.Speed,Motion.MaxSpeed(f));
            S("Fps").Value=opt.Rate;S("Boost").Value=opt.Boost;
            C("Direction").SelectedIndex=opt.Direction;C("Swipe").SelectedIndex=opt.Swipe;
            Find<CheckBox>("Black").IsChecked=opt.Clear;
            bool use=Motion.UsesColor(f);
            palette.IsEnabled=use;B("Global").IsEnabled=use;
            foreach(var c in chips)c.IsEnabled=use;
            T("SwatchHint").Text=use?"Select a zone or use the bar to set all four colors.":"This effect sets its own colors.";
            T("FixedNote").Text=f==13?"Color scale at 34, 50, 66 and 82 °C.":"Use HEX, RGB or the color picker to edit a zone.";
            syncing=false;
            Adjust();UpdateColors();ResetPreview();Button(player.Running);
            if(!player.Running)Idle();
        }
        void Adjust(){
            if(syncing||!ready)return;
            if(Motion.WithSpeed(opt.Scene))opt.Speed=(int)S("Speed").Value;
            opt.Rate=(int)S("Fps").Value;opt.Boost=(int)S("Boost").Value;
            opt.Direction=Math.Max(0,C("Direction").SelectedIndex);opt.Swipe=Math.Max(0,C("Swipe").SelectedIndex);
            opt.Clear=Find<CheckBox>("Black").IsChecked==true;
            Show("Black",opt.Swipe==1);
            T("SpeedName").Text=opt.Scene==11?"Fade delay":"Speed";
            T("SpeedValue").Text=opt.Scene==11?(20/opt.Speed)+" s":opt.Speed+" / "+Motion.MaxSpeed(opt.Scene);
            T("FpsText").Text=opt.Rate+" FPS";T("BoostText").Text=opt.Boost+"%";
        }
        void Fixed(){
            if(!ready)return;
            var panel=Find<UniformGrid>("FixedPreview");panel.Children.Clear();
            for(int i=0;i<4;i++){
                int c=opt.Scene==13?Motion.Thermal(34+i*16):opt.Current[i];
                var b=new Border {CornerRadius=new CornerRadius(7),Background=Hex(c),Margin=new Thickness(2,0,2,0)};
                b.Child=new TextBlock{Text=opt.Scene==13?(34+i*16)+"°":"#"+c.ToString("X6"),FontSize=12,Foreground=Contrast(c),FontWeight=FontWeights.SemiBold,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};
                panel.Children.Add(b);
            }
        }
        void ResetPreview(){if(previewFx!=null)previewFx.Dispose();previewFx=new Motion();previewTime.Restart();Fixed();}
        void Preview(){
            if(!ready||opt.Scene==0)return;
            if(previewFx==null)ResetPreview();
            var rgb=previewFx.Tick(opt,opt.Scene,previewTime.ElapsedMilliseconds,true);
            board.ShowColors(opt.Current,rgb,opt.Brightness);
        }
        void CopySettings(Options o){
            opt.Palette=o.Palette;opt.Custom=o.Custom;opt.Brightness=o.Brightness;opt.Source=o.Source;opt.Style=o.Style;
            opt.Selection=o.Selection;opt.Sensitivity=o.Sensitivity;opt.Speed=o.Speed;opt.Direction=o.Direction;
            opt.Swipe=o.Swipe;opt.Clear=o.Clear;opt.Rate=o.Rate;opt.Boost=o.Boost;opt.Track=o.Track;opt.Scene=o.Scene;
        }
        void Apply(Options o){
            CopySettings(o);source.SelectedIndex=opt.Source;palette.SelectedIndex=opt.Palette;
            int a=o.Sensitivity,b=o.Brightness;
            sens.Value=a;light.Value=b;
            UpdateSliders();UpdateFilter();LoadClips();SelectScene(o.Scene);
        }
        void Try(Action act){
            try{act();}catch(Exception e){
                if(testing||smokeTest)throw;
                MessageBox.Show("Could not apply settings.\n"+e.Message,"KeyLit",MessageBoxButton.OK,MessageBoxImage.Warning);
            }
        }
        bool Yes(string s){return MessageBox.Show(s,"KeyLit",MessageBoxButton.YesNo,MessageBoxImage.Question)==MessageBoxResult.Yes;}
        string PickFile(bool save,string name){
            Microsoft.Win32.FileDialog dlg=save?(Microsoft.Win32.FileDialog)new Microsoft.Win32.SaveFileDialog():new Microsoft.Win32.OpenFileDialog();
            dlg.Filter="JSON (*.json)|*.json";dlg.FileName=name;dlg.DefaultExt=".json";dlg.AddExtension=true;
            return dlg.ShowDialog()==true?dlg.FileName:null;
        }
        void TrackDetail(){
            int i=C("Tracks").SelectedIndex;
            B("RemoveClip").IsEnabled=i>=1&&i<=clips.Length;
            T("TrackInfo").Text=opt.Track.effect_steps.Length+(opt.Track.effect_steps.Length==1?" step":" steps")+"  ·  "+(opt.Track.Length/1000.0).ToString("0.##")+" s  ·  "+(opt.Track.should_loop?"Loop":"Play once");
            ResetPreview();if(!player.Running&&opt.Scene==14)Idle();
        }
        void LoadClips(){
            syncing=true;clips=testing?new string[0]:Library.Items(true);
            var labels=clips.Select(p=>FilePath.GetFileNameWithoutExtension(p)).ToList();labels.Insert(0,"Aurora Drift · built-in");
            int i=labels.FindIndex(1,n=>n==opt.Track.name);
            if(i<0&&Library.Text(opt.Track)==Library.Text(Clip.Example()))i=0;
            if(i<0){i=labels.Count;labels.Add(opt.Track.name+" · profile");}
            C("Tracks").ItemsSource=labels;C("Tracks").SelectedIndex=i;syncing=false;TrackDetail();
        }
        void Profiles(){
            var body=new StackPanel();var win=Panel("Lighting profiles",432,body);
            var title=Field(388,"Profile name");title.MaxLength=60;
            var names=new ComboBox{Height=38};
            string[] files=Library.Items(false);
            names.ItemsSource=files.Select(p=>FilePath.GetFileNameWithoutExtension(p)).ToList();
            names.SelectionChanged+=delegate {if(names.SelectedIndex>=0)title.Text=(string)names.SelectedItem;};
            body.Children.Add(Label(files.Length==0?"No saved profiles yet":"Saved profiles"));
            body.Children.Add(names);names.IsEnabled=files.Length>0;if(files.Length>0)names.SelectedIndex=0;
            var row=Row(2);var open=ActionButton("Load",delegate { Try(delegate {
                var o=Library.Parse(Library.Read(files[names.SelectedIndex]));Apply(o);win.Close();
            });},true);
            var del=ActionButton("Delete",delegate {Try(delegate{
                if(!Yes("Delete profile "+names.SelectedItem+"?"))return;
                File.Delete(files[names.SelectedIndex]);win.Close();
            });});
            open.IsEnabled=del.IsEnabled=files.Length>0;row.Children.Add(open);row.Children.Add(del);body.Children.Add(row);
            body.Children.Add(Label("Save current settings as"));body.Children.Add(title);
            var save=ActionButton("Save profile",delegate{Try(delegate{
                string path=Library.SafeName(title.Text,false);
                if(File.Exists(path)&&!Yes("Overwrite profile "+title.Text+"?"))return;
                Library.Save(path,Library.Profile(opt,title.Text.Trim()));win.Close();
            });});save.Margin=new Thickness(0,10,0,8);body.Children.Add(save);
            var backup=Row(2);
            backup.Children.Add(ActionButton("Import JSON",delegate{Try(delegate{
                string p=PickFile(false,"");if(p==null)return;
                Apply(Library.Parse(Library.Read(p)));win.Close();
            });}));
            backup.Children.Add(ActionButton("Export JSON",delegate{Try(delegate{
                string p=PickFile(true,"KeyLit");if(p==null)return;
                Library.Save(p,Library.Profile(opt,FilePath.GetFileNameWithoutExtension(p)));win.Close();
            });}));
            body.Children.Add(backup);
            body.Children.Add(Label("After importing, use Save profile to keep a local copy."));
            if(smokeTest) {
                win.Opacity=0;
                win.Loaded+=delegate{win.Dispatcher.BeginInvoke(new Action(delegate{win.Close();}),System.Windows.Threading.DispatcherPriority.ApplicationIdle);};
            }
            win.ShowDialog();
        }
    }
}
