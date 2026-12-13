using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Text;
using System.Net;
#if !STORE_BUILD
using System.Net.Http;
#endif
using System.Threading.Tasks;
using System.Diagnostics;
using System.Security.Cryptography;
using System.Threading;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
namespace SysHealthPro {
 public sealed class Snapshot {
  public string Time {get;set;} public int Days {get;set;} public bool Elevated {get;set;} public string Status {get;set;}
  public Dictionary<string,string> Metrics {get;set;}=new Dictionary<string,string>();
  public int High {get;set;} public int Warning {get;set;} public bool Limited {get;set;}
 }
 public static class Advanced {
  public static JavaScriptSerializer Json(){return new JavaScriptSerializer{MaxJsonLength=16*1024*1024,RecursionLimit=100};}
  internal static string HistoryPathOverride;
  internal static string PreferencesPathOverride;
  internal static string FreezeGuardDataPathOverride;
  public static string HistoryPath {get{return HistoryPathOverride??Path.Combine(CurrentDataRoot(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData)),"summary-history.json");}}
  public static string PreferencesPath {get{return PreferencesPathOverride??Path.Combine(CurrentDataRoot(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData)),"preferences.json");}}
  public static string FreezeGuardDataPath {get{return FreezeGuardDataPathOverride??Path.Combine(CurrentDataRoot(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData)),"FreezeGuard");}}
  static bool IsPreviewBuild(){
#if PREVIEW_BUILD
   return true;
#else
   return false;
#endif
  }
  internal static bool PreviewBuildEnabled {get{return IsPreviewBuild();}}
  internal static string CurrentDataRoot(string localAppData){return DataRoot(localAppData,IsPreviewBuild(),IsProfessionalBuild());}
  static bool IsProfessionalBuild(){
#if STORE_BUILD
   return false;
#else
   return true;
#endif
  }
  internal static string DataRoot(string localAppData,bool previewBuild,bool professional){string root=Path.Combine(localAppData,"MaigaTechLab","SysHealthPro");return previewBuild?Path.Combine(root,"Preview-3.2",professional?"Professional":"Community"):root;}
  public static Snapshot Capture(Report r){
   var a=r.OverallAssessment??Assessment.Build(r);
   return new Snapshot{Time=r.ScanTime,Days=r.Days,Elevated=r.IsElevated,Status=a.Status,Metrics=a.Metrics.ToDictionary(x=>x.Label,x=>x.Value),High=a.Priorities.Count(x=>x.Severity=="High"),Warning=a.Priorities.Count(x=>x.Severity=="Warning"),Limited=r.Findings.Any(x=>(x.Evidence??"").IndexOf("collection limit",StringComparison.OrdinalIgnoreCase)>=0)};
  }
  public static List<Snapshot> Load(){return LoadFrom(HistoryPath);}
  internal static List<Snapshot> LoadFrom(string path){if(!File.Exists(path))return new List<Snapshot>();if(new FileInfo(path).Length>1024*1024)throw new IOException("History exceeds size limit.");return (Json().Deserialize<List<Snapshot>>(File.ReadAllText(path))??new List<Snapshot>()).Where(x=>x!=null&&x.Metrics!=null).Take(50).ToList();}
  public static void Save(Snapshot s){SaveTo(s,HistoryPath);}
  static string MutexName(string path){string full=Path.GetFullPath(path).ToUpperInvariant();using(var sha=SHA256.Create())return "Local\\SysHealthPro-"+BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(full))).Replace("-","");}
  static Mutex FileMutex(string path){return new Mutex(false,MutexName(path));}
  static bool Acquire(Mutex mutex){try{return mutex.WaitOne(TimeSpan.FromSeconds(30));}catch(AbandonedMutexException){return true;}}
  static void ReplaceWithRetry(string tmp,string full){IOException failure=null;for(int attempt=0;attempt<5;attempt++){try{File.Replace(tmp,full,null);return;}catch(IOException ex){failure=ex;if(!File.Exists(tmp)||!File.Exists(full)||attempt==4)break;Thread.Sleep(40*(attempt+1));}}throw failure??new IOException("Could not atomically replace the history file.");}
  static void AtomicWrite(string path,string content){string full=Path.GetFullPath(path);Directory.CreateDirectory(Path.GetDirectoryName(full));string tmp=full+"."+Guid.NewGuid().ToString("N")+".tmp";try{File.WriteAllText(tmp,content,new UTF8Encoding(false));if(File.Exists(full))ReplaceWithRetry(tmp,full);else File.Move(tmp,full);}finally{if(File.Exists(tmp))File.Delete(tmp);}}
  internal static void SaveTo(Snapshot s,string path){using(var mutex=FileMutex(path)){bool acquired=false;try{acquired=Acquire(mutex);if(!acquired)throw new IOException("Timed out waiting to update scan history.");var entries=LoadFrom(path);entries.RemoveAll(x=>x.Time==s.Time);entries.Insert(0,s);AtomicWrite(path,Json().Serialize(entries.Take(50)));}finally{if(acquired)mutex.ReleaseMutex();}}}
  public static bool LoadAutoSaveHistory(){return LoadAutoSaveHistoryFrom(PreferencesPath);}
  internal static bool LoadAutoSaveHistoryFrom(string path){if(!File.Exists(path))return false;try{var obj=Json().Deserialize<Dictionary<string,object>>(File.ReadAllText(path));object value;bool enabled;return obj!=null&&obj.TryGetValue("saveHistoryAutomatically",out value)&&bool.TryParse(Convert.ToString(value,CultureInfo.InvariantCulture),out enabled)&&enabled;}catch{return false;}}
  public static void SaveAutoSaveHistory(bool enabled){SaveAutoSaveHistoryTo(enabled,PreferencesPath);}
  public static string LoadLanguagePreference(){return LoadLanguagePreferenceFrom(PreferencesPath);}
  internal static string LoadLanguagePreferenceFrom(string path){if(!File.Exists(path))return "system";try{var obj=Json().Deserialize<Dictionary<string,object>>(File.ReadAllText(path));object value;return obj!=null&&obj.TryGetValue("language",out value)?Localization.NormalizePreference(Convert.ToString(value,CultureInfo.InvariantCulture)):"system";}catch{return "system";}}
  public static void SaveLanguagePreference(string preference){SaveLanguagePreferenceTo(preference,PreferencesPath);}
  internal static void SaveLanguagePreferenceTo(string preference,string path){SavePreference(path,"language",Localization.NormalizePreference(preference));}
  internal static void SaveAutoSaveHistoryTo(bool enabled,string path){SavePreference(path,"saveHistoryAutomatically",enabled);}
  static Dictionary<string,object> ReadPreferencesForUpdate(string path){if(!File.Exists(path))return new Dictionary<string,object>(StringComparer.Ordinal);if(new FileInfo(path).Length>1024*1024)throw new IOException("Preferences exceed size limit.");var values=Json().Deserialize<Dictionary<string,object>>(File.ReadAllText(path));if(values==null)throw new InvalidDataException("Preferences are not a JSON object; the file was preserved.");return values;}
  static void SavePreference(string path,string key,object value){using(var mutex=FileMutex(path)){bool acquired=false;try{acquired=Acquire(mutex);if(!acquired)throw new IOException("Timed out waiting to update preferences.");var values=ReadPreferencesForUpdate(path);values[key]=value;AtomicWrite(path,Json().Serialize(values));}finally{if(acquired)mutex.ReleaseMutex();}}}
  public static string Compare(Snapshot old,Snapshot current){var b=new StringBuilder();b.AppendLine(Localization.Format("CompareBaselineLine",Localization.PresentTimestamp(old.Time),old.Days));b.AppendLine(Localization.Format("CompareCurrentLine",Localization.PresentTimestamp(current.Time),current.Days));b.AppendLine(Localization.Format("CompareAssessmentLine",Localization.Present(old.Status),Localization.Present(current.Status)));bool comparable=old.Days==current.Days&&old.Elevated==current.Elevated&&!old.Limited&&!current.Limited;b.AppendLine(Localization.Get(comparable?"CompareComparable":"CompareSuppressed"));foreach(var k in old.Metrics.Keys.Union(current.Metrics.Keys)){string x,y;old.Metrics.TryGetValue(k,out x);current.Metrics.TryGetValue(k,out y);int n,m;string delta=comparable&&(k=="WHEA records"||k=="Unexpected restarts"||k=="Bugcheck records"||k=="WER distinct report IDs")&&int.TryParse(x,out n)&&int.TryParse(y,out m)?Localization.Format("CompareDelta",(m-n).ToString("+0;-0;0",CultureInfo.InvariantCulture)):"";b.AppendLine(Localization.Format("CompareMetricLine",Localization.Present(k),Localization.Present(x??"Unknown"),Localization.Present(y??"Unknown"),delta));}return b.ToString();}
  static string H(string v){return WebUtility.HtmlEncode(v??"");}
  static string MetricValue(Assessment a,string key){return a.Metrics.FirstOrDefault(m=>m.Label==key)?.Value??"Unknown";}
  public static string Share(Report r){
   // Allowlisted values only. Never include raw messages, paths, timestamps, names, identifiers or arbitrary evidence strings.
   var a=r.OverallAssessment??Assessment.Build(r);var b=new StringBuilder(Localization.Get("ShareTitle")).AppendLine();
   b.AppendLine(Localization.Format("ShareLookback",r.Days));b.AppendLine(Localization.Format("ShareAssessment",Localization.Present(a.Status)));
   foreach(var key in new[]{"WHEA records","Unexpected restarts","Bugcheck records","WER distinct report IDs"}){int n;var v=MetricValue(a,key);b.AppendLine(Localization.Present(key)+": "+(int.TryParse(v,out n)&&n>=0?n.ToString(CultureInfo.InvariantCulture):Localization.Get("ValueUnknown")));}
   b.AppendLine(Localization.Format("ShareHigh",a.Priorities.Count(x=>x.Severity=="High")));b.AppendLine(Localization.Format("ShareWarning",a.Priorities.Count(x=>x.Severity=="Warning")));
   b.AppendLine(Localization.Format("ShareParity",a.ProcessorIds.Sum(x=>x.Count)));b.AppendLine(Localization.Format("ShareWer",a.WerRecords));
   foreach(var code in a.CrashCodes){var m=Regex.Match(code.Label??"",@"^0x[0-9a-fA-F]{1,8}\b");if(m.Success)b.AppendLine(Localization.Format("ShareBugcheck",m.Value,code.Count));}
   b.AppendLine(Localization.Get("ShareDisclaimer"));
   return b.ToString();
  }
  public static string Html(Report r,string raw){
   var a=r.OverallAssessment??Assessment.Build(r);var b=new StringBuilder("<!doctype html><html lang='").Append(H(Localization.UiCulture.Name)).Append("'><meta charset='utf-8'><meta name='viewport' content='width=device-width,initial-scale=1'><meta http-equiv='Content-Security-Policy' content=\"default-src 'none'; style-src 'unsafe-inline'\"><title>").Append(H(Localization.Get("ReportHtmlTitle"))).Append("</title><style>body{font:16px system-ui;color:#14253a;background:#f3f6fa;max-width:1100px;margin:30px auto;padding:16px}article,details{background:white;border:1px solid #d6e0eb;border-radius:8px;padding:16px;margin:10px 0}h1,h2{margin:.4em 0}.tiles{display:grid;grid-template-columns:repeat(auto-fit,minmax(220px,1fr));gap:8px}strong{display:block;font-size:1.4em}small{color:#475569}pre{white-space:pre-wrap;overflow-wrap:anywhere}summary{cursor:pointer;font-weight:bold}meter{width:100%} .High{border-left:5px solid #b91c1c}.Warning{border-left:5px solid #b45309}@media print{article,details{break-inside:avoid;page-break-inside:avoid}h2{break-after:avoid;page-break-after:avoid}}</style>");
   b.Append("<h1>").Append(H(Localization.Get("ReportHeading"))).Append("</h1><p>").Append(H(Localization.PresentTimestamp(r.ScanTime))).Append(" · ").Append(r.Days).Append(" ").Append(H(Localization.Get("Lookback"))).Append("</p><article><h2>").Append(H(Localization.Present(a.Status))).Append("</h2>").Append(H(Localization.Present(a.Explanation))).Append("</article><div class='tiles'>");
   foreach(var m in a.Metrics)b.Append("<article>").Append(H(Localization.Present(m.Label))).Append("<strong>").Append(H(Localization.Present(m.Value))).Append("</strong><small>").Append(H(Localization.Present(m.Note))).Append("</small></article>");
   b.Append("</div><h2>").Append(H(Localization.Get("ReportPrioritiesHtml"))).Append("</h2>");foreach(var f in a.Priorities)b.Append("<article class='").Append(H(f.Severity)).Append("'><b>").Append(H(Localization.Get("SeverityCode"+f.Severity)+" | "+Localization.Present(f.Area))).Append("</b><p>").Append(H(Localization.Present(f.Evidence))).Append("</p><p>").Append(H(Localization.Present(f.Action))).Append("</p></article>");
   foreach(var group in new[]{new KeyValuePair<string,List<CountRow>>(Localization.Get("ReportApic"),a.ProcessorIds),new KeyValuePair<string,List<CountRow>>(Localization.Get("ReportWheaDays"),a.DailyWhea),new KeyValuePair<string,List<CountRow>>(Localization.Get("ReportBugchecks"),a.CrashCodes),new KeyValuePair<string,List<CountRow>>(Localization.Get("ReportWerCodes"),a.WerCodes)}){b.Append("<details open><summary>").Append(H(group.Key)).Append("</summary>");int max=Math.Max(1,group.Value.Select(x=>x.Count).DefaultIfEmpty(0).Max());foreach(var x in group.Value)b.Append("<p>").Append(H(x.Label)).Append(" — ").Append(x.Count).Append("<br><meter min='0' max='").Append(max).Append("' value='").Append(x.Count).Append("'></meter></p>");b.Append("</details>");}
   return b.Append("<details><summary>").Append(H(Localization.Get("ReportFullEvidence"))).Append("</summary><pre>").Append(H(raw)).Append("</pre></details></html>").ToString();
  }
  public static string ParseDebugger(string text){var b=new StringBuilder(Localization.Get("DebuggerDisclaimer")).AppendLine();foreach(var key in new[]{"BUGCHECK_CODE","MODULE_NAME","IMAGE_NAME","FAILURE_BUCKET_ID","PROCESS_NAME","SYMBOL_NAME"}){var m=Regex.Match(text,@"(?im)^\s*"+key+@":\s*([^\r\n]+)");if(m.Success)b.AppendLine(key+": "+m.Groups[1].Value.Trim());}return b.ToString();}
  public static string ReadUpdates(){
   object session=null,searcher=null,result=null,updates=null;
   try{session=Activator.CreateInstance(Type.GetTypeFromProgID("Microsoft.Update.Session",true));dynamic s=session;searcher=s.CreateUpdateSearcher();dynamic q=searcher;q.Online=true;q.CanAutomaticallyUpgradeService=false;result=q.Search("IsInstalled=0 and IsHidden=0");dynamic r=result;updates=r.Updates;dynamic u=updates;int count=u.Count;var b=new StringBuilder(Localization.Format("UpdatesResultCode",Convert.ToString(r.ResultCode,CultureInfo.InvariantCulture))).AppendLine().AppendLine(Localization.Format("UpdatesReturned",count));for(int i=0;i<Math.Min(count,100);i++){object item=null;try{item=u.Item(i);dynamic d=item;b.AppendLine((string)d.Title);}finally{if(item!=null&&Marshal.IsComObject(item))Marshal.ReleaseComObject(item);}}if(count>100)b.AppendLine(Localization.Get("UpdatesDisplayCap"));return b.AppendLine(Localization.Get("UpdatesNotInstalled")).ToString();}
   finally{foreach(var o in new[]{updates,result,searcher,session})if(o!=null&&Marshal.IsComObject(o))Marshal.ReleaseComObject(o);}
  }
#if !STORE_BUILD
  const string LocalAIEndpoint="http://127.0.0.1:11434/api/generate";
  public static Task<string> LocalAI(string model,string summary){return LocalAI(model,summary,CancellationToken.None);}
  public static async Task<string> LocalAI(string model,string summary,CancellationToken cancellationToken){
   using(var handler=new HttpClientHandler{AllowAutoRedirect=false,UseProxy=false})using(var client=new HttpClient(handler)){client.Timeout=TimeSpan.FromSeconds(90);client.MaxResponseContentBufferSize=1024*1024;return await LocalAIWithClient(model,summary,cancellationToken,client);}
  }
  internal static async Task<string> LocalAIWithHandler(string model,string summary,CancellationToken cancellationToken,HttpMessageHandler handler,TimeSpan timeout){
   using(var client=new HttpClient(handler)){client.Timeout=timeout;client.MaxResponseContentBufferSize=1024*1024;return await LocalAIWithClient(model,summary,cancellationToken,client);}
  }
  static async Task<string> LocalAIWithClient(string model,string summary,CancellationToken cancellationToken,HttpClient client){
   if(!Regex.IsMatch(model??@"",@"^[A-Za-z0-9][A-Za-z0-9._:/-]{0,100}$"))throw new ArgumentException("Enter an installed Ollama model name.");cancellationToken.ThrowIfCancellationRequested();
   var payload=Json().Serialize(new{model=model,stream=false,prompt=Localization.Get("LocalAIPrompt")+"\n"+(summary??""),options=new{num_predict=600}});
   using(var body=new StringContent(payload,Encoding.UTF8,"application/json"))using(var response=await client.PostAsync(LocalAIEndpoint,body,cancellationToken)){response.EnsureSuccessStatusCode();var content=await response.Content.ReadAsStringAsync();cancellationToken.ThrowIfCancellationRequested();Dictionary<string,object> obj;try{obj=Json().Deserialize<Dictionary<string,object>>(content);}catch(Exception ex) when(ex is InvalidOperationException||ex is ArgumentException||ex is FormatException){throw new InvalidDataException("The local AI service returned malformed JSON.",ex);}object value;if(obj==null||!obj.TryGetValue("response",out value)||!(value is string)||string.IsNullOrWhiteSpace((string)value))throw new InvalidDataException("The local AI response did not contain usable text.");return (string)value;}
  }
  internal static string LocalAIError(Exception ex){if(ex is InvalidDataException)return Localization.Get("LocalAIInvalidResponse");if(ex is HttpRequestException)return Localization.Get("LocalAIRequestFailed");if(ex is TaskCanceledException)return Localization.Get("LocalAITimedOutError");if(ex is OperationCanceledException)return Localization.Get("LocalAIRequestCanceled");if(ex is ArgumentException)return Localization.Get("LocalAIEnterModel");return Localization.Get("LocalAIUnavailable");}
#endif
  internal static string CpuLoadText(IEnumerable<int> values){var valid=(values??Enumerable.Empty<int>()).Where(x=>x>=0&&x<=100).ToList();return valid.Count==0?"Unknown / unavailable":Math.Round(valid.Average()).ToString("F0",CultureInfo.InvariantCulture)+"%";}
  internal static string RamUsageText(double? freeKB,double? totalKB){if(!freeKB.HasValue||!totalKB.HasValue||double.IsNaN(freeKB.Value)||double.IsNaN(totalKB.Value)||double.IsInfinity(freeKB.Value)||double.IsInfinity(totalKB.Value)||freeKB.Value<0||totalKB.Value<=0||freeKB.Value>totalKB.Value)return "Unknown / unavailable";double used=100*(1-freeKB.Value/totalKB.Value);return double.IsNaN(used)||double.IsInfinity(used)||used<0||used>100?"Unknown / unavailable":used.ToString("F1",Localization.UiCulture)+"%";}
  internal static string TemperatureText(object value){double n;if(value==null||!double.TryParse(Convert.ToString(value,CultureInfo.InvariantCulture),NumberStyles.Float,CultureInfo.InvariantCulture,out n)||double.IsNaN(n)||double.IsInfinity(n)||n<0||n>255)return "Unknown / unavailable";return n.ToString("F0",CultureInfo.InvariantCulture)+" °C";}
  internal static async Task<string> SampleAsync(CancellationToken token){token.ThrowIfCancellationRequested();var values=await FreezeGuardWindowsProviderSet.SampleMonitorAsync(token).ConfigureAwait(false);token.ThrowIfCancellationRequested();var providers=values.ToDictionary(x=>x.ProviderKey??"",StringComparer.Ordinal);FreezeGuardProviderSample cpu,memory,ssd;providers.TryGetValue("cpu",out cpu);providers.TryGetValue("memory",out memory);providers.TryGetValue("ssd",out ssd);var b=new StringBuilder(Localization.PresentTimestamp(DateTimeOffset.UtcNow.ToString("o",CultureInfo.InvariantCulture))+"\n");double? cpuValue=MonitorMetric(cpu,"cpu.utilization.percent");b.AppendLine(Localization.Format("MonitorCpuLoad",cpuValue.HasValue?cpuValue.Value.ToString("F0",Localization.UiCulture)+"%":Localization.Get("ValueUnknownUnavailable")));if(cpu==null||cpu.State!=FreezeGuardCodes.Confirmed)b.AppendLine(Localization.Format("MonitorCpuProvider",FreezeGuardLocalization.Coverage(cpu==null?FreezeGuardCodes.Unknown:cpu.State)));double? used=MonitorMetric(memory,"memory.physical.used.bytes"),total=MonitorMetric(memory,"memory.physical.total.bytes");string ram="Unknown / unavailable";if(used.HasValue&&total.HasValue&&total.Value>0&&used.Value<=total.Value)ram=(100.0*used.Value/total.Value).ToString("F1",Localization.UiCulture)+"%";b.AppendLine(Localization.Format("MonitorRamUsed",Localization.Present(ram)));if(memory==null||memory.State!=FreezeGuardCodes.Confirmed)b.AppendLine(Localization.Format("MonitorRamProvider",FreezeGuardLocalization.Coverage(memory==null?FreezeGuardCodes.Unknown:memory.State)));var temperatures=(ssd==null?new List<double>():ssd.TemperaturesCelsius??new List<double>()).Where(x=>x>=0&&x<=200).ToList();if(temperatures.Count>0){foreach(double value in temperatures)b.AppendLine(Localization.Format("MonitorStorageTemperature",value.ToString("F0",Localization.UiCulture)+" °C"));}else if(MonitorMetric(ssd,"ssd.temperature.celsius").HasValue){double value=MonitorMetric(ssd,"ssd.temperature.celsius").Value;if(value>=0&&value<=200)b.AppendLine(Localization.Format("MonitorStorageTemperature",value.ToString("F0",Localization.UiCulture)+" °C"));}else{b.AppendLine(Localization.Get("MonitorSsdUnknown"));if(ssd==null||ssd.State!=FreezeGuardCodes.Confirmed)b.AppendLine(Localization.Format("MonitorStorageTemperatureUnavailable",FreezeGuardLocalization.Coverage(ssd==null?FreezeGuardCodes.Unknown:ssd.State)));}return b.AppendLine(Localization.Get("MonitorTemperaturesNotMeasured")).ToString();}
  static double? MonitorMetric(FreezeGuardProviderSample sample,string key){double? value;if(sample==null||sample.Metrics==null||!sample.Metrics.TryGetValue(key,out value)||!value.HasValue||double.IsNaN(value.Value)||double.IsInfinity(value.Value))return null;return value;}
  public static void SelfTest(){
   string root=DataRoot(Path.Combine(Path.GetTempPath(),"syshealth-isolation-fixture"),false,false);string community=DataRoot(Path.Combine(Path.GetTempPath(),"syshealth-isolation-fixture"),true,false);string professional=DataRoot(Path.Combine(Path.GetTempPath(),"syshealth-isolation-fixture"),true,true);if(root==community||root==professional||community==professional||!community.Contains("Preview-3.2")||!professional.Contains("Preview-3.2"))throw new Exception("Preview persistence is not isolated from production and edition-specific data.");
   var r=new Report{Computer="SECRET-HOST",ScanTime="\"<img src=x onerror=alert(1)>"};r.Add("Test <script>","High","SECRET-PATH <script>alert(1)</script>","Test & review");r.OverallAssessment=Assessment.Build(r);var html=Html(r,"<script>alert(1)</script>");if(Share(r).Contains("SECRET")||html.Contains("<script")||html.Contains("<img")||!html.Contains("&lt;script&gt;")||!html.Contains("&lt;img src=x onerror=alert(1)&gt;"))throw new Exception("Privacy/HTML encoding regression failed");
   foreach(var value in new[]{"=1+1","+1","-1","@SUM(A1:A2)"," \t=HYPERLINK(\"https://example.invalid\")"})if(!MainWindow.Csv(value).StartsWith("\"'",StringComparison.Ordinal))throw new Exception("CSV formula-injection regression failed");if(MainWindow.Csv("safe,\"text\"")!="\"safe,\"\"text\"\"\"")throw new Exception("CSV quoting regression failed");
   if(CpuLoadText(null)!="Unknown / unavailable"||CpuLoadText(new[]{-1,101})!="Unknown / unavailable"||CpuLoadText(new[]{0})!="0%")throw new Exception("CPU monitor missing/invalid data regression failed");
   if(RamUsageText(null,0)!="Unknown / unavailable"||RamUsageText(200,100)!="Unknown / unavailable"||RamUsageText(-1,100)!="Unknown / unavailable"||RamUsageText(50,100)!="50.0%")throw new Exception("RAM monitor missing/invalid data regression failed");
   if(TemperatureText(null)!="Unknown / unavailable"||TemperatureText("bad")!="Unknown / unavailable"||TemperatureText(-1)!="Unknown / unavailable"||TemperatureText(42)!="42 °C")throw new Exception("Storage temperature missing/invalid data regression failed");
   if(!ParseDebugger("MODULE_NAME: demo").Contains("demo"))throw new Exception("Debugger parser failed");using(var c=new CancellationTokenSource()){c.Cancel();bool cancelled=false;try{SampleAsync(c.Token).GetAwaiter().GetResult();}catch(OperationCanceledException){cancelled=true;}if(!cancelled)throw new Exception("Cancelled monitor sampling must stop immediately.");}var a=Capture(r);var b=Capture(r);b.Days=a.Days+1;if(!Compare(a,b).Contains("deltas suppressed"))throw new Exception("Comparison guard failed");
#if !STORE_BUILD
   if(LocalAIError(new InvalidOperationException("synthetic unavailable"))!="Local AI unavailable. Verify Ollama is running and the selected local model is available."||LocalAIError(new TaskCanceledException()).IndexOf("timed out",StringComparison.OrdinalIgnoreCase)<0)throw new Exception("Local AI unavailable message regression failed.");
#endif
  }
 }
}
