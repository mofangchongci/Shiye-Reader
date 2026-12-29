using static Store;
using System.Windows.Media.Animation;
namespace Reader;
public partial class Main{
 void NavIcon(Button b,string text){
  var glyph=text switch{"我的书架"=>"\uE8F1","全网搜书"=>"\uE721","书源管理"=>"\uE8CE","订阅阅读"=>"\uE728","导入图书"=>"\uE898",_=>"\uE713"};
  var row=new StackPanel{Orientation=Orientation.Horizontal};
  row.Children.Add(new TextBlock{Text=glyph,FontFamily=new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets"),VerticalAlignment=VerticalAlignment.Center,FontSize=16,Margin=new(0,0,10,0)});
  row.Children.Add(new TextBlock{Text=text});b.Content=row;
 }
 Grid Jacket(Book b,int width){
  var palette=new[]{"#376460","#8C5543","#435875","#69546C","#596B46","#92693A"};
  var col=(Color)ColorConverter.ConvertFromString(palette[b.Name.Sum(c=>(int)c)%palette.Length]);
  var card=new Grid{Width=width,Height=width*1.42,ClipToBounds=true};
  card.Background=new LinearGradientBrush(Color.FromRgb((byte)(col.R+36),(byte)(col.G+34),(byte)(col.B+30)),col,75);
  var canvas=new Canvas{Width=150,Height=213};
  void Draw(string points,string color){
   canvas.Children.Add(new System.Windows.Shapes.Path{Data=Geometry.Parse(points),Fill=ColorOf(color)});
  }
  canvas.Children.Add(new System.Windows.Shapes.Ellipse{Width=38,Height=38,Fill=ColorOf("#FFF1CD"),Opacity=.72,Margin=new(89,105,0,0)});
  Draw("M0 144 L32 130 57 141 82 119 124 149 150 130 150 213 0 213Z","#36F4F0D9");
  Draw("M0 160 L39 147 69 160 105 133 150 157 150 213 0 213Z","#4033423C");
  Draw("M0 170 Q38 144 78 174 L150 151 150 213 0 213Z","#390D2425");
  Draw("M0 192 Q64 166 108 181 L150 169 150 213 0 213Z","#390C2224");
  Draw("M17 19 H39 V21 H17Z","#EAD49A");
  var title=new TextBlock{Text=b.Name,FontFamily=new FontFamily("SimSun"),FontWeight=FontWeights.Bold,FontSize=b.Name.Length<=10?21:16,Foreground=Brushes.White,Width=119,MaxHeight=80,TextWrapping=TextWrapping.Wrap,TextTrimming=TextTrimming.CharacterEllipsis,Margin=new(17,34,0,0)};canvas.Children.Add(title);
  var author=LabelOf(string.IsNullOrWhiteSpace(b.Author)?"拾 页  ·  藏 书":b.Author,11,Brushes.White);author.Width=115;author.Margin=new(18,183,0,0);canvas.Children.Add(author);
  card.Children.Add(new Viewbox{Child=canvas});
  if(!string.IsNullOrWhiteSpace(b.Cover)){var image=new Image{Stretch=Stretch.UniformToFill};card.Children.Add(image);_=Cover(image,b.Cover,cancel.Token);}
  card.Children.Add(new Border{Width=7,HorizontalAlignment=HorizontalAlignment.Left,Background=new LinearGradientBrush(Color.FromArgb(100,0,0,0),Color.FromArgb(30,255,255,255),0)});
  card.Effect=new System.Windows.Media.Effects.DropShadowEffect{ShadowDepth=3,Opacity=.15,BlurRadius=9,Direction=285};return card;
 }
 void Home(){
  Screen("我的书架",0);var books=Shelf();Heading.Text="我的书架";
  var q=Input("输入书名、作者或分组",206);var search=new Grid();search.Children.Add(q);
  var hint=LabelOf("搜索书架",13,ColorOf("#7C9189"));hint.Margin=new(16,0,0,0);hint.IsHitTestVisible=false;search.Children.Add(hint);Tools.Children.Add(search);
  Add("＋  导入图书",ImportBooks,true);
  Add("分组",()=>{var b=Selected();if(Ask("分组名称",b.Group) is string g){b.Group=g;Save(b);Home();}});
  Add("导出 TXT",()=>Export(Selected()));Add("移出书架",()=>{var b=Selected();if(Confirm("移除《"+b.Name+"》及其缓存？原始文件会保留。")){Run("delete from data where k=$k or k like $v","book:"+b.Id,"body:"+b.Id+":%");Home();}});
  grid.ItemsPanel=new ItemsPanelTemplate(new FrameworkElementFactory(typeof(WrapPanel)));
  ScrollViewer.SetCanContentScroll(grid,false);
  var shelf=new DockPanel();Area.Children.Clear();Area.Children.Add(shelf);
  if(books.Count>0){
   var first=books[0];var content=new DockPanel{Margin=new(24,16,26,16)};
   var hero=new Border{Child=content,Background=ColorOf("#E2ECE6"),CornerRadius=new(14),Margin=new(3,2,3,20)};DockPanel.SetDock(hero,Dock.Top);shelf.Children.Add(hero);
   var btn=Btn("继续阅读   →",()=>Open(first),true);btn.VerticalAlignment=VerticalAlignment.Center;btn.Padding=new(22,12,22,12);DockPanel.SetDock(btn,Dock.Right);content.Children.Add(btn);
   content.Children.Add(Jacket(first,74));
   var info=new StackPanel{Margin=new(24,0,18,0),VerticalAlignment=VerticalAlignment.Center};content.Children.Add(info);
   var tag=LabelOf("最近阅读",12,ColorOf("#377767"));info.Children.Add(tag);
   var name=LabelOf(first.Name,22,ColorOf("#173E35"));name.FontWeight=FontWeights.SemiBold;name.Margin=new(0,6,0,7);info.Children.Add(name);
   info.Children.Add(LabelOf($"{first.Index+1} / {first.Chapters.Count}    ·    {first.Chapters.ElementAtOrDefault(first.Index)?.Name}",13,ColorOf("#537568")));
   var label=LabelOf("全部图书     "+books.Count,16,ColorOf("#234039"));label.FontWeight=FontWeights.SemiBold;label.Margin=new(5,0,0,7);DockPanel.SetDock(label,Dock.Top);shelf.Children.Add(label);
   shelf.Children.Add(grid);
   void Populate(){
    grid.Items.Clear();hint.Visibility=q.Text==""?Visibility.Visible:Visibility.Hidden;
    foreach(var b in books.Where(b=>(b.Name+b.Author+b.Group).Contains(q.Text,StringComparison.OrdinalIgnoreCase))){
     var item=new StackPanel{Width=138,Margin=new(5,4,5,7)};var cover=Jacket(b,138);item.Children.Add(cover);
     var t=LabelOf(b.Name,15,ColorOf("#1E3A32"));t.FontWeight=FontWeights.SemiBold;t.Margin=new(0,11,0,4);item.Children.Add(t);
     var foot=LabelOf((b.Author==""?(b.Origin==""?"本地书籍":"在线阅读"):b.Author)+"   ·   "+(b.Index==0&&b.Offset==0?"未读":$"{b.Index+1}/{b.Chapters.Count}"),12,ColorOf("#6F8079"));item.Children.Add(foot);
     item.Children.Add(new ProgressBar{Height=2,Background=ColorOf("#E1E6E2"),Foreground=ColorOf("#348773"),BorderThickness=new(0),Maximum=Math.Max(1,b.Chapters.Count),Value=b.Index+(b.Offset>0?.5:0),Margin=new(0,10,0,0)});
     var row=new ListBoxItem{Content=item,Tag=b,Cursor=Cursors.Hand,ToolTip=b.Name+"  "+b.Group};
     var lift=new TranslateTransform();cover.RenderTransform=lift;
     void Hover(double y){if(SystemParameters.ClientAreaAnimation)lift.BeginAnimation(TranslateTransform.YProperty,new DoubleAnimation(y,TimeSpan.FromMilliseconds(160)){EasingFunction=new QuadraticEase{EasingMode=EasingMode.EaseOut}});}
     row.MouseEnter+=(_,_)=>Hover(-4);row.MouseLeave+=(_,_)=>Hover(0);
     row.MouseDoubleClick+=(_,_)=>Open(b);grid.Items.Add(row);
    }
    label.Text="全部图书     "+grid.Items.Count;
   }
   q.TextChanged+=(_,_)=>Populate();Populate();
   grid.KeyDown+=(_,e)=>{if(e.Key==Key.Enter&&grid.SelectedItem!=null)Open(Selected());};
  }else{
   var p=new StackPanel{HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};
   var art=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Center,Margin=new(0,0,0,24)};
   foreach(string title in new[]{"林间","山海之间","渡口"}){var book=Jacket(new Book{Name=title},title=="山海之间"?103:86);book.Margin=new(6);book.VerticalAlignment=VerticalAlignment.Bottom;art.Children.Add(book);}p.Children.Add(art);
   var t=Text("从一本书开始",26);t.HorizontalAlignment=HorizontalAlignment.Center;p.Children.Add(t);
   p.Children.Add(Text("导入本地 TXT、EPUB，或从多个书源搜索喜欢的作品。",14,"#648279"));
   var buttons=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Center,Margin=new(0,18,0,0)};
   buttons.Children.Add(Btn("导入本地图书",ImportBooks,true));buttons.Children.Add(Btn("全网搜书",()=>Search()));p.Children.Add(buttons);shelf.Children.Add(p);
  }
  Slide(shelf,0,10);Note($"共 {books.Count} 本    ·    双击封面打开阅读    ·    单击选中后可分组或导出");
 }
}
