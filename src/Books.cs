global using Microsoft.Data.Sqlite;
using System.IO.Compression;
using System.Xml.Linq;
using System.Net.Http.Headers;

record Chapter(string Name,string Url);
record ReadingSpot(string Url,int Paragraph,int Character,double Ratio);
class Book{
 public string Id=Guid.NewGuid().ToString("N"),Name="",Author="",Origin="",Url="",Intro="",Group="";
 public string Cover="",Tags="";
 public int Index;public double Offset;public ReadingSpot Anchor;
 public List<Chapter> Chapters=[];
 public Dictionary<int,string> Marks=new();
 public Dictionary<string,string> Vars=new();
 public override string ToString()=>Name+(Author==""?"":"   ·   "+Author);
}
static class Store{
 public static Stream Resource(string key)=>typeof(Store).Assembly.GetManifestResourceStream(key)??throw new InvalidDataException("缺少内置资源 "+key);
 public static string ResourceText(string key){using var reader=new StreamReader(Resource(key));return reader.ReadToEnd();}
 public static string Dir=Path.Combine(AppContext.BaseDirectory,"我的数据");
 public static SqliteConnection Db;
 public static void Init(){
  SQLitePCL.Batteries_V2.Init();Directory.CreateDirectory(Dir);
  Db=new SqliteConnection(new SqliteConnectionStringBuilder{DataSource=Path.Combine(Dir,"reader.db")}.ToString());Db.Open();
  Run("create table if not exists data(k text primary key,v text)");
 }
 public static SqliteCommand Cmd(string sql,string k="",string v=""){
  var c=Db.CreateCommand();c.CommandText=sql;c.Parameters.AddWithValue("$k",k);c.Parameters.AddWithValue("$v",v);return c;
 }
 public static void Run(string sql,string k="",string v=""){using var c=Cmd(sql,k,v);c.ExecuteNonQuery();}
 public static void Put(string k,object obj)=>Run("insert or replace into data values($k,$v)",k,Newtonsoft.Json.JsonConvert.SerializeObject(obj));
 public static T Get<T>(string k,T fallback=default){using var c=Cmd("select v from data where k=$k",k);return c.ExecuteScalar() is string s?Newtonsoft.Json.JsonConvert.DeserializeObject<T>(s):fallback;}
 public static void Save(Book b)=>Put("book:"+b.Id,b);
 public static List<Book> Shelf(){
  using var c=Cmd("select v from data where k like 'book:%' order by rowid desc");using var rd=c.ExecuteReader();List<Book> l=[];
  while(rd.Read())l.Add(Newtonsoft.Json.JsonConvert.DeserializeObject<Book>(rd.GetString(0)));return l;
 }
 public static string Cache(Book b,int i)=>"body:"+b.Id+":"+b.Chapters[i].Url;
 public static string Decode(byte[] bytes,string charset=null){
  var enc=charset?.Trim(' ','"','\'');
  if(string.IsNullOrEmpty(enc))enc=Regex.Match(Encoding.ASCII.GetString(bytes,0,Math.Min(bytes.Length,4096)),@"(?i)<meta[^>]*charset\s*=\s*[""']?([\w-]+)").Groups[1].Value;
  try{
   using var r=new StreamReader(new MemoryStream(bytes),string.IsNullOrEmpty(enc)?new UTF8Encoding(false,true):Encoding.GetEncoding(enc),true);return r.ReadToEnd();
  }catch(ArgumentException){return Encoding.GetEncoding("GB18030").GetString(bytes);}
 }
 public static List<(string,string)> Import(string path,string pattern=""){
  List<(string,string)> pieces=[];
  if(Path.GetExtension(path).ToLower()==".epub"){
   using var zip=ZipFile.OpenRead(path);
   string Read(string k){var entry=zip.GetEntry(k)??throw new Exception("找不到 EPUB 文件 "+k);if(entry.Length>32000000)throw new Exception("章节太大");using var reader=new StreamReader(entry.Open());return reader.ReadToEnd();}
   string opf=(string)XDocument.Parse(Read("META-INF/container.xml")).Descendants().First(t=>t.Name.LocalName=="rootfile").Attribute("full-path");
   var xml=XDocument.Parse(Read(opf));var map=xml.Descendants().Where(t=>t.Name.LocalName=="item").ToDictionary(t=>(string)t.Attribute("id"),t=>(string)t.Attribute("href"));
   foreach(var item in xml.Descendants().Where(t=>t.Name.LocalName=="itemref")){
    var uri=new Uri(new Uri("https://epub.invalid/"+opf),map[(string)item.Attribute("idref")]);
    var dom=Rules.Dom(Read(Uri.UnescapeDataString(uri.AbsolutePath[1..])));
    var body=Rules.Clean((dom.SelectSingleNode("//body")??dom).InnerHtml);
    if(body.Length>0)pieces.Add((dom.SelectSingleNode("//h1|//h2|//h3|//title")?.InnerText.Trim()??"第 "+(pieces.Count+1)+" 节",body));
   }
  }else{
   string txt=Decode(File.ReadAllBytes(path)).Replace("\r","");
   if(pattern=="")pattern=@"(?im)^[ \t　]*(?:第[〇零一二三四五六七八九十百千万两\d壹贰叁肆伍陆柒捌玖拾 ]{1,20}[章卷节回部篇集]|序章|楔子|尾声|后记|番外|chapter\s+\d+)[^\n]{0,65}$";
   var hits=Regex.Matches(txt,pattern,RegexOptions.Multiline).Cast<Match>().ToList();
   int start=0;string title=hits.Count==0?"正文":"前言";
   void Add(int end){
    while(start<end){int len=Math.Min(32000,end-start);
     if(start+len<end){var i=txt.LastIndexOf('\n',start+len-1,len);if(i>start+16000)len=i-start+1;}
     var body=txt.Substring(start,len).Trim();if(body.Length>0)pieces.Add((title,body));start+=len;title="续读 "+(pieces.Count+1);
    }
   }
   foreach(var m in hits){Add(m.Index);title=m.Value.Trim();start=m.Index;}
   Add(txt.Length);
  }
  if(pieces.Count==0)throw new Exception("没有提取到文字");return pieces;
 }
}
class Online(JObject src):Rules(src){
 public static Func<string,Task<string>> Browser;
 readonly SemaphoreSlim mutex=new(1);
 public async Task<T> Locked<T>(Func<Task<T>> call){
  await mutex.WaitAsync();try{return await call();}finally{mutex.Release();}
 }
 readonly HttpClient client=new(new HttpClientHandler{AutomaticDecompression=DecompressionMethods.All}){Timeout=TimeSpan.FromSeconds(14),MaxResponseContentBufferSize=12000000};
 public Func<string,Task<string>> Fixture;
 public string Url(string u){
  if(string.IsNullOrWhiteSpace(u))return "";
  var args=Regex.Split(u.Trim(),@",(?=\s*\{(?!\{))",RegexOptions.None);
  args[0]=args[0].Split('\n')[0];
  var uri=new Uri(new Uri(Base==""?(string)S["bookSourceUrl"]:Base),args[0].Trim());
  if(uri.Scheme!="https"&&uri.Scheme!="http")throw new Exception("仅支持 HTTP 和 HTTPS 地址");
  return uri.AbsoluteUri+(args.Length>1?","+string.Join(",",args.Skip(1)):"");
 }
 public (string,JObject,Encoding) Request(string template){
  string t=template.Trim();
  if(t.StartsWith("@js:",StringComparison.OrdinalIgnoreCase))t=Js(t[4..],Base);
  if(t.StartsWith("<js>"))t=Js(t[4..].Split("</js>")[0],Base)+t.Split("</js>").Last();
  var cs=Regex.Match(t,@"(?i)charset[""']?\s*:\s*[""']?([\w-]+)").Groups[1].Value;
  var enc=cs==""||cs=="escape"?Encoding.UTF8:Encoding.GetEncoding(cs);
  var escaped=string.Concat(enc.GetBytes(Key).Select(b=>char.IsAsciiLetterOrDigit((char)b)?((char)b).ToString():"%"+b.ToString("X2")));
  t=Regex.Replace(t,@"<([^<>]*,[^<>]*)>",m=>{var a=m.Groups[1].Value.Split(',');return a[Math.Min(Page-1,a.Length-1)];});
  t=Expand(t.Replace("{{key}}",escaped).Replace("{{page}}",Page.ToString()).Replace("searchKey",escaped,StringComparison.Ordinal).Replace("searchPage",Page.ToString()));
  var split=Regex.Match(t,@",\s*\{");
  var options=split.Success?JObject.Parse(t[(split.Index+1)..].Replace("\"id\"=\"search-form\"","\"id=search-form\"")):new JObject();
  return (Url(split.Success?t[..split.Index]:t),options,enc);
 }
 DateTime nextRequest;
 async Task Throttle(){
  var rate=((string)S["concurrentRate"]??"").Split('/');
  double delay=400;
  if(int.TryParse(rate.Last(),out int ms))delay=Math.Max(delay,ms/(rate.Length==2&&int.TryParse(rate[0],out var count)&&count>0?(double)count:1));
  var wait=nextRequest-DateTime.UtcNow;
  if(wait>TimeSpan.Zero)await Task.Delay(wait);
  nextRequest=DateTime.UtcNow.AddMilliseconds(Math.Min(60000,delay));
 }
 protected override string Ajax(string address){
  if(!EnableAjax||Base=="")throw new Exception("附加请求未开启，可在设置中允许同站脚本请求");
  var target=new Uri(new Uri(Base),address);
  if(target.GetLeftPart(UriPartial.Authority)!=new Uri(Base).GetLeftPart(UriPartial.Authority))throw new Exception("不支持脚本跨站请求");
  Throttle().GetAwaiter().GetResult();
  using var http=new HttpClient(new HttpClientHandler{AllowAutoRedirect=false,AutomaticDecompression=DecompressionMethods.All}){Timeout=TimeSpan.FromSeconds(6),MaxResponseContentBufferSize=4000000};
  using var res=http.GetAsync(target).GetAwaiter().GetResult();res.EnsureSuccessStatusCode();
  return Store.Decode(res.Content.ReadAsByteArrayAsync().GetAwaiter().GetResult(),res.Content.Headers.ContentType?.CharSet);
 }
 public static bool EnableAjax;
 public async Task<string> Fetch(string template,CancellationToken token=default,bool preferStatic=false){
  var (url,opt,enc)=Request(template);
  if(Fixture!=null){Base=url;return Raw=await Fixture(url);}
  if(!preferStatic&&((string)opt["webView"] is "true" or "True" or "1")){
   if(Browser==null||(string)opt["body"]!=null)throw new Exception("需要动态网页支持或表单登录");
   Base=url;return Raw=await Browser(url);
  }
  var post=string.Equals((string)opt["method"],"POST",StringComparison.OrdinalIgnoreCase);
  using var req=new HttpRequestMessage(post?HttpMethod.Post:HttpMethod.Get,url);
  var header=(string)S["header"]??"";
  if(header.StartsWith("@js:"))header=Js(header[4..],"");
  var headers=header.TrimStart().StartsWith('{')?JObject.Parse(Expand(header)):new JObject();
  if(opt["headers"] is JObject h)headers.Merge(h);
  if(post){
   var body=Str(opt["body"]);req.Content=new ByteArrayContent(enc.GetBytes(body));
   req.Content.Headers.ContentType=new MediaTypeHeaderValue(body.TrimStart().StartsWith('{')?"application/json":"application/x-www-form-urlencoded");
  }
  foreach(var p in headers.Properties()){
   if(p.Name.Equals("Content-Type",StringComparison.OrdinalIgnoreCase)&&post)req.Content.Headers.ContentType=MediaTypeHeaderValue.Parse((string)p.Value);
   else if(!p.Name.Equals("Host",StringComparison.OrdinalIgnoreCase))req.Headers.TryAddWithoutValidation(p.Name,(string)p.Value);
  }
  if(!req.Headers.UserAgent.Any())req.Headers.TryAddWithoutValidation("User-Agent","Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 Chrome/126.0.0.0 Safari/537.36");
  await Throttle();
  using var response=await client.SendAsync(req,token);response.EnsureSuccessStatusCode();
  Base=response.RequestMessage.RequestUri.AbsoluteUri;
  return Raw=Store.Decode(await response.Content.ReadAsByteArrayAsync(),response.Content.Headers.ContentType?.CharSet??(string)opt["charset"]);
 }
 public async Task<List<Book>> Search(string key,int page=1,string explore=null,CancellationToken token=default,bool aggregate=false){
  Base=(string)S["bookSourceUrl"];Key=key;Page=page;Vars=new();
  var t=explore??(string)S["searchUrl"];if(string.IsNullOrWhiteSpace(t))throw new Exception("未配置搜索地址");
  var html=await Fetch(t,token,aggregate);token.ThrowIfCancellationRequested();var r=S[explore==null?"ruleSearch":"ruleExplore"];
  if(string.IsNullOrWhiteSpace((string)r?["bookList"]))r=S["ruleSearch"];
  var list=List(html,(string)r["bookList"]);List<Book> books=[];
  var rowVars=new Dictionary<string,string>(Vars);
  Exception firstError=null;
  foreach(var item in list.Take(aggregate?60:200)){
   token.ThrowIfCancellationRequested();try{
   Vars=new(rowVars);
   var name=Field(item,(string)r["name"]);if(name=="")continue;
   var url=Url(Field(item,(string)r["bookUrl"]));if(url=="")url=Base;
   string Optional(string f){try{return Field(item,(string)r[f]);}catch{return "";}}
   string Simple(string f)=>aggregate&&Regex.IsMatch((string)r[f]??"","(?i)@js:|<js>|java[.]")?"":Optional(f);
   var cover=Simple("coverUrl");try{cover=Url(cover);}catch{cover="";}
   var intro=Clean(Simple("intro"));
   books.Add(new(){Name=name,Author=Optional("author"),Intro=intro[..Math.Min(500,intro.Length)],Tags=string.Join("  ",new[]{Simple("wordCount"),Simple("kind")}.Where(v=>v!="")).Replace('\n',' '),Cover=cover,Origin=(string)S["bookSourceUrl"],Url=url,Vars=new(Vars)});
   }catch(Exception ex){firstError??=ex;}

  }
  if(books.Count==0&&S["ruleBookInfo"]?["name"]!=null){
   var name=Field(html,(string)S["ruleBookInfo"]["name"]);
   string Detail(string f){try{return Field(html,(string)S["ruleBookInfo"][f]);}catch{return "";}}
   if(name!="")books.Add(new(){Name=name,Author=Detail("author"),Intro=Clean(Detail("intro")),Cover=Detail("coverUrl"),Tags=Detail("kind").Replace('\n',' '),Url=Base,Origin=(string)S["bookSourceUrl"]});
  }
  if(books.Count==0&&firstError!=null)throw firstError;
  return books.DistinctBy(b=>b.Url).ToList();
 }
 public async Task<List<Chapter>> Toc(Book b){
  Base=(string)S["bookSourceUrl"];Vars=new(b.Vars);Page=1;
  var html=await Fetch(b.Url,preferStatic:true);var info=S["ruleBookInfo"];
  if(b.Url.Contains("webView")&&Browser!=null&&string.IsNullOrWhiteSpace((string)info?["tocUrl"])&&List(html,(string)S["ruleToc"]?["chapterList"]).Count==0)html=await Fetch(b.Url);
  object scope=html;var init=(string)info?["init"];
  if(!string.IsNullOrWhiteSpace(init))try{scope=List(html,init).FirstOrDefault()??html;}catch{}
  var toc=Url(Field(scope,(string)info?["tocUrl"]));
  if(toc!=""&&toc!=Base)html=await Fetch(toc);
  var r=S["ruleToc"];string rule=(string)r["chapterList"]??"";var seen=new HashSet<string>();List<Chapter> chapters=[];
  while(seen.Add(Base)&&seen.Count<=50){
   foreach(var item in List(html,rule.TrimStart('-','+'))){
    string name=Field(item,(string)r["chapterName"]),url=Url(Field(item,(string)r["chapterUrl"]));
    if(name!=""&&url!="")chapters.Add(new(name,url));
   }
   var next=Field(html,(string)r["nextTocUrl"]).Split('\n').Where(v=>v.Trim()!=""&&!v.StartsWith("javascript:")).Select(Url).FirstOrDefault(u=>!seen.Contains(u));if(next==null)break;
   Page++;html=await Fetch(next);
  }
  if(rule.StartsWith('-'))chapters.Reverse();
  if(chapters.Count==0)throw new Exception("未解析到目录，请检查目录规则或更换书源");
  b.Vars=new(Vars);return chapters.DistinctBy(c=>c.Url).ToList();
 }
 public async Task<string> Read(Book b,int i){
  Vars=new(b.Vars);Page=1;string url=b.Chapters[i].Url;Base=url;
  var r=S["ruleContent"];var seen=new HashSet<string>();List<string> chunks=[];
  while(url!=""&&seen.Add(url)&&seen.Count<=20){
   var html=await Fetch(url);
   var rule=(string)r["content"]??"";
   var body=Clean(Field(html,rule));
   if(body==""&&rule.EndsWith("@p@text"))body=Clean(Field(html,rule[..^7]+"@html"));
   if(body=="")throw new Exception("正文为空，请检查规则或换源");
   chunks.Add(body);var next=Field(html,(string)r["nextContentUrl"]);
   if(next==""||next.StartsWith("javascript:",StringComparison.OrdinalIgnoreCase)||next.StartsWith("#"))break;
   url=Url(next);Page++;
   if(b.Chapters.Any(ch=>ch.Url==url)||url==b.Url.Split(',')[0]||url==new Uri(new Uri(Base),".").AbsoluteUri)break;
  }
  return Replace(string.Join("\n",chunks),(string)r["replaceRegex"]??"");
 }
}
