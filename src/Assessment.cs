using System;
using System.Collections.Generic;
using System.Linq;
using System.Globalization;
using System.Text.RegularExpressions;
namespace SysHealthPro {
 public sealed class Metric { public string Label {get;set;} public string Value {get;set;} public string Note {get;set;} }
 public sealed class CountRow { public string Label {get;set;} public int Count {get;set;} }
 public sealed class Assessment {
  public string Status {get;set;}
  public string Explanation {get;set;}
  public List<Metric> Metrics {get;set;}=new List<Metric>();
  public List<Finding> Priorities {get;set;}=new List<Finding>();
  public List<CountRow> ProcessorIds {get;set;}=new List<CountRow>();
  public List<CountRow> CrashCodes {get;set;}=new List<CountRow>();
  public List<CountRow> DailyWhea {get;set;}=new List<CountRow>();
  public List<CountRow> WerCodes {get;set;}=new List<CountRow>();
  public int WerRecords {get;set;} public int WerDistinctIds {get;set;} public int WerMissingIds {get;set;}
  public string BiosVersion {get;set;}
  static string Get(Dictionary<string,object> row,string key) {object value;return row.TryGetValue(key,out value)&&value!=null?Convert.ToString(value,CultureInfo.InvariantCulture):"";}
  static List<Dictionary<string,object>> Rows(Report r,string name){List<Dictionary<string,object>> v;return r.Sections.TryGetValue(name,out v)?v:new List<Dictionary<string,object>>();}
  static bool Is(Dictionary<string,object> row,string provider,string id){string actual=Get(row,"Provider");bool providerMatch=string.Equals(actual,provider,StringComparison.OrdinalIgnoreCase)||string.Equals(actual,"Microsoft-Windows-"+provider,StringComparison.OrdinalIgnoreCase);return providerMatch&&Get(row,"Id")==id&&(Get(row,"Log")==""||Get(row,"Log")=="System");}
  static string Match(string value,string regex){var m=Regex.Match(value,regex,RegexOptions.IgnoreCase|RegexOptions.Multiline);if(!m.Success)return "";for(int i=1;i<m.Groups.Count;i++)if(m.Groups[i].Success&&!string.IsNullOrWhiteSpace(m.Groups[i].Value))return m.Groups[i].Value.Trim();return "";}
  static bool Contains(string v,string q){return v.IndexOf(q,StringComparison.OrdinalIgnoreCase)>=0;}
  static string Normalize(string value){if(value==null)return "";var b=new System.Text.StringBuilder();foreach(char c in value.Normalize(System.Text.NormalizationForm.FormD))if(CharUnicodeInfo.GetUnicodeCategory(c)!=UnicodeCategory.NonSpacingMark)b.Append(c);return b.ToString().ToLowerInvariant().Replace("œ","oe").Replace("æ","ae").Replace('\u2019','\'').Replace('\u00a0',' ').Replace('\u202f',' ');}
  static void MarkMessageFallback(Dictionary<string,object> row){row["AssessmentClassificationSource"]="LocalizedMessageFallback";row["AssessmentClassificationState"]="Incomplete";}
  static EventAnalysis Event(Dictionary<string,object> row){if(row==null)return null;var a=new EventAnalysis{Key=Get(row,"AnalysisKey"),State=Get(row,"AnalysisState"),Source=Get(row,"AnalysisSource")};if(a.Key=="")return null;foreach(string field in new[]{"BugcheckCode","ApicId","ErrorSource","WerEventName","WerCode","ReportId","PowerButtonSignal","SleepInProgress"}){string value=Get(row,field);if(value!="")a.Fields[field]=value;}return a;}
  static bool IsWheaProvider(Dictionary<string,object> row){return string.Equals(Get(row,"Provider"),"Microsoft-Windows-WHEA-Logger",StringComparison.OrdinalIgnoreCase)&&(Get(row,"Log")==""||Get(row,"Log")=="System");}
  static string WheaTextKey(Dictionary<string,object> row){string m=Normalize(Get(row,"Message"));if((m.Contains("fatal hardware error")||m.Contains("erreur materielle fatale"))&&IsWheaProvider(row)){MarkMessageFallback(row);return "FatalWhea";}if((m.Contains("internal parity error")||m.Contains("erreur de parite interne"))&&(m.Contains("processor core")||m.Contains("coeur du processeur"))&&IsWheaProvider(row)){MarkMessageFallback(row);return "ParityWhea";}if((m.Contains("corrected hardware error")||m.Contains("erreur materielle corrigee"))&&IsWheaProvider(row)){MarkMessageFallback(row);return "CorrectedWhea";}return "Unknown";}
  static string WheaKey(Dictionary<string,object> row){var analysis=Event(row);if(analysis!=null&&(analysis.Key=="FatalWhea"||analysis.Key=="CorrectedWhea"))return analysis.Key;string id=Get(row,"Id");if(IsWheaProvider(row)&&(id=="18"||id=="19"||id=="17"))return id=="18"?"FatalWhea":"CorrectedWhea";return WheaTextKey(row);}
  static string ApicId(Dictionary<string,object> row){object raw;if(row.TryGetValue("ApicId",out raw)&&raw!=null&&Regex.IsMatch(Convert.ToString(raw,CultureInfo.InvariantCulture),@"^\d{1,10}$"))return Convert.ToString(raw,CultureInfo.InvariantCulture);string msg=Normalize(Get(row,"Message"));string value=Match(msg,@"processor apic id\s*:\s*(\d+)|id apic du processeur\s*:\s*(\d+)");if(value!="")MarkMessageFallback(row);return value;}
  static string Bugcheck(Dictionary<string,object> row){object raw;if(row.TryGetValue("BugcheckCode",out raw)&&raw!=null){uint decimalCode;if(uint.TryParse(Convert.ToString(raw,CultureInfo.InvariantCulture),NumberStyles.None,CultureInfo.InvariantCulture,out decimalCode)&&decimalCode!=0)return "0x"+decimalCode.ToString("X8",CultureInfo.InvariantCulture);}string message=Normalize(Get(row,"Message"));string code=Match(message,@"bugcheck (?:was|code was)\s*:?\s*0x([0-9a-f]{1,8})|code d'arret\s*:?\s*0x([0-9a-f]{1,8})");if(code=="")return "";MarkMessageFallback(row);uint parsed;if(!uint.TryParse(code,NumberStyles.HexNumber,CultureInfo.InvariantCulture,out parsed))return "";return "0x"+parsed.ToString("X8",CultureInfo.InvariantCulture);}
  static string WerName(Dictionary<string,object> row){var a=Event(row);if(a!=null&&a.Fields.ContainsKey("WerEventName"))return a.Fields["WerEventName"];if(a!=null&&a.Key=="WindowsErrorReport"&&a.State=="Unsupported")return "";string msg=Normalize(Get(row,"Message"));if(msg.Contains("livekernelevent")){MarkMessageFallback(row);return "LiveKernelEvent";}if(msg.Contains("bluescreen")||msg.Contains("ecran bleu")){MarkMessageFallback(row);return "BlueScreen";}return "";}
  static string WerCode(Dictionary<string,object> row){object raw;if(row.TryGetValue("WerCode",out raw)&&raw!=null)return Convert.ToString(raw,CultureInfo.InvariantCulture);string value=Match(Normalize(Get(row,"Message")),@"^\s*p1\s*:\s*([\w-]+)|^\s*parametre 1\s*:\s*([\w-]+)");if(value!="")MarkMessageFallback(row);return value;}
  static string WerId(Dictionary<string,object> row){object raw;if(row.TryGetValue("ReportId",out raw)&&raw!=null){Guid value;if(Guid.TryParse(Convert.ToString(raw,CultureInfo.InvariantCulture),out value)&&value!=Guid.Empty)return value.ToString("D");}if(Get(row,"ReportIdState")=="Ambiguous")return "";string parsedId=Match(Normalize(Get(row,"Message")),@"report id\s*:\s*([0-9a-f-]{36})|id du rapport\s*:\s*([0-9a-f-]{36})");if(parsedId!="")MarkMessageFallback(row);return parsedId;}
  static string Known(string v){return string.IsNullOrWhiteSpace(v)?"Unknown":v;}
  static bool Available(List<Dictionary<string,object>> rows){return rows.Count>0&&!rows.Any(x=>x.ContainsKey("Error")||Get(x,"Status")=="No matching records returned");}
  static List<CountRow> Counts(IEnumerable<string> values){return values.GroupBy(v=>v,StringComparer.OrdinalIgnoreCase).Select(g=>new CountRow{Label=g.Key,Count=g.Count()}).OrderByDescending(x=>x.Count).ThenBy(x=>x.Label).ToList();}
  static string CodeName(string code){string value=(code??"").ToLowerInvariant();if(value.StartsWith("0x",StringComparison.Ordinal))value=value.Substring(2);value=value.TrimStart('0');switch(value){case "7f":return "UNEXPECTED_KERNEL_MODE_TRAP";case "116":return "VIDEO_TDR_FAILURE";case "d1":return "DRIVER_IRQL_NOT_LESS_OR_EQUAL";case "124":return "WHEA_UNCORRECTABLE_ERROR";case "9f":return "DRIVER_POWER_STATE_FAILURE";case "1a":return "MEMORY_MANAGEMENT";case "50":return "PAGE_FAULT_IN_NONPAGED_AREA";default:return "Review dump / Microsoft bugcheck reference";}}
  void Add(string area,string severity,string evidence,string action){Priorities.Add(new Finding{Area=area,Severity=severity,Evidence=evidence,Action=action});}
  void Tile(string label,string value,string note){Metrics.Add(new Metric{Label=label,Value=value,Note=note});}
  public static Assessment Build(Report r){
   var a=new Assessment();
   var sys=Rows(r,"Hardware and system event timeline");
   var whea=sys.Where(IsWheaProvider).ToList();
   var corrected=whea.Where(x=>WheaKey(x)=="CorrectedWhea").ToList();
   var parity=corrected.Where(x=>WheaKey(x)=="ParityWhea"||WheaTextKey(x)=="ParityWhea").ToList();
   var fatal=whea.Where(x=>WheaKey(x)=="FatalWhea").ToList();
   var shutdown=sys.Count(x=>Is(x,"Kernel-Power","41"));
   var bug=sys.Where(x=>Is(x,"WER-SystemErrorReporting","1001")||Is(x,"BugCheck","1001")||(Get(x,"AnalysisKey")=="UnexpectedRestart"&&Bugcheck(x)!="")).ToList();
   a.CrashCodes=Counts(bug.Select(Bugcheck).Select(x=>x==""?"Unknown code":x+" — "+CodeName(x.Substring(2))));
   a.ProcessorIds=Counts(parity.Select(x=>Known(ApicId(x))));
   a.DailyWhea=Counts(whea.Select(x=>Get(x,"Time")).Select(x=>x.Length>=10?x.Substring(0,10):"Unknown")).OrderBy(x=>x.Label).ToList();
   var werRows=Rows(r,"Windows Error Reporting").Where(x=>x.ContainsKey("Id")).ToList();var wer=werRows.Where(x=>WerName(x)!="").ToList();
   var ids=werRows.Select(WerId).Select(x=>{Guid g;return Guid.TryParse(x,out g)&&g!=Guid.Empty?g.ToString():"";}).ToList();
   a.WerRecords=werRows.Count;a.WerMissingIds=ids.Count(x=>x=="");a.WerDistinctIds=ids.Where(x=>x!="").Distinct(StringComparer.OrdinalIgnoreCase).Count();
   a.WerCodes=Counts(wer.Select(x=>WerName(x)+" / "+Known(WerCode(x))));
   var bios=Rows(r,"BIOS and firmware").FirstOrDefault();a.BiosVersion=bios==null?"Unknown":Known(Get(bios,"SMBIOSBIOSVersion"));
   var disks=Rows(r,"Physical disks and SSD counters");var volumes=Rows(r,"Volumes and dirty bit");
   var health=disks.Select(x=>Get(x,"Health")).Where(x=>x!="").ToList();
   var dirty=volumes.Where(x=>Get(x,"FileSystem")=="NTFS").Select(x=>Get(x,"DirtyBit")).ToList();
   var cap=r.Findings.Any(f=>Contains(f.Evidence??"","collection limit"));
   a.Tile("WHEA records",Available(sys)?whea.Count.ToString():"Unknown","Captured records, not independent hardware incidents");
   a.Tile("Unexpected restarts",Available(sys)?shutdown.ToString():"Unknown","Kernel-Power 41; not a cause diagnosis");
   a.Tile("Bugcheck records",Available(sys)?bug.Count.ToString():"Unknown","System event 1001");
   bool werAvailable=Available(Rows(r,"Windows Error Reporting"));bool werDedupUnavailable=werAvailable&&a.WerRecords>0&&a.WerMissingIds>0;string werCount=werAvailable&&!werDedupUnavailable?a.WerDistinctIds.ToString():"Unknown";string werNote=werAvailable?a.WerRecords+" records; "+a.WerMissingIds+" without usable IDs":"WER event data unavailable; count is unknown";if(werDedupUnavailable)werNote+="; one or more report IDs are unusable or classification is incomplete, so the distinct count is unknown";a.Tile("WER distinct report IDs",werCount,werNote);
   a.Tile("Storage status",health.Count==0?"Unknown":string.Join(", ",health.Distinct()),"Provider-reported; counters may be missing");
   a.Tile("NTFS dirty bit",dirty.Count==0?"Unknown":string.Join(", ",dirty.Distinct()),"Current snapshot, not file integrity");
   a.Tile("RAM integrity","Not tested","Inventory only; no memory test");
   a.Tile("BIOS / SMBIOS version",a.BiosVersion,"Manufacturer firmware version, not Windows build");
   if(fatal.Count>0)a.Add("Hardware stability","High","Historical evidence: "+fatal.Count+" fatal WHEA records were captured in the selected lookback.","Back up important data; preserve dumps and request vendor hardware evaluation.");
   if(parity.Count>0){
    var top=a.ProcessorIds.First();
    a.Add("Processor / firmware",parity.Count>=2?"High":"Warning","Historical evidence: "+parity.Count+" processor internal parity records were captured in the selected lookback. Most frequent APIC ID: "+top.Label+" ("+top.Count+"). APIC IDs are logical contexts, not physical core numbers.","Verify OEM BIOS version and factory-default voltage/power settings. Preserve WHEA evidence. If repeated at defaults, contact the manufacturer. Recurrence does not establish a defective CPU.");
   } else if(corrected.Count>0)a.Add("Hardware stability",corrected.Count>=2?"High":"Warning","Historical evidence: "+corrected.Count+" corrected WHEA records were captured in the selected lookback.","Inspect WHEA component/error type and firmware settings; no failing component confirmed.");
   var graphics=bug.Count(x=>Bugcheck(x).Equals("0x00000116",StringComparison.OrdinalIgnoreCase));
   var graphicsWer=wer.Count(x=>WerName(x)=="LiveKernelEvent"&&new[]{"141","117"}.Contains(WerCode(x).ToLowerInvariant()));
   if(graphics>0||graphicsWer>0)a.Add("Graphics stability",graphics>0?"High":"Warning","Historical evidence: "+graphics+" VIDEO_TDR_FAILURE bugcheck records; "+graphicsWer+" graphics-timeout WER records (may repeat).","Inspect GPU driver history and dumps; test OEM graphics drivers and display/power settings one change at a time. GPU failure is not established.");
   if(shutdown>0)a.Add("System restarts","Warning","Historical evidence: "+shutdown+" Kernel-Power 41 records were captured in the selected lookback.","Correlate with bugchecks, power events and dumps. Event 41 alone does not identify cause.");
   if(bug.Count>0)a.Add("Crash investigation","Warning","Historical evidence: "+bug.Count+" bugcheck records were captured; dumps are not analyzed.","Open corresponding dumps in Microsoft WinDbg and run !analyze -v. Review symbols and stack before drawing conclusions.");
   foreach(var f in r.Findings.Where(f=>f.Severity=="High"||f.Area=="CHKDSK"||f.Area=="File system"||f.Area=="Storage"&&f.Severity=="Unknown"||f.Area=="Devices"||f.Severity=="Warning"&&f.Area=="System events"))a.Priorities.Add(f);
   if(cap)a.Add("Evidence coverage","Unknown","One or more event collection limits reached.","Counts reflect captured records only, not complete log history.");
   if(!Available(sys))a.Add("Evidence coverage","Unknown","System event evidence unavailable or no matching events returned.","Verify log access and retention; absence of evidence is not proof of health.");
   a.Priorities=a.Priorities.OrderBy(x=>x.Severity=="High"?0:x.Severity=="Warning"?1:x.Severity=="Unknown"?2:3).ToList();
   a.Status=a.Priorities.Any(x=>x.Severity=="High")?"System stability requires attention":a.Priorities.Any(x=>x.Severity=="Warning")?"Review recommended":r.Findings.Any(x=>x.Severity=="Unknown")||a.Priorities.Any(x=>x.Severity=="Unknown")?"Assessment incomplete":"No high-priority findings captured";
   a.Explanation="Rule-based review of the selected historical event window and current inventory, not a diagnosis or health percentage. Two or more corrected hardware records trigger a high investigation priority (a conservative project rule, not a vendor threshold). Missing data and collection limits constrain conclusions. No automatic repairs.";
   return a;
  }
  public static void SelfTest(){
   var r=new Report();var ev=new List<Dictionary<string,object>>();
   for(int i=0;i<3;i++)ev.Add(new Dictionary<string,object>{{"Provider","Microsoft-Windows-WHEA-Logger"},{"Id",19},{"Message","A corrected hardware error has occurred.\nReported by component: Processor Core\nError Type: Internal parity error\nProcessor APIC ID: "+(i==2?4:5)},{"Time","2026-01-01T00:00:00"}});
   ev.Add(new Dictionary<string,object>{{"Provider","Microsoft-Windows-WER-SystemErrorReporting"},{"Id",1001},{"Message","The bugcheck was: 0x00000116 (0x1)."}});
   r.Sections["Hardware and system event timeline"]=ev;
   r.Sections["Windows Error Reporting"]=new List<Dictionary<string,object>>{
    new Dictionary<string,object>{{"Provider","Windows Error Reporting"},{"Log","Application"},{"Id",1001},{"Message","Event Name: LiveKernelEvent\nP1: 141\nReport Id: AAAAAAAA-AAAA-AAAA-AAAA-AAAAAAAAAAAA"}},
    new Dictionary<string,object>{{"Provider","Windows Error Reporting"},{"Log","Application"},{"Id",1001},{"Message","Event Name: LiveKernelEvent\nP1: 141\nReport Id: aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa"}},
    new Dictionary<string,object>{{"Provider","Windows Error Reporting"},{"Log","Application"},{"Id",1001},{"Message","Event Name: BlueScreen"}}};
   var a=Build(r);
   if(a.ProcessorIds.First().Label!="5"||a.ProcessorIds.First().Count!=2||a.WerRecords!=3||a.WerDistinctIds!=1||a.WerMissingIds!=1||a.Status!="System stability requires attention"||!a.CrashCodes.Any(x=>x.Label.Contains("VIDEO_TDR_FAILURE"))||a.BiosVersion!="Unknown"||!a.Priorities.Any(x=>x.Area=="Processor / firmware"&&x.Evidence.StartsWith("Historical evidence:"))||!a.Explanation.Contains("not a diagnosis"))throw new Exception("Assessment regression test failed");
   var single=new Report();single.Sections["Hardware and system event timeline"]=new List<Dictionary<string,object>>{new Dictionary<string,object>{{"Provider","Microsoft-Windows-WHEA-Logger"},{"Id",19},{"Message","Internal parity error\nReported by component: Processor Core"}}};var one=Build(single);if(!one.ProcessorIds.Any(x=>x.Label=="Unknown"&&x.Count==1)||!one.Priorities.Any(x=>x.Area=="Processor / firmware"&&x.Severity=="Warning"))throw new Exception("Missing APIC ID or single-record severity regression failed");
   var fatal=new Report();fatal.Sections["Hardware and system event timeline"]=new List<Dictionary<string,object>>{new Dictionary<string,object>{{"Provider","Microsoft-Windows-WHEA-Logger"},{"Id",18},{"Message","Fatal hardware error"}}};if(!Build(fatal).Priorities.Any(x=>x.Area=="Hardware stability"&&x.Severity=="High"))throw new Exception("Fatal WHEA severity regression failed");
   var noWerIds=new Report();noWerIds.Sections["Windows Error Reporting"]=new List<Dictionary<string,object>>{new Dictionary<string,object>{{"Provider","Windows Error Reporting"},{"Log","Application"},{"Id",1001},{"Message","Event Name: LiveKernelEvent\nP1: 141"}}};var noIdAssessment=Build(noWerIds);if(noIdAssessment.Metrics.First(x=>x.Label=="WER distinct report IDs").Value!="Unknown"||!noIdAssessment.Metrics.First(x=>x.Label=="WER distinct report IDs").Note.Contains("distinct count is unknown"))throw new Exception("WER records without usable IDs must not appear as zero distinct IDs.");
   var graphics=new Report();graphics.Sections["Hardware and system event timeline"]=new List<Dictionary<string,object>>{new Dictionary<string,object>{{"Provider","BugCheck"},{"Id",1001},{"Message","The bugcheck was: 0x00000116 (0x1)."}}};if(!Build(graphics).Priorities.Any(x=>x.Area=="Graphics stability"&&x.Severity=="High"))throw new Exception("Graphics bugcheck severity regression failed");
   var incomplete=new Report();incomplete.Sections["Hardware and system event timeline"]=new List<Dictionary<string,object>>{new Dictionary<string,object>{{"Error","provider unavailable"}}};incomplete.Sections["Windows Error Reporting"]=new List<Dictionary<string,object>>{new Dictionary<string,object>{{"Error","provider unavailable"}}};incomplete.Sections["Physical disks and SSD counters"]=new List<Dictionary<string,object>>{new Dictionary<string,object>{{"Health","Unknown"},{"Temperature",null}}};incomplete.Sections["Volumes and dirty bit"]=new List<Dictionary<string,object>>{new Dictionary<string,object>{{"FileSystem","NTFS"},{"DirtyBit","Unknown"}}};var missing=Build(incomplete);if(missing.Metrics.First(x=>x.Label=="WHEA records").Value!="Unknown"||missing.Metrics.First(x=>x.Label=="Unexpected restarts").Value!="Unknown"||missing.Metrics.First(x=>x.Label=="Bugcheck records").Value!="Unknown"||missing.Metrics.First(x=>x.Label=="WER distinct report IDs").Value!="Unknown"||missing.Metrics.First(x=>x.Label=="Storage status").Value!="Unknown"||missing.Metrics.First(x=>x.Label=="NTFS dirty bit").Value!="Unknown")throw new Exception("Unavailable diagnostics must remain unknown, not zero or healthy.");
   if(Build(new Report()).Status!="Assessment incomplete")throw new Exception("Missing evidence test failed");
  }
 }
}
