using System;
using System.Threading;
class CaptureFixture {
 static int Main(string[] args){
  if(args.Length!=1||args[0]!="test path"||Environment.GetEnvironmentVariable("LARP_RESOLUTION")!="2560x1440")return 12;
  Console.WriteLine("resolution test 2560x1440");
  Console.Error.WriteLine("shader_hits=42 shader_misses=1");
  Thread.Sleep(450);
  return 0;
 }
}
