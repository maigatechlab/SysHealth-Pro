using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace SysHealthPro {
 public sealed class FreezeGuardAnalysisContext {
  public DateTimeOffset RecoveryUtc {get;set;}=DateTimeOffset.UtcNow;
  public string CurrentBootId {get;set;}="Unknown";
  public string CurrentBootIdentitySource {get;set;}="Unknown";
  public long RecoveryMonotonicTicks {get;set;}
  public long RecoveryMonotonicFrequency {get;set;}
  public IList<FreezeGuardEventEvidence> CurrentEvents {get;set;}=new List<FreezeGuardEventEvidence>();
 }

 public sealed class FreezeGuardIncidentAnalysis {
  public string PrimaryCode {get;set;}=FreezeGuardCodes.InterruptedUnknown;
  public string SeverityCode {get;set;}="Unknown";
  public List<string> EvidenceCodes {get;set;}=new List<string>();
  public long LastPersistedSequence {get;set;}
  public string LastPersistedSampleUtc {get;set;}="Unknown";
  public string DataCoverageCode {get;set;}="Unknown";
  public Dictionary<string,string> ProviderCoverage {get;set;}=new Dictionary<string,string>(StringComparer.Ordinal);
  public List<string> MissingEvidenceCodes {get;set;}=new List<string>();
  public List<string> AlternativeExplanationCodes {get;set;}=new List<string>();
 }

 public static class FreezeGuardClassifier {
  const double HighCpuPercent=95.0,HighMemoryPercent=95.0,HighDiskLatencyMs=100.0,BusyDiskQueue=2.0;
  public static FreezeGuardIncidentAnalysis Analyze(FreezeGuardRecoveredSession session,FreezeGuardAnalysisContext context){
   if(session==null)throw new ArgumentNullException("session");context=context??new FreezeGuardAnalysisContext();var result=new FreezeGuardIncidentAnalysis{LastPersistedSequence=session.LastDurableSequence,LastPersistedSampleUtc=session.LastPersistedSample==null?"Unknown":SafeUtc(session.LastPersistedSample.UtcTimestamp)};
   var persisted=session.Records.Where(x=>x.Sequence<=session.LastDurableSequence).OrderBy(x=>x.Sequence).ToList();var sample=session.LastPersistedSample;var states=sample==null?new Dictionary<string,string>(StringComparer.Ordinal):sample.ProviderStates??new Dictionary<string,string>(StringComparer.Ordinal);foreach(var x in states)result.ProviderCoverage[x.Key]=x.Value;
   var evidence=new HashSet<string>(StringComparer.Ordinal);var alternatives=new HashSet<string>(StringComparer.Ordinal);
    bool clean=session.CleanStopPersisted;if(clean)evidence.Add(FreezeGuardCodes.NormalTermination);else{evidence.Add(FreezeGuardCodes.InterruptedUnknown);alternatives.Add("ApplicationExitOrTermination");alternatives.Add("PowerLossOrOperatingSystemStop");alternatives.Add("SleepOrHibernationTransition");alternatives.Add("StorageFlushOrProviderFailure");}
    var allEvents=persisted.SelectMany(x=>x.Events??new List<FreezeGuardEventEvidence>()).Concat(session.CleanStopPersisted?Enumerable.Empty<FreezeGuardEventEvidence>():context.CurrentEvents??new List<FreezeGuardEventEvidence>()).Where(x=>x!=null).ToList();
    bool stableBoot=StableBootIdentity(session.BootIdentitySource)&&StableBootIdentity(context.CurrentBootIdentitySource);bool bootChanged=stableBoot&&!Unknown(session.BootId)&&!Unknown(context.CurrentBootId)&&!string.Equals(session.BootId,context.CurrentBootId,StringComparison.Ordinal);bool restartEvidence=allEvents.Any(e=>IsUnexpectedRestart(e)&&IsNearInterruptedSession(e,session,context));
    if(bootChanged||restartEvidence){evidence.Add(FreezeGuardCodes.UnexpectedRestart);if(bootChanged)alternatives.Add("BootChangeDoesNotEstablishCause");else alternatives.Add("BootIdentityChangeNotConfirmed");if(restartEvidence)alternatives.Add("EventTimeDoesNotProveCause");}
   int uiTimeouts=persisted.Count(x=>State(x,"ui")==FreezeGuardCodes.TimedOut);if(uiTimeouts>=2||allEvents.Any(x=>x.EventCode=="ApplicationHang")){evidence.Add(FreezeGuardCodes.SuspectedUiStall);alternatives.Add("ApplicationHangDoesNotEstablishSystemWideFreeze");}
   int providerTimeouts=persisted.Count(x=>(x.ProviderStates??new Dictionary<string,string>()).Any(kv=>kv.Key!="ui"&&kv.Value==FreezeGuardCodes.TimedOut));if(providerTimeouts>=2){evidence.Add(FreezeGuardCodes.SuspectedProviderStall);alternatives.Add("ProviderTimeoutMayBeProviderSpecific");}
   if(HasResourcePressure(persisted)){evidence.Add(FreezeGuardCodes.ResourcePressure);alternatives.Add("ResourcePressureIsCorrelationalEvidence");}
    if(allEvents.Any(x=>x.EventCode=="FatalWhea")){evidence.Add(FreezeGuardCodes.FatalWheaEvidence);alternatives.Add("WheaEventDoesNotIdentifyTheAffectedComponent");}
    if(allEvents.Any(x=>x.EventCode=="CorrectedWhea")){evidence.Add(FreezeGuardCodes.CorrectedWheaEvidence);alternatives.Add("CorrectedWheaEventDoesNotEstablishARecurringFault");}
   if(allEvents.Any(IsGraphicsEvidence)){evidence.Add(FreezeGuardCodes.GraphicsTimeout);alternatives.Add("DisplayTimeoutDoesNotEstablishGpuHardwareFailure");}
   if(HasStorageLatency(persisted)||allEvents.Any(IsStorageEvidence)){evidence.Add(FreezeGuardCodes.StorageLatency);alternatives.Add("StorageEventDoesNotEstablishDeviceFailure");}
   if(allEvents.Any(IsBugcheckEvidence)){evidence.Add(FreezeGuardCodes.Bugcheck);alternatives.Add("BugcheckCodeDoesNotIdentifyTheUnderlyingCause");}
    if(!clean&&CanSuspectSystemHang(session,persisted,context,states,evidence,allEvents)){evidence.Add(FreezeGuardCodes.SuspectedSystemHang);alternatives.Add("ApplicationTerminationOrUnrecordedSleepCanMimicSystemHang");}
    result.PrimaryCode=Primary(evidence);result.SeverityCode=result.PrimaryCode==FreezeGuardCodes.InterruptedUnknown?"Unknown":result.PrimaryCode==FreezeGuardCodes.NormalTermination?"Info":"Warning";result.EvidenceCodes=evidence.OrderBy(x=>x,StringComparer.Ordinal).ToList();result.DataCoverageCode=Coverage(session,states);result.MissingEvidenceCodes=Missing(states);if(session.CoverageLimited||persisted.Any(x=>x.Coverage!=null&&x.Coverage.ContainsKey("recorder")&&x.Coverage["recorder"]!=FreezeGuardCodes.Confirmed))result.MissingEvidenceCodes.Add("recorder");result.AlternativeExplanationCodes=alternatives.OrderBy(x=>x,StringComparer.Ordinal).ToList();return result;
  }
  static string Primary(HashSet<string> codes){
    foreach(string code in new[]{FreezeGuardCodes.UnexpectedRestart,FreezeGuardCodes.SuspectedUiStall,FreezeGuardCodes.SuspectedProviderStall,FreezeGuardCodes.FatalWheaEvidence,FreezeGuardCodes.CorrectedWheaEvidence,FreezeGuardCodes.ResourcePressure,FreezeGuardCodes.GraphicsTimeout,FreezeGuardCodes.StorageLatency,FreezeGuardCodes.Bugcheck,FreezeGuardCodes.SuspectedSystemHang,FreezeGuardCodes.NormalTermination,FreezeGuardCodes.InterruptedUnknown})if(codes.Contains(code))return code;return FreezeGuardCodes.InterruptedUnknown;
  }
  static bool IsUnexpectedRestart(FreezeGuardEventEvidence e){return e.EventCode=="UnexpectedRestart"||e.EventCode=="UnexpectedShutdown";}
  static bool IsGraphicsEvidence(FreezeGuardEventEvidence e){if(e.EventCode=="DisplayDriverTimeout")return true;if(e.EventCode!="WindowsErrorReport"||string.IsNullOrWhiteSpace(e.WerCode))return false;string code=e.WerCode.StartsWith("0x",StringComparison.OrdinalIgnoreCase)?e.WerCode.Substring(2):e.WerCode;return code=="141"||code=="117";}
  static bool IsStorageEvidence(FreezeGuardEventEvidence e){return e.EventCode=="DiskEvent"||e.EventCode=="NtfsFileSystemEvent"||e.EventCode=="StorageControllerTimeout";}
  static bool IsBugcheckEvidence(FreezeGuardEventEvidence e){if(e.EventCode=="BugcheckReport")return true;if(string.IsNullOrEmpty(e.BugcheckCode))return false;uint code;string value=e.BugcheckCode.StartsWith("0x",StringComparison.OrdinalIgnoreCase)?e.BugcheckCode.Substring(2):e.BugcheckCode;return uint.TryParse(value,NumberStyles.HexNumber,CultureInfo.InvariantCulture,out code)&&code!=0;}
  static bool HasResourcePressure(IList<FreezeGuardRecord> records){int high=0;foreach(var r in records.Where(x=>x.RecordType=="TelemetrySample")){double value;bool pressured=Metric(r,"cpu.utilization.percent",out value)&&value>=HighCpuPercent;double used,total;if(Metric(r,"memory.physical.used.bytes",out used)&&Metric(r,"memory.physical.total.bytes",out total)&&total>0&&used/total*100.0>=HighMemoryPercent)pressured=true;double commit,limit;if(Metric(r,"memory.commit.used.bytes",out commit)&&Metric(r,"memory.commit.limit.bytes",out limit)&&limit>0&&commit/limit*100.0>=HighMemoryPercent)pressured=true;if(pressured&&++high>=3)return true;}return false;}
  static bool HasStorageLatency(IList<FreezeGuardRecord> records){int high=0;foreach(var r in records.Where(x=>x.RecordType=="TelemetrySample")){double read,write,queue;bool hot=Metric(r,"disk.queue.length",out queue)&&queue>=BusyDiskQueue&&(Metric(r,"disk.read.latency.ms",out read)&&read>=HighDiskLatencyMs||Metric(r,"disk.write.latency.ms",out write)&&write>=HighDiskLatencyMs);if(hot&&++high>=2)return true;}return false;}
  static bool Metric(FreezeGuardRecord r,string name,out double value){double? found;value=0;return r.Metrics!=null&&r.Metrics.TryGetValue(name,out found)&&found.HasValue&&(value=found.Value)>=0&&!double.IsNaN(value)&&!double.IsInfinity(value);}
  static bool CanSuspectSystemHang(FreezeGuardRecoveredSession session,IList<FreezeGuardRecord> records,FreezeGuardAnalysisContext context,IDictionary<string,string> latestStates,HashSet<string> evidence,IList<FreezeGuardEventEvidence> events){
   if(!StableBootIdentity(session.BootIdentitySource)||!StableBootIdentity(context.CurrentBootIdentitySource)||Unknown(session.BootId)||Unknown(context.CurrentBootId)||!string.Equals(session.BootId,context.CurrentBootId,StringComparison.Ordinal))return false;
   if(Unknown(session.BootId)||session.CorruptEvidence||session.TruncatedTail||session.CoverageLimited||session.LastPersistedRecord==null||records.Count<3||evidence.Contains(FreezeGuardCodes.SuspectedUiStall)||evidence.Contains(FreezeGuardCodes.SuspectedProviderStall))return false;
    if(new[]{"ui","cpu","memory","disk","power","events","power-transitions"}.Any(key=>!latestStates.ContainsKey(key)||latestStates[key]!=FreezeGuardCodes.Confirmed))return false;
   if(evidence.Any(code=>code!=FreezeGuardCodes.InterruptedUnknown)||events.Any(x=>x.EventCode=="FatalWhea"||x.EventCode=="CorrectedWhea"))return false;
   if(records.Any(x=>x.RecordType=="Suspend"||x.RecordType=="Resume")||HasClockDiscontinuity(records))return false;
   if(records.Any(x=>x.RecorderStatus==FreezeGuardCodes.Degraded))return false;
   DateTimeOffset last,now=context.RecoveryUtc.ToUniversalTime();if(!DateTimeOffset.TryParse(session.LastPersistedRecord.UtcTimestamp,CultureInfo.InvariantCulture,DateTimeStyles.AssumeUniversal|DateTimeStyles.AdjustToUniversal,out last)||now<last)return false;
   if(context.RecoveryMonotonicFrequency<=0||context.RecoveryMonotonicFrequency!=session.LastPersistedRecord.MonotonicFrequency||context.RecoveryMonotonicTicks<session.LastPersistedRecord.MonotonicTicks)return false;double gap=(now-last).TotalSeconds;double monotonicGap=(double)(context.RecoveryMonotonicTicks-session.LastPersistedRecord.MonotonicTicks)/context.RecoveryMonotonicFrequency;return gap>=12.0&&gap<24*60*60&&Math.Abs(gap-monotonicGap)<=5.0;
  }
  static bool IsNearInterruptedSession(FreezeGuardEventEvidence e,FreezeGuardRecoveredSession session,FreezeGuardAnalysisContext context){DateTimeOffset eventTime,last;return session.LastPersistedRecord!=null&&DateTimeOffset.TryParse(e.UtcTimestamp,CultureInfo.InvariantCulture,DateTimeStyles.AssumeUniversal|DateTimeStyles.AdjustToUniversal,out eventTime)&&DateTimeOffset.TryParse(session.LastPersistedRecord.UtcTimestamp,CultureInfo.InvariantCulture,DateTimeStyles.AssumeUniversal|DateTimeStyles.AdjustToUniversal,out last)&&eventTime>=last-TimeSpan.FromMinutes(10)&&eventTime<=context.RecoveryUtc.ToUniversalTime()+TimeSpan.FromMinutes(10);}
  static bool HasClockDiscontinuity(IList<FreezeGuardRecord> records){var values=records.Where(x=>x.RecordType!="DurabilityCheckpoint"&&x.MonotonicFrequency>0).OrderBy(x=>x.Sequence).ToList();for(int i=1;i<values.Count;i++){if(values[i].MonotonicFrequency!=values[i-1].MonotonicFrequency||values[i].MonotonicTicks<values[i-1].MonotonicTicks)return true;DateTimeOffset a,b;if(!DateTimeOffset.TryParse(values[i-1].UtcTimestamp,CultureInfo.InvariantCulture,DateTimeStyles.AssumeUniversal|DateTimeStyles.AdjustToUniversal,out a)||!DateTimeOffset.TryParse(values[i].UtcTimestamp,CultureInfo.InvariantCulture,DateTimeStyles.AssumeUniversal|DateTimeStyles.AdjustToUniversal,out b))continue;double wall=(b-a).TotalSeconds,mono=(double)(values[i].MonotonicTicks-values[i-1].MonotonicTicks)/values[i].MonotonicFrequency;if(Math.Abs(wall-mono)>5.0)return true;}return false;}
  static string State(FreezeGuardRecord x,string key){string value;return x.ProviderStates!=null&&x.ProviderStates.TryGetValue(key,out value)?value:FreezeGuardCodes.Unknown;}
  static string Coverage(FreezeGuardRecoveredSession session,IDictionary<string,string> states){if(session.CorruptEvidence||session.TruncatedTail||session.CoverageLimited||states.Count==0||Missing(states).Count>0||states.Values.Any(x=>x!=FreezeGuardCodes.Confirmed)||session.Records.Any(x=>x.Sequence<=session.LastDurableSequence&&x.Coverage!=null&&x.Coverage.ContainsKey("recorder")&&x.Coverage["recorder"]!=FreezeGuardCodes.Confirmed))return "Partial";return "Confirmed";}
  static List<string> Missing(IDictionary<string,string> states){return new[]{"cpu","memory","disk","events","gpu","power","power-transitions","ssd","ui"}.Where(x=>!states.ContainsKey(x)||states[x]!=FreezeGuardCodes.Confirmed).OrderBy(x=>x,StringComparer.Ordinal).ToList();}
  static string SafeUtc(string value){DateTimeOffset parsed;return DateTimeOffset.TryParse(value,CultureInfo.InvariantCulture,DateTimeStyles.AssumeUniversal|DateTimeStyles.AdjustToUniversal,out parsed)?parsed.ToString("o",CultureInfo.InvariantCulture):"Unknown";}
  static bool Unknown(string value){return string.IsNullOrWhiteSpace(value)||value=="Unknown";}
  static bool StableBootIdentity(string value){return value=="PlatformStableBootIdentifier";}
 }
}
