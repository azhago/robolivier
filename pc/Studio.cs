using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

record Step(int Face,int Head,int Speed,int Pulse,int Ms,bool ManualHead=false);
record Temper(string Name,int Interval,int[] Weights){
    public static readonly int[] Options=[0,5,1,21,7,18];
    public static Temper[] Presets()=>[
        new("Compagnon",8,[35,25,15,10,10,5]),new("Hyperactif",3,[10,20,35,25,10,0]),
        new("Fainéant",18,[20,5,5,0,10,60]),new("Grincheux",9,[10,5,0,5,45,35]),
        new("Curieux",5,[10,45,10,25,10,0]),new("Bureau",24,[70,10,10,5,0,5])];
    public int[] Effective=>Weights.Sum()>0?Weights:[1,0,0,0,0,0];
    public string Command=>$"AUTO {Interval} {string.Join(" ",Effective)}";
    public int Pick(int n){
        var w=Effective;
        for(int i=0;i<w.Length;i++)if((n-=w[i])<0)return Options[i];
        return 0;
    }
}
partial class Config {
    public int Profile {get;set;}
    public Temper[] Profiles {get;set;}=Temper.Presets();
    public List<List<Step>> Tracks {get;set;}=[];
    public Temper Current()=>Profiles[Profile];
    public void Examples(){
        Tracks=[
            [new(8,90,0,350,6000),new(2,75,0,350,0)],
            [new(9,90,0,350,2200),new(1,100,20,350,1800)],
            [new(3,90,0,350,700),new(5,105,0,350,2200),new(0,90,0,350,600)],
            [new(4,90,0,350,1000),new(6,80,-20,350,1600)],
            [new(21,75,0,350,2400),new(21,105,0,350,2400),new(14,90,0,350,3000)],
            [new(20,90,0,350,1600),new(1,90,20,350,2200)]
        ];
    }
    public void Prepare(){
        if(Profiles==null || Profiles.Length!=6 || Profiles.Any(p=>p==null || p.Weights?.Length!=6 ||
            p.Interval is <2 or >120 || p.Weights.Any(w=>w is <0 or >100)))Profiles=Temper.Presets();
        Profile=Math.Clamp(Profile,0,5);
        if(Tracks==null || Tracks.Count!=Rules.Length || Tracks.Any(t=>t==null || t.Count==0 ||
            t.Any(s=>s==null || s.Face is <0 or >23 || s.Head is <0 or >180 || s.Speed is <-100 or >100 ||
            s.Pulse is <0 or >2000 || s.Ms is <0 or >60000)))Tracks=Rules.Select(r=>new List<Step>{
                new(r.Face,r.Head,r.Speed,r.Pulse,Math.Clamp(r.Hold,0,60)*1000)}).ToList();
    }
}
partial class PanelWindow {
    static readonly string[] faces=["Observation","Joie","Sommeil","Surprise","Clin d’œil","Curiosité",
        "Rire","Suspicion","Endormissement","Réveil","Colère","Tristesse","Amour","Vertige",
        "Réflexion","Stress","Panique","Exaspération","Blasé","Folie","Démarrage","Recherche","Parasites","Attendrissant"];
    static readonly byte[] frames=LoadFrames();
    static byte[] LoadFrames(){
        using var stream=typeof(PanelWindow).Assembly.GetManifestResourceStream("eyes.bin")!;
        var data=new byte[24*150*1024];
        stream.ReadExactly(data);return data;
    }
    readonly WriteableBitmap screen=new(128,64,96,96,PixelFormats.Gray8,null);
    readonly byte[] pixels=new byte[8192];
    readonly Image eyes=new(){Height=144,Width=288};
    readonly TextBlock timeline=Label("Aperçu OLED",14);
    long start=Environment.TickCount64,ambientDue;
    bool simulated,ambient;
    int index;
    Step[] queue=[];
    string title="";
    readonly List<Image> thumbnails=[];
    void Gallery(StackPanel host){
        host.Children.Add(Label("Cliquez sur une animation pour la prévisualiser sans commander le robot."));
        var grid=new System.Windows.Controls.Primitives.UniformGrid{Columns=4};
        host.Children.Add(grid);
        foreach(int i in Enumerable.Range(0,24)){
            var image=new Image{Width=128,Height=64,Source=new WriteableBitmap(128,64,96,96,PixelFormats.Gray8,null)};
            thumbnails.Add(image);
            var card=new StackPanel();
            card.Children.Add(image);
            card.Children.Add(Label(faces[i]));
            var button=Btn("",()=>Begin("Galerie",[new(i,90,0,0,6000)],true),"#102C31");
            button.Content=card;
            grid.Children.Add(button);
        }
    }
    void Paint(WriteableBitmap bitmap,int id,long ms){
        if(ms>=6000 && id is 8 or 9 or 20){id=id==8?2:0;ms-=6000;}
        int offset=(id*150+(int)(ms%6000)/40)*1024;
        for(int y=0;y<64;y++)for(int x=0;x<128;x++)
            pixels[y*128+x]=(byte)((frames[offset+(y>>3)*128+x]&(1<<(y&7)))!=0?255:0);
        bitmap.WritePixels(new Int32Rect(0,0,128,64),pixels,128,0);
    }
    long nextGallery;
    void Render(long now){
        Paint(screen,shown.Face,now-start);
        if(now>=nextGallery && thumbnails.Count==24 && thumbnails[0].IsVisible){
            for(int i=0;i<24;i++)Paint((WriteableBitmap)thumbnails[i].Source,i,now%6000);
            nextGallery=now+80;
        }
        int id=shown.Face;
        string mode=simulated?"Aperçu PC":port==null?"Simulation":"Robot";
        timeline.Text=$"{mode}   ·   {faces[id]}"+(queue.Length>0?$"\nÉtape {index+1} / {queue.Length}":"")+
            $"\nTête {cfg.Rotation(shown.Head,shownManual):+0;-0;0}°   ·   Bras {(now<armEnd?shown.Speed:0)} %";
    }
    void Cancel(){
        queue=[];until=0;simulated=false;ambient=false;ambientDue=0;
    }
    void EndPreview(){
        if(!simulated)return;
        Cancel();
        shown=new("Repos",0,90);start=Environment.TickCount64;
        if(auto.IsChecked==true && !sleeping)ambientDue=start+cfg.Current().Interval*1000;
        log.Text="Aperçu terminé";
    }
    void Begin(string name,IEnumerable<Step> list,bool preview){
        if(preview && queue.Length>0 && !simulated && port!=null){
            log.Text="Arrêtez la séquence réelle avant de prévisualiser.";return;
        }
        Cancel();title=name;queue=list.ToArray();index=0;simulated=preview;Advance();
    }
    void Advance(){
        if(index==queue.Length){
            bool preview=simulated;
            Cancel();
            Show(new("Repos",0,90),preview);
            if(auto.IsChecked==true && !sleeping)ambientDue=Environment.TickCount64+cfg.Current().Interval*1000;
            return;
        }
        var s=queue[index];
        Show(new(title,s.Face,s.Head,s.Speed,s.Pulse),simulated,s.ManualHead);
        until=s.Ms==0?0:start+s.Ms;
        if(s.Ms==0 && !simulated)queue=[];
    }
    void Ambient(bool preview){
        var p=cfg.Current();
        int id=p.Pick(Random.Shared.Next(p.Effective.Sum()));
        ambient=true;simulated=preview;
        shown=new(p.Name,id,shown.Head);
        start=Environment.TickCount64;ambientDue=start+p.Interval*1000;
        if(!preview)Send($"EYE {id}");
        log.Text=p.Name+"  ·  "+faces[id];
    }
    void Animate(long now){
        if(until>0 && now>=until){index++;Advance();}
        if(ambientDue!=0 && now>=ambientDue && (ambient || (auto.IsChecked==true && !sleeping)))Ambient(simulated);
        Render(Math.Max(now,start));
    }
    void Personalities(StackPanel host){
        var detail=new StackPanel();
        void RefreshProfile(int i){
            cfg.Profile=i;
            var p=detail.Children;p.Clear();
            Temper T()=>cfg.Current();
            p.Add(Label("Fréquence et poids relatifs des expressions spontanées",18));
            p.Add(Range("Intervalle (s)",T().Interval,2,120,v=>cfg.Profiles[i]=T() with{Interval=v}));
            foreach(int k in Enumerable.Range(0,6))
                p.Add(Range(faces[Temper.Options[k]],T().Weights[k],0,100,v=>T().Weights[k]=v));
            p.Add(Label("Un poids nul exclut une expression. Tous à zéro conserve Observation. Les mouvements spontanés concernent uniquement les yeux."));
            p.Add(Row(Btn("Aperçu PC",()=>{
                if(queue.Length>0 && !simulated && port!=null)return;
                Cancel();Ambient(true);
            }),Btn("Appliquer",()=>{
                Stop();Save();Ambient(false);
            }),Btn("Rétablir",()=>{cfg.Profiles[i]=Temper.Presets()[i];RefreshProfile(i);}),Btn("Enregistrer",Save)));
            p.Add(Btn("Laisser le robot autonome et déconnecter",()=>{
                if(port==null){log.Text="Connectez le robot pour transférer la personnalité.";return;}
                Stop();Save();Send(T().Command);
                if(port==null)return;
                port.Dispose();port=null;status.Text="Déconnecté  •  autonomie demandée";
            }));
        }
        host.Children.Add(Choice(cfg.Profiles.Select(p=>p.Name).ToArray(),cfg.Profile,RefreshProfile));
        host.Children.Add(detail);RefreshProfile(cfg.Profile);
    }
    bool CanCreateScenario(string name)=>name.Length>0 &&
        !cfg.Rules.Any(r=>r.Name.Equals(name,StringComparison.OrdinalIgnoreCase));

    int CreateScenario(string name,int? duplicate=null){
        cfg.Rules=[..cfg.Rules,new(name,0,90)];
        cfg.Tracks.Add(duplicate is int i?[..cfg.Tracks[i]]:[new(0,90,0,350,1000)]);
        return cfg.Rules.Length-1;
    }

    void ScenarioList(StackPanel host){
        var picker=new ComboBox{MinWidth=185,MaxWidth=220,Padding=new Thickness(7)};
        var name=new TextBox{Width=170,MaxLength=36,Padding=new Thickness(6),ToolTip="Nom du scénario manuel"};
        void Select(int i){
            picker.ItemsSource=cfg.Rules.Select(r=>r.Name).ToArray();
            picker.SelectedIndex=i;
        }
        picker.SelectionChanged+=(_,_)=>{
            if(picker.SelectedIndex>=0)EditStep(picker.SelectedIndex,0);
        };
        void Add(bool duplicate){
            int i=picker.SelectedIndex;
            string value=name.Text.Trim();
            if(!CanCreateScenario(value)){
                log.Text="Saisissez un nouveau nom dans le champ à droite du scénario.";return;
            }
            name.Clear();Select(CreateScenario(value,duplicate?i:null));
        }
        void Delete(){
            int i=picker.SelectedIndex;
            if(i<6){log.Text="Les six déclencheurs Windows sont conservés.";return;}
            if(MessageBox.Show(this,$"Supprimer « {cfg.Rules[i].Name} » ?","Scénarios",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
            cfg.Rules=cfg.Rules.Where((_,k)=>k!=i).ToArray();
            cfg.Graphs=cfg.Graphs.Where(k=>k.Key!=i).ToDictionary(k=>k.Key>i?k.Key-1:k.Key,k=>k.Value);
            cfg.Tracks.RemoveAt(i);Select(i-1);
        }
        host.Children.Add(Row(picker,Label("Nom"),name,Btn("Créer",()=>Add(false)),Btn("Dupliquer",()=>Add(true)),Btn("Retirer",Delete,"#96461C")));
        host.Children.Add(Btn("Ouvrir l’éditeur de graphe",()=>Select(GraphEditor(picker.SelectedIndex))));
        host.Children.Add(editor);Select(0);
    }

    bool TestStudio(){
        GraphEditor(3,true);
        if(thumbnails.Count!=24 || cfg.Tracks.Count!=6)return false;
        cfg.Tracks[0]=[new(8,75,0,350,6000),new(2,75,0,350,0)];
        EditStep(0,1);
        Begin("Test",cfg.Tracks[0],true);
        long boundary=until;
        Animate(boundary-1);
        if(index!=0 || shown.Face!=8)return false;
        Animate(boundary);
        if(index!=1 || shown.Face!=2 || until!=0 || !simulated)return false;
        EndPreview();
        if(simulated || queue.Length!=0)return false;
        Begin("Test",[new(13,90,50,100,250)],true);
        Animate(until);
        if(shown.Face!=0 || queue.Length!=0 || simulated)return false;
        foreach(int i in Enumerable.Range(0,24))Paint(screen,i,720);
        Ambient(true);
        return simulated && ambient && ambientDue>start;
    }

    void EditStep(int i,int selected){
        var p=editor.Children;p.Clear();
        var track=cfg.Tracks[i];
        Rule R()=>cfg.Rules[i];
        Step S()=>track[selected];
        var check=new CheckBox{Content="Activer cette règle",IsChecked=R().Enabled,Margin=new Thickness(7)};
        check.Click+=(_,_)=>cfg.Rules[i]=R() with{Enabled=check.IsChecked==true};
        if(i<6){
            p.Add(check);
            p.Add(Range("Délai entre réactions (s)",R().Cool,0,300,v=>cfg.Rules[i]=R() with{Cool=v}));
        }else p.Add(Label("Scénario manuel"));
        var strip=new StackPanel{Orientation=Orientation.Horizontal};
        var scroller=new ScrollViewer{Content=strip,HorizontalScrollBarVisibility=ScrollBarVisibility.Auto,VerticalScrollBarVisibility=ScrollBarVisibility.Disabled};
        p.Add(scroller);
        string Caption(int k)=>$"{k+1}   {faces[track[k].Face]}\n"+(track[k].Ms==0?"Maintenir":$"{track[k].Ms/1000d:0.##} s");
        foreach(int k in Enumerable.Range(0,track.Count))
            strip.Children.Add(Btn(Caption(k),()=>EditStep(i,k),k==selected?"#126B61":"#395365"));
        scroller.Loaded+=(_,_)=>((Button)strip.Children[selected]).BringIntoView();
        void Update(Step s){track[selected]=s;((Button)strip.Children[selected]).Content=Caption(selected);}
        void Move(int delta){
            int k=selected+delta;
            if(k<0 || k>=track.Count)return;
            (track[selected],track[k])=(track[k],track[selected]);
            if(track[selected].Ms==0 && selected<track.Count-1)track[selected]=track[selected] with{Ms=1000};
            if(track[k].Ms==0 && k<track.Count-1)track[k]=track[k] with{Ms=1000};
            EditStep(i,k);
        }
        p.Add(Row(Btn("+ Étape",()=>{
            if(track[^1].Ms==0)track[^1]=track[^1] with{Ms=1000};
            track.Add(new(0,90,0,350,1000));EditStep(i,track.Count-1);
        }),Btn("←",()=>Move(-1)),Btn("→",()=>Move(1)),Btn("Supprimer",()=>{
            if(track.Count>1){track.RemoveAt(selected);EditStep(i,Math.Min(selected,track.Count-1));}
        })));
        p.Add(Row(Choice(faces,S().Face,v=>{Update(S() with{Face=v});Begin("Aperçu",[S()],true);}),
            Btn("Voir cette étape",()=>Begin("Aperçu",[S()],true))));
        int minimum=selected==track.Count-1?0:50;
        var precise=new TextBox{Width=75,Padding=new Thickness(4),Text=S().Ms.ToString()};
        var duration=Range("Durée (ms, 0 = fixe)",S().Ms,minimum,60000,v=>{
            Update(S() with{Ms=v});precise.Text=v.ToString();
        },50);
        precise.LostFocus+=(_,_)=>{
            if(int.TryParse(precise.Text,out int ms)){
                ms=Math.Clamp(ms,minimum,60000);
                ((Slider)duration.Children[1]).Value=ms;
                Update(S() with{Ms=ms});
            }
            precise.Text=S().Ms.ToString();
        };
        duration.Children.Add(precise);p.Add(duration);
        p.Add(Range("Gauche −   /   + Droite (°)",S().Head-90,-90,90,v=>Update(S() with{Head=90+v})));
        p.Add(Range("Bras (%)",S().Speed,-100,100,v=>Update(S() with{Speed=v})));
        p.Add(Range("Impulsion (ms)",S().Pulse,50,2000,v=>Update(S() with{Pulse=v}),50));
        p.Add(Row(Btn("Aperçu PC",()=>Begin(R().Name,track,true)),Btn("Jouer sur le robot",()=>{
            if(port==null){log.Text="Connectez le robot ou choisissez Aperçu PC.";return;}
            Begin(R().Name,track,false);
        },"#96461C"),Btn("Enregistrer",Save)));
    }
}
