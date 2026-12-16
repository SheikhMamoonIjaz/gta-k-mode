using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Markup;
using System.Windows.Shapes;
using System.Windows.Threading;
using System.Windows.Automation;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using Path=System.IO.Path;
namespace Coast {

 // A stepped frame that scales with any control size. The inside bevel remains
 // exactly one logical pixel on compact controls.
 public class Cartridge : Border {
  static StreamGeometry Outline(double w,double h,int b,int cut,double dy){
   var g=new StreamGeometry();
   using(var c=g.Open()){
    int s=cut;double l=b,t=b+dy,r=w-b,f=h-b;
    c.BeginFigure(new Point(l+2*s,t),true,true);
    var a=new Point[]{new Point(r-2*s,t),new Point(r-2*s,t+s),new Point(r-s,t+s),new Point(r-s,t+2*s),new Point(r,t+2*s),new Point(r,f-2*s),new Point(r-s,f-2*s),new Point(r-s,f-s),new Point(r-2*s,f-s),new Point(r-2*s,f),new Point(l+2*s,f),new Point(l+2*s,f-s),new Point(l+s,f-s),new Point(l+s,f-2*s),new Point(l,f-2*s),new Point(l,t+2*s),new Point(l+s,t+2*s),new Point(l+s,t+s),new Point(l+2*s,t+s)};
    c.PolyLineTo(a,true,false);
   }g.Freeze();return g;
  }
  static bool Empty(Brush b){var s=b as SolidColorBrush;return b==null||(s!=null&&s.Color.A==0);}
  static Brush Shade(int alpha,byte rgb){return new SolidColorBrush(Color.FromArgb((byte)alpha,rgb,rgb,rgb));}
  protected override void OnRender(DrawingContext c){
   var btn=TemplatedParent as Button;double w=ActualWidth,h=ActualHeight;
   if(w<12||h<12){base.OnRender(c);return;}
   bool hover=btn!=null&&btn.IsMouseOver,focus=btn!=null&&btn.IsKeyboardFocused,press=btn!=null&&btn.IsPressed;
   Brush fill=Background,stroke=BorderBrush;
   if(Empty(fill)&&!hover&&!focus){c.DrawRectangle(Brushes.Transparent,null,new Rect(0,0,w,h));return;}
   if(Empty(fill))fill=Shade(14,255);
   int step=w>75&&h>32?3:2,depth=btn==null?1:press?1:4;
   c.DrawGeometry(Shade(140,0),null,Outline(w,h,0,step,0));
   c.DrawGeometry(stroke??fill,null,Outline(w,h-1,0,step,press?2:0));
   c.DrawGeometry(fill,null,Outline(w,h-depth,2,step,press?2:0));
   if(hover||focus&&btn!=null)c.DrawGeometry(Shade(hover?23:12,255),null,Outline(w,h-depth,2,step,press?2:0));
   if(!press){
    c.DrawRectangle(Shade(btn==null?15:54,255),null,new Rect(step*2+2,2,w-step*4-4,2));
    c.DrawRectangle(Shade(90,0),null,new Rect(2*step+1,h-depth-2,w-step*4-2,2));
   }
  }
 }
 public partial class Hub {
  static ControlTemplate ButtonStyle(int unused){
   var box=new FrameworkElementFactory(typeof(Cartridge));
   box.SetValue(RenderOptions.EdgeModeProperty,EdgeMode.Aliased);
   box.SetValue(Border.BackgroundProperty,new TemplateBindingExtension(Button.BackgroundProperty));
   box.SetValue(Border.BorderBrushProperty,new TemplateBindingExtension(Button.BorderBrushProperty));
   box.SetValue(Border.BorderThicknessProperty,new Thickness(0));
   var view=new FrameworkElementFactory(typeof(ContentPresenter));
   view.SetValue(FrameworkElement.HorizontalAlignmentProperty,HorizontalAlignment.Center);
   view.SetValue(FrameworkElement.VerticalAlignmentProperty,VerticalAlignment.Center);
   view.SetValue(ContentPresenter.ContentProperty,new TemplateBindingExtension(Button.ContentProperty));box.AppendChild(view);
   var template=new ControlTemplate(typeof(Button)){VisualTree=box};return template;
  }
  static void SetPlate(Button b){
   var normal=b.BorderBrush;
   Action update=()=>{
    var plate=VisualTreeHelper.GetChildrenCount(b)>0?VisualTreeHelper.GetChild(b,0) as Cartridge:null;
    b.BorderBrush=b.IsKeyboardFocused?B("#FFCE62"):b.IsMouseOver?B("#A09AF8"):normal;b.Opacity=b.IsEnabled?1:0.45;
    if(plate!=null){plate.InvalidateVisual();if(plate.Child!=null)plate.Child.RenderTransform=new TranslateTransform(0,b.IsPressed?2:-1);}
   };
   b.MouseEnter+=(s,e)=>update();b.MouseLeave+=(s,e)=>update();b.IsKeyboardFocusedChanged+=(s,e)=>update();
   b.IsEnabledChanged+=(s,e)=>update();b.PreviewMouseLeftButtonDown+=(s,e)=>{var c=VisualTreeHelper.GetChild(b,0) as Cartridge;if(c!=null&&c.Child!=null)c.Child.RenderTransform=new TranslateTransform(0,2);};
   b.LostMouseCapture+=(s,e)=>update();b.PreviewMouseLeftButtonUp+=(s,e)=>update();
  }
  void Badge(string text,int x,int y,string color){
   int width=text.Length*8+24;
   Box(x,y,width,28,dim,2,edge);Box(x+7,y+10,7,7,color);Cap(text,x+21,y+6,color);
  }
  void PixelButton(Button b,string name,string color,int scale=2,bool play=false){
   int width=(name.Count(ch=>ch!=' ')*6+name.Count(ch=>ch==' ')*4)*scale+(play?26:0);
   var c=new Canvas{Width=width,Height=7*scale};Pixel(name,0,0,scale,color,c);
   if(play)for(int z=0;z<4;z++)Box(width-16+z*3,-2+z*2,3,18-z*4,color,0,null,c);
   AutomationProperties.SetName(b,name);b.Content=c;
  }
  void NavIcon(int n,Canvas c,string color){
   if(n==10){DrawGlyph(c,new[]{"......#....",".....##....","..#..##....","..#..##..##","###..###.##","..###..###.","...#....#.."},12,11,2,color);}
   else Glyph(n==7?11:n==8?5:n==9?15:n,13,n==7?8:n==9?10:11,2,color,c);
  }
  void ActiveHeader(){
   Pixel("GTA 6",233,21,2,fg);Box(309,21,3,14,edge);
   Label(names[opt.Launcher],327,17,14,accent,true);
  }
 }
}
