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
    public int Neutral {get;set;}=1500;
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
    public int Rotation(int head)=>(Servo(head)-90)*(Reverse?-1:1);
    public string Frame(Rule r) => $"RUN {Math.Clamp(r.Face,0,23)} {Servo(r.Head)} {Math.Clamp(r.Speed,-100,100)} {Math.Clamp(r.Pulse,0,2000)} {Neutral}";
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
    Rule manual=new("Pilotage",0,90);
    Rule shown=new("Repos",0,90);
    long until,armEnd,restStart=Environment.TickCount64;
    bool sleeping,busy,listening;
    HashSet<(uint,long)>? seen;
    static TextBlock Label(string s,int size=15)=>new(){Text=s,FontSize=size,Margin=new Thickness(7),VerticalAlignment=VerticalAlignment.Center,TextWrapping=TextWrapping.Wrap};
    static StackPanel Row(params UIElement[] items){
        var p=new StackPanel{Orientation=Orientation.Horizontal};
        foreach(var item in items)p.Children.Add(item);
        return p;
    }
    static Brush ColorOf(string hex)=>(Brush)new BrushConverter().ConvertFromString(hex)!;
    static Button Btn(string s,Action click,string color="#126B61"){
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
        var number=Label(value.ToString());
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
                if(c.Rules.Length<6 || c.Min<0 || c.Min>90 || c.Max<90 || c.Max>180 || c.Neutral is <1400 or >1600 || c.Rules.Any(r=>r==null || r.Face is <0 or >23) || c.Mail==null || c.Chat==null)throw new InvalidDataException();
                cfg=c;
            }catch{log.Text="Profil illisible, valeurs par défaut chargées.";}
        }
        if(testing || !File.Exists(file))cfg.Examples();
        cfg.Prepare();
        Title="Robolivier   /   Poste de pilotage"; Width=940;Height=940;MinWidth=850;MinHeight=590;
        FontFamily=new FontFamily("Segoe UI");FontSize=15;Foreground=ColorOf("#163C3C");Background=ColorOf("#EFF5F3");
        var root=new DockPanel{Margin=new Thickness(22)};
        Content=root;
        void Top(UIElement el){DockPanel.SetDock(el,Dock.Top);root.Children.Add(el);}
        Top(Row(Label("Robolivier",28),ports,Btn("Actualiser",Refresh),Btn("Connexion",async()=>await Connect()),Btn("Déconnecter",()=>Disconnect()),Btn("■  STOP",Stop,"#BB3936")));
        Top(Row(status,auto,Btn("Quitter l’aperçu",EndPreview,"#395365")));
        eyes.Source=screen;
        RenderOptions.SetBitmapScalingMode(eyes,BitmapScalingMode.NearestNeighbor);
        timeline.Foreground=Brushes.Aquamarine;
        Top(new Border{Background=Brushes.Black,Height=156,CornerRadius=new CornerRadius(14),Child=Row(eyes,timeline),Margin=new Thickness(5)});
        Top(log);
        var tabs=new TabControl{Padding=new Thickness(16),BorderThickness=new Thickness(0)};
        root.Children.Add(tabs);
        StackPanel Tab(string name){
            var p=new StackPanel();
            tabs.Items.Add(new TabItem{Header=name,Padding=new Thickness(20,9,20,9),Content=new ScrollViewer{Content=p,VerticalScrollBarVisibility=ScrollBarVisibility.Auto}});
            return p;
        }
        var pilot=Tab("Pilotage");
        pilot.Children.Add(Label("Choisir une animation",19));
        pilot.Children.Add(Row(Choice(faces,0,i=>{
            manual=manual with{Face=i};
            Begin("Aperçu",[new(i,manual.Head,0,0,0)],true);
        }),Btn("Aperçu PC",()=>Begin("Aperçu",[new(manual.Face,manual.Head,0,0,0)],true)),
           Btn("Afficher sur le robot",()=>Play(manual with{Speed=0}))));
        var rotation=Range("Gauche −   /   + Droite (°)",0,-90,90,v=>manual=manual with{Head=90+v});
        pilot.Children.Add(rotation);
        void Turn(int degrees){
            ((Slider)rotation.Children[1]).Value=degrees;
            Play(manual with{Speed=0});
        }
        pilot.Children.Add(Row(Btn("← Gauche",()=>Turn(-30)),Btn("En face",()=>Turn(0)),Btn("Droite →",()=>Turn(30))));
        pilot.Children.Add(Range("Vitesse bras (%)",0,-100,100,v=>manual=manual with{Speed=v}));
        pilot.Children.Add(Range("Impulsion (ms)",350,50,2000,v=>manual=manual with{Pulse=v},50));
        pilot.Children.Add(Row(Btn("Jouer le mouvement",()=>Play(manual)),Btn("Recentrer au repos",()=>{manual=manual with{Face=0};Turn(0);})));
        pilot.Children.Add(Label("Une expression applique aussi la position de tête et arrête les bras. Les vitesses négatives inversent le sens. STOP suspend tous les scénarios."));
        Gallery(Tab("Galerie"));
        var rules=Tab("Scénarios");
        ScenarioList(rules);
        Personalities(Tab("Personnalités"));
        var settings=Tab("Réglages");
        settings.Children.Add(Label("Temporisation et calibration",19));
        settings.Children.Add(Range("Inactivité (min)",cfg.Idle,1,60,v=>cfg.Idle=v));
        settings.Children.Add(Range("Rappel de pause (min)",cfg.Rest,1,120,v=>cfg.Rest=v));
        settings.Children.Add(Range("Neutre bras (µs)",cfg.Neutral,1400,1600,v=>cfg.Neutral=v));
        var reverse=new CheckBox{Content="Inverser gauche et droite (du point de vue du robot)",IsChecked=cfg.Reverse,Margin=new Thickness(7)};
        reverse.Click+=(_,_)=>cfg.Reverse=reverse.IsChecked==true;
        settings.Children.Add(reverse);
        settings.Children.Add(Range("Minimum servo (°)",cfg.Min,0,90,v=>cfg.Min=v));
        settings.Children.Add(Range("Maximum servo (°)",cfg.Max,90,180,v=>cfg.Max=v));
        settings.Children.Add(Btn("Tester le neutre",()=>Play(new("Calibration",0,90))));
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
    void Refresh(){
        ports.ItemsSource=SerialPort.GetPortNames();
        if(ports.Items.Count>0) ports.SelectedIndex=0;
    }
    async Task Connect(){
        if(busy || ports.SelectedItem is not string name){if(!busy)status.Text="Sélectionnez un port COM";return;}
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
            Cancel();auto.IsChecked=false;port=candidate;status.Text="Connecté  •  "+name;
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
    void Play(Rule r){
        Cancel();Show(r,false);
    }
    void Show(Rule r,bool preview){
        start=Environment.TickCount64;
        shown=r;
        armEnd=r.Speed==0?0:start+r.Pulse;
        if(!preview)Send(cfg.Frame(r));
        int yaw=cfg.Rotation(r.Head);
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
        if(args.Contains("--gallery")){Export();return 0;}
        if(args.Contains("--test")){
            var c=new Config();
            if(!new PanelWindow(true).TestStudio())return 7;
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
            if(c.Servo(60)!=60 || reversed.Servo(60)!=120 || reversed.Servo(90)!=90 ||
                reversed.Servo(120)!=70 || reversed.Rotation(120)!=20 || reversed.Rotation(60)!=-30)return 1;
            return c.Frame(new("test",3,180,-110,3000))=="RUN 3 120 -100 2000 1500" &&
                c.Source("Microsoft Teams")==3 && c.Source("Outlook (new)")==2 && c.Source("Autre")==-1 &&
                JsonSerializer.Deserialize<Config>(JsonSerializer.Serialize(c))!.Rules.SequenceEqual(c.Rules)?0:1;
        }
        return new Application().Run(new PanelWindow());
    }
}

