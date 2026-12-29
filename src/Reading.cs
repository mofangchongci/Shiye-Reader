using System.Windows.Media.Animation;
using System.Windows.Threading;
using System.Windows.Media.Imaging;
using System.Speech.Synthesis;
using static Store;
namespace Reader;
public partial class Main{
 sealed class Leaf{
  public int Index;public StackPanel Root,Paragraphs=new();public TextBlock Body,Title,Label;
  public double Y=>VisualTreeHelper.GetOffset(Root).Y;
 }
 readonly List<Leaf> leaves=new();
 StackPanel stream;Grid surface;Border upper,lower,drawer;Button mark,play;
 TextBlock chapterHint,percentage,notice,clockText;
 ProgressBar line;DispatcherTimer idle,persist,toastTimer;
 int revision,theme,fontSize,column,pace,indent,para;double spacing;
 string font,filter;
 bool editing,automatic,focus,full,moving;
 WindowState previousState;WindowStyle previousStyle;ResizeMode previousResize;
 double target,lastFrame,autoY,restoreTail;
 int restoreIndex=-1;
 Brush ink,muted,tint,sheet,chrome;
 HashSet<int> loading=new();Dictionary<int,string> failed=new();
 DateTime lastSave;
 static readonly string[][] colors={
  new[]{"#F8F7F2","#262E2D","#737B75","#287760","#FFFEFA"},
  new[]{"#F3E5CE","#403429","#887357","#976032","#FAEFDC"},
  new[]{"#E2EEE6","#223E34","#577666","#24684F","#F1F8F3"},
  new[]{"#191E23","#CDD3D6","#939EA6","#87C5B3","#232A30"},
  new[]{"#FFFFFF","#22262B","#707981","#49678C","#F7F9FB"}};
 static void Tween(UIElement element,DependencyProperty prop,double from,double to,int ms){
  var a=new DoubleAnimation(from,to,TimeSpan.FromMilliseconds(SystemParameters.ClientAreaAnimation?ms:0)){EasingFunction=new CubicEase{EasingMode=EasingMode.EaseOut}};
  element.BeginAnimation(prop,a);
 }
 static void Slide(FrameworkElement e,double x,double y){
  if(!SystemParameters.ClientAreaAnimation)return;
  var t=new TranslateTransform();e.RenderTransform=t;
  var anim=new DoubleAnimation(x,0,TimeSpan.FromMilliseconds(245)){EasingFunction=new CubicEase{EasingMode=EasingMode.EaseOut}};
  t.BeginAnimation(TranslateTransform.XProperty,anim);anim.From=y;t.BeginAnimation(TranslateTransform.YProperty,anim);
  Tween(e,OpacityProperty,0,1,210);
 }
 static TextBlock LabelOf(string s,double size,Brush brush)=>new(){Text=s,FontSize=size,Foreground=brush,VerticalAlignment=VerticalAlignment.Center,TextTrimming=TextTrimming.CharacterEllipsis};
 Button ActionButton(string name,Action fn,string glyph="",string tip=""){
  var b=Btn(name,fn);b.Background=Brushes.Transparent;b.Foreground=ink;b.Padding=new(11,8,11,8);b.FontSize=14;b.Focusable=false;
  if(glyph!=""){var h=new StackPanel{Orientation=Orientation.Horizontal};h.Children.Add(new TextBlock{FontFamily=new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets"),Text=glyph,FontSize=16,VerticalAlignment=VerticalAlignment.Center});
   if(name!="")h.Children.Add(new TextBlock{Text=name,Margin=new(8,0,0,0)});b.Content=h;}
  b.ToolTip=tip!=""?tip:name;b.MouseEnter+=(_,_)=>b.Background=ColorOf("#19809791");b.MouseLeave+=(_,_)=>b.Background=Brushes.Transparent;return b;
 }
 void Palette(){
  var c=colors[theme];sheet=ColorOf(c[0]);ink=ColorOf(c[1]);muted=ColorOf(c[2]);tint=ColorOf(c[3]);chrome=ColorOf(c[4]);
 }
 void BeginReader(){
  Area.Children.Clear();Panel.Margin=new(0);Heading.Visibility=Tools.Visibility=Footer.Visibility=Visibility.Collapsed;
  editing=false;focus=full=moving=automatic=false;leaves.Clear();loading=new();failed=new();
  revision++;theme=Math.Clamp(Get("theme",0),0,colors.Length-1);Palette();
  fontSize=Math.Clamp(Get("size",22),12,54);font=Get("font","Microsoft YaHei UI");spacing=Get("spacing",1.85);column=Get("measure",748);
  indent=Get("indent",2);para=Get("paragraph",8);pace=Get("pace",36);filter=Get("replace","");
  surface=new Grid();Area.Children.Add(surface);
  surface.RowDefinitions.Add(new(){Height=new GridLength(64)});surface.RowDefinitions.Add(new());surface.RowDefinitions.Add(new(){Height=new GridLength(52)});
  paper=new Grid();Grid.SetRow(paper,1);surface.Children.Add(paper);
  stream=new StackPanel{MaxWidth=column,Margin=new(36,0,36,0),HorizontalAlignment=HorizontalAlignment.Stretch};
  scroll=new ScrollViewer{Content=stream,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,VerticalScrollBarVisibility=ScrollBarVisibility.Hidden,PanningMode=PanningMode.VerticalOnly,CanContentScroll=false,Focusable=true};
  paper.Children.Add(scroll);
  scroll.PreviewMouseWheel+=(_,e)=>{if(Keyboard.Modifiers==ModifierKeys.Control)Adjust("size",e.Delta>0?1:-1);else Glide(-e.Delta*1.12);e.Handled=true;};
  InitModes();InitGestures();InitDecor();
  scroll.ScrollChanged+=OnScrolled;
  scroll.OpacityMask=new LinearGradientBrush{StartPoint=new Point(0,0),EndPoint=new Point(0,1),GradientStops=new GradientStopCollection{new(Colors.Transparent,0),new(Colors.Black,.026),new(Colors.Black,.962),new(Colors.Transparent,1)}};
  scroll.PreviewMouseLeftButtonDown+=(_,_)=>{CloseDrawer();Reveal();};
  surface.MouseMove+=ShowControls;
  notice=LabelOf("",13,chrome);notice.HorizontalAlignment=HorizontalAlignment.Center;notice.VerticalAlignment=VerticalAlignment.Bottom;notice.MaxWidth=730;notice.Padding=new(18,10,18,10);notice.Margin=new(0,0,0,14);notice.Visibility=Visibility.Collapsed;notice.IsHitTestVisible=false;paper.Children.Add(notice);
  idle=new(){Interval=TimeSpan.FromSeconds(3.2)};idle.Tick+=(_,_)=>{if(!upper.IsMouseOver&&!lower.IsMouseOver&&drawer==null&&!focus){ToggleBars(false);idle.Stop();}};
  toastTimer=new(){Interval=TimeSpan.FromSeconds(3)};toastTimer.Tick+=(_,_)=>{toastTimer.Stop();notice.Visibility=Visibility.Collapsed;};
  persist=new(){Interval=TimeSpan.FromSeconds(1)};persist.Tick+=(_,_)=>{clockText.Text=DateTime.Now.ToString("HH:mm");if(DateTime.UtcNow-lastSave>TimeSpan.FromSeconds(6))Remember();};
  StartJournal();persist.Tick+=CountTime;
  persist.Start();lastSave=DateTime.UtcNow;
  BuildBars();Reveal();Slide(surface,0,12);
  CompositionTarget.Rendering+=Frame;
  ShowChapter(current.Index,current.Offset);
 }
 void EndReader(){
  CancelPreview();FinishGestures();paging.Clear();slices.Clear();Remember();FlushTime();persist.Tick-=CountTime;revision++;CompositionTarget.Rendering-=Frame;idle?.Stop();toastTimer?.Stop();persist?.Stop();
  surface.MouseMove-=ShowControls;scroll.ScrollChanged-=OnScrolled;
  if(full)Fullscreen();
  CloseDrawer();texture=veil=null;leaves.Clear();loading.Clear();failed.Clear();notice=null;page=null;toc=null;Tools.Visibility=Footer.Visibility=Visibility.Visible;
  surface=null;upper=lower=null;stream=null;paper=null;scroll=null;current=null;
 }
 void Remember(){
  if(!reading||current==null||leaves.Count==0)return;
  var l=leaves.FirstOrDefault(x=>x.Index==current.Index);if(l==null)return;
  var off=restoreIndex==current.Index?restoreTail:Math.Max(0,scroll.VerticalOffset-l.Y);
  if(Math.Abs(current.Offset-off)>.25){current.Offset=off;Save(current);}
  lastSave=DateTime.UtcNow;
 }
 void Toast(string s){
  notice.Text=s;notice.Foreground=chrome;notice.Background=ink;notice.Visibility=Visibility.Visible;toastTimer.Stop();toastTimer.Start();
 }
 void BuildBars(){
  surface.Children.Remove(upper);surface.Children.Remove(lower);
  surface.Background=sheet;paper.Background=sheet;
  Decorate();
  var top=new DockPanel{Margin=new(20,0,20,0)};
  upper=new Border{Child=top,Background=chrome,BorderThickness=new(0,0,0,1),BorderBrush=ColorOf("#16708078")};surface.Children.Add(upper);
  void Right(DockPanel d,UIElement e){DockPanel.SetDock(e,Dock.Right);d.Children.Add(e);}
  top.Children.Add(ActionButton("书架",Home,"\uE72B","返回书架  Esc"));
  top.Children.Add(new Border{Background=muted,Opacity=.3,Width=1,Height=16,Margin=new(6,0,20,0)});
  Right(top,ActionButton("",MoreMenu,"\uE712","更多操作"));
  Right(top,ActionButton("",Fullscreen,"\uE740","全屏阅读  F11"));
  Right(top,ActionButton("排版",Appearance,"\uE8D2","字体与主题"));
  Right(top,ActionButton("",Speak,"\uE767","朗读本章 / 停止"));
  mark=ActionButton("",ToggleMark,"\uE734","添加或取消书签  Ctrl+D");Right(top,mark);
  Right(top,ActionButton("目录",()=>Contents(false),"\uE8FD","章节与书签  M"));
  var title=LabelOf(current.Name,16,ink);title.FontWeight=FontWeights.SemiBold;top.Children.Add(title);
  var foot=new DockPanel{Margin=new(24,0,24,0)};
  var stack=new DockPanel();line=new ProgressBar{Height=2,Maximum=1,Minimum=0,BorderThickness=new(0),Background=ColorOf("#18708078"),Foreground=tint};
  DockPanel.SetDock(line,Dock.Top);stack.Children.Add(line);stack.Children.Add(foot);
  lower=new Border{Child=stack,Background=chrome};Grid.SetRow(lower,2);surface.Children.Add(lower);
  clockText=LabelOf(DateTime.Now.ToString("HH:mm"),13,muted);clockText.Margin=new(20,0,0,0);Right(foot,clockText);
  Right(foot,ActionButton("",()=>ShowChapter(current.Index+1),"\uE76C","下一章  →"));
  Right(foot,ActionButton("",()=>ShowChapter(current.Index-1),"\uE76B","上一章  ←"));
  play=ActionButton(automatic?"暂停滚动":"自动滚动",Auto,"","自动滚动  A");Right(foot,play);
  play.Visibility=mode==0?Visibility.Visible:Visibility.Collapsed;
  modeButton=ActionButton(modes[mode]+"  ▾",ModeMenu,"","切换阅读模式");Right(foot,modeButton);
  pageBadge=ActionButton("页码",Jump,"","点击跳页");pageBadge.Foreground=tint;Right(foot,pageBadge);
  percentage=LabelOf("",13,tint);percentage.Margin=new(20,0,20,0);Right(foot,percentage);
  chapterHint=LabelOf("",13,muted);foot.Children.Add(chapterHint);
  UpdateStatus();if(focus)ToggleBars(false);
 }
 void ShowControls(object sender,MouseEventArgs e){if(!focus)Reveal();}
 void Reveal(){if(focus)return;idle.Stop();idle.Start();if(!upper.IsHitTestVisible)ToggleBars(true);}
 void ToggleBars(bool visible){
  foreach(var bar in new[]{upper,lower}){bar.IsHitTestVisible=visible;Tween(bar,OpacityProperty,bar.Opacity,visible?1:0,visible?145:300);}
 }
 void Fullscreen(){
  if(!full){previousState=WindowState;previousStyle=WindowStyle;previousResize=ResizeMode;WindowState=WindowState.Normal;WindowStyle=WindowStyle.None;ResizeMode=ResizeMode.NoResize;WindowState=WindowState.Maximized;full=true;}
  else{WindowState=WindowState.Normal;WindowStyle=previousStyle;ResizeMode=previousResize;WindowState=previousState;full=false;}
  focus=false;Reveal();
 }
 void UpdateStatus(){
  PageStatus();int i=current.Index;var leaf=leaves.FirstOrDefault(x=>x.Index==i);
  double frac=leaf==null?0:Math.Clamp((scroll.VerticalOffset-leaf.Y)/Math.Max(1,leaf.Root.ActualHeight),0,1);
  if(i==current.Chapters.Count-1&&leaf!=null&&scroll.ScrollableHeight-scroll.VerticalOffset<2)frac=1;
  var progress=(i+frac)/Math.Max(1,current.Chapters.Count);line.Value=progress;
  var s=$"{progress:P1}";if(percentage.Text!=s)percentage.Text=s;
  chapterHint.Text=$"{i+1} / {current.Chapters.Count}     ·     {current.Chapters[i].Name}";
  mark.Foreground=current.Marks.ContainsKey(i)?tint:muted;
  if(mark.Content is StackPanel icons&&icons.Children[0] is TextBlock glyph)glyph.Text=current.Marks.ContainsKey(i)?"\uE735":"\uE734";
 }
 void Auto(){if(mode!=0){SwitchMode(0);}automatic=!automatic;moving=false;autoY=scroll.VerticalOffset;play.Content=automatic?"暂停滚动":"自动滚动";lastFrame=0;}
 void Glide(double distance){
  restoreIndex=-1;if(automatic)Auto();
  var y=scroll.VerticalOffset;target=Math.Clamp((moving?target:y)+distance,0,scroll.ScrollableHeight);
  if(distance>0&&target<=y&&failed.ContainsKey(leaves.LastOrDefault()?.Index+1??-1))Toast("下一章加载失败   ·   按 R 重试");
  if(!SystemParameters.ClientAreaAnimation){scroll.ScrollToVerticalOffset(target);return;}
  moving=true;
 }
 void Frame(object sender,EventArgs args){
  if(!reading||editing||(!moving&&!automatic)||args is not RenderingEventArgs evt)return;
  var now=evt.RenderingTime.TotalSeconds;var dt=lastFrame==0?.016:Math.Clamp(now-lastFrame,0,.05);lastFrame=now;
  if(automatic){
   if(!IsActive||drawer!=null)return;
   AdvanceAutomatic(dt);
  }else{
   var y=scroll.VerticalOffset;double delta=target-y;
   if(Math.Abs(delta)<.8){scroll.ScrollToVerticalOffset(target);moving=false;}
   else scroll.ScrollToVerticalOffset(y+delta*(1-Math.Exp(-17*dt)));
  }
 }

 void AdvanceAutomatic(double dt){
  autoY=Math.Min(scroll.ScrollableHeight,autoY+dt*pace);scroll.ScrollToVerticalOffset(autoY);
  if(autoY>=scroll.ScrollableHeight&&leaves.LastOrDefault()?.Index==current.Chapters.Count-1)Auto();
 }
 Leaf MakeLeaf(int index,string body){
  var l=new Leaf{Index=index,Root=new StackPanel()};
  l.Label=LabelOf("CHAPTER   "+(index+1).ToString("D2"),12,tint);l.Label.Margin=new(0,42,0,10);l.Label.FontWeight=FontWeights.SemiBold;
  l.Title=LabelOf(current.Chapters[index].Name,30,ink);l.Title.FontWeight=FontWeights.SemiBold;l.Title.TextWrapping=TextWrapping.Wrap;l.Title.Margin=new(0,0,0,20);
  l.Root.Children.Add(l.Label);l.Root.Children.Add(l.Title);
  var rule=new Border{Height=2,Width=38,Background=tint,HorizontalAlignment=HorizontalAlignment.Left,Margin=new(1,0,0,26)};l.Root.Children.Add(rule);
  var txt=filter==""?body:Regex.Replace(body,filter,"");
  var paragraphs=txt.Replace("\r","").Split('\n',StringSplitOptions.RemoveEmptyEntries|StringSplitOptions.TrimEntries);
  if(paragraphs.Length>1&&paragraphs[0]==l.Title.Text)paragraphs=paragraphs.Skip(1).ToArray();
  l.Body=new TextBlock{Text=string.Join("\n",paragraphs),TextWrapping=TextWrapping.Wrap,Tag=paragraphs,TextAlignment=TextAlignment.Justify};
  l.Root.Children.Add(l.Paragraphs);
  foreach(var t in paragraphs)l.Paragraphs.Children.Add(new TextBlock{Tag=t,TextWrapping=TextWrapping.Wrap,TextAlignment=TextAlignment.Justify});
  int number=0;foreach(TextBlock block in l.Paragraphs.Children)BindParagraph(block,index,number++);
  l.Root.Children.Add(new Border{Background=muted,Opacity=.24,Height=1,Margin=new(0,48,0,0)});
  if(index==current.Chapters.Count-1){var end=LabelOf("—   已读至末章   —",14,muted);end.Margin=new(0,30,0,60);end.HorizontalAlignment=HorizontalAlignment.Center;l.Root.Children.Add(end);}
  ApplyLeaf(l);return l;
 }
 void ApplyLeaf(Leaf l){
  l.Title.Foreground=ink;l.Label.Foreground=tint;l.Body.Foreground=ink;l.Body.FontSize=fontSize;l.Body.FontFamily=new FontFamily(font);
  l.Body.LineHeight=fontSize*spacing;
  var paras=(string[])l.Body.Tag;
  l.Body.Text=string.Join("\n",paras.Select(t=>(indent==2&&t.Length>2?"　　":"")+t));
  int ordinal=0;foreach(TextBlock block in l.Paragraphs.Children){
   var text=(string)block.Tag;block.FontFamily=l.Body.FontFamily;block.FontSize=fontSize;block.Foreground=ink;
   block.LineHeight=fontSize*spacing;block.LineStackingStrategy=LineStackingStrategy.BlockLineHeight;
   block.Margin=new(0,0,0,para);block.FontWeight=new[]{FontWeights.Normal,FontWeights.Medium,FontWeights.Bold}[strength];block.Text=DisplayText(text);StyleQuote(block,l.Index,ordinal++);
  }
  if(l.Root.Children[2] is Border bar)bar.Background=tint;
 }
 void ShowChapter(int i,double offset=0){
  var b=current;if(!reading||i<0||i>=b.Chapters.Count)return;
  CloseDrawer();ClearSelection();paging.Clear();queuedTurn=0;int ver=++revision;loading=new();failed=new();moving=false;if(automatic)Auto();speech?.SpeakAsyncCancelAll();
  restoreIndex=-1;
  var known=leaves.FirstOrDefault(l=>l.Index==i);
  if(known==null&&b.Origin!=""&&Get<string>(Cache(b,i))==null)Toast("正在加载  "+b.Chapters[i].Name);
  Work(async()=>{
   try{
    var body=known==null?await Body(b,i):"";if(!reading||ver!=revision)return;
    var leaf=known??MakeLeaf(i,body);editing=true;
    leaves.Clear();stream.Children.Clear();leaves.Add(leaf);stream.Children.Add(leaf.Root);page=leaf.Body;
    scroll.UpdateLayout();scroll.ScrollToVerticalOffset(offset);scroll.UpdateLayout();
    if(i+1<b.Chapters.Count&&offset>scroll.VerticalOffset+1&&offset<leaf.Root.ActualHeight){
     restoreIndex=i;restoreTail=offset;
    }
    b.Index=i;b.Offset=offset;Save(b);editing=false;
    notice.Visibility=Visibility.Collapsed;UpdateStatus();Slide(stream,0,9);
    RefreshPages();Fill();scroll.Focus();
   }catch(Exception ex){if(reading&&revision==ver){editing=false;Toast(ex.GetBaseException().Message+"   ·   按 R 重试");failed[i]=ex.Message;}}
  });
 }
 void Fill(){
  if(editing||!reading||leaves.Count==0)return;
  var h=Math.Max(500,scroll.ViewportHeight);
  if(leaves[^1].Index<=current.Index||scroll.ScrollableHeight-scroll.VerticalOffset<1.5*h)FetchLeaf(leaves[^1].Index+1);
  if(leaves[0].Index>=current.Index&&scroll.VerticalOffset<h)FetchLeaf(leaves[0].Index-1);
 }
 async void FetchLeaf(int i){
  if(i<0||i>=current.Chapters.Count||failed.ContainsKey(i)||!loading.Add(i))return;
  int ver=revision;var b=current;
  try{
   await Dispatcher.Yield(DispatcherPriority.Background);
   if(!reading||ver!=revision)return;
   var body=await Body(b,i);if(!reading||ver!=revision)return;
   bool before=i==leaves[0].Index-1;if(!before&&i!=leaves[^1].Index+1)return;
   var leaf=MakeLeaf(i,body);editing=true;
   var anchor=leaves.First(x=>x.Index==current.Index);
   var y=scroll.VerticalOffset;double old=anchor.Y;
   if(before){leaves.Insert(0,leaf);stream.Children.Insert(0,leaf.Root);}
   else{leaves.Add(leaf);stream.Children.Add(leaf.Root);}
   while(leaves.Count>5&&startPick==null){
    var drop=before?leaves[^1]:leaves[0];
    if(Math.Abs(drop.Index-current.Index)<2||drop.Y+drop.Root.ActualHeight>=y-50&&drop.Y<=y+scroll.ViewportHeight+50)break;
    paging.Remove(drop);leaves.Remove(drop);stream.Children.Remove(drop.Root);
   }
   scroll.UpdateLayout();double shift=anchor.Y-old;
   if(Math.Abs(shift)>.01){scroll.ScrollToVerticalOffset(y+shift);target+=shift;autoY+=shift;scroll.UpdateLayout();}
   if(!before&&restoreIndex==current.Index){
    scroll.ScrollToVerticalOffset(anchor.Y+restoreTail);scroll.UpdateLayout();
    if(scroll.VerticalOffset>=anchor.Y+restoreTail-1)restoreIndex=-1;
   }
   editing=false;UpdateStatus();PaintSelection();
   if(queuedTurn!=0&&current.Index+queuedTurn==i)Turn(queuedTurn);
  }catch(Exception ex){if(reading&&ver==revision){
    editing=false;failed[i]=ex.GetBaseException().Message;
    if(i>current.Index&&scroll.ScrollableHeight-scroll.VerticalOffset<5)Toast("下一章加载失败   ·   按 R 重试");
   }}
  finally{if(reading&&ver==revision){loading.Remove(i);if(!editing)Fill();}}
 }
 void OnScrolled(object sender,ScrollChangedEventArgs e){
  if(!reading||editing||leaves.Count==0)return;
  PaintSelection();if(mode!=0){PageStatus();return;}
  var y=scroll.VerticalOffset;
  var leaf=leaves.LastOrDefault(x=>x.Y<=y+1)??leaves[0];
  if(y>=scroll.ScrollableHeight-1&&y>0&&leaves[^1].Index==current.Chapters.Count-1&&e.VerticalChange>0)leaf=leaves[^1];
  if(current.Index!=leaf.Index){
   restoreIndex=-1;current.Index=leaf.Index;current.Offset=Math.Max(0,y-leaf.Y);page=leaf.Body;Save(current);
  }
  UpdateStatus();Fill();
  if(scroll.ScrollableHeight-y<4){
   if(failed.TryGetValue(leaves[^1].Index+1,out var msg))Toast("加载下一章失败，按 R 重试  ·  "+msg);
   else if(loading.Contains(leaves[^1].Index+1))Toast("正在加载下一章…");
  }
 }
 void Retry(){
  var i=failed.Keys.OrderBy(n=>Math.Abs(current.Index-n)).FirstOrDefault(-1);if(i<0)return;
  failed.Remove(i);if(leaves.Count==0||i!=leaves[^1].Index+1&&i!=leaves[0].Index-1)ShowChapter(i);else FetchLeaf(i);
 }
 void ToggleMark(){
  if(!current.Marks.Remove(current.Index)){current.Marks[current.Index]=current.Chapters[current.Index].Name;Toast("已添加本章书签");}else Toast("已取消本章书签");
  Save(current);UpdateStatus();
 }
 void Speak(){
  if(page==null)return;speech??=new SpeechSynthesizer();
  if(speech.State==SynthesizerState.Speaking){speech.SpeakAsyncCancelAll();return;}
  speech.Rate=Get("speed",0);speech.SpeakAsync(page.Text);
 }
 void MoreMenu(){
  var b=current;var menu=new ContextMenu();void Item(string label,Action fn){var i=new MenuItem{Header=label,Padding=new(13,7,15,7)};i.Click+=(_,_)=>fn();menu.Items.Add(i);}
  Item("划线与笔记   "+journal.Count,Notebook);Item("阅读时间与定时停止",TimePanel);
  Item("本章查找     Ctrl+F",FindText);Item("我的书签",()=>Contents(true));Item("重试加载     R",Retry);Item("专注阅读     H",ToggleFocus);
  if(b.Origin!=""){
   Item("更换书源",()=>{switching=b;Search(null,b.Name);});
   Item("缓存后续章节",()=>{if(int.TryParse(Ask("从本章开始缓存多少章？","5"),out var n)&&n>0)CacheNext(b,n);});
   Item("更新目录",()=>Work(async()=>{
    int ver=epoch;var engine=EngineFor(b.Origin);var chapters=await Task.Run(()=>engine.Locked(()=>engine.Toc(b)));if(ver!=epoch)return;
    Remember();var old=b.Chapters[b.Index].Url;int next=Math.Max(0,chapters.FindIndex(x=>x.Url==old));Home();b.Chapters=chapters;b.Index=next;Save(b);Open(b);
   }));
  }
  menu.IsOpen=true;
 }
 void FindText(){
  if(page==null||Ask("查找本章文字") is not string q||q.Length==0)return;
  var pos=page.Text.IndexOf(q,StringComparison.OrdinalIgnoreCase);if(pos<0){Toast("本章没有找到");return;}
  var block=leaves.First(l=>l.Index==current.Index).Paragraphs.Children.OfType<TextBlock>().FirstOrDefault(t=>Plain(t.Text).Contains(q,StringComparison.OrdinalIgnoreCase));
  if(block==null)return;
  var t=new TextBlock{Text=Plain(block.Text)[..Plain(block.Text).IndexOf(q,StringComparison.OrdinalIgnoreCase)],FontFamily=page.FontFamily,FontSize=fontSize,LineHeight=page.LineHeight,TextWrapping=TextWrapping.Wrap};
  t.Measure(new Size(block.ActualWidth,double.PositiveInfinity));if(mode==0)Glide(block.TranslatePoint(new Point(),scroll).Y+t.DesiredSize.Height-110);else GoPage(PageAt(ActiveLeaf,block.TranslatePoint(new Point(),ActiveLeaf.Root).Y+t.DesiredSize.Height/2),0);
  var color=new SolidColorBrush(Color.FromArgb(90,228,172,64));block.Background=color;color.BeginAnimation(SolidColorBrush.OpacityProperty,new DoubleAnimation(1,0,TimeSpan.FromSeconds(3)));
 }
 void ToggleFocus(){focus=!focus;ToggleBars(!focus);if(!focus)Reveal();else Toast("按 H 退出专注阅读");}
 void Keys(object sender,KeyEventArgs e){
  if(!reading)return;
  if(e.Key==Key.Escape&&startPick!=null){ClearSelection();e.Handled=true;return;}
  if(e.Key==Key.Escape){if(drawer!=null)CloseDrawer();else if(focus)ToggleFocus();else if(full)Fullscreen();else Home();e.Handled=true;return;}
  if(Keyboard.FocusedElement is TextBox)return;
  if(e.Key==Key.C&&Keyboard.Modifiers==ModifierKeys.Control&&SelectedText().Length>0){CopyText();e.Handled=true;return;}
  if(mode!=0&&e.Key is Key.Left or Key.Up or Key.PageUp or Key.Right or Key.Down or Key.Space or Key.PageDown){
   Turn(e.Key is Key.Left or Key.Up or Key.PageUp?-1:1);e.Handled=true;return;
  }
  switch(e.Key){
   case Key.F11:Fullscreen();break;
   case Key.H:ToggleFocus();break;
   case Key.M:Contents(false);break;
   case Key.A:Auto();break;
   case Key.R:Retry();break;
   case Key.D when Keyboard.Modifiers==ModifierKeys.Control:ToggleMark();break;
   case Key.F when Keyboard.Modifiers==ModifierKeys.Control:FindText();break;
   case Key.Left:ShowChapter(current.Index-1);break;
   case Key.Right:ShowChapter(current.Index+1);break;
   case Key.Up:Glide(-fontSize*spacing*2);break;
   case Key.Down:Glide(fontSize*spacing*2);break;
   case Key.Space:case Key.PageDown:Glide(scroll.ViewportHeight-fontSize*spacing);break;
   case Key.PageUp:Glide(fontSize*spacing-scroll.ViewportHeight);break;
   default:return;
  }e.Handled=true;
 }

 void CloseDrawer(){
  if(drawer==null)return;CancelPreview();surface.Children.Remove(drawer);drawer=null;toc=null;scroll?.Focus();
 }
 DockPanel Drawer(string title,bool left){
  CloseDrawer();var d=new DockPanel();
  drawer=new Border{Child=d,Width=350,Background=chrome,HorizontalAlignment=left?HorizontalAlignment.Left:HorizontalAlignment.Right,Padding=new(22,18,22,18),
   Effect=new System.Windows.Media.Effects.DropShadowEffect{ShadowDepth=0,BlurRadius=26,Opacity=.13}};
  Grid.SetRowSpan(drawer,3);surface.Children.Add(drawer);
  var top=new DockPanel{Margin=new(0,0,0,16)};DockPanel.SetDock(top,Dock.Top);d.Children.Add(top);
  var close=ActionButton("",CloseDrawer,"\uE711","收起  Esc");DockPanel.SetDock(close,Dock.Right);top.Children.Add(close);
  var name=LabelOf(title,21,ink);name.FontWeight=FontWeights.SemiBold;top.Children.Add(name);Slide(drawer,left?-75:75,0);
  return d;
 }
 void Contents(bool marks){
  var d=Drawer(marks?"我的书签":"章节目录",true);
  var tabs=new StackPanel{Orientation=Orientation.Horizontal};DockPanel.SetDock(tabs,Dock.Top);d.Children.Add(tabs);
  tabs.Children.Add(Btn("目录  "+current.Chapters.Count,()=>Contents(false),!marks));tabs.Children.Add(Btn("书签  "+current.Marks.Count,()=>Contents(true),marks));
  var q=Input("过滤章节",290);q.Margin=new(0,12,0,12);DockPanel.SetDock(q,Dock.Top);d.Children.Add(q);
  var list=toc=new ListBox{DisplayMemberPath="Name",Foreground=ink,Background=Brushes.Transparent};d.Children.Add(list);
  void Refresh(){list.ItemsSource=current.Chapters.Where((c,i)=>(!marks||current.Marks.ContainsKey(i))&&c.Name.Contains(q.Text,StringComparison.OrdinalIgnoreCase)).ToList();
   list.SelectedItem=current.Chapters[current.Index];if(list.SelectedItem!=null)list.ScrollIntoView(list.SelectedItem);}
  q.TextChanged+=(_,_)=>Refresh();Refresh();
  list.PreviewMouseLeftButtonUp+=(_,e)=>{if(ItemsControl.ContainerFromElement(list,e.OriginalSource as DependencyObject) is ListBoxItem row&&row.Content is Chapter c)ShowChapter(current.Chapters.IndexOf(c));};
  list.KeyDown+=(_,e)=>{if(e.Key==Key.Enter&&list.SelectedItem is Chapter c)ShowChapter(current.Chapters.IndexOf(c));};
 }
 void Appearance(){
  ShowSettings(0);
 }
 void Typeset(StackPanel p){
  void Caption(string label){var t=LabelOf(label,13,muted);t.Margin=new(4,18,0,10);p.Children.Add(t);}
  Caption("文字和段落");
  p.Children.Add(Btn("字体预览    ›",()=>ShowSettings(1)));
  void Row(string caption,string key,Func<string> value){
   var row=new DockPanel{Margin=new(4,10,2,0)};p.Children.Add(row);var number=LabelOf(value(),14,tint);number.Width=70;number.TextAlignment=TextAlignment.Center;
   void Step(int n){Adjust(key,n);number.Text=value();}
   void AddRight(UIElement el){DockPanel.SetDock(el,Dock.Right);row.Children.Add(el);}
   AddRight(Btn("+",()=>Step(1)));AddRight(number);AddRight(Btn("−",()=>Step(-1)));row.Children.Add(LabelOf(caption,14,ink));
  }
  Row("字号","size",()=>fontSize.ToString());Row("行距","spacing",()=>spacing.ToString("F2"));
  Row("字重","strength",()=>new[]{"常规","中等","加粗"}[strength]);Row("字间距","tracking",()=>new[]{"正常","舒展","宽松"}[tracking]);
  Row("正文宽度","measure",()=>column.ToString());Row("段落间距","paragraph",()=>para.ToString());Row("首行缩进","indent",()=>indent+" 字");
  Row("自动滚动","pace",()=>pace+" px/s");
  Caption("空格翻页   ·   A 自动滚动   ·   F11 全屏");
  p.Children.Add(Btn("恢复默认排版",()=>{Put("strength",strength=0);Put("tracking",tracking=0);font="Microsoft YaHei UI";Put("font",font);Put("size",fontSize=22);Put("measure",column=748);Put("spacing",spacing=1.85);Put("paragraph",para=8);Put("indent",indent=2);Put("pace",pace=36);Reflow();Appearance();}));
 }
 void Adjust(string key,int n){
  switch(key){
   case "strength":Put(key,strength=Math.Clamp(strength+n,0,2));break;
   case "tracking":Put(key,tracking=Math.Clamp(tracking+n,0,2));break;
   case "size":Put(key,fontSize=Math.Clamp(fontSize+n,12,54));break;
   case "measure":Put(key,column=Math.Clamp(column+n*40,428,1348));break;
   case "spacing":Put(key,spacing=Math.Clamp(spacing+n*.1,1.2,3));break;
   case "paragraph":Put(key,para=Math.Clamp(para+n*2,0,36));break;
   case "indent":Put(key,indent=n>0?2:0);break;
   case "pace":Put(key,pace=Math.Clamp(pace+n*6,6,180));return;
  }
  Reflow();
 }
 void Reflow(){
  if(leaves.Count==0)return;
  editing=true;moving=false;
  var l=leaves.First(x=>x.Index==current.Index);
  FrameworkElement a=l.Paragraphs.Children.OfType<TextBlock>().LastOrDefault(t=>t.TranslatePoint(new Point(),scroll).Y<=0)??l.Title;
  var offset=a.TranslatePoint(new Point(),scroll).Y;
  var part=offset/Math.Max(1,a.ActualHeight);
  SetMeasure();foreach(var item in leaves)ApplyLeaf(item);
  scroll.UpdateLayout();autoY=scroll.VerticalOffset+a.TranslatePoint(new Point(),scroll).Y-(offset>0?offset:part*a.ActualHeight);
  scroll.ScrollToVerticalOffset(autoY);scroll.UpdateLayout();editing=false;RefreshPages();UpdateStatus();PaintSelection();
 }
}
