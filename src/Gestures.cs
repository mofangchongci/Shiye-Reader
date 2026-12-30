using System.Windows.Documents;
using System.Diagnostics;
using System.Windows.Threading;
using static Store;
namespace Reader;
public partial class Main{
 record Spot(int Chapter,int Para,int At);
 record Piece(Spot Key,TextBlock Block,int Start,int End);
 Spot startPick,endPick;
 bool selecting,grabbing;
 Canvas highlights;Border selectionBar;
 Point downPoint,prevPoint,pointer;
 long prevTick,lastEdge;double velocity;
 DispatcherTimer edge;
 void InitGestures(){
  highlights=new Canvas{IsHitTestVisible=false,ClipToBounds=true};paper.Children.Add(highlights);
  var bar=new StackPanel{Orientation=Orientation.Horizontal};
  selectionBar=new Border{Child=bar,CornerRadius=new(9),Background=ColorOf("#193F3A"),HorizontalAlignment=HorizontalAlignment.Left,VerticalAlignment=VerticalAlignment.Top,Visibility=Visibility.Collapsed};
  foreach(var cmd in new (string title,Action go)[]{("复制",CopyText),("划线",()=>KeepSelection(false)),("笔记",()=>KeepSelection(true)),("×",ClearSelection)}){
   var btn=Btn(cmd.title,cmd.go);btn.Foreground=Brushes.White;btn.Background=Brushes.Transparent;btn.Padding=new(9,6,9,6);bar.Children.Add(btn);
  }
  paper.Children.Add(selectionBar);paper.PreviewMouseDown+=PointerDown;paper.PreviewMouseMove+=PointerMove;paper.PreviewMouseUp+=PointerUp;
  paper.LostMouseCapture+=(_,_)=>{if(paper!=null&&!paper.IsMouseCaptured){grabbing=selecting=false;edge?.Stop();paper.Cursor=Cursors.Arrow;}};
  edge=new(){Interval=TimeSpan.FromMilliseconds(25)};edge.Tick+=EdgeScroll;
 }
 void FinishGestures(){StopDrag();edge?.Stop();if(paper.IsMouseCaptured)paper.ReleaseMouseCapture();ClearSelection();grabbing=false;}
 void ClearSelection(){
  selecting=false;startPick=endPick=null;edge?.Stop();highlights?.Children.Clear();
  if(selectionBar!=null)selectionBar.Visibility=Visibility.Collapsed;
 }
 IEnumerable<Slice> VisibleSlices(){
  if(mode!=0)return slices;
  if(paper==null)return Array.Empty<Slice>();
  return leaves.Where(l=>l.Y+l.Root.ActualHeight>=scroll.VerticalOffset&&l.Y<=scroll.VerticalOffset+paper.ActualHeight)
   .Select(l=>new Slice(l,0,l.Root.ActualHeight,l.Root.TranslatePoint(new Point(),paper).X,l.Root.TranslatePoint(new Point(),paper).Y,l.Root.ActualWidth));
 }
 static TextPointer Begin(TextBlock t)=>t.ContentStart.GetNextContextPosition(LogicalDirection.Forward)??t.ContentStart;
 static TextPointer CharAt(TextBlock t,int i){
  if(t.Inlines.Count<=1)return Begin(t).GetPositionAtOffset(i);
  foreach(var r in t.Inlines.OfType<Run>()){
   if(i<r.Text.Length)return r.ContentStart.GetPositionAtOffset(i);
   i-=r.Text.Length;
  }
  return t.ContentEnd;
 }
 static int AtPointer(TextBlock t,TextPointer ptr){
  if(t.Inlines.Count<=1)return Begin(t).GetOffsetToPosition(ptr);
  int n=0;
  foreach(var r in t.Inlines.OfType<Run>()){
   if(ptr.CompareTo(r.ContentStart)<=0)return n;
   if(ptr.CompareTo(r.ContentEnd)<=0)return n+r.ContentStart.GetOffsetToPosition(ptr);
   n+=r.Text.Length;
  }
  return n;
 }
 static Rect Letter(TextBlock t,int i){
  var p=CharAt(t,Math.Clamp(i,0,t.Text.Length));
  if(p==null)return Rect.Empty;
  var r=p.GetCharacterRect(LogicalDirection.Forward);
  var next=p.GetPositionAtOffset(1);
  if(next!=null){var back=next.GetCharacterRect(LogicalDirection.Backward);if(!back.IsEmpty&&!r.IsEmpty)r.Union(back);}
  return r;
 }
 Spot TextHit(Point p,bool snap){
  Spot best=null;double dist=double.MaxValue;
  foreach(var win in VisibleSlices()){
   var l=win.Leaf;double x=p.X-win.Left,y=p.Y-win.Top+win.Start;
   if(!snap&&(y<win.Start||y>=win.End||x<0||x>win.Width))continue;
   int idx=-1;
   foreach(TextBlock t in l.Paragraphs.Children){
    idx++;var origin=t.TranslatePoint(new Point(),l.Root);
    if(origin.Y>=win.End||origin.Y+t.ActualHeight<=win.Start)continue;
    double yy=y-origin.Y;double xx=x-origin.X;
    double d=Math.Abs(yy-Math.Clamp(yy,0,t.ActualHeight))+Math.Abs(xx-Math.Clamp(xx,0,t.ActualWidth));
    if(d>=dist||(!snap&&d>0))continue;
    var local=new Point(xx,Math.Clamp(yy,Math.Max(0,win.Start-origin.Y),Math.Min(t.ActualHeight,win.End-origin.Y)));
    var tp=t.GetPositionFromPoint(local,true);if(tp==null)continue;
    int at=Math.Clamp(AtPointer(t,tp),0,t.Text.Length);
    if(!snap){
     bool found=false;
     for(int k=Math.Max(0,at-1);k<=Math.Min(at,t.Text.Length-1);k++){
      var r=Letter(t,k);if(r.IsEmpty||char.IsWhiteSpace(t.Text[k]))continue;
      r.Inflate(.8,1.5);if(r.Contains(local)){found=true;break;}
     }
     if(!found)continue;
    }
    best=new(l.Index,idx,at);dist=d;if(d==0)return best;
   }
  }
  return best;
 }
 static int Compare(Spot a,Spot b)=>(a.Chapter,a.Para,a.At).CompareTo((b.Chapter,b.Para,b.At));
 IEnumerable<Piece> Pieces(){
  if(startPick==null||endPick==null)yield break;
  var (a,b)=Compare(startPick,endPick)<=0?(startPick,endPick):(endPick,startPick);
  foreach(var l in leaves.Where(x=>x.Index>=a.Chapter&&x.Index<=b.Chapter)){
   int i=-1;
   foreach(TextBlock t in l.Paragraphs.Children){
    i++;if(l.Index==a.Chapter&&i<a.Para||l.Index==b.Chapter&&i>b.Para)continue;
    int start=l.Index==a.Chapter&&i==a.Para?a.At:0;
    int end=l.Index==b.Chapter&&i==b.Para?b.At:t.Text.Length;
    if(end>start&&end<=t.Text.Length)yield return new(new(l.Index,i,0),t,start,end);
   }
  }
 }
 string SelectedText()=>string.Join(Environment.NewLine,Pieces().Select(p=>Plain(p.Block.Text[p.Start..p.End])));
 void CopyText(){var s=SelectedText();if(s.Length>0){Clipboard.SetText(s);Toast("已复制 "+s.Length+" 个字符");}}
 void PaintSelection(){
  if(highlights==null)return;highlights.Children.Clear();
  if(startPick==null||endPick==null)return;
  var part=Pieces().ToList();
  foreach(var win in VisibleSlices())foreach(var p in part.Where(p=>p.Key.Chapter==win.Leaf.Index)){
   var t=p.Block;var origin=t.TranslatePoint(new Point(),win.Leaf.Root);
   double x=win.Left+origin.X,y=win.Top+origin.Y-win.Start;
   double min=Math.Max(0,win.Top),max=Math.Min(paper.ActualHeight,win.Top+win.End-win.Start);
   if(y>=max||y+t.ActualHeight<min)continue;
   int first=p.Start;
   while(first<p.End){
    var r=Letter(t,first);if(r.IsEmpty)break;
    int lo=first,hi=p.End;
    while(lo+1<hi){int mid=(lo+hi)/2;var pos=Letter(t,mid);if(Math.Abs(pos.Top-r.Top)<2)lo=mid;else hi=mid;}
    r.Union(Letter(t,lo));first=hi;
    double top=Math.Max(min,y+r.Top-2),bottom=Math.Min(max,y+r.Bottom+2);
    if(bottom<=top||r.Width<.1)continue;
    var band=new Border{Background=ColorOf("#6269AEE3"),Width=r.Width,Height=bottom-top,CornerRadius=new(2)};
    Canvas.SetLeft(band,x+r.Left);Canvas.SetTop(band,top);highlights.Children.Add(band);
   }
  }
 }
 void KeepSelection(bool note){
  var selected=Pieces().ToList();if(selected.Count==0)return;
  string memo=note?Ask("为选中文字添加笔记","",true):"";if(memo==null)return;
  foreach(var p in selected){
   int i=p.Key.Chapter,n=p.Key.Para;string url=current.Chapters[i].Url;
   var text=(string)p.Block.Tag;int prefix=indent==2&&text.Length>2?2:0;int start=Math.Max(0,Plain(p.Block.Text[..p.Start]).Length-prefix),end=Math.Clamp(Plain(p.Block.Text[..p.End]).Length-prefix,0,text.Length);
   if(end<=start)continue;
   var a=new Annotation(url,n,text,memo,start,end);journal.RemoveAll(v=>v.Url==url&&v.Paragraph==n&&v.Start==start&&v.End==end);journal.Add(a);memo="";
   StyleQuote(p.Block,i,n);
  }
  Put("notes:"+current.Id,journal);ClearSelection();Toast(note?"选文笔记已保存":"选文已划线");
 }
 Windows.Data.Text.WordsSegmenter segmenter;
 (int,int) WordBounds(string s,int at){
  int CleanIndex(int n)=>Plain(s[..n]).Length;
  int ToIndex(int n){int i=0;for(;i<s.Length&&n>0;i++)if(s[i]!='\u200A'&&s[i]!='\u2009')n--;return i;}
  string clean=Plain(s);int k=Math.Min(clean.Length-1,CleanIndex(at));
  try{
   segmenter??=new Windows.Data.Text.WordsSegmenter("zh-Hans");
   var word=segmenter.GetTokenAt(clean,(uint)k);
   if(word!=null&&word.SourceTextSegment.Length>0){
    int first=(int)word.SourceTextSegment.StartPosition;return (ToIndex(first),ToIndex(first+(int)word.SourceTextSegment.Length));
   }
  }catch(Exception){}
  var m=Regex.Matches(clean,@"[A-Za-z0-9_]+|\S").Cast<Match>().FirstOrDefault(t=>k>=t.Index&&k<t.Index+t.Length);
  return m==null?(at,Math.Min(s.Length,at+1)):(ToIndex(m.Index),ToIndex(m.Index+m.Length));
 }
 void PointerDown(object sender,MouseButtonEventArgs e){
  if(e.ChangedButton is not (MouseButton.Left or MouseButton.Middle)||selectionBar.IsMouseOver)return;
  e.Handled=true;BeginPointer(e.GetPosition(paper),e.ChangedButton,e.ClickCount,true);
 }
 void BeginPointer(Point position,MouseButton button,int clicks,bool capture){
  StopDrag();CloseDrawer();Reveal();ClearSelection();moving=false;if(automatic)Auto();
  downPoint=prevPoint=pointer=position;prevTick=Stopwatch.GetTimestamp();velocity=0;lastFrame=0;
  var hit=button==MouseButton.Left?TextHit(pointer,false):null;
  scroll.Focus();if(capture)paper.CaptureMouse();
  if(hit==null){restoreIndex=-1;autoY=scroll.VerticalOffset;grabbing=true;paper.Cursor=Cursors.ScrollAll;return;}
  selecting=true;startPick=endPick=hit;paper.Cursor=Cursors.IBeam;edge.Start();
  if(clicks>=2){
   var t=(TextBlock)leaves.First(l=>l.Index==hit.Chapter).Paragraphs.Children[hit.Para];
   var s=t.Text;int at=Math.Min(s.Length-1,hit.At);
   int a=0,b=s.Length;
   if(clicks==2){
    var localPt=Letter(t,at);if(at>0&&!localPt.IsEmpty&&localPt.Left>pointer.X-VisibleSlices().First(w=>w.Leaf.Index==hit.Chapter).Left)at--;
    (a,b)=WordBounds(s,at);
   }
   startPick=hit with{At=a};endPick=hit with{At=b};PaintSelection();
  }
 }
 void PointerMove(object sender,MouseEventArgs e){
  if(selecting||grabbing)e.Handled=true;
  MovePointer(e.GetPosition(paper));
 }
 void MovePointer(Point position){
  pointer=position;
  if(grabbing){
   double delta=prevPoint.Y-pointer.Y;
   if(mode==0&&delta!=0){
    long now=Stopwatch.GetTimestamp();
    DragBy(delta,Stopwatch.GetElapsedTime(prevTick,now).TotalSeconds);
    prevTick=now;
   }
   prevPoint=pointer;return;
  }
  if(selecting){if((pointer-downPoint).Length>3)Extend();return;}
  paper.Cursor=selectionBar.IsMouseOver?Cursors.Arrow:TextHit(pointer,false)!=null?Cursors.IBeam:Cursors.Hand;
 }
 void Extend(){if(TextHit(pointer,true) is Spot h){endPick=h;PaintSelection();}}
 void EdgeScroll(object sender,EventArgs e){
  if(!selecting||(pointer-downPoint).Length<4)return;
  var sign=pointer.Y<22?-1:pointer.Y>paper.ActualHeight-22?1:0;
  if(sign==0&&mode!=0)sign=pointer.X<12?-1:pointer.X>paper.ActualWidth-12?1:0;
  if(sign==0)return;
  if(mode==0){scroll.ScrollToVerticalOffset(scroll.VerticalOffset+sign*18);scroll.UpdateLayout();}
  else if(Environment.TickCount64-lastEdge>600){lastEdge=Environment.TickCount64;Turn(sign);}
  Extend();
 }
 bool coasting;
 void StopDrag(){
  coasting=false;velocity=0;
  if(!grabbing)return;
  grabbing=false;paper.Cursor=Cursors.Arrow;
  if(paper.IsMouseCaptured)paper.ReleaseMouseCapture();
 }
 void DragBy(double delta,double dt){
  double next=Math.Clamp(autoY+delta,0,scroll.ScrollableHeight);
  dt=Math.Max(.0001,dt);
  if(delta*velocity<0||dt>.1)velocity=0;
  velocity+=((next-autoY)/dt-velocity)*(1-Math.Exp(-dt/.038));
  autoY=next;
  if(!SystemParameters.ClientAreaAnimation)scroll.ScrollToVerticalOffset(autoY);
 }
 void DragFrame(double dt){
  if(coasting){
   // Integrate exponential friction in seconds, independent of display refresh rate.
   const double tau=.185;
   double decay=Math.Exp(-dt/tau);
   autoY=Math.Clamp(autoY+velocity*tau*(1-decay),0,scroll.ScrollableHeight);
   velocity*=decay;
   if(Math.Abs(velocity)<10||autoY<=0||autoY>=scroll.ScrollableHeight){
    coasting=false;scroll.ScrollToVerticalOffset(autoY);return;
   }
  }
  double lag=scroll.VerticalOffset-autoY;
  if(Math.Abs(lag)>.01)scroll.ScrollToVerticalOffset(autoY+(Math.Abs(lag)<.4?0:lag*Math.Exp(-dt/.009)));
 }
 void PointerUp(object sender,MouseButtonEventArgs e){
  if(!grabbing&&!selecting)return;
  e.Handled=true;EndPointer(e.GetPosition(paper));
 }
 void EndPointer(Point p){
  bool drag=grabbing;grabbing=selecting=false;
  if(paper.IsMouseCaptured)paper.ReleaseMouseCapture();edge.Stop();paper.Cursor=Cursors.Arrow;
  if(drag){
   if(mode==0){
    double age=Stopwatch.GetElapsedTime(prevTick).TotalSeconds;
    velocity=Math.Clamp(velocity,-3600,3600)*Math.Clamp((.09-age)/.06,0,1);
    coasting=SystemParameters.ClientAreaAnimation&&Math.Abs(velocity)>65;
    if(!coasting)scroll.ScrollToVerticalOffset(autoY);
   }
   else if(mode!=0){double d=mode==1?downPoint.Y-p.Y:downPoint.X-p.X;if(Math.Abs(d)>35)Turn(Math.Sign(d));}
  }else if(SelectedText().Length>0){
   selectionBar.Margin=new(Math.Clamp(p.X-96,8,paper.ActualWidth-248),Math.Max(6,p.Y-59),0,0);selectionBar.Visibility=Visibility.Visible;
  }
 }
}

