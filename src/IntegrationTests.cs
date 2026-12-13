using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Globalization;
#if !STORE_BUILD
using System.Net;
using System.Net.Http;
using System.Net.Sockets;
#endif
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media.Imaging;
namespace SysHealthPro {
 internal static class IntegrationTests {
  static void Check(bool ok,string message){if(!ok)throw new Exception(message);}
  static void TestLocalization(Action<string> note){
   var en=Localization.RequiredKeys();var fr=Localization.KeysFor(CultureInfo.GetCultureInfo("fr"));Check(en.SequenceEqual(fr),"English and French resource key sets differ.");
#if !STORE_BUILD
   var proEn=Localization.ProfessionalRequiredKeys();var proFr=Localization.ProfessionalKeysFor(CultureInfo.GetCultureInfo("fr"));Check(proEn.SequenceEqual(proFr),"Professional English and French resource key sets differ.");foreach(var key in proEn){string a=Localization.GetFor(key,CultureInfo.GetCultureInfo("en-US")),b=Localization.GetFor(key,CultureInfo.GetCultureInfo("fr"));var pa=new Regex(@"\{(\d+)(?:,[^}]*)?(?::[^}]*)?\}").Matches(a).Cast<Match>().Select(x=>x.Groups[1].Value).OrderBy(x=>x,StringComparer.Ordinal);var pb=new Regex(@"\{(\d+)(?:,[^}]*)?(?::[^}]*)?\}").Matches(b).Cast<Match>().Select(x=>x.Groups[1].Value).OrderBy(x=>x,StringComparer.Ordinal);Check(pa.SequenceEqual(pb),"Professional format placeholders differ for resource "+key+".");}
#endif
   foreach(var culture in new[]{"en-US","en-CA","fr-CA","fr-FR"})Check(Localization.KeysFor(CultureInfo.GetCultureInfo(culture)).SequenceEqual(en),"Resource fallback failed for "+culture+".");
   foreach(var key in en){string english=Localization.GetFor(key,CultureInfo.GetCultureInfo("en-US")),french=Localization.GetFor(key,CultureInfo.GetCultureInfo("fr"));var pattern=new Regex(@"\{(\d+)(?:,[^}]*)?(?::[^}]*)?\}").Matches(english).Cast<Match>().Select(x=>x.Groups[1].Value).OrderBy(x=>x,StringComparer.Ordinal);var translated=new Regex(@"\{(\d+)(?:,[^}]*)?(?::[^}]*)?\}").Matches(french).Cast<Match>().Select(x=>x.Groups[1].Value).OrderBy(x=>x,StringComparer.Ordinal);Check(pattern.SequenceEqual(translated),"Format placeholders differ for resource "+key+".");Check(!english.StartsWith("[",StringComparison.Ordinal)&&!french.StartsWith("[",StringComparison.Ordinal),"Resource value missing for "+key+".");}
   Check(Localization.CultureForPreference("system","fr-CA")=="fr-CA"&&Localization.CultureForPreference("system","fr-FR")=="fr-FR"&&Localization.CultureForPreference("system","en-CA")=="en-CA"&&Localization.CultureForPreference("system","zh-CN")=="en-US","System language detection or unsupported-culture fallback failed.");
   Check(Localization.CultureForPreference("en","fr-CA")=="en-CA"&&Localization.CultureForPreference("en","en-CA")=="en-CA"&&Localization.CultureForPreference("fr","en-CA")=="fr-CA"&&Localization.CultureForPreference("fr","en-US")=="fr-FR","Explicit language culture selection failed.");
   Localization.Apply("fr",CultureInfo.GetCultureInfo("fr-CA"));Check(Localization.Get("TabOverview")=="Vue d’ensemble"&&Localization.Present("High")=="Élevé"&&Localization.Present("RecordId")=="ID d’enregistrement"&&Localization.Present(Engine.BatteryStatusText(6U))=="En charge"&&Localization.Present("10 minutes estimated")=="10 minutes estimées","French resource lookup or display mapping failed.");Check(Localization.Format("LanguageSaveError","fixture").Contains("fixture"),"French resource formatting failed.");Check(string.Format(Localization.UiCulture,Localization.Get("CultureNumber"),1.5m)=="1,5"&&Advanced.RamUsageText(50,100)=="50,0%"&&Localization.Present(Advanced.RamUsageText(null,0))==Localization.Get("ValueUnknownUnavailable"),"French decimal or unavailable-value formatting failed.");Check(Localization.Get("LanguageRestart").Contains("Language preference")&&Localization.Get("LanguageRestart").Contains("Préférence de langue"),"Language restart prompt is not bilingual.");
#if !STORE_BUILD
   Check(Localization.Get("LocalAIPrompt").StartsWith("Vous êtes",StringComparison.Ordinal)&&Localization.Get("TabAI")=="Ollama (expérimental)","Professional AI prompt or tab did not localize to French.");
#endif
   Check(Localization.PresentTimestamp("2025-01-01T00:00:00.0000000+00:00").IndexOf('T')<0,"Display timestamp was not formatted for the selected culture.");
   var report=new Report{ScanTime="2025-01-01T00:00:00.0000000+00:00",Days=30};report.Sections["Hardware and system event timeline"]=new List<Dictionary<string,object>>{new Dictionary<string,object>{{"Provider","Microsoft-Windows-WHEA-Logger"},{"Id",18},{"Message","Fatal hardware error"}}};var englishAssessment=Assessment.Build(report);string machine=Advanced.Json().Serialize(englishAssessment);Check(Localization.Present(englishAssessment.Priorities.First(x=>x.Area=="Hardware stability").Evidence).StartsWith("Nombre d’enregistrements WHEA fatals",StringComparison.Ordinal),"Dynamic diagnostic evidence was not localized.");Localization.Apply("en",CultureInfo.GetCultureInfo("en-US"));var second=Assessment.Build(report);Check(machine==Advanced.Json().Serialize(second),"Assessment machine data changed with UI language.");
   Localization.Apply("fr",CultureInfo.GetCultureInfo("fr-FR"));string html=Advanced.Html(report,"synthetic raw evidence");Check(html.Contains("<html lang='fr-FR'>")&&html.Contains("Rapport de diagnostic SysHealth Pro"),"French HTML report language or headings were not localized.");Localization.Apply("en",CultureInfo.GetCultureInfo("en-US"));
   note("PASS: resource parity and placeholders, four culture fallbacks, System/English/French selection, French formatting, invariant assessment data and localized HTML report language");
  }
  sealed class CancelAtStage : IProgress<string> {readonly CancellationTokenSource source;readonly string stage;public bool Triggered{get;private set;}public CancelAtStage(CancellationTokenSource source,string stage){this.source=source;this.stage=stage;}public void Report(string value){if(!Triggered&&string.Equals(value,stage,StringComparison.Ordinal)){Triggered=true;source.Cancel();}}}
#if !STORE_BUILD
  static bool LocalOllamaListening(){try{using(var client=new TcpClient()){client.Connect(IPAddress.Loopback,11434);return true;}}catch{return false;}}
  sealed class FakeHttpHandler : HttpMessageHandler {
   readonly Func<CancellationToken,Task<HttpResponseMessage>> respond;public Uri RequestUri;public string RequestBody;
   public FakeHttpHandler(Func<CancellationToken,Task<HttpResponseMessage>> respond){this.respond=respond;}
   protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,CancellationToken token){RequestUri=request.RequestUri;RequestBody=await request.Content.ReadAsStringAsync();return await respond(token);}
  }
  static HttpResponseMessage JsonResponse(string text,HttpStatusCode status=HttpStatusCode.OK){return new HttpResponseMessage(status){Content=new StringContent(text)};}
  static void TestLocalAIProtocol(Action<string> note){
   var ok=new FakeHttpHandler(token=>Task.FromResult(JsonResponse("{\"response\":\"Synthetic response: missing data is unknown.\"}")));string output=Advanced.LocalAIWithHandler("qwen3.5:4b","Synthetic QA only; no machine data.",CancellationToken.None,ok,TimeSpan.FromSeconds(5)).GetAwaiter().GetResult();Check(output.Contains("missing data is unknown"),"Local AI response parse failed.");Check(ok.RequestUri==new Uri("http://127.0.0.1:11434/api/generate")&&ok.RequestBody.Contains("Synthetic QA only; no machine data.")&&!ok.RequestBody.Contains("SECRET-HOST"),"Local AI payload destination or privacy boundary failed.");
   var malformed=new FakeHttpHandler(token=>Task.FromResult(JsonResponse("{malformed json")));bool malformedRejected=false;try{Advanced.LocalAIWithHandler("qwen3.5:4b","synthetic",CancellationToken.None,malformed,TimeSpan.FromSeconds(5)).GetAwaiter().GetResult();}catch(InvalidDataException ex){malformedRejected=Advanced.LocalAIError(ex).Contains("invalid response");}Check(malformedRejected,"Malformed local AI response was not rejected clearly.");
   var missing=new FakeHttpHandler(token=>Task.FromResult(JsonResponse("{\"other\":\"value\"}")));bool missingRejected=false;try{Advanced.LocalAIWithHandler("qwen3.5:4b","synthetic",CancellationToken.None,missing,TimeSpan.FromSeconds(5)).GetAwaiter().GetResult();}catch(InvalidDataException){missingRejected=true;}Check(missingRejected,"Local AI response without text was not rejected.");
   var unavailable=new FakeHttpHandler(token=>Task.FromResult(JsonResponse("{\"error\":\"model not found\"}",HttpStatusCode.NotFound)));bool modelError=false;try{Advanced.LocalAIWithHandler("phase3-missing-model","synthetic",CancellationToken.None,unavailable,TimeSpan.FromSeconds(5)).GetAwaiter().GetResult();}catch(HttpRequestException ex){modelError=Advanced.LocalAIError(ex).Contains("model is available");}Check(modelError,"Unavailable local model did not produce a useful error.");
   var timeoutHandler=new FakeHttpHandler(async token=>{await Task.Delay(Timeout.Infinite,token);return JsonResponse("{}");});bool timedOut=false;try{Advanced.LocalAIWithHandler("qwen3.5:4b","synthetic",CancellationToken.None,timeoutHandler,TimeSpan.FromMilliseconds(100)).GetAwaiter().GetResult();}catch(OperationCanceledException){timedOut=true;}Check(timedOut,"Local AI timeout was not enforced.");
   using(var cancel=new CancellationTokenSource()){var slow=new FakeHttpHandler(async token=>{await Task.Delay(Timeout.Infinite,token);return JsonResponse("{}");});var request=Advanced.LocalAIWithHandler("qwen3.5:4b","synthetic",cancel.Token,slow,TimeSpan.FromSeconds(5));cancel.CancelAfter(100);bool canceled=false;try{request.GetAwaiter().GetResult();}catch(OperationCanceledException){canceled=true;}Check(canceled&&cancel.IsCancellationRequested&&slow.RequestUri==new Uri("http://127.0.0.1:11434/api/generate"),"Local AI request cancellation failed.");}
   note("PASS: local AI request uses loopback, rejects malformed/missing responses, handles unavailable model, timeout and cancellation using synthetic input");
  }
#endif
  static Snapshot Synthetic(int index){return new Snapshot{Time=new DateTime(2025,1,1).AddMinutes(index).ToString("o"),Days=30,Elevated=true,Status="Review recommended",Metrics=new Dictionary<string,string>{{"WHEA records",index.ToString()}}};}
  static bool LoadFails(string path){try{Advanced.LoadFrom(path);return false;}catch{return true;}}
  static Process StartWorker(string mode,string folder,string log){
   string exe=Process.GetCurrentProcess().MainModule.FileName;string args="--integration-test "+mode+" \""+folder+"\" \""+log+"\"";
   var process=Process.Start(new ProcessStartInfo(exe,args){UseShellExecute=false,CreateNoWindow=true});Check(process!=null,"Could not start isolated history writer.");return process;
  }
  static void WaitWorker(Process p){if(!p.WaitForExit(60000)){try{p.Kill();}catch{}throw new Exception("History writer timed out.");}Check(p.ExitCode==0,"Concurrent history writer failed.");}
  static Report SyntheticReport(){var r=new Report{Computer="Synthetic QA fixture",ScanTime="2030-01-02T12:00:00Z",Days=7,OverallAssessment=new Assessment{Status="Synthetic HTML QA fixture",Explanation="Synthetic content for browser and print layout checks; not a diagnostic result."}};for(int i=1;i<=8;i++)r.OverallAssessment.Metrics.Add(new Metric{Label="Synthetic metric "+i,Value=(i*10)+" units",Note="Fixture note "+i+"; not collected from this computer."});for(int i=1;i<=3;i++)r.OverallAssessment.Priorities.Add(new Finding{Area="Synthetic area "+i,Severity=i==1?"Warning":"Info",Evidence="Fixture evidence "+i,Action="Fixture next step "+i});return r;}
  static void TestApplicationIcon(Action<string> note){string exe=Assembly.GetExecutingAssembly().Location;using(var embedded=Icon.ExtractAssociatedIcon(exe)){Check(embedded!=null,"The executable has no extractable native application icon.");using(var bitmap=embedded.ToBitmap())Check(bitmap.Width>=16&&bitmap.Height>=16,"The embedded executable icon has invalid dimensions.");}var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};var window=new MainWindow();var source=window.Icon as BitmapSource;Check(source!=null&&source.PixelWidth==256&&source.PixelHeight==256,"The WPF main window did not load the 256-pixel branding icon.");var uri=new Uri("pack://application:,,,/Assets/SysHealthPro.ico",UriKind.Absolute);var decoder=new IconBitmapDecoder(uri,BitmapCreateOptions.PreservePixelFormat,BitmapCacheOption.OnLoad);var sizes=new HashSet<string>(decoder.Frames.Select(x=>x.PixelWidth+"x"+x.PixelHeight));foreach(int size in new[]{16,24,32,48,64,128,256})Check(sizes.Contains(size+"x"+size),"The embedded WPF icon resource is missing the "+size+"x"+size+" frame.");window.Show();window.UpdateLayout();Check(window.Icon!=null,"The visible WPF window has no icon.");window.Close();app.Shutdown();note("PASS: executable native icon is extractable and WPF MainWindow loads the embedded 7-size icon resource.");}
  static string FindEdge(){var roots=new[]{Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData)};foreach(var root in roots){if(string.IsNullOrWhiteSpace(root))continue;var candidate=Path.Combine(root,"Microsoft","Edge","Application","msedge.exe");if(File.Exists(candidate))return candidate;}return null;}
  static void TestSavedSyntheticPdf(string folder,Action<string> note){string edge=FindEdge();if(edge==null){note("SKIP: Microsoft Edge is unavailable; synthetic PDF was not generated and no dependency was installed.");return;}string htmlPath=Path.Combine(folder,"synthetic-report.html"),pdfPath=Path.Combine(folder,"synthetic-report.pdf"),profile=Path.Combine(folder,"edge-synthetic-profile");var html=Advanced.Html(SyntheticReport(),"Synthetic evidence only; not collected from a computer.");Check(html.Contains("Synthetic HTML QA fixture")&&html.Contains("<details><summary>Full raw evidence — sensitive</summary>")&&html.Contains("break-inside:avoid;page-break-inside:avoid"),"Synthetic PDF input did not contain the expected report layout and print-break protection.");File.WriteAllText(htmlPath,html,new System.Text.UTF8Encoding(false));string uri=new Uri(htmlPath).AbsoluteUri;string args="--headless --disable-gpu --disable-background-networking --disable-sync --disable-extensions --no-first-run --no-default-browser-check --user-data-dir=\""+profile+"\" --print-to-pdf=\""+pdfPath+"\" \""+uri+"\"";using(var process=Process.Start(new ProcessStartInfo(edge,args){UseShellExecute=false,CreateNoWindow=true})){Check(process!=null,"Could not start the existing Microsoft Edge PDF renderer.");if(!process.WaitForExit(60000)){try{process.Kill();}catch{}throw new Exception("Synthetic PDF rendering timed out.");}Check(process.ExitCode==0,"Existing Edge renderer failed to save the synthetic PDF.");}Check(File.Exists(pdfPath)&&new FileInfo(pdfPath).Length>1000,"Saved synthetic PDF is missing or empty.");var pdf=File.ReadAllBytes(pdfPath);string signature=Encoding.ASCII.GetString(pdf,0,Math.Min(pdf.Length,8));string text=Encoding.ASCII.GetString(pdf);Check(signature.StartsWith("%PDF-",StringComparison.Ordinal)&&text.TrimEnd().EndsWith("%%EOF",StringComparison.Ordinal),"Saved synthetic PDF signature or EOF marker is invalid.");int pages=Regex.Matches(text,@"/Type\s*/Page\b").Count;Check(pages>0,"Saved synthetic PDF contains no page objects.");note("PASS: synthetic-only HTML report was saved as PDF; signature, EOF marker and "+pages+" page object(s) verified. Print-break protection is present; visual review is run separately.");}
  static void RunHistoryRace(string folder,string log,int writesPerWorker,Action<string> note){
   string raceFolder=Path.Combine(folder,"race-"+writesPerWorker);Directory.CreateDirectory(raceFolder);
   string racePath=Path.Combine(raceFolder,"concurrent-history.json");Check(!File.Exists(racePath),"Expected fresh race fixture");
   int[] offsets={1000,2000};
   using(var first=StartWorker("race-worker-1000-"+writesPerWorker,raceFolder,log))
   using(var second=StartWorker("race-worker-2000-"+writesPerWorker,raceFolder,log)){
    var ready=offsets.Select(x=>Path.Combine(raceFolder,"race-ready-"+x)).ToArray();
    var deadline=DateTime.UtcNow.AddSeconds(30);
    while(!ready.All(File.Exists)&&DateTime.UtcNow<deadline)Thread.Sleep(25);
    Check(ready.All(File.Exists),"Concurrent history workers did not reach the start barrier.");
    File.WriteAllText(Path.Combine(raceFolder,"race-go"),"go");
    WaitWorker(first);WaitWorker(second);
   }
   var h=Advanced.LoadFrom(racePath);var actual=h.Select(x=>x.Time).ToList();
   var expected=offsets.SelectMany(offset=>Enumerable.Range(offset,writesPerWorker)).ToDictionary(i=>Synthetic(i).Time,i=>i);
   int expectedCount=Math.Min(50,expected.Count);
   Check(actual.Count==expectedCount&&actual.Distinct().Count()==expectedCount&&actual.All(expected.ContainsKey),"Concurrent writes lost, duplicated, or introduced history entries.");
   foreach(var entry in h)Check(entry.Metrics["WHEA records"]==expected[entry.Time].ToString(),"Concurrent history record metric corrupted.");
   if(expected.Count<=50)Check(new HashSet<string>(actual).SetEquals(expected.Keys),"Concurrent writes below the retention cap lost an expected record.");
   else {
    int maxEvicted=expected.Count-50;
    foreach(int offset in offsets)foreach(int i in Enumerable.Range(offset+maxEvicted,writesPerWorker-maxEvicted))Check(actual.Contains(Synthetic(i).Time),"Recent history entry missing beyond the maximum possible eviction.");
   }
   foreach(int offset in offsets){var order=actual.Select(t=>expected[t]).Where(i=>i>=offset&&i<offset+writesPerWorker).ToList();Check(order.SequenceEqual(order.OrderByDescending(i=>i)),"Per-writer newest-first order violated.");}
   Check(!Directory.GetFiles(raceFolder,"*.tmp").Any(),"Concurrent write temporary file leaked.");
   note(expected.Count<=50?"PASS: all "+expected.Count+" expected concurrent writes persisted below the retention cap":"PASS: concurrent retention preserved 50 unique expected records, mandatory recent records and per-writer order");
  }
  public static int Run(string[] args){
   if(args.Length!=4)return 2;
   Localization.Apply("en",CultureInfo.GetCultureInfo("en-US"));
   string mode=args[1],folder=Path.GetFullPath(args[2]),log=Path.GetFullPath(args[3]);
   try {
    Directory.CreateDirectory(folder);string path=Path.Combine(folder,"test-summary-history.json");Action<string> note=s=>File.AppendAllText(log,s+Environment.NewLine);
    if(mode=="localization"){
     TestLocalization(note);
    }else if(mode=="language-preferences-write"){
     string pref=Path.Combine(folder,"language-preferences.json");File.WriteAllText(pref,"{\"saveHistoryAutomatically\":true,\"retainedPreference\":\"keep\",\"language\":\"system\"}");Advanced.SaveLanguagePreferenceTo("fr",pref);Check(Advanced.LoadLanguagePreferenceFrom(pref)=="fr"&&Advanced.LoadAutoSaveHistoryFrom(pref),"Saving language replaced an existing preference.");var obj=Advanced.Json().Deserialize<Dictionary<string,object>>(File.ReadAllText(pref));Check(Convert.ToString(obj["retainedPreference"],CultureInfo.InvariantCulture)=="keep","An unrelated preference was overwritten.");note("PASS: language preference saved while existing history and unrelated preferences were preserved");
    }else if(mode=="language-selector"){
     string pref=Path.Combine(folder,"selector-preferences.json");Advanced.PreferencesPathOverride=pref;Advanced.HistoryPathOverride=Path.Combine(folder,"selector-history.json");File.WriteAllText(pref,"{\"saveHistoryAutomatically\":true,\"retainedPreference\":\"keep\"}");Localization.Apply("en",CultureInfo.GetCultureInfo("en-US"));var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};var window=new MainWindow();window.TestSelectLanguage(2);Check(Advanced.LoadLanguagePreference()=="fr"&&Advanced.LoadAutoSaveHistory()&&Localization.Preference=="en","Language selector failed to persist selection, preserve existing preferences, or wait for restart.");window.TestSelectLanguage(0);Check(Advanced.LoadLanguagePreference()=="system","Language selector did not persist System default after changing a language.");window.TestSelectLanguage(2);Check(Advanced.LoadLanguagePreference()=="fr","Language selector did not persist a language when changed a second time.");var saved=Advanced.Json().Deserialize<Dictionary<string,object>>(File.ReadAllText(pref));Check(Convert.ToString(saved["retainedPreference"],CultureInfo.InvariantCulture)=="keep","Language selector overwrote an unrelated preference.");window.Close();app.Shutdown();Advanced.PreferencesPathOverride=null;Advanced.HistoryPathOverride=null;Localization.Apply("en",CultureInfo.GetCultureInfo("en-US"));note("PASS: WPF language selector persisted repeat changes and preserved existing history and unrelated settings");
    }else if(mode=="language-preferences-read"){
     string pref=Path.Combine(folder,"language-preferences.json");Check(Advanced.LoadLanguagePreferenceFrom(pref)=="fr"&&Advanced.LoadAutoSaveHistoryFrom(pref),"Language/history preferences did not survive a new process.");Localization.Apply(Advanced.LoadLanguagePreferenceFrom(pref),CultureInfo.GetCultureInfo("en-CA"));Check(Localization.UiCulture.Name=="fr-CA","Persisted French choice did not resolve to the Canadian French UI culture.");Advanced.PreferencesPathOverride=pref;Advanced.HistoryPathOverride=Path.Combine(folder,"language-test-history.json");var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};var window=new MainWindow();Check(window.TestLanguageSelectionIndex==2&&window.TestTabHeaders()[0]=="Vue d’ensemble","Persisted language was not applied before WPF window construction.");window.Close();app.Shutdown();Advanced.PreferencesPathOverride=null;Advanced.HistoryPathOverride=null;note("PASS: separate process reloaded French selection, preserved history preference and applied French before opening WPF");
    }else if(mode=="write"){
     Check(!File.Exists(path),"Expected fresh test directory");Check(Advanced.LoadFrom(path).Count==0,"Missing file must yield empty list");
     for(int i=0;i<55;i++)Advanced.SaveTo(Synthetic(i),path);Advanced.SaveTo(Synthetic(54),path);
     Check(File.Exists(path),"History file missing");Check(!Directory.GetFiles(folder,"*.tmp").Any(),"Temporary file leaked");note("PASS: missing history, save, replace, 55 writes, duplicate save");
    }else if(mode=="read"){
     var h=Advanced.LoadFrom(path);Check(h.Count==50,"Retention or deduplication failure");Check(h.First().Time==Synthetic(54).Time&&h.Last().Time==Synthetic(5).Time,"Newest-first order or retention failure");Check(h.First().Metrics["WHEA records"]=="54","Persisted metric differs");Check(Advanced.Compare(h.Last(),h.First()).Contains("change +49"),"Comparison delta failed");
     var changed=Synthetic(54);changed.Days=7;Check(Advanced.Compare(h.Last(),changed).Contains("deltas suppressed"),"Coverage guard failed");changed=Synthetic(54);changed.Elevated=false;Check(Advanced.Compare(h.Last(),changed).Contains("deltas suppressed"),"Privilege guard failed");changed=Synthetic(54);changed.Limited=true;Check(Advanced.Compare(h.Last(),changed).Contains("deltas suppressed"),"Cap guard failed");
     File.Delete(path);Check(Advanced.LoadFrom(path).Count==0,"Deletion failed");note("PASS: cross-process reload, 50-entry retention, deduplication, comparison and coverage guards");
    }else if(mode=="race"){
     RunHistoryRace(folder,log,30,note);
    }else if(mode=="race-lossless"){
     RunHistoryRace(folder,log,20,note);
    }else if(mode.StartsWith("race-worker-",StringComparison.Ordinal)){
     var parts=mode.Substring("race-worker-".Length).Split('-');Check(parts.Length==2,"Invalid race worker arguments.");int offset=int.Parse(parts[0]),count=int.Parse(parts[1]);Check((offset==1000||offset==2000)&&(count==20||count==30),"Unexpected race worker parameters.");string racePath=Path.Combine(folder,"concurrent-history.json");File.WriteAllText(Path.Combine(folder,"race-ready-"+offset),"ready");var deadline=DateTime.UtcNow.AddSeconds(30);while(!File.Exists(Path.Combine(folder,"race-go"))&&DateTime.UtcNow<deadline)Thread.Sleep(25);Check(File.Exists(Path.Combine(folder,"race-go")),"Concurrent history start barrier timed out.");for(int i=0;i<count;i++)Advanced.SaveTo(Synthetic(offset+i),racePath);
    }else if(mode=="preferences-write"){
     string pref=Path.Combine(folder,"test-preferences.json");Advanced.SaveAutoSaveHistoryTo(true,pref);Check(Advanced.LoadAutoSaveHistoryFrom(pref),"Enabled auto-save preference was not persisted.");note("PASS: automatic history preference enabled and saved");
    }else if(mode=="preferences-read"){
     string pref=Path.Combine(folder,"test-preferences.json");Check(Advanced.LoadAutoSaveHistoryFrom(pref),"Enabled auto-save preference did not survive process restart.");Advanced.SaveAutoSaveHistoryTo(false,pref);note("PASS: enabled history preference reloaded in a separate process and disabled state saved");
    }else if(mode=="preferences-off-read"){
     Check(!Advanced.LoadAutoSaveHistoryFrom(Path.Combine(folder,"test-preferences.json")),"Disabled auto-save preference did not survive process restart.");note("PASS: disabled history preference reloaded in a separate process");
    }else if(mode=="corrupt-history"){
     string invalid=Path.Combine(folder,"invalid-history.json");string invalidText="[{ invalid json";File.WriteAllText(invalid,invalidText);Check(LoadFails(invalid)&&File.ReadAllText(invalid)==invalidText,"Malformed history was not safely rejected or was modified.");
     string oversized=Path.Combine(folder,"oversized-history.json");File.WriteAllText(oversized,new string('x',1024*1024+1));Check(LoadFails(oversized)&&new FileInfo(oversized).Length==1024*1024+1,"Oversized history was not safely rejected.");
     string pref=Path.Combine(folder,"corrupt-preferences.json");File.WriteAllText(pref,"not-json");Check(!Advanced.LoadAutoSaveHistoryFrom(pref),"Corrupt preference did not fail closed.");
     var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};Advanced.HistoryPathOverride=invalid;Advanced.PreferencesPathOverride=Path.Combine(folder,"empty-preferences.json");var window=new MainWindow();window.Show();window.UpdateLayout();Check(window.TestHistoryStatus().StartsWith("History unavailable:",StringComparison.Ordinal),"Corrupt history did not show a clear UI error.");window.Close();app.Shutdown();Advanced.HistoryPathOverride=null;Advanced.PreferencesPathOverride=null;
     note("PASS: malformed/oversized history is preserved and rejected; corrupt settings default off; GUI remains available with a clear history error");
    }else if(mode=="layout-simulated"){
     var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};var window=new MainWindow();window.Show();window.UpdateLayout();var synthetic=SyntheticReport();window.TestDisplay(synthetic);var scaleResults=new[]{1.0,1.25,1.5,2.0}.Select(scale=>window.TestLayoutAtScale(scale)).ToList();foreach(var result in scaleResults)note(result);synthetic.IsElevated=true;window.TestDisplay(synthetic,true);Check(window.TestReportStatus.StartsWith("Scan complete — Elevated",StringComparison.Ordinal),"Elevated completion status was not displayed.");synthetic.IsElevated=false;window.TestDisplay(synthetic,true);Check(window.TestReportStatus.StartsWith("Scan complete — Standard user",StringComparison.Ordinal),"Standard-user completion status was not displayed.");note("INFO: synthetic scan-status binding distinguished elevated and standard-user reports; no real scan was represented.");if(scaleResults.Any(x=>x.StartsWith("SKIP-SCALE:",StringComparison.Ordinal)))note("SKIP: full simulated layout coverage unavailable because the desktop clamped at least one viewport; completed viewport assertions and status binding passed.");else note("PASS: all four simulated viewport checks and scan-status binding passed.");window.Close();app.Shutdown();
    }else if(mode=="pdf-fixture"){
     TestSavedSyntheticPdf(folder,note);
    }else if(mode=="ui"){
     string historyPath=Path.Combine(folder,"ui-history.json"),preferencesPath=Path.Combine(folder,"ui-preferences.json");Advanced.HistoryPathOverride=historyPath;Advanced.PreferencesPathOverride=preferencesPath;Advanced.SaveAutoSaveHistoryTo(true,preferencesPath);
     var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};var window=new MainWindow();window.Show();window.UpdateLayout();Check(window.TestAutoSaveEnabled(),"History auto-save preference did not initialize from saved settings.");window.TestStartMonitoring();Check(window.TestMonitorActive(),"Monitoring timer did not start.");window.TestStopMonitoring();Check(!window.TestMonitorActive()&&window.TestMonitorCancellationRequested(),"Stopping monitor did not cancel its active sampling token.");window.TestStartMonitoring();
     var r=new Report{Days=30};r.Sections["Hardware and system event timeline"]=new List<Dictionary<string,object>>{new Dictionary<string,object>{{"Provider","Microsoft-Windows-WHEA-Logger"},{"Id",19},{"Message","A corrected hardware error has occurred.\nReported by component: Processor Core\nError Type: Internal parity error\nProcessor APIC ID: 5"},{"Time","2025-01-01T00:00:00"}}};r.OverallAssessment=Assessment.Build(r);window.TestDisplay(r);window.TestAutoSaveReport(r);Check(Advanced.LoadFrom(historyPath).Count==1,"Enabled UI auto-save did not persist a summary.");window.TestSetAutoSave(false);Check(!Advanced.LoadAutoSaveHistoryFrom(preferencesPath),"UI did not persist disabling auto-save.");var later=SyntheticReport();later.ScanTime="2031-01-01T00:00:00Z";window.TestAutoSaveReport(later);Check(Advanced.LoadFrom(historyPath).Count==1,"Disabled auto-save wrote a new summary.");window.UpdateLayout();window.Close();Check(!window.TestMonitorActive()&&window.TestMonitorCancellationRequested(),"Closing the window did not stop monitoring.");app.Shutdown();Advanced.HistoryPathOverride=null;Advanced.PreferencesPathOverride=null;
     note("PASS: WPF startup, synthetic report binding, automatic history setting reload/save, and close");
    }else if(mode=="html-fixture"){
     var html=Advanced.Html(SyntheticReport(),"Synthetic evidence only: <script>alert('fixture')</script>");Check(html.Contains("Synthetic HTML QA fixture")&&html.Contains("<details><summary>Full raw evidence — sensitive</summary>")&&!html.Contains("<script")&&html.Contains("&lt;script&gt;"),"Synthetic browser fixture failed HTML encoding/safety checks.");File.WriteAllText(Path.Combine(folder,"edge-print-fixture.html"),html,new System.Text.UTF8Encoding(false));note("PASS: synthetic HTML fixture written for Edge and print-preview validation");
    }else if(mode=="cancel-early"||mode=="cancel-late"){
     string stage=mode=="cancel-early"?"System inventory":"Crash dump inventory";using(var source=new CancellationTokenSource()){var progress=new CancelAtStage(source,stage);bool cancelled=false;try{Engine.Scan(1,progress,source.Token);}catch(OperationCanceledException){cancelled=true;}Check(progress.Triggered&&cancelled,"Scan did not stop at the requested "+mode+" checkpoint.");note("PASS: read-only scan cancellation at "+mode+" checkpoint");}
    }else if(mode=="icon-assets"){
     TestApplicationIcon(note);
    }else if(mode=="edition-boundary"){
     var methods=typeof(Advanced).GetMethods(System.Reflection.BindingFlags.Static|System.Reflection.BindingFlags.Public|System.Reflection.BindingFlags.NonPublic).Where(x=>x.Name.StartsWith("LocalAI",StringComparison.Ordinal)).ToArray();
     var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};Advanced.HistoryPathOverride=Path.Combine(folder,"edition-history.json");Advanced.PreferencesPathOverride=Path.Combine(folder,"edition-preferences.json");var window=new MainWindow();window.Show();window.UpdateLayout();
     var expected=new List<string>{"Overview","Findings","Evidence and modules","History","Troubleshoot","Monitor","WinDbg (experimental)","Updates"};
#if STORE_BUILD
     Check(new Report().Version=="3.2.0-preview.1"&&window.Title.StartsWith("SysHealth Pro 3.2.0-preview.1 |",StringComparison.Ordinal),"Community preview application/report version is not 3.2.0-preview.1.");
     Check(methods.Length==0,"Store binary contains an excluded inference method.");
     Check(!typeof(Advanced).Assembly.GetReferencedAssemblies().Any(x=>x.Name=="System.Net.Http"),"Store binary unexpectedly references the inference HTTP assembly.");
     string satellitePath=Path.Combine(Path.GetDirectoryName(typeof(Advanced).Assembly.Location),"fr","SysHealthPro.resources.dll");Check(File.Exists(satellitePath),"Community French satellite resource assembly is missing.");var resourceAssemblies=new[]{typeof(Advanced).Assembly,Assembly.LoadFrom(satellitePath)};Check(!resourceAssemblies.SelectMany(x=>x.GetManifestResourceNames()).Any(x=>x.IndexOf("Resources.Professional.Strings",StringComparison.OrdinalIgnoreCase)>=0),"Community executable or French satellite contains Professional-only resources.");
     string safetyText=window.TestSafetyText();Check(safetyText.IndexOf("certification is pending",StringComparison.OrdinalIgnoreCase)<0&&safetyText.IndexOf("certification pending",StringComparison.OrdinalIgnoreCase)<0,"Store safety text contains stale certification-pending messaging.");
#else
     Check(new Report().Version=="3.2.0-preview.1"&&window.Title.StartsWith("SysHealth Pro 3.2.0-preview.1 |",StringComparison.Ordinal),"Professional preview application/report version changed unexpectedly.");
     expected.Add("Ollama (experimental)");
     Check(methods.Any(x=>x.Name=="LocalAI")&&methods.Any(x=>x.Name=="LocalAIWithHandler"),"Professional inference methods missing.");
#endif
     expected.Add("Safety and limitations");Check(window.TestTabHeaders().SequenceEqual(expected),"Unexpected edition tab set.");window.TestDisplay(SyntheticReport());window.Close();app.Shutdown();Advanced.HistoryPathOverride=null;Advanced.PreferencesPathOverride=null;
#if STORE_BUILD
     note("PASS: Community preview has nine expected tabs, no inference methods/HTTP reference, and no Professional resources in the executable or French satellite.");
#else
     note("PASS: Professional edition retains ten expected tabs and experimental inference methods.");
#endif
#if !STORE_BUILD
    }else if(mode=="ai-unavailable"){
     if(LocalOllamaListening())note("SKIP: local Ollama endpoint is active; no test payload was sent.");else{Exception failure=null;try{Advanced.LocalAI("syshealth-phase2-test-model","Synthetic QA summary; no machine data.").GetAwaiter().GetResult();}catch(HttpRequestException ex){failure=ex;}catch(TaskCanceledException ex){failure=ex;}Check(failure!=null,"Local AI succeeded without a detected Ollama endpoint.");Check(Advanced.LocalAIError(failure).StartsWith("Local AI request failed:",StringComparison.Ordinal),"Unavailable Ollama error text missing.");note("PASS: unavailable Ollama path reports a local-service error using synthetic input");}
    }else if(mode=="ai-protocol"){
     TestLocalAIProtocol(note);
#endif
    }else if(mode=="scan"){
     var r=Engine.Scan(1,new Progress<string>(),CancellationToken.None);Check(r.OverallAssessment!=null&&r.Sections.ContainsKey("System inventory")&&r.Sections.ContainsKey("BIOS and firmware"),"Live runner scan did not complete");Check(r.Sections["System inventory"].Any(x=>x.ContainsKey("Class")),"No system inventory captured");note("PASS: live Windows diagnostic scan, "+r.Sections.Count+" sections; provider access and hardware vary");
     var html=Advanced.Html(r,"synthetic evidence");var share=Advanced.Share(r);Check(share.Length>0&&html.Contains("<details")&&html.Contains("default-src 'none'")&&html.Contains("<details><summary>Full raw evidence — sensitive</summary>")&&!html.Contains("<script"),"Export generation or HTML safety failed");var htmlPath=Path.Combine(folder,"test-report.html");File.WriteAllText(htmlPath,html);Check(File.ReadAllText(htmlPath)==html,"Interactive HTML export persistence failed");note("PASS: real scan report generation (HTML and minimized text)");
    }else throw new ArgumentException("Unknown integration test mode");
    return 0;
   }catch(Exception ex){try{File.AppendAllText(log,"FAIL: "+ex+Environment.NewLine);}catch{}return 1;}
  }
 }
}
