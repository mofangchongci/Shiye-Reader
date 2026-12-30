using static Store;
namespace Reader;
public partial class Main{
 internal record Progress(string Name,string Author,string Chapter,int Index,Dictionary<int,string> Marks);
 internal static string ProgressJson(IEnumerable<Book> books)=>JsonConvert.SerializeObject(books.Select(b=>new Progress(b.Name,b.Author,b.Chapters[b.Index].Name,b.Index,b.Marks)));
 internal static int ApplyProgress(string json){
  var data=JsonConvert.DeserializeObject<List<Progress>>(json);
  var books=Shelf();int count=0;
  using var tx=Db.BeginTransaction();
  foreach(var b in books){
   var item=data.FirstOrDefault(p=>p.Name==b.Name&&p.Author==b.Author);
   if(item==null)continue;
   int n=b.Chapters.FindIndex(c=>c.Name==item.Chapter);
   b.Index=n>=0?n:Math.Clamp(item.Index,0,b.Chapters.Count-1);b.Offset=0;b.Anchor=null;
   if(item.Marks!=null)b.Marks=item.Marks.Where(p=>p.Key>=0&&p.Key<b.Chapters.Count).ToDictionary();
   Save(b);count++;
  }
  tx.Commit();return count;
 }
 void Sync(bool upload)=>Work(async()=>{
  var path=Ask("WebDAV 的完整 HTTPS 文件地址，例如 https://服务器/dav/reader.json",Get("dav",""));
  if(path==null)return;
  var uri=new Uri(path);if(uri.Scheme!="https"||uri.UserInfo!=""||uri.Query!=""||uri.Fragment!=""||!uri.AbsolutePath.EndsWith(".json",StringComparison.OrdinalIgnoreCase))throw new Exception("请填写以 .json 结尾的 HTTPS 文件地址，勿包含凭据或参数");
  var user=Ask("WebDAV 用户名");if(user==null)return;
  var pw=new PasswordBox{Padding=new(8),Margin=new(4)};var stack=new StackPanel{Margin=new(12)};
  var win=new Window{Content=stack,Title="WebDAV 应用密码",Owner=this,WindowStartupLocation=WindowStartupLocation.CenterOwner,Width=460,Height=212};
  stack.Children.Add(Text(uri.Host+"    ·    密码不会保存在程序设置中"));stack.Children.Add(pw);
  var ok=new Button{Content=upload?"确认上传并覆盖远程进度":"获取远程进度",IsDefault=true,Height=36,Margin=new(4)};
  ok.Click+=(_,_)=>win.DialogResult=true;stack.Children.Add(ok);pw.Focus();if(win.ShowDialog()!=true)return;
  using var http=new HttpClient(new HttpClientHandler{AllowAutoRedirect=false}){Timeout=TimeSpan.FromSeconds(20),MaxResponseContentBufferSize=5000000};
  http.DefaultRequestHeaders.Authorization=new("Basic",Convert.ToBase64String(Encoding.UTF8.GetBytes(user+":"+pw.Password)));pw.Clear();
  int ver=epoch;Note("正在连接 WebDAV…");
  using var response=upload?await http.PutAsync(uri,new StringContent(ProgressJson(Shelf()),Encoding.UTF8,"application/json")):await http.GetAsync(uri);
  response.EnsureSuccessStatusCode();Put("dav",uri.AbsoluteUri);
  if(ver!=epoch)return;
  if(upload){Note("已上传进度和书签");return;}
  if(!Confirm("用远程进度和书签覆盖本地匹配的图书？"))return;
  var text=await response.Content.ReadAsStringAsync();Note($"已更新 {ApplyProgress(text)} 本书");
 });
}
