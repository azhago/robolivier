using System.IO;
using System.IO.Ports;
using System.Text.Json;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using Windows.UI.Notifications;
using Windows.UI.Notifications.Management;

record Rule(string Name, int Face, int Head, int Speed=0, int Pulse=350, int Hold=5, int Cool=15, bool Enabled=true);
partial class Config {
    public int Idle {get;set;}=5;
    public int Rest {get;set;}=50;
    const int ArmNeutralUs=1500;
    public int Min {get;set;}=60;
    public int Max {get;set;}=120;
    public string Mail {get;set;}="Outlook;Courrier;Thunderbird";
    public string Chat {get;set;}="Teams";
    public Rule[] Rules {get;set;}=[
        new("PC inactif",2,75,Hold:0,Cool:0), new("Retour au clavier",1,100,20,Cool:0),
        new("Nouveau mail",3,105),new("Message Teams",4,80,-20),
        new("Pause écran",5,90,Hold:10),new("Bienvenue",1,90,20)];
    public bool Reverse {get;set;}
    public int Servo(int head)=>Math.Clamp(Reverse?180-head:head,Min,Max);
    static int ManualServo(int head)=>180-Math.Clamp(head,60,120);
    public int Rotation(int head,bool manual=false)=>
        manual?90-ManualServo(head):(Servo(head)-90)*(Reverse?-1:1);
    public string Frame(Rule r,bool manual=false) =>
        $"RUN {Math.Clamp(r.Face,0,23)} {(manual?ManualServo(r.Head):Servo(r.Head))} {Math.Clamp(r.Speed,-100,100)} {Math.Clamp(r.Pulse,0,2000)} {ArmNeutralUs}";
    public int Source(string app) {
        bool Match(string list)=>list.Split(';',StringSplitOptions.RemoveEmptyEntries|StringSplitOptions.TrimEntries)
            .Any(s=>app.Contains(s,StringComparison.OrdinalIgnoreCase));
        return Match(Chat)?3:Match(Mail)?2:-1;
    }
}

partial class PanelWindow:Window {
    readonly Config cfg=new();
    [StructLayout(LayoutKind.Sequential)] struct Input {public uint size,time;}
    [DllImport("user32.dll")] static extern bool GetLastInputInfo(ref Input info);
    static readonly string folder=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Robolivier");
    static readonly string file=Path.Combine(folder,"profil.json");
    readonly ComboBox ports=new(){MinWidth=110};
    readonly CheckBox auto=new(){Content="Scénarios actifs",VerticalAlignment=VerticalAlignment.Center};
    readonly TextBlock status=Label("Simulation  •  Aucun robot connecté"),log=Label("Prêt"),notice=Label("Notifications désactivées");
    readonly StackPanel editor=new();
    readonly long[] next=new long[6];
    SerialPort? port;
    Rule manual=new("Pilotage",0,90,Speed:-50,Pulse:1000);
    Rule shown=new("Repos",0,90);
    long until,armEnd,restStart=Environment.TickCount64;
    bool sleeping,busy,listening,shownManual;
    HashSet<(uint,long)>? seen;
    static TextBlock Label(string s,int size=15)=>new(){Text=s,FontSize=size,Margin=new Thickness(7),VerticalAlignment=VerticalAlignment.Center,TextWrapping=TextWrapping.Wrap,
        Foreground=ColorOf(size>=17?"#F2F6FF":"#C2CFE3"),FontWeight=size>=17?FontWeights.SemiBold:FontWeights.Normal};
    static void Theme(Window window){
        window.Resources.MergedDictionaries.Add(new ResourceDictionary{
            Source=new Uri("pack://application:,,,/Robolivier;component/StudioTheme.xaml")});
        window.UseLayoutRounding=true;
        window.FontFamily=new FontFamily("Segoe UI");
        window.Background=ColorOf("#101624");
        window.Foreground=ColorOf("#EFF4FC");
        window.WindowStartupLocation=WindowStartupLocation.CenterScreen;
        window.ResizeMode=ResizeMode.CanResizeWithGrip;
    }
    static Border Surface(UIElement content,string color="#192336")=>new(){
        Background=ColorOf(color),Child=content,CornerRadius=new CornerRadius(14),
        Margin=new Thickness(4,4,4,8),Padding=new Thickness(12,8,12,8)};
    static StackPanel Row(params UIElement[] items){
        var p=new StackPanel{Orientation=Orientation.Horizontal};
        foreach(var item in items)p.Children.Add(item);
        return p;
    }
    static Brush ColorOf(string hex)=>(Brush)new BrushConverter().ConvertFromString(hex)!;
    static Button Btn(string s,Action click,string color="#293951"){
        var b=new Button{Content=s,Padding=new Thickness(13,8,13,8),Margin=new Thickness(5),Foreground=Brushes.White,Background=ColorOf(color),BorderThickness=new Thickness(0),Cursor=System.Windows.Input.Cursors.Hand};
        b.Click+=(_,_)=>click();
        return b;
    }
    static ComboBox Choice(string[] options,int selected,Action<int> change){
        var box=new ComboBox{ItemsSource=options,SelectedIndex=selected,Padding=new Thickness(8),Margin=new Thickness(5),MinWidth=165};
        box.SelectionChanged+=(_,_)=>change(box.SelectedIndex);
        return box;
    }
    static StackPanel Range(string title,int value,int min,int max,Action<int> change,int step=1){
        var number=Label(value.ToString());number.Foreground=ColorOf("#70EAC7");number.MinWidth=45;
        var slider=new Slider{Minimum=min,Maximum=max,Value=value,Width=340,TickFrequency=step,IsSnapToTickEnabled=true,VerticalAlignment=VerticalAlignment.Center};
        slider.ValueChanged+=(_,_)=>{int v=(int)slider.Value;number.Text=v.ToString();change(v);};
        var name=Label(title);name.Width=215;
        return Row(name,slider,number);
    }
    void Save(){
        try{
            Directory.CreateDirectory(folder);
            File.WriteAllText(file+".tmp",JsonSerializer.Serialize(cfg));
            File.Move(file+".tmp",file,true);
            log.Text="Profil enregistré";
        }catch(Exception e){log.Text=e.Message;}
    }
    public PanelWindow(bool testing=false){
        if(!testing && File.Exists(file)){
            try{
                var c=JsonSerializer.Deserialize<Config>(File.ReadAllText(file))!;
                if(c.Rules.Length<6 || c.Min<0 || c.Min>90 || c.Max<90 || c.Max>180 || c.Rules.Any(r=>r==null || r.Face is <0 or >23) || c.Mail==null || c.Chat==null)throw new InvalidDataException();
                cfg=c;
            }catch{log.Text="Profil illisible, valeurs par défaut chargées.";}
        }
        if(testing || !File.Exists(file))cfg.Examples();
        cfg.Prepare();
        Theme(this);
        Title="Robolivier Studio";Width=Math.Min(1230,SystemParameters.WorkArea.Width);
        Height=Math.Min(890,SystemParameters.WorkArea.Height);MinWidth=820;MinHeight=570;
        FontSize=15;
        var root=new DockPanel{Margin=new Thickness(16)};
        Content=root;
        void Top(UIElement el){DockPanel.SetDock(el,Dock.Top);root.Children.Add(el);}
        var header=new DockPanel();
        var brand=Label("Robolivier",24);
        brand.Foreground=ColorOf("#70EAC7");
        header.Children.Add(brand);
        var emergency=Btn("■   STOP",Stop,"#A93450");
        DockPanel.SetDock(emergency,Dock.Right);header.Children.Add(emergency);
        var devices=new WrapPanel{HorizontalAlignment=HorizontalAlignment.Right};
        ports.Padding=new Thickness(7);ports.Margin=new Thickness(5);
        foreach(var element in new UIElement[]{ports,Btn("Actualiser",Refresh),Btn("Connexion",async()=>await Connect(),"#106B5D"),
            Btn("Bluetooth",Bluetooth,"#36538A"),Btn("Déconnecter",Disconnect)})devices.Children.Add(element);
        header.Children.Add(devices);
        Top(header);
        eyes.Source=screen;
        RenderOptions.SetBitmapScalingMode(eyes,BitmapScalingMode.NearestNeighbor);
        timeline.Foreground=Brushes.Aquamarine;
        eyes.Width=208;eyes.Height=104;
        var monitor=new DockPanel();
        monitor.Children.Add(Surface(eyes,"#050A12"));
        var actions=new StackPanel{VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(12,0,8,0)};
        actions.Children.Add(auto);actions.Children.Add(Btn("Quitter l’aperçu",EndPreview));
        DockPanel.SetDock(actions,Dock.Right);monitor.Children.Add(actions);
        var details=new StackPanel{VerticalAlignment=VerticalAlignment.Center};
        details.Children.Add(status);details.Children.Add(timeline);monitor.Children.Add(details);
        Top(Surface(monitor));
        DockPanel.SetDock(log,Dock.Bottom);root.Children.Add(log);
        var tabs=new TabControl{TabStripPlacement=Dock.Left,Padding=new Thickness(0),Background=Brushes.Transparent,BorderThickness=new Thickness(0)};
        root.Children.Add(tabs);
        StackPanel Tab(string name){
            var p=new StackPanel();
            var view=new ScrollViewer{Content=p,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Auto};
            tabs.Items.Add(new TabItem{Header=name,Content=view});
            return p;
        }
        var pilot=Tab("Pilotage");
        var expressions=new StackPanel();
        pilot.Children.Add(Surface(expressions));
        expressions.Children.Add(Label("Expression",19));
        expressions.Children.Add(Row(Choice(faces,0,i=>{
            manual=manual with{Face=i};
            Begin("Aperçu",[new(i,manual.Head,0,0,0)],true);
        }),Btn("Aperçu PC",()=>Begin("Aperçu",[new(manual.Face,manual.Head,0,0,0)],true)),
           Btn("Afficher sur le robot",()=>Play(manual with{Speed=0},true))));
        var rotation=Range("Gauche −   /   + Droite (°)",0,-30,30,v=>{
            manual=manual with{Head=90+v};
            Play(manual with{Speed=0},true);
        });
        var headPanel=new StackPanel();
        pilot.Children.Add(Surface(headPanel));
        headPanel.Children.Add(Label("Orientation de la tête",19));
        headPanel.Children.Add(rotation);
        void Turn(int degrees){
            var slider=(Slider)rotation.Children[1];
            if(slider.Value==degrees)Play(manual with{Speed=0},true);
            else slider.Value=degrees;
        }
        headPanel.Children.Add(Row(Btn("← Gauche",()=>Turn(-30)),Btn("En face",()=>Turn(0)),Btn("Droite →",()=>Turn(30))));
        var armsPanel=new StackPanel();
        pilot.Children.Add(Surface(armsPanel));
        armsPanel.Children.Add(Label("Mouvement des bras",19));
        armsPanel.Children.Add(Range("Vitesse · Lent → Rapide",-40-manual.Speed,0,60,v=>manual=manual with{Speed=-40-v}));
        armsPanel.Children.Add(Range("Durée (ms)",manual.Pulse,50,2000,v=>manual=manual with{Pulse=v},50));
        armsPanel.Children.Add(Row(Btn("Actionner les bras",()=>Play(manual,true),"#106B5D"),Btn("Recentrer au repos",()=>{manual=manual with{Face=0};Turn(0);})));
        pilot.Children.Add(Label("Afficher une expression sur le robot arrête les bras. STOP suspend les scénarios."));
        Gallery(Tab("Galerie"));
        var rules=Tab("Scénarios");
        ScenarioList(rules);
        Personalities(Tab("Personnalités"));
        var settings=Tab("Réglages");
        settings.Children.Add(Label("Temporisation et calibration",19));
        settings.Children.Add(Range("Inactivité (min)",cfg.Idle,1,60,v=>cfg.Idle=v));
        settings.Children.Add(Range("Rappel de pause (min)",cfg.Rest,1,120,v=>cfg.Rest=v));
        var reverse=new CheckBox{Content="Inverser gauche et droite dans les scénarios",IsChecked=cfg.Reverse,Margin=new Thickness(7)};
        reverse.Click+=(_,_)=>cfg.Reverse=reverse.IsChecked==true;
        settings.Children.Add(reverse);
        settings.Children.Add(Range("Minimum tête dans les scénarios (°)",cfg.Min,0,90,v=>cfg.Min=v));
        settings.Children.Add(Range("Maximum tête dans les scénarios (°)",cfg.Max,90,180,v=>cfg.Max=v));
        settings.Children.Add(Btn("Centrer la tête",()=>Play(new("Calibration",0,90))));
        void Filter(string title,string value,Action<string> update){
            var input=new TextBox{Text=value,Width=340,Padding=new Thickness(5)};
            input.TextChanged+=(_,_)=>update(input.Text);
            settings.Children.Add(Row(Label(title),input));
        }
        Filter("Applications mail",cfg.Mail,v=>cfg.Mail=v);
        Filter("Applications chat",cfg.Chat,v=>cfg.Chat=v);
        settings.Children.Add(Btn("Autoriser les notifications Windows",Enable));
        settings.Children.Add(notice);
        settings.Children.Add(Label("Filtrage par nom d’application, séparé par « ; ». Toute notification correspondante peut déclencher une réaction."));
        settings.Children.Add(Btn("Enregistrer le profil",Save));
        if(testing)return;
        Refresh();
        auto.Unchecked+=(_,_)=>{Cancel();Send("STOP");};
        auto.Checked+=(_,_)=>{Cancel();restStart=Environment.TickCount64;sleeping=false;Fire(5);};
        Closing+=(_,_)=>{Disconnect();Save();};
        var timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(40)};
        timer.Tick+=(_,_)=>Tick();timer.Start();
        var poll=new DispatcherTimer{Interval=TimeSpan.FromSeconds(2)};
        poll.Tick+=async(_,_)=>{if(listening)await Poll();};poll.Start();
    }
    record LinkPort(string Name,bool Wireless){
        public override string ToString()=>Wireless?"BT · "+Name:Name;
    }
    static async Task<Windows.Devices.Enumeration.DeviceInformation?> FindRobot(){
        var selector=Windows.Devices.Bluetooth.BluetoothDevice.GetDeviceSelectorFromDeviceName("Robolivier");
        var matches=await Windows.Devices.Enumeration.DeviceInformation.FindAllAsync(selector,
            Array.Empty<string>(),Windows.Devices.Enumeration.DeviceInformationKind.AssociationEndpoint);
        return matches.OrderByDescending(d=>d.Pairing.IsPaired).FirstOrDefault();
    }
    async void Bluetooth(){
        if(busy)return;
        busy=true;
        log.Text="Recherche Bluetooth de Robolivier…";
        try{
            var robot=await FindRobot();
            if(robot!=null && !robot.Pairing.IsPaired && robot.Pairing.CanPair){
                var result=await robot.Pairing.PairAsync();
                log.Text="Association Bluetooth • "+result.Status;
                await Task.Delay(1500);
            }
            else log.Text=robot==null?"Robolivier introuvable. Vérifiez son alimentation.":"Robolivier détecté.";
        }catch(Exception ex){log.Text=ex.Message;}
        finally{busy=false;}
        Refresh();
        var choices=ports.Items.OfType<LinkPort>().Where(p=>p.Wireless).ToArray();
        if(choices.Length>0){
            ports.SelectedItem=choices[0];
            log.Text="Sélectionnez le port BT sortant de Robolivier, puis Connexion.";
            return;
        }
        var answer=MessageBox.Show(this,"Associez Robolivier dans Windows, puis cliquez sur Actualiser et choisissez le port BT sortant dans la liste. Cliquez sur Connexion.\n\nOuvrir les paramètres Bluetooth de Windows ?","Bluetooth • Série",MessageBoxButton.YesNo);
        if(answer==MessageBoxResult.Yes){
            try{System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("ms-settings:bluetooth"){UseShellExecute=true});}
            catch(Exception ex){log.Text=ex.Message;}
        }
    }
    void Refresh(){
        var wireless=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        try{
            using var map=Microsoft.Win32.Registry.LocalMachine.OpenSubKey(@"HARDWARE\DEVICEMAP\SERIALCOMM");
            if(map!=null)foreach(string device in map.GetValueNames())
                if(device.Contains("Bth",StringComparison.OrdinalIgnoreCase) && map.GetValue(device) is string com)wireless.Add(com);
        }catch(Exception ex){log.Text=ex.Message;}
        ports.ItemsSource=SerialPort.GetPortNames().Select(p=>new LinkPort(p,wireless.Contains(p))).OrderBy(p=>p.Wireless).ToArray();
        if(ports.Items.Count>0) ports.SelectedIndex=0;
    }
    async Task Connect(){
        if(busy || ports.SelectedItem is not LinkPort link){if(!busy)status.Text="Sélectionnez un port COM";return;}
        string name=link.Name;
        Disconnect();busy=true;
        status.Text="Connexion à "+name+"…";
        var candidate=new SerialPort(name,115200){ReadTimeout=450,WriteTimeout=400};
        try{
            await Task.Run(()=>{
                candidate.Open();
                for(int i=0;i<8;i++){
                    candidate.WriteLine("HELLO");
                    try{
                        string reply=candidate.ReadLine().Trim();
                        if(reply=="ROBOLIVIER2")return;
                        if(reply=="ROBOLIVIER1")throw new IOException("Mettre à jour le firmware ESP32 pour utiliser OliEyes.");
                    }catch(TimeoutException){}
                }
                throw new IOException("Robot sans réponse");
            });
            Cancel();auto.IsChecked=false;port=candidate;status.Text="Connecté  •  "+link;
        }catch(Exception e){candidate.Dispose();status.Text="Simulation  •  "+e.Message;}
        finally{busy=false;}
    }
    void Send(string line){
        try{port?.WriteLine(line);}
        catch(Exception e){port?.Dispose();port=null;Cancel();auto.IsChecked=false;status.Text="Liaison perdue • "+e.Message;}
    }
    void Stop(){
        Cancel();auto.IsChecked=false;until=armEnd=0;Send("STOP");log.Text="Arrêt demandé • scénarios suspendus";
    }
    void Disconnect(){
        Stop();port?.Dispose();port=null;status.Text="Simulation  •  Aucun robot connecté";
    }
    void Play(Rule r,bool manualHead=false){
        Cancel();Show(r,false,manualHead);
    }
    void Show(Rule r,bool preview,bool manualHead=false){
        start=Environment.TickCount64;
        shown=r;
        shownManual=manualHead;
        armEnd=r.Speed==0?0:start+r.Pulse;
        if(!preview)Send(cfg.Frame(r,manualHead));
        int yaw=cfg.Rotation(r.Head,manualHead);
        string direction=yaw==0?"En face":$"{Math.Abs(yaw)}° à {(yaw<0?"gauche":"droite")}";
        log.Text=$"{r.Name}   /   {faces[r.Face]}     •     {direction}     •     Bras {r.Speed}% pendant {r.Pulse} ms";
    }
    void Fire(int i){
        var now=Environment.TickCount64;
        var r=cfg.Rules[i];
        if(auto.IsChecked!=true || !r.Enabled || now<next[i])return;
        next[i]=now+1000L*r.Cool;Begin(r.Name,cfg.Tracks[i],false);
    }
    void Tick(){
        long now=Environment.TickCount64;
        Animate(now);
        if(auto.IsChecked!=true || simulated)return;
        Input data=new(){size=8};
        if(!GetLastInputInfo(ref data))return;
        bool idle=unchecked((uint)now-data.time)>=cfg.Idle*60000L;
        if(idle!=sleeping){
            sleeping=idle;restStart=now;Fire(idle?0:1);
        }
        if(!idle && now-restStart>=cfg.Rest*60000L){restStart=now;Fire(4);}
    }
    async void Enable(){
        try{
            listening=await UserNotificationListener.Current.RequestAccessAsync()==UserNotificationListenerAccessStatus.Allowed;
            notice.Text=listening?"Écoute active":"Accès refusé par Windows";
            if(listening)await Poll();
        }catch{notice.Text="Accès indisponible. Voir l’installation Windows dans le guide.";}
    }
    bool polling;
    async Task Poll(){
        if(polling)return;
        polling=true;
        try{
            var items=await UserNotificationListener.Current.GetNotificationsAsync(NotificationKinds.Toast);
            var current=new HashSet<(uint,long)>();
            foreach(var item in items){
                var key=(item.Id,item.CreationTime.UtcTicks);
                current.Add(key);
                if(seen==null || seen.Contains(key))continue;
                int i=cfg.Source(item.AppInfo.DisplayInfo.DisplayName);
                if(i>=0 && !sleeping && !simulated)Fire(i);
            }
            seen=current;
        }catch{listening=false;seen=null;notice.Text="Écoute interrompue. Vérifiez les autorisations Windows.";}
        finally{polling=false;}
    }
    [STAThread] public static int Main(string[] args){
        if(args.Contains("--scan") || args.Contains("--pair")){
            var device=Task.Run(FindRobot).GetAwaiter().GetResult();
            if(args.Contains("--pair") && device!=null && !device.Pairing.IsPaired){
                var result=Task.Run(async()=>await device.Pairing.PairAsync()).GetAwaiter().GetResult();
                return (int)result.Status;
            }
            return device==null?10:device.Pairing.IsPaired?0:11;
        }
        if(args.Contains("--gallery")){Export();return 0;}
        if(args.Contains("--test")){
            if(!Flow.Test())return 9;
            var c=new Config();
            try{
                if(!new PanelWindow(true).TestStudio())return 7;
            }catch(Exception error){
                File.WriteAllText(Path.Combine(Path.GetTempPath(),"Robolivier-test.log"),error.ToString());
                return 12;
            }
            c.Prepare();
            if(c.Tracks.Count!=6 || c.Tracks[0][0].Ms!=0 || frames.Length!=3686400)return 2;
            for(int i=0;i<24;i++){
                if(!c.Frame(new("test",i,90)).StartsWith($"RUN {i} "))return 3;
                int offset=i*153600;
                if(frames.AsSpan(offset,1024).SequenceEqual(frames.AsSpan(offset+1024*38,1024)) &&
                    Enumerable.Range(1,149).All(n=>frames.AsSpan(offset,1024).SequenceEqual(frames.AsSpan(offset+n*1024,1024))))return 4;
            }
            foreach(var p in c.Profiles)if(p.Command.Length>=63 || !Temper.Options.Contains(p.Pick(0)))return 5;
            c.Tracks[1].Add(new(23,110,15,250,750));
            var copy=JsonSerializer.Deserialize<Config>(JsonSerializer.Serialize(c))!;
            copy.Prepare();
            if(!copy.Tracks[1].SequenceEqual(c.Tracks[1]))return 6;
            var reversed=new Config{Reverse=true,Min=70,Max=125};
            var limited=new Config{Min=79,Max=120};
            if(limited.Frame(new("Gauche",0,60),true)!="RUN 0 120 0 350 1500" ||
               limited.Frame(new("En face",0,90),true)!="RUN 0 90 0 350 1500" ||
               limited.Frame(new("Droite",0,120),true)!="RUN 0 60 0 350 1500")return 8;
            if(c.Servo(60)!=60 || reversed.Servo(60)!=120 || reversed.Servo(90)!=90 ||
                reversed.Servo(120)!=70 || reversed.Rotation(120)!=20 || reversed.Rotation(60)!=-30)return 1;
            return c.Frame(new("test",3,180,-110,3000))=="RUN 3 120 -100 2000 1500" &&
                c.Source("Microsoft Teams")==3 && c.Source("Outlook (new)")==2 && c.Source("Autre")==-1 &&
                JsonSerializer.Deserialize<Config>(JsonSerializer.Serialize(c))!.Rules.SequenceEqual(c.Rules)?0:1;
        }
        return new Application().Run(new PanelWindow());
    }
}

