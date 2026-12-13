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
  static readonly Lazy<Dictionary<string,FreezeGuardCoalescingProvider>> shared=new Lazy<Dictionary<string,FreezeGuardCoalescingProvider>>(CreateShared);
  static readonly ConcurrentDictionary<string,ProviderExecutionCounter> dedicatedCounts=new ConcurrentDictionary<string,ProviderExecutionCounter>(StringComparer.Ordinal);
  static Dictionary<string,FreezeGuardCoalescingProvider> CreateShared(){var options=new FreezeGuardRecorderOptions();return new Dictionary<string,FreezeGuardCoalescingProvider>(StringComparer.Ordinal){{"cpu",new FreezeGuardCoalescingProvider(new CpuUtilizationProvider(options))},{"memory",new FreezeGuardCoalescingProvider(new MemoryPressureProvider(options))},{"ssd",new FreezeGuardCoalescingProvider(new SsdTemperatureProvider(options))}};}
  public static IList<IFreezeGuardProvider> Create(FreezeGuardRecorderOptions options=null){var target=options??new FreezeGuardRecorderOptions();var providers=shared.Value;return new List<IFreezeGuardProvider>{providers["cpu"],providers["memory"],new FreezeGuardCountingProvider(new DiskLatencyProvider(target),dedicatedCounts),new FreezeGuardCountingProvider(new GpuUtilizationProvider(target),dedicatedCounts),providers["ssd"],new FreezeGuardCountingProvider(new PowerStateProvider(target),dedicatedCounts),new FreezeGuardCountingProvider(new WindowsEventEvidenceProvider(target),dedicatedCounts)};}
  internal static IDictionary<string,long> SharedExecutionCounts(){var counts=shared.Value.ToDictionary(x=>x.Key,x=>x.Value.ExecutionCount,StringComparer.Ordinal);foreach(var value in dedicatedCounts){var counter=value.Value;counts[value.Key]=Interlocked.Read(ref counter.Count);}return counts;}
  public static Task<FreezeGuardProviderSample[]> SampleMonitorAsync(CancellationToken token){var providers=shared.Value.Values.ToArray();return SampleMonitorCoreAsync(providers,token);}
  static async Task<FreezeGuardProviderSample[]> SampleMonitorCoreAsync(FreezeGuardCoalescingProvider[] providers,CancellationToken token){var tasks=providers.Select(x=>x.CollectAsync(token)).ToArray();var output=new List<FreezeGuardProviderSample>();for(int i=0;i<tasks.Length;i++){Task<FreezeGuardProviderSample> task=tasks[i];Task winner=await Task.WhenAny(task,Task.Delay(TimeSpan.FromSeconds(3),token)).ConfigureAwait(false);if(winner!=task){output.Add(new FreezeGuardProviderSample{ProviderKey=providers[i].Key,State=token.IsCancellationRequested?FreezeGuardCodes.Unavailable:FreezeGuardCodes.TimedOut});continue;}try{output.Add(await task.ConfigureAwait(false));}catch{output.Add(new FreezeGuardProviderSample{ProviderKey=providers[i].Key,State=FreezeGuardCodes.Error});}}return output.ToArray();}
 }

 internal sealed class ProviderExecutionCounter {public long Count;}
 internal sealed class FreezeGuardCountingProvider:IFreezeGuardProvider {
  readonly IFreezeGuardProvider inner;readonly ConcurrentDictionary<string,ProviderExecutionCounter> counts;
  public FreezeGuardCountingProvider(IFreezeGuardProvider inner,ConcurrentDictionary<string,ProviderExecutionCounter> counts){this.inner=inner??throw new ArgumentNullException("inner");this.counts=counts??throw new ArgumentNullException("counts");}
  public string Key{get{return inner.Key;}}public TimeSpan Interval{get{return inner.Interval;}}public TimeSpan Timeout{get{return inner.Timeout;}}
  public Task<FreezeGuardProviderSample> CollectAsync(CancellationToken token){var counter=counts.GetOrAdd(Key,_=>new ProviderExecutionCounter());Interlocked.Increment(ref counter.Count);return inner.CollectAsync(token);}
 }

 internal sealed class FreezeGuardCoalescingProvider:IFreezeGuardProvider {
  readonly object gate=new object();readonly IFreezeGuardProvider inner;readonly IFreezeGuardClock clock=new SystemFreezeGuardClock();Task<FreezeGuardProviderSample> active;FreezeGuardProviderSample latest;long lastCompleted,calls;
  public FreezeGuardCoalescingProvider(IFreezeGuardProvider inner){this.inner=inner??throw new ArgumentNullException("inner");}
  public long ExecutionCount{get{return Interlocked.Read(ref calls);}}
  public string Key{get{return inner.Key;}}public TimeSpan Interval{get{return inner.Interval;}}public TimeSpan Timeout{get{return inner.Timeout;}}
  public Task<FreezeGuardProviderSample> CollectAsync(CancellationToken token){token.ThrowIfCancellationRequested();lock(gate){long now=clock.MonotonicTicks;if(active!=null)return active;if(latest!=null&&now>=lastCompleted&&(double)(now-lastCompleted)/clock.MonotonicFrequency<Math.Max(1,Interval.TotalSeconds))return Task.FromResult(Clone(latest));var completion=new TaskCompletionSource<FreezeGuardProviderSample>(TaskCreationOptions.RunContinuationsAsynchronously);active=completion.Task;Task.Run(async()=>{Interlocked.Increment(ref calls);FreezeGuardProviderSample sample;try{sample=await inner.CollectAsync(CancellationToken.None).ConfigureAwait(false);sample=FreezeGuardPrivacy.SafeSample(sample,Key);}catch{sample=new FreezeGuardProviderSample{ProviderKey=Key,State=FreezeGuardCodes.Unavailable};}lock(gate){latest=sample;lastCompleted=clock.MonotonicTicks;active=null;}completion.TrySetResult(Clone(sample));});return active;}}
  public FreezeGuardProviderSample Latest{get{lock(gate)return latest==null?null:Clone(latest);}}
  static FreezeGuardProviderSample Clone(FreezeGuardProviderSample value){return new FreezeGuardProviderSample{ProviderKey=value.ProviderKey,State=value.State,Metrics=new Dictionary<string,double?>(value.Metrics??new Dictionary<string,double?>(),StringComparer.Ordinal),Events=(value.Events??new List<FreezeGuardEventEvidence>()).ToList(),TemperaturesCelsius=(value.TemperaturesCelsius??new List<double>()).ToList()};}
 }

 public sealed class FreezeGuardWindowsBootIdentityProvider:IFreezeGuardBootIdentityProvider {
  public FreezeGuardBootIdentity GetIdentity(){
   try{const string xpath="*[System[Provider[@Name='Microsoft-Windows-Kernel-General'] and EventID=12]]";using(var reader=new EventLogReader(new EventLogQuery("System",PathType.LogName,xpath){ReverseDirection=true,TolerateQueryErrors=true}))using(EventRecord record=reader.ReadEvent()){
     return FromKernelGeneralStartEvent(record==null?(int?)null:record.Id,record==null?null:record.ProviderName,record==null?null:record.RecordId,record==null?null:record.TimeCreated);
    }}catch{return new FreezeGuardBootIdentity();}
  }
  internal static FreezeGuardBootIdentity FromKernelGeneralStartEvent(int? eventId,string provider,long? recordId,DateTime? timeCreated){
   if(eventId!=12||!string.Equals(provider,"Microsoft-Windows-Kernel-General",StringComparison.OrdinalIgnoreCase)||!recordId.HasValue||recordId.Value<0||!timeCreated.HasValue)return new FreezeGuardBootIdentity();DateTimeOffset bootTime;
   try{bootTime=new DateTimeOffset(timeCreated.Value).ToUniversalTime();}catch{return new FreezeGuardBootIdentity();}
   string id="KG12-"+recordId.Value.ToString("X",CultureInfo.InvariantCulture);return new FreezeGuardBootIdentity{Id=id,Source="KernelGeneralEvent12BestEffort",BootTimeUtc=bootTime.ToString("o",CultureInfo.InvariantCulture)};
  }
 }

 public interface IFreezeGuardRecoveryContextProvider {
  Task<FreezeGuardAnalysisContext> CollectAsync(DateTimeOffset recoveryUtc,CancellationToken cancellationToken);
 }

 /// <summary>Bounded, read-only evidence collection used when reviewing recovered sessions.</summary>
 public sealed class FreezeGuardRecoveryContextProvider:IFreezeGuardRecoveryContextProvider {
  static int bootWorker,eventWorker;
  readonly IFreezeGuardBootIdentityProvider boot;
  readonly IFreezeGuardProvider events;
  readonly TimeSpan timeout;
  public FreezeGuardRecoveryContextProvider(IFreezeGuardBootIdentityProvider bootProvider,IFreezeGuardProvider eventProvider,TimeSpan timeout){
   boot=bootProvider??new FreezeGuardWindowsBootIdentityProvider();events=eventProvider??new WindowsEventEvidenceProvider(new FreezeGuardRecorderOptions());
   if(timeout<TimeSpan.FromMilliseconds(100)||timeout>TimeSpan.FromSeconds(10))throw new ArgumentOutOfRangeException("timeout");this.timeout=timeout;
  }
  public async Task<FreezeGuardAnalysisContext> CollectAsync(DateTimeOffset recoveryUtc,CancellationToken cancellationToken){
   cancellationToken.ThrowIfCancellationRequested();var context=new FreezeGuardAnalysisContext{RecoveryUtc=recoveryUtc.ToUniversalTime(),RecoveryMonotonicTicks=Stopwatch.GetTimestamp(),RecoveryMonotonicFrequency=Stopwatch.Frequency};
   var bootTask=CollectBootAsync(cancellationToken);var eventTask=CollectEventsAsync(cancellationToken);await Task.WhenAll(bootTask,eventTask).ConfigureAwait(false);
   FreezeGuardBootIdentity identity=await bootTask.ConfigureAwait(false);FreezeGuardProviderSample sample=await eventTask.ConfigureAwait(false);
   context.CurrentBootId=Safe(identity==null?null:identity.Id);context.CurrentBootIdentitySource=Safe(identity==null?null:identity.Source);context.CurrentBootTimeUtc=SafeTimestamp(identity==null?null:identity.BootTimeUtc);
   context.BootEvidenceState=context.CurrentBootId=="Unknown"?FreezeGuardCodes.Unavailable:context.CurrentBootIdentitySource=="PlatformStableBootIdentifier"?FreezeGuardCodes.Confirmed:FreezeGuardCodes.Partial;
   context.CurrentEvents=(sample==null?new List<FreezeGuardEventEvidence>():FreezeGuardPrivacy.SafeEvents(sample.Events));context.EventEvidenceState=sample==null?FreezeGuardCodes.Unknown:sample.State;
   return context;
  }
  async Task<FreezeGuardBootIdentity> CollectBootAsync(CancellationToken token){
   if(Interlocked.CompareExchange(ref bootWorker,1,0)!=0)return new FreezeGuardBootIdentity();
   var work=Task.Run(()=>{try{return boot.GetIdentity()??new FreezeGuardBootIdentity();}catch{return new FreezeGuardBootIdentity();}finally{Interlocked.Exchange(ref bootWorker,0);}});
   Task winner=await Task.WhenAny(work,Task.Delay(timeout,token)).ConfigureAwait(false);if(winner!=work)return new FreezeGuardBootIdentity();try{return await work.ConfigureAwait(false);}catch{return new FreezeGuardBootIdentity();}
  }
  async Task<FreezeGuardProviderSample> CollectEventsAsync(CancellationToken token){
   if(Interlocked.CompareExchange(ref eventWorker,1,0)!=0)return new FreezeGuardProviderSample{ProviderKey="events",State=FreezeGuardCodes.TimedOut};
   var work=Task.Run(async()=>{try{return FreezeGuardPrivacy.SafeSample(await events.CollectAsync(CancellationToken.None).ConfigureAwait(false),"events");}catch{return new FreezeGuardProviderSample{ProviderKey="events",State=FreezeGuardCodes.Error};}finally{Interlocked.Exchange(ref eventWorker,0);}});
   Task winner=await Task.WhenAny(work,Task.Delay(timeout,token)).ConfigureAwait(false);if(winner!=work)return new FreezeGuardProviderSample{ProviderKey="events",State=FreezeGuardCodes.TimedOut};try{return await work.ConfigureAwait(false);}catch{return new FreezeGuardProviderSample{ProviderKey="events",State=FreezeGuardCodes.Error};}
  }
  static string Safe(string value){return string.IsNullOrWhiteSpace(value)||value.Length>64||value.Any(c=>!(char.IsLetterOrDigit(c)||c=='-'||c=='_'||c==':'||c=='.'))?"Unknown":value;}
  static string SafeTimestamp(string value){DateTimeOffset parsed;return value!=null&&value.Length<=40&&DateTimeOffset.TryParse(value,CultureInfo.InvariantCulture,DateTimeStyles.AssumeUniversal|DateTimeStyles.AdjustToUniversal,out parsed)?parsed.ToUniversalTime().ToString("o",CultureInfo.InvariantCulture):"Unknown";}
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
  protected static ulong? Unsigned(object value){if(value==null)return null;try{return Convert.ToUInt64(value,CultureInfo.InvariantCulture);}catch{return null;}}
  protected static double? Temperature(object value){if(value==null)return null;double n;if(!double.TryParse(Convert.ToString(value,CultureInfo.InvariantCulture),NumberStyles.Float,CultureInfo.InvariantCulture,out n)||double.IsNaN(n)||double.IsInfinity(n)||n< -100||n>200)return null;return n;}
  protected static ManagementObjectSearcher Search(string scope,string query){return new ManagementObjectSearcher(scope,query,new EnumerationOptions{Timeout=TimeSpan.FromSeconds(2),ReturnImmediately=false});}
 }

 sealed class CpuUtilizationProvider:FreezeGuardWindowsProvider {
  [StructLayout(LayoutKind.Sequential)]struct FileTime{public uint Low;public uint High;public ulong Value{get{return ((ulong)High<<32)|Low;}}}
  [DllImport("kernel32.dll",SetLastError=true)]static extern bool GetSystemTimes(out FileTime idle,out FileTime kernel,out FileTime user);
  readonly object gate=new object();ulong? priorIdle,priorKernel,priorUser;
  public CpuUtilizationProvider(FreezeGuardRecorderOptions options):base(options){}
  public override string Key {get{return "cpu";}}
  public override Task<FreezeGuardProviderSample> CollectAsync(CancellationToken token){token.ThrowIfCancellationRequested();FileTime idle,kernel,user;if(!GetSystemTimes(out idle,out kernel,out user))return Task.FromResult(Result(Key,FreezeGuardCodes.Unavailable));lock(gate){if(!priorIdle.HasValue){priorIdle=idle.Value;priorKernel=kernel.Value;priorUser=user.Value;return Task.FromResult(Result(Key,FreezeGuardCodes.Partial));}if(idle.Value<priorIdle.Value||kernel.Value<priorKernel.Value||user.Value<priorUser.Value){priorIdle=idle.Value;priorKernel=kernel.Value;priorUser=user.Value;return Task.FromResult(Result(Key,FreezeGuardCodes.Partial));}ulong idleDelta=idle.Value-priorIdle.Value,kernelDelta=kernel.Value-priorKernel.Value,userDelta=user.Value-priorUser.Value;priorIdle=idle.Value;priorKernel=kernel.Value;priorUser=user.Value;if(kernelDelta>ulong.MaxValue-userDelta)return Task.FromResult(Result(Key,FreezeGuardCodes.Unavailable));ulong total=kernelDelta+userDelta;if(total==0||idleDelta>total)return Task.FromResult(Result(Key,FreezeGuardCodes.Unavailable));double percent=100.0*(total-idleDelta)/total;if(double.IsNaN(percent)||double.IsInfinity(percent)||percent<0||percent>100)return Task.FromResult(Result(Key,FreezeGuardCodes.Unavailable));return Task.FromResult(Result(Key,FreezeGuardCodes.Confirmed,new Dictionary<string,double?>{{"cpu.utilization.percent",percent}}));}}
 }

 sealed class MemoryPressureProvider:FreezeGuardWindowsProvider {
  [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Auto)]struct MemoryStatusEx{public uint Length;public uint MemoryLoad;public ulong TotalPhys;public ulong AvailablePhys;public ulong TotalPageFile;public ulong AvailablePageFile;public ulong TotalVirtual;public ulong AvailableVirtual;public ulong AvailableExtendedVirtual;}
  [StructLayout(LayoutKind.Sequential)]struct PerformanceInformation{public uint Size;public UIntPtr CommitTotal;public UIntPtr CommitLimit;public UIntPtr CommitPeak;public UIntPtr PhysicalTotal;public UIntPtr PhysicalAvailable;public UIntPtr SystemCache;public UIntPtr KernelTotal;public UIntPtr KernelPaged;public UIntPtr KernelNonpaged;public UIntPtr PageSize;public uint HandleCount;public uint ProcessCount;public uint ThreadCount;}
  [DllImport("kernel32.dll",SetLastError=true,EntryPoint="GlobalMemoryStatusEx")]static extern bool GlobalMemoryStatusEx(ref MemoryStatusEx status);
  [DllImport("psapi.dll",SetLastError=true,EntryPoint="GetPerformanceInfo")]static extern bool GetPerformanceInfo(ref PerformanceInformation information,uint size);
  public MemoryPressureProvider(FreezeGuardRecorderOptions options):base(options){}
  public override string Key {get{return "memory";}}
  public override Task<FreezeGuardProviderSample> CollectAsync(CancellationToken token){token.ThrowIfCancellationRequested();var status=new MemoryStatusEx{Length=(uint)Marshal.SizeOf(typeof(MemoryStatusEx))};if(!GlobalMemoryStatusEx(ref status)||status.TotalPhys==0||status.AvailablePhys>status.TotalPhys)return Task.FromResult(Result(Key,FreezeGuardCodes.Unavailable));var values=new Dictionary<string,double?>{{"memory.physical.used.bytes",status.TotalPhys-status.AvailablePhys},{"memory.physical.total.bytes",status.TotalPhys},{"memory.commit.used.bytes",null},{"memory.commit.limit.bytes",null}};var performance=new PerformanceInformation{Size=(uint)Marshal.SizeOf(typeof(PerformanceInformation))};double usedBytes,limitBytes;if(GetPerformanceInfo(ref performance,performance.Size)&&performance.PageSize.ToUInt64()>0&&FreezeGuardMemoryCounterMath.TryPageBytes(performance.CommitTotal.ToUInt64(),performance.PageSize.ToUInt64(),out usedBytes)&&FreezeGuardMemoryCounterMath.TryPageBytes(performance.CommitLimit.ToUInt64(),performance.PageSize.ToUInt64(),out limitBytes)&&limitBytes>0&&usedBytes<=limitBytes){values["memory.commit.used.bytes"]=usedBytes;values["memory.commit.limit.bytes"]=limitBytes;return Task.FromResult(Result(Key,FreezeGuardCodes.Confirmed,values));}return Task.FromResult(Result(Key,FreezeGuardCodes.Partial,values));}
 }

 internal static class FreezeGuardMemoryCounterMath {
  public static bool TryPageBytes(ulong pages,ulong pageSize,out double bytes){bytes=0;if(pageSize==0||pages>ulong.MaxValue/pageSize)return false;ulong total=pages*pageSize;if(total>1000000000000000UL)return false;bytes=total;return true;}
 }

 internal sealed class FreezeGuardDiskCounterSnapshot {
  public ulong ReadElapsedTicks,ReadOperations,WriteElapsedTicks,WriteOperations,ReadBytes,WriteBytes,Timestamp,Frequency,Queue;
 }
 internal static class FreezeGuardDiskCounterMath {
  public static FreezeGuardProviderSample Difference(FreezeGuardDiskCounterSnapshot prior,FreezeGuardDiskCounterSnapshot current){var metrics=new Dictionary<string,double?>();if(current==null)return new FreezeGuardProviderSample{ProviderKey="disk",State=FreezeGuardCodes.Unavailable};metrics["disk.queue.length"]=current.Queue; if(prior==null)return new FreezeGuardProviderSample{ProviderKey="disk",State=FreezeGuardCodes.Partial,Metrics=metrics};
   if(current.Frequency==0||current.Frequency!=prior.Frequency||current.Timestamp<=prior.Timestamp)return new FreezeGuardProviderSample{ProviderKey="disk",State=FreezeGuardCodes.Partial,Metrics=metrics};double seconds=(double)(current.Timestamp-prior.Timestamp)/current.Frequency;if(seconds<=0||double.IsNaN(seconds)||double.IsInfinity(seconds))return new FreezeGuardProviderSample{ProviderKey="disk",State=FreezeGuardCodes.Partial,Metrics=metrics};
   bool readBytes=Rate(current.ReadBytes,prior.ReadBytes,seconds,out double readBytesRate);bool writeBytes=Rate(current.WriteBytes,prior.WriteBytes,seconds,out double writeBytesRate);bool readOps=Rate(current.ReadOperations,prior.ReadOperations,seconds,out double readOpsRate);bool writeOps=Rate(current.WriteOperations,prior.WriteOperations,seconds,out double writeOpsRate);
   if(readBytes)metrics["disk.read.bytes_per_second"]=readBytesRate;if(writeBytes)metrics["disk.write.bytes_per_second"]=writeBytesRate;if(readOps)metrics["disk.read.operations_per_second"]=readOpsRate;if(writeOps)metrics["disk.write.operations_per_second"]=writeOpsRate;
   bool readLatency=AverageLatency(current.ReadElapsedTicks,prior.ReadElapsedTicks,current.ReadOperations,prior.ReadOperations,current.Frequency,out double readMs);bool writeLatency=AverageLatency(current.WriteElapsedTicks,prior.WriteElapsedTicks,current.WriteOperations,prior.WriteOperations,current.Frequency,out double writeMs);metrics["disk.read.latency.ms"]=readLatency?readMs:(double?)null;metrics["disk.write.latency.ms"]=writeLatency?writeMs:(double?)null;
   bool anyIo=readOps&&writeOps&&(current.ReadOperations>prior.ReadOperations||current.WriteOperations>prior.WriteOperations);
   bool complete=readBytes&&writeBytes&&readOps&&writeOps&&current.Queue<=100000&&((current.ReadOperations==prior.ReadOperations)||readLatency)&&((current.WriteOperations==prior.WriteOperations)||writeLatency)&&anyIo;
   return new FreezeGuardProviderSample{ProviderKey="disk",State=complete?FreezeGuardCodes.Confirmed:FreezeGuardCodes.Partial,Metrics=metrics};
  }
  static bool Rate(ulong current,ulong prior,double seconds,out double rate){rate=0;if(current<prior)return false;rate=(double)(current-prior)/seconds;return Valid(rate);}
  static bool AverageLatency(ulong currentTicks,ulong priorTicks,ulong currentOps,ulong priorOps,ulong frequency,out double milliseconds){milliseconds=0;if(currentOps<=priorOps||currentTicks<priorTicks||frequency==0)return false;double seconds=((double)(currentTicks-priorTicks)/frequency)/(double)(currentOps-priorOps);milliseconds=seconds*1000.0;return Valid(milliseconds)&&milliseconds<=3600000.0;}
  static bool Valid(double value){return !double.IsNaN(value)&&!double.IsInfinity(value)&&value>=0&&value<=1.0e15;}
 }
 sealed class DiskLatencyProvider:FreezeGuardWindowsProvider {
  readonly object gate=new object();FreezeGuardDiskCounterSnapshot prior;
  public DiskLatencyProvider(FreezeGuardRecorderOptions options):base(options){}
  public override string Key {get{return "disk";}}
  public override Task<FreezeGuardProviderSample> CollectAsync(CancellationToken token){token.ThrowIfCancellationRequested();try{using(var search=Search("root\\CIMV2","SELECT AvgDiskSecPerRead,AvgDiskSecPerRead_Base,AvgDiskSecPerWrite,AvgDiskSecPerWrite_Base,CurrentDiskQueueLength,DiskReadBytesPerSec,DiskWriteBytesPerSec,Timestamp_PerfTime,Frequency_PerfTime FROM Win32_PerfRawData_PerfDisk_PhysicalDisk WHERE Name='_Total'"))using(var rows=search.Get())foreach(ManagementObject row in rows)using(row){token.ThrowIfCancellationRequested();var readTicks=Unsigned(row["AvgDiskSecPerRead"]);var readOperations=Unsigned(row["AvgDiskSecPerRead_Base"]);var writeTicks=Unsigned(row["AvgDiskSecPerWrite"]);var writeOperations=Unsigned(row["AvgDiskSecPerWrite_Base"]);var queue=Unsigned(row["CurrentDiskQueueLength"]);var readBytes=Unsigned(row["DiskReadBytesPerSec"]);var writeBytes=Unsigned(row["DiskWriteBytesPerSec"]);var timestamp=Unsigned(row["Timestamp_PerfTime"]);var frequency=Unsigned(row["Frequency_PerfTime"]);if(!readTicks.HasValue||!readOperations.HasValue||!writeTicks.HasValue||!writeOperations.HasValue||!queue.HasValue||!readBytes.HasValue||!writeBytes.HasValue||!timestamp.HasValue||!frequency.HasValue){return Task.FromResult(new FreezeGuardProviderSample{ProviderKey=Key,State=FreezeGuardCodes.Partial});}var current=new FreezeGuardDiskCounterSnapshot{ReadElapsedTicks=readTicks.Value,ReadOperations=readOperations.Value,WriteElapsedTicks=writeTicks.Value,WriteOperations=writeOperations.Value,Queue=queue.Value,ReadBytes=readBytes.Value,WriteBytes=writeBytes.Value,Timestamp=timestamp.Value,Frequency=frequency.Value};lock(gate){var sample=FreezeGuardDiskCounterMath.Difference(prior,current);prior=current;return Task.FromResult(sample);}}}catch(OperationCanceledException){throw;}catch{return Task.FromResult(Result(Key,FreezeGuardCodes.Unavailable));}return Task.FromResult(Result(Key,FreezeGuardCodes.Unavailable));}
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
  public override Task<FreezeGuardProviderSample> CollectAsync(CancellationToken token){token.ThrowIfCancellationRequested();try{double max=double.MinValue;bool found=false,limited=false;int count=0;var temperatures=new List<double>();using(var search=new ManagementObjectSearcher(new ManagementScope(@"root\Microsoft\Windows\Storage"),new ObjectQuery("SELECT Temperature FROM MSFT_StorageReliabilityCounter"),new EnumerationOptions{Timeout=TimeSpan.FromSeconds(2),ReturnImmediately=false}))using(var rows=search.Get())foreach(ManagementObject row in rows)using(row){if(++count>64){limited=true;break;}token.ThrowIfCancellationRequested();double? value=Temperature(row["Temperature"]);if(value.HasValue){max=Math.Max(max,value.Value);found=true;temperatures.Add(value.Value);}}var result=found?Result(Key,limited?FreezeGuardCodes.Partial:FreezeGuardCodes.Confirmed,new Dictionary<string,double?>{{"ssd.temperature.celsius",max}}):Result(Key,limited?FreezeGuardCodes.Partial:FreezeGuardCodes.Unavailable);result.TemperaturesCelsius=temperatures;return Task.FromResult(result);}catch(OperationCanceledException){throw;}catch{return Task.FromResult(Result(Key,FreezeGuardCodes.Unavailable));}}
 }

 sealed class PowerStateProvider:FreezeGuardWindowsProvider {
  [StructLayout(LayoutKind.Sequential)]struct SystemPowerStatus{public byte AcLineStatus;public byte BatteryFlag;public byte BatteryLifePercent;public byte SystemStatusFlag;public uint BatteryLifeTime;public uint BatteryFullLifeTime;}
  [DllImport("kernel32.dll",SetLastError=true)]static extern bool GetSystemPowerStatus(out SystemPowerStatus status);
  public PowerStateProvider(FreezeGuardRecorderOptions options):base(options){}
  public override string Key {get{return "power";}}
  public override Task<FreezeGuardProviderSample> CollectAsync(CancellationToken token){token.ThrowIfCancellationRequested();SystemPowerStatus status;if(!GetSystemPowerStatus(out status))return Task.FromResult(Result(Key,FreezeGuardCodes.Unavailable));double? ac=status.AcLineStatus==0?0.0:status.AcLineStatus==1?1.0:(double?)null;double? battery=status.BatteryLifePercent<=100?status.BatteryLifePercent:(double?)null;var values=new Dictionary<string,double?>{{"power.ac_connected",ac},{"power.battery.percent",battery}};return Task.FromResult(Result(Key,ac.HasValue&&battery.HasValue?FreezeGuardCodes.Confirmed:ac.HasValue||battery.HasValue?FreezeGuardCodes.Partial:FreezeGuardCodes.Unavailable,values));}
 }

 sealed class WindowsEventEvidenceProvider:FreezeGuardWindowsProvider {
  const int ReadCap=1000,EventCap=16;readonly HashSet<string> seen=new HashSet<string>(StringComparer.Ordinal);readonly Queue<string> order=new Queue<string>();
  public WindowsEventEvidenceProvider(FreezeGuardRecorderOptions options):base(options){}
  public override string Key {get{return "events";}}
  public override TimeSpan Interval {get{return Options.EventSampleInterval;}}
  public override Task<FreezeGuardProviderSample> CollectAsync(CancellationToken token){var evidence=new List<FreezeGuardEventEvidence>();bool systemAvailable=true,applicationAvailable=true,limited=false;try{limited|=ReadChannel("System",86400000L,evidence,token);}catch(OperationCanceledException){throw;}catch{systemAvailable=false;}try{limited|=ReadChannel("Application",86400000L,evidence,token);}catch(OperationCanceledException){throw;}catch{applicationAvailable=false;}if(evidence.Count>EventCap)limited=true;return Task.FromResult(new FreezeGuardProviderSample{ProviderKey=Key,State=CoverageState(systemAvailable,applicationAvailable,limited),Events=evidence.OrderByDescending(x=>ParseUtc(x.UtcTimestamp)).Take(EventCap).ToList()});}
  internal static string CoverageState(bool systemAvailable,bool applicationAvailable,bool limited){if(!systemAvailable&&!applicationAvailable)return FreezeGuardCodes.Unavailable;return !systemAvailable||!applicationAvailable||limited?FreezeGuardCodes.Partial:FreezeGuardCodes.Confirmed;}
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
