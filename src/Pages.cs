using static Store;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
namespace Reader;
public partial class Main{
 static readonly string[] modes={"连续滚动","上下翻页","左右滑动","覆盖翻页","仿真翻页","双栏阅读","无动画"};
 int mode,shownPage,queuedTurn;
 Grid spread;Button pageBadge,modeButton;
 record Slice(Leaf Leaf,double Start,double End,double Left,double Top,double Width);
 readonly List<Slice> slices=new();
 readonly Dictionary<Leaf,List<double>> paging=new();
 bool painting;
 double pageHeight=>Math.Max(200,paper.ActualHeight-42);
 int StepPages=>mode==5?2:1;
 Leaf ActiveLeaf=>leaves.FirstOrDefault(l=>l.Index==current.Index);
 List<double> Cuts(Leaf l){
  if(paging.TryGetValue(l,out var cuts))return cuts;
  cuts=new(){0};double end=0;
  foreach(TextBlock t in l.Paragraphs.Children){
   double y=t.TranslatePoint(new Point(),l.Root).Y;
   int lines=Math.Max(1,(int)Math.Round(t.ActualHeight/t.LineHeight));
   for(int k=0;k<lines;k++){
    double top=y+k*t.LineHeight;
    if(top+t.LineHeight>cuts[^1]+pageHeight&&top>cuts[^1]+1)cuts.Add(top);
    end=top+t.LineHeight;
   }
  }
  if(end>0&&l.Root.ActualHeight>0)paging[l]=cuts;
  return cuts;
 }
 void SetMeasure(){
  stream.Margin=new(36,0,36,mode==0?0:Math.Max(600,paper.ActualHeight));
  stream.MaxWidth=mode==5?Math.Min(column,Math.Max(230,Math.Floor((paper.ActualWidth-114)/2))):column;
  scroll.Opacity=mode==0?1:0;spread.Visibility=mode==0?Visibility.Collapsed:Visibility.Visible;
  paging.Clear();if(texture!=null&&texture.Parent==paper)FitPaper();
 }
 void InitModes(){
  mode=Math.Clamp(Get("page-mode",0),0,modes.Length-1);shownPage=queuedTurn=0;
  spread=new Grid{IsHitTestVisible=false,ClipToBounds=true};paper.Children.Add(spread);
  SetMeasure();
  paper.SizeChanged+=(_,_)=>{
   if(!reading||paper==null)return;
   var old=paper;
   Dispatcher.BeginInvoke(DispatcherPriority.Loaded,new Action(()=>{
    if(!reading||old!=paper)return;
    var anchor=ActiveLeaf;var local=anchor==null?0:scroll.VerticalOffset-anchor.Y;
    SetMeasure();scroll.UpdateLayout();
    if(anchor!=null&&leaves.Contains(anchor)&&mode!=0)GoPage(PageAt(anchor,local),0);
    else UpdateStatus();
   }));
  };
  paper.PreviewMouseWheel+=(_,e)=>{
   if(mode==0||Keyboard.Modifiers==ModifierKeys.Control)return;
   e.Handled=true;Turn(e.Delta>0?-1:1);
  };
 }
 int PageAt(Leaf l,double y)=>Math.Max(0,Cuts(l).FindLastIndex(a=>a<=y+.7));
 void PageStatus(){
  if(pageBadge==null||ActiveLeaf is not Leaf l||l.Root.ActualHeight<1)return;
  var cuts=Cuts(l);var pageNo=mode==0?PageAt(l,scroll.VerticalOffset-l.Y):Math.Clamp(shownPage,0,cuts.Count-1);
  if(mode==0&&current.Index==current.Chapters.Count-1&&scroll.ScrollableHeight-scroll.VerticalOffset<1)pageNo=cuts.Count-1;
  int last=Math.Min(cuts.Count,pageNo+StepPages);string label=last>pageNo+1?$"{pageNo+1}–{last}":(pageNo+1).ToString();
  pageBadge.Content=$"{label} / {cuts.Count} 页";
  int left=cuts.Count-last;
  var remain=Math.Max(0,(l.Root.ActualHeight-(scroll.VerticalOffset-l.Y))/Math.Max(1,l.Root.ActualHeight));
  pageBadge.ToolTip=$"本章剩余 {left} 页，约 {Math.Ceiling(l.Body.Text.Length*remain/500)} 分钟  ·  点击跳页";
 }
 void Jump(){
  if(ActiveLeaf is not Leaf l)return;
  if(int.TryParse(Ask($"跳转到第几页？本章共 {Cuts(l).Count} 页"),out int n))GoPage(n-1,0);
 }
 void ModeMenu(){
  var menu=new ContextMenu();for(int i=0;i<modes.Length;i++){int j=i;var it=new MenuItem{Header=modes[j],IsChecked=j==mode,Padding=new(14,8,14,8)};it.Click+=(_,_)=>SwitchMode(j);menu.Items.Add(it);}menu.IsOpen=true;
 }
 void SwitchMode(int next){
  if(automatic)Auto();moving=false;ClearSelection();queuedTurn=0;
  var leaf=ActiveLeaf;var anchor=ReadingAnchor();
  mode=next;Put("page-mode",mode);modeButton.Content=modes[mode]+"  ▾";
  play.Visibility=mode==0?Visibility.Visible:Visibility.Collapsed;
  editing=true;SetMeasure();scroll.UpdateLayout();editing=false;
  if(leaf!=null){
   var y=AnchorY(anchor,leaf);
   if(mode==0){scroll.ScrollToVerticalOffset(y);scroll.UpdateLayout();slices.Clear();spread.Children.Clear();}
   else GoPage(PageAt(leaf,y-leaf.Y),0);
  }
  UpdateStatus();Reveal();
 }
 record Position(TextBlock Block,double Part,double Y);
 Position ReadingAnchor(){
  var l=ActiveLeaf;if(l==null)return null;
  double y=scroll.VerticalOffset-l.Y;
  var t=l.Paragraphs.Children.OfType<TextBlock>().LastOrDefault(t=>t.TranslatePoint(new Point(),l.Root).Y<=y+1);
  return t==null?new(null,0,y):new(t,(y-t.TranslatePoint(new Point(),l.Root).Y)/Math.Max(1,t.ActualHeight),y);
 }
 double AnchorY(Position a,Leaf l)=>l.Y+(a?.Block==null?a?.Y??0:a.Block.TranslatePoint(new Point(),l.Root).Y+a.Part*a.Block.ActualHeight);
 void RefreshPages(){
  paging.Clear();if(!reading||ActiveLeaf==null)return;
  if(mode!=0)GoPage(PageAt(ActiveLeaf,scroll.VerticalOffset-ActiveLeaf.Y),0);
  else PageStatus();
 }
 void GoPage(int n,int direction){
  var leaf=ActiveLeaf;if(leaf==null)return;
  if(direction!=0&&!selecting)ClearSelection();
  var cuts=Cuts(leaf);n=Math.Clamp(n,0,cuts.Count-1);shownPage=n-n%StepPages;
  double y=leaf.Y+cuts[shownPage];moving=false;
  if(mode==0){Glide(y-scroll.VerticalOffset);return;}
  editing=true;scroll.ScrollToVerticalOffset(y);scroll.UpdateLayout();editing=false;
  DrawPages(leaf,direction);UpdateStatus();Fill();
 }
 void Turn(int sign){
  if(ActiveLeaf is not Leaf l)return;
  if(mode==0){Glide(sign*(scroll.ViewportHeight-fontSize*spacing));return;}
  var n=shownPage+sign*StepPages;
  if(n>=0&&n<Cuts(l).Count){GoPage(n,sign);return;}
  int idx=current.Index+sign;
  if(idx<0||idx>=current.Chapters.Count){Toast(idx<0?"已到第一章":"已读至最后一页");return;}
  var neighbor=leaves.FirstOrDefault(t=>t.Index==idx);
  if(neighbor==null){queuedTurn=sign;failed.Remove(idx);FetchLeaf(idx);Toast("正在加载相邻章节…");return;}
  current.Index=idx;page=neighbor.Body;queuedTurn=0;notice.Visibility=Visibility.Collapsed;
  GoPage(sign>0?0:Cuts(neighbor).Count-1,sign);current.Offset=scroll.VerticalOffset-neighbor.Y;Save(current);
 }
 void DrawPages(Leaf leaf,int direction){
  if(painting||mode==0||paper.ActualWidth<1)return;painting=true;
  try{
   var cuts=Cuts(leaf);slices.Clear();var prior=spread.Children.OfType<Grid>().LastOrDefault();spread.Children.Clear();
   var grid=new Grid{ClipToBounds=true};spread.Children.Add(grid);
   var w=leaf.Root.ActualWidth;double x=(paper.ActualWidth-w*StepPages-(StepPages-1)*46)/2;
   if(mode==5)grid.Children.Add(new Border{Width=1,Background=muted,Opacity=.25,Margin=new(0,16,0,16),HorizontalAlignment=HorizontalAlignment.Center});
   for(int j=0;j<StepPages&&shownPage+j<cuts.Count;j++){
    var p=shownPage+j;var top=cuts[p];var end=p+1<cuts.Count?cuts[p+1]:leaf.Root.ActualHeight;
    var left=x+j*(w+46);
    var h=Math.Min(pageHeight,end-top);
    var slice=new Slice(leaf,top,top+h,left,20,w);slices.Add(slice);
    var view=new Border{HorizontalAlignment=HorizontalAlignment.Left,VerticalAlignment=VerticalAlignment.Top,Width=w,Height=h,Margin=new(left,20,0,0)};
    view.Background=new VisualBrush(leaf.Root){ViewboxUnits=BrushMappingMode.Absolute,Viewbox=new Rect(0,top,w,h),Stretch=Stretch.Fill};
    grid.Children.Add(view);
   }
   if(direction!=0&&mode!=6&&SystemParameters.ClientAreaAnimation){
    if(prior!=null)Transition(prior,grid,direction);
   }
   PaintSelection();
  }finally{painting=false;}
 }
 void Transition(Grid prior,Grid next,int sign){
  var host=spread;
  prior.RenderTransform=Transform.Identity;prior.Clip=null;
  host.Children.Insert(0,prior);
  double w=paper.ActualWidth,h=paper.ActualHeight;
  var duration=TimeSpan.FromMilliseconds(mode==4?350:245);
  DoubleAnimation Shift(double a,double b)=>new(a,b,duration){EasingFunction=new CubicEase{EasingMode=EasingMode.EaseInOut}};
  var leave=new TranslateTransform();prior.RenderTransform=leave;
  var enter=new TranslateTransform();next.RenderTransform=enter;
  var overlay=new Border{IsHitTestVisible=false};
  void Finish(object s,EventArgs e){host.Children.Remove(prior);host.Children.Remove(overlay);next.Clip=null;next.Background=null;}
  if(mode==4){
   var clip=new RectangleGeometry();prior.Clip=clip;
   System.Windows.Controls.Panel.SetZIndex(prior,1);System.Windows.Controls.Panel.SetZIndex(next,0);
   var from=new Rect(0,0,w,h);var to=new Rect(sign>0?0:w,0,0,h);
   var fold=new RectAnimation(from,to,duration){EasingFunction=new QuadraticEase{EasingMode=EasingMode.EaseInOut}};
   fold.Completed+=Finish;clip.BeginAnimation(RectangleGeometry.RectProperty,fold);
   prior.Background=sheet;
   overlay.HorizontalAlignment=HorizontalAlignment.Left;overlay.Width=102;
   var shading=new LinearGradientBrush{StartPoint=new Point(0,0),EndPoint=new Point(1,0)};
   shading.GradientStops.Add(new(Colors.Transparent,0));shading.GradientStops.Add(new(Color.FromArgb(95,60,49,39),.42));
   shading.GradientStops.Add(new(((SolidColorBrush)sheet).Color,.46));shading.GradientStops.Add(new(Color.FromArgb(100,110,101,85),.6));shading.GradientStops.Add(new(Colors.Transparent,1));
   overlay.Background=shading;System.Windows.Controls.Panel.SetZIndex(overlay,2);host.Children.Add(overlay);
   var slide=new TranslateTransform();overlay.RenderTransform=slide;
   slide.BeginAnimation(TranslateTransform.XProperty,new DoubleAnimation(sign>0?w:-110,sign>0?-110:w,duration){EasingFunction=new QuadraticEase{EasingMode=EasingMode.EaseInOut}});
  }else{
   var axis=mode==1?TranslateTransform.YProperty:TranslateTransform.XProperty;
   var delta=sign*(mode==1?h:w);
   if(mode==3)next.Background=sheet;else leave.BeginAnimation(axis,Shift(0,-delta));
   var arrive=Shift(delta,0);arrive.Completed+=Finish;enter.BeginAnimation(axis,arrive);
  }
 }
}
