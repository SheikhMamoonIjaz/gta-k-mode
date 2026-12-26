using System;
using System.Diagnostics;
using System.Globalization;
using System.Text.RegularExpressions;

namespace Coast {
 // Per-launch limits for VODKA. The renderer can still use a lower OS budget.
 // Never reserve system memory or shrink the game's required streaming pool.
 internal static class DeskBudget {
  const int MinimumMiB=8192;
  static int Target(int mode,int videoMiB){
   if(mode<0||mode>2)throw new ArgumentOutOfRangeException("mode");
   // Unknown or small dedicated memory (including integrated GPUs) should use
   // VODKA's adapter detection. A nominal 8 GiB card is the documented minimum.
   if(mode==0||videoMiB<=MinimumMiB)return 0;
   // Round 80% or 70% to the nearest 256 MiB. Use long arithmetic even if the
   // driver reports a very large size. This is a target, not a hard allocation cap.
   long percent=mode==1?80L:70L;
   int target=(int)((videoMiB*percent+12800L)/25600L*256L);
   return Math.Max(MinimumMiB,target);
  }
  internal static void Apply(ProcessStartInfo start,int mode,int videoMiB){
   if(start==null)throw new ArgumentNullException("start");
   int target=Target(mode,videoMiB);
   if(mode==0)return;
   if(start.UseShellExecute)throw new InvalidOperationException("Direct VODKA launch required.");
   string args=start.Arguments;
   // Never replace an explicit user limit or pass VODKA options to the title
   // after its argument separator. The normal launcher builds a fresh command.
   if(target>0&&!Regex.IsMatch(args,@"(?:^|\s)""?--(?:card-budget)?(?=""|\s|=|$)",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant))
    start.Arguments=args+" --card-budget "+target.ToString(CultureInfo.InvariantCulture);
   // Avoid retaining an extra Super Resolution model while Ray Reconstruction
   // is in use. Light mode also defers creating the fallback until needed.
   var env=start.EnvironmentVariables;
   env["LARP_DLSS_KEEP_SR"]="0";
   if(mode==2)env["LARP_RR_PREWARM_SR"]="0";
  }
  internal static string Describe(int mode,int videoMiB){
   int target=Target(mode,videoMiB);
   if(mode==0)return "VODKA manages graphics memory using the Windows budget.";
   string first=target==0?"Automatic VRAM budget":target.ToString("N0",CultureInfo.InvariantCulture)+" MiB VRAM target";
   return first+(mode==1?" · Release idle DLSS memory":" · Load the fallback upscaler only if needed");
  }
 }
}
