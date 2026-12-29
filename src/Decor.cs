using static Store;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
namespace Reader;
public partial class Main{
 int strength,tracking,stock;
 Border texture,veil;
 record Preset(int Theme,int Stock,double Density,double Blur,double Light,string Fit,string Ink,string Outer);
 string outer;
 Preset CaptureDecor()=>new(theme,stock,density,softness,light,fit,textColor,outer);
 void RestoreDecor(Preset value){
  (theme,stock,density,softness,light,fit,textColor,outer)=(value.Theme,value.Stock,value.Density,value.Blur,value.Light,value.Fit,value.Ink,value.Outer);
  Put("fit",fit);Put("density",density);Put("softness",softness);Put("light",light);Put("outer",outer);CommitDecor();
 }
 void ThemeSlots(StackPanel p){
  p.Children.Add(HeadingOf("我的搭配"));
  foreach(string name in new[]{"白天","夜间","自定义"}){
   var slot="preset-"+name;var row=new DockPanel();p.Children.Add(row);
   var save=Btn("保存当前",()=>{Put(slot,CaptureDecor());Toast("已保存到"+name+"搭配");});
   DockPanel.SetDock(save,Dock.Right);row.Children.Add(save);
   var load=Btn(name,()=>{
    var preset=Get<Preset>(slot);
    if(preset!=null){RestoreDecor(preset);return;}
    if(name=="自定义"){Toast("请先保存当前搭配");return;}
    RestoreDecor(new(name=="夜间"?3:0,0,.58,0,0,"铺满","",""));
   });row.Children.Add(load);
  }
  p.Children.Add(Btn("外围颜色",()=>{
   if(Ask("外围颜色 #RRGGBB，留空与纸张一致",outer) is not string color)return;
   if(color!=""&&!Regex.IsMatch(color,@"^#[a-fA-F0-9]{6}$")){Toast("请输入 #RRGGBB 格式");return;}
   outer=color;Put("outer",color);Decorate();
  }));
 }
 void FitPaper(){
  if(texture==null)return;
  paper.Background=outer==""?sheet:ColorOf(outer);
  double width=outer==""||mode==5?double.PositiveInfinity:column+72;
  texture.MaxWidth=veil.MaxWidth=width;
  if(outer!=""&&stock==0){texture.Background=sheet;texture.Opacity=1;}
 }
 DispatcherTimer previewTimer;
 string priorFont;
 int? priorStock;
 double density,softness,light;
 string fit,textColor;
 readonly Dictionary<int,ImageSource> papers=new();
 readonly string[] papersNames={"素面","云纤纸","亚麻布","暖砂纸","青格笺"};
 string DisplayText(string t){
  string prefix=indent==2&&t.Length>2?"　　":"";
  return prefix+(tracking==0?t:Regex.Replace(t,@"(?<=[\u3400-\u9fff])(?=[\u3400-\u9fff])",tracking==1?"\u200A":"\u2009"));
 }
 static string Plain(string text)=>text.Replace("\u200A","").Replace("\u2009","");
 void InitDecor(){
  strength=Math.Clamp(Get("strength",0),0,2);tracking=Math.Clamp(Get("tracking",0),0,2);
  outer=Get("outer","");stock=Get("bg",0);density=Get("density",.58);softness=Get("softness",0.0);light=Get("light",0.0);fit=Get("fit","铺满");
  textColor=Get("customInk","");if(textColor!="")ink=ColorOf(textColor);
  veil=new Border{IsHitTestVisible=false};texture=new Border{IsHitTestVisible=false};
  paper.Children.Insert(0,veil);paper.Children.Insert(0,texture);paper.ClipToBounds=true;
  previewTimer=new(){Interval=TimeSpan.FromMilliseconds(160)};
 }
 void CancelPreview(){
  previewTimer?.Stop();
  if(priorFont!=null){font=priorFont;priorFont=null;if(reading&&scroll!=null)Reflow();}
  if(priorStock!=null){stock=priorStock.Value;priorStock=null;if(reading&&paper!=null)Decorate();}
 }
 ImageSource Material(int id){
  if(papers.TryGetValue(id,out var result))return result;
  if(id<=-1&&id>=-4){
   const int w=320;byte[] rgb=new byte[w*w*4];var rng=new Random(33+id);
   var tone=(Color)ColorConverter.ConvertFromString(new[]{"#E7DEC8","#D6C8B2","#E8C99C","#D9E9DD"}[-id-1]);
   var fibers=new int[w*w];
   for(int n=0;n<1300;n++){
    int x=rng.Next(w),y=rng.Next(w),delta=rng.Next(-26,22),steps=rng.Next(3,31);double k=rng.NextDouble()-.5;
    for(int i=0;i<steps;i++)fibers[((y+(int)(k*i)+w)%w)*w+(x+i)%w]+=delta;
   }
   for(int y=0;y<w;y++)for(int x=0;x<w;x++){
    int index=y*w+x;var v=id switch{
     -1=>rng.Next(-10,11)+fibers[index],
     -2=>rng.Next(-12,12)+((x%4==0||y%4==0)?-24:9)+(x%2==y%2?10:0),
     -3=>rng.Next(-25,25)+fibers[index]/2,
     _=>rng.Next(-7,8)+(x%32==0||y%32==0?-28:0)};
    int i=index*4;rgb[i]=(byte)Math.Clamp(tone.B+v,0,255);rgb[i+1]=(byte)Math.Clamp(tone.G+v,0,255);rgb[i+2]=(byte)Math.Clamp(tone.R+v,0,255);rgb[i+3]=255;
   }
   result=BitmapSource.Create(w,w,96,96,PixelFormats.Bgra32,null,rgb,w*4);
  }else{
   string path=Path.Combine(Dir,"paper-"+(-id)+".img");
   if(id<0&&!File.Exists(path))return null;
   try{using var f=id>0?Resource("Shiye.Background."+id):File.OpenRead(path);var bmp=new BitmapImage();bmp.BeginInit();bmp.StreamSource=f;bmp.CacheOption=BitmapCacheOption.OnLoad;bmp.DecodePixelWidth=1800;bmp.EndInit();result=bmp;}catch{return null;}
  }
  result.Freeze();papers[id]=result;return result;
 }
 Brush Wallpaper(int id){
  if(id==0||Material(id) is not ImageSource src)return Brushes.Transparent;
  var b=new ImageBrush(src){Stretch=Stretch.UniformToFill};
  if(id is >=-4 and <0||fit=="平铺"){
   b.Stretch=Stretch.Fill;b.TileMode=TileMode.Tile;b.ViewportUnits=BrushMappingMode.Absolute;b.Viewport=new Rect(0,0,320,320*src.Height/src.Width);
  }else if(fit=="居中")b.Stretch=Stretch.Uniform;
  return b;
 }
 void Decorate(){
  if(texture==null)return;
  texture.Background=Wallpaper(stock);texture.Opacity=theme==3?density*.15:density;
  texture.Effect=softness>0?new System.Windows.Media.Effects.BlurEffect{Radius=softness}:null;
  veil.Background=light>0?Brushes.White:Brushes.Black;veil.Opacity=Math.Abs(light);FitPaper();
 }
 void ShowSettings(int tab){
  var d=Drawer("阅读设置",false);var tabs=new UniformGridEx();DockPanel.SetDock(tabs,Dock.Top);d.Children.Add(tabs);
  var main=new StackPanel();d.Children.Add(new ScrollViewer{Content=main,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled});
  string[] labels={"排版","字体","翻页","主题"};
  void Choose(int index){
   CancelPreview();main.Children.Clear();tabs.Children.Clear();
   for(int k=0;k<4;k++){int j=k;var button=Btn(labels[j],()=>Choose(j),index==j);button.Padding=new(5,9,5,9);tabs.Children.Add(button);}
   if(index==0)Typeset(main);if(index==1)FontPanel(main);if(index==2)PagePanel(main);if(index==3)ThemePanel(main);
  }
  Choose(tab);
 }
 class UniformGridEx:System.Windows.Controls.Primitives.UniformGrid{public UniformGridEx(){Columns=4;Margin=new(0,0,0,8);}}
 TextBlock HeadingOf(string s){
  var t=LabelOf(s,13,muted);t.Margin=new(4,14,0,9);return t;
 }
 void PagePanel(StackPanel p){
  p.Children.Add(HeadingOf("滚轮、方向键或拖动空白区域翻页"));
  for(int i=0;i<modes.Length;i++){
   int j=i;var b=Btn((mode==j?"✓   ":"")+modes[j],()=>{SwitchMode(j);p.Children.Clear();PagePanel(p);},j==mode);
   b.Height=42;p.Children.Add(b);
  }
  var note=LabelOf("双栏按左右两页显示。自动滚动会切回连续模式。点击底部页码可跳转。",13,muted);note.TextWrapping=TextWrapping.Wrap;note.Margin=new(6,16,6,8);p.Children.Add(note);
 }
 void PreviewAfter(Action run){
  previewTimer?.Stop();previewTimer=new(){Interval=TimeSpan.FromMilliseconds(155)};
  previewTimer.Tick+=(_,_)=>{previewTimer.Stop();if(reading&&drawer!=null)run();};previewTimer.Start();
 }
 void FontPanel(StackPanel p){
  var directory=Path.Combine(Dir,"字体");var installed=Fonts.SystemFontFamilies.ToList();
  if(Directory.Exists(directory))installed.InsertRange(0,Fonts.GetFontFamilies(directory).ToList());
  var fav=Get("fav-font",new List<string>());
  var search=Input("按名称筛选字体",168);var head=new StackPanel{Orientation=Orientation.Horizontal};head.Children.Add(search);
  head.Children.Add(Btn("导入字体",()=>{
   var dialog=new OpenFileDialog{Filter="字体文件|*.ttf;*.otf"};if(dialog.ShowDialog()!=true)return;
   Directory.CreateDirectory(directory);
   var path=Path.Combine(directory,Guid.NewGuid().ToString("N")+Path.GetExtension(dialog.FileName));File.Copy(dialog.FileName,path);
   var imported=Fonts.GetFontFamilies(directory).FirstOrDefault(x=>x.Source.Contains(Path.GetFileName(path),StringComparison.OrdinalIgnoreCase));
   if(imported!=null){font=imported.Source;Put("font",font);Reflow();}
   ShowSettings(1);
  }));p.Children.Add(head);p.Children.Add(HeadingOf("悬停预览 · 点击应用 · 星标置顶"));
  var entries=new StackPanel();p.Children.Add(entries);
  void ListFonts(){
   entries.Children.Clear();
   var fonts=installed.Where(f=>f.Source.Contains(search.Text,StringComparison.OrdinalIgnoreCase)||f.FamilyNames.Values.Any(n=>n.Contains(search.Text,StringComparison.OrdinalIgnoreCase)))
   .OrderByDescending(f=>fav.Contains(f.Source)).ThenByDescending(f=>f.Source==font).ThenByDescending(f=>f.FamilyNames.Values.Any(s=>Regex.IsMatch(s,@"[\u4e00-\u9fff]"))).ThenBy(f=>f.Source);
   foreach(var f in fonts){
    var row=new DockPanel();entries.Children.Add(row);
    var star=ActionButton(fav.Contains(f.Source)?"★":"☆",()=>{if(!fav.Remove(f.Source))fav.Add(f.Source);Put("fav-font",fav);CancelPreview();ListFonts();});DockPanel.SetDock(star,Dock.Right);row.Children.Add(star);
    var sample=new StackPanel{Margin=new(5,8,0,8)};
    string name=f.FamilyNames.Values.FirstOrDefault(s=>Regex.IsMatch(s,@"[\u4e00-\u9fff]"))??f.Source;
    sample.Children.Add(LabelOf(name,12,muted));
    var line=LabelOf("山高水远，来日方长。",19,ink);line.FontFamily=f;line.Margin=new(0,5,0,0);sample.Children.Add(line);
    var btn=Btn("",()=>{previewTimer.Stop();priorFont=null;font=f.Source;Put("font",font);Reflow();Toast("已应用 "+name);});
    btn.Background=f.Source==font?ColorOf("#20599C89"):Brushes.Transparent;btn.Content=sample;btn.Padding=new(2);row.Children.Add(btn);
    btn.MouseEnter+=(_,_)=>PreviewAfter(()=>{priorFont??=font;font=f.Source;Reflow();});
    btn.MouseLeave+=(_,_)=>CancelPreview();
   }
  }
  search.TextChanged+=(_,_)=>ListFonts();ListFonts();
 }
 void ThemePanel(StackPanel p){
  p.Children.Add(HeadingOf("基础配色"));var palette=new System.Windows.Controls.Primitives.UniformGrid{Columns=5};p.Children.Add(palette);
  for(int i=0;i<colors.Length;i++){
   int id=i;var b=Btn(theme==id?"✓":"",()=>{theme=id;stock=0;textColor="";CommitDecor();});
   b.ToolTip=new[]{"晨雾","暖杏","青竹","夜读","纯白"}[i];b.Height=38;b.Background=ColorOf(colors[i][0]);b.Foreground=ColorOf(colors[i][1]);palette.Children.Add(b);
  }
  var favorites=Get("favorite-paper",new List<int>());
  var recent=Get("recent-paper",new List<int>());
  var picks=new WrapPanel();p.Children.Add(picks);
  picks.Children.Add(Btn("导入图片",()=>{
   var d=new OpenFileDialog{Filter="图片|*.jpg;*.jpeg;*.png;*.bmp;*.webp"};if(d.ShowDialog()!=true)return;
   int id=-100;while(File.Exists(Path.Combine(Dir,"paper-"+(-id)+".img")))id--;
   File.Copy(d.FileName,Path.Combine(Dir,"paper-"+(-id)+".img"));
   if(Material(id)==null){Toast("无法读取这张图片");return;}
   stock=id;CommitDecor();
  }));
  picks.Children.Add(Btn("文字颜色",()=>{if(Ask("输入十六进制颜色，留空恢复默认",textColor) is string c){
   if(c!=""&&!Regex.IsMatch(c,@"^#[a-fA-F0-9]{6}$")){Toast("请输入 #RRGGBB 格式");return;}textColor=c;CommitDecor();}}));
  void SliderRow(string title,double lo,double hi,double value,string key,Action<double> action){
   var row=new DockPanel{Margin=new(6,8,6,6)};row.Children.Add(LabelOf(title,13,muted));
   var slider=new Slider{Margin=new(14,0,0,0),Minimum=lo,Maximum=hi,Value=value};row.Children.Add(slider);p.Children.Add(row);
   slider.ValueChanged+=(_,_)=>{action(slider.Value);Put(key,slider.Value);Decorate();};
  }
  SliderRow("浓度",0,1,density,"density",n=>density=n);
  SliderRow("明暗",-.36,.5,light,"light",n=>light=n);
  SliderRow("柔化",0,22,softness,"softness",n=>softness=n);
  var fits=new WrapPanel();p.Children.Add(fits);
  foreach(string f in new[]{"铺满","平铺","居中"})fits.Children.Add(Btn(f,()=>{fit=f;Put("fit",fit);Decorate();},fit==f));
  p.Children.Add(HeadingOf("纸张材质  ·  右键收藏"));
  var swatches=new System.Windows.Controls.Primitives.UniformGrid{Columns=2};p.Children.Add(swatches);
  var ids=Enumerable.Range(-4,5).Reverse().Concat(Directory.GetFiles(Dir,"paper-*.img").Select(file=>int.Parse(Path.GetFileNameWithoutExtension(file)[5..]))).Concat(Enumerable.Range(1,14)).OrderByDescending(i=>favorites.Contains(i)).ThenByDescending(i=>recent.Contains(i)).ToList();
  foreach(int id in ids){
   var panel=new Grid{Background=theme==3?ColorOf(colors[0][0]):sheet,Height=84,Width=126};
   panel.Children.Add(new Border{Background=Wallpaper(id),Opacity=.8});
   var text=LabelOf((favorites.Contains(id)?"★ ":"")+(id<=0&&id>=-4?papersNames[-id]:id>0?"原版 "+id:"自选 "+(-id-99)),14,ColorOf("#243C34"));
   text.HorizontalAlignment=HorizontalAlignment.Center;text.Background=ColorOf("#C9FFFFFF");text.Padding=new(6,3,6,3);panel.Children.Add(text);
   var b=Btn("",()=>{previewTimer.Stop();priorStock=null;stock=id;recent.Remove(id);recent.Insert(0,id);Put("recent-paper",recent.Take(5).ToList());CommitDecor();});
   b.Content=panel;b.Padding=new(3);b.Background=stock==id?tint:Brushes.Transparent;swatches.Children.Add(b);
   b.MouseEnter+=(_,_)=>PreviewAfter(()=>{priorStock??=stock;stock=id;Decorate();});
   b.MouseLeave+=(_,_)=>CancelPreview();
   b.MouseRightButtonUp+=(_,e)=>{if(!favorites.Remove(id))favorites.Add(id);Put("favorite-paper",favorites);e.Handled=true;ShowSettings(3);};
  }
  ThemeSlots(p);
 }
 void CommitDecor(){
  Put("theme",theme);Put("bg",stock);Put("customInk",textColor);Palette();if(textColor!="")ink=ColorOf(textColor);
  BuildBars();Reflow();ShowSettings(3);
 }
}
