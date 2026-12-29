using static Store;
using System.Diagnostics;
using System.Windows.Media.Imaging;
namespace Reader;
public partial class Main{
 CancellationTokenSource searchCts;
 Action saveSearch;
 void StopSearch(){searchCts?.Cancel();searchCts=null;var save=saveSearch;saveSearch=null;save?.Invoke();}
 static string Norm(string text)=>Regex.Replace(text??"",@"[\s《》「」【】·，,。:：_()-]","").ToLowerInvariant();
 static int Score(Book b,string q){
  var n=Norm(b.Name);var a=Norm(b.Author);if(n==""||n.Length>100)return -1;
  if(n==q)return 1000;if(a==q)return 850;
  if(n.Contains(q))return 800-Math.Min(99,n.Length);
  if(a.Contains(q))return 650;
  var overlap=q.Distinct().Count(c=>n.Contains(c));
  if(overlap<Math.Min(2,q.Length))return -1;
  return overlap*10;
 }
 static string Host(JObject s)=>Uri.TryCreate(Id(s),UriKind.Absolute,out var uri)?uri.Host:"";
 static readonly string[] fastHosts={"www.dbxsd.com","www.56zw.com","so.ihuaben.com","www.xs7.com","m.ptwxz.org","www.shenhuazhihou.com"};
 internal static List<JObject> Pool(IEnumerable<JObject> sources,Dictionary<string,int> rank){
  return sources.Where(s=>(bool?)s["enabled"]!=false&&!string.IsNullOrWhiteSpace((string)s["searchUrl"])&&Host(s)!=""&&s["ruleSearch"]?["bookList"]!=null)
   .Where(s=>!Regex.IsMatch($"{s["header"]} {s["searchUrl"]}",@"(?i)api_secret|authorization|access_token|api_key|device_id"))
   .OrderByDescending(s=>rank.GetValueOrDefault(Id(s),0)+(fastHosts.Contains(Host(s))?30:0)+(Id(s).StartsWith("https:")?3:0)+(((string)s["searchUrl"]).Contains("{{key}}")?2:0))
   .DistinctBy(Host).ToList();
 }
 static readonly HttpClient art=new(new HttpClientHandler{UseCookies=false,AllowAutoRedirect=false}){Timeout=TimeSpan.FromSeconds(4),MaxResponseContentBufferSize=2500000};
 static readonly SemaphoreSlim artSlots=new(4);
 static async Task Cover(Image image,string path,CancellationToken token){
  if(!Uri.TryCreate(path,UriKind.Absolute,out var uri)||uri.Scheme is not ("http" or "https")||uri.IsLoopback||uri.HostNameType!=UriHostNameType.Dns)return;
  try{
   await artSlots.WaitAsync(token);
   try{
    var bytes=await art.GetByteArrayAsync(uri,token);
    var bitmap=await Task.Run(()=>{using var ms=new MemoryStream(bytes);var bmp=new BitmapImage();bmp.BeginInit();bmp.StreamSource=ms;bmp.DecodePixelWidth=180;bmp.CacheOption=BitmapCacheOption.OnLoad;bmp.EndInit();bmp.Freeze();return bmp;},token);
    if(!token.IsCancellationRequested)image.Source=bitmap;
   }finally{artSlots.Release();}
  }catch{}
 }
 class Hit{
  public List<Book> Books=[];public int Weight;
  public Button Count;public TextBlock Bio,By,Tag;public Image Art;public ListBoxItem Row;
 }
 void Search(JObject selected=null,string keyword=""){
  Screen("搜书",1);Heading.Visibility=Visibility.Collapsed;Panel.Margin=new(0);
  grid.Background=Brushes.White;grid.Margin=new(0);Tools.Margin=new(0);Tools.Background=ColorOf("#607D8B");
  var list=sources.Where(s=>(bool?)s["enabled"]!=false).ToList();
  var scope=new ComboBox{Width=146,Margin=new(12,10,6,10),VerticalContentAlignment=VerticalAlignment.Center,ToolTip="默认同时搜索多个站点，可选单个书源"};
  scope.Items.Add("全部书源");foreach(var s in list)scope.Items.Add(NameOf(s));scope.SelectedIndex=selected==null?0:Math.Max(0,list.IndexOf(selected)+1);
  var box=Input("输入书名或作者，按回车搜索",300,keyword==""?term:keyword);box.Margin=new(4,10,4,10);box.FontSize=17;box.Background=ColorOf("#506D7B");box.Foreground=Brushes.White;box.CaretBrush=Brushes.White;box.BorderThickness=new(0);
  Tools.Children.Add(scope);Tools.Children.Add(box);
  var meter=new ProgressBar{Height=3,VerticalAlignment=VerticalAlignment.Top,Foreground=ColorOf("#6B9DAB"),Background=Brushes.Transparent,IsHitTestVisible=false};Area.Children.Add(meter);
  var stop=Btn("■",StopSearch);stop.ToolTip="停止搜索，保留已有结果";stop.Margin=new(18);stop.Background=ColorOf("#607D8B");stop.Foreground=Brushes.White;stop.Width=50;stop.Height=50;stop.FontSize=18;stop.HorizontalAlignment=HorizontalAlignment.Right;stop.VerticalAlignment=VerticalAlignment.Bottom;stop.Visibility=Visibility.Collapsed;Area.Children.Add(stop);
  var rank=Get("search-rank",new Dictionary<string,int>());var pool=Pool(list,rank);
  var hits=new Dictionary<string,Hit>();var errors=new List<string>();int p=1;
  var completed=new HashSet<string>();
  string query="",explore=null;int selectedIndex=0;var history=Get("queries",new List<string>());
  var cache=new List<Book>();
  void AddHit(Book b,bool multi){
   var key=Norm(b.Name);var weight=multi?Score(b,Norm(query)):0;if(weight<0)return;
   var by=Regex.Replace(b.Author??"",@"^作者\s*[:：]?\s*","").Trim();if(by.Length>65)by="";
   if(!hits.TryGetValue(key,out var h)){
    h=new Hit{Weight=weight};hits[key]=h;
    var row=new ListBoxItem{Padding=new(10,11,12,10),Margin=new(0),HorizontalContentAlignment=HorizontalAlignment.Stretch};
    h.Row=row;
    var dock=new DockPanel();row.Content=dock;
    var frame=new Grid{Width=88,Height=130,Margin=new(0,0,12,0),Background=ColorOf("#E9E6DF"),VerticalAlignment=VerticalAlignment.Top,ClipToBounds=true};
    var lettering=Text(b.Name,16,"#577480");lettering.HorizontalAlignment=HorizontalAlignment.Center;lettering.VerticalAlignment=VerticalAlignment.Center;lettering.MaxWidth=66;lettering.TextAlignment=TextAlignment.Center;frame.Children.Add(lettering);
    h.Art=new Image{Stretch=Stretch.UniformToFill};frame.Children.Add(h.Art);dock.Children.Add(frame);
    h.Count=Btn("1",()=>{
     var menu=new ContextMenu();
     foreach(var book in h.Books){var src=list.FirstOrDefault(s=>Id(s)==book.Origin);var it=new MenuItem{Header=(src==null?book.Origin:NameOf(src)+"   "+Host(src))};it.Click+=(_,_)=>Open(book);menu.Items.Add(it);}
     menu.IsOpen=true;
    });
    h.Count.ToolTip="查看所有来源，选择一个打开";h.Count.Padding=new(10,5,10,5);h.Count.Background=ColorOf("#607D8B");h.Count.Foreground=Brushes.White;h.Count.VerticalAlignment=VerticalAlignment.Top;DockPanel.SetDock(h.Count,Dock.Right);dock.Children.Add(h.Count);
    var info=new StackPanel();dock.Children.Add(info);
    var name=Text(b.Name,20,"#222222");name.Margin=new(0,0,0,4);
    if(weight==1000)name.Inlines.InsertBefore(name.Inlines.FirstInline,new System.Windows.Documents.Run("●  "){Foreground=ColorOf("#42A047"),FontSize=14});
    info.Children.Add(name);
    h.By=Text("作者："+(by==""?"未知":by),15,"#333333");h.By.Margin=new(0,0,0,3);info.Children.Add(h.By);
    h.Tag=Text("",13,"#FFFFFF");h.Tag.Background=ColorOf("#607D8B");h.Tag.HorizontalAlignment=HorizontalAlignment.Left;h.Tag.Margin=new(0,0,0,3);h.Tag.Visibility=Visibility.Collapsed;info.Children.Add(h.Tag);
    h.Bio=Text("简介：暂无简介",14,"#404040");h.Bio.Margin=new(0);h.Bio.LineHeight=21;h.Bio.MaxHeight=63;h.Bio.TextTrimming=TextTrimming.CharacterEllipsis;info.Children.Add(h.Bio);
    row.MouseDoubleClick+=(_,e)=>{if(!h.Count.IsMouseOver){e.Handled=true;Open(h.Books[0]);}};
    int at=hits.Values.Count(x=>x!=h&&x.Weight>=weight);grid.Items.Insert(at,row);
   }
   if(h.Books.Any(v=>v.Origin==b.Origin))return;
   h.Books.Add(b);h.Count.Content=h.Books.Count.ToString();
   if(h.By.Text.EndsWith("未知")&&by!="")h.By.Text="作者："+by;
   if(b.Intro!=""&&h.Bio.Text.EndsWith("暂无简介"))h.Bio.Text="简介："+b.Intro.Replace('\n',' ');
   if(b.Tags!=""&&h.Tag.Text==""){h.Tag.Text=" "+b.Tags[..Math.Min(b.Tags.Length,60)]+" ";h.Tag.Visibility=Visibility.Visible;}
   if(b.Cover!=""&&h.Art.Tag==null){h.Art.Tag=b.Cover;_=Cover(h.Art,b.Cover,cancel.Token);}
   cache.Add(b);
  }
  void Go(bool more=false,string discover=null){
   var input=box.Text.Trim();if(Norm(input)==""&&discover==null){Note("请输入书名或作者");return;}
   if(input.Length>120){Note("关键词过长");return;}
   StopSearch();var cts=searchCts=new();var token=cts.Token;
   bool multi=scope.SelectedIndex<=0;
   var source=multi?null:list[scope.SelectedIndex-1];
   var generation=++epoch;
   var sw=Stopwatch.StartNew();
   var fresh=!more||input!=query||scope.SelectedIndex!=selectedIndex;
   if(fresh){
    selectedIndex=scope.SelectedIndex;term=query=input;explore=discover;p=1;hits.Clear();cache.Clear();grid.Items.Clear();errors.Clear();
    pool=Pool(list,rank);completed.Clear();
    if(input!=""){history.Remove(input);history.Insert(0,input);history=history.Take(15).ToList();Put("queries",history);}
    if(multi&&Get<List<Book>>("results:"+query) is {Count:>0} prior){
     foreach(var b in prior.Where(b=>list.Any(s=>Id(s)==b.Origin)))AddHit(b,true);
    }
   }else if(!multi)p++;
   var batch=multi?pool.Where(s=>!completed.Contains(Id(s))).Take(48).ToList():new List<JObject>{source};
   if(batch.Count==0){Note("已搜索全部可用站点");stop.Visibility=Visibility.Collapsed;return;}
   var jobs=batch.Select(s=>(s,e:EngineFor(Id(s)))).ToArray();int pageNo=p,done=0,matched=0;var link=explore;string word=query;
   var fromCache=hits.Count>0&&fresh;long first=-1;
   meter.Maximum=jobs.Length;meter.Value=0;stop.Visibility=Visibility.Visible;
   void StatusLine(string state){
    Note($"{state}   {done}/{jobs.Length} 站    ·    {hits.Count} 本    ·    {matched} 个站点命中    "+(fromCache?"已显示上次结果，正在核对    ":first>=0?$"首条 {first/1000.0:F2} 秒    ":"")+"双击阅读，点击数字换源");
   }
   saveSearch=()=>{
    Put("search-rank",rank);
    if(!multi||cache.Count==0)return;
    Put("results:"+word,cache.OrderByDescending(b=>Score(b,Norm(word))).Take(120).ToArray());
    var old=Get("cache-keys",new List<string>());old.Remove(word);old.Insert(0,word);
    foreach(var k in old.Skip(15))Run("delete from data where k=$k","results:"+k);
    Put("cache-keys",old.Take(15).ToArray());
   };
   StatusLine("搜索中");
   Work(async()=>{
    using var gate=new SemaphoreSlim(16);
    var pending=jobs.Select(async job=>{
     try{await gate.WaitAsync(token);}catch(OperationCanceledException){return;}
     try{
      if(token.IsCancellationRequested)return;
      using var timeout=CancellationTokenSource.CreateLinkedTokenSource(token);if(multi)timeout.CancelAfter(fastHosts.Contains(Host(job.s))||rank.GetValueOrDefault(Id(job.s))>0?8000:4500);
      var watch=Stopwatch.StartNew();
      var books=await Task.Run(()=>job.e.Locked(()=>job.e.Search(word,pageNo,link,timeout.Token,multi)),timeout.Token).WaitAsync(timeout.Token);
      if(generation!=epoch||token.IsCancellationRequested)return;
      int n=0;
      foreach(var book in books){
       if(multi&&Score(book,Norm(word))<0)continue;
       if(first<0)first=sw.ElapsedMilliseconds;
       AddHit(book,multi);n++;if(multi&&n>=15)break;
      }
      if(n>0){matched++;rank[Id(job.s)]=Math.Max(40,100-(int)watch.ElapsedMilliseconds/80);}
      errors.Add($"{NameOf(job.s)}  {Host(job.s)}    {watch.ElapsedMilliseconds} ms    返回 {books.Count}，匹配 {n}");
     }catch(Exception ex){
      if(generation!=epoch||token.IsCancellationRequested)return;
      rank[Id(job.s)]=Math.Max(-40,rank.GetValueOrDefault(Id(job.s))-10);errors.Add($"{NameOf(job.s)}  {Host(job.s)}    "+(ex is OperationCanceledException?"超时":ex.GetBaseException().Message));
     }finally{
      gate.Release();if(generation==epoch&&!token.IsCancellationRequested){completed.Add(Id(job.s));meter.Value=++done;StatusLine("搜索中");}
     }
    }).ToArray();
    await Task.WhenAll(pending);if(generation!=epoch)return;
    stop.Visibility=Visibility.Collapsed;
    saveSearch?.Invoke();saveSearch=null;
    fromCache=false;StatusLine(token.IsCancellationRequested?"已停止":"已完成");
   });
  }
  Add("搜索",()=>Go(),true);Add("更多",()=>Go(true));Add("历史",()=>{
   var menu=new ContextMenu();foreach(var key in history){var item=new MenuItem{Header=key};item.Click+=(_,_)=>{box.Text=key;Go();};menu.Items.Add(item);}
   var clear=new MenuItem{Header="清除历史与搜索缓存"};clear.Click+=(_,_)=>{history.Clear();Run("delete from data where k in ('queries','cache-keys') or k like 'results:%'");Note("已清除搜索历史与缓存");};menu.Items.Add(clear);menu.IsOpen=true;
  });
  Add("详情",()=>Ask("各站搜索耗时与状态",string.Join("\n",errors),true));Tools.Tag=errors;
  Add("发现",()=>{if(scope.SelectedIndex<=0){Note("请先选择一个具体书源");return;}var items=Regex.Split((string)list[scope.SelectedIndex-1]["exploreUrl"]??"",@"&&|\r?\n").Where(s=>s.Contains("::")).Select(s=>s.Split("::",2)).ToList();
   if(items.Count==0){Note("该源没有可用分类");return;}var menu=new ContextMenu();foreach(var it in items){var mi=new MenuItem{Header=it[0]};mi.Click+=(_,_)=>Go(false,it[1]);menu.Items.Add(mi);}menu.IsOpen=true;});
  box.KeyDown+=(_,e)=>{if(e.Key==Key.Enter){e.Handled=true;Go();}};box.Focus();box.SelectAll();
  Note("输入书名或作者，回车搜索。每批最多 48 个不同站点，点「更多」继续下一批。单源模式下「更多」翻页。");
 }
}

