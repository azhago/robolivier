using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Text.Json;

partial class Config {
    public Dictionary<int,Flow> Graphs {get;set;}=new();
}
record Block(int Id,string Kind,double X,double Y,Step Data);
record Edge(int From,int To);
class Flow {
    public List<Block> Blocks {get;set;}=[];
    public List<Edge> Links {get;set;}=[];
    public Flow Copy()=>new(){Blocks=[..Blocks],Links=[..Links]};
    public static Flow Import(List<Step> track){
        Flow graph=new();
        graph.Blocks.Add(new(0,"Départ",36,160,new(0,90,0,0,0)));
        for(int i=0;i<track.Count;i++){
            graph.Blocks.Add(new(i+1,"Étape",36+218*(i+1),160,track[i]));
            graph.Links.Add(new(i,i+1));
        }
        return graph;
    }
    public List<Step> Compile(List<int[]>? groups=null){
        var remaining=Blocks.ToDictionary(b=>b.Id);
        if(!remaining.Remove(0) || remaining.Count==0)throw new InvalidOperationException("Ajoutez une action.");
        if(Links.Any(e=>e.To==0 || !remaining.ContainsKey(e.To) || e.From!=0 && !remaining.ContainsKey(e.From)))
            throw new InvalidOperationException("Connexion incorrecte.");
        List<Step> result=[];
        Step state=new(0,90,0,0,0);
        while(remaining.Count>0){
            var ready=remaining.Values.Where(b=>Links.Any(e=>e.To==b.Id) &&
                !Links.Any(e=>e.To==b.Id && remaining.ContainsKey(e.From))).ToList();
            if(ready.Count==0)throw new InvalidOperationException("Reliez chaque bloc au départ et retirez les boucles.");
            var duplicate=ready.GroupBy(b=>b.Kind).FirstOrDefault(group=>group.Count()>1);
            if(duplicate!=null)
                throw new InvalidOperationException($"Deux blocs « {duplicate.Key} » en parallèle. Reliez-les en série.");
            if(ready.Count>1 && ready.Any(b=>b.Kind=="Repos"))
                throw new InvalidOperationException("Placez le repos après les actions parallèles.");
            int duration=ready.Max(b=>b.Data.Ms);
            // Dedicated blocks override only their channel, independent of creation order.
            var baseline=ready.FirstOrDefault(b=>b.Kind=="Étape");
            state=baseline==null ? state with{Speed=0,Pulse=0,Ms=duration}
                                 : baseline.Data with{Ms=duration};
            foreach(var b in ready){
                var d=b.Data;
                state=b.Kind switch {
                    "Expression"=>state with{Face=d.Face},
                    "Tête"=>state with{Head=d.Head,ManualHead=true},
                    "Bras"=>state with{Speed=d.Speed,Pulse=d.Pulse},
                    "Repos"=>new(0,90,0,0,duration),
                    _=>state
                };
                remaining.Remove(b.Id);
            }
            if(duration==0 && remaining.Count>0)throw new InvalidOperationException("Une durée nulle est réservée à la dernière étape.");
            groups?.Add(ready.Select(b=>b.Id).ToArray());
            result.Add(state);
        }
        return result;
    }
    public static bool Test(){
        var mail=Import([new(3,90,0,350,700),new(5,105,0,350,2200)]);
        mail.Blocks.Add(new(3,"Tête",250,300,new(0,60,0,0,1000)));
        mail.Links.AddRange([new(0,3),new(3,2)]);
        if(mail.Compile()[0]!=new Step(3,60,0,350,1000,true))return false;
        mail.Blocks.Add(new(4,"Bras",250,420,new(0,90,-50,800,800)));
        mail.Links.AddRange([new(0,4),new(4,2)]);
        mail.Blocks.Reverse();
        var combined=mail.Compile();
        if(!combined.SequenceEqual([new Step(3,60,-50,800,1000,true),new Step(5,105,0,350,2200)]))return false;
        var first=combined[0];
        if(new Config().Frame(new("Mail",first.Face,first.Head,first.Speed,first.Pulse),first.ManualHead)!="RUN 3 120 -50 800 1500")return false;
        mail.Blocks.Add(new(5,"Tête",250,540,new(0,120,0,0,500)));
        mail.Links.Add(new(0,5));
        try{mail.Compile();return false;}catch(InvalidOperationException ex) when(ex.Message.Contains("Tête")){}
        List<Step> track=[new(3,90,0,0,500),new(2,80,0,350,0)];
        var g=Import(track);
        if(!g.Compile().SequenceEqual(track))return false;
        g.Blocks[1]=g.Blocks[1] with{Kind="Tête",Data=new(0,120,0,0,500)};
        g.Blocks[2]=g.Blocks[2] with{Kind="Bras",Data=new(0,90,-50,1000,1000)};
        g.Links=[new(0,1),new(0,2)];
        if(JsonSerializer.Deserialize<Flow>(JsonSerializer.Serialize(g))!.Compile().Single()!=new Step(0,120,-50,1000,1000,true))return false;
        g.Links.Add(new(1,1));
        try{g.Compile();return false;}catch(InvalidOperationException){return true;}
    }
}

partial class PanelWindow {
    int GraphEditor(int slot,bool testing=false){
        Flow LoadGraph(int i){
            var steps=cfg.Tracks[i];
            if(cfg.Graphs.TryGetValue(i,out var saved) && saved.Compile().SequenceEqual(steps))return saved.Copy();
            return Flow.Import(steps);
        }
        var rule=cfg.Rules[slot];
        var graph=LoadGraph(slot);
        var window=new Window{Title="Robolivier   /   "+rule.Name,Width=Math.Min(1360,SystemParameters.WorkArea.Width*.95),
            Height=Math.Min(850,SystemParameters.WorkArea.Height*.94),MinWidth=800,MinHeight=500,FontSize=15};
        Theme(window);
        if(!testing)window.Owner=this;
        var zoom=new Slider{Minimum=.45,Maximum=1.5,Value=1,Margin=new Thickness(14)};
        var dock=new DockPanel();
        window.Content=dock;
        var dots=new DrawingBrush(new GeometryDrawing(ColorOf("#364359"),null,new EllipseGeometry(new Point(1,1),1,1))){
            ViewportUnits=BrushMappingMode.Absolute,Viewport=new Rect(0,0,24,24),TileMode=TileMode.Tile,
            ViewboxUnits=BrushMappingMode.Absolute,Viewbox=new Rect(0,0,24,24)};
        var board=new Canvas{Background=dots,Width=2400,Height=1500};
        var scroll=new ScrollViewer{Content=board,HorizontalScrollBarVisibility=ScrollBarVisibility.Auto,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
        var palette=new StackPanel{Margin=new Thickness(8)};
        var props=new StackPanel{Margin=new Thickness(8)};
        var note=new TextBlock{Margin=new Thickness(16),Foreground=Brushes.Aquamarine,TextWrapping=TextWrapping.Wrap};
        var history=new Stack<Flow>();
        var redo=new Stack<Flow>();
        var previewBitmap=new System.Windows.Media.Imaging.WriteableBitmap(128,64,96,96,PixelFormats.Gray8,null);
        int previewFace=-1;
        long previewStart=0;
        int selected=graph.Blocks.First(b=>b.Id!=0).Id;
        int? source=null;
        List<int[]> playing=[];
        int last=-1;
        bool dirty=false;
        string Color(string kind)=>kind switch{
            "Bras"=>"#F197BC","Tête"=>"#89ACFF","Attente"=>"#FBC875","Départ"=>"#BEA2FF",_=>"#63E6BE"};
        void Hint()=>note.Text="Reliez la sortie droite à une entrée gauche par deux clics. Plusieurs sorties déclenchent des actions en parallèle. Clic droit sur un lien pour le retirer.";
        void Remember(){
            history.Push(graph.Copy());redo.Clear();dirty=true;
        }
        void Restore(Stack<Flow> from,Stack<Flow> to){
            if(!from.TryPop(out var previous))return;
            to.Push(graph);graph=previous;source=null;selected=0;dirty=true;Draw();
        }
        void Add(string kind){
            Remember();
            int id=graph.Blocks.Max(b=>b.Id)+1;
            var data=kind=="Bras"?new Step(0,90,-50,1000,1000):new Step(0,90,0,0,1000);
            double x=scroll.HorizontalOffset/zoom.Value+50,y=scroll.VerticalOffset/zoom.Value+42;
            while(graph.Blocks.Any(b=>Math.Abs(b.X-x)<186 && Math.Abs(b.Y-y)<100))y+=112;
            graph.Blocks.Add(new(id,kind,x,y,data));
            selected=id;Draw();
            scroll.ScrollToVerticalOffset(Math.Max(scroll.VerticalOffset,(y+120)*zoom.Value-scroll.ViewportHeight));
        }
        void Run(bool preview){
            if(!preview && port==null){note.Text="Connectez Robolivier avant de jouer.";return;}
            try{
                var groups=new List<int[]>();
                var steps=graph.Compile(groups);
                if(preview && queue.Length>0 && !simulated){note.Text="Arrêtez la lecture en cours.";return;}
                Begin(rule.Name,steps,preview);
                playing=groups;last=-1;
                note.Text=preview?"Simulation locale":"Lecture sur le robot";
            }catch(InvalidOperationException ex){note.Text=ex.Message;}
        }
        void Commit(){
            try{
                cfg.Tracks[slot]=graph.Compile();
                cfg.Graphs[slot]=graph.Copy();
                Save();note.Text=log.Text;dirty=log.Text!="Profil enregistré";EditStep(slot,0);
            }catch(InvalidOperationException ex){note.Text=ex.Message;}
        }
        void Place(UIElement item,Dock side){
            DockPanel.SetDock(item,side);dock.Children.Add(item);
        }
        var picker=new ComboBox{Width=230,Margin=new Thickness(5),ItemsSource=cfg.Rules.Select(r=>r.Name).ToArray(),SelectedIndex=slot};
        var name=new TextBox{Width=190,MaxLength=36,Padding=new Thickness(8),Margin=new Thickness(5)};
        bool CanLeave(){
            if(!dirty)return true;
            var answer=MessageBox.Show(window,$"Enregistrer les modifications de « {rule.Name} » ?",
                "Scénarios",MessageBoxButton.YesNoCancel);
            if(answer==MessageBoxResult.Yes)Commit();
            return answer==MessageBoxResult.No || !dirty;
        }
        void OpenScenario(int i){
            if(playing.Count>0 && title==rule.Name && queue.Length>0){
                if(simulated)EndPreview();else Stop();
            }
            playing.Clear();
            last=-1;
            slot=i;
            rule=cfg.Rules[i];
            graph=LoadGraph(i);
            selected=graph.Blocks.First(b=>b.Id!=0).Id;
            source=null;
            dirty=false;
            history.Clear();
            redo.Clear();
            window.Title="Robolivier   /   "+rule.Name;
            Hint();Draw();Fit();
        }
        picker.SelectionChanged+=(_,_)=>{
            int i=picker.SelectedIndex;
            if(i<0 || i==slot)return;
            if(CanLeave())OpenScenario(i);
            else picker.SelectedIndex=slot;
        };
        void Create(){
            string value=name.Text.Trim();
            if(!CanCreateScenario(value)){
                note.Text="Choisissez un nom de scénario unique et non vide.";
                name.Focus();return;
            }
            if(!CanLeave())return;
            OpenScenario(CreateScenario(value));
            picker.ItemsSource=cfg.Rules.Select(r=>r.Name).ToArray();
            picker.SelectedIndex=slot;
            name.Clear();
            if(!testing)Commit();
        }
        var scenarios=new WrapPanel{Background=ColorOf("#101624")};
        foreach(var item in new UIElement[]{Label("Scénario",17),picker,Label("Nouveau nom"),name,Btn("+ Créer",Create,"#106B5D")})
            scenarios.Children.Add(item);
        Place(scenarios,Dock.Top);
        var toolbar=new WrapPanel{Background=ColorOf("#171F30")};
        foreach(var item in new UIElement[]{Btn("Annuler",()=>Restore(history,redo),"#33435C"),
            Btn("Rétablir",()=>Restore(redo,history),"#33435C"),Btn("▷  Simuler",()=>Run(true)),
            Btn("Jouer sur le robot",()=>Run(false),"#315497"),Btn("■  STOP",()=>{Stop();note.Text="Arrêt";},"#A63C4E"),
            Btn("Enregistrer",Commit),Btn("Fermer",window.Close,"#33435C")})toolbar.Children.Add(item);
        Place(toolbar,Dock.Top);Place(note,Dock.Bottom);
        var workspace=new Grid();
        dock.Children.Add(workspace);
        void Column(UIElement content,GridLength width,double min,double max){
            Grid.SetColumn(content,workspace.ColumnDefinitions.Count);
            workspace.ColumnDefinitions.Add(new ColumnDefinition{Width=width,MinWidth=min,MaxWidth=max});
            workspace.Children.Add(content);
        }
        ScrollViewer Side(StackPanel panel)=>new(){Content=panel,Background=ColorOf("#171F30"),
            VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled};
        GridSplitter Splitter()=>new(){HorizontalAlignment=HorizontalAlignment.Stretch,VerticalAlignment=VerticalAlignment.Stretch,
            ResizeDirection=GridResizeDirection.Columns,ResizeBehavior=GridResizeBehavior.PreviousAndNext,
            Cursor=Cursors.SizeWE,ToolTip="Glisser pour ajuster la largeur"};
        Column(Side(palette),new GridLength(196),153,275);
        Column(Splitter(),new GridLength(12),12,12);
        Column(scroll,new GridLength(1,GridUnitType.Star),135,double.PositiveInfinity);
        Column(Splitter(),new GridLength(12),12,12);
        Column(Side(props),new GridLength(280),218,340);
        palette.Children.Add(Label("Blocs",22));
        foreach(string kind in new[]{"Expression","Tête","Bras","Attente","Repos","Étape"}){
            var button=Btn("+   "+kind,()=>Add(kind),"#202B40");
            button.Foreground=ColorOf(Color(kind));button.HorizontalContentAlignment=HorizontalAlignment.Left;
            palette.Children.Add(button);
        }
        palette.Children.Add(Label("Zoom"));palette.Children.Add(zoom);
        zoom.ValueChanged+=(_,_)=>board.LayoutTransform=new ScaleTransform(zoom.Value,zoom.Value);
        void Fit(){
            double width=graph.Blocks.Max(b=>b.X)+205;
            double height=graph.Blocks.Max(b=>b.Y)+120;
            zoom.Value=Math.Clamp(Math.Min(scroll.ViewportWidth/width,scroll.ViewportHeight/height),zoom.Minimum,1);
            scroll.ScrollToHome();
        }
        palette.Children.Add(Btn("Ajuster à la vue",Fit));
        window.ContentRendered+=(_,_)=>Fit();
        void PreviewFace(int face){
            previewFace=face;
            previewStart=Environment.TickCount64;
            Paint(previewBitmap,face,0);
        }
        void Inspect(Block b){
            props.Children.Clear();
            props.Children.Add(Label("Propriétés",19));props.Children.Add(Label(b.Kind,23));
            bool hasFace=b.Kind is "Expression" or "Étape" or "Repos";
            previewFace=-1;
            if(hasFace)PreviewFace(b.Kind=="Repos"?0:b.Data.Face);
            var display=new Image{Source=hasFace?previewBitmap:screen,MaxWidth=260,MaxHeight=130,Margin=new Thickness(8),Stretch=Stretch.Uniform};
            RenderOptions.SetBitmapScalingMode(display,BitmapScalingMode.NearestNeighbor);
            props.Children.Add(Label(hasFace?"Aperçu du bloc":"Aperçu OLED",13));
            props.Children.Add(display);
            if(b.Id==0){props.Children.Add(Label(rule.Name));return;}
            Step Current()=>graph.Blocks.First(n=>n.Id==b.Id).Data;
            void Update(Step value){
                Remember();
                int k=graph.Blocks.FindIndex(n=>n.Id==b.Id);
                graph.Blocks[k]=graph.Blocks[k] with{Data=value};Draw(false);
            }
            void Control(string text,int value,int min,int max,int tick,Action<int> change){
                var label=Label(text+"   "+value);
                var slider=new Slider{Minimum=min,Maximum=max,Value=value,TickFrequency=tick,IsSnapToTickEnabled=true,Margin=new Thickness(14,3,14,10)};
                slider.ValueChanged+=(_,_)=>{label.Text=text+"   "+slider.Value;change((int)slider.Value);};
                props.Children.Add(label);props.Children.Add(slider);
            }
            var d=b.Data;
            if(b.Kind is "Expression" or "Étape")props.Children.Add(Choice(faces,d.Face,v=>{
                if(v<0)return;
                PreviewFace(v);
                Update(Current() with{Face=v});
            }));
            if(b.Kind=="Tête")Control("Gauche / Droite",d.Head-90,-30,30,1,v=>Update(Current() with{Head=90+v}));
            if(b.Kind=="Étape")Control("Position",d.Head,0,180,1,v=>Update(Current() with{Head=v}));
            if(b.Kind=="Bras")Control("Lent → Rapide",-40-d.Speed,0,60,1,v=>Update(Current() with{Speed=-40-v}));
            if(b.Kind=="Étape")Control("Bras (%)",d.Speed,-100,100,1,v=>Update(Current() with{Speed=v}));
            if(b.Kind is "Bras" or "Étape")Control("Impulsion (ms)",d.Pulse,0,2000,50,v=>Update(Current() with{Pulse=v,Ms=b.Kind=="Bras"?v:Current().Ms}));
            if(b.Kind!="Bras")Control("Durée (ms)",d.Ms,0,60000,50,v=>Update(Current() with{Ms=v}));
            props.Children.Add(Btn("Supprimer le bloc",()=>{
                Remember();graph.Blocks.RemoveAll(n=>n.Id==b.Id);
                graph.Links.RemoveAll(e=>e.From==b.Id || e.To==b.Id);selected=0;source=null;Draw();
            },"#883C52"));
        }
        void Draw(bool inspect=true){
            board.Children.Clear();
            board.Width=Math.Max(2400,graph.Blocks.Max(b=>b.X)+350);
            board.Height=Math.Max(1500,graph.Blocks.Max(b=>b.Y)+220);
            foreach(var edge in graph.Links){
                var a=graph.Blocks.First(b=>b.Id==edge.From);
                var b=graph.Blocks.First(b=>b.Id==edge.To);
                var curve=new System.Windows.Shapes.Path{Stroke=ColorOf("#8299BD"),StrokeThickness=4,Cursor=Cursors.Hand,
                    Data=new PathGeometry([new PathFigure(new Point(a.X+176,a.Y+42),
                        [new BezierSegment(new(a.X+255,a.Y+42),new(b.X-80,b.Y+42),new(b.X,b.Y+42),true)],false)])};
                curve.MouseRightButtonDown+=(_,e)=>{Remember();graph.Links.Remove(edge);Draw();e.Handled=true;};
                board.Children.Add(curve);
            }
            foreach(var b in graph.Blocks){
                var data=b.Data;
                string detail=b.Kind switch{
                    "Départ"=>rule.Name,"Tête"=>$"{data.Head-90:+0;-0;0}°","Bras"=>$"{-40-data.Speed}  ·  {data.Pulse} ms",
                    "Attente" or "Repos"=>$"{data.Ms} ms",_=>faces[data.Face]+" · "+data.Ms+" ms"};
                var titleText=Label(b.Kind,17);titleText.Foreground=ColorOf(Color(b.Kind));
                var caption=Label(detail,13);caption.Foreground=Brushes.LightSteelBlue;
                var content=new StackPanel{Margin=new Thickness(10,4,0,0)};
                content.Children.Add(titleText);content.Children.Add(caption);
                bool live=last>=0 && last<playing.Count && playing[last].Contains(b.Id);
                var card=new Border{Child=content,Width=176,Height=84,Background=ColorOf(live?"#245B53":"#202B40"),
                    CornerRadius=new CornerRadius(12),BorderThickness=new Thickness(2),
                    BorderBrush=ColorOf(selected==b.Id || live?Color(b.Kind):"#374860"),Cursor=Cursors.SizeAll};
                Canvas.SetLeft(card,b.X);Canvas.SetTop(card,b.Y);board.Children.Add(card);
                Point offset=default;
                card.MouseLeftButtonDown+=(_,e)=>{offset=e.GetPosition(card);card.CaptureMouse();e.Handled=true;};
                card.MouseMove+=(_,e)=>{
                    if(!card.IsMouseCaptured)return;
                    var point=e.GetPosition(board);
                    Canvas.SetLeft(card,Math.Max(12,point.X-offset.X));Canvas.SetTop(card,Math.Max(0,point.Y-offset.Y));
                };
                card.MouseLeftButtonUp+=(_,e)=>{
                    if(!card.IsMouseCaptured)return;
                    card.ReleaseMouseCapture();selected=b.Id;
                    var moved=b with{X=Canvas.GetLeft(card),Y=Canvas.GetTop(card)};
                    if(moved!=b){Remember();graph.Blocks[graph.Blocks.IndexOf(b)]=moved;}
                    Draw();e.Handled=true;
                };
                void Port(bool output){
                    var dot=new Ellipse{Width=18,Height=18,Fill=ColorOf(Color(b.Kind)),Cursor=Cursors.Hand,
                        ToolTip=output?"Sortie":"Entrée",Stroke=Brushes.Black,StrokeThickness=2};
                    Canvas.SetLeft(dot,b.X+(output?167:-9));Canvas.SetTop(dot,b.Y+33);board.Children.Add(dot);
                    dot.MouseLeftButtonDown+=(_,e)=>{
                        e.Handled=true;
                        if(output){source=b.Id;note.Text="Sélectionnez le point gauche du bloc suivant.";return;}
                        if(source is not int from || from==b.Id){note.Text="Choisissez la sortie d’un autre bloc.";return;}
                        Edge link=new(from,b.Id);
                        if(!graph.Links.Contains(link)){Remember();graph.Links.Add(link);}
                        source=null;Hint();Draw();
                    };
                }
                if(b.Id!=0)Port(false);
                Port(true);
            }
            if(inspect)Inspect(graph.Blocks.First(b=>b.Id==selected));
        }
        var timer=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromMilliseconds(40)};
        timer.Tick+=(_,_)=>{
            if(previewFace>=0)Paint(previewBitmap,previewFace,(Environment.TickCount64-previewStart)%6000);
            if(playing.Count==0 || Mouse.Captured!=null)return;
            int current=queue.Length==0 || title!=rule.Name?-1:index;
            if(current==last)return;
            last=current;
            if(last<0){playing.Clear();note.Text="Lecture terminée";}
            Draw(false);
        };
        window.Closing+=(_,e)=>{
            e.Cancel=!CanLeave();
        };
        window.Closed+=(_,_)=>timer.Stop();
        Hint();Draw();
        if(testing){
            foreach(int width in new[]{800,1300}){
                dock.Measure(new Size(width,550));
                dock.Arrange(new Rect(0,0,width,550));
                dock.UpdateLayout();
                if(scroll.ActualWidth<135 || props.ActualWidth<175)throw new InvalidOperationException("Panneau tronqué");
            }
            if(window.WindowState!=WindowState.Normal ||
                !dock.Children.OfType<Grid>().Any(g=>g.Children.OfType<GridSplitter>().Count()==2))
                throw new InvalidOperationException("Redimensionnement du graphe indisponible");
            Add("Expression");
            props.Children.OfType<ComboBox>().Single().SelectedIndex=3;
            if(previewFace!=3 || props.Children.OfType<Image>().Single().Source==screen ||
                graph.Blocks.Last().Data.Face!=3 || queue.Length!=0)
                throw new InvalidOperationException("Aperçu de bloc incorrect");
            Restore(history,redo);
            Restore(history,redo);
            Add("Bras");
            Restore(history,redo);
            if(graph.Blocks.Count!=cfg.Tracks[slot].Count+1)throw new InvalidOperationException("Annulation incorrecte");
            dirty=false;
            picker.SelectedIndex=2;
            if(slot!=2 || !graph.Compile().SequenceEqual(cfg.Tracks[2]))throw new InvalidOperationException("Sélection incorrecte");
            name.Text="  Test manuel  ";
            Create();
            if(slot!=6 || rule.Name!="Test manuel" || picker.SelectedIndex!=6 || history.Count!=0)
                throw new InvalidOperationException("Création incorrecte");
            name.Text="TEST MANUEL";
            Create();
            if(cfg.Rules.Length!=7)throw new InvalidOperationException("Doublon accepté");
            picker.SelectedIndex=3;
            cfg.Rules=cfg.Rules[..6];
            cfg.Tracks.RemoveAt(6);
            window.Close();
            return slot;
        }
        timer.Start();window.ShowDialog();
        return slot;
    }
}
