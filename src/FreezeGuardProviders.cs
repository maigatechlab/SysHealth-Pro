using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Diagnostics.Eventing.Reader;
using System.Globalization;
using System.Linq;
using System.Management;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Threading;
using Microsoft.Win32;

namespace SysHealthPro {
 public static class FreezeGuardRecorderFactory {
  public static FreezeGuardRecorder Create(Dispatcher uiDispatcher,FreezeGuardRecorderOptions configuration=null){if(uiDispatcher==null)throw new ArgumentNullException("uiDispatcher");var options=(configuration??new FreezeGuardRecorderOptions()).Copy();options.Validate();IFreezeGuardPowerTransitionSource power=options.Enabled?(IFreezeGuardPowerTransitionSource)new FreezeGuardWindowsPowerTransitionSource():new EmptyPowerTransitionSource();return new FreezeGuardRecorder(Advanced.FreezeGuardDataPath,options,new SystemFreezeGuardClock(),FreezeGuardWindowsProviderSet.Create(options),new FreezeGuardDispatcherProbe(uiDispatcher),new FreezeGuardJournalFactory(),new FreezeGuardWindowsBootIdentityProvider(),power);}
 }

 public static class FreezeGuardWindowsProviderSet {
  public static IList<IFreezeGuardProvider> Create(FreezeGuardRecorderOptions options=null){var target=options??new FreezeGuardRecorderOptions();return new List<IFreezeGuardProvider>{new CpuUtilizationProvider(target),new MemoryPressureProvider(target),new DiskLatencyProvider(target),new GpuUtilizationProvider(target),new SsdTemperatureProvider(target),new PowerStateProvider(target),new WindowsEventEvidenceProvider(target)};}
 }

 public sealed class FreezeGuardWindowsBootIdentityProvider:IFreezeGuardBootIdentityProvider {
  public FreezeGuardBootIdentity GetIdentity(){return new FreezeGuardBootIdentity{Id="Unknown",Source="Unknown"};}
 }

 public sealed class FreezeGuardWindowsPowerTransitionSource:IFreezeGuardPowerTransitionSource {
  readonly object gate=new object();readonly ConcurrentQueue<FreezeGuardPowerTransition> pending=new ConcurrentQueue<FreezeGuardPowerTransition>();int count;bool disposed,started;
  public bool Start(){lock(gate){if(disposed)throw new ObjectDisposedException("FreezeGuardWindowsPowerTransitionSource");if(started)return true;SystemEvents.PowerModeChanged+=OnPowerModeChanged;started=true;return true;}}
  void OnPowerModeChanged(object sender,PowerModeChangedEventArgs e){if(disposed||!started||e==null)return;string kind=e.Mode==PowerModes.Suspend?"Suspend":e.Mode==PowerModes.Resume?"Resume":null;if(kind==null||Interlocked.Increment(ref count)>32){Interlocked.Decrement(ref count);return;}pending.Enqueue(new FreezeGuardPowerTransition{Kind=kind,Utc=DateTimeOffset.UtcNow,MonotonicTicks=Stopwatch.GetTimestamp()});}
  public IList<FreezeGuardPowerTransition> Drain(){var result=new List<FreezeGuardPowerTransition>();FreezeGuardPowerTransition value;while(result.Count<16&&pending.TryDequeue(out value)){Interlocked.Decrement(ref count);result.Add(value);}return result;}
  public void Stop(){lock(gate){if(!started)return;SystemEvents.PowerModeChanged-=OnPowerModeChanged;started=false;}}
  public void Dispose(){Stop();lock(gate){if(disposed)return;disposed=true;}while(pending.TryDequeue(out _))Interlocked.Decrement(ref count);}
 }

 public sealed class FreezeGuardDispatcherProbe:IFreezeGuardUiProbe {
  readonly Dispatcher dispatcher;static int pending;
  public FreezeGuardDispatcherProbe(Dispatcher dispatcher){this.dispatcher=dispatcher??throw new ArgumentNullException("dispatcher");}
  public Task<FreezeGuardUiProbeResult> ProbeAsync(CancellationToken cancellationToken){
   cancellationToken.ThrowIfCancellationRequested();if(Interlocked.CompareExchange(ref pending,1,0)!=0)return Task.FromResult(new FreezeGuardUiProbeResult{State=FreezeGuardCodes.TimedOut});
   var completion=new TaskCompletionSource<FreezeGuardUiProbeResult>(TaskCreationOptions.RunContinuationsAsynchronously);long started=Stopwatch.GetTimestamp();DispatcherOperation operation;
   try{operation=dispatcher.BeginInvoke(DispatcherPriority.Background,new Action(()=>{Interlocked.Exchange(ref pending,0);completion.TrySetResult(new FreezeGuardUiProbeResult{State=FreezeGuardCodes.Confirmed,ElapsedTicks=Math.Max(0,Stopwatch.GetTimestamp()-started)});}));operation.Aborted+=(s,e)=>{Interlocked.Exchange(ref pending,0);completion.TrySetResult(new FreezeGuardUiProbeResult{State=FreezeGuardCodes.Unavailable});};}
   catch{Interlocked.Exchange(ref pending,0);return Task.FromResult(new FreezeGuardUiProbeResult{State=FreezeGuardCodes.Unavailable});}
   CancellationTokenRegistration registration=cancellationToken.Register(()=>completion.TrySetResult(new FreezeGuardUiProbeResult{State=FreezeGuardCodes.Unavailable}));return AwaitProbeAsync(completion.Task,registration);
  }
  static async Task<FreezeGuardUiProbeResult> AwaitProbeAsync(Task<FreezeGuardUiProbeResult> task,CancellationTokenRegistration registration){try{return await task.ConfigureAwait(false);}finally{registration.Dispose();}}
 }

 abstract class FreezeGuardWindowsProvider:IFreezeGuardProvider {
  protected readonly FreezeGuardRecorderOptions Options;protected FreezeGuardWindowsProvider(FreezeGuardRecorderOptions options){Options=(options??new FreezeGuardRecorderOptions()).Copy();Options.Validate();}
  public abstract string Key {get;}
  public virtual TimeSpan Interval {get{return Options.ResourceSampleInterval;}}
  public virtual TimeSpan Timeout {get{return Options.ProviderTimeout;}}
  public abstract Task<FreezeGuardProviderSample> CollectAsync(CancellationToken cancellationToken);
  protected static FreezeGuardProviderSample Result(string key,string state,Dictionary<string,double?> metrics=null){return new FreezeGuardProviderSample{ProviderKey=key,State=state,Metrics=metrics??new Dictionary<string,double?>(StringComparer.Ordinal)};}
  protected static double? Number(object value){if(value==null)return null;double n;if(!double.TryParse(Convert.ToString(value,CultureInfo.InvariantCulture),NumberStyles.Float,CultureInfo.InvariantCulture,out n)||double.IsNaN(n)||double.IsInfinity(n)||n<0||n>1.0e15)return null;return n;}
  protected static double? Temperature(object value){if(value==null)return null;double n;if(!double.TryParse(Convert.ToString(value,CultureInfo.InvariantCulture),NumberStyles.Float,CultureInfo.InvariantCulture,out n)||double.IsNaN(n)||double.IsInfinity(n)||n< -100||n>200)return null;return n;}
  protected static ManagementObjectSearcher Search(string scope,string query){return new ManagementObjectSearcher(scope,query,new EnumerationOptions{Timeout=TimeSpan.FromSeconds(2),ReturnImmediately=false});}
 }

 sealed class CpuUtilizationProvider:FreezeGuardWindowsProvider {
  [StructLayout(LayoutKind.Sequential)]struct FileTime{public uint Low;public uint High;public ulong Value{get{return ((ulong)High<<32)|Low;}}}
  [DllImport("kernel32.dll",SetLastError=true)]static extern bool GetSystemTimes(out FileTime idle,out FileTime kernel,out FileTime user);
  readonly object gate=new object();ulong? priorIdle,priorKernel,priorUser;
  public CpuUtilizationProvider(FreezeGuardRecorderOptions options):base(options){}
  public override string Key {get{return "cpu";}}
  public override Task<FreezeGuardProviderSample> CollectAsync(CancellationToken token){token.ThrowIfCancellationRequested();FileTime idle,kernel,user;if(!GetSystemTimes(out idle,out kernel,out user))return Task.FromResult(Result(Key,FreezeGuardCodes.Unavailable));lock(gate){if(!priorIdle.HasValue){priorIdle=idle.Value;priorKernel=kernel.Value;priorUser=user.Value;return Task.FromResult(Result(Key,FreezeGuardCodes.Partial));}ulong idleDelta=Delta(idle.Value,priorIdle.Value),kernelDelta=Delta(kernel.Value,priorKernel.Value),userDelta=Delta(user.Value,priorUser.Value);priorIdle=idle.Value;priorKernel=kernel.Value;priorUser=user.Value;ulong total=kernelDelta+userDelta;if(total==0||idleDelta>total)return Task.FromResult(Result(Key,FreezeGuardCodes.Unavailable));double percent=100.0*(total-idleDelta)/total;if(double.IsNaN(percent)||double.IsInfinity(percent)||percent<0||percent>100)return Task.FromResult(Result(Key,FreezeGuardCodes.Unavailable));return Task.FromResult(Result(Key,FreezeGuardCodes.Confirmed,new Dictionary<string,double?>{{"cpu.utilization.percent",percent}}));}}
  static ulong Delta(ulong current,ulong prior){return current>=prior?current-prior:0;}
 }

 sealed class MemoryPressureProvider:FreezeGuardWindowsProvider {
  [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Auto)]struct MemoryStatusEx{public uint Length;public uint MemoryLoad;public ulong TotalPhys;public ulong AvailablePhys;public ulong TotalPageFile;public ulong AvailablePageFile;public ulong TotalVirtual;public ulong AvailableVirtual;public ulong AvailableExtendedVirtual;}
  [DllImport("kernel32.dll",SetLastError=true,EntryPoint="GlobalMemoryStatusEx")]static extern bool GlobalMemoryStatusEx(ref MemoryStatusEx status);
  public MemoryPressureProvider(FreezeGuardRecorderOptions options):base(options){}
  public override string Key {get{return "memory";}}
  public override Task<FreezeGuardProviderSample> CollectAsync(CancellationToken token){token.ThrowIfCancellationRequested();var status=new MemoryStatusEx{Length=(uint)Marshal.SizeOf(typeof(MemoryStatusEx))};if(!GlobalMemoryStatusEx(ref status)||status.TotalPhys==0||status.AvailablePhys>status.TotalPhys||status.TotalPageFile==0||status.AvailablePageFile>status.TotalPageFile)return Task.FromResult(Result(Key,FreezeGuardCodes.Unavailable));var values=new Dictionary<string,double?>{{"memory.physical.used.bytes",status.TotalPhys-status.AvailablePhys},{"memory.physical.total.bytes",status.TotalPhys},{"memory.commit.used.bytes",status.TotalPageFile-status.AvailablePageFile},{"memory.commit.limit.bytes",status.TotalPageFile}};return Task.FromResult(Result(Key,FreezeGuardCodes.Confirmed,values));}
 }

 sealed class DiskLatencyProvider:FreezeGuardWindowsProvider {
  public DiskLatencyProvider(FreezeGuardRecorderOptions options):base(options){}
  public override string Key {get{return "disk";}}
  public override Task<FreezeGuardProviderSample> CollectAsync(CancellationToken token){token.ThrowIfCancellationRequested();try{using(var search=Search("root\\CIMV2","SELECT AvgDisksecPerRead,AvgDisksecPerWrite,CurrentDiskQueueLength,DiskReadBytesPersec,DiskWriteBytesPersec FROM Win32_PerfFormattedData_PerfDisk_PhysicalDisk WHERE Name='_Total'"))using(var rows=search.Get())foreach(ManagementObject row in rows)using(row){token.ThrowIfCancellationRequested();var metrics=new Dictionary<string,double?>();double? read=Number(row["AvgDisksecPerRead"]),write=Number(row["AvgDisksecPerWrite"]);metrics["disk.read.latency.ms"]=read.HasValue?read.Value*1000.0:(double?)null;metrics["disk.write.latency.ms"]=write.HasValue?write.Value*1000.0:(double?)null;metrics["disk.queue.length"]=Number(row["CurrentDiskQueueLength"]);metrics["disk.read.bytes_per_second"]=Number(row["DiskReadBytesPersec"]);metrics["disk.write.bytes_per_second"]=Number(row["DiskWriteBytesPersec"]);return Task.FromResult(Result(Key,metrics.Values.Any(x=>x.HasValue)?FreezeGuardCodes.Confirmed:FreezeGuardCodes.Partial,metrics));}}catch(OperationCanceledException){throw;}catch{return Task.FromResult(Result(Key,FreezeGuardCodes.Unavailable));}return Task.FromResult(Result(Key,FreezeGuardCodes.Unavailable));}
 }

 sealed class GpuUtilizationProvider:FreezeGuardWindowsProvider {
  public GpuUtilizationProvider(FreezeGuardRecorderOptions options):base(options){}
  public override string Key {get{return "gpu";}}
  public override Task<FreezeGuardProviderSample> CollectAsync(CancellationToken token){token.ThrowIfCancellationRequested();try{double max=0;bool found=false,limited=false;int count=0;using(var search=Search("root\\CIMV2","SELECT UtilizationPercentage FROM Win32_PerfFormattedData_GPUPerformanceCounters_GPUEngine"))using(var rows=search.Get())foreach(ManagementObject row in rows)using(row){if(++count>256){limited=true;break;}token.ThrowIfCancellationRequested();double? value=Number(row["UtilizationPercentage"]);if(value.HasValue){max=Math.Max(max,Math.Min(100.0,value.Value));found=true;}}return Task.FromResult(found?Result(Key,limited?FreezeGuardCodes.Partial:FreezeGuardCodes.Confirmed,new Dictionary<string,double?>{{"gpu.utilization.percent",max}}):Result(Key,limited?FreezeGuardCodes.Partial:FreezeGuardCodes.Unavailable));}catch(OperationCanceledException){throw;}catch{return Task.FromResult(Result(Key,FreezeGuardCodes.Unavailable));}}
 }

 sealed class SsdTemperatureProvider:FreezeGuardWindowsProvider {
  public SsdTemperatureProvider(FreezeGuardRecorderOptions options):base(options){}
  public override string Key {get{return "ssd";}}
  public override TimeSpan Interval {get{return TimeSpan.FromSeconds(Math.Max(30,base.Interval.TotalSeconds));}}
  public override Task<FreezeGuardProviderSample> CollectAsync(CancellationToken token){token.ThrowIfCancellationRequested();try{double max=double.MinValue;bool found=false,limited=false;int count=0;using(var search=new ManagementObjectSearcher(new ManagementScope(@"root\Microsoft\Windows\Storage"),new ObjectQuery("SELECT Temperature FROM MSFT_StorageReliabilityCounter"),new EnumerationOptions{Timeout=TimeSpan.FromSeconds(2),ReturnImmediately=false}))using(var rows=search.Get())foreach(ManagementObject row in rows)using(row){if(++count>64){limited=true;break;}token.ThrowIfCancellationRequested();double? value=Temperature(row["Temperature"]);if(value.HasValue){max=Math.Max(max,value.Value);found=true;}}return Task.FromResult(found?Result(Key,limited?FreezeGuardCodes.Partial:FreezeGuardCodes.Confirmed,new Dictionary<string,double?>{{"ssd.temperature.celsius",max}}):Result(Key,limited?FreezeGuardCodes.Partial:FreezeGuardCodes.Unavailable));}catch(OperationCanceledException){throw;}catch{return Task.FromResult(Result(Key,FreezeGuardCodes.Unavailable));}}
 }

 sealed class PowerStateProvider:FreezeGuardWindowsProvider {
  [StructLayout(LayoutKind.Sequential)]struct SystemPowerStatus{public byte AcLineStatus;public byte BatteryFlag;public byte BatteryLifePercent;public byte SystemStatusFlag;public uint BatteryLifeTime;public uint BatteryFullLifeTime;}
  [DllImport("kernel32.dll",SetLastError=true)]static extern bool GetSystemPowerStatus(out SystemPowerStatus status);
  public PowerStateProvider(FreezeGuardRecorderOptions options):base(options){}
  public override string Key {get{return "power";}}
  public override Task<FreezeGuardProviderSample> CollectAsync(CancellationToken token){token.ThrowIfCancellationRequested();SystemPowerStatus status;if(!GetSystemPowerStatus(out status))return Task.FromResult(Result(Key,FreezeGuardCodes.Unavailable));double? ac=status.AcLineStatus==0?0.0:status.AcLineStatus==1?1.0:(double?)null;double? battery=status.BatteryLifePercent<=100?status.BatteryLifePercent:(double?)null;var values=new Dictionary<string,double?>{{"power.ac_connected",ac},{"power.battery.percent",battery}};return Task.FromResult(Result(Key,values.Values.Any(x=>x.HasValue)?FreezeGuardCodes.Confirmed:FreezeGuardCodes.Unavailable,values));}
 }

 sealed class WindowsEventEvidenceProvider:FreezeGuardWindowsProvider {
  const int ReadCap=1000,EventCap=16;readonly HashSet<string> seen=new HashSet<string>(StringComparer.Ordinal);readonly Queue<string> order=new Queue<string>();
  public WindowsEventEvidenceProvider(FreezeGuardRecorderOptions options):base(options){}
  public override string Key {get{return "events";}}
  public override TimeSpan Interval {get{return Options.EventSampleInterval;}}
  public override Task<FreezeGuardProviderSample> CollectAsync(CancellationToken token){var result=Result(Key,FreezeGuardCodes.Confirmed);var evidence=new List<FreezeGuardEventEvidence>();try{bool limited=ReadChannel("System",86400000L,evidence,token)|ReadChannel("Application",86400000L,evidence,token);if(evidence.Count>EventCap)limited=true;result.Events=evidence.OrderByDescending(x=>ParseUtc(x.UtcTimestamp)).Take(EventCap).ToList();result.State=limited?FreezeGuardCodes.Partial:FreezeGuardCodes.Confirmed;return Task.FromResult(result);}catch(OperationCanceledException){throw;}catch{return Task.FromResult(Result(Key,FreezeGuardCodes.Unavailable));}}
  bool ReadChannel(string channel,long lookbackMs,List<FreezeGuardEventEvidence> output,CancellationToken token){string ids=channel=="System"?"41 or EventID=6008 or EventID=18 or EventID=19 or EventID=4101 or EventID=55 or EventID=98 or EventID=7 or EventID=51 or EventID=153 or EventID=157 or EventID=129 or EventID=1001":"1001 or EventID=1002";string xpath="*[System[TimeCreated[timediff(@SystemTime) <= "+lookbackMs.ToString(CultureInfo.InvariantCulture)+"] and (EventID="+ids+")]]";bool limited=false;using(var reader=new EventLogReader(new EventLogQuery(channel,PathType.LogName,xpath){ReverseDirection=true})){int read=0,matched=0;while(matched<EventCap&&read<ReadCap){token.ThrowIfCancellationRequested();using(EventRecord record=reader.ReadEvent()){if(record==null)break;read++;bool incomplete;var mapped=MapEvent(record,channel,out incomplete);if(incomplete)limited=true;if(mapped==null)continue;string recordId=record.RecordId.HasValue?record.RecordId.Value.ToString(CultureInfo.InvariantCulture):"Unknown-"+read.ToString(CultureInfo.InvariantCulture);string dedupe=channel+"|"+recordId;if(!seen.Add(dedupe))continue;order.Enqueue(dedupe);while(order.Count>2048)seen.Remove(order.Dequeue());output.Add(mapped);matched++;}}if(matched>=EventCap||read>=ReadCap)limited=true;}return limited;}
  FreezeGuardEventEvidence MapEvent(EventRecord record,string channel,out bool incomplete){incomplete=false;string provider=record.ProviderName??"";if(!IsCandidate(provider,channel,record.Id))return null;EventAnalysis analysis;try{analysis=Engine.AnalyzeEventXml(record.ToXml(),provider,channel,record.Id,record.Version);}catch{analysis=new EventAnalysis{Key="Unknown",State="Malformed",Provider=provider,Channel=channel,EventId=record.Id,Version=record.Version};}string key=analysis.Key;
   if(channel=="Application"&&record.Id==1002&&(provider.Equals("Application Hang",StringComparison.OrdinalIgnoreCase)||provider.Equals("Microsoft-Windows-Application-Hang",StringComparison.OrdinalIgnoreCase))){key="ApplicationHang";analysis.State="Confirmed";}
   if(analysis.State!="Confirmed"){incomplete=true;return null;}
   if(key=="Unknown"&&!(channel=="Application"&&record.Id==1001&&(provider.Equals("Windows Error Reporting",StringComparison.OrdinalIgnoreCase)||provider.Equals("Microsoft-Windows-WER-SystemErrorReporting",StringComparison.OrdinalIgnoreCase))))return null;
   uint bug;string bugcheck=null,wer=null,errorSource=null,apic=null;if(analysis.Fields.ContainsKey("BugcheckCode")&&uint.TryParse(analysis.Fields["BugcheckCode"],NumberStyles.None,CultureInfo.InvariantCulture,out bug)&&bug>0)bugcheck="0x"+bug.ToString("X8",CultureInfo.InvariantCulture);if(analysis.Fields.ContainsKey("WerCode"))wer=analysis.Fields["WerCode"];if(analysis.Fields.ContainsKey("ErrorSource"))errorSource=analysis.Fields["ErrorSource"];if(analysis.Fields.ContainsKey("ApicId"))apic=analysis.Fields["ApicId"];
   return new FreezeGuardEventEvidence{Provider=provider,Channel=channel,EventId=record.Id,Version=analysis.Version,RecordId=record.RecordId.HasValue?Math.Max(0,record.RecordId.Value):0,EventCode=key,UtcTimestamp=record.TimeCreated.HasValue?record.TimeCreated.Value.ToUniversalTime().ToString("o",CultureInfo.InvariantCulture):"Unknown",BugcheckCode=bugcheck,WerCode=wer,ErrorSource=errorSource,ProcessorApicId=apic};
  }
  static bool IsCandidate(string provider,string channel,int id){if(channel=="System"){if(id==41)return provider.Equals("Microsoft-Windows-Kernel-Power",StringComparison.OrdinalIgnoreCase);if(id==6008)return provider.Equals("EventLog",StringComparison.OrdinalIgnoreCase)||provider.Equals("Microsoft-Windows-Eventlog",StringComparison.OrdinalIgnoreCase);if(id==18||id==19)return provider.Equals("Microsoft-Windows-WHEA-Logger",StringComparison.OrdinalIgnoreCase);if(id==4101)return provider.Equals("Microsoft-Windows-Display",StringComparison.OrdinalIgnoreCase)||provider.Equals("Display",StringComparison.OrdinalIgnoreCase);if(id==55||id==98)return provider.Equals("Microsoft-Windows-Ntfs",StringComparison.OrdinalIgnoreCase)||provider.Equals("Ntfs",StringComparison.OrdinalIgnoreCase);if(new[]{7,51,153,157}.Contains(id))return provider.Equals("disk",StringComparison.OrdinalIgnoreCase);if(id==129)return new[]{"Microsoft-Windows-StorPort","storport","storahci","iaStorA","iaStorAC","iaStorAVC","iaStorVD"}.Contains(provider,StringComparer.OrdinalIgnoreCase);if(id==1001)return provider.Equals("BugCheck",StringComparison.OrdinalIgnoreCase)||provider.Equals("Microsoft-Windows-WER-SystemErrorReporting",StringComparison.OrdinalIgnoreCase);}if(channel=="Application"){if(id==1001)return provider.Equals("Windows Error Reporting",StringComparison.OrdinalIgnoreCase)||provider.Equals("Microsoft-Windows-WER-SystemErrorReporting",StringComparison.OrdinalIgnoreCase);if(id==1002)return provider.Equals("Application Hang",StringComparison.OrdinalIgnoreCase)||provider.Equals("Microsoft-Windows-Application-Hang",StringComparison.OrdinalIgnoreCase);}return false;}
  static DateTimeOffset ParseUtc(string value){DateTimeOffset time;return DateTimeOffset.TryParse(value,CultureInfo.InvariantCulture,DateTimeStyles.AssumeUniversal|DateTimeStyles.AdjustToUniversal,out time)?time:DateTimeOffset.MinValue;}
 }
}
