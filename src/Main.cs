global using System.Windows;
global using System.Windows.Controls;
global using System.Windows.Input;
global using System.Windows.Media;
global using Microsoft.Win32;
global using Newtonsoft.Json;
using System.Speech.Synthesis;
using Microsoft.Web.WebView2.Wpf;
using Microsoft.Web.WebView2.Core;
using static Store;
namespace Reader;
public partial class Main:Window{
 [STAThread]public static void MainEntry()=>Start();
 static void Start(){
  AppDomain.CurrentDomain.SetData("REGEX_DEFAULT_MATCH_TIMEOUT",TimeSpan.FromMilliseconds(1200));
  Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
  var app=new Application();
  app.DispatcherUnhandledException+=(_,e)=>{MessageBox.Show(e.Exception.Message,"拾页");e.Handled=true;};
  try{
   if(Environment.GetCommandLineArgs().Contains("--test")){Tests.Run();return;}
   Init();app.Run(new Main());
  }catch(Exception ex){MessageBox.Show(ex.Message);}
 }
 public static void Boot()=>Start();
 List<JObject> sources;Dictionary<string,Online> clients=new();
 ListBox grid;Book current;ScrollViewer scroll;TextBlock page;Grid paper;ListBox toc;
 SpeechSynthesizer speech;CancellationTokenSource cancel=new();int epoch;bool reading;
 string lastSource="",term="";Button active;
 static Brush ColorOf(string hex)=>(Brush)new BrushConverter().ConvertFromString(hex);
 static TextBlock Text(string value,int size=14,string color="#274942")=>new(){Text=value,FontSize=size,Foreground=ColorOf(color),TextWrapping=TextWrapping.Wrap,Margin=new(5,4,5,4)};
 static TextBox Input(string hint,int width=205,string value="")=>new(){Width=width,Text=value,ToolTip=hint,MinHeight=36};
 static Button Btn(string label,Action click,bool hot=false){
  var b=new Button{Content=label};if(hot){b.Background=ColorOf("#257868");b.Foreground=Brushes.White;}
  b.Click+=(_,_)=>click();return b;
 }
 void Add(string name,Action click,bool hot=false)=>Tools.Children.Add(Btn(name,click,hot));
 void Note(string msg){Status.Text=msg;if(reading&&notice!=null)Toast(msg);}
 async void Work(Func<Task> job){try{await job();}catch(Exception e){Note(e.GetBaseException().Message);}}
 static string Ask(string title,string value="",bool big=false){
  var w=new Window{Title=title,Width=big?770:460,Height=big?610:170,WindowStartupLocation=WindowStartupLocation.CenterOwner,Owner=Application.Current.MainWindow};
  var box=new TextBox{Text=value,AcceptsReturn=big,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,TextWrapping=TextWrapping.Wrap,Padding=new(7),FontSize=15};
  var d=new DockPanel{Margin=new(14)};var ok=new Button{Content="确定",Height=34,Margin=new(0,8,0,0),IsDefault=!big};
  ok.Click+=(_,_)=>w.DialogResult=true;DockPanel.SetDock(ok,Dock.Bottom);d.Children.Add(ok);d.Children.Add(box);w.Content=d;box.Focus();return w.ShowDialog()==true?box.Text:null;
 }
 static string SavePath(string name){var d=new SaveFileDialog{FileName=name};return d.ShowDialog()==true?d.FileName:null;}
 static bool Confirm(string s)=>MessageBox.Show(s,"拾页",MessageBoxButton.YesNo)==MessageBoxResult.Yes;
 public Main(){
  InitializeComponent();
  sources=Get<List<JObject>>("sources")??JsonConvert.DeserializeObject<List<JObject>>(ResourceText("Shiye.DefaultSources"));
  lastSource=Get("lastSource","");Online.Browser=Browse;Online.EnableAjax=Get("ajax",false);
  void Tab(string text,Action fn,bool foot=false){
   Button b=null;b=Btn(text,()=>{Highlight(b);fn();});b.Foreground=Brushes.White;b.Background=Brushes.Transparent;b.Margin=new(0,3,0,3);b.Padding=new(12,13,12,13);
   NavIcon(b,text);(foot?Foot:Nav).Children.Add(b);
  }
  Tab("我的书架",Home);Tab("全网搜书",()=>Search());Tab("书源管理",Sources);Tab("订阅阅读",Feeds);Tab("导入图书",ImportBooks,true);Tab("设置与备份",Settings,true);
  Closing+=(_,_)=>{Leave();speech?.Dispose();Db.Dispose();};
  PreviewKeyDown+=Keys;Home();
 }
 void Highlight(Button b){if(active!=null)active.Background=Brushes.Transparent;active=b;b.Background=ColorOf("#32665D");}
 void Leave(){
  StopSearch();Panel.Margin=new(28,23,28,23);cancel.Cancel();cancel=new();epoch++;speech?.SpeakAsyncCancelAll();
  if(reading)EndReader();
  reading=false;Rail.Visibility=Visibility.Visible;Heading.Visibility=Visibility.Visible;
 }
 void Screen(string title,int tab){
  Leave();Highlight((Button)(tab<4?Nav:Foot).Children[tab%4]);Heading.Text=title;Tools.Children.Clear();Tools.Background=Brushes.Transparent;Tools.Margin=new(0,0,0,14);Tools.Tag=null;Area.Children.Clear();
  grid=new();Area.Children.Add(grid);Note($"书源 {sources.Count} 条    ·    数据保存在程序目录下的「我的数据」");
 }
 static string NameOf(JObject s)=>(string)s["bookSourceName"]??(string)s["bookSourceUrl"];
 static string Id(JObject s)=>(string)s["bookSourceUrl"];
 Online EngineFor(string origin){
  if(!clients.TryGetValue(origin,out var e))clients[origin]=e=new Online(sources.FirstOrDefault(s=>Id(s)==origin)??throw new Exception("原书源不存在，请重新导入"));
  return e;
 }
 Book Selected()=>((grid.SelectedItem as ListBoxItem)?.Tag as Book)??throw new Exception("请先选择一本书");
 void ImportBooks(){
  var d=new OpenFileDialog{Filter="电子书|*.txt;*.epub",Multiselect=true};if(d.ShowDialog()!=true)return;
  Work(async()=>{
   foreach(var f in d.FileNames){
    Note("正在导入 "+f);var pattern=Get("pattern","");var parts=await Task.Run(()=>Import(f,pattern));
    var b=new Book{Name=Path.GetFileNameWithoutExtension(f)};
    using var tx=Db.BeginTransaction();
    for(int i=0;i<parts.Count;i++){b.Chapters.Add(new(parts[i].Item1,i.ToString()));Put(Cache(b,i),parts[i].Item2);}
    Save(b);tx.Commit();
   }
   Home();
  });
 }
 void Export(Book b){
  if(SavePath(b.Name+".txt") is not string path)return;
  var txt=new StringBuilder();int n=0;
  for(int i=0;i<b.Chapters.Count;i++)if(Get<string>(Cache(b,i)) is string body){txt.AppendLine(b.Chapters[i].Name).AppendLine(body).AppendLine();n++;}
  if(n==0){Note("请先缓存正文");return;}File.WriteAllText(path,txt.ToString());Note($"已导出 {n} / {b.Chapters.Count} 章");
 }
 void Sources(){
  Screen("书源管理",2);var q=Input("名称、分组、网址");Tools.Children.Add(q);
  JObject Pick()=>grid.SelectedItem as JObject??throw new Exception("请选择书源");
  void Filter(){grid.ItemsSource=sources.Where(s=>(NameOf(s)+Id(s)+s["bookSourceGroup"]).Contains(q.Text,StringComparison.OrdinalIgnoreCase)).ToList();Note($"显示 {grid.Items.Count} / {sources.Count} 条    ·    双击书源可直接搜书");}
  grid.DisplayMemberPath="bookSourceName";q.TextChanged+=(_,_)=>Filter();grid.MouseDoubleClick+=(_,_)=>Search(Pick());
  void Merge(string raw){
   var tok=JToken.Parse(raw);var entries=(tok is JArray a?a.OfType<JObject>():new[]{(JObject)tok}).ToList();
   if(!entries.Any()||entries.Any(s=>string.IsNullOrWhiteSpace(Id(s))||s["bookSourceName"]==null))throw new Exception("请选择阅读 3.0 书源 JSON");
   if(!Confirm($"导入 {entries.Count} 条书源？相同网址的规则将被替换。请只使用可信的书源。"))return;
   var map=sources.ToDictionary(Id);foreach(var s in entries)map[Id(s)]=s;sources=map.Values.ToList();Put("sources",sources);clients.Clear();Filter();
  }
  Add("导入 JSON",()=>{var d=new OpenFileDialog{Filter="书源|*.json;*.txt"};if(d.ShowDialog()==true)Merge(Decode(File.ReadAllBytes(d.FileName)));},true);
  Add("编辑",()=>{if(Ask("编辑书源 JSON",Pick().ToString(),true) is string s)Merge(s);});
  Add("启用 / 停用",()=>{var s=Pick();s["enabled"]=!((bool?)s["enabled"]??true);Put("sources",sources);Note(NameOf(s)+"    enabled = "+s["enabled"]);});
  Add("导出全部",()=>{if(SavePath("书源.json") is string file)File.WriteAllText(file,JsonConvert.SerializeObject(sources));});
  Add("规则调试",()=>{var s=Pick();var r=Ask("输入提取规则",(string)s["ruleContent"]?["content"]??"id.content@html");if(r!=null&&Ask("粘贴测试 HTML 或 JSON","",true) is string html)Ask("提取结果",new Rules(s){Raw=html}.Field(html,r),true);});
  Add("删除",()=>{var s=Pick();if(Confirm("删除 "+NameOf(s)+"？")){sources.Remove(s);Put("sources",sources);clients.Remove(Id(s));Filter();}});Filter();
 }
 Book switching;
 void Open(Book b){
  StopSearch();
  if(b.Origin!="")b=Shelf().FirstOrDefault(t=>t.Origin==b.Origin&&t.Url==b.Url)??b;
  int id=++epoch;
  Work(async()=>{
   if(b.Chapters.Count==0){
    Note("正在读取目录…");var engine=EngineFor(b.Origin);b.Chapters=await Task.Run(()=>engine.Locked(()=>engine.Toc(b)));if(id!=epoch)return;
   }
   if(switching!=null&&switching.Id!=b.Id&&switching.Name==b.Name&&Confirm("将同名图书的进度和书签复制到新书源？原书会保留。")){
    var old=switching;
    int Match(int n)=>b.Chapters.FindIndex(c=>c.Name==old.Chapters[n].Name) is int idx&&idx>=0?idx:Math.Min(n,b.Chapters.Count-1);
    b.Index=Match(old.Index);b.Group=old.Group;
    foreach(var i in old.Marks.Keys.Where(x=>x>=0&&x<old.Chapters.Count)){int n=Match(i);b.Marks[n]=b.Chapters[n].Name;}
   }
   switching=null;
   Screen(b.Name,0);reading=true;current=b;Save(b);Rail.Visibility=Visibility.Collapsed;
   BeginReader();
  });
 }
 async Task<string> Body(Book b,int i){
  var k=Cache(b,i);if(Get<string>(k) is string body)return body;
  if(b.Origin=="")throw new Exception("找不到本地章节");
  var token=cancel.Token;var e=EngineFor(b.Origin);var value=await Task.Run(()=>e.Locked(()=>e.Read(b,i)));if(!token.IsCancellationRequested)Put(k,value);return value;
 }
 void CacheNext(Book b,int n)=>Work(async()=>{
  var token=cancel.Token;int start=b.Index,end=(int)Math.Min((long)start+n,b.Chapters.Count);
  for(int i=start;i<end;i++){if(token.IsCancellationRequested)return;Note($"缓存章节 {i-start+1} / {end-start}，返回书架停止");
   await Body(b,i);await Task.Delay(1200);}
  if(!token.IsCancellationRequested)Note("缓存完成");
 });
 void Settings(){
  Screen("设置与备份",5);Area.Children.Clear();var stack=new StackPanel();Area.Children.Add(new ScrollViewer{Content=stack});
  void Row(string label,string desc,Action edit){var d=new DockPanel{Margin=new(3,6,3,6)};var button=Btn(label,edit);button.Width=160;d.Children.Add(button);var t=Text(desc,14,"#5B756C");t.VerticalAlignment=VerticalAlignment.Center;d.Children.Add(t);stack.Children.Add(d);}
  Row("阅读字体",Get("font","Microsoft YaHei UI"),()=>{if(Ask("输入系统字体名称",Get("font","Microsoft YaHei UI")) is string s&&s.Trim()!=""){Put("font",s);Settings();}});
  Row("行距",Get("spacing",1.85)+" 倍",()=>{if(double.TryParse(Ask("行距 1.2 至 3"),out var n)&&n>=1.2&&n<=3){Put("spacing",n);Settings();}});
  int max=typeof(Store).Assembly.GetManifestResourceNames().Count(n=>n.StartsWith("Shiye.Background."));
  Row("阅读背景","当前编号 "+Get("bg",0)+"    ·    0 使用纯色主题，1 至 "+max+" 使用原版背景",()=>{if(int.TryParse(Ask("背景编号"),out var n)&&n>=0&&n<=max){Put("bg",n);Settings();}});
  Row("朗读速度",Get("speed",0)+"    ·    使用 Windows 默认语音",()=>{if(int.TryParse(Ask("速度 -10 至 10"),out var n)){Put("speed",Math.Clamp(n,-10,10));Settings();}});
  Row("正文净化","输入正则表达式，隐藏匹配内容。留空恢复原文。",()=>EditRegex("replace"));
  Row("同站脚本请求",Online.EnableAjax?"允许 java.ajax 在当前站点内发送 GET 请求，点击关闭。":"默认关闭。仅在信任书源时开启 java.ajax 同站 GET 请求。",()=>{Online.EnableAjax=!Online.EnableAjax;Put("ajax",Online.EnableAjax);Settings();});
  Row("WebDAV 上传","上传书名、作者、章节进度和书签至指定 HTTPS 文件，覆盖已有远程进度。",()=>Sync(true));
  Row("WebDAV 下载","按书名和作者匹配，更新本地阅读进度和书签。仅兼容拾页格式。",()=>Sync(false));
  Row("TXT 分章规则","仅影响新导入的 TXT。留空使用默认分章。",()=>EditRegex("pattern"));
  Row("备份到本地","包含书籍、进度、书签、已下载正文、设置及自定义书源。",()=>{if(SavePath("拾页备份.db") is string path){Backup(path,false);Note("已备份到 "+path);}});
  Row("恢复本地备份","仅支持拾页生成的数据库。恢复前自动保存一份当前数据。",()=>{var d=new OpenFileDialog{Filter="拾页备份|*.db"};if(d.ShowDialog()==true&&Confirm("用所选备份替换当前书架和设置？")){Backup(d.FileName,true);}});
  Row("阅读规则帮助","查看书源规则与兼容范围。",()=>Ask("书源规则帮助",ResourceText("Shiye.Rules"),true));
 }
 void EditRegex(string key){if(Ask("输入正则表达式",Get(key,"")) is string s){_ =new Regex(s);Put(key,s);Note("已保存");}}
 void Backup(string path,bool restore){
  if(string.Equals(Path.GetFullPath(path),Path.GetFullPath(Db.DataSource),StringComparison.OrdinalIgnoreCase))throw new Exception("不能选择正在使用的数据库");
  using var other=new SqliteConnection(new SqliteConnectionStringBuilder{DataSource=path,Pooling=false,Mode=restore?SqliteOpenMode.ReadOnly:SqliteOpenMode.ReadWriteCreate}.ToString());other.Open();
  if(!restore){Db.BackupDatabase(other);return;}
  using var c=other.CreateCommand();c.CommandText="select k,v from data limit 1";c.ExecuteScalar();
  Backup(Path.Combine(Dir,"恢复前-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+".db"),false);other.BackupDatabase(Db);
  sources=Get<List<JObject>>("sources")??JsonConvert.DeserializeObject<List<JObject>>(ResourceText("Shiye.DefaultSources"));clients.Clear();Home();
 }
 void Feeds(){
  Screen("订阅阅读",3);var urls=Get("feeds",new List<string>());var box=new ComboBox{IsEditable=true,Width=340,ItemsSource=urls,SelectedIndex=0,Margin=new(3)};Tools.Children.Add(box);
  Add("读取并订阅",()=>Work(async()=>{
   var url=box.Text.Trim();var id=epoch;var net=new Online(new JObject{{"bookSourceUrl",url}});var xml=System.Xml.Linq.XDocument.Parse(await net.Fetch(url));if(id!=epoch)return;
   if(!urls.Contains(url)){urls.Add(url);Put("feeds",urls);box.Items.Refresh();}grid.Items.Clear();
   foreach(var it in xml.Descendants().Where(t=>t.Name.LocalName is "entry" or "item")){
    string V(string k)=>it.Elements().FirstOrDefault(t=>t.Name.LocalName==k)?.Value??"";
    var text=Rules.Clean(new[]{V("encoded"),V("content"),V("description"),V("summary")}.MaxBy(t=>t.Length));
    var row=new ListBoxItem{Content=V("title")};row.MouseDoubleClick+=(_,_)=>Ask(V("title"),text,true);grid.Items.Add(row);
   }Note($"读取 {grid.Items.Count} 条，双击查看订阅正文");
  }),true);
  Add("取消订阅",()=>{urls.Remove(box.Text);Put("feeds",urls);Feeds();});Note("输入 RSS 或 Atom 地址，双击文章阅读摘要或正文");
 }
 Task<string> Browse(string url)=>Dispatcher.InvokeAsync(async()=>{
  if(!Confirm("书源请求加载动态网页，将在独立窗口打开。仅对可信网站继续。\n"+url))throw new Exception("已取消");
  var web=new WebView2{CreationProperties=new CoreWebView2CreationProperties{UserDataFolder=Path.Combine(Dir,"WebView")}};
  var d=new DockPanel();var w=new Window{Content=d,Owner=this,Title="网页加载完毕后点击提取",Width=920,Height=690};string html=null;
  var btn=new Button{Content="提取当前页面",Height=42,IsEnabled=false};DockPanel.SetDock(btn,Dock.Top);d.Children.Add(btn);d.Children.Add(web);
  btn.Click+=async(_,_)=>{html=JsonConvert.DeserializeObject<string>(await web.ExecuteScriptAsync("document.documentElement.outerHTML"));w.Close();};
  try{await web.EnsureCoreWebView2Async();web.CoreWebView2.NewWindowRequested+=(_,e)=>e.Handled=true;web.CoreWebView2.DownloadStarting+=(_,e)=>e.Cancel=true;
   web.NavigationCompleted+=(_,e)=>btn.IsEnabled=e.IsSuccess;web.Source=new Uri(url);w.ShowDialog();return html??throw new Exception("未提取页面");
  }finally{web.Dispose();}
 }).Task.Unwrap();
}
class Entry{[STAThread] public static void Main()=>Reader.Main.Boot();}




