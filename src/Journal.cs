using static Store;
namespace Reader;
public partial class Main{
 record Annotation(string Url,int Paragraph,string Quote,string Memo,int Start=0,int End=-1);
 List<Annotation> journal=[];
 int previousSeconds,sessionSeconds;
 DateTime? sleepAt;
 void StartJournal(){
  journal=Get("notes:"+current.Id,new List<Annotation>());previousSeconds=Get("time:"+current.Id,0);sessionSeconds=0;sleepAt=null;
 }
 void CountTime(object sender,EventArgs e){
  if(sleepAt!=null&&DateTime.Now>=sleepAt.Value){
   sleepAt=null;speech?.SpeakAsyncCancelAll();if(automatic)Auto();Toast("已到设定时间，朗读和自动滚动已停止");
  }
  if(!IsActive||WindowState==WindowState.Minimized||page==null)return;
  sessionSeconds++;if(sessionSeconds%60==0)FlushTime();
 }
 void FlushTime(){if(current!=null&&sessionSeconds>0)Put("time:"+current.Id,previousSeconds+sessionSeconds);}
 void TimePanel(){
  var d=Drawer("阅读时间",false);var p=new StackPanel();d.Children.Add(p);
  void Section(string title,int seconds){
   var t=LabelOf(title,14,muted);t.Margin=new(0,15,0,5);p.Children.Add(t);
   p.Children.Add(LabelOf($"{seconds/3600} 小时  {seconds/60%60} 分钟  {seconds%60} 秒",22,ink));
  }
  Section("本次阅读",sessionSeconds);Section("本书累计",previousSeconds+sessionSeconds);
  var title=LabelOf("定时停止朗读和自动滚动",15,tint);title.Margin=new(0,36,0,14);p.Children.Add(title);
  foreach(int n in new[]{15,30,45,60,0}){
   p.Children.Add(Btn(n==0?"取消定时":n+" 分钟后停止",()=>{
    sleepAt=n==0?null:DateTime.Now.AddMinutes(n);CloseDrawer();Toast(sleepAt==null?"已取消定时":"将于 "+sleepAt.Value.ToString("HH:mm")+" 停止");
   }));
  }
 }
 void StyleQuote(TextBlock block,int i,int number){
  string quote=(string)block.Tag;
  var entries=journal.Where(x=>x.Url==current.Chapters[i].Url&&x.Paragraph==number&&x.Quote==quote).ToList();
  var style=new TextDecorationCollection{new TextDecoration(TextDecorationLocation.Underline,new Pen(ColorOf("#C3A56A"),1.3),3,TextDecorationUnit.Pixel,TextDecorationUnit.Pixel)};
  block.ToolTip=entries.Select(x=>x.Memo).FirstOrDefault(m=>m!="");
  block.TextDecorations=entries.Any(a=>a.End==-1)?style:null;
  if(!entries.Any(a=>a.End>0))return;
  int prefix=indent==2&&quote.Length>2?2:0;
  string text=DisplayText(quote);
  int ToDisplay(int pos)=>prefix+(tracking==0?pos:DisplayText(quote[..Math.Clamp(pos,0,quote.Length)]).TrimStart('　').Length);
  block.Inlines.Clear();
  var edges=entries.SelectMany(e=>new[]{ToDisplay(e.Start),ToDisplay(e.End)}).Append(0).Append(text.Length).Where(v=>v>=0&&v<=text.Length).Distinct().Order().ToList();
  for(int n=1;n<edges.Count;n++){
   int start=edges[n-1],end=edges[n];var run=new System.Windows.Documents.Run(text[start..end]);
   if(entries.Any(x=>ToDisplay(x.Start)<=start&&ToDisplay(x.End)>=end))run.TextDecorations=style;
   block.Inlines.Add(run);
  }
 }
 void BindParagraph(TextBlock block,int i,int number){
  string url=current.Chapters[i].Url,text=(string)block.Tag;
  Annotation Entry()=>journal.FirstOrDefault(x=>x.Url==url&&x.Paragraph==number&&x.Quote==text);
  void Style(){block.Text=DisplayText(text);StyleQuote(block,i,number);}
  void Edit(string memo){
   journal.RemoveAll(x=>x.Url==url&&x.Paragraph==number);
   if(memo!=null)journal.Add(new(url,number,text,memo));Put("notes:"+current.Id,journal);Style();
  }
  Style();
  block.MouseRightButtonUp+=(_,e)=>{
   if(!reading)return;e.Handled=true;var menu=new ContextMenu();var a=Entry();
   void AddItem(string name,Action fn){var it=new MenuItem{Header=name,Padding=new(12,7,15,7)};it.Click+=(_,_)=>fn();menu.Items.Add(it);}
   AddItem("复制本段",()=>Clipboard.SetText(text));
   AddItem(a==null?"划线收藏":"移除划线与笔记",()=>{
    if(a!=null&&a.Memo!=""&&!Confirm("同时移除本段笔记？"))return;Edit(a==null?"":null);
   });
   AddItem("编辑段落笔记",()=>{if(Ask("段落笔记",a?.Memo??"",true) is string note)Edit(note);});
   AddItem("查看本书笔记",Notebook);menu.IsOpen=true;
  };
 }
 void Notebook(){
  var d=Drawer("划线与笔记",true);var p=new StackPanel();d.Children.Add(new ScrollViewer{Content=p,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});
  if(journal.Count==0)p.Children.Add(LabelOf("右键点击正文段落，添加划线或笔记。",14,muted));
  foreach(var a in journal.AsEnumerable().Reverse()){
   int index=current.Chapters.FindIndex(c=>c.Url==a.Url);if(index<0)continue;
   var row=new StackPanel{Margin=new(0,9,0,16)};p.Children.Add(row);row.Children.Add(LabelOf(current.Chapters[index].Name,13,tint));
   var quote=LabelOf(a.End>a.Start&&a.End<=a.Quote.Length?a.Quote[a.Start..a.End]:a.Quote,15,ink);quote.TextWrapping=TextWrapping.Wrap;quote.MaxHeight=100;quote.Margin=new(0,7,0,7);row.Children.Add(quote);
   if(a.Memo!=""){var note=LabelOf(a.Memo,14,muted);note.TextWrapping=TextWrapping.Wrap;row.Children.Add(note);}
   row.Children.Add(Btn("定位原文",()=>{
    ShowChapter(index);int ver=revision;
    Work(async()=>{
     for(int n=0;n<200&&reading&&ver==revision;n++){
      var leaf=leaves.FirstOrDefault(l=>l.Index==index);
      if(leaf!=null&&current.Index==index){
       var el=leaf.Paragraphs.Children.OfType<TextBlock>().FirstOrDefault(t=>(string)t.Tag==a.Quote);
       if(el!=null){scroll.UpdateLayout();if(mode==0)Glide(el.TranslatePoint(new Point(),scroll).Y-90);else GoPage(PageAt(leaf,el.TranslatePoint(new Point(),leaf.Root).Y),0);}else Toast("正文有变化，未定位到原段落");return;
      }
      await Task.Delay(100);
     }
    });
   }));
  }
 }
}
