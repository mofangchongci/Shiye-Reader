global using System.IO;
global using System.Text;
global using System.Text.RegularExpressions;
global using System.Net;
global using System.Net.Http;
global using Newtonsoft.Json.Linq;
global using HtmlAgilityPack;
using Fizzler.Systems.HtmlAgilityPack;
using Jint;
using Newtonsoft.Json;

class Rules(JObject source)
{
 public JObject S=source;
 public string Base="",Key="",Raw="";
 public int Page=1;
 public Dictionary<string,string> Vars=new();
 public static string Clean(string html){
  html=Regex.Replace(html,@"(?is)<(script|style|noscript)\b.*?</\1>","");
  html=Regex.Replace(html,@"(?i)</?(br|p|div|li|h[1-6]|tr|section|hr)\b[^>]*>","\n");
  return string.Join("\n",WebUtility.HtmlDecode(Regex.Replace(html,@"<[^>]+>","")).Split('\n').Select(x=>x.Trim()).Where(x=>x.Length>0));
 }
 public static HtmlNode Dom(string html){
  var doc=new HtmlDocument{OptionFixNestedTags=true};doc.LoadHtml(html);return doc.DocumentNode;
 }
 public static string Str(object n)=>n switch{HtmlNode h=>h.OuterHtml,JToken j when j is not JValue=>j.ToString(Formatting.None),_=>n?.ToString()??""};
 public static string Attr(HtmlNode h,string a)=>WebUtility.HtmlDecode(h.GetAttributeValue(a,""));
 static List<HtmlNode> Select(HtmlNode root,string sel){
  if(sel is "" or "self")return [root];
  var m=Regex.Match(sel,@"(?:(?<op>[.!])(?<idx>-?\d+(?::-?\d+)*)|\[(?<slice>!?-?\d*(?::[-\d]*){0,2}(?:,-?\d+)*)\])$");
  if(m.Success)sel=sel[..m.Index].TrimEnd('.');
  IEnumerable<HtmlNode> nodes;
  if(sel.StartsWith("text."))nodes=root.DescendantsAndSelf().Where(h=>h.ChildNodes.Any(c=>c is HtmlTextNode&&c.InnerText.Contains(sel[5..])));
  else if(sel=="children"||sel=="")nodes=root.ChildNodes.Where(h=>h.NodeType==HtmlNodeType.Element);
  else{
   if(sel.StartsWith("class."))sel="."+Regex.Replace(sel[6..].Trim(),@"\s+",".");
   sel=Regex.Replace(sel,@"^id\.","#");sel=Regex.Replace(sel,@"^tag\.","");
   sel=Regex.Replace(sel,@"^([.#][\w-]+)\.(\w+)$","$1.$2");
   var contains=Regex.Match(sel,@":contains(?:Own)?\(([^)]*)\)");
   if(contains.Success)sel=sel.Replace(contains.Value,"");
   if(sel=="tbody"&&!root.Descendants("tbody").Any())nodes=root.DescendantsAndSelf("table");
   else{
    if(!root.Descendants("tbody").Any())sel=Regex.Replace(sel,@"\btbody\s+>?\s*","");
    var nth=Regex.Match(sel,@":nth-(child|of-type)\((n\+)?(\d+)\)");
    if(nth.Success){
     var pre=sel[..nth.Index];var tail=sel[(nth.Index+nth.Length)..].TrimStart(' ','>');
     int n=int.Parse(nth.Groups[3].Value);
     var filtered=root.QuerySelectorAll(pre.Length>0?pre:"*").Where(h=>{
      var pos=h.ParentNode.ChildNodes.Where(x=>x.NodeType==HtmlNodeType.Element&&(nth.Groups[1].Value=="child"||x.Name==h.Name)).TakeWhile(x=>x!=h).Count()+1;
      return nth.Groups[2].Success?pos>=n:pos==n;
     });
     return (tail==""?filtered:filtered.SelectMany(h=>Select(h,tail))).ToList();
    }
    nodes=root.QuerySelectorAll(sel.Length==0?"*":sel);
    if(root.Name==sel)nodes=nodes.Prepend(root);
   }
   if(contains.Success)nodes=nodes.Where(h=>h.InnerText.Contains(contains.Groups[1].Value));
  }
  var a=nodes.ToList();if(!m.Success||a.Count==0)return a;
  int N(int v)=>v<0?a.Count+v:v;
  var spec=m.Groups["slice"].Value.TrimStart('!');
  var ids=new List<int>();
  if(spec.Contains(':')){
   var p=spec.Split(':');int start=p[0]==""?0:N(int.Parse(p[0])),end=p[1]==""?a.Count-1:N(int.Parse(p[1]));
   var step=p.Length>2&&int.TryParse(p[2],out var st)?Math.Max(1,Math.Abs(st)):1;
   start=Math.Clamp(start,0,a.Count-1);end=Math.Clamp(end,0,a.Count-1);
   for(long i=start;i>=0&&i<a.Count&&(start<=end?i<=end:i>=end);i+=start<=end?step:-step)ids.Add((int)i);
  }else ids=(spec==""?m.Groups["idx"].Value:spec).Split(':',',').Where(s=>s!="").Select(s=>N(int.Parse(s))).ToList();
  return m.Value.Contains('!')?a.Where((_,i)=>!ids.Contains(i)).ToList():ids.Where(i=>i>=0&&i<a.Count).Select(i=>a[i]).ToList();
 }
 public string PutVars(object input,string rule){
  return Regex.Replace(rule??"",@"(?is)@put:(\{.*?\})",m=>{
   foreach(var p in JObject.Parse(m.Groups[1].Value).Properties()){
    try{Vars[p.Name]=Field(input,(string)p.Value);}catch{Vars[p.Name]="";}
   }return "";
  });
 }
 public List<object> List(object input,string rule,bool field=false){
  rule=PutVars(input,rule).Trim();if(rule=="")return [];
  if(!field&&(rule.StartsWith('-')||rule.StartsWith('+'))){
   var matches=List(input,rule[1..]);if(rule[0]=='-')matches.Reverse();return matches;
  }
  if(!field&&rule.Contains("##")){
   var p=rule.Split("##")[0];return List(input,p).Select(x=>(object)Replace(Str(x),rule)).ToList();
  }
  if(rule.StartsWith("@js:",StringComparison.OrdinalIgnoreCase))return ListJs(input,rule[4..]);
  foreach(var op in new[]{"||","&&","%%"})if(rule.Contains(op)){
   var parts=rule.Split(op);var lists=new List<List<object>>();
   foreach(var part in parts){var l=List(input,part,field);if(op=="||"&&l.Any(i=>Str(i)!=""))return l;lists.Add(l);}
   if(op=="%%")return Enumerable.Range(0,lists.Max(l=>l.Count)).SelectMany(i=>lists.Where(l=>i<l.Count).Select(l=>l[i])).ToList();
   return lists.SelectMany(l=>l).ToList();
  }
  rule=Regex.Replace(rule,@"(?i)^(@xpath:|@json:|@css:|@@)","");
  if(rule.StartsWith(':'))return Regex.Matches(Str(input),rule[1..],RegexOptions.Singleline).Cast<object>().ToList();
  if(input is Match hit)return [hit.Result(rule)];
  if(rule.StartsWith('$')||input is JToken&&!rule.StartsWith('/')||rule.Contains("[*]")||input is string raw&&raw.TrimStart().StartsWith('{')&&Regex.IsMatch(rule,@"^[\w.]+$")){
   var json=input as JToken??JToken.Parse(Str(input));
   return json.SelectTokens(rule).SelectMany(t=>t is JArray arr?arr.ToArray():new[]{t}).Cast<object>().ToList();
  }
  var node=input as HtmlNode??Dom(Str(input));
  if(rule.StartsWith('/')||rule.StartsWith("./")){
   var path=rule.StartsWith("//")?"."+rule:rule;
   if(path.EndsWith("/html()"))return node.SelectNodes(path[..^7])?.Select(h=>(object)h.InnerHtml).ToList()??[];
   var attr=Regex.Match(path,@"/@([\w:-]+)$");if(attr.Success)path=path[..attr.Index];
   return node.SelectNodes(path)?.Select(h=>attr.Success?(object)Attr(h,attr.Groups[1].Value):field?(object)WebUtility.HtmlDecode(h.InnerText):h).ToList()??[];
  }
  var parts2=rule.Split('@',StringSplitOptions.RemoveEmptyEntries);
  var set=new List<HtmlNode>{node};
  foreach(var selector in parts2.Take(parts2.Length-(field?1:0)))set=set.SelectMany(h=>Select(h,selector.Trim())).ToList();
  if(!field)return set.Cast<object>().ToList();
  string key=parts2.LastOrDefault()??"text";
  return set.Select(h=>(object)(key switch{
   "text"=>WebUtility.HtmlDecode(h.InnerText).Trim(),
   "html"=>h.InnerHtml,"all"=>h.OuterHtml,
   "ownText"=>WebUtility.HtmlDecode(string.Concat(h.ChildNodes.OfType<HtmlTextNode>().Select(t=>t.Text))).Trim(),
   "textNodes"=>WebUtility.HtmlDecode(string.Join("\n",h.ChildNodes.OfType<HtmlTextNode>().Select(t=>t.Text.Trim()).Where(t=>t!=""))),
   _=>Attr(h,key)
  })).Where(x=>Str(x)!="").ToList();
 }
 List<object> ListJs(object input,string code){
  string value=Js(code,Str(input));
  if(value.TrimStart().StartsWith('['))return JArray.Parse(value).Cast<object>().ToList();
  return [value];
 }
 protected virtual string Ajax(string url)=>throw new Exception("离线调试不发出请求");
 int depth;
 public string Js(string code,string value){
  if(++depth>5){depth--;throw new Exception("规则嵌套过深");}
  try{
   var e=new Engine(o=>o.TimeoutInterval(TimeSpan.FromSeconds(1)).MaxStatements(30000).LimitRecursion(60).LimitMemory(16000000));
   e.SetValue("result",value).SetValue("baseUrl",Base).SetValue("key",Key).SetValue("page",Page)
    .SetValue("sourceKey",(string)S["bookSourceUrl"]??"")
    .SetValue("_get",new Func<string,string>(k=>Vars.GetValueOrDefault(k,"")))
    .SetValue("_put",new Func<string,string,string>((k,v)=>Vars[k]=v))
    .SetValue("_ajax",new Func<string,string>(Ajax))
    .SetValue("_md5",new Func<string,string>(s=>Convert.ToHexString(System.Security.Cryptography.MD5.HashData(Encoding.UTF8.GetBytes(s))).ToLowerInvariant()))
    .SetValue("_str",new Func<string,string>(s=>Field(Raw,s)));
   e.Execute("const source={getKey:()=>sourceKey}, java={log:x=>x,get:_get,put:_put,getString:_str,getStringList:s=>_str(s).split('\\n'),encodeURI:encodeURIComponent,md5Encode:_md5,ajax:_ajax};");
   var res=e.Evaluate(code);
   if(res.IsObject())return e.SetValue("_out",res).Evaluate("JSON.stringify(_out)").ToString();
   return res.IsNull()||res.IsUndefined()?"":res.ToString();
  }finally{depth--;}
 }
 public string Expand(string s,string value="")=>Regex.Replace(Regex.Replace(s,@"(?i)@get:\{([^}]+)\}",m=>Vars.GetValueOrDefault(m.Groups[1].Value,"")),@"\{\{(.*?)\}\}",m=>{
  var c=m.Groups[1].Value.Trim();return c.StartsWith('@')||c.StartsWith("$.")||c.StartsWith("//")?Field(value,c):Js(c,value);});
 public static string Replace(string s,string rule){
  var p=rule.Split("##");if(p.Length<2||p[1]=="")return s;
  Regex rx;
  try{rx=new Regex(p[1]);}catch(RegexParseException) when(p[1].Contains("|***")){rx=new Regex(p[1].Replace("|***",@"|\*\*\*"));}
  var sub=p.Length>2?p[2]:"";
  return p.Length>3?rx.Match(s) is {Success:true} hit?hit.Result(sub):"":rx.Replace(s,sub);
 }
 public string Field(object input,string rule){
  rule=PutVars(input,rule);if(string.IsNullOrWhiteSpace(rule))return "";
  var j=Regex.Match(rule,@"(?i)@js:|<js>");
  if(j.Success){
   var v=j.Index==0?Str(input):Field(input,rule[..j.Index]);
   var tail=rule[(j.Index+j.Length)..].Split("</js>",2);
   var r=Js(tail[0],v);return tail.Length==1||tail[1]==""?r:Field(r,tail[1]);
  }
  var main=rule.Split("##")[0].Trim();
  string val=main==""?Str(input):main.Contains("{{")||main.Contains("@get:")?Expand(main,Str(input)):
   main.StartsWith("http")?main:string.Join("\n",List(input,main,true).Select(Str));
  return Replace(val,rule).Trim();
 }
}
