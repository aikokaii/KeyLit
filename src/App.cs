using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using Forms=System.Windows.Forms;
using FilePath=System.IO.Path;
using WButton=System.Windows.Controls.Button;
using Drawing=System.Drawing;

[assembly: AssemblyTitle("KeyLit")]
[assembly: AssemblyDescription("RGB lighting and music sync for Lenovo LOQ and Legion four-zone keyboards")]
[assembly: AssemblyProduct("KeyLit")]
[assembly: AssemblyVersion(KeyLit.App.ReleaseVersion + ".0")]
[assembly: AssemblyInformationalVersion(KeyLit.App.DisplayVersion)]

namespace KeyLit {
    static class App {
        internal const string ReleaseVersion = "2.2.0";
        internal const string DisplayVersion = ReleaseVersion;

        [STAThread] public static int Main(string[] args) {
            CultureInfo.DefaultThreadCurrentUICulture=CultureInfo.GetCultureInfo("en-US");
            bool check=args.Length==1 && args[0]=="--render";
            bool smoke=args.Length==1 && args[0]=="--smoke";
            try {
                if(args.Length==1&&args[0]=="--icon") {Art.SaveIcon("KeyLit.ico");return 0;}
                if(args.Length==1 && (args[0]=="devices" || args[0]=="--devices")) {
                    var scan=Lights.Detect();
                    Command.Print(scan.Report());
                    return scan.Device==null?3:0;
                }
                var application=new Application();
                if(check) {
                    var ui=new PanelApp(true);
                    ui.Verify();
                    return 0;
                }
                if(smoke) {
                    var test=new PanelApp(false);
                    test.Smoke();
                    return application.Run(test.Window);
                }
                var command=Command.Parse(args);
                if(command.List){Command.Print(string.Join(Environment.NewLine,Motion.Names));return 0;}
                bool first;
                using(var one=new Mutex(true,@"Local\KeyLit.SingleInstance",out first)) {
                    if(!first) {
                        if(command.Profile!=null) {Command.Print("Close the active KeyLit session first.");return 2;}
                        try { using(var evt=EventWaitHandle.OpenExisting(@"Local\KeyLit.Show"))evt.Set(); }
                        catch { MessageBox.Show("KeyLit is already running. Open it from the system tray.","KeyLit"); }
                        return 0;
                    }
                    using(var show=new EventWaitHandle(false,EventResetMode.AutoReset,@"Local\KeyLit.Show")) {
                        var ui=new PanelApp(false);
                        ui.ShowEvent=show;
                        ui.Launch(command);
                        return application.Run(ui.Window);
                    }
                }
            } catch(Exception e) {
                if(check||smoke)File.WriteAllText("render-error.txt",e.ToString());
                else if(args.Length>0)Command.Print(e.Message);
                else MessageBox.Show("KeyLit could not start.\n"+e.Message,"KeyLit");
                return 1;
            }
        }
    }

    sealed partial class PanelApp {
        public readonly Window Window;
        public EventWaitHandle ShowEvent;
        readonly Keyboard board=new Keyboard();
        readonly Options opt=new Options();
        readonly Player player;
        readonly Rectangle[] meters=new Rectangle[5];
        readonly WButton[] chips=new WButton[4], effects=new WButton[Options.StyleNames.Length];
        readonly CheckBox[] filters=new CheckBox[4];
        readonly ComboBox source,palette;
        readonly Slider sens,light;
        readonly DispatcherTimer refresh=new DispatcherTimer();
        readonly bool testing;
        Forms.NotifyIcon tray;
        Drawing.Icon icon;
        bool state, closing, smokeTest;
        Signal prior;
        Detection detected;
        bool scanning;
        const string Lime="#C6F877";
        readonly string path=FilePath.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"KeyLit","warna.txt");
        T Find<T>(string n) where T:class {return (T)Window.FindName(n);}
        WButton B(string name) {return Find<WButton>(name);}
        TextBlock T(string name) {return Find<TextBlock>(name);}
        static SolidColorBrush BrushOf(string s) {
            var b=new SolidColorBrush((Color)ColorConverter.ConvertFromString(s)); b.Freeze();return b;
        }
        static SolidColorBrush Hex(int value) {return BrushOf("#"+value.ToString("X6"));}
        public PanelApp(bool check) {
            testing=check;
            using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("Main.xaml")) Window=(Window)XamlReader.Load(stream);
            T("VersionText").Text=App.DisplayVersion;
            if(!check) {
                double factor=Math.Min(1,Math.Min((SystemParameters.WorkArea.Width-12)/1052,(SystemParameters.WorkArea.Height-12)/720));
                Window.Width=1052*factor;Window.Height=720*factor;
                Load();
            }
            player=new Player(opt);
            Find<Grid>("BoardHost").Children.Add(board);
            var bars=Find<StackPanel>("Bars");
            for(int i=0;i<5;i++){
                var r=new Rectangle {Width=3,Height=5,RadiusX=1.5,RadiusY=1.5,Fill=BrushOf("#717985"),Margin=new Thickness(0,0,3,0),VerticalAlignment=VerticalAlignment.Center};
                meters[i]=r;bars.Children.Add(r);
            }
            source=Find<ComboBox>("Source");
            source.ItemsSource=new[]{"Spotify desktop","All audio","Demo 120 BPM"};source.SelectedIndex=opt.Source;
            source.SelectionChanged+=delegate {opt.Source=Math.Max(0,source.SelectedIndex);if(!player.Running) Idle();};
            palette=Find<ComboBox>("Palette");palette.ItemsSource=Options.Names;palette.SelectedIndex=opt.Palette;
            palette.SelectionChanged+=delegate {opt.Palette=Math.Max(0,palette.SelectedIndex);UpdateColors();};
            for(int j=0;j<4;j++) {
                int zone=j;var b=new WButton {Padding=new Thickness(0),Margin=new Thickness(3,0,3,0),BorderThickness=new Thickness(1)};
                System.Windows.Automation.AutomationProperties.SetName(b,"Color for zone "+(j+1));
                b.Click+=delegate {Choose(zone);};
                chips[j]=b;
                Find<System.Windows.Controls.Primitives.UniformGrid>("Chips").Children.Add(b);
            }
            effects[Options.Pulse]=B("Pulse");effects[Options.Flow]=B("Flow");effects[Options.ColorShift]=B("ColorShift");
            for(int i=0;i<effects.Length;i++) {
                int style=i;effects[i].Click+=delegate {opt.Style=style;UpdateEffect();if(!player.Running)Idle();};
            }
            B("AllHits").Click+=delegate {opt.Selection=BeatBands.All;UpdateFilter();};
            string[] ids={"Bass","LowMid","HighMid","Treble"};
            for(int i=0;i<filters.Length;i++) {
                int bit=1<<i;
                filters[i]=Find<CheckBox>(ids[i]);
                filters[i].ToolTip=BeatBands.Names[i]+"  ·  "+filters[i].Tag+" Hz. Select a band or combine it with others.";
                filters[i].Click+=delegate {opt.Selection=BeatBands.Toggle(opt.Selection,bit);UpdateFilter();};
            }
            sens=Find<Slider>("Sens");light=Find<Slider>("Light");
            sens.Value=opt.Sensitivity;light.Value=opt.Brightness;
            sens.ValueChanged+=delegate {UpdateSliders();};
            light.ValueChanged+=delegate {UpdateSliders();};
            UpdateFilter();UpdateSliders();UpdateColors();SetupExtras();SelectScene(opt.Scene);
            Find<Grid>("Header").MouseLeftButtonDown+=delegate(object sender,MouseButtonEventArgs e) {
                if(e.LeftButton==MouseButtonState.Pressed) Window.DragMove();
            };
            B("Mini").Click+=delegate {Window.WindowState=WindowState.Minimized;};
            B("Quit").Click+=delegate {Window.Close();};
            B("Tray").Click+=delegate {if(tray!=null){tray.Visible=true;Window.Hide();}};
            B("Start").Click+=delegate {
                if(player.Running) {player.Stop();B("Start").IsEnabled=false;}
                else player.Start();
                Refresh();
            };
            B("Scan").Click+=delegate {Scan();};
            if(check) {Connected(Lights.Detect());return;}
            Window.Loaded+=delegate {
                icon=Drawing.Icon.ExtractAssociatedIcon(Assembly.GetExecutingAssembly().Location);
                tray=new Forms.NotifyIcon {Icon=icon,Text="KeyLit",Visible=false};
                tray.MouseClick+=delegate(object s,Forms.MouseEventArgs e){if(e.Button==Forms.MouseButtons.Left)Restore();};
                var menu=new Forms.ContextMenuStrip();
                menu.Items.Add("Open KeyLit",null,delegate {Restore();});
                menu.Items.Add("Stop effect",null,delegate {player.Stop();});
                menu.Items.Add("Exit",null,delegate {Window.Close();});
                tray.ContextMenuStrip=menu;
                Scan();
                refresh.Interval=TimeSpan.FromMilliseconds(45);
                refresh.Tick+=delegate {Refresh();};
                refresh.Start();
            };
            Window.Closing+=delegate {
                closing=true;
                refresh.Stop();player.Close();if(previewFx!=null)previewFx.Dispose();if(!smokeTest)Save();
                if(tray!=null) {tray.Visible=false;tray.ContextMenuStrip.Dispose();tray.Dispose();}
                if(icon!=null)icon.Dispose();
            };
        }
        void Restore() {
            Window.Show();Window.WindowState=WindowState.Normal;Window.Activate();
            if(tray!=null)tray.Visible=false;
            prior=null;
            Refresh();
        }
        void Idle() {
            T("ViewLabel").Text="Preview";
            if(opt.Scene!=0){
                T("Status").Text=Motion.Names[opt.Scene];
                T("Note").Text=opt.Scene==6?"Screen sampling starts when you run the effect":opt.Scene==13?"Temperature preview, green to red":opt.Scene==14?opt.Track.name:"Preview only  ·  Keyboard unchanged";
                Meter(null);Preview();return;
            }
            T("Status").Text=opt.Source==2?"Silent demo":"Ready to sync";
            T("Note").Text=BeatBands.Label(opt.Selection)+"  ·  "+Options.StyleNames[opt.Style];
            T("Note").ToolTip=T("Note").Text;
            if(!testing) {
                Mutex old;
                if(Mutex.TryOpenExisting(@"Local\NadiRGB.SingleInstance",out old)) {
                    old.Dispose();
                    T("Note").Text="Stop syncing in the previous version first";
                }
            }
            board.ShowColors(opt.Current,null,opt.Brightness);
            Meter(null);
        }
        void Scan() {
            if(scanning||player.Running||closing)return;
            scanning=true;
            ScanControl();
            T("Device").Text="Checking keyboard…";
            Find<Ellipse>("Dot").Fill=BrushOf("#9A9DA1");
            ThreadPool.QueueUserWorkItem(delegate {
                var result=Lights.Detect();
                Window.Dispatcher.BeginInvoke(new Action(delegate {
                    scanning=false;
                    if(closing)return;
                    ScanControl();
                    if(!player.Running)Connected(result);
                    else if(player.Device!=null)Connected(new Detection(player.Device));
                }));
            });
        }
        void Connected(Detection result) {
            detected=result;
            Controller device=result.Device;
            Find<Ellipse>("Dot").Fill=BrushOf(device!=null?Lime:"#FFA760");
            T("Device").Text=device!=null?"Keyboard detected":"Preview only  ·  Rescan";
            T("Model").Text=device!=null?device.Model()+"    ·    "+device.Id:"Lenovo LOQ / Legion    ·    4-zone RGB required";
            T("Model").ToolTip=result.Message;
            ScanControl();
            if(!player.Running)B("Start").IsEnabled=device!=null;
            B("Start").ToolTip=device==null?result.Message:null;
            ToolTipService.SetShowOnDisabled(B("Start"),true);
        }
        void ScanControl() {
            B("Scan").IsEnabled=!scanning && !player.Running;
            string message=detected==null?"":detected.Message+"\n";
            B("Scan").ToolTip=message+(player.Running?"Stop the effect to scan again.":"Scan again without changing the lights.");
        }
        void Button(bool run) {
            state=run;
            ScanControl();
            T("StartText").Text=run?"Stop":opt.Scene==0?"Start sync":"Run effect";
            var path=Find<System.Windows.Shapes.Path>("PlayIcon");
            path.Data=Geometry.Parse(run?"M0 0 H11 V11 H0 Z":"M0 0 L12 7 0 14 Z");
            B("Start").Background=BrushOf(run?"#292E35":Lime);
            B("Start").BorderBrush=BrushOf(run?"#4B515A":Lime);
            path.Fill=B("Start").Foreground=BrushOf(run?"#FFFFFF":"#142009");
        }
        static readonly Brush live=BrushOf(Lime),quiet=BrushOf("#77808E");
        void Meter(Signal s) {
            for(int i=0;i<meters.Length;i++) {
                bool active=s!=null&&s.Sound&&s.Bars!=null;
                meters[i].Height=active?Math.Max(4,25*s.Bars[Math.Min(3,i)]*(i==4?.68:1)):new[]{5,11,17,10,5}[i];
                meters[i].Fill=active?live:quiet;
            }
        }
        void Refresh() {
            if(ShowEvent!=null && ShowEvent.WaitOne(0)){Restore();return;}
            bool run=player.Running;
            if(state!=run) {
                Button(run);
                if(!run&&player.Failed)Scan();
            }
            if(!run) B("Start").IsEnabled=detected==null || detected.Device!=null;
            if(run && player.Device!=null && (detected==null || detected.Device!=player.Device))
                Connected(new Detection(player.Device));
            bool visible=Window.IsVisible&&Window.WindowState!=WindowState.Minimized;
            if(!testing)refresh.Interval=TimeSpan.FromMilliseconds(visible?(run?40:opt.Scene>1?60:180):240);
            if(!visible&&!testing){prior=null;return;}
            if(!run&&opt.Scene>0)Preview();
            var signal=player.Now;
            if(signal==null || signal==prior)return;
            prior=signal;
            T("Status").Text=signal.Title;T("Note").Text=signal.Note;
            T("Note").ToolTip=signal.Note;

            T("ViewLabel").Text=run&&signal.Sound?"Live":"Preview";
            Meter(opt.Scene==0?signal:null);
            if(run||opt.Scene==0)board.ShowColors(opt.Current,run&&signal.RGB!=null?signal.RGB:null,opt.Brightness);
        }
        void UpdateColors() {
            var colors=opt.Current;
            var swatch=new LinearGradientBrush {StartPoint=new Point(0,0),EndPoint=new Point(1,0)};
            for(int i=0;i<4;i++) {
                chips[i].Background=Hex(colors[i]);chips[i].BorderBrush=BrushOf("#35FFFFFF");
                chips[i].ToolTip="Zone "+(i+1)+"   #"+colors[i].ToString("X6");
                chips[i].Content=(i+1).ToString();chips[i].Foreground=Contrast(colors[i]);
                swatch.GradientStops.Add(new GradientStop(Hex(colors[i]).Color,i/3.0));
            }
            var g=B("Global");g.Background=swatch;g.Foreground=Contrast(ColorMath.Mix(colors[1],colors[2],.5));
            if(ready && opt.Scene==1)Fixed();
            if(!player.Running){if(opt.Scene==0)board.ShowColors(colors,null,opt.Brightness);else Preview();}
        }
        void UpdateSliders() {
            opt.Sensitivity=(int)sens.Value;opt.Brightness=(int)light.Value;
            T("SensValue").Text=opt.Sensitivity+"%";T("LightValue").Text=opt.Brightness+"%";
            if(!player.Running){if(opt.Scene==0)board.ShowColors(opt.Current,null,opt.Brightness);else Preview();}
        }
        void SetSelected(WButton b,bool selected) {
            b.Background=BrushOf(selected?"#283320":"#22262E");
            b.BorderBrush=BrushOf(selected?"#93B963":"#343942");
            b.Foreground=BrushOf(selected?Lime:"#C9CFDB");
        }
        void UpdateFilter() {
            bool all=opt.Selection==BeatBands.All;
            SetSelected(B("AllHits"),all);
            for(int i=0;i<filters.Length;i++)
                filters[i].IsChecked=!all && (opt.Selection&(1<<i))!=0;
            UpdateEffect();
            if(!player.Running && opt.Scene==0 && ready)Idle();
        }
        void UpdateEffect() {
            for(int i=0;i<effects.Length;i++)SetSelected(effects[i],i==opt.Style);
        }
        static int In(string s,int min,int max) {
            return Math.Min(max,Math.Max(min,int.Parse(s,CultureInfo.InvariantCulture)));
        }
        void Load() {
            try {
                if(File.Exists(Library.Last)){CopySettings(Library.Parse(Library.Read(Library.Last)));return;}
                // Reuse the previous release's saved visual preferences on first launch.
                bool legacy=!File.Exists(path);
                string from=legacy?FilePath.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"NadiRGB","warna.txt"):path;
                opt.Scene=1;
                if(!File.Exists(from))return;
                string[] v=File.ReadAllText(from).Split(' ');if(v.Length!=(legacy?8:10))return;
                if(!legacy){opt.Selection=Options.LegacyFilter(v[8]);opt.Source=In(v[9],0,2);}
                opt.Style=Options.ReadStyle(In(v[0],0,2));opt.Palette=In(v[1],0,5);
                opt.Sensitivity=In(v[2],1,100);opt.Brightness=In(v[3],1,100);
                for(int i=0;i<4;i++)opt.Custom[i]=In(v[i+4],0,0xffffff);
            } catch {}
        }
        void Save() {
            if(testing)return;
            try {
                Library.Save(Library.Last,Library.Profile(opt,"Last session"));
            } catch(Exception e){MessageBox.Show("Could not save settings. "+e.Message,"KeyLit");}
        }
        public void Smoke() {
            smokeTest=true;
            Window.ShowInTaskbar=false;
            Window.ShowActivated=false;
            Window.Opacity=0;
            Window.Loaded+=delegate {
                int tick=0;
                var timer=new DispatcherTimer {Interval=TimeSpan.FromMilliseconds(250)};
                timer.Tick+=delegate {
                    tick++;
                    if(tick==1) {
                        timer.Stop();
                        SelectScene(1);
                        Apply(Library.Parse(Library.Profile(opt,"Profile test")));
                        var prior=opt.Current;
                        Choose(1);
                        if(opt.Current[1]!=prior[1])throw new Exception("Cancel color");
                        Choose(-1);
                        for(int z=0;z<4;z++)if(opt.Current[z]!=0x1ca145)throw new Exception("Global color");
                        Profiles();
                        timer.Start();
                        SelectScene(0);
                        source.SelectedIndex=2;
                        palette.SelectedIndex=2;
                        effects[1].RaiseEvent(new RoutedEventArgs(WButton.ClickEvent));
                        B("AllHits").RaiseEvent(new RoutedEventArgs(WButton.ClickEvent));
                        filters[0].RaiseEvent(new RoutedEventArgs(CheckBox.ClickEvent));
                        filters[2].RaiseEvent(new RoutedEventArgs(CheckBox.ClickEvent));
                        Apply(Library.Parse(Library.Profile(opt,"Band selection test")));
                        if(opt.Selection!=5 || filters[0].IsChecked!=true || filters[2].IsChecked!=true ||
                            filters[1].IsChecked!=false || filters[3].IsChecked!=false)throw new Exception("Frequency selection");
                        light.Value=42;
                    }
                    if(tick==2) source.SelectedIndex=0;
                    if(tick>=6) {
                        timer.Stop();
                        if(opt.Selection!=5||opt.Source!=0||opt.Style!=1||opt.Palette!=2||opt.Brightness!=42||player.Running)
                            throw new Exception("Smoke test failed");
                        File.WriteAllText("smoke.txt",T("Device").Text+" | "+T("Model").Text+" | "+T("Status").Text+" | RGB writes "+player.Writes);
                        Window.Close();
                    }
                };
                timer.Start();
            };
        }
        public void Verify() {
            var view=Find<Grid>("Surface");
            Action<string> render=delegate(string filename){
                view.Measure(new Size(1050,718));view.Arrange(new Rect(0,0,1050,718));view.UpdateLayout();
                File.WriteAllBytes(filename,Art.Png(view,1050,718,1.0));
            };
            SelectScene(8);
            var physical=detected;
            Connected(new Detection(Controller.Lookup(0xC995)));
            if(!T("Model").Text.Contains("Legion") || !T("Model").Text.Contains("048D:C995") || !B("Start").IsEnabled)
                throw new Exception("Legion preview");
            render("test-legion.png");
            Connected(new Detection("Unsupported controller"));
            if(B("Start").IsEnabled || !B("Scan").IsEnabled || T("Model").Text.Contains("C995"))
                throw new Exception("Preview-only mode");
            render("test-unsupported.png");
            Connected(physical);
            render("preview.png");
            for(int i=0;i<sceneKeys.Length;i++) {
                sceneKeys[i].RaiseEvent(new RoutedEventArgs(WButton.ClickEvent));
                if(opt.Scene!=i)throw new Exception("Effect selector "+i);
                if(i==6||i==13||i==14||i==1)render("mode"+i+".png");
            }
            SelectScene(0);
            for(int mask=1;mask<=15;mask++) {
                B("AllHits").RaiseEvent(new RoutedEventArgs(WButton.ClickEvent));
                if(mask!=15)for(int i=0;i<4;i++)if((mask&(1<<i))!=0)
                    filters[i].RaiseEvent(new RoutedEventArgs(CheckBox.ClickEvent));
                if(opt.Selection!=mask)throw new Exception("Selection UI "+mask);
                for(int i=0;i<4;i++)
                    if(filters[i].IsChecked!=(mask!=15 && (mask&(1<<i))!=0))throw new Exception("Band state "+i);
            }
            render("all-beats.png");
            filters[0].RaiseEvent(new RoutedEventArgs(CheckBox.ClickEvent));
            filters[1].RaiseEvent(new RoutedEventArgs(CheckBox.ClickEvent));
            filters[2].RaiseEvent(new RoutedEventArgs(CheckBox.ClickEvent));
            filters[1].RaiseEvent(new RoutedEventArgs(CheckBox.ClickEvent));
            if(opt.Selection!=5)throw new Exception("Toggle a band off");
            render("combos.png");
            source.SelectedIndex=2;palette.SelectedIndex=1;sens.Value=80;light.Value=85;
            foreach(int style in new[]{Options.Pulse,Options.ColorShift,Options.Flow}) {
                effects[style].RaiseEvent(new RoutedEventArgs(WButton.ClickEvent));
                if(opt.Style!=style || !T("Note").Text.EndsWith(Options.StyleNames[style]))
                    throw new Exception("Music style "+style);
            }
            if(opt.Style!=Options.Flow || opt.Sensitivity!=80 || opt.Brightness!=85||opt.Source!=2||opt.Palette!=1)throw new Exception("Controls");
            var dsp=new Detector{Selection=opt.Selection};dsp.Demo(0,24000*9+2900,24000,.72,opt.Sensitivity);
            player.Now=new Signal("Demo 120 BPM",BeatBands.Label(opt.Selection)+"  ·  "+dsp.Beats+" beats"){
                RGB=opt.Render(dsp),Bars=(double[])dsp.Bands.Clone(),Sound=dsp.Active};
            player.Running=true;Refresh();render("demo.png");
            effects[Options.ColorShift].RaiseEvent(new RoutedEventArgs(WButton.ClickEvent));
            if(opt.Style!=Options.ColorShift || opt.Selection!=5)throw new Exception("Switch music style while running");
            player.Now=new Signal(player.Now.Title,player.Now.Note){
                RGB=opt.Render(dsp),Bars=player.Now.Bars,Sound=dsp.Active};
            Refresh();render("color-shift.png");
            player.Running=false;
            SelectScene(1);
        }
    }
}
