using System;
using System.Collections.Generic;
using System.Diagnostics.Eventing.Reader;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Management;
using System.Text.RegularExpressions;
using System.Threading;
using System.Security.Principal;

namespace SysHealthPro {
 public sealed class Finding {
  public string Area {get;set;} public string Severity {get;set;} public string Evidence {get;set;} public string Action {get;set;}
 }
 public sealed class Report {
#if PREVIEW_BUILD
  public string Version {get;set;} = "3.2.0-preview.1";
#elif STORE_BUILD
  public string Version {get;set;} = "3.1.2";
#else
  public string Version {get;set;} = "3.2.0-preview.1";
#endif
  public string Computer {get;set;} = Environment.MachineName;
  public string ScanTime {get;set;} = DateTimeOffset.Now.ToString("o");
  public int Days {get;set;}
  public Assessment OverallAssessment {get;set;}
  public bool IsElevated {get;set;}
  public List<Finding> Findings {get;set;} = new List<Finding>();
  public Dictionary<string,List<Dictionary<string,object>>> Sections {get;set;} = new Dictionary<string,List<Dictionary<string,object>>>();
  public string[] Limitations {get;set;} = new[] {"Read-only snapshot; no repair or file-content validation.","Missing counters are unknown, not zero. Storage provider support varies.","CHKDSK parser expects English. Zero bad sectors is not a full SSD health test.","Events are selected and capped; absence is not proof of health. Timestamps do not prove causation.","Crash dumps are inventoried, not analyzed. No stress or memory test is run."};
  public void Add(string area,string severity,string evidence,string action) { Findings.Add(new Finding{Area=area,Severity=severity,Evidence=evidence,Action=action}); }
 }
 public sealed class CheckResult {
  public string Volume {get;set;} public string Status {get;set;}
  public bool BitmapCorrected {get;set;} public bool NoFurtherAction {get;set;} public bool SurfaceStagesReported {get;set;}
  public long? FileRecords {get;set;} public long? BadFileRecords {get;set;} public long? OrphansRecovered {get;set;} public long? BadSectorKB {get;set;} public long? UnusedSecurityDescriptors {get;set;} public long? TotalKB {get;set;} public long? AvailableKB {get;set;}
 }
 public static class Engine {
  const string Storage = @"root\Microsoft\Windows\Storage", Cim = @"root\cimv2";
  static readonly Regex SystemProviders = new Regex(@"(^disk$|nvme|storahci|storport|iastor|ntfs|whea|^display$|nvlddmkm|igfx|amdkmdag|kernel-power|bugcheck|wer-systemerrorreporting|memorydiagnostics-results|^eventlog$)",RegexOptions.IgnoreCase);
  static bool Has(string s,string pattern) { return Regex.IsMatch(s??"",pattern,RegexOptions.IgnoreCase|RegexOptions.Multiline); }
  static long? Number(string s,string pattern) { var m=Regex.Match(s??"",pattern,RegexOptions.IgnoreCase|RegexOptions.Multiline); long v; return m.Success && long.TryParse(m.Groups[1].Value.Replace(",",""),NumberStyles.None,CultureInfo.InvariantCulture,out v)? (long?)v:null; }
  public static CheckResult ParseCheck(string s) {
   s=s??""; var vol=Regex.Match(s,@"Checking file system on\s+([A-Z]:)",RegexOptions.IgnoreCase);
   return new CheckResult { Volume=vol.Success?vol.Groups[1].Value.ToUpperInvariant():"Unknown",Status=Has(s,"Windows has made corrections to the file system")?"Corrections reported":Has(s,"found no problems|found no errors|no problems were found")?"No problems reported":"Unknown / review raw report", BitmapCorrected=Has(s,"Correcting errors in the Volume Bitmap"),NoFurtherAction=Has(s,"No further action is required"),SurfaceStagesReported=Has(s,"Stage 4:.*(?:bad clusters|user file data)")&&Has(s,"Stage 5:"),FileRecords=Number(s,@"^\s*([\d,]+) file records processed"),BadFileRecords=Number(s,@"^\s*([\d,]+) bad file records processed"),OrphansRecovered=Number(s,@"^\s*([\d,]+) unindexed files recovered to lost and found"),BadSectorKB=Number(s,@"^\s*([\d,]+) KB in bad sectors"),UnusedSecurityDescriptors=Number(s,@"^\s*(?:Cleaning up\s+)?([\d,]+) unused security descriptors"),TotalKB=Number(s,@"^\s*([\d,]+) KB total disk space"),AvailableKB=Number(s,@"^\s*([\d,]+) KB available on disk")};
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
     rows.Add(Row("Time",e.TimeCreated.HasValue?e.TimeCreated.Value.ToString("o"):null,"Log",log,"Id",e.Id,"Provider",e.ProviderName,"Level",e.Level,"RecordId",e.RecordId,"Message",msg));}}
   }
   if(rows.Count==cap||examined==readCap)r.Add(log,"Info","Event collection limit reached.","Counts reflect captured events only; use Event Viewer for complete history.");return rows;
  }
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
     bool high=p.BadSectorKB>0||p.BadFileRecords>0||p.OrphansRecovered>0;
     r.Add("CHKDSK",high?"High":p.Status=="Corrections reported"?"Warning":p.Status=="No problems reported"?"Info":"Unknown",p.Volume+" at "+Text(row["Time"])+": "+p.Status+"; bitmap correction="+p.BitmapCorrected+"; bad sector KB="+Text(p.BadSectorKB)+"; bad records="+Text(p.BadFileRecords)+"; orphan recovery="+Text(p.OrphansRecovered),high?"Back up and examine full report; verify storage and file integrity.":"Historical result; verify current dirty bit and SSD health. Unknown fields require raw log review.");}
   },progress,token);
   Section(r,"Hardware and system event timeline",rows=>{
    var ev=Events("System","*[System["+time+" and (Level=1 or Level=2 or Level=3 or EventID=41 or EventID=1001 or EventID=4101 or EventID=6008 or EventID=1201 or EventID=1101 or EventID=1102)]]",e=>SystemProviders.IsMatch(e.ProviderName??""),500,token,r);rows.AddRange(ev);
    foreach(var g in ev.GroupBy(x=>Text(x["Provider"])+" / "+Text(x["Id"]))){var e=g.First();var provider=Text(e["Provider"]);int id=(int)e["Id"];bool high=(Has(provider,"whea")&&id==18)||(IsStorage(provider)&&new[]{7,51,55,98,129,153,157}.Contains(id));r.Add("System events",high?"High":Has(provider,"memorydiagnostics")&&id==1201?"Info":"Warning","Historical window: "+g.Key+" — "+g.Count()+" captured; latest "+Text(e["Time"]),high?"Prioritize backup and investigate hardware/storage path.":"Review event message and nearby timestamps; Event 41 and correlation alone do not identify cause.");}
   },progress,token);
   Section(r,"GPU and display",rows=>Query(Cim,"SELECT Name,DriverVersion,DriverDate,Status,ConfigManagerErrorCode,CurrentHorizontalResolution,CurrentVerticalResolution,CurrentRefreshRate FROM Win32_VideoController",o=>rows.Add(Props(o,"Name DriverVersion DriverDate Status ConfigManagerErrorCode CurrentHorizontalResolution CurrentVerticalResolution CurrentRefreshRate")),token),progress,token);
   Section(r,"Problem devices",rows=>Query(Cim,"SELECT Name,PNPClass,ConfigManagerErrorCode,Status FROM Win32_PnPEntity WHERE ConfigManagerErrorCode <> 0",o=>{var d=Props(o,"Name PNPClass ConfigManagerErrorCode Status");rows.Add(d);r.Add("Devices","Warning",Text(d["Name"])+" error code "+Text(d["ConfigManagerErrorCode"]),"Review device status in Device Manager.");},token),progress,token);
   Section(r,"Crash dump inventory",rows=>{string root=Environment.GetFolderPath(Environment.SpecialFolder.Windows);foreach(var dir in new[]{Path.Combine(root,"Minidump"),Path.Combine(root,"LiveKernelReports")}){token.ThrowIfCancellationRequested();if(!Directory.Exists(dir))continue;foreach(var f in new DirectoryInfo(dir).EnumerateFiles("*.dmp",SearchOption.AllDirectories).OrderByDescending(x=>x.LastWriteTimeUtc).Take(30))rows.Add(Row("Path",f.FullName,"Modified",f.LastWriteTime.ToString("o"),"Bytes",f.Length));}var full=new FileInfo(Path.Combine(root,"MEMORY.DMP"));if(full.Exists)rows.Add(Row("Path",full.FullName,"Modified",full.LastWriteTime.ToString("o"),"Bytes",full.Length));},progress,token);
   Section(r,"Windows Error Reporting",rows=>{var ev=Events("Application","*[System["+time+" and EventID=1001]]",e=>Has(e.ProviderName,"Windows Error Reporting"),500,token,r);rows.AddRange(ev.Where(e=>Has(Text(e["Message"]),"LiveKernelEvent|BlueScreen")));if(rows.Count>0)r.Add("Crash reports","Warning","Historical window: "+rows.Count+" captured LiveKernelEvent or BlueScreen reports.","Inspect event details and dump files; no dump analysis was performed.");},progress,token);
   Section(r,"Code Integrity (app blocking)",rows=>rows.AddRange(Events("Microsoft-Windows-CodeIntegrity/Operational","*[System["+time+" and (EventID=3076 or EventID=3077 or EventID=3089)]]",e=>true,200,token,r)),progress,token);
   Section(r,"AppLocker script and MSI events",rows=>rows.AddRange(Events("Microsoft-Windows-AppLocker/MSI and Script","*[System["+time+" and (EventID=8028 or EventID=8029 or EventID=8006 or EventID=8007)]]",e=>true,200,token,r)),progress,token);
   progress.Report("Building overall assessment");token.ThrowIfCancellationRequested();r.OverallAssessment=Assessment.Build(r);
   return r;
  }
 }
}
