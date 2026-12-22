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
[assembly: AssemblyDescription("Lampu RGB dan musik untuk keyboard RGB empat zona Lenovo LOQ dan Legion")]
[assembly: AssemblyProduct("KeyLit")]
[assembly: AssemblyVersion("2.1.0.0")]

namespace KeyLit {
    static class App {
        [STAThread] public static int Main(string[] args) {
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
                        if(command.Profile!=null) {Command.Print("Tutup sesi KeyLit yang sedang berjalan terlebih dahulu.");return 2;}
                        try { using(var evt=EventWaitHandle.OpenExisting(@"Local\KeyLit.Show"))evt.Set(); }
                        catch { MessageBox.Show("KeyLit sudah aktif. Buka dari area notifikasi.","KeyLit"); }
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
                else MessageBox.Show("KeyLit tidak bisa dibuka.\n"+e.Message,"KeyLit");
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
        readonly WButton[] chips=new WButton[4], effects=new WButton[3], filters=new WButton[3];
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
            source.ItemsSource=new[]{"Spotify desktop","Semua audio","Demo 120 BPM"};source.SelectedIndex=opt.Source;
            source.SelectionChanged+=delegate {opt.Source=Math.Max(0,source.SelectedIndex);if(!player.Running) Idle();};
            palette=Find<ComboBox>("Palette");palette.ItemsSource=Options.Names;palette.SelectedIndex=opt.Palette;
            palette.SelectionChanged+=delegate {opt.Palette=Math.Max(0,palette.SelectedIndex);UpdateColors();};
            for(int j=0;j<4;j++) {
                int zone=j;var b=new WButton {Padding=new Thickness(0),Margin=new Thickness(3,0,3,0),BorderThickness=new Thickness(1)};
                System.Windows.Automation.AutomationProperties.SetName(b,"Warna zona "+(j+1));
                b.Click+=delegate {Choose(zone);};
                chips[j]=b;
                Find<System.Windows.Controls.Primitives.UniformGrid>("Chips").Children.Add(b);
            }
            effects[0]=B("Pulse");effects[1]=B("Flow");effects[2]=B("Spectrum");
            for(int i=0;i<3;i++) {
                int style=i;effects[i].Click+=delegate {opt.Style=style;UpdateEffect();};
            }
            filters[0]=B("AllHits");filters[1]=B("Bass");filters[2]=B("Vocal");
            for(int i=0;i<filters.Length;i++) {
                int filter=i;
                filters[i].Click+=delegate {opt.Filter=filter;UpdateFilter();};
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
                menu.Items.Add("Buka KeyLit",null,delegate {Restore();});
                menu.Items.Add("Hentikan efek",null,delegate {player.Stop();});
                menu.Items.Add("Keluar",null,delegate {Window.Close();});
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
            T("ViewLabel").Text="Pratinjau";
            if(opt.Scene!=0){
                T("Status").Text=Motion.Names[opt.Scene];
                T("Note").Text=opt.Scene==6?"Pembacaan layar dimulai saat efek dijalankan":opt.Scene==13?"Pratinjau skala suhu, hijau hingga merah":opt.Scene==14?opt.Track.name:"Pratinjau aktif  ·  Lampu belum diubah";
                Meter(null);Preview();return;
            }
            T("Status").Text=opt.Source==2?"Demo tanpa suara":"Siap disinkronkan";
            T("Note").Text=new[]{"Putar lagu di Spotify pada laptop ini","Suara aplikasi di speaker dan headset","Coba lampu tanpa membuka pemutar musik"}[opt.Source];
            if(!testing) {
                Mutex old;
                if(Mutex.TryOpenExisting(@"Local\NadiRGB.SingleInstance",out old)) {
                    old.Dispose();
                    T("Note").Text="Hentikan sinkronisasi versi lama dulu";
                }
            }
            board.ShowColors(opt.Current,null,opt.Brightness);
            Meter(null);
        }
        void Scan() {
            if(scanning||player.Running||closing)return;
            scanning=true;
            ScanControl();
            T("Device").Text="Memeriksa keyboard…";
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
            T("Device").Text=device!=null?"Keyboard terdeteksi":"Pratinjau saja  ·  Pindai ulang";
            T("Model").Text=device!=null?device.Model()+"    ·    "+device.Id:"Lenovo LOQ / Legion    ·    RGB 4 zona diperlukan";
            T("Model").ToolTip=result.Message;
            ScanControl();
            if(!player.Running)B("Start").IsEnabled=device!=null;
            B("Start").ToolTip=device==null?result.Message:null;
            ToolTipService.SetShowOnDisabled(B("Start"),true);
        }
        void ScanControl() {
            B("Scan").IsEnabled=!scanning && !player.Running;
            string message=detected==null?"":detected.Message+"\n";
            B("Scan").ToolTip=message+(player.Running?"Hentikan efek untuk memindai ulang.":"Klik untuk memindai ulang tanpa mengubah lampu.");
        }
        void Button(bool run) {
            state=run;
            ScanControl();
            T("StartText").Text=run?"Hentikan":opt.Scene==0?"Mulai sinkron":"Jalankan efek";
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

            T("ViewLabel").Text=run&&signal.Sound?"Langsung":"Pratinjau";
            Meter(opt.Scene==0?signal:null);
            if(run||opt.Scene==0)board.ShowColors(opt.Current,run&&signal.RGB!=null?signal.RGB:null,opt.Brightness);
        }
        void UpdateColors() {
            var colors=opt.Current;
            var swatch=new LinearGradientBrush {StartPoint=new Point(0,0),EndPoint=new Point(1,0)};
            for(int i=0;i<4;i++) {
                chips[i].Background=Hex(colors[i]);chips[i].BorderBrush=BrushOf("#35FFFFFF");
                chips[i].ToolTip="Zona "+(i+1)+"   #"+colors[i].ToString("X6");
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
        void UpdateFilter() {
            for(int i=0;i<filters.Length;i++) {
                bool chosen=i==opt.Filter;
                filters[i].Background=BrushOf(chosen?"#283320":"#22262E");
                filters[i].BorderBrush=BrushOf(chosen?"#93B963":"#343942");
                filters[i].Foreground=BrushOf(chosen?Lime:"#C9CFDB");
            }
            T("RangeLabel").Text=Options.Ranges[opt.Filter];
            T("SensitiveHint").Text=opt.Filter==2?"Lebih selektif":"Ketukan kuat";
            UpdateEffect();
        }
        void UpdateEffect() {
            for(int i=0;i<3;i++) {
                bool selected=i==opt.Style;
                effects[i].Background=BrushOf(selected?"#283320":"#22262E");
                effects[i].BorderBrush=BrushOf(selected?"#93B963":"#343942");
                effects[i].Foreground=BrushOf(selected?Lime:"#C9CFDB");
            }
            T("StyleTip").Text=opt.Filter==2?
                new[]{"Cahaya mengikuti kuat dan lembutnya vokal.","Aksen berpindah saat suara vokal menguat.","Tiap zona mengikuti bagian berbeda dari suara vokal."}[opt.Style]:
                new[]{"Keempat zona berdenyut mengikuti ketukan.","Cahaya berpindah satu zona tiap ketukan.","Dari kiri ke kanan, bas hingga nada tinggi."}[opt.Style];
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
                if(!legacy){opt.Filter=Options.ReadFilter(v[8]);opt.Source=In(v[9],0,2);}
                opt.Style=In(v[0],0,2);opt.Palette=In(v[1],0,5);
                opt.Sensitivity=In(v[2],1,100);opt.Brightness=In(v[3],1,100);
                for(int i=0;i<4;i++)opt.Custom[i]=In(v[i+4],0,0xffffff);
            } catch {}
        }
        void Save() {
            if(testing)return;
            try {
                Library.Save(Library.Last,Library.Profile(opt,"Terakhir"));
            } catch(Exception e){MessageBox.Show("Pengaturan belum disimpan. "+e.Message,"KeyLit");}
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
                        Apply(Library.Parse(Library.Profile(opt,"Tes profil")));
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
                        filters[2].RaiseEvent(new RoutedEventArgs(WButton.ClickEvent));
                        light.Value=42;
                    }
                    if(tick==2) source.SelectedIndex=0;
                    if(tick>=6) {
                        timer.Stop();
                        if(opt.Filter!=2||opt.Source!=0||opt.Style!=1||opt.Palette!=2||opt.Brightness!=42||player.Running)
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
            Connected(new Detection("Kontroler tidak didukung"));
            if(B("Start").IsEnabled || !B("Scan").IsEnabled || T("Model").Text.Contains("C995"))
                throw new Exception("Preview-only mode");
            render("test-unsupported.png");
            Connected(physical);
            render("preview.png");
            for(int i=0;i<sceneKeys.Length;i++) {
                sceneKeys[i].RaiseEvent(new RoutedEventArgs(WButton.ClickEvent));
                if(opt.Scene!=i)throw new Exception("Effect selector "+i);
                if(i==6||i==14||i==1)render("mode"+i+".png");
            }
            SelectScene(0);
            for(int i=0;i<filters.Length;i++) {
                filters[i].RaiseEvent(new RoutedEventArgs(WButton.ClickEvent));
                if(opt.Filter!=i||T("RangeLabel").Text!=Options.Ranges[i])throw new Exception("Filter UI");
            }
            source.SelectedIndex=2;palette.SelectedIndex=1;sens.Value=80;light.Value=85;
            effects[2].RaiseEvent(new RoutedEventArgs(WButton.ClickEvent));
            if(opt.Style!=2 || opt.Sensitivity!=80 || opt.Brightness!=85||opt.Source!=2||opt.Palette!=1)throw new Exception("Controls");
            var dsp=new Detector{Mode=opt.Filter};dsp.Demo(0,31100,24000,.7,55);
            var s=new Signal("Mengikuti vokal","Simulasi vokal tanpa suara"){RGB=opt.Render(dsp),Bars=dsp.Bands,Sound=true};
            player.Now=s;player.Running=true;Refresh();render("demo.png");
            player.Running=false;
            SelectScene(1);
        }
    }
}
