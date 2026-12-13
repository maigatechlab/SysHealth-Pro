using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace SysHealthPro {
 public static class FreezeGuardCodes {
  public const string Off="off", Starting="starting", Recording="recording", Stopping="stopping", Degraded="degraded", Interrupted="interrupted";
  public const string NormalTermination="normal-termination", InterruptedUnknown="interrupted-unknown", BootIdentityChanged="boot-identity-changed", SuspectedUiStall="suspected-ui-stall", SuspectedProviderStall="suspected-provider-stall", ResourcePressure="resource-pressure-evidence", GraphicsTimeout="graphics-timeout-evidence", StorageLatency="storage-latency-evidence", Bugcheck="bugcheck-evidence", FatalWheaEvidence="whea-fatal-evidence", CorrectedWheaEvidence="whea-corrected-evidence", UnexpectedRestart="unexpected-restart", SuspectedSystemHang="suspected-system-wide-hang";
  public const string Confirmed="Confirmed", Partial="Partial", Unknown="Unknown", Unavailable="Unavailable", TimedOut="TimedOut", Error="Error", Delayed="Delayed";
  public static readonly string[] MetricIdentifiers={"cpu.utilization.percent","memory.physical.used.bytes","memory.physical.total.bytes","memory.commit.used.bytes","memory.commit.limit.bytes","disk.read.latency.ms","disk.write.latency.ms","disk.queue.length","disk.read.bytes_per_second","disk.write.bytes_per_second","disk.read.operations_per_second","disk.write.operations_per_second","gpu.utilization.percent","ssd.temperature.celsius","power.ac_connected","power.battery.percent"};
  internal static bool IsMetric(string key){return MetricIdentifiers.Contains(key,StringComparer.Ordinal);}
 }

 public sealed class FreezeGuardRecorderOptions {
  public bool Enabled {get;set;}
  public TimeSpan HeartbeatInterval {get;set;}=TimeSpan.FromSeconds(2);
  public TimeSpan ResourceSampleInterval {get;set;}=TimeSpan.FromSeconds(5);
  public TimeSpan EventSampleInterval {get;set;}=TimeSpan.FromSeconds(30);
  public TimeSpan DurableFlushInterval {get;set;}=TimeSpan.FromSeconds(5);
  public TimeSpan Retention {get;set;}=TimeSpan.FromHours(24);
  public long MaximumStorageBytes {get;set;}=50L*1024*1024;
  public long ProtectedEvidenceMaximumBytes {get;set;}=10L*1024*1024;
  public long MaximumSegmentBytes {get;set;}=1024L*1024;
  public int MaximumSegmentFiles {get;set;}=64;
  public int MaximumRecordBytes {get;set;}=16*1024;
  public int QueueCapacity {get;set;}=64;
  public TimeSpan ProviderTimeout {get;set;}=TimeSpan.FromSeconds(2);
  public TimeSpan UiProbeTimeout {get;set;}=TimeSpan.FromSeconds(1);
  public TimeSpan BootIdentityTimeout {get;set;}=TimeSpan.FromSeconds(1);
  public TimeSpan StartupTimeout {get;set;}=TimeSpan.FromSeconds(3);
  public TimeSpan StopFlushTimeout {get;set;}=TimeSpan.FromSeconds(3);
  public void Validate(){
   ValidateInterval(HeartbeatInterval,"HeartbeatInterval");ValidateInterval(ResourceSampleInterval,"ResourceSampleInterval");ValidateInterval(EventSampleInterval,"EventSampleInterval");ValidateInterval(DurableFlushInterval,"DurableFlushInterval");ValidateInterval(ProviderTimeout,"ProviderTimeout");ValidateInterval(UiProbeTimeout,"UiProbeTimeout");ValidateInterval(BootIdentityTimeout,"BootIdentityTimeout");ValidateInterval(StartupTimeout,"StartupTimeout");ValidateInterval(StopFlushTimeout,"StopFlushTimeout");
   if(Retention<=TimeSpan.Zero||Retention>TimeSpan.FromDays(30))throw new ArgumentOutOfRangeException("Retention");
   if(MaximumStorageBytes<=0||MaximumStorageBytes>50L*1024*1024)throw new ArgumentOutOfRangeException("MaximumStorageBytes");
   if(ProtectedEvidenceMaximumBytes<=0||ProtectedEvidenceMaximumBytes>50L*1024*1024)throw new ArgumentOutOfRangeException("ProtectedEvidenceMaximumBytes");
   if(MaximumSegmentBytes<1024||MaximumSegmentBytes>1024L*1024||MaximumSegmentBytes>MaximumStorageBytes)throw new ArgumentOutOfRangeException("MaximumSegmentBytes");
   if(MaximumSegmentFiles<1||MaximumSegmentFiles>64)throw new ArgumentOutOfRangeException("MaximumSegmentFiles");
   if(MaximumRecordBytes<512||MaximumRecordBytes>16*1024||MaximumRecordBytes>=MaximumSegmentBytes)throw new ArgumentOutOfRangeException("MaximumRecordBytes");
   if(QueueCapacity<4||QueueCapacity>128)throw new ArgumentOutOfRangeException("QueueCapacity");
  }
  static void ValidateInterval(TimeSpan value,string name){if(value<TimeSpan.FromMilliseconds(100)||value>TimeSpan.FromMinutes(5))throw new ArgumentOutOfRangeException(name);}
  public FreezeGuardRecorderOptions Copy(){return (FreezeGuardRecorderOptions)MemberwiseClone();}
 }

 public sealed class FreezeGuardRecord {
  public int SchemaVersion {get;set;}=1;
  public string RecordType {get;set;}
  public string SessionId {get;set;}
  public string BootId {get;set;}="Unknown";
  public string BootIdentitySource {get;set;}="Unknown";
  public string BootTimeUtc {get;set;}="Unknown";
  public long Sequence {get;set;}
  public long PersistedThroughSequence {get;set;}
  public string UtcTimestamp {get;set;}
  public long MonotonicTicks {get;set;}
  public long MonotonicFrequency {get;set;}
  public long GapTicks {get;set;}
  public string Validity {get;set;}=FreezeGuardCodes.Confirmed;
  public string RecorderStatus {get;set;}=FreezeGuardCodes.Recording;
  public Dictionary<string,string> Coverage {get;set;}=new Dictionary<string,string>(StringComparer.Ordinal);
  public Dictionary<string,double?> Metrics {get;set;}=new Dictionary<string,double?>(StringComparer.Ordinal);
  public Dictionary<string,string> ProviderStates {get;set;}=new Dictionary<string,string>(StringComparer.Ordinal);
  public List<FreezeGuardEventEvidence> Events {get;set;}=new List<FreezeGuardEventEvidence>();
  public string EventCode {get;set;}
 }

 public sealed class FreezeGuardEventEvidence {
  public string Provider {get;set;}
  public string Channel {get;set;}
  public int EventId {get;set;}
  public int? Version {get;set;}
  public long RecordId {get;set;}
  public string EventCode {get;set;}
  public string UtcTimestamp {get;set;}
  public string BugcheckCode {get;set;}
  public string WerCode {get;set;}
  public string ErrorSource {get;set;}
  public string ProcessorApicId {get;set;}
 }

 public sealed class FreezeGuardProviderSample {
  public string ProviderKey {get;set;}
  public string State {get;set;}=FreezeGuardCodes.Unknown;
  public Dictionary<string,double?> Metrics {get;set;}=new Dictionary<string,double?>(StringComparer.Ordinal);
  public List<FreezeGuardEventEvidence> Events {get;set;}=new List<FreezeGuardEventEvidence>();
  public List<double> TemperaturesCelsius {get;set;}=new List<double>();
 }

 public sealed class FreezeGuardBootIdentity {
  public string Id {get;set;}="Unknown";
  public string Source {get;set;}="Unknown";
  public string BootTimeUtc {get;set;}="Unknown";
 }

 public sealed class FreezeGuardPowerTransition {
  public string Kind {get;set;}
  public DateTimeOffset Utc {get;set;}
  public long MonotonicTicks {get;set;}
 }

 public sealed class FreezeGuardUiProbeResult {
  public string State {get;set;}=FreezeGuardCodes.Unknown;
  public long ElapsedTicks {get;set;}
 }

 public interface IFreezeGuardClock {
  DateTimeOffset UtcNow {get;}
  long MonotonicTicks {get;}
  long MonotonicFrequency {get;}
  Task Delay(TimeSpan duration,CancellationToken cancellationToken);
 }
 public interface IFreezeGuardProvider {
  string Key {get;}
  TimeSpan Interval {get;}
  TimeSpan Timeout {get;}
  Task<FreezeGuardProviderSample> CollectAsync(CancellationToken cancellationToken);
 }
 public interface IFreezeGuardUiProbe { Task<FreezeGuardUiProbeResult> ProbeAsync(CancellationToken cancellationToken); }
 public interface IFreezeGuardBootIdentityProvider { FreezeGuardBootIdentity GetIdentity(); }
 public interface IFreezeGuardPowerTransitionSource:IDisposable { bool Start(); IList<FreezeGuardPowerTransition> Drain(); void Stop(); }
 public interface IFreezeGuardJournal:IDisposable {
  void Append(FreezeGuardRecord record);
  long Flush(FreezeGuardRecord checkpoint);
 }
 public interface IFreezeGuardJournalFactory { IFreezeGuardJournal Open(string root,string sessionId,string bootId,FreezeGuardRecorderOptions options,IFreezeGuardClock clock); }

 public sealed class SystemFreezeGuardClock:IFreezeGuardClock {
  public DateTimeOffset UtcNow {get{return DateTimeOffset.UtcNow;}}
  public long MonotonicTicks {get{return Stopwatch.GetTimestamp();}}
  public long MonotonicFrequency {get{return Stopwatch.Frequency;}}
  public Task Delay(TimeSpan duration,CancellationToken cancellationToken){return Task.Delay(duration,cancellationToken);}
 }

 public sealed class FreezeGuardRecorderStatus {
  public string StateCode {get;internal set;}=FreezeGuardCodes.Off;
  public string FailureCode {get;internal set;}="";
  public long LastAttemptedSequence {get;internal set;}
  public long LastWrittenSequence {get;internal set;}
  public long LastDurableSequence {get;internal set;}
  public string LastDurableSampleUtc {get;internal set;}="Unknown";
  public string LastDurableWriteUtc {get;internal set;}="Unknown";
  public string LastAttemptedWriteUtc {get;internal set;}="Unknown";
  public FreezeGuardRecord LatestSample {get;internal set;}
  public long DroppedRecordCount {get;internal set;}
  public string SessionId {get;internal set;}="";
  public string BootId {get;internal set;}="Unknown";
  public string LocalizedState {get;internal set;}
 }

 internal sealed class FreezeGuardWriteRequest {
  public FreezeGuardRecord Record;
  public FreezeGuardRecord Checkpoint;
  public TaskCompletionSource<long> Completion;
 }

 public sealed class FreezeGuardRecorder:IDisposable {
  readonly object gate=new object();readonly IFreezeGuardClock clock;readonly IList<IFreezeGuardProvider> providers;readonly IFreezeGuardUiProbe uiProbe;readonly IFreezeGuardJournalFactory journalFactory;readonly IFreezeGuardBootIdentityProvider bootProvider;readonly IFreezeGuardPowerTransitionSource powerSource;readonly FreezeGuardRecorderOptions options;readonly string root;
  BlockingCollection<FreezeGuardWriteRequest> writes;Thread writerThread;Task writerTask,monitorTask;Task<bool> startTask;TaskCompletionSource<bool> startCompletion;Task<bool> disposeTask,stopTask;CancellationTokenSource stopSource,startCancellation;TaskCompletionSource<bool> writerReady;long sequence,lastQueuedSequence,lastAttempted,lastWritten,lastDurable,dropped,pendingDropped;string lastDurableSampleUtc="Unknown",lastDurableWriteUtc="Unknown",lastAttemptedWriteUtc="Unknown",sessionId="",bootId="Unknown",bootSource="Unknown",bootTimeUtc="Unknown",failureCode="";string state=FreezeGuardCodes.Off;bool disposed,powerTransitionsAvailable;FreezeGuardRecord latestSample;readonly SortedDictionary<long,string> sampleTimes=new SortedDictionary<long,string>();FreezeGuardProviderCoordinator providerCoordinator;FreezeGuardProbeCoordinator probeCoordinator;long lastHeartbeatTicks,nextSampleTicks,nextEventTicks,nextFlushTicks;
  public FreezeGuardRecorderStatus Status {get{lock(gate)return new FreezeGuardRecorderStatus{StateCode=state,FailureCode=failureCode,LastAttemptedSequence=lastAttempted,LastWrittenSequence=lastWritten,LastDurableSequence=lastDurable,LastDurableSampleUtc=lastDurableSampleUtc,LastDurableWriteUtc=lastDurableWriteUtc,LastAttemptedWriteUtc=lastAttemptedWriteUtc,LatestSample=CopyStatusRecord(latestSample),DroppedRecordCount=dropped,SessionId=sessionId,BootId=bootId,LocalizedState=FreezeGuardLocalization.State(state)};}}
  static FreezeGuardRecord CopyStatusRecord(FreezeGuardRecord value){if(value==null)return null;return new FreezeGuardRecord{RecordType=value.RecordType,SessionId=value.SessionId,Sequence=value.Sequence,UtcTimestamp=value.UtcTimestamp,MonotonicTicks=value.MonotonicTicks,MonotonicFrequency=value.MonotonicFrequency,Metrics=new Dictionary<string,double?>(value.Metrics??new Dictionary<string,double?>(),StringComparer.Ordinal),ProviderStates=new Dictionary<string,string>(value.ProviderStates??new Dictionary<string,string>(),StringComparer.Ordinal),Coverage=new Dictionary<string,string>(value.Coverage??new Dictionary<string,string>(),StringComparer.Ordinal)};}
  public FreezeGuardRecorder(string dataRoot,FreezeGuardRecorderOptions configuration,IFreezeGuardClock clock,IEnumerable<IFreezeGuardProvider> providers,IFreezeGuardUiProbe uiProbe,IFreezeGuardJournalFactory journalFactory,IFreezeGuardBootIdentityProvider bootProvider=null,IFreezeGuardPowerTransitionSource powerSource=null){
   root=dataRoot??throw new ArgumentNullException("dataRoot");options=(configuration??new FreezeGuardRecorderOptions()).Copy();options.Validate();this.clock=clock??throw new ArgumentNullException("clock");this.providers=(providers??Enumerable.Empty<IFreezeGuardProvider>()).ToList();this.uiProbe=uiProbe;this.journalFactory=journalFactory??throw new ArgumentNullException("journalFactory");this.bootProvider=bootProvider??new UnknownBootIdentityProvider();this.powerSource=powerSource??new EmptyPowerTransitionSource();
   if(this.providers.Count>16)throw new ArgumentOutOfRangeException("providers","FreezeGuard supports at most 16 bounded provider slots.");var keys=this.providers.Select(x=>x.Key).ToArray();if(keys.Any(x=>string.IsNullOrWhiteSpace(x)||x.Length>64||!x.All(c=>char.IsLetterOrDigit(c)||c=='.'||c=='_'||c=='-')||x=="ui"||x=="power-transitions")||keys.Distinct(StringComparer.Ordinal).Count()!=keys.Length)throw new ArgumentException("Provider keys must be unique bounded identifiers and cannot replace reserved coverage keys.","providers");foreach(var provider in this.providers)if(provider.Interval<TimeSpan.FromMilliseconds(100)||provider.Interval>TimeSpan.FromMinutes(5)||provider.Timeout<TimeSpan.FromMilliseconds(100)||provider.Timeout>TimeSpan.FromMinutes(5))throw new ArgumentException("Provider intervals and timeouts must be bounded.","providers");
  }
  public Task<bool> StartAsync(CancellationToken cancellationToken){if(cancellationToken.IsCancellationRequested)return Task.FromCanceled<bool>(cancellationToken);CancellationTokenSource linked;TaskCompletionSource<bool> completion;lock(gate){if(state!=FreezeGuardCodes.Off||disposed||!options.Enabled)return Task.FromResult(false);state=FreezeGuardCodes.Starting;failureCode="";sessionId=Guid.NewGuid().ToString("D");sequence=0;lastQueuedSequence=0;lastAttempted=0;lastWritten=0;lastDurable=0;dropped=0;pendingDropped=0;lastDurableSampleUtc="Unknown";lastDurableWriteUtc="Unknown";lastAttemptedWriteUtc="Unknown";latestSample=null;bootId="Unknown";bootSource="Unknown";bootTimeUtc="Unknown";powerTransitionsAvailable=false;stopTask=null;lock(sampleTimes)sampleTimes.Clear();linked=CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);startCancellation=linked;completion=new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);startCompletion=completion;}Task<bool> task=Task.Run(()=>StartCoreAsync(linked.Token,completion));lock(gate)startTask=task;return task;}
  async Task<bool> StartCoreAsync(CancellationToken cancellationToken,TaskCompletionSource<bool> completion){
   bool startedSuccessfully=false;
   try{var identityTask=GetBootIdentityOffDispatcherAsync();Task identityTimeout=clock.Delay(options.BootIdentityTimeout,CancellationToken.None);Task cancellation=CancellationSignal(cancellationToken);Task winner=await Task.WhenAny(identityTask,identityTimeout,cancellation).ConfigureAwait(false);if(winner==cancellation)throw new OperationCanceledException(cancellationToken);FreezeGuardBootIdentity identity=new FreezeGuardBootIdentity();if(winner==identityTask)try{identity=await identityTask.ConfigureAwait(false)??new FreezeGuardBootIdentity();}catch{}lock(gate){if(state!=FreezeGuardCodes.Starting||disposed)return false;bootId=SafeIdentity(identity.Id);bootSource=SafeIdentity(identity.Source);bootTimeUtc=SafeTimestamp(identity.BootTimeUtc);}
   writes=new BlockingCollection<FreezeGuardWriteRequest>(options.QueueCapacity);writerReady=new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);var writerCompletion=new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);writerTask=writerCompletion.Task;writerThread=new Thread(()=>WriterMain(writerCompletion)){IsBackground=true,Name="SysHealth Pro FreezeGuard writer"};writerThread.Start();
   Task readyTimeout=clock.Delay(options.StartupTimeout,cancellationToken);Task ready=await Task.WhenAny(writerReady.Task,readyTimeout).ConfigureAwait(false);if(ready!=writerReady.Task){SetFailure(cancellationToken.IsCancellationRequested?"StartupCancelled":"StorageOpenTimedOut",cancellationToken.IsCancellationRequested?FreezeGuardCodes.Interrupted:FreezeGuardCodes.Degraded);CompleteWriterIfIdle();return false;}if(!await writerReady.Task.ConfigureAwait(false)){SetFailure("StorageUnavailable",FreezeGuardCodes.Degraded);CompleteWriterIfIdle();return false;}
   var started=NewRecord("SessionStart",FreezeGuardCodes.Confirmed);if(!Enqueue(started)){SetFailure("RecorderQueueFull",FreezeGuardCodes.Degraded);CompleteWriterIfIdle();return false;}
   var acknowledgement=EnqueueCheckpoint();if(acknowledgement==null){SetFailure("RecorderQueueFull",FreezeGuardCodes.Degraded);CompleteWriterIfIdle();return false;}Task ackTimeout=clock.Delay(options.StartupTimeout,cancellationToken);Task ack=await Task.WhenAny(acknowledgement.Task,ackTimeout).ConfigureAwait(false);if(ack!=acknowledgement.Task){SetFailure(cancellationToken.IsCancellationRequested?"StartupCancelled":"InitialFlushTimedOut",cancellationToken.IsCancellationRequested?FreezeGuardCodes.Interrupted:FreezeGuardCodes.Degraded);CompleteWriterIfIdle();return false;}try{await acknowledgement.Task.ConfigureAwait(false);}catch{SetFailure("InitialFlushFailed",FreezeGuardCodes.Degraded);CompleteWriterIfIdle();return false;}
   long now=clock.MonotonicTicks;long sample=ToTicks(options.ResourceSampleInterval),eventInterval=ToTicks(options.EventSampleInterval),flush=ToTicks(options.DurableFlushInterval);lastHeartbeatTicks=now;nextSampleTicks=now+sample;nextEventTicks=now+eventInterval;nextFlushTicks=now+flush;providerCoordinator=new FreezeGuardProviderCoordinator(this.providers,clock);probeCoordinator=new FreezeGuardProbeCoordinator(uiProbe,clock,options.UiProbeTimeout);try{powerTransitionsAvailable=powerSource.Start();}catch{powerTransitionsAvailable=false;}lock(gate){if(state!=FreezeGuardCodes.Starting||disposed){try{powerSource.Stop();}catch{}CompleteWriterIfIdle();return false;}stopSource=new CancellationTokenSource();state=FreezeGuardCodes.Recording;CancellationToken monitorToken=stopSource.Token;monitorTask=Task.Run(()=>MonitorLoopAsync(monitorToken));startedSuccessfully=true;}return true;
   }catch(OperationCanceledException){SetFailure("StartupCancelled",FreezeGuardCodes.Interrupted);CompleteWriterIfIdle();return false;}catch{SetFailure("StartupFailed",FreezeGuardCodes.Degraded);CompleteWriterIfIdle();throw;}finally{CancellationTokenSource linked;lock(gate){linked=startCancellation;startCancellation=null;}if(linked!=null)linked.Dispose();completion.TrySetResult(startedSuccessfully);}
  }
  static int bootIdentityWorker;
  Task<FreezeGuardBootIdentity> GetBootIdentityOffDispatcherAsync(){if(Interlocked.CompareExchange(ref bootIdentityWorker,1,0)!=0)return Task.FromResult(new FreezeGuardBootIdentity());return Task.Run(()=>{try{return bootProvider.GetIdentity()??new FreezeGuardBootIdentity();}catch{return new FreezeGuardBootIdentity();}finally{Interlocked.Exchange(ref bootIdentityWorker,0);}});}
  static Task CancellationSignal(CancellationToken token){if(!token.CanBeCanceled)return Task.Delay(Timeout.Infinite);var completion=new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);token.Register(()=>completion.TrySetResult(true));return completion.Task;}
  static string SafeIdentity(string value){if(string.IsNullOrWhiteSpace(value)||value.Length>64||value.Any(c=>!(char.IsLetterOrDigit(c)||c=='-'||c=='_'||c==':'||c=='.')))return "Unknown";return value;}
  static string SafeTimestamp(string value){DateTimeOffset parsed;return value!=null&&value.Length<=40&&DateTimeOffset.TryParse(value,CultureInfo.InvariantCulture,DateTimeStyles.AssumeUniversal|DateTimeStyles.AdjustToUniversal,out parsed)?parsed.ToString("o",CultureInfo.InvariantCulture):"Unknown";}
  long ToTicks(TimeSpan value){return Math.Max(1,(long)(value.TotalSeconds*clock.MonotonicFrequency));}
  async Task MonitorLoopAsync(CancellationToken token){
   try{long interval=ToTicks(options.HeartbeatInterval);long next=clock.MonotonicTicks;while(true){next+=interval;long now=clock.MonotonicTicks;long remaining=next-now;if(remaining>0){TimeSpan delay=clock.MonotonicFrequency>0?TimeSpan.FromSeconds((double)remaining/clock.MonotonicFrequency):options.HeartbeatInterval;await clock.Delay(delay,token).ConfigureAwait(false);}token.ThrowIfCancellationRequested();now=clock.MonotonicTicks;if(now>next&&now-next>interval)next=now;Tick(token);}}
   catch(OperationCanceledException){}
   catch{SetFailure("MonitorWorkerFailed",FreezeGuardCodes.Degraded);}
  }
  void Tick(CancellationToken token){
   long now=clock.MonotonicTicks;long elapsed=now>=lastHeartbeatTicks?now-lastHeartbeatTicks:0;long expected=ToTicks(options.HeartbeatInterval);lastHeartbeatTicks=now;
   DrainPowerTransitions();
   var completed=providerCoordinator==null?new List<FreezeGuardProviderSample>():providerCoordinator.Poll(now,token);var ui=probeCoordinator==null?FreezeGuardCodes.Unknown:probeCoordinator.PollAndSchedule(now,token);
   var states=providerCoordinator==null?new Dictionary<string,string>(StringComparer.Ordinal):providerCoordinator.States();states["ui"]=ui;states["power-transitions"]=powerTransitionsAvailable?FreezeGuardCodes.Confirmed:FreezeGuardCodes.Unavailable;
   string validity=elapsed>expected+expected/2?FreezeGuardCodes.Delayed:FreezeGuardCodes.Confirmed;var heartbeat=NewRecord("Heartbeat",validity);heartbeat.GapTicks=elapsed;heartbeat.ProviderStates=states;heartbeat.Coverage=Coverage(states);Enqueue(heartbeat);
   foreach(var sample in completed){if(sample==null)continue;var sampleRecord=NewRecord(sample.ProviderKey=="events"?"EventEvidence":"TelemetrySample",sample.State);sampleRecord.ProviderStates=states;sampleRecord.Coverage=Coverage(states);sampleRecord.Metrics=FreezeGuardPrivacy.SafeMetrics(sample.Metrics);sampleRecord.Events=FreezeGuardPrivacy.SafeEvents(sample.Events);Enqueue(sampleRecord);}
   if(now>=nextSampleTicks){var snapshot=providerCoordinator==null?new Dictionary<string,FreezeGuardProviderSample>(StringComparer.Ordinal):providerCoordinator.Snapshot();var sampleStates=new Dictionary<string,string>(StringComparer.Ordinal);var metrics=new Dictionary<string,double?>();foreach(var value in snapshot.Values.Where(x=>x.ProviderKey!="events")){sampleStates[value.ProviderKey]=value.State;foreach(var pair in FreezeGuardPrivacy.SafeMetrics(value.Metrics))metrics[pair.Key]=pair.Value;}sampleStates["ui"]=ui;string eventState;if(states.TryGetValue("events",out eventState))sampleStates["events"]=eventState;sampleStates["power-transitions"]=powerTransitionsAvailable?FreezeGuardCodes.Confirmed:FreezeGuardCodes.Unavailable;var sampleRecord=NewRecord("TelemetrySample",sampleStates.Values.All(x=>x==FreezeGuardCodes.Confirmed)?FreezeGuardCodes.Confirmed:FreezeGuardCodes.Partial);sampleRecord.Metrics=metrics;sampleRecord.ProviderStates=sampleStates;sampleRecord.Coverage=Coverage(sampleStates);lock(gate)latestSample=CopyStatusRecord(sampleRecord);Enqueue(sampleRecord);nextSampleTicks=now+ToTicks(options.ResourceSampleInterval);}
   if(now>=nextEventTicks){if(providerCoordinator!=null)providerCoordinator.ScheduleEvents(now,token);nextEventTicks=now+ToTicks(options.EventSampleInterval);}
   if(uiProbe!=null&&probeCoordinator!=null)probeCoordinator.ScheduleIfDue(now,token);
   if(now>=nextFlushTicks){EnqueueCheckpoint();nextFlushTicks=now+ToTicks(options.DurableFlushInterval);}
  }
  static Dictionary<string,string> Coverage(IDictionary<string,string> states){var result=new Dictionary<string,string>(StringComparer.Ordinal);if(states!=null)foreach(var pair in states.Take(18))result[pair.Key]=pair.Value;return result;}
  FreezeGuardRecord NewRecord(string type,string validity){return new FreezeGuardRecord{RecordType=type,SessionId=sessionId,BootId=bootId,BootIdentitySource=bootSource,BootTimeUtc=bootTimeUtc,Sequence=Interlocked.Increment(ref sequence),UtcTimestamp=ToIso(clock.UtcNow),MonotonicTicks=clock.MonotonicTicks,MonotonicFrequency=clock.MonotonicFrequency,Validity=validity,RecorderStatus=state};}
  static string ToIso(DateTimeOffset value){return value.ToUniversalTime().ToString("o",CultureInfo.InvariantCulture);}
  bool Enqueue(FreezeGuardRecord record){
   if(record==null||writes==null||writes.IsAddingCompleted)return false;Interlocked.Exchange(ref lastAttempted,record.Sequence);lock(gate)lastAttemptedWriteUtc=record.UtcTimestamp;
   bool markGap=Interlocked.Read(ref pendingDropped)>0;if(markGap){record.EventCode="RecorderQueueDrop";if(record.Coverage==null)record.Coverage=new Dictionary<string,string>(StringComparer.Ordinal);record.Coverage["recorder"]=FreezeGuardCodes.Partial;}try{bool ok=writes.TryAdd(new FreezeGuardWriteRequest{Record=FreezeGuardPrivacy.SafeRecord(record)},0);if(ok){Interlocked.Exchange(ref lastQueuedSequence,record.Sequence);if(markGap)Interlocked.Exchange(ref pendingDropped,0);if(record.RecordType=="TelemetrySample"||record.RecordType=="Heartbeat")lock(sampleTimes){sampleTimes[record.Sequence]=record.UtcTimestamp;while(sampleTimes.Count>65536)sampleTimes.Remove(sampleTimes.Keys.First());}}else{Interlocked.Increment(ref dropped);Interlocked.Increment(ref pendingDropped);SetFailure("RecorderQueueFull",FreezeGuardCodes.Degraded);}return ok;}catch(InvalidOperationException){Interlocked.Increment(ref dropped);Interlocked.Increment(ref pendingDropped);return false;}
  }
  TaskCompletionSource<long> EnqueueCheckpoint(){
   if(writes==null||writes.IsAddingCompleted)return null;long through=Interlocked.Read(ref lastQueuedSequence);var checkpoint=NewRecord("DurabilityCheckpoint",FreezeGuardCodes.Confirmed);checkpoint.PersistedThroughSequence=through;var request=new FreezeGuardWriteRequest{Checkpoint=checkpoint,Completion=new TaskCompletionSource<long>(TaskCreationOptions.RunContinuationsAsynchronously)};Interlocked.Exchange(ref lastAttempted,checkpoint.Sequence);lock(gate)lastAttemptedWriteUtc=checkpoint.UtcTimestamp;try{if(!writes.TryAdd(request,0)){Interlocked.Increment(ref dropped);Interlocked.Increment(ref pendingDropped);SetFailure("RecorderQueueFull",FreezeGuardCodes.Degraded);return null;}Interlocked.Exchange(ref lastQueuedSequence,checkpoint.Sequence);return request.Completion;}catch(InvalidOperationException){return null;}
  }
  void WriterMain(TaskCompletionSource<bool> completion){
   IFreezeGuardJournal journal=null;bool healthy=true;try{journal=journalFactory.Open(root,sessionId,bootId,options,clock);writerReady.TrySetResult(true);foreach(var request in writes.GetConsumingEnumerable()){
     try{if(request.Record!=null){journal.Append(request.Record);Interlocked.Exchange(ref lastWritten,request.Record.Sequence);}if(request.Checkpoint!=null){long durable=journal.Flush(request.Checkpoint);Interlocked.Exchange(ref lastWritten,request.Checkpoint.Sequence);Interlocked.Exchange(ref lastDurable,durable);lock(gate)lastDurableWriteUtc=request.Checkpoint.UtcTimestamp;lock(sampleTimes){var last=sampleTimes.Where(x=>x.Key<=durable).Select(x=>x.Value).LastOrDefault();if(last!=null)lastDurableSampleUtc=last;foreach(long key in sampleTimes.Keys.Where(x=>x<=durable).ToList())sampleTimes.Remove(key);}if(request.Completion!=null)request.Completion.TrySetResult(durable);ClearRecoverableFailure();}}
     catch(Exception ex){string code=FailureCode(ex);SetFailure(code,FreezeGuardCodes.Degraded);if(request.Completion!=null)request.Completion.TrySetException(new IOException(code));healthy=false;CompleteWriterIfIdle();if(stopSource!=null)try{stopSource.Cancel();}catch{}FreezeGuardWriteRequest pending;while(writes.TryTake(out pending))if(pending.Completion!=null)pending.Completion.TrySetException(new IOException(code));break;}
    }
    completion.TrySetResult(healthy);
   }catch(Exception ex){SetFailure(FailureCode(ex),FreezeGuardCodes.Degraded);writerReady.TrySetResult(false);completion.TrySetResult(false);}
   finally{if(journal!=null)try{journal.Dispose();}catch{} }
  }
  static string FailureCode(Exception ex){if(ex is UnauthorizedAccessException)return "StorageAccessDenied";if(ex is IOException){if(ex.Message=="RecorderStorageLimit"||ex.Message=="RecorderFileCountLimit"||ex.Message=="RecorderRecordSegmentLimit")return ex.Message;if(ex.Message=="RecorderProtectedEvidenceLimit")return ex.Message;if(ex.Message=="RetentionIndexCorrupt"||ex.Message=="RetentionIndexFull")return ex.Message;return "StorageIoFailure";}if(ex is InvalidDataException)return "StorageDataRejected";return "StorageUnavailable";}
  void SetFailure(string code,string newState){lock(gate){failureCode=code;if(state!=FreezeGuardCodes.Off)state=newState;}}
  void ClearRecoverableFailure(){lock(gate){if(state==FreezeGuardCodes.Degraded){state=FreezeGuardCodes.Recording;failureCode="";}}}
  void CompleteWriterIfIdle(){try{if(writes!=null&&!writes.IsAddingCompleted)writes.CompleteAdding();}catch{} }
  public Task<bool> StopAsync(){
   Task<bool> result;CancellationTokenSource startup=null;Task<bool> startupFinished=null;
   lock(gate){
    if(stopTask!=null&&!stopTask.IsCompleted)return stopTask;
    if(state==FreezeGuardCodes.Starting){state=FreezeGuardCodes.Interrupted;failureCode="StartupCancelled";CompleteWriterIfIdle();startup=startCancellation;startupFinished=startCompletion==null?Task.FromResult(false):startCompletion.Task;result=Task.Run(()=>StopAfterStartupAsync(startupFinished));stopTask=result;}
    else if(state==FreezeGuardCodes.Off||state==FreezeGuardCodes.Interrupted)return Task.FromResult(false);
    else if(state==FreezeGuardCodes.Stopping)return stopTask??Task.FromResult(false);
    else{state=FreezeGuardCodes.Stopping;Task loop=monitorTask;CancellationTokenSource source=stopSource;result=Task.Run(()=>StopCoreAsync(loop,source));stopTask=result;}
   }
   if(startup!=null)try{startup.Cancel();}catch(ObjectDisposedException){}
   return result;
  }
  async Task<bool> StopAfterStartupAsync(Task<bool> startupFinished){
   Task timeout;try{timeout=clock.Delay(options.StopFlushTimeout,CancellationToken.None);}catch{return false;}
   Task ended=await Task.WhenAny(startupFinished,timeout).ConfigureAwait(false);return ended==startupFinished&&await startupFinished.ConfigureAwait(false);
  }
  async Task<bool> StopCoreAsync(Task loop,CancellationTokenSource source){
   if(source!=null)source.Cancel();if(loop!=null){Task ended=await Task.WhenAny(loop,clock.Delay(options.StopFlushTimeout,CancellationToken.None)).ConfigureAwait(false);if(ended!=loop){SetFailure("MonitorShutdownTimedOut",FreezeGuardCodes.Interrupted);try{powerSource.Stop();}catch{}CompleteWriterIfIdle();if(writerTask!=null){Task writerDone=await Task.WhenAny(writerTask,clock.Delay(options.StopFlushTimeout,CancellationToken.None)).ConfigureAwait(false);if(writerDone==writerTask&&writes!=null)writes.Dispose();}if(source!=null)source.Dispose();return false;}}try{powerSource.Stop();}catch{}DrainPowerTransitions();
   var stop=NewRecord("SessionStop",FreezeGuardCodes.Confirmed);bool queued=Enqueue(stop);var ack=queued?EnqueueCheckpoint():null;if(ack==null){SetFailure("StopFlushUnavailable",FreezeGuardCodes.Interrupted);CompleteWriterIfIdle();return false;}
   Task finished=await Task.WhenAny(ack.Task,clock.Delay(options.StopFlushTimeout,CancellationToken.None)).ConfigureAwait(false);if(finished!=ack.Task){SetFailure("StopFlushTimedOut",FreezeGuardCodes.Interrupted);CompleteWriterIfIdle();return false;}try{await ack.Task.ConfigureAwait(false);}catch{SetFailure("StopFlushFailed",FreezeGuardCodes.Interrupted);CompleteWriterIfIdle();return false;}
   CompleteWriterIfIdle();if(writerTask!=null){Task done=await Task.WhenAny(writerTask,clock.Delay(options.StopFlushTimeout,CancellationToken.None)).ConfigureAwait(false);if(done!=writerTask){SetFailure("WriterShutdownTimedOut",FreezeGuardCodes.Interrupted);return false;}}if(writes!=null)writes.Dispose();if(source!=null)source.Dispose();lock(gate){state=FreezeGuardCodes.Off;stopSource=null;monitorTask=null;}return true;
  }
  void DrainPowerTransitions(){if(powerSource==null)return;IList<FreezeGuardPowerTransition> transitions;try{transitions=powerSource.Drain();}catch{SetFailure("PowerStateUnavailable",FreezeGuardCodes.Degraded);return;}foreach(var transition in transitions.Take(16)){if(transition==null)continue;string type=transition.Kind=="Suspend"?"Suspend":transition.Kind=="Resume"?"Resume":null;if(type!=null){var marker=NewRecord(type,FreezeGuardCodes.Confirmed);marker.UtcTimestamp=ToIso(transition.Utc);marker.MonotonicTicks=Math.Max(0,transition.MonotonicTicks);Enqueue(marker);}}}
  public Task<bool> DisposeAsync(){lock(gate){if(disposeTask!=null)return disposeTask;disposed=true;disposeTask=Task.Run(()=>DisposeCoreAsync());return disposeTask;}}
  async Task<bool> DisposeCoreAsync(){bool result=false;try{result=await StopAsync().ConfigureAwait(false);}catch{}try{Task<bool> startup;Task<bool> stop;lock(gate){startup=startTask;stop=stopTask;}if(startup!=null&&!startup.IsCompleted)await Task.WhenAny(startup,clock.Delay(options.StopFlushTimeout,CancellationToken.None)).ConfigureAwait(false);if(stop!=null&&!stop.IsCompleted)await Task.WhenAny(stop,clock.Delay(options.StopFlushTimeout,CancellationToken.None)).ConfigureAwait(false);}catch{}try{if(powerSource!=null)powerSource.Dispose();}catch{}return result;}
  public void Dispose(){Task<bool> ignored=DisposeAsync();}
 }

 internal sealed class FreezeGuardProviderCoordinator {
  sealed class Entry {public IFreezeGuardProvider Provider;public Task<FreezeGuardProviderSample> Active;public long Started;public long NextDue;public bool TimeoutReported;public FreezeGuardProviderSample Latest;}
  readonly List<Entry> entries;readonly IFreezeGuardClock clock;
  public FreezeGuardProviderCoordinator(IList<IFreezeGuardProvider> providers,IFreezeGuardClock clock){this.clock=clock;entries=providers.Select(p=>new Entry{Provider=p,NextDue=clock.MonotonicTicks+Ticks(p.Interval)}).ToList();}
  long Ticks(TimeSpan t){return Math.Max(1,(long)(t.TotalSeconds*clock.MonotonicFrequency));}
  public void ScheduleEvents(long now,CancellationToken token){Schedule(now,token,true);}
  public void ScheduleDue(long now,CancellationToken token){Schedule(now,token,false);}
  void Schedule(long now,CancellationToken token,bool eventsOnly){
   foreach(var e in entries){if(eventsOnly!=(e.Provider.Key=="events"))continue;if(e.Active!=null||now<e.NextDue)continue;e.NextDue=now+Ticks(e.Provider.Interval);if(!FreezeGuardProviderExecutionBudget.TryAcquire(e.Provider.Key)){e.Latest=new FreezeGuardProviderSample{ProviderKey=e.Provider.Key,State=FreezeGuardCodes.Unavailable};continue;}e.Started=now;e.TimeoutReported=false;try{e.Active=Task.Run(async()=>{try{token.ThrowIfCancellationRequested();return await e.Provider.CollectAsync(token).ConfigureAwait(false);}finally{FreezeGuardProviderExecutionBudget.Release(e.Provider.Key);}});}catch{FreezeGuardProviderExecutionBudget.Release(e.Provider.Key);e.Latest=new FreezeGuardProviderSample{ProviderKey=e.Provider.Key,State=FreezeGuardCodes.Unavailable};}}
  }
  public List<FreezeGuardProviderSample> Poll(long now,CancellationToken token){
   var output=new List<FreezeGuardProviderSample>();foreach(var e in entries){if(e.Active!=null){if(e.Active.IsCompleted){try{var sample=e.Active.GetAwaiter().GetResult();e.Latest=FreezeGuardPrivacy.SafeSample(sample,e.Provider.Key);output.Add(e.Latest);}catch(OperationCanceledException){e.Latest=new FreezeGuardProviderSample{ProviderKey=e.Provider.Key,State=FreezeGuardCodes.Unavailable};output.Add(e.Latest);}catch{e.Latest=new FreezeGuardProviderSample{ProviderKey=e.Provider.Key,State=FreezeGuardCodes.Error};output.Add(e.Latest);}e.Active=null;e.TimeoutReported=false;}
     else if(!e.TimeoutReported&&now-e.Started>=Ticks(e.Provider.Timeout)){e.TimeoutReported=true;e.Latest=new FreezeGuardProviderSample{ProviderKey=e.Provider.Key,State=FreezeGuardCodes.TimedOut};output.Add(e.Latest);}}
   }
   ScheduleDue(now,token);return output;
  }
  public Dictionary<string,FreezeGuardProviderSample> Snapshot(){return entries.Where(x=>x.Latest!=null).ToDictionary(x=>x.Provider.Key,x=>x.Latest,StringComparer.Ordinal);}
  public Dictionary<string,string> States(){return entries.ToDictionary(x=>x.Provider.Key,x=>x.Latest==null?FreezeGuardCodes.Unknown:x.Latest.State,StringComparer.Ordinal);}
 }

 internal static class FreezeGuardProviderExecutionBudget {
  static readonly object Gate=new object();static readonly HashSet<string> ActiveKeys=new HashSet<string>(StringComparer.Ordinal);static readonly SemaphoreSlim Slots=new SemaphoreSlim(16,16);
  public static bool TryAcquire(string providerKey){if(string.IsNullOrWhiteSpace(providerKey))return false;lock(Gate){if(!ActiveKeys.Add(providerKey))return false;if(!Slots.Wait(0)){ActiveKeys.Remove(providerKey);return false;}return true;}}
  public static void Release(string providerKey){lock(Gate){if(ActiveKeys.Remove(providerKey))try{Slots.Release();}catch(SemaphoreFullException){}}}
 }

 internal sealed class FreezeGuardProbeCoordinator {
  readonly IFreezeGuardUiProbe probe;readonly IFreezeGuardClock clock;readonly long timeout;Task<FreezeGuardUiProbeResult> active;long started;bool reportedTimeout;string state=FreezeGuardCodes.Unknown;long nextDue;
  public FreezeGuardProbeCoordinator(IFreezeGuardUiProbe probe,IFreezeGuardClock clock,TimeSpan timeout){this.probe=probe;this.clock=clock;this.timeout=Math.Max(1,(long)(timeout.TotalSeconds*clock.MonotonicFrequency));nextDue=clock.MonotonicTicks;}
  public string PollAndSchedule(long now,CancellationToken token){if(active!=null&&active.IsCompleted){try{var result=active.GetAwaiter().GetResult();state=result==null?FreezeGuardCodes.Unknown:result.State;}catch{state=FreezeGuardCodes.Error;}active=null;reportedTimeout=false;}
   else if(active!=null&&!reportedTimeout&&now-started>=timeout){state=FreezeGuardCodes.TimedOut;reportedTimeout=true;}
   ScheduleIfDue(now,token);return state;}
  public void ScheduleIfDue(long now,CancellationToken token){if(probe==null||active!=null||now<nextDue)return;started=now;nextDue=now+timeout;active=Task.Run(async()=>await probe.ProbeAsync(token).ConfigureAwait(false),token);}
 }

 internal sealed class UnknownBootIdentityProvider:IFreezeGuardBootIdentityProvider {public FreezeGuardBootIdentity GetIdentity(){return new FreezeGuardBootIdentity();}}
 internal sealed class EmptyPowerTransitionSource:IFreezeGuardPowerTransitionSource {public bool Start(){return false;}public IList<FreezeGuardPowerTransition> Drain(){return new List<FreezeGuardPowerTransition>();}public void Stop(){}public void Dispose(){}}

 public static class FreezeGuardLocalization {
  static readonly Dictionary<string,string> stateKeys=new Dictionary<string,string>(StringComparer.Ordinal){{FreezeGuardCodes.Off,"FreezeGuardStateOff"},{FreezeGuardCodes.Starting,"FreezeGuardStateStarting"},{FreezeGuardCodes.Recording,"FreezeGuardStateRecording"},{FreezeGuardCodes.Stopping,"FreezeGuardStateStopping"},{FreezeGuardCodes.Degraded,"FreezeGuardStateDegraded"},{FreezeGuardCodes.Interrupted,"FreezeGuardStateInterrupted"}};
   static readonly Dictionary<string,string> incidentKeys=new Dictionary<string,string>(StringComparer.Ordinal){{FreezeGuardCodes.NormalTermination,"FreezeGuardIncidentNormal"},{FreezeGuardCodes.InterruptedUnknown,"FreezeGuardIncidentInterrupted"},{FreezeGuardCodes.BootIdentityChanged,"FreezeGuardIncidentBootChanged"},{FreezeGuardCodes.SuspectedUiStall,"FreezeGuardIncidentUiStall"},{FreezeGuardCodes.SuspectedProviderStall,"FreezeGuardIncidentProviderStall"},{FreezeGuardCodes.ResourcePressure,"FreezeGuardIncidentResourcePressure"},{FreezeGuardCodes.GraphicsTimeout,"FreezeGuardIncidentGraphicsTimeout"},{FreezeGuardCodes.StorageLatency,"FreezeGuardIncidentStorageLatency"},{FreezeGuardCodes.Bugcheck,"FreezeGuardIncidentBugcheck"},{FreezeGuardCodes.FatalWheaEvidence,"FreezeGuardIncidentFatalWhea"},{FreezeGuardCodes.CorrectedWheaEvidence,"FreezeGuardIncidentCorrectedWhea"},{FreezeGuardCodes.UnexpectedRestart,"FreezeGuardIncidentUnexpectedRestart"},{FreezeGuardCodes.SuspectedSystemHang,"FreezeGuardIncidentSystemHang"}};
  static readonly Dictionary<string,string> eventKeys=new Dictionary<string,string>(StringComparer.Ordinal){{"UnexpectedRestart","FreezeGuardIncidentUnexpectedRestart"},{"UnexpectedShutdown","FreezeGuardEvidenceUnexpectedShutdown"},{"ApplicationHang","FreezeGuardEvidenceApplicationHang"},{"WindowsErrorReport","FreezeGuardEvidenceWindowsErrorReport"},{"BugcheckReport","FreezeGuardEvidenceBugcheckReport"},{"FatalWhea","FreezeGuardIncidentFatalWhea"},{"CorrectedWhea","FreezeGuardIncidentCorrectedWhea"},{"DisplayDriverTimeout","FreezeGuardIncidentGraphicsTimeout"},{"NtfsFileSystemEvent","FreezeGuardEvidenceNtfs"},{"DiskEvent","FreezeGuardEvidenceDisk"},{"StorageControllerTimeout","FreezeGuardEvidenceStorageTimeout"}};
  static readonly Dictionary<string,string> providerKeys=new Dictionary<string,string>(StringComparer.Ordinal){{"cpu","FreezeGuardProviderCpu"},{"memory","FreezeGuardProviderMemory"},{"disk","FreezeGuardProviderDisk"},{"events","FreezeGuardProviderEvents"},{"gpu","FreezeGuardProviderGpu"},{"power","FreezeGuardProviderPower"},{"power-transitions","FreezeGuardProviderPowerTransitions"},{"ssd","FreezeGuardProviderSsd"},{"ui","FreezeGuardProviderUi"}};
  static readonly Dictionary<string,string> failureKeys=new Dictionary<string,string>(StringComparer.Ordinal){{"RecorderStorageLimit","FreezeGuardFailureStorageLimit"},{"RecorderFileCountLimit","FreezeGuardFailureFileCount"},{"RecorderRecordSegmentLimit","FreezeGuardFailureSegmentRecord"},{"RecorderProtectedEvidenceLimit","FreezeGuardFailureProtectedLimit"},{"RetentionIndexCorrupt","FreezeGuardFailureRetentionIndex"},{"RetentionIndexFull","FreezeGuardFailureRetentionIndex"},{"StorageAccessDenied","FreezeGuardFailureStorageAccess"},{"StorageIoFailure","FreezeGuardFailureStorageIo"},{"StorageDataRejected","FreezeGuardFailureStorageData"},{"StorageUnavailable","FreezeGuardFailureStorageUnavailable"},{"RecorderQueueFull","FreezeGuardFailureQueueFull"},{"InitialFlushFailed","FreezeGuardFailureCheckpoint"},{"InitialFlushTimedOut","FreezeGuardFailureCheckpoint"},{"StorageOpenTimedOut","FreezeGuardFailureStorageUnavailable"}};
  static readonly Dictionary<string,string> missingKeys=new Dictionary<string,string>(StringComparer.Ordinal){{"cpu","FreezeGuardMissingCpu"},{"memory","FreezeGuardMissingMemory"},{"disk","FreezeGuardMissingDisk"},{"events","FreezeGuardMissingEvents"},{"gpu","FreezeGuardMissingGpu"},{"power","FreezeGuardMissingPower"},{"power-transitions","FreezeGuardMissingPowerTransitions"},{"ssd","FreezeGuardMissingSsd"},{"ui","FreezeGuardMissingUi"}};
  static readonly Dictionary<string,string> alternativeKeys=new Dictionary<string,string>(StringComparer.Ordinal){{"ApplicationExitOrTermination","FreezeGuardAlternativeApplicationExit"},{"PowerLossOrOperatingSystemStop","FreezeGuardAlternativePowerLoss"},{"SleepOrHibernationTransition","FreezeGuardAlternativeSleep"},{"StorageFlushOrProviderFailure","FreezeGuardAlternativeStorage"},{"BootIdentityChangeDoesNotEstablishCause","FreezeGuardAlternativeBootIdentity"},{"RestartEventDoesNotProveFreezeCause","FreezeGuardAlternativeRestart"},{"WheaEventDoesNotIdentifyTheAffectedComponent","FreezeGuardAlternativeWhea"},{"CorrectedWheaEventDoesNotEstablishARecurringFault","FreezeGuardAlternativeCorrectedWhea"},{"UiProbeCannotIdentifySystemWideResponsiveness","FreezeGuardAlternativeUi"},{"ProviderTimeoutMayBeProviderSpecific","FreezeGuardAlternativeProvider"},{"ResourcePressureIsCorrelationalEvidence","FreezeGuardAlternativeResource"},{"DisplayTimeoutDoesNotEstablishGpuHardwareFailure","FreezeGuardAlternativeDisplay"},{"StorageEventDoesNotEstablishDeviceFailure","FreezeGuardAlternativeStorageEvent"},{"BugcheckCodeDoesNotIdentifyTheUnderlyingCause","FreezeGuardAlternativeBugcheck"},{"ApplicationTerminationOrUnrecordedSleepCanMimicSystemHang","FreezeGuardAlternativeSystemHang"},{"TelemetryExpiredUnderRetentionPolicy","FreezeGuardAlternativeRetention"},{"RetentionIndexCouldNotBeVerified","FreezeGuardAlternativeRetentionIndex"}};
  public static string State(string code){string key;return stateKeys.TryGetValue(code??"",out key)?Localization.Get(key):Localization.Get("FreezeGuardStateUnknown");}
  public static string Incident(string code){string key;return incidentKeys.TryGetValue(code??"",out key)?Localization.Get(key):Localization.Get("FreezeGuardIncidentUnknown");}
  public static string Evidence(string code){string key;if(incidentKeys.TryGetValue(code??"",out key))return Localization.Get(key)+" ("+code+")";if(eventKeys.TryGetValue(code??"",out key))return Localization.Get(key)+" ("+code+")";return code??string.Empty;}
  public static string Alternative(string code){string key;return alternativeKeys.TryGetValue(code??"",out key)?Localization.Get(key)+" ("+code+")":code??string.Empty;}
  public static string Coverage(string code){string key;switch(code??""){case FreezeGuardCodes.Confirmed:key="FreezeGuardCoverageConfirmed";break;case FreezeGuardCodes.Partial:key="FreezeGuardCoveragePartial";break;case FreezeGuardCodes.Unavailable:key="FreezeGuardCoverageUnavailable";break;case FreezeGuardCodes.TimedOut:key="FreezeGuardCoverageTimedOut";break;case FreezeGuardCodes.Error:key="FreezeGuardCoverageError";break;case FreezeGuardCodes.Delayed:key="FreezeGuardCoverageDelayed";break;default:key="FreezeGuardCoverageUnknown";break;}return Localization.Get(key);}
  public static string Provider(string code){string key;return providerKeys.TryGetValue(code??"",out key)?Localization.Get(key)+" ("+code+")":code??string.Empty;}
  public static string Failure(string code){if(string.IsNullOrWhiteSpace(code))return Localization.Get("FreezeGuardNoData");string key;return failureKeys.TryGetValue(code,out key)?Localization.Get(key):Localization.Get("FreezeGuardFailureUnknown");}
  public static string MissingEvidence(string code){string key;if(code=="retention-expired")key="FreezeGuardMissingRetentionExpired";else if(code=="retention-index")key="FreezeGuardMissingRetentionIndex";else return missingKeys.TryGetValue(code??"",out key)?Localization.Get(key)+" ("+code+")":code??string.Empty;return Localization.Get(key)+" ("+code+")";}
 }

 internal static class FreezeGuardPrivacy {
  static readonly HashSet<string> states=new HashSet<string>(new[]{FreezeGuardCodes.Confirmed,FreezeGuardCodes.Partial,FreezeGuardCodes.Unknown,FreezeGuardCodes.Unavailable,FreezeGuardCodes.TimedOut,FreezeGuardCodes.Error,FreezeGuardCodes.Delayed},StringComparer.Ordinal);
  public static Dictionary<string,double?> SafeMetrics(IDictionary<string,double?> source){var result=new Dictionary<string,double?>(StringComparer.Ordinal);if(source==null)return result;int examined=0;foreach(var pair in source){if(examined++>=64||result.Count>=FreezeGuardCodes.MetricIdentifiers.Length)break;if(!FreezeGuardCodes.IsMetric(pair.Key))continue;double? n=pair.Value;bool temperature=pair.Key=="ssd.temperature.celsius";if(n.HasValue&&(double.IsNaN(n.Value)||double.IsInfinity(n.Value)||(temperature?n.Value< -100||n.Value>200:n.Value<0||n.Value>1.0e15)))continue;result[pair.Key]=n;}return result;}
  public static List<FreezeGuardEventEvidence> SafeEvents(IEnumerable<FreezeGuardEventEvidence> source){var result=new List<FreezeGuardEventEvidence>();if(source==null)return result;foreach(var e in source.Take(16)){if(e==null||!SafeProvider(e.Provider)||!(e.Channel=="System"||e.Channel=="Application")||e.EventId<1||e.EventId>65535||e.Version.HasValue&&(e.Version.Value<0||e.Version.Value>255)||!KnownEventCode(e.EventCode)||!EventMatches(e))continue;result.Add(new FreezeGuardEventEvidence{Provider=e.Provider,Channel=e.Channel,EventId=e.EventId,Version=e.Version,RecordId=Math.Max(0,e.RecordId),EventCode=e.EventCode,UtcTimestamp=SafeTimestamp(e.UtcTimestamp),BugcheckCode=SafeHex(e.BugcheckCode),WerCode=SafeCode(e.WerCode),ErrorSource=e.EventCode=="FatalWhea"||e.EventCode=="CorrectedWhea"?SafeNumeric(e.ErrorSource):null,ProcessorApicId=e.EventCode=="FatalWhea"||e.EventCode=="CorrectedWhea"?SafeNumeric(e.ProcessorApicId):null});}return result;}
  public static FreezeGuardProviderSample SafeSample(FreezeGuardProviderSample value,string expectedKey){if(value==null)return new FreezeGuardProviderSample{ProviderKey=expectedKey,State=FreezeGuardCodes.Unknown};return new FreezeGuardProviderSample{ProviderKey=expectedKey,State=states.Contains(value.State)?value.State:FreezeGuardCodes.Unknown,Metrics=SafeMetrics(value.Metrics),Events=SafeEvents(value.Events),TemperaturesCelsius=(value.TemperaturesCelsius??new List<double>()).Where(x=>!double.IsNaN(x)&&!double.IsInfinity(x)&&x>=-100&&x<=200).Take(64).ToList()};}
  public static FreezeGuardRecord SafeRecord(FreezeGuardRecord value){if(value==null)throw new ArgumentNullException("value");Guid session;if(value.SchemaVersion!=1||!AllowedRecordType(value.RecordType)||!Guid.TryParse(value.SessionId,out session)||value.Sequence<1||value.UtcTimestamp==null||value.UtcTimestamp.Length>40)throw new InvalidOperationException("FreezeGuard record rejected.");var record=new FreezeGuardRecord{SchemaVersion=1,RecordType=value.RecordType,SessionId=session.ToString("D"),BootId=SafeIdentity(value.BootId),BootIdentitySource=SafeIdentity(value.BootIdentitySource),BootTimeUtc=SafeTimestamp(value.BootTimeUtc),Sequence=value.Sequence,PersistedThroughSequence=Math.Max(0,value.PersistedThroughSequence),UtcTimestamp=SafeTimestamp(value.UtcTimestamp),MonotonicTicks=Math.Max(0,value.MonotonicTicks),MonotonicFrequency=Math.Max(0,value.MonotonicFrequency),GapTicks=Math.Max(0,value.GapTicks),Validity=states.Contains(value.Validity)?value.Validity:FreezeGuardCodes.Unknown,RecorderStatus=SafeStatus(value.RecorderStatus),Metrics=SafeMetrics(value.Metrics),Events=SafeEvents(value.Events),Coverage=new Dictionary<string,string>(StringComparer.Ordinal),ProviderStates=new Dictionary<string,string>(StringComparer.Ordinal),EventCode=SafeCode(value.EventCode)};
    if(value.Coverage!=null)foreach(var x in value.Coverage.Take(18))if(SafeKey(x.Key)&&states.Contains(x.Value))record.Coverage[x.Key]=x.Value;if(value.ProviderStates!=null)foreach(var x in value.ProviderStates.Take(18))if(SafeKey(x.Key)&&states.Contains(x.Value))record.ProviderStates[x.Key]=x.Value;return record;}
  public static bool IsRecordValid(FreezeGuardRecord value){
   if(value==null||value.SchemaVersion!=1||!AllowedRecordType(value.RecordType)||!Guid.TryParse(value.SessionId,out _)||value.Sequence<1||value.PersistedThroughSequence<0||value.MonotonicTicks<0||value.MonotonicFrequency<0||value.GapTicks<0)return false;
   DateTimeOffset timestamp;if(!DateTimeOffset.TryParse(value.UtcTimestamp,CultureInfo.InvariantCulture,DateTimeStyles.AssumeUniversal|DateTimeStyles.AdjustToUniversal,out timestamp)||!SafeIdentity(value.BootId).Equals(value.BootId,StringComparison.Ordinal)||!SafeIdentity(value.BootIdentitySource).Equals(value.BootIdentitySource,StringComparison.Ordinal)||!SafeTimestamp(value.BootTimeUtc).Equals(value.BootTimeUtc,StringComparison.Ordinal)||!states.Contains(value.Validity)||!SafeStatus(value.RecorderStatus).Equals(value.RecorderStatus,StringComparison.Ordinal))return false;
    if(value.Metrics!=null&&(value.Metrics.Count>FreezeGuardCodes.MetricIdentifiers.Length||value.Metrics.Any(x=>{bool temperature=x.Key=="ssd.temperature.celsius";return !FreezeGuardCodes.IsMetric(x.Key)||x.Value.HasValue&&(double.IsNaN(x.Value.Value)||double.IsInfinity(x.Value.Value)||(temperature?x.Value.Value< -100||x.Value.Value>200:x.Value.Value<0||x.Value.Value>1.0e15));})))return false;
    if(value.Coverage!=null&&(value.Coverage.Count>18||value.Coverage.Any(x=>!SafeKey(x.Key)||!states.Contains(x.Value))))return false;
    if(value.ProviderStates!=null&&(value.ProviderStates.Count>18||value.ProviderStates.Any(x=>!SafeKey(x.Key)||!states.Contains(x.Value))))return false;
   if(value.Events!=null&&(value.Events.Count>16||SafeEvents(value.Events).Count!=value.Events.Count))return false;
   return value.EventCode==null||SafeCode(value.EventCode)==value.EventCode;
  }
  static bool AllowedRecordType(string value){return new[]{"SessionStart","Heartbeat","TelemetrySample","EventEvidence","Suspend","Resume","SessionStop","DurabilityCheckpoint"}.Contains(value,StringComparer.Ordinal);}
  static bool KnownEventCode(string value){return new[]{"UnexpectedRestart","UnexpectedShutdown","ApplicationHang","WindowsErrorReport","BugcheckReport","FatalWhea","CorrectedWhea","DisplayDriverTimeout","NtfsFileSystemEvent","DiskEvent","StorageControllerTimeout"}.Contains(value,StringComparer.Ordinal);}
  static bool EventMatches(FreezeGuardEventEvidence e){string p=e.Provider;bool system=e.Channel=="System";switch(e.EventCode){case "UnexpectedRestart":return system&&e.EventId==41&&p.Equals("Microsoft-Windows-Kernel-Power",StringComparison.OrdinalIgnoreCase);case "UnexpectedShutdown":return system&&e.EventId==6008&&(p.Equals("EventLog",StringComparison.OrdinalIgnoreCase)||p.Equals("Microsoft-Windows-Eventlog",StringComparison.OrdinalIgnoreCase));case "ApplicationHang":return e.Channel=="Application"&&e.EventId==1002&&(p.Equals("Application Hang",StringComparison.OrdinalIgnoreCase)||p.Equals("Microsoft-Windows-Application-Hang",StringComparison.OrdinalIgnoreCase));case "WindowsErrorReport":return e.Channel=="Application"&&e.EventId==1001&&(p.Equals("Windows Error Reporting",StringComparison.OrdinalIgnoreCase)||p.Equals("Microsoft-Windows-WER-SystemErrorReporting",StringComparison.OrdinalIgnoreCase));case "BugcheckReport":return system&&e.EventId==1001&&(p.Equals("BugCheck",StringComparison.OrdinalIgnoreCase)||p.Equals("Microsoft-Windows-WER-SystemErrorReporting",StringComparison.OrdinalIgnoreCase));case "FatalWhea":return system&&e.EventId==18&&p.Equals("Microsoft-Windows-WHEA-Logger",StringComparison.OrdinalIgnoreCase);case "CorrectedWhea":return system&&e.EventId==19&&p.Equals("Microsoft-Windows-WHEA-Logger",StringComparison.OrdinalIgnoreCase);case "DisplayDriverTimeout":return system&&e.EventId==4101&&(p.Equals("Microsoft-Windows-Display",StringComparison.OrdinalIgnoreCase)||p.Equals("Display",StringComparison.OrdinalIgnoreCase));case "NtfsFileSystemEvent":return system&&(e.EventId==55||e.EventId==98)&&(p.Equals("Microsoft-Windows-Ntfs",StringComparison.OrdinalIgnoreCase)||p.Equals("Ntfs",StringComparison.OrdinalIgnoreCase));case "DiskEvent":return system&&new[]{7,51,153,157}.Contains(e.EventId)&&p.Equals("disk",StringComparison.OrdinalIgnoreCase);case "StorageControllerTimeout":return system&&e.EventId==129&&new[]{"Microsoft-Windows-StorPort","storport","storahci","iaStorA","iaStorAC","iaStorAVC","iaStorVD"}.Contains(p,StringComparer.OrdinalIgnoreCase);default:return false;}}
  static bool SafeProvider(string value){return value!=null&&value.Length<=80&&new[]{"Microsoft-Windows-Kernel-Power","Microsoft-Windows-WHEA-Logger","Microsoft-Windows-Wininit","Microsoft-Windows-Chkdsk","Windows Error Reporting","Microsoft-Windows-WER-SystemErrorReporting","BugCheck","Microsoft-Windows-Display","Display","Microsoft-Windows-Ntfs","Ntfs","disk","Microsoft-Windows-StorPort","storport","storahci","iaStorA","iaStorAC","iaStorAVC","iaStorVD","EventLog","Microsoft-Windows-Eventlog","Application Hang","Microsoft-Windows-Application-Hang"}.Contains(value,StringComparer.OrdinalIgnoreCase);}
  static bool SafeKey(string value){return !string.IsNullOrWhiteSpace(value)&&value.Length<=64&&value.All(c=>char.IsLetterOrDigit(c)||c=='.'||c=='_'||c=='-');}
  static string SafeIdentity(string value){return string.IsNullOrWhiteSpace(value)||value.Length>64||value.Any(c=>!(char.IsLetterOrDigit(c)||c=='-'||c=='_'||c==':'||c=='.'))?"Unknown":value;}
  static string SafeStatus(string value){return value==FreezeGuardCodes.Off||value==FreezeGuardCodes.Starting||value==FreezeGuardCodes.Recording||value==FreezeGuardCodes.Stopping||value==FreezeGuardCodes.Degraded||value==FreezeGuardCodes.Interrupted?value:FreezeGuardCodes.Unknown;}
  static string SafeTimestamp(string value){DateTimeOffset parsed;return value!=null&&value.Length<=40&&DateTimeOffset.TryParse(value,CultureInfo.InvariantCulture,DateTimeStyles.AssumeUniversal|DateTimeStyles.AdjustToUniversal,out parsed)?parsed.ToString("o",CultureInfo.InvariantCulture):"Unknown";}
  static string SafeHex(string value){return value!=null&&value.Length<=10&&System.Text.RegularExpressions.Regex.IsMatch(value,@"^(?:0x)?[0-9a-fA-F]{1,8}$")?value:null;}
  static string SafeNumeric(string value){uint number;return value!=null&&value.Length<=10&&uint.TryParse(value,NumberStyles.None,CultureInfo.InvariantCulture,out number)?number.ToString(CultureInfo.InvariantCulture):null;}
  static string SafeCode(string value){return value!=null&&value.Length<=32&&System.Text.RegularExpressions.Regex.IsMatch(value,@"^[A-Za-z0-9_-]{1,32}$")?value:null;}
 }
}
