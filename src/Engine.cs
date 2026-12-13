using System;
using System.Collections.Generic;
using System.Diagnostics.Eventing.Reader;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Management;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Security.Principal;
using System.Xml;
using System.Xml.Linq;

namespace SysHealthPro {
 public sealed class Finding {
  public string Area {get;set;} public string Severity {get;set;} public string Evidence {get;set;} public string Action {get;set;}
 }
 public sealed class Report {
#if PREVIEW_BUILD
  public string Version {get;set;} = "3.2.0-preview.2";
#elif STORE_BUILD
  public string Version {get;set;} = "3.1.2";
#else
  public string Version {get;set;} = "3.2.0-preview.2";
#endif
  public string Computer {get;set;} = Environment.MachineName;
  public string ScanTime {get;set;} = DateTimeOffset.Now.ToString("o");
  public int Days {get;set;}
  public Assessment OverallAssessment {get;set;}
  public bool IsElevated {get;set;}
  public List<Finding> Findings {get;set;} = new List<Finding>();
  public Dictionary<string,List<Dictionary<string,object>>> Sections {get;set;} = new Dictionary<string,List<Dictionary<string,object>>>();
  public string[] Limitations {get;set;} = new[] {"Read-only snapshot; no repair or file-content validation.","Missing counters are unknown, not zero. Storage provider support varies.","CHKDSK English and French summaries are parsed; unsupported or incomplete output remains unknown. Zero bad sectors is not a full SSD health test.","Events are selected and capped; structured fields are allowlisted and provider/version-specific. Raw messages may remain in the Windows display language. Absence is not proof of health; timestamps do not prove causation.","Crash dumps are inventoried, not analyzed. No stress or memory test is run."};
  public void Add(string area,string severity,string evidence,string action) { Findings.Add(new Finding{Area=area,Severity=severity,Evidence=evidence,Action=action}); }
 }
 public sealed class CheckResult {
   public string ParseState {get;set;}="Unknown"; public string ParserLanguage {get;set;}="Unknown"; public string Volume {get;set;}="Unknown"; public string Status {get;set;}="Unknown";
   public bool? BitmapCorrected {get;set;} public bool? NoFurtherAction {get;set;} public bool? SurfaceStagesReported {get;set;} public bool? SurfaceTestCompleted {get;set;} public string SurfaceTestState {get;set;}="Unknown";
   public Dictionary<string,string> FieldStates {get;set;}=new Dictionary<string,string>(StringComparer.Ordinal);
  public long? FileRecords {get;set;} public long? BadFileRecords {get;set;} public long? OrphansRecovered {get;set;} public long? BadSectorKB {get;set;} public long? UnusedSecurityDescriptors {get;set;} public long? TotalKB {get;set;} public long? AvailableKB {get;set;}
 }
 public sealed class EventAnalysis {
  public string Provider {get;set;}="Unknown"; public string Channel {get;set;}="Unknown"; public int? EventId {get;set;} public int? Version {get;set;}
  public string Key {get;set;}="Unknown"; public string State {get;set;}="Unknown"; public string Source {get;set;}="Structured";
  public Dictionary<string,string> Fields {get;set;}=new Dictionary<string,string>(StringComparer.Ordinal);
  public Dictionary<string,string> FieldStates {get;set;}=new Dictionary<string,string>(StringComparer.Ordinal);
 }
 public static class Engine {
  const string Storage = @"root\Microsoft\Windows\Storage", Cim = @"root\cimv2";
  static readonly Regex SystemProviders = new Regex(@"(^disk$|nvme|storahci|storport|iastor|ntfs|whea|^display$|microsoft-windows-display|nvlddmkm|igfx|amdkmdag|kernel-power|bugcheck|wer-systemerrorreporting|memorydiagnostics-results|^eventlog$|microsoft-windows-eventlog)",RegexOptions.IgnoreCase);
  static bool Has(string s,string pattern) { return Regex.IsMatch(s??"",pattern,RegexOptions.IgnoreCase|RegexOptions.Multiline); }
  static string NormalizeDiagnosticText(string value) {
   if(value==null)return string.Empty;var decomposed=value.Normalize(NormalizationForm.FormD);var b=new StringBuilder(decomposed.Length);foreach(char c in decomposed)if(CharUnicodeInfo.GetUnicodeCategory(c)!=UnicodeCategory.NonSpacingMark)b.Append(c);
   return b.ToString().Replace('\u2019','\'').Replace('\u2018','\'').Replace('\u00a0',' ').Replace('\u202f',' ').ToLowerInvariant().Replace("œ","oe").Replace("æ","ae");
  }
  static bool TryParseGroupedInteger(string raw,out long value) {
   value=0;if(string.IsNullOrWhiteSpace(raw))return false;string s=raw.Trim().TrimEnd('.').Trim();if(s.Length==0||s.Any(c=>(c<'0'||c>'9')&&c!=','&&c!='.'&&c!=' '&&c!='\u00a0'&&c!='\u202f'))return false;
   string separator=null;var groups=new List<string>();var current=new StringBuilder();foreach(char c in s){if(c>='0'&&c<='9'){current.Append(c);continue;}string kind=(c==','?"comma":c=='.'?"dot":"space");if(separator==null)separator=kind;else if(separator!=kind)return false;groups.Add(current.ToString());current.Clear();}groups.Add(current.ToString());
   if(separator==null)return long.TryParse(groups[0],NumberStyles.None,CultureInfo.InvariantCulture,out value);
   if(groups.Count<2||groups[0].Length<1||groups[0].Length>3||groups.Skip(1).Any(g=>g.Length!=3))return false;return long.TryParse(string.Concat(groups),NumberStyles.None,CultureInfo.InvariantCulture,out value);
  }
  static string MapCheckNumberLabel(string rest) {
   string s=NormalizeDiagnosticText(rest);s=Regex.Replace(s,@"^(?:kb|kib|ko)\s+",string.Empty);
   if(s.Contains("bad file records processed")||s.Contains("bad file records traite")||s.Contains("enregistrements de fichiers incorrects traite"))return "BadFileRecords";
   if(s.Contains("unindexed files recovered")||s.Contains("fichiers non indexes recuperes")||s.Contains("fichiers sans index recuperes"))return "OrphansRecovered";
   if(s.Contains("in bad sectors")||s.Contains("dans les secteurs defectueux")||s.Contains("dans des secteurs defectueux"))return "BadSectorKB";
   if(s.Contains("unused security descriptors")||s.Contains("descripteurs de securite inutilises"))return "UnusedSecurityDescriptors";
   if(s.Contains("file records processed")||s.Contains("enregistrements de fichiers traites"))return "FileRecords";
   if(s.Contains("total disk space")||s.Contains("espace disque au total")||s.Contains("espace disque total"))return "TotalKB";
   if(s.Contains("available on disk")||s.Contains("disponible sur le disque")||s.Contains("disponibles sur le disque")||s.Contains("disponible sur le volume")||s.Contains("disponibles sur le volume"))return "AvailableKB";
   return null;
  }
  static long? GetCheckNumber(CheckResult r,string field) {switch(field){case "FileRecords":return r.FileRecords;case "BadFileRecords":return r.BadFileRecords;case "OrphansRecovered":return r.OrphansRecovered;case "BadSectorKB":return r.BadSectorKB;case "UnusedSecurityDescriptors":return r.UnusedSecurityDescriptors;case "TotalKB":return r.TotalKB;case "AvailableKB":return r.AvailableKB;default:return null;}}
  static void SetCheckNumber(CheckResult r,string field,long? value) {switch(field){case "FileRecords":r.FileRecords=value;break;case "BadFileRecords":r.BadFileRecords=value;break;case "OrphansRecovered":r.OrphansRecovered=value;break;case "BadSectorKB":r.BadSectorKB=value;break;case "UnusedSecurityDescriptors":r.UnusedSecurityDescriptors=value;break;case "TotalKB":r.TotalKB=value;break;case "AvailableKB":r.AvailableKB=value;break;}}
  static void ReadCheckNumber(CheckResult r,string field,string raw) {
   long value;if(!TryParseGroupedInteger(raw,out value)){r.FieldStates[field]="Ambiguous";SetCheckNumber(r,field,null);return;}
   long? previous=GetCheckNumber(r,field);if(previous.HasValue&&previous.Value!=value){r.FieldStates[field]="Ambiguous";SetCheckNumber(r,field,null);return;}
   if(r.FieldStates.ContainsKey(field)&&r.FieldStates[field]=="Ambiguous")return;SetCheckNumber(r,field,value);r.FieldStates[field]="Confirmed";
  }
  public static CheckResult ParseCheck(string s) {
   s=s??string.Empty;var result=new CheckResult();string normalized=NormalizeDiagnosticText(s);
   Match volume=Regex.Match(normalized,@"(?im)^\s*(?:checking file system on|verification du systeme de fichiers sur)\s+(?<volume>[a-z]:|\\\\\?\\volume\{[0-9a-f-]{36}\})");
   if(volume.Success){result.Volume=volume.Groups["volume"].Value.ToUpperInvariant();result.FieldStates["Volume"]="Confirmed";}else result.FieldStates["Volume"]="Unknown";
   bool englishCue=Regex.IsMatch(normalized,@"checking file system on|windows has scanned the file system|file records processed|kb in bad sectors|no further action is required|correcting errors in the volume bitmap");
   bool frenchCue=Regex.IsMatch(normalized,@"verification du systeme de fichiers sur|windows a analyse le systeme de fichiers|enregistrements de fichiers traites|ko dans (?:les|des) secteurs defectueux|aucune autre action n'est requise|correction des erreurs.*bitmap");
   result.ParserLanguage=englishCue&&frenchCue?"Mixed":englishCue?"English":frenchCue?"French":"Unknown";
   bool noProblems=Regex.IsMatch(normalized,@"windows has (?:scanned|checked) the file system and found no (?:problems|errors)|no problems were found|windows a (?:analyse|verifie) le systeme de fichiers et n'a (?:trouve|detecte) aucun (?:probleme|erreur)|aucune erreur n'a ete trouvee");
   bool corrections=Regex.IsMatch(normalized,@"windows has made corrections to the file system|windows a (?:apporte|effectue) des corrections (?:au|sur le) systeme de fichiers|corrections? ont ete apportees au systeme de fichiers");
   bool problems=Regex.IsMatch(normalized,@"windows has (?:found (?:problems|errors) in the file system|scanned the file system and found problems)|windows a (?:trouve|detecte) des (?:problemes|erreurs) dans le systeme de fichiers|windows a analyse le systeme de fichiers et a (?:trouve|detecte) des (?:problemes|erreurs)");
   bool summaryConflict=noProblems&&(corrections||problems);result.Status=summaryConflict?"Unknown":corrections?"Corrections reported":problems?"Problems reported":noProblems?"No problems reported":"Unknown";
   result.FieldStates["Status"]=summaryConflict?"Ambiguous":noProblems||corrections||problems?"Confirmed":"Unknown";
   bool bitmap=Regex.IsMatch(normalized,@"correcting errors in the volume bitmap|correction des erreurs (?:dans|de) (?:la )?(?:bitmap|carte bitmap|carte d'allocation) du volume");if(bitmap){result.BitmapCorrected=true;result.FieldStates["BitmapCorrected"]="Confirmed";}else result.FieldStates["BitmapCorrected"]="Unknown";
   bool noAction=Regex.IsMatch(normalized,@"no further action is required|aucune autre action n'est requise");if(noAction){result.NoFurtherAction=true;result.FieldStates["NoFurtherAction"]="Confirmed";}else result.FieldStates["NoFurtherAction"]="Unknown";
   var lines=s.Replace("\r",string.Empty).Split('\n');var numberLine=new Regex(@"^\s*(?:(?:cleaning up|nettoyage de)\s+)?(?<number>\d(?:[\d,.\s\u00a0\u202f]*\d)?)\s+(?<rest>.+?)\s*$",RegexOptions.CultureInvariant|RegexOptions.IgnoreCase);
   foreach(string line in lines){var match=numberLine.Match(line);if(!match.Success)continue;string field=MapCheckNumberLabel(match.Groups["rest"].Value);if(field!=null)ReadCheckNumber(result,field,match.Groups["number"].Value);}
   foreach(string field in new[]{"FileRecords","BadFileRecords","OrphansRecovered","BadSectorKB","UnusedSecurityDescriptors","TotalKB","AvailableKB"})if(!result.FieldStates.ContainsKey(field))result.FieldStates[field]="Unknown";
   if(noProblems&&((result.BadSectorKB.HasValue&&result.BadSectorKB.Value>0)||(result.BadFileRecords.HasValue&&result.BadFileRecords.Value>0))){result.Status="Unknown";result.FieldStates["Status"]="Ambiguous";}
   bool stage4=Regex.IsMatch(normalized,@"(?:stage|etape)\s+4\s*:");bool stage5=Regex.IsMatch(normalized,@"(?:stage|etape)\s+5\s*:");bool complete4=Regex.IsMatch(normalized,@"(?:stage|etape)\s+4\s*:[^\r\n]*100\s*%\s*(?:completed|complete|termine|acheve)");bool complete5=Regex.IsMatch(normalized,@"(?:stage|etape)\s+5\s*:[^\r\n]*100\s*%\s*(?:completed|complete|termine|acheve)");
   result.SurfaceStagesReported=stage4&&stage5?(bool?)true:null;result.SurfaceTestCompleted=complete4&&complete5?(bool?)true:null;result.SurfaceTestState=complete4&&complete5?"Confirmed":stage4||stage5?"Incomplete":"Unknown";result.FieldStates["SurfaceStagesReported"]=stage4&&stage5?"Confirmed":stage4||stage5?"Incomplete":"Unknown";result.FieldStates["SurfaceTestCompleted"]=result.SurfaceTestState;
   bool chkdskMarker=Regex.IsMatch(normalized,@"chkdsk|checking file system on|verification du systeme de fichiers sur|windows has scanned the file system|windows a analyse le systeme de fichiers");
   bool ambiguous=result.FieldStates.Values.Contains("Ambiguous")||summaryConflict||result.ParserLanguage=="Mixed";
   if(ambiguous)result.ParseState="Ambiguous";else if(noProblems||corrections||problems)result.ParseState="Confirmed";else if(englishCue||frenchCue||volume.Success)result.ParseState="Incomplete";else if(chkdskMarker)result.ParseState="Unsupported";else result.ParseState="Unknown";
   result.FieldStates["ParseState"]=result.ParseState;result.FieldStates["ParserLanguage"]=result.ParserLanguage;
   return result;
  }
  static Dictionary<string,object> Row(params object[] pairs) { var d=new Dictionary<string,object>(); for(int i=0;i<pairs.Length;i+=2)d[(string)pairs[i]]=pairs[i+1]; return d; }
  static object Value(ManagementBaseObject o,string key) { try { return o[key]; } catch(ManagementException) {return null;} }
  static string Text(object v) {return v==null?"Unknown":v is Array?string.Join(", ",((Array)v).Cast<object>()):Convert.ToString(v,CultureInfo.InvariantCulture);}
  static ulong? Unsigned(object v) {ulong n; return v!=null && ulong.TryParse(Text(v),out n)?(ulong?)n:null;}
  internal static string StorageHealthStatusText(ulong? status) {if(!status.HasValue)return "Unknown";switch(status.Value){case 0:return "Healthy";case 1:return "Warning";case 2:return "Unhealthy";case 5:return "Unknown";default:return "Unknown";}}
  internal static string StorageHealthSeverity(ulong? status) {if(!status.HasValue)return "Unknown";switch(status.Value){case 0:return "Info";case 1:return "Warning";case 2:return "High";default:return "Unknown";}}
  internal static string StorageHealthAction(ulong? status) {if(status==2)return "Prioritize backup and investigate the drive/controller.";if(status==1)return "Review reliability counters and vendor guidance; a warning does not confirm imminent drive failure.";if(status==0)return "Reported status alone does not establish file integrity or complete SSD health.";return "Health status is unavailable; review provider support and vendor diagnostics. Unknown is not healthy.";}
  internal static string ProviderErrorText(Exception ex) {if(ex is UnauthorizedAccessException)return "Access denied by Windows or the diagnostic provider.";var management=ex as ManagementException;if(management!=null)return "Windows management provider error: "+management.ErrorCode.ToString()+".";if(ex is TimeoutException)return "The diagnostic provider timed out.";if(ex is IOException)return "The diagnostic provider could not read the requested data.";return "Diagnostic provider error ("+(ex==null?"unknown":ex.GetType().Name)+").";}
  internal static string StorageValueStatus(object value) {return value==null?"Unavailable":"Available";}
  internal static string StorageCounterStatus(int count,string error) {return count==1&&string.IsNullOrWhiteSpace(error)?"Read":"Unavailable";}
  internal static string StorageCounterError(IDictionary<string,object> row) {object value;return row!=null&&row.TryGetValue("CounterError",out value)?Convert.ToString(value,CultureInfo.InvariantCulture):null;}
  internal static string StorageReliabilityStatus(IDictionary<string,object> row,IEnumerable<string> keys) {return row!=null&&keys!=null&&keys.All(k=>row.ContainsKey(k)&&row[k]!=null)?"Complete":"Partial or unavailable";}
  // Some Windows battery providers surface BATTERY_UNKNOWN_TIME (UINT32_MAX seconds) as 71582788 minutes.
  internal static ulong? BatteryRuntimeMinutes(object v) { var n=Unsigned(v);return n.HasValue&&n.Value<71582788UL?n:null; }
  internal static string BatteryStatusText(object v) {
   var n=Unsigned(v);if(!n.HasValue)return "Unknown / unavailable";
   switch(n.Value){case 1:return "Discharging";case 2:return "Unknown (AC power; not discharging)";case 3:return "Fully charged";case 4:return "Low";case 5:return "Critical";case 6:return "Charging";case 7:return "Charging (high)";case 8:return "Charging (low)";case 9:return "Charging (critical)";case 10:return "Undefined";case 11:return "Partially charged";default:return "Unrecognized status ("+n.Value+")";}
  }
  public static void SelfTest(){
   if(BatteryRuntimeMinutes(71582788U).HasValue||BatteryRuntimeMinutes(uint.MaxValue).HasValue||BatteryRuntimeMinutes(45U)!=45UL||BatteryRuntimeMinutes(null)!=null)throw new Exception("Battery runtime sentinel test failed");
   if(BatteryStatusText(2U)!="Unknown (AC power; not discharging)"||BatteryStatusText(6U)!="Charging"||BatteryStatusText(null)!="Unknown / unavailable")throw new Exception("Battery status interpretation test failed");
   if(StorageHealthStatusText(0)!="Healthy"||StorageHealthSeverity(0)!="Info"||StorageHealthStatusText(1)!="Warning"||StorageHealthSeverity(1)!="Warning"||StorageHealthStatusText(2)!="Unhealthy"||StorageHealthSeverity(2)!="High"||StorageHealthStatusText(5)!="Unknown"||StorageHealthSeverity(5)!="Unknown"||StorageHealthSeverity(null)!="Unknown"||StorageHealthAction(1).Contains("Prioritize backup"))throw new Exception("Storage health severity regression failed.");
   var failed=new Report();Section(failed,"synthetic provider error",rows=>{throw new InvalidOperationException("synthetic unavailable");},new Progress<string>(),CancellationToken.None);if(Text(failed.Sections["synthetic provider error"].First()["Error"])!="Diagnostic provider error (InvalidOperationException)."||!failed.Findings.Any(x=>x.Severity=="Unknown"))throw new Exception("Unavailable providers must be explicit and unknown without retaining raw provider messages.");
   var empty=new Report();Section(empty,"synthetic empty provider",rows=>{},new Progress<string>(),CancellationToken.None);if(Text(empty.Sections["synthetic empty provider"].First()["Status"])!="No matching records returned"||empty.Findings.Last().Severity!="Unknown")throw new Exception("Empty providers must not be interpreted as healthy.");
   string[] keys="Temperature TemperatureMax Wear PowerOnHours ReadErrorsTotal WriteErrorsTotal ReadErrorsUncorrected WriteErrorsUncorrected".Split(' ');var missingCounters=keys.ToDictionary(k=>k,k=>(object)null);var completeCounters=keys.ToDictionary(k=>k,k=>(object)0);
   var noCounterError=new Dictionary<string,object>();var failedCounter=new Dictionary<string,object>{{"CounterError","provider unavailable"}};
   if(StorageValueStatus(null)!="Unavailable"||StorageValueStatus(0)!="Available"||StorageCounterStatus(0,"Expected one counter")!="Unavailable"||StorageCounterStatus(1,"provider error")!="Unavailable"||StorageCounterStatus(1,StorageCounterError(noCounterError))!="Read"||StorageCounterError(failedCounter)!="provider unavailable"||StorageCounterStatus(2,null)!="Unavailable"||StorageReliabilityStatus(missingCounters,keys)!="Partial or unavailable"||StorageReliabilityStatus(completeCounters,keys)!="Complete"||ProviderErrorText(new UnauthorizedAccessException("synthetic path"))!="Access denied by Windows or the diagnostic provider."||ProviderErrorText(new TimeoutException())!="The diagnostic provider timed out.")throw new Exception("Missing storage measurements or provider errors were mislabeled.");
  }
  static double? GiB(object v) { var n=Unsigned(v);return n.HasValue?(double?)Math.Round(n.Value/1073741824.0,2):null; }
  static Dictionary<string,object> Props(ManagementBaseObject o,string keys) {var d=new Dictionary<string,object>();foreach(var k in keys.Split(' '))d[k]=Value(o,k);return d;}
  static void Query(string ns,string sql,Action<ManagementObject> action,CancellationToken token) {
   using(var search=new ManagementObjectSearcher(new ManagementScope(ns),new ObjectQuery(sql),new EnumerationOptions{ReturnImmediately=true,Timeout=TimeSpan.FromSeconds(30)}))
   using(var results=search.Get())foreach(ManagementObject o in results)using(o){token.ThrowIfCancellationRequested();action(o);}
  }
  static void Section(Report r,string name,Action<List<Dictionary<string,object>>> collect,IProgress<string> progress,CancellationToken token) {
   token.ThrowIfCancellationRequested();progress.Report(name);var rows=new List<Dictionary<string,object>>();r.Sections[name]=rows;
   try {collect(rows);if(rows.Count==0){rows.Add(Row("Status","No matching records returned"));r.Add(name,"Unknown","No matching records returned.","Check provider support or retained log coverage as applicable.");}}
   catch(OperationCanceledException){throw;}catch(Exception ex){string message=ProviderErrorText(ex);rows.Add(Row("Status","Unavailable","Error",message));r.Add(name,"Unknown",name+" data unavailable. "+message,"Review access or provider support. Other sections may still be available.");}
  }
  static List<Dictionary<string,object>> Events(string log,string xpath,Func<EventRecord,bool> filter,int cap,CancellationToken token,Report r) {
   var rows=new List<Dictionary<string,object>>();int examined=0;const int readCap=50000;
   using(var reader=new EventLogReader(new EventLogQuery(log,PathType.LogName,xpath){ReverseDirection=true})){
    while(rows.Count<cap && examined<readCap){token.ThrowIfCancellationRequested();using(var e=reader.ReadEvent()){if(e==null)break;examined++;if(!filter(e))continue;string msg;try{msg=e.FormatDescription()??"(Message unavailable)";}catch{msg="(Message unavailable)";}
     EventAnalysis analysis;try{analysis=AnalyzeEventXml(e.ToXml(),e.ProviderName,log,e.Id,e.Version);}catch{analysis=new EventAnalysis{Provider=e.ProviderName??"Unknown",Channel=log,EventId=e.Id,Version=e.Version,State="Malformed"};}
     var row=Row("Time",e.TimeCreated.HasValue?e.TimeCreated.Value.ToString("o"):null,"Log",log,"Id",e.Id,"Version",e.Version,"Provider",e.ProviderName,"Level",e.Level,"RecordId",e.RecordId,"Message",msg,"AnalysisKey",analysis.Key,"AnalysisState",analysis.State,"AnalysisSource",analysis.Source);
     foreach(var pair in analysis.Fields)row[pair.Key]=pair.Value;foreach(var pair in analysis.FieldStates)row[pair.Key+"State"]=pair.Value;rows.Add(row);}}
   }
   if(rows.Count==cap||examined==readCap)r.Add(log,"Info","Event collection limit reached.","Counts reflect captured events only; use Event Viewer for complete history.");return rows;
  }
  internal static EventAnalysis AnalyzeEventXml(string xml,string expectedProvider=null,string expectedChannel=null,int? expectedId=null,int? expectedVersion=null) {
   var result=new EventAnalysis();if(string.IsNullOrWhiteSpace(xml)){result.State="Incomplete";return result;}
   try {
    var settings=new XmlReaderSettings{DtdProcessing=DtdProcessing.Prohibit,XmlResolver=null,MaxCharactersInDocument=131072,MaxCharactersFromEntities=0};XDocument doc;using(var sr=new StringReader(xml))using(var reader=XmlReader.Create(sr,settings))doc=XDocument.Load(reader,LoadOptions.None);
    XElement root=doc.Root;if(root==null||root.Name.LocalName!="Event"){result.State="Malformed";return result;}XElement system=root.Elements().FirstOrDefault(x=>x.Name.LocalName=="System");if(system==null){result.State="Incomplete";return result;}
    XElement providerNode=system.Elements().FirstOrDefault(x=>x.Name.LocalName=="Provider");result.Provider=(string)(providerNode==null?null:providerNode.Attribute("Name"))??"Unknown";
    int parsed;XElement idNode=system.Elements().FirstOrDefault(x=>x.Name.LocalName=="EventID");result.EventId=int.TryParse(idNode==null?null:idNode.Value,NumberStyles.None,CultureInfo.InvariantCulture,out parsed)?(int?)parsed:null;
    XElement versionNode=system.Elements().FirstOrDefault(x=>x.Name.LocalName=="Version");result.Version=int.TryParse(versionNode==null?null:versionNode.Value,NumberStyles.None,CultureInfo.InvariantCulture,out parsed)?(int?)parsed:null;
    XElement channelNode=system.Elements().FirstOrDefault(x=>x.Name.LocalName=="Channel");result.Channel=channelNode==null?"Unknown":channelNode.Value;
    if((expectedProvider!=null&&!string.Equals(expectedProvider,result.Provider,StringComparison.OrdinalIgnoreCase))||(expectedChannel!=null&&!string.Equals(expectedChannel,result.Channel,StringComparison.OrdinalIgnoreCase))||(expectedId.HasValue&&expectedId!=result.EventId)||(expectedVersion.HasValue&&expectedVersion!=result.Version)){result.State="Ambiguous";return result;}
    string p=result.Provider;int eventId=result.EventId??-1;string channel=result.Channel;int version=result.Version??-1;
    bool kernelPower=string.Equals(p,"Microsoft-Windows-Kernel-Power",StringComparison.OrdinalIgnoreCase)&&channel.Equals("System",StringComparison.OrdinalIgnoreCase)&&eventId==41;
    bool whea=string.Equals(p,"Microsoft-Windows-WHEA-Logger",StringComparison.OrdinalIgnoreCase)&&channel.Equals("System",StringComparison.OrdinalIgnoreCase)&&(eventId==18||eventId==19);
    bool wer=string.Equals(p,"Windows Error Reporting",StringComparison.OrdinalIgnoreCase)&&channel.Equals("Application",StringComparison.OrdinalIgnoreCase)&&eventId==1001;
    bool display=(string.Equals(p,"Microsoft-Windows-Display",StringComparison.OrdinalIgnoreCase)||string.Equals(p,"Display",StringComparison.OrdinalIgnoreCase))&&channel.Equals("System",StringComparison.OrdinalIgnoreCase)&&eventId==4101;
    bool ntfs=(string.Equals(p,"Microsoft-Windows-Ntfs",StringComparison.OrdinalIgnoreCase)||string.Equals(p,"Ntfs",StringComparison.OrdinalIgnoreCase))&&channel.Equals("System",StringComparison.OrdinalIgnoreCase)&&(eventId==55||eventId==98);
    bool disk=string.Equals(p,"disk",StringComparison.OrdinalIgnoreCase)&&channel.Equals("System",StringComparison.OrdinalIgnoreCase)&&new[]{7,51,153,157}.Contains(eventId);
    bool storport=new[]{"Microsoft-Windows-StorPort","storport","storahci","iaStorA","iaStorAC","iaStorAVC","iaStorVD"}.Contains(p,StringComparer.OrdinalIgnoreCase)&&channel.Equals("System",StringComparison.OrdinalIgnoreCase)&&eventId==129;
    bool bugcheckRecord=new[]{"BugCheck","Microsoft-Windows-WER-SystemErrorReporting"}.Contains(p,StringComparer.OrdinalIgnoreCase)&&channel.Equals("System",StringComparison.OrdinalIgnoreCase)&&eventId==1001;
    bool shutdown= new[]{"EventLog","Microsoft-Windows-Eventlog"}.Contains(p,StringComparer.OrdinalIgnoreCase)&&channel.Equals("System",StringComparison.OrdinalIgnoreCase)&&eventId==6008;
    XElement eventData=root.Elements().FirstOrDefault(x=>x.Name.LocalName=="EventData");var allow=new HashSet<string>(StringComparer.Ordinal);
    if(kernelPower&&(version==9||version==10))allow.UnionWith(new[]{"BugcheckCode","SleepInProgress","PowerButtonTimestamp"});
    if(whea&&version==0)allow.UnionWith(new[]{"ErrorSource","ApicId"});
    if(wer&&version==0)allow.UnionWith(new[]{"EventName","P1","ReportId"});
    var data=new Dictionary<string,string>(StringComparer.Ordinal);if(eventData!=null&&allow.Count>0)foreach(XElement d in eventData.Elements().Where(x=>x.Name.LocalName=="Data")){string name=(string)d.Attribute("Name");if(allow.Contains(name)){if(data.ContainsKey(name)){result.State="Ambiguous";return result;}data[name]=d.Value;}}
    if(kernelPower){
     result.Key="UnexpectedRestart";result.State=(version==9||version==10)?"Confirmed":"Unsupported";
     if(result.State=="Confirmed") { CopyNumeric(data,result,"BugcheckCode",32);CopyNumeric(data,result,"SleepInProgress",1);string button;if(data.TryGetValue("PowerButtonTimestamp",out button)&&ulong.TryParse(button,NumberStyles.None,CultureInfo.InvariantCulture,out _)){result.Fields["PowerButtonSignal"]=button=="0"?"False":"True";result.FieldStates["PowerButtonSignal"]="Confirmed";} }
    }else if(whea){
     result.Key=eventId==18?"FatalWhea":"CorrectedWhea";result.State=version==0?"Confirmed":"Unsupported";
     if(result.State=="Confirmed"){CopyNumeric(data,result,"ErrorSource",32);CopyNumeric(data,result,"ApicId",32);}
    }else if(wer){
     result.Key="WindowsErrorReport";string name,code,reportId;
     if(version!=0)result.State="Unsupported";
     else if(!data.TryGetValue("EventName",out name))result.State="Incomplete";
     else if(name!="LiveKernelEvent"&&name!="BlueScreen"){result.State="Unsupported";result.FieldStates["WerEventName"]="Unsupported";}
     else {result.Fields["WerEventName"]=name;result.FieldStates["WerEventName"]="Confirmed";result.State="Confirmed";if(data.TryGetValue("P1",out code)&&Regex.IsMatch(code,@"^(?:0x[0-9a-fA-F]{1,8}|[0-9]{1,8})$")){result.Fields["WerCode"]=code;result.FieldStates["WerCode"]="Confirmed";}else result.FieldStates["WerCode"]="Unknown";if(data.TryGetValue("ReportId",out reportId)){Guid guid;if(Guid.TryParse(reportId,out guid)&&guid!=Guid.Empty){result.Fields["ReportId"]=guid.ToString("D");result.FieldStates["ReportId"]="Confirmed";}else result.FieldStates["ReportId"]="Ambiguous";}else result.FieldStates["ReportId"]="Unknown";}
    }else if(display){result.Key="DisplayDriverTimeout";result.State="Confirmed";}
    else if(ntfs){result.Key="NtfsFileSystemEvent";result.State="Confirmed";}
    else if(disk){result.Key="DiskEvent";result.State="Confirmed";}
    else if(storport){result.Key="StorageControllerTimeout";result.State="Confirmed";}
    else if(bugcheckRecord){result.Key="BugcheckReport";result.State="Confirmed";}
    else if(shutdown){result.Key="UnexpectedShutdown";result.State="Confirmed";}
    else {result.Key="Unknown";result.State=(eventData==null&&root.Elements().Any(x=>x.Name.LocalName=="UserData"))?"Unsupported":"Unknown";}
    return result;
   } catch(XmlException){result.State="Malformed";return result;}catch(InvalidOperationException){result.State="Malformed";return result;}
  }
  static void CopyNumeric(Dictionary<string,string> data,EventAnalysis result,string name,int bits){string value;ulong number;if(data.TryGetValue(name,out value)&&ulong.TryParse(value,NumberStyles.None,CultureInfo.InvariantCulture,out number)&&(bits==64||bits==1&&number<=1||bits==32&&number<=uint.MaxValue)){result.Fields[name]=value;result.FieldStates[name]="Confirmed";}else result.FieldStates[name]="Unknown";}
  static string Within(int days){return "TimeCreated[timediff(@SystemTime) <= "+(days*86400000L).ToString(CultureInfo.InvariantCulture)+"]";}
  static bool IsStorage(string s){return Has(s,@"^disk$|ntfs|storport|nvme|storahci|iastor");}
  public static Report Scan(int days,IProgress<string> progress,CancellationToken token) {
   if(days<1||days>90)throw new ArgumentOutOfRangeException("days");var r=new Report{Days=days};using(var identity=WindowsIdentity.GetCurrent()){r.IsElevated=new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator);}string time=Within(days);
   if(!r.IsElevated)r.Add("Permissions","Info","Running with standard user privileges.","Protected storage counters, logs or crash dumps may be unavailable. Unavailable results are not evidence of good health.");
   Section(r,"System inventory",rows=>{
    foreach(var q in new[]{"Win32_ComputerSystem|Manufacturer Model TotalPhysicalMemory","Win32_OperatingSystem|Caption Version BuildNumber LastBootUpTime FreePhysicalMemory TotalVisibleMemorySize","Win32_Processor|Name NumberOfCores NumberOfLogicalProcessors MaxClockSpeed","Win32_PhysicalMemory|BankLabel Capacity Speed ConfiguredClockSpeed Manufacturer PartNumber"}){var p=q.Split('|');Query(Cim,"SELECT "+p[1].Replace(' ',',')+" FROM "+p[0],o=>{var row=Props(o,p[1]);row["Class"]=p[0];rows.Add(row);},token);}
   },progress,token);
   Section(r,"BIOS and firmware",rows=>Query(Cim,"SELECT Manufacturer,SMBIOSBIOSVersion,Version,ReleaseDate FROM Win32_BIOS",o=>rows.Add(Props(o,"Manufacturer SMBIOSBIOSVersion Version ReleaseDate")),token),progress,token);
   Section(r,"Battery and power",rows=>Query(Cim,"SELECT Name,BatteryStatus,EstimatedChargeRemaining,EstimatedRunTime FROM Win32_Battery",o=>{
    var rawRuntime=Value(o,"EstimatedRunTime");var runtime=BatteryRuntimeMinutes(rawRuntime);var rawStatus=Value(o,"BatteryStatus");
    rows.Add(Row("Name",Value(o,"Name"),"BatteryStatus",BatteryStatusText(rawStatus),"BatteryStatusCode",rawStatus,"EstimatedChargeRemaining",Value(o,"EstimatedChargeRemaining"),"EstimatedRunTime",runtime,"EstimatedRunTimeNote",runtime.HasValue?runtime.Value+" minutes estimated":"No reliable runtime estimate available"));
   },token),progress,token);
   Section(r,"Volumes and dirty bit",rows=>Query(Cim,"SELECT DeviceID,FileSystem,Size,FreeSpace,VolumeDirty FROM Win32_LogicalDisk WHERE DriveType=3",o=>{
    var id=Text(Value(o,"DeviceID"));var fs=Text(Value(o,"FileSystem"));var dirty=Value(o,"VolumeDirty");var status=fs!="NTFS"?"Not applicable":dirty is bool?((bool)dirty?"Dirty":"Clean"):"Unknown";
    rows.Add(Row("Drive",id,"FileSystem",fs,"CapacityGiB",GiB(Value(o,"Size")),"FreeGiB",GiB(Value(o,"FreeSpace")),"DirtyBit",status));
    if(status=="Dirty")r.Add("File system","Warning",id+" dirty bit is set.","Back up and review storage events before repair.");else if(status=="Unknown")r.Add("File system","Unknown",id+" dirty bit unavailable.","Verify using Windows diagnostics.");
   },token),progress,token);
   Section(r,"Physical disks and SSD counters",rows=>Query(Storage,"SELECT * FROM MSFT_PhysicalDisk",o=>{
    var row=Props(o,"FriendlyName DeviceId MediaType BusType HealthStatus OperationalStatus Size");row["SizeGiB"]=GiB(row["Size"]);string name=Text(row["FriendlyName"]);var h=Unsigned(row["HealthStatus"]);row["Health"]=StorageHealthStatusText(h);
    r.Add("Storage",StorageHealthSeverity(h),name+" reports "+row["Health"],StorageHealthAction(h));
    string[] keys="Temperature TemperatureMax Wear PowerOnHours ReadErrorsTotal WriteErrorsTotal ReadErrorsUncorrected WriteErrorsUncorrected".Split(' ');foreach(var k in keys)row[k]=null;int counterCount=0;
    try{using(var counters=o.GetRelated("MSFT_StorageReliabilityCounter","MSFT_PhysicalDiskToStorageReliabilityCounter",null,null,null,null,false,new EnumerationOptions{Timeout=TimeSpan.FromSeconds(30)})){foreach(ManagementObject c in counters)using(c){token.ThrowIfCancellationRequested();counterCount++;if(counterCount==1)foreach(var k in keys)row[k]=Value(c,k);}if(counterCount!=1){foreach(var k in keys)row[k]=null;row["CounterError"]="Expected one associated reliability-counter object; found "+counterCount+".";}}}
    catch(OperationCanceledException){throw;}catch(Exception ex){row["CounterError"]=ProviderErrorText(ex);}
    row["CounterStatus"]=StorageCounterStatus(counterCount,StorageCounterError(row));row["TemperatureStatus"]=StorageValueStatus(row["Temperature"]);row["ReliabilityStatus"]=StorageReliabilityStatus(row,keys);
    if(row["Temperature"]==null)r.Add("Storage telemetry","Unknown",name+" temperature is unavailable from the Windows storage reliability provider.","No temperature reading is not 0 °C and does not establish overheating; use vendor-supported diagnostics if a temperature is required.");
    string[] missing=keys.Where(k=>row[k]==null).ToArray();if(missing.Length>0)r.Add("Storage telemetry","Unknown",name+" reliability values unavailable or incomplete: "+string.Join(", ",missing)+". Missing values are not zero.","Provider support varies by drive, controller and firmware. Review the optional counter error and vendor documentation.");
    if(Unsigned(row["ReadErrorsUncorrected"])>0||Unsigned(row["WriteErrorsUncorrected"])>0)r.Add("Storage","High",name+" reports uncorrected I/O errors.","Back up and investigate drive/controller.");
    if(Unsigned(row["Wear"])>=100)r.Add("Storage","High",name+" reports wear at or above 100%.","Verify vendor endurance indicator and plan replacement.");rows.Add(row);
   },token),progress,token);
   Section(r,"CHKDSK reports",rows=>{
    var ev=Events("Application","*[System["+time+" and (Provider[@Name='Microsoft-Windows-Wininit'] or Provider[@Name='Wininit'] or Provider[@Name='Chkdsk'] or Provider[@Name='Microsoft-Windows-Chkdsk'] or EventID=1001 or EventID=26212 or EventID=26213 or EventID=26214 or EventID=26215 or EventID=26216)]]",e=>Has(e.ProviderName,"wininit|chkdsk"),25,token,r);var seen=new HashSet<string>();
    foreach(var row in ev){var p=ParseCheck(Text(row["Message"]));row["Parsed"]=p;rows.Add(row);if(p.Volume!="Unknown"&&!seen.Add(p.Volume))continue;
     bool badSectors=p.BadSectorKB.HasValue&&p.BadSectorKB.Value>0;bool badRecords=p.BadFileRecords.HasValue&&p.BadFileRecords.Value>0;bool recovered=p.OrphansRecovered.HasValue&&p.OrphansRecovered.Value>0;bool high=badSectors||badRecords;
     string severity=high?"High":recovered||p.Status=="Corrections reported"?"Warning":p.Status=="No problems reported"?"Info":"Unknown";
     r.Add("CHKDSK",severity,p.Volume+" at "+Text(row["Time"])+": "+p.Status+"; bitmap correction="+Text(p.BitmapCorrected)+"; bad sector KB="+Text(p.BadSectorKB)+"; bad records="+Text(p.BadFileRecords)+"; orphan recovery="+Text(p.OrphansRecovered),high?"Back up and examine full report; verify storage and file integrity.":"Historical result; verify current dirty bit and SSD health. Unknown fields require raw log review.");}
   },progress,token);
   Section(r,"Hardware and system event timeline",rows=>{
    var ev=Events("System","*[System["+time+" and (Level=1 or Level=2 or Level=3 or EventID=41 or EventID=1001 or EventID=4101 or EventID=6008 or EventID=1201 or EventID=1101 or EventID=1102)]]",e=>SystemProviders.IsMatch(e.ProviderName??""),500,token,r);rows.AddRange(ev);
    foreach(var g in ev.GroupBy(x=>Text(x["Provider"])+" / "+Text(x["Id"]))){var e=g.First();string key=Text(e["AnalysisKey"]),state=Text(e["AnalysisState"]);bool high=key=="FatalWhea"||key=="NtfsFileSystemEvent"||key=="DiskEvent"||key=="StorageControllerTimeout";string severity=high?"High":key=="Unknown"||state=="Malformed"||state=="Incomplete"?"Unknown":"Warning";r.Add("System events",severity,"Historical window: "+g.Key+" — "+g.Count()+" captured; latest "+Text(e["Time"])+"; classification="+key+" ("+state+")",high?"Prioritize backup and investigate hardware/storage path.":"Review preserved event message and nearby timestamps; classification may be incomplete. Event 41 and correlation alone do not identify cause.");}
   },progress,token);
   Section(r,"GPU and display",rows=>Query(Cim,"SELECT Name,DriverVersion,DriverDate,Status,ConfigManagerErrorCode,CurrentHorizontalResolution,CurrentVerticalResolution,CurrentRefreshRate FROM Win32_VideoController",o=>rows.Add(Props(o,"Name DriverVersion DriverDate Status ConfigManagerErrorCode CurrentHorizontalResolution CurrentVerticalResolution CurrentRefreshRate")),token),progress,token);
   Section(r,"Problem devices",rows=>Query(Cim,"SELECT Name,PNPClass,ConfigManagerErrorCode,Status FROM Win32_PnPEntity WHERE ConfigManagerErrorCode <> 0",o=>{var d=Props(o,"Name PNPClass ConfigManagerErrorCode Status");rows.Add(d);r.Add("Devices","Warning",Text(d["Name"])+" error code "+Text(d["ConfigManagerErrorCode"]),"Review device status in Device Manager.");},token),progress,token);
   Section(r,"Crash dump inventory",rows=>{string root=Environment.GetFolderPath(Environment.SpecialFolder.Windows);foreach(var dir in new[]{Path.Combine(root,"Minidump"),Path.Combine(root,"LiveKernelReports")}){token.ThrowIfCancellationRequested();if(!Directory.Exists(dir))continue;foreach(var f in new DirectoryInfo(dir).EnumerateFiles("*.dmp",SearchOption.AllDirectories).OrderByDescending(x=>x.LastWriteTimeUtc).Take(30))rows.Add(Row("Path",f.FullName,"Modified",f.LastWriteTime.ToString("o"),"Bytes",f.Length));}var full=new FileInfo(Path.Combine(root,"MEMORY.DMP"));if(full.Exists)rows.Add(Row("Path",full.FullName,"Modified",full.LastWriteTime.ToString("o"),"Bytes",full.Length));},progress,token);
   Section(r,"Windows Error Reporting",rows=>{var ev=Events("Application","*[System["+time+" and EventID=1001]]",e=>Has(e.ProviderName,"Windows Error Reporting"),500,token,r);rows.AddRange(ev);if(rows.Count>0)r.Add("Crash reports","Warning","Historical window: "+rows.Count+" Windows Error Reporting event records captured; unsupported classifications remain raw evidence.","Inspect preserved event details and dump files; no dump analysis was performed.");},progress,token);
   Section(r,"Code Integrity (app blocking)",rows=>rows.AddRange(Events("Microsoft-Windows-CodeIntegrity/Operational","*[System["+time+" and (EventID=3076 or EventID=3077 or EventID=3089)]]",e=>true,200,token,r)),progress,token);
   Section(r,"AppLocker script and MSI events",rows=>rows.AddRange(Events("Microsoft-Windows-AppLocker/MSI and Script","*[System["+time+" and (EventID=8028 or EventID=8029 or EventID=8006 or EventID=8007)]]",e=>true,200,token,r)),progress,token);
   progress.Report("Building overall assessment");token.ThrowIfCancellationRequested();r.OverallAssessment=Assessment.Build(r);
   return r;
  }
 }
}
