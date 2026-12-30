using static Store;
using System.IO.Compression;
namespace Reader;
class Tests{
 public static List<string> Log=[];
 public static void Check(bool ok,string name){
  if(!ok)throw new Exception("FAILED "+name);Log.Add("PASS "+name);
 }
 public static void Run(){
  Dir=Path.Combine(AppContext.BaseDirectory,"test-"+Guid.NewGuid().ToString("N"));Init();
  try{
   var all=JsonConvert.DeserializeObject<List<JObject>>(ResourceText("Shiye.DefaultSources"));
   Check(all.Count==703&&all.Select(x=>(string)x["bookSourceUrl"]).Distinct().Count()==703,"703 unique source definitions");
   Check(Enumerable.Range(1,14).All(n=>Resource("Shiye.Background."+n).Length>0)&&ResourceText("Shiye.Rules").Length>0,"embedded backgrounds and help");var e=new Online(all[4]){Key="中文",Base="https://fixture.invalid/"};
   Check(e.Request("/s?k={{key}}").Item1.EndsWith("%E4%B8%AD%E6%96%87"),"URL encode");
   var post=e.Request("/s,{method:'POST',charset:'gbk',body:'k={{key}}'}");
   Check((string)post.Item2["body"]=="k=%D6%D0%CE%C4","GBK POST");
   Check(e.Field("<div class='list'><a>甲</a><a>乙</a></div>","class.list@tag.a.-1@text")=="乙","negative index");
   Check(e.Field("<a href='abc'>c</a>","//a/@href")=="abc","XPath");
   Check(e.Field("{\"data\":[{\"name\":\"红楼梦\"}]}","$.data[0].name")=="红楼梦","JSONPath");
   Check(e.Field("<p>测试</p>","@put:{v:'p@text'}@get:{v}")=="测试","variables");
   Check(e.Field("<a>book</a>","a@text@js:result.toUpperCase()")=="BOOK","JavaScript");
   Check(e.Field("<b>作者：甲</b>","i@text||b@text##作者：")=="甲","fallback and regex");
   Check(e.List("<ul><li>A</li><li>B</li><li>C</li></ul>","li!0:1").Count==1,"exclusion");
   Check(e.List("<ul><li>A</li><li>B</li><li>C</li></ul>","-li:nth-child(n+2)").Select(v=>((HtmlNode)v).InnerText).SequenceEqual(new[]{"C","B"}),"reverse and nth-child");
   Check(e.Field("<div><b>甲</b></div>","//div/html()")=="<b>甲</b>","XPath html()");
   Check(e.List("{\"data\":[{\"name\":\"甲\"}]}","data[*]").Count==1,"implicit JSON path");
   using var server=new System.Net.Sockets.TcpListener(IPAddress.Loopback,0);server.Start();
   var urlLocal="http://"+server.LocalEndpoint+"/";
   var task=Task.Run(async()=>{
    using var client=await server.AcceptTcpClientAsync();using var stream=client.GetStream();
    using var reader=new StreamReader(stream,Encoding.ASCII);var line=await reader.ReadLineAsync();string s;int n=0;
    while(!string.IsNullOrEmpty(s=await reader.ReadLineAsync()))if(s.StartsWith("Content-Length:"))n=int.Parse(s.Split(':')[1]);
    var chars=new char[n];await reader.ReadBlockAsync(chars,0,n);
    var bytes=Encoding.GetEncoding("gbk").GetBytes("本机网络测试");
    await stream.WriteAsync(Encoding.ASCII.GetBytes($"HTTP/1.1 200 OK\r\nContent-Length: {bytes.Length}\r\nContent-Type: text/html; charset=gbk\r\nConnection: close\r\n\r\n"));
    await stream.WriteAsync(bytes);
    return line.StartsWith("POST /find ")&&new string(chars)=="k=%D6%D0%CE%C4";
   });
   var net=new Online(new JObject{{"bookSourceUrl",urlLocal}}){Base=urlLocal,Key="中文"};
   var response=net.Fetch("/find,{method:'POST',charset:'gbk',body:'k={{key}}'}").GetAwaiter().GetResult();
   Check(response=="本机网络测试"&&task.Result,"loopback HTTP POST and response decoding");
   var fixture=new Dictionary<string,string>{
    ["/b"]="<dl id='list'><dd><a href='/c1'>第一章</a></dd><dd><a href='/c2'>第二章</a></dd></dl>",
    ["/c1"]="<div id='content'>一<br>二</div><a href='/p'>下一页</a>",["/p"]="<div id='content'>三</div>"
   };
   e.Fixture=u=>Task.FromResult(fixture.GetValueOrDefault(new Uri(u).AbsolutePath,"<table><tr><td>书名</td></tr><tr><td><a href='/b'>红楼梦</a></td><td>第一章</td><td>曹雪芹</td></tr></table>"));
   var b=e.Search("红楼梦").GetAwaiter().GetResult().Single();
   Check(b.Name=="红楼梦"&&b.Author=="曹雪芹","APK source #5 search");
   b.Chapters=e.Toc(b).GetAwaiter().GetResult();Check(b.Chapters.Count==2,"APK source #5 TOC");
   Check(e.Read(b,0).GetAwaiter().GetResult().StartsWith("一\n二"),"APK source #5 body");
   e.S=(JObject)e.S.DeepClone();e.S["ruleContent"]["nextContentUrl"]="text.下一页@href";
   Check(e.Read(b,0).GetAwaiter().GetResult()=="一\n二\n三","page merge");
   var txt=Path.Combine(Dir,"test.txt");File.WriteAllText(txt,"第一章 开始\n甲\n第二章 结束\n乙",Encoding.GetEncoding("GBK"));var parts=Import(txt);
   Check(parts.Count==2&&parts[1].Item2.Contains("乙"),"TXT GBK chapter split");
   var epub=Path.Combine(Dir,"test.epub");
   using(var zip=ZipFile.Open(epub,ZipArchiveMode.Create)){
    void Add(string name,string s){using var w=new StreamWriter(zip.CreateEntry(name).Open());w.Write(s);}
    Add("META-INF/container.xml","<container><rootfile full-path='OPS/index.opf'/></container>");
    Add("OPS/index.opf","<package><manifest><item id='t' href='1.xhtml'/></manifest><spine><itemref idref='t'/></spine></package>");
    Add("OPS/1.xhtml","<body><h1>序言</h1><p>你好</p></body>");
   }
   Check(Import(epub).Single().Item2.Contains("你好"),"EPUB spine");
   using(var tx=Db.BeginTransaction()){Save(b);Put(Cache(b,0),"甲");Put(Cache(b,1),"乙");tx.Commit();}
   var w=new Main();w.Smoke(b);
   int count=0,staticOk=0,failed=0;
   var report=new List<string>{"序号\t静态检查\t说明"};string sample="<html><body><div><a href='/book'>样例</a></div></body></html>";
   foreach(var s in all){
    count++;var engine=new Online(s){Base=(string)s["bookSourceUrl"],Key="测试"};
    string status="通过",detail="";
    var rules=new[]{(string)s["ruleSearch"]?["bookList"],(string)s["ruleToc"]?["chapterList"],(string)s["ruleContent"]?["content"]};
    string url=(string)s["searchUrl"]??"";
    if(rules.Any(string.IsNullOrWhiteSpace)||url=="")status="缺少字段";
    else if(Regex.IsMatch(url+string.Join("",rules),@"(?i)@js:|<js>|\{\{(?!key\}\}|page\}\})|webView|@put:|\$\."))status="需专项测试";
    else try{engine.Request(url);var input=rules[0].Contains("[*]")?"{\"data\":[],\"sections\":[],\"body\":\"测试\"}":sample;engine.List(input,rules[0]);engine.List(input,rules[1]);engine.Field(input,rules[2]);staticOk++;}
    catch(Exception ex){status="异常";detail=ex.Message.Split('\n')[0];failed++;}
    report.Add($"{count}\t{status}\t{detail}");
   }
   File.WriteAllLines(Path.Combine(AppContext.BaseDirectory,"audit.tsv"),report,Encoding.UTF8);
   Log.Add($"Offline templates only: {staticOk} parsed, {failed} errors, {count-staticOk-failed} skipped. No live site verification.");
  }catch(Exception ex){Log.Add(ex.ToString());Environment.ExitCode=1;}
  finally{File.WriteAllLines(Path.Combine(AppContext.BaseDirectory,"test.log"),Log);}
 }
}
public partial class Main{
 internal void Smoke(Book b){
  ShowInTaskbar=false;Opacity=0;Show();UpdateLayout();Tests.Check(grid.Items.Count==1,"WPF shelf");
  Sources();Tests.Check(grid.Items.Count==703,"source manager");Search();Settings();Feeds();Home();
  VerifySearch();Home();
  Open(b);UpdateLayout();Tests.Check(page.Text=="甲","read SQLite cache");ShowChapter(1);Home();
  Tests.Check(Shelf().Single().Index==1,"resume position");
  var data=ProgressJson(Shelf());b.Index=0;Save(b);Tests.Check(ApplyProgress(data)==1&&Shelf().Single().Index==1,"WebDAV progress JSON round-trip");
  var backup=Path.Combine(Dir,"copy.db");Backup(backup,false);Run("delete from data");Backup(backup,true);
  Tests.Check(Shelf().Single().Index==1,"backup restore");VerifyReading();Close();
 }
 void Pump(int duration=140){
  var frame=new System.Windows.Threading.DispatcherFrame();
  var timer=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromMilliseconds(duration)};
  timer.Tick+=(_,_)=>{timer.Stop();frame.Continue=false;};timer.Start();System.Windows.Threading.Dispatcher.PushFrame(frame);UpdateLayout();
 }
 void Shot(string name){
  var el=(FrameworkElement)Content;el.UpdateLayout();
  var bmp=new System.Windows.Media.Imaging.RenderTargetBitmap((int)el.ActualWidth,(int)el.ActualHeight,96,96,PixelFormats.Pbgra32);
  bmp.Render(el);var png=new System.Windows.Media.Imaging.PngBitmapEncoder();png.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(bmp));
  using var f=File.Create(Path.Combine(AppContext.BaseDirectory,name+".png"));png.Save(f);
 }
 void VerifyReading(){
  var book=new Book{Name="山海之间",Author="林渡"};
  for(int i=0;i<10;i++){
   book.Chapters.Add(new($"第{i+1}章   "+new[]{"雾起时分","从码头出发","山路上的灯","潮水的声音","松林深处"}[i%5],i.ToString()));
   Put(Cache(book,i),string.Join("\n",Enumerable.Repeat("天刚亮，雾气从水面升了起来。站在岸边往远处看，整座小岛只剩下一片淡淡的轮廓。\n渡船在码头停了一夜。船头的灯还亮着，一只白鹭从系缆的木桩上飞起，贴着水面，向对岸去了。\n风把远处的钟声送过来。等最后一下余音消失，他合上手里的书，沿着石阶慢慢走下去。",6)));
  }
  Save(book);Home();Pump(350);Shot("shelf");
  Open(book);Pump(400);Shot("reader");
  Tests.Check(leaves.Count==2&&leaves[1].Y>scroll.ViewportHeight,"next chapter preloaded");CheckPages();
  Glide(300);Pump(600);Tests.Check(scroll.VerticalOffset>290,"smooth scrolling");
  for(int n=1;n<=7;n++){
   var next=leaves.Single(x=>x.Index==n);scroll.ScrollToVerticalOffset(next.Y+125);Pump();
   Tests.Check(current.Index==n&&Math.Abs(scroll.VerticalOffset-next.Y-125)<3&&leaves.Count<=5,"seamless forward "+n);
  }
  for(int n=6;n>=3;n--){
   var prev=leaves.Single(x=>x.Index==n);scroll.ScrollToVerticalOffset(prev.Y+90);Pump();
   Tests.Check(current.Index==n&&Math.Abs(scroll.VerticalOffset-prev.Y-90)<3,"anchored reverse "+n);
  }
  Appearance();Pump(300);Shot("layout");Adjust("size",2);CloseDrawer();Contents(false);Pump(280);Shot("contents");CloseDrawer();
  ToggleMark();var wanted=current.Index;var pos=scroll.VerticalOffset-leaves.First(x=>x.Index==wanted).Y;
  Home();var back=Shelf().First(x=>x.Id==book.Id);Open(back);Pump(280);
  Tests.Check(current.Index==wanted&&current.Marks.ContainsKey(wanted)&&Math.Abs(scroll.VerticalOffset-leaves.First(x=>x.Index==wanted).Y-pos)<3,"resume chapter and local offset");
  var anchor=leaves.Single(x=>x.Index==wanted);
  var near=anchor.Root.ActualHeight-85;scroll.ScrollToVerticalOffset(anchor.Y+near);Pump();Home();
  Open(Shelf().Single(x=>x.Id==book.Id));Pump(300);
  Tests.Check(current.Index==wanted&&Math.Abs(scroll.VerticalOffset-leaves.Single(x=>x.Index==wanted).Y-near)<3,"resume within last viewport of chapter");
  Adjust("size",4);Pump();
  Tests.Check(current.Index==wanted&&Math.Abs(ActiveLeaf.Y+ActiveLeaf.Root.ActualHeight-scroll.VerticalOffset-85)<15,"reflow near chapter boundary");
  Adjust("size",-4);Pump();
  theme=3;Palette();BuildBars();Reflow();Pump(260);Shot("night");
  var now=leaves.Single(x=>x.Index==wanted);
  var snippet=(string)((TextBlock)now.Paragraphs.Children[0]).Tag;
  journal.Add(new(current.Chapters[wanted].Url,0,snippet,"test memo"));Put("notes:"+current.Id,journal);Home();
  Open(Shelf().Single(x=>x.Id==book.Id));Pump(280);
  Tests.Check(journal.Single().Memo=="test memo"&&((TextBlock)leaves.Single(x=>x.Index==wanted).Paragraphs.Children[0]).TextDecorations?.Count==1,"saved note and underline restored");
  Notebook();CloseDrawer();TimePanel();CloseDrawer();Auto();sleepAt=DateTime.Now.AddSeconds(-1);CountTime(null,EventArgs.Empty);
  Tests.Check(!automatic&&sleepAt==null,"stop timer");
  var location="https://fixture-reading.invalid";
  var sample=new Book{Name="离线测试",Origin=location,Url=location,Chapters=[new("上",location+"/1"),new("下",location+"/2")]};
  int attempts=0;
  var fake=new Online(new JObject{{"bookSourceUrl",location},{"ruleContent",new JObject{{"content","#text@html"}}}});
  clients[location]=fake;
  fake.Fixture=async url=>{
   await Task.Delay(60);
   if(url.EndsWith("/2")&&++attempts==1)throw new IOException("模拟断线");
   return "<article id='text'>"+string.Concat(Enumerable.Repeat("测试正文。<br>",40))+"</article>";
  };
  void WaitForLoad(Func<bool> ready){
   var timer=System.Diagnostics.Stopwatch.StartNew();
   while(!ready()&&timer.ElapsedMilliseconds<5000)Pump(40);
   Tests.Log.Add($"Load after {timer.ElapsedMilliseconds} ms, attempts {attempts}, chapters {leaves.Count}, failed {failed.Count}");
  }
  Home();Open(sample);WaitForLoad(()=>failed.ContainsKey(1));
  Tests.Check(leaves.Count==1&&failed.ContainsKey(1)&&current.Index==0,"preload failure keeps previous text");
  Retry();WaitForLoad(()=>leaves.Count==2||failed.ContainsKey(1));Tests.Check(leaves.Count==2&&attempts==2&&current.Index==0,"retry appends missing chapter");
  var point=leaves[1].Y;scroll.ScrollToVerticalOffset(point-48);Pump(120);Glide(165);Pump(550);
  Tests.Check(current.Index==1&&scroll.VerticalOffset>point+90,"wheel animation crosses cached network boundary");
  scroll.ScrollToVerticalOffset(point-35);Pump(150);Auto();
  for(int frame=0;frame<100;frame++)AdvanceAutomatic(.016);
  Pump(120);Tests.Check(current.Index==1&&scroll.VerticalOffset>point,"automatic scrolling crosses into next chapter");
  Home();CheckReadingPosition();
 }
 void CheckReadingPosition(){
  var book=new Book{Name="重排测试",Chapters=[new("第一章","long")]};
  Put(Cache(book,0),string.Concat(Enumerable.Repeat("晚风吹过树林，山谷里的灯火慢慢亮了起来。",180)));
  Open(book);Pump(300);
  var oldWidth=Width;var oldHeight=Height;var oldColumn=column;
  column=1348;Width=960;Height=650;Reflow();Pump();
  scroll.ScrollToVerticalOffset(1400);Pump();
  var saved=spot;
  Tests.Check(saved!=null&&saved.Character>500,"character within long paragraph");
  void CheckLine(string action){
   Pump(180);
   double? y=CharacterY(ActiveLeaf,saved);
   double error=Math.Abs((y??-9999)-scroll.VerticalOffset-saved.Ratio*scroll.ViewportHeight);
   Tests.Log.Add($"{action} drift {error:F2} DIP");
   Tests.Check(error<2&&spot==saved,action);
  }
  Width=1390;Height=810;CheckLine("wider window");
  WindowState=WindowState.Maximized;CheckLine("maximize");
  WindowState=WindowState.Normal;CheckLine("restore window");
  Fullscreen();CheckLine("enter fullscreen");Fullscreen();CheckLine("exit fullscreen");
  for(int i=0;i<6;i++){Width=960+i%2*340;Pump(50);}
  CheckLine("repeated resize");
  Adjust("size",5);Adjust("tracking",1);Adjust("indent",-1);CheckLine("font spacing and indentation");
  SwitchMode(5);Pump();
  Tests.Check(slices.Any(slice=>CharacterY(ActiveLeaf,saved)>=slice.Start&&CharacterY(ActiveLeaf,saved)<slice.End),"same character in spread");
  SwitchMode(0);CheckLine("return to scroll");
  Home();Width=995;Height=670;Pump();Open(Shelf().Single(b=>b.Id==book.Id));CheckLine("reopen at different width");
  BeginPointer(new Point(10,300),MouseButton.Left,1,false);
  DragBy(24,.016);DragFrame(.016);scroll.UpdateLayout();
  Tests.Check(scroll.VerticalOffset<=autoY&&scroll.VerticalOffset>autoY-10,"drag follows pointer within frame");
  DragBy(-15,.012);Tests.Check(velocity<0,"drag direction reversal");
  prevTick=0;EndPointer(new Point(10,291));Pump();
  Tests.Check(!coasting&&Math.Abs(autoY-scroll.VerticalOffset)<1,"pause before release stops immediately");
  BeginPointer(new Point(10,300),MouseButton.Middle,1,false);
  DragBy(38,.018);prevTick=System.Diagnostics.Stopwatch.GetTimestamp();EndPointer(new Point(10,262));
  if(SystemParameters.ClientAreaAnimation){
   double y=autoY,v=velocity;DragFrame(.016);
   Tests.Check(coasting&&autoY>y&&velocity>0&&velocity<v,"release momentum slows down");
   BeginPointer(new Point(10,200),MouseButton.Left,1,false);
   Tests.Check(!coasting&&velocity==0,"new press cancels momentum");
   EndPointer(new Point(10,200));
  }
  Adjust("size",-5);Adjust("tracking",-1);Adjust("indent",1);column=oldColumn;
  Home();Width=oldWidth;Height=oldHeight;
 }
 void CheckPages(){
  var l=ActiveLeaf;var t=(TextBlock)l.Paragraphs.Children[0];
  var token=WordBounds("上海的天气",3);Tests.Log.Add("Chinese segment "+"上海的天气"[token.Item1..token.Item2]);Tests.Check(token.Item1<=3&&token.Item2>3,"word selection");
  var r=Letter(t,4);var pt=t.TranslatePoint(new Point(r.X+2,r.Y+r.Height/2),paper);
  Tests.Log.Add($"letter {r} origin {pt} hit {TextHit(pt,false)}");
  Tests.Check(TextHit(pt,false)?.Para==0&&TextHit(new Point(10,pt.Y),false)==null,"text versus blank space");
  BeginPointer(pt,MouseButton.Left,3,false);EndPointer(pt);Tests.Check(SelectedText()==t.Text,"triple click paragraph");ClearSelection();
  BeginPointer(pt,MouseButton.Middle,1,false);MovePointer(new Point(pt.X,pt.Y-75));prevTick=0;EndPointer(pt);Pump(80);
  Tests.Check(scroll.VerticalOffset>=74&&startPick==null,"middle mouse drag on text");scroll.ScrollToTop();Pump(75);
  BeginPointer(new Point(10,275),MouseButton.Left,1,false);MovePointer(new Point(10,145));prevTick=0;EndPointer(new Point(10,145));Pump(80);
  Tests.Check(scroll.VerticalOffset>=129&&startPick==null,"blank left mouse drag");scroll.ScrollToTop();Pump(75);
  BeginPointer(pt,MouseButton.Left,1,false);MovePointer(new Point(pt.X+104,pt.Y));EndPointer(new Point(pt.X+104,pt.Y));
  Tests.Check(SelectedText().Length>1&&selectionBar.Visibility==Visibility.Visible,"drag text and show actions");ClearSelection();
  startPick=new(0,0,2);endPick=new(0,1,8);PaintSelection();Shot("selection");
  Tests.Check(highlights.Children.Count>=3&&SelectedText().Contains(Environment.NewLine),"multiline selection");
  endPick=new(1,0,8);Tests.Check(SelectedText().EndsWith(t.Text[..8]),"selection across chapter boundary");ClearSelection();
  foreach(int m in new[]{1,2,3,4,6,5}){
   SwitchMode(m);Pump(90);var total=Cuts(l).Count;
   Tests.Check(total>1&&slices.Count==StepPages,"page mode "+m);
   Turn(1);Pump(340);Tests.Check(shownPage==StepPages,"advance "+m);
   if(m==5)Shot("spread");
   GoPage(0,0);
  }
  SwitchMode(0);Pump(150);
  ShowSettings(1);Pump(400);Shot("fonts");CloseDrawer();
  Put("preset-test",CaptureDecor());Tests.Check(Get<Preset>("preset-test")==CaptureDecor(),"theme preset round trip");ShowSettings(3);Pump(480);Shot("papers");CloseDrawer();
  stock=-2;Decorate();Pump(150);Shot("linen");stock=0;Decorate();
  var orig=font;ShowSettings(1);priorFont=font;font="SimSun";Reflow();CloseDrawer();Tests.Check(font==orig,"font preview reset");
  Adjust("tracking",1);Pump(100);
  var raw=(string)t.Tag;startPick=new(0,0,2);endPick=new(0,0,7);
  var copied=SelectedText();Tests.Check(copied==raw[..3],"spacing excluded from clipboard text");
  KeepSelection(false);Pump(120);Tests.Check(journal.Last().End==3&&t.Inlines.Count>=2,"selection underline with spacing");
  startPick=new(0,0,2);endPick=new(0,0,7);Tests.Check(SelectedText()==copied,"select after underline");ClearSelection();
  journal.Clear();Put("notes:"+current.Id,journal);Adjust("tracking",-1);Pump(150);
  var count=Cuts(l).Count;Adjust("size",8);Pump(100);Tests.Check(Cuts(l).Count>count,"page count tracks font size");Adjust("size",-8);Pump(100);
  SwitchMode(2);GoPage(Cuts(l).Count-1,0);Turn(1);Pump(300);
  Tests.Check(current.Index==1&&shownPage==0,"paging next chapter");
  Turn(-1);Pump(300);Tests.Check(current.Index==0&&shownPage==Cuts(l).Count-1,"paging previous chapter");
  GoPage(0,0);SwitchMode(0);Pump(150);
 }
 void VerifySearch(){
  SynchronizationContext.SetSynchronizationContext(new System.Windows.Threading.DispatcherSynchronizationContext(Dispatcher));
  var orig=sources;
  string live=null;
  var slowSource=new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
  sources=live==null?new[]{0,4,9}.Select(i=>(JObject)orig[4].DeepClone()).ToList():orig;
  if(live==null){
   for(int i=0;i<sources.Count;i++){
    int n=i;var s=sources[i];s["bookSourceUrl"]="https://fixture"+i+".invalid";s["bookSourceName"]="test "+i;
    EngineFor(Id(s)).Fixture=async url=>{if(n==0)await slowSource.Task;else await Task.Delay(n*60);return "<table><tr><td>header</td></tr><tr><td><a href='/b'>红楼梦</a></td><td>最新</td><td>曹雪芹</td></tr></table>";};
   }
  }
  Search();var q=Tools.Children.OfType<TextBox>().Single();q.Text=live??"红楼梦";
  var button=Tools.Children.OfType<Button>().First();var stop=Area.Children.OfType<Button>().First();
  var watch=System.Diagnostics.Stopwatch.StartNew();
  void Click(Button b)=>b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
  void Wait(Func<bool> condition,int timeout){
   var sw=System.Diagnostics.Stopwatch.StartNew();
   while(!condition()&&sw.ElapsedMilliseconds<timeout){Dispatcher.Invoke(()=>{},System.Windows.Threading.DispatcherPriority.Background);Thread.Sleep(10);}
  }
  Click(button);Wait(()=>grid.Items.Count>0,9000);
  Tests.Log.Add("First displayed row at "+watch.ElapsedMilliseconds+" ms. "+Status.Text);
  Tests.Check(grid.Items.Count>0,"first multi-source hit");
  var first=(ListBoxItem)grid.Items[0];var dock=(DockPanel)first.Content;var badge=dock.Children.OfType<Button>().Single();
  Wait(()=>badge.Content.ToString()!="1"||stop.Visibility!=Visibility.Visible,8500);
  Tests.Log.Add("Grouped sources "+badge.Content+" after "+watch.ElapsedMilliseconds+" ms. "+Status.Text);
  if(live!=null)Tests.Log.AddRange((List<string>)Tools.Tag);
  Tests.Check(int.Parse(badge.Content.ToString())>=2,"multiple origins in a single row");
  if(live==null)Tests.Check(!slowSource.Task.IsCompleted&&stop.Visibility==Visibility.Visible,"results before slow source");
  Click(stop);slowSource.TrySetResult(true);Wait(()=>stop.Visibility!=Visibility.Visible,1500);
  Tests.Check(grid.Items.Count>0&&stop.Visibility!=Visibility.Visible,"cancel search without clearing");
  if(live==null){
   Click(button);Tests.Check(grid.Items.Count==1,"immediate cached result");Click(stop);
  }
  sources=orig;
 }
}


