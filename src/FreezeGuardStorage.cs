using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace SysHealthPro {
 public sealed class FreezeGuardRecoveredSession {
  public string SessionId {get;internal set;}
  public string BootId {get;internal set;}="Unknown";
  public string BootIdentitySource {get;internal set;}="Unknown";
  public string BootTimeUtc {get;internal set;}="Unknown";
  public List<FreezeGuardRecord> Records {get;internal set;}=new List<FreezeGuardRecord>();
  public long LastDurableSequence {get;internal set;}
  public FreezeGuardRecord LastPersistedRecord {get;internal set;}
  public FreezeGuardRecord LastPersistedSample {get;internal set;}
  public bool CleanStopPersisted {get;internal set;}
  public bool TruncatedTail {get;internal set;}
  public bool CorruptEvidence {get;internal set;}
  public bool CoverageLimited {get;internal set;}
  public int CorruptSegments {get;internal set;}
  public int TruncatedSegments {get;internal set;}
 }

 public sealed class FreezeGuardRecoveryResult {
  public IList<FreezeGuardRecoveredSession> Sessions {get;internal set;}=new List<FreezeGuardRecoveredSession>();
  public int IgnoredFiles {get;internal set;}
  public bool CoverageLimited {get;internal set;}
  public string FailureCode {get;internal set;}="";
 }

 internal sealed class FreezeGuardWriterConflictException:IOException {public FreezeGuardWriterConflictException():base("WriterAlreadyActive"){} }

 public sealed class FreezeGuardJournalFactory:IFreezeGuardJournalFactory {
  public IFreezeGuardJournal Open(string root,string sessionId,string bootId,FreezeGuardRecorderOptions options,IFreezeGuardClock clock){return new FreezeGuardSegmentJournal(root,sessionId,bootId,options,clock);}
 }

 internal sealed class FreezeGuardSegmentJournal:IFreezeGuardJournal {
  const string OwnedPattern="^fg-v1-[0-9]{8}T[0-9]{9}Z-[0-9a-f]{32}-[0-9]{4}\\.fgs$";
  static readonly Regex OwnedFile=new Regex(OwnedPattern,RegexOptions.CultureInvariant|RegexOptions.IgnoreCase);
  readonly string root,sessionId,bootId;readonly FreezeGuardRecorderOptions options;readonly IFreezeGuardClock clock;readonly FileStream writerLock;FileStream segment;string segmentPath;int segmentNumber;long lastSequence;bool disposed;
  static JavaScriptSerializer Serializer(){return new JavaScriptSerializer{MaxJsonLength=16*1024,RecursionLimit=8};}
  public FreezeGuardSegmentJournal(string directory,string session,string boot,FreezeGuardRecorderOptions configuration,IFreezeGuardClock clock){
   if(string.IsNullOrWhiteSpace(directory))throw new ArgumentException("FreezeGuard data directory is required.","directory");options=(configuration??new FreezeGuardRecorderOptions()).Copy();options.Validate();this.clock=clock??throw new ArgumentNullException("clock");sessionId=Guid.Parse(session).ToString("D");bootId=string.IsNullOrWhiteSpace(boot)?"Unknown":boot;
   root=FreezeGuardPathPolicy.PrepareRoot(directory);string lockPath=Path.Combine(root,".freeze-guard.writer.lock");FreezeGuardPathPolicy.EnsureFileSafe(lockPath,root);
   try{writerLock=new FileStream(lockPath,FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None);}catch(IOException){throw new FreezeGuardWriterConflictException();}
   try{PruneExpired();CreateSegment();}catch{writerLock.Dispose();throw;}
  }
  public void Append(FreezeGuardRecord source){
   ThrowIfDisposed();var record=FreezeGuardPrivacy.SafeRecord(source);if(record.SessionId!=sessionId||record.Sequence<=lastSequence||record.RecordType=="DurabilityCheckpoint"||record.RecordType=="SegmentHeader")throw new InvalidDataException("FreezeGuard record order or identity is invalid.");
   byte[] bytes=Encode(record);if(bytes.Length>options.MaximumRecordBytes)throw new InvalidDataException("FreezeGuard record exceeds the size limit.");
   if(segment.Length+bytes.Length>options.MaximumSegmentBytes){CloseSegment();PruneExpired();CreateSegment();}
   EnsureCapacity(bytes.Length,false);segment.Write(bytes,0,bytes.Length);lastSequence=record.Sequence;
  }
  public long Flush(FreezeGuardRecord source){
   ThrowIfDisposed();var checkpoint=FreezeGuardPrivacy.SafeRecord(source);if(checkpoint.RecordType!="DurabilityCheckpoint"||checkpoint.SessionId!=sessionId||checkpoint.Sequence<=lastSequence||checkpoint.PersistedThroughSequence<0||checkpoint.PersistedThroughSequence>lastSequence)throw new InvalidDataException("FreezeGuard durability checkpoint is invalid.");
   segment.Flush(true);byte[] bytes=Encode(checkpoint);if(bytes.Length>options.MaximumRecordBytes)throw new InvalidDataException("FreezeGuard checkpoint exceeds the size limit.");if(segment.Length+bytes.Length>options.MaximumSegmentBytes){CloseSegment();PruneExpired();CreateSegment();}EnsureCapacity(bytes.Length,false);segment.Write(bytes,0,bytes.Length);segment.Flush(true);lastSequence=checkpoint.Sequence;return checkpoint.PersistedThroughSequence;
  }
  void CreateSegment(){
    EnsureCapacity(256,true);
    var header=new FreezeGuardRecord{SchemaVersion=1,RecordType="SegmentHeader",SessionId=sessionId,BootId=bootId,BootIdentitySource="Unknown",Sequence=0,PersistedThroughSequence=lastSequence,UtcTimestamp=clock.UtcNow.ToString("o",CultureInfo.InvariantCulture),MonotonicTicks=clock.MonotonicTicks,MonotonicFrequency=clock.MonotonicFrequency,Validity=FreezeGuardCodes.Confirmed,RecorderStatus=FreezeGuardCodes.Recording};byte[] bytes=Encode(header);if(bytes.Length>options.MaximumRecordBytes)throw new InvalidDataException("FreezeGuard segment header exceeds the size limit.");EnsureCapacity(bytes.Length,true);
   segmentNumber++;string time=clock.UtcNow.UtcDateTime.ToString("yyyyMMdd'T'HHmmssfff'Z'",CultureInfo.InvariantCulture);string name="fg-v1-"+time+"-"+Guid.Parse(sessionId).ToString("N")+"-"+segmentNumber.ToString("D4",CultureInfo.InvariantCulture)+".fgs";segmentPath=Path.Combine(root,name);FreezeGuardPathPolicy.EnsureFileSafe(segmentPath,root);
   segment=new FileStream(segmentPath,FileMode.CreateNew,FileAccess.ReadWrite,FileShare.Read,4096,FileOptions.SequentialScan);segment.Write(bytes,0,bytes.Length);segment.Flush(true);
  }
  void EnsureCapacity(long appendBytes,bool newFile){if(appendBytes<0)throw new ArgumentOutOfRangeException("appendBytes");long bytes=TotalBytes();bool fileLimit=newFile&&OwnedSegments().Count>=options.MaximumSegmentFiles;if(bytes>options.MaximumStorageBytes-appendBytes||fileLimit){PruneExpired();bytes=TotalBytes();fileLimit=newFile&&OwnedSegments().Count>=options.MaximumSegmentFiles;}if(bytes>options.MaximumStorageBytes-appendBytes)throw new IOException("RecorderStorageLimit");if(fileLimit)throw new IOException("RecorderFileCountLimit");}
  long TotalBytes(){long total=0;foreach(string path in Directory.EnumerateFiles(root,"*",SearchOption.TopDirectoryOnly)){FreezeGuardPathPolicy.EnsureFileSafe(path,root);long length=new FileInfo(path).Length;if(total>options.MaximumStorageBytes-length)return options.MaximumStorageBytes+1;total+=length;}foreach(string path in Directory.EnumerateDirectories(root,"*",SearchOption.TopDirectoryOnly)){FreezeGuardPathPolicy.EnsureDirectorySafe(path,root);throw new IOException("UnexpectedDirectoryInRecorderRoot");}return total;}
  List<string> OwnedSegments(){var paths=new List<string>(options.MaximumSegmentFiles+1);foreach(string path in Directory.EnumerateFiles(root,"*.fgs",SearchOption.TopDirectoryOnly)){if(!OwnedFile.IsMatch(Path.GetFileName(path)))continue;paths.Add(path);if(paths.Count>options.MaximumSegmentFiles)break;}return paths.OrderBy(p=>Path.GetFileName(p),StringComparer.OrdinalIgnoreCase).ToList();}
  void PruneExpired(){
   if(!Directory.Exists(root))return;DateTimeOffset cutoff=clock.UtcNow.ToUniversalTime()-options.Retention;
    foreach(string path in OwnedSegments()){FreezeGuardPathPolicy.EnsureFileSafe(path,root);var parsed=FreezeGuardRecovery.ReadSegment(path,options);if(parsed.Corrupt||parsed.Truncated||parsed.Unsupported)continue;var timestamps=new List<DateTimeOffset>{parsed.HeaderUtcTimestamp};foreach(var record in parsed.Records.Where(x=>x.RecordType!="DurabilityCheckpoint")){DateTimeOffset value;if(DateTimeOffset.TryParse(record.UtcTimestamp,CultureInfo.InvariantCulture,DateTimeStyles.AssumeUniversal|DateTimeStyles.AdjustToUniversal,out value))timestamps.Add(value);}DateTimeOffset newest=timestamps.Max();if(newest<cutoff)DeleteOwnedSegment(path);}
  }
  void DeleteOwnedSegment(string path){string full=Path.GetFullPath(path);if(!string.Equals(Path.GetDirectoryName(full),root,StringComparison.OrdinalIgnoreCase)||!OwnedFile.IsMatch(Path.GetFileName(full)))throw new IOException("UnsafeRecorderDeletePath");FreezeGuardPathPolicy.EnsureFileSafe(full,root);File.Delete(full);}
  static byte[] Encode(FreezeGuardRecord record){return new UTF8Encoding(false).GetBytes(Serializer().Serialize(record)+"\n");}
  void CloseSegment(){if(segment!=null){segment.Dispose();segment=null;segmentPath=null;}}
  void ThrowIfDisposed(){if(disposed)throw new ObjectDisposedException("FreezeGuardSegmentJournal");}
  public void Dispose(){if(disposed)return;disposed=true;CloseSegment();writerLock.Dispose();}
 }

 public static class FreezeGuardPathPolicy {
  public static string PrepareRoot(string directory){string full=Path.GetFullPath(directory).TrimEnd(Path.DirectorySeparatorChar,Path.AltDirectorySeparatorChar);if(Path.GetFileName(full)!="FreezeGuard")throw new IOException("UnsafeRecorderRoot");string current=Path.GetPathRoot(full);string relative=full.Substring(current.Length);foreach(string part in relative.Split(new[]{Path.DirectorySeparatorChar,Path.AltDirectorySeparatorChar},StringSplitOptions.RemoveEmptyEntries)){current=Path.Combine(current,part);if(Directory.Exists(current))EnsureDirectorySafe(current,Path.GetPathRoot(current));}Directory.CreateDirectory(full);EnsureDirectorySafe(full,Path.GetPathRoot(full));return full;}
  public static void EnsureDirectorySafe(string path,string root){string full=Path.GetFullPath(path);string normalizedRoot=Path.GetFullPath(root);if(!full.StartsWith(normalizedRoot.TrimEnd(Path.DirectorySeparatorChar)+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase)&&!string.Equals(full,normalizedRoot,StringComparison.OrdinalIgnoreCase))throw new IOException("UnsafeRecorderPath");if((File.GetAttributes(full)&FileAttributes.ReparsePoint)!=0)throw new IOException("UnexpectedRecorderReparsePoint");}
  public static void EnsureFileSafe(string path,string root){string full=Path.GetFullPath(path);string normalizedRoot=Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar,Path.AltDirectorySeparatorChar);if(!string.Equals(Path.GetDirectoryName(full),normalizedRoot,StringComparison.OrdinalIgnoreCase))throw new IOException("UnsafeRecorderPath");if(File.Exists(full)&&(File.GetAttributes(full)&FileAttributes.ReparsePoint)!=0)throw new IOException("UnexpectedRecorderReparsePoint");}
 }

 public static class FreezeGuardRecovery {
  internal sealed class SegmentRead {public string SessionId;public string BootId;public string BootSource;public DateTimeOffset HeaderUtcTimestamp;public long PreviousSequence;public List<FreezeGuardRecord> Records=new List<FreezeGuardRecord>();public bool Corrupt,Truncated,Unsupported,CoverageLimited;}
  static JavaScriptSerializer Serializer(){return new JavaScriptSerializer{MaxJsonLength=16*1024,RecursionLimit=8};}
  public static FreezeGuardRecoveryResult Load(string directory,FreezeGuardRecorderOptions configuration=null){
   var result=new FreezeGuardRecoveryResult();var options=(configuration??new FreezeGuardRecorderOptions()).Copy();options.Validate();try{
    if(!Directory.Exists(directory))return result;string root=FreezeGuardPathPolicy.PrepareRoot(directory);var candidates=new List<string>(options.MaximumSegmentFiles);int examined=0;var ownedPattern=new Regex(@"^fg-v1-[0-9]{8}T[0-9]{9}Z-[0-9a-f]{32}-[0-9]{4}\.fgs$",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
    foreach(string path in Directory.EnumerateFiles(root,"*.fgs",SearchOption.TopDirectoryOnly)){if(++examined>options.MaximumSegmentFiles*4){result.CoverageLimited=true;result.IgnoredFiles++;break;}if(!ownedPattern.IsMatch(Path.GetFileName(path)))continue;if(candidates.Count<options.MaximumSegmentFiles){candidates.Add(path);continue;}result.CoverageLimited=true;result.IgnoredFiles++;int oldest=0;for(int i=1;i<candidates.Count;i++)if(string.Compare(Path.GetFileName(candidates[i]),Path.GetFileName(candidates[oldest]),StringComparison.OrdinalIgnoreCase)<0)oldest=i;if(string.Compare(Path.GetFileName(path),Path.GetFileName(candidates[oldest]),StringComparison.OrdinalIgnoreCase)>0)candidates[oldest]=path;}
    var paths=new List<string>(candidates.Count);long selectedBytes=0;foreach(string path in candidates.OrderByDescending(p=>Path.GetFileName(p),StringComparer.OrdinalIgnoreCase)){FreezeGuardPathPolicy.EnsureFileSafe(path,root);long length=new FileInfo(path).Length;if(length<=0||length>options.MaximumSegmentBytes||length>options.MaximumStorageBytes-selectedBytes){result.IgnoredFiles++;result.CoverageLimited=true;continue;}paths.Add(path);selectedBytes+=length;}paths=paths.OrderBy(SegmentSortKey,StringComparer.OrdinalIgnoreCase).ToList();
    var groups=new Dictionary<string,FreezeGuardRecoveredSession>(StringComparer.Ordinal);var previousBySession=new Dictionary<string,long>(StringComparer.Ordinal);foreach(string path in paths){FreezeGuardPathPolicy.EnsureFileSafe(path,root);long length=new FileInfo(path).Length;if(length<=0||length>options.MaximumSegmentBytes){result.IgnoredFiles++;result.CoverageLimited=true;continue;}var segment=ReadSegment(path,options);if(segment.SessionId==null){result.IgnoredFiles++;result.CoverageLimited=true;continue;}FreezeGuardRecoveredSession session;if(!groups.TryGetValue(segment.SessionId,out session)){session=new FreezeGuardRecoveredSession{SessionId=segment.SessionId,BootId=segment.BootId,BootIdentitySource=segment.BootSource};groups.Add(segment.SessionId,session);if(segment.PreviousSequence>0)session.CoverageLimited=true;previousBySession[segment.SessionId]=segment.PreviousSequence;}long previousSequence;if(previousBySession.TryGetValue(segment.SessionId,out previousSequence)&&previousSequence!=segment.PreviousSequence)session.CoverageLimited=true;session.Records.AddRange(segment.Records);if(segment.Records.Count>0)previousBySession[segment.SessionId]=segment.Records.Last().Sequence;if(segment.CoverageLimited)session.CoverageLimited=true;if(segment.Corrupt){session.CorruptEvidence=true;session.CorruptSegments++;}if(segment.Truncated){session.TruncatedTail=true;session.TruncatedSegments++;}if(segment.Unsupported){session.CorruptEvidence=true;session.CorruptSegments++;}}
     foreach(var session in groups.Values){session.Records=session.Records.OrderBy(x=>x.Sequence).ToList();var unique=new List<FreezeGuardRecord>();long previous=0;foreach(var record in session.Records){if(record.Sequence<=previous){session.CorruptEvidence=true;continue;}previous=record.Sequence;unique.Add(record);}session.Records=unique;var start=unique.FirstOrDefault(x=>x.RecordType=="SessionStart");if(start!=null){if(!string.Equals(session.BootId,start.BootId,StringComparison.Ordinal)||unique.Any(x=>x.BootId!=start.BootId||x.BootIdentitySource!=start.BootIdentitySource))session.CoverageLimited=true;session.BootId=start.BootId;session.BootIdentitySource=start.BootIdentitySource;session.BootTimeUtc=start.BootTimeUtc;}session.LastDurableSequence=session.Records.Where(x=>x.RecordType=="DurabilityCheckpoint").Select(x=>x.PersistedThroughSequence).Where(x=>x>=0&&x<=previous).DefaultIfEmpty(0).Max();session.LastPersistedRecord=session.Records.Where(x=>x.RecordType!="DurabilityCheckpoint"&&x.Sequence<=session.LastDurableSequence).LastOrDefault();session.LastPersistedSample=session.Records.Where(x=>x.RecordType=="TelemetrySample"&&x.Sequence<=session.LastDurableSequence).LastOrDefault();session.CleanStopPersisted=session.Records.Any(x=>x.RecordType=="SessionStop"&&x.Sequence<=session.LastDurableSequence);session.CoverageLimited=session.CoverageLimited||result.CoverageLimited;}
    result.Sessions=groups.Values.OrderByDescending(s=>s.Records.Select(x=>x.Sequence).DefaultIfEmpty(0).Max()).ToList();
   }catch(UnauthorizedAccessException){result.FailureCode="StorageAccessDenied";}catch(IOException ex){result.FailureCode=ex.Message=="UnsafeRecorderRoot"||ex.Message=="UnexpectedRecorderReparsePoint"?"UnsafeRecorderPath":"StorageIoFailure";}catch{result.FailureCode="StorageDataRejected";}return result;
  }
  internal static SegmentRead ReadSegment(string path,FreezeGuardRecorderOptions options){
   var output=new SegmentRead();try{byte[] bytes;using(var input=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete)){long len=input.Length;if(len<=0||len>options.MaximumSegmentBytes){output.Corrupt=true;return output;}bytes=new byte[(int)len];int offset=0;while(offset<bytes.Length){int read=input.Read(bytes,offset,bytes.Length-offset);if(read==0)break;offset+=read;}if(offset!=bytes.Length){output.Truncated=true;return output;}}bool terminated=bytes[bytes.Length-1]==(byte)'\n';string text=new UTF8Encoding(false,true).GetString(bytes);string[] lines=text.Split('\n');int complete=lines.Length-1;if(lines.Length==0||lines[0].Length==0){output.Corrupt=true;return output;}FreezeGuardRecord header;try{header=Serializer().Deserialize<FreezeGuardRecord>(lines[0].TrimEnd('\r'));}catch{output.Corrupt=true;return output;}Guid sessionGuid;DateTimeOffset headerTime;if(header==null||header.SchemaVersion!=1||header.RecordType!="SegmentHeader"||header.Sequence!=0||header.PersistedThroughSequence<0||!Guid.TryParse(header.SessionId,out sessionGuid)||!SafeHeaderIdentity(header.BootId).Equals(header.BootId,StringComparison.Ordinal)||!SafeHeaderIdentity(header.BootIdentitySource).Equals(header.BootIdentitySource,StringComparison.Ordinal)||!DateTimeOffset.TryParse(header.UtcTimestamp,CultureInfo.InvariantCulture,DateTimeStyles.AssumeUniversal|DateTimeStyles.AdjustToUniversal,out headerTime)||header.MonotonicTicks<0||header.MonotonicFrequency<0){output.Unsupported=header!=null&&header.SchemaVersion!=1;output.Corrupt=!output.Unsupported;return output;}output.SessionId=sessionGuid.ToString("D");output.BootId=SafeHeaderIdentity(header.BootId);output.BootSource=SafeHeaderIdentity(header.BootIdentitySource);output.PreviousSequence=header.PersistedThroughSequence;long previous=header.PersistedThroughSequence;
    if(Encoding.UTF8.GetByteCount(lines[0])>options.MaximumRecordBytes){output.Corrupt=true;return output;}output.HeaderUtcTimestamp=headerTime;Guid fileSession;var fileMatch=Regex.Match(Path.GetFileName(path),@"^fg-v1-[0-9]{8}T[0-9]{9}Z-([0-9a-f]{32})-[0-9]{4}\.fgs$",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);if(!fileMatch.Success||!Guid.TryParseExact(fileMatch.Groups[1].Value,"N",out fileSession)||fileSession.ToString("D")!=output.SessionId){output.Corrupt=true;return output;}int recordLines=complete-1;for(int i=1;i<=recordLines;i++){string line=lines[i].TrimEnd('\r');if(Encoding.UTF8.GetByteCount(line)>options.MaximumRecordBytes){output.Corrupt=true;break;}FreezeGuardRecord parsed;try{parsed=Serializer().Deserialize<FreezeGuardRecord>(line);}catch{if(!terminated&&i==complete){output.Truncated=true;break;}output.Corrupt=true;break;}if(parsed==null||parsed.SchemaVersion!=1){output.Unsupported=parsed!=null&&parsed.SchemaVersion!=1;output.Corrupt=!output.Unsupported;break;}if(!FreezeGuardPrivacy.IsRecordValid(parsed)){output.Corrupt=true;break;}parsed=FreezeGuardPrivacy.SafeRecord(parsed);if(parsed.SessionId!=output.SessionId||parsed.Sequence<=previous){output.Corrupt=true;break;}if(parsed.Sequence!=previous+1)output.CoverageLimited=true;if(parsed.RecordType=="DurabilityCheckpoint"&&(parsed.PersistedThroughSequence<0||parsed.PersistedThroughSequence>previous||parsed.Sequence<=parsed.PersistedThroughSequence)){output.Corrupt=true;break;}previous=parsed.Sequence;output.Records.Add(parsed);}
    if(!terminated){output.Truncated=true;}
   }catch(DecoderFallbackException){output.Corrupt=true;}catch(IOException){output.Corrupt=true;}catch(UnauthorizedAccessException){output.Corrupt=true;}catch{output.Corrupt=true;}return output;
  }
  static string SegmentSortKey(string path){var match=Regex.Match(Path.GetFileName(path),@"^fg-v1-[0-9]{8}T[0-9]{9}Z-([0-9a-f]{32})-([0-9]{4})\.fgs$",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);return match.Success?match.Groups[1].Value+"-"+match.Groups[2].Value:Path.GetFileName(path);}
  static bool AllowedRecordType(string value){return new[]{"SessionStart","Heartbeat","TelemetrySample","EventEvidence","Suspend","Resume","SessionStop","DurabilityCheckpoint"}.Contains(value,StringComparer.Ordinal);}
  static string SafeHeaderIdentity(string value){return string.IsNullOrWhiteSpace(value)||value.Length>64||value.Any(c=>!(char.IsLetterOrDigit(c)||c=='-'||c=='_'||c==':'||c=='.'))?"Unknown":value;}
 }
}
