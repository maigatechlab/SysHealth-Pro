using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows;
namespace SysHealthPro {
 internal static class IntegrationTests {
  static void Check(bool ok,string message){if(!ok)throw new Exception(message);}
  static Snapshot Synthetic(int index){return new Snapshot{Time=new DateTime(2025,1,1).AddMinutes(index).ToString("o"),Days=30,Elevated=true,Status="Review recommended",Metrics=new Dictionary<string,string>{{"WHEA records",index.ToString()}}};}
  public static int Run(string[] args){
   if(args.Length!=4)return 2;
   string mode=args[1],folder=Path.GetFullPath(args[2]),log=Path.GetFullPath(args[3]);
   try {
    Directory.CreateDirectory(folder);
    string path=Path.Combine(folder,"test-summary-history.json");
    Action<string> note=s=>File.AppendAllText(log,s+Environment.NewLine);
    if(mode=="write"){
     Check(!File.Exists(path),"Expected fresh test directory");
     Check(Advanced.LoadFrom(path).Count==0,"Missing file must yield empty list");
     for(int i=0;i<55;i++)Advanced.SaveTo(Synthetic(i),path);
     Advanced.SaveTo(Synthetic(54),path);
     Check(File.Exists(path),"History file missing");
     Check(!Directory.GetFiles(folder,"*.tmp").Any(),"Temporary file leaked");
     note("PASS: missing history, save, replace, 55 writes, duplicate save");
    }else if(mode=="read"){
     var h=Advanced.LoadFrom(path);
     Check(h.Count==50,"Retention or deduplication failure");
     Check(h.First().Time==Synthetic(54).Time&&h.Last().Time==Synthetic(5).Time,"Newest-first order or retention failure");
     Check(h.First().Metrics["WHEA records"]=="54","Persisted metric differs");
     Check(Advanced.Compare(h.Last(),h.First()).Contains("change +49"),"Comparison delta failed");
     var changed=Synthetic(54);changed.Days=7;
     Check(Advanced.Compare(h.Last(),changed).Contains("deltas suppressed"),"Coverage guard failed");
     changed=Synthetic(54);changed.Elevated=false;
     Check(Advanced.Compare(h.Last(),changed).Contains("deltas suppressed"),"Privilege guard failed");
     changed=Synthetic(54);changed.Limited=true;
     Check(Advanced.Compare(h.Last(),changed).Contains("deltas suppressed"),"Cap guard failed");
     File.Delete(path);Check(Advanced.LoadFrom(path).Count==0,"Deletion failed");
     note("PASS: cross-process reload, 50-entry retention, deduplication, comparison and deletion");
    }else if(mode=="ui"){
     var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
     var window=new MainWindow();
     window.Show();window.UpdateLayout();
     var r=new Report{Days=30};
     r.Sections["Hardware and system event timeline"]=new List<Dictionary<string,object>>{new Dictionary<string,object>{{"Provider","Microsoft-Windows-WHEA-Logger"},{"Id",19},{"Message","A corrected hardware error has occurred.\nReported by component: Processor Core\nError Type: Internal parity error\nProcessor APIC ID: 5"},{"Time","2025-01-01T00:00:00"}}};
     r.OverallAssessment=Assessment.Build(r);
     window.TestDisplay(r);window.UpdateLayout();
     window.Close();app.Shutdown();
     note("PASS: WPF window startup, synthetic report binding, overview rendering and close");
    }else if(mode=="scan"){
     var r=Engine.Scan(1,new Progress<string>(),CancellationToken.None);
     Check(r.OverallAssessment!=null&&r.Sections.ContainsKey("System inventory")&&r.Sections.ContainsKey("BIOS and firmware"),"Live runner scan did not complete");
     Check(r.Sections["System inventory"].Any(x=>x.ContainsKey("Class")),"No system inventory captured");
     note("PASS: live diagnostic scan on Windows CI runner, "+r.Sections.Count+" sections; provider access and hardware vary");
     Check(Advanced.Share(r).Length>0&&Advanced.Html(r,"synthetic evidence").Contains("<details"),"Export generation failed");
     note("PASS: real scan report generation (HTML and minimized text)");
    }else throw new ArgumentException("Unknown test mode");
    return 0;
   }catch(Exception ex){try{File.AppendAllText(log,"FAIL: "+ex+Environment.NewLine);}catch{}return 1;}
  }
 }
}