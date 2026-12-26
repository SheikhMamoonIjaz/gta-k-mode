using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;
class Fixture:Form {
 [DllImport("user32.dll")]static extern bool ShowWindow(IntPtr h,int cmd);
 protected override CreateParams CreateParams {get{var p=base.CreateParams;p.ExStyle|=0x80;return p;}}
 protected override bool ShowWithoutActivation {get{return true;}}
 static string Folder=AppDomain.CurrentDomain.BaseDirectory;
 static void Mark(string name){File.AppendAllText(Path.Combine(Folder,name),"+");}
 [STAThread] static void Main(){
  var f=new Fixture{Text="Temporary close test",StartPosition=FormStartPosition.Manual,
   Left=-24000,Top=-24000,Width=100,Height=100,Opacity=0};
  var end=DateTime.UtcNow.AddSeconds(45);
  var t=new Timer{Interval=125};
  t.Tick+=delegate{if(DateTime.UtcNow>end||File.Exists(Path.Combine(Folder,"end")))Application.ExitThread();};
  f.Shown+=delegate{ShowWindow(f.Handle,4);Mark("started");};
  f.FormClosing+=delegate(object sender,FormClosingEventArgs e){
   Mark("asked");e.Cancel=File.Exists(Path.Combine(Folder,"decline"));
  };
  t.Start();Application.Run(f);
 }
}
