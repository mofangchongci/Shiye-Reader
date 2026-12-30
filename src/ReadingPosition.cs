namespace Reader;
public partial class Main{
 ReadingSpot spot;
 double localOffset;
 bool resizePending;

 // Keep the original character across consecutive layout changes. Sampling again
 // after each resize would accumulate rounding and line wrapping errors.
 void TrackPosition(Leaf leaf){
  localOffset=Math.Max(0,scroll.VerticalOffset-leaf.Y);
  spot=null;
  var blocks=leaf.Paragraphs.Children;
  double height=scroll.ViewportHeight;
  if(localOffset<1||height<1||blocks.Count==0)return;
  double aim=localOffset+height*.3;
  int lo=0,hi=blocks.Count;
  while(lo+1<hi){
   int mid=(lo+hi)/2;
   if(blocks[mid].TranslatePoint(new Point(),leaf.Root).Y<=aim)lo=mid;
   else hi=mid;
  }
  var block=(TextBlock)blocks[lo];
  double top=block.TranslatePoint(new Point(),leaf.Root).Y;
  if(block.ActualHeight<1||block.Text.Length==0)return;
  var point=new Point(block.ActualWidth*.35,Math.Clamp(aim-top,0,block.ActualHeight-1));
  var ptr=block.GetPositionFromPoint(point,true);
  if(ptr==null)return;
  int index=Math.Clamp(AtPointer(block,ptr),0,block.Text.Length-1);
  var rect=Letter(block,index);
  if(rect.IsEmpty)return;
  double ratio=(top+rect.Top+rect.Height/2-localOffset)/height;
  // The last line can be just above the viewport in the gap between chapters.
  if(ratio< -1||ratio>1)return;
  int raw=((string)block.Tag).Length-Plain(block.Text[index..]).Length;
  spot=new(current.Chapters[leaf.Index].Url,lo,Math.Max(0,raw),ratio);
 }

 double? CharacterY(Leaf leaf,ReadingSpot saved){
  if(saved==null||saved.Url!=current.Chapters[leaf.Index].Url||
     saved.Paragraph<0||saved.Paragraph>=leaf.Paragraphs.Children.Count||
     !double.IsFinite(saved.Ratio)||saved.Ratio< -1||saved.Ratio>1)return null;
  var block=(TextBlock)leaf.Paragraphs.Children[saved.Paragraph];
  var raw=(string)block.Tag;
  if(saved.Character<0||saved.Character>=raw.Length)return null;
  int index=indent==2&&raw.Length>2?2:0;
  for(int i=0;i<saved.Character;i++){
   index++;
   if(index<block.Text.Length&&block.Text[index] is '\u2009' or '\u200A')index++;
  }
  var rect=Letter(block,index);
  return rect.IsEmpty?null:block.TranslatePoint(new Point(),leaf.Root).Y+rect.Top+rect.Height/2;
 }

 void RestorePosition(Leaf leaf){
  var y=CharacterY(leaf,spot);
  restoreIndex=-1;
  if(mode!=0){
   GoPage(PageAt(leaf,y??localOffset),0,y.HasValue);
   localOffset=scroll.VerticalOffset-leaf.Y;
   return;
  }
  if(y.HasValue)localOffset=Math.Max(0,y.Value-spot.Ratio*scroll.ViewportHeight);
  localOffset=Math.Min(localOffset,Math.Max(0,leaf.Root.ActualHeight-1));
  scroll.ScrollToVerticalOffset(leaf.Y+localOffset);scroll.UpdateLayout();
  autoY=scroll.VerticalOffset;
  if(leaf.Index+1<current.Chapters.Count&&leaf.Y+localOffset>autoY+1){
   restoreIndex=leaf.Index;restoreTail=localOffset;
  }else if(!y.HasValue)TrackPosition(leaf);
 }
 void Relayout(bool restyle){
  StopDrag();moving=false;editing=true;
  try{
   SetMeasure();
   if(restyle)foreach(var item in leaves)ApplyLeaf(item);
   scroll.UpdateLayout();
   if(ActiveLeaf is Leaf leaf)RestorePosition(leaf);
  }finally{editing=false;}
  UpdateStatus();PaintSelection();Fill();
 }
}
