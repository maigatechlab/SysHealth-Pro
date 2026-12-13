using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Resources;
using System.Text.RegularExpressions;

namespace SysHealthPro {
 public static class Localization {
  const string BaseName = "SysHealthPro.Resources.Strings";
  static readonly ResourceManager Resources = new ResourceManager(BaseName, typeof(Localization).Assembly);
#if !STORE_BUILD
  static readonly ResourceManager ProfessionalResources = new ResourceManager("SysHealthPro.Resources.Professional.Strings", typeof(Localization).Assembly);
#endif
  static readonly Dictionary<string,string> Labels = CreateLabels();
  static readonly CultureInfo SystemCulture = CultureInfo.CurrentUICulture;
  static CultureInfo uiCulture = CultureInfo.GetCultureInfo("en-US");

  public static string Preference { get; private set; } = "system";
  public static CultureInfo UiCulture { get { return uiCulture; } }
  public static string[] SupportedCultures { get { return new[] { "en-US", "en-CA", "fr-CA", "fr-FR" }; } }

  public static void Initialize() { Apply(Advanced.LoadLanguagePreference(), CultureInfo.CurrentUICulture); }

  public static void Apply(string preference, CultureInfo systemCulture = null) {
   preference = NormalizePreference(preference);
   systemCulture = systemCulture ?? SystemCulture;
   string name;
   if (preference == "system") name = SupportedSystemCulture(systemCulture.Name);
   else if (preference == "fr") name = systemCulture.Name.EndsWith("-CA", StringComparison.OrdinalIgnoreCase) ? "fr-CA" : "fr-FR";
   else name = systemCulture.Name.EndsWith("-CA", StringComparison.OrdinalIgnoreCase) ? "en-CA" : "en-US";
   uiCulture = CultureInfo.GetCultureInfo(name);
   CultureInfo.CurrentUICulture = uiCulture;
   CultureInfo.CurrentCulture = uiCulture;
   Preference = preference;
  }

  public static string NormalizePreference(string preference) {
   if (string.Equals(preference, "en", StringComparison.OrdinalIgnoreCase) || string.Equals(preference, "English", StringComparison.OrdinalIgnoreCase)) return "en";
   if (string.Equals(preference, "fr", StringComparison.OrdinalIgnoreCase) || string.Equals(preference, "Français", StringComparison.OrdinalIgnoreCase)) return "fr";
   return "system";
  }

  static string SupportedSystemCulture(string name) {
   if (string.Equals(name, "fr-CA", StringComparison.OrdinalIgnoreCase)) return "fr-CA";
   if (string.Equals(name, "fr-FR", StringComparison.OrdinalIgnoreCase)) return "fr-FR";
   if (string.Equals(name, "en-CA", StringComparison.OrdinalIgnoreCase)) return "en-CA";
   return name.StartsWith("fr", StringComparison.OrdinalIgnoreCase) ? "fr-FR" : "en-US";
  }

  public static string Get(string key) {
   if (string.IsNullOrEmpty(key)) return string.Empty;
   string value=Resources.GetString(key,uiCulture);
#if !STORE_BUILD
   if(value==null)value=ProfessionalResources.GetString(key,uiCulture);
#endif
   return value ?? Resources.GetString(key, CultureInfo.GetCultureInfo("en-US")) ?? "[" + key + "]";
  }
  public static string GetFor(string key, CultureInfo culture) {
   string value=Resources.GetString(key,culture);
#if !STORE_BUILD
   if(value==null)value=ProfessionalResources.GetString(key,culture);
#endif
   return value ?? Resources.GetString(key, CultureInfo.GetCultureInfo("en-US")) ?? "[" + key + "]";
  }

  public static string Format(string key, params object[] args) {
   return string.Format(uiCulture, Get(key), args ?? new object[0]);
  }
  public static string PresentTimestamp(string value) {
   DateTimeOffset parsed;
   if (DateTimeOffset.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.None, out parsed)) return parsed.ToLocalTime().ToString("g",uiCulture);
   return value ?? string.Empty;
  }

  // Canonical values remain in reports and diagnostic models; this maps known display labels only.
  public static string Present(string canonical) {
   if (canonical == null) return string.Empty;
   string key;
   if (Labels.TryGetValue(canonical, out key)) return Get(key);
   if (canonical.EndsWith("State",StringComparison.Ordinal)&&Labels.TryGetValue(canonical.Substring(0,canonical.Length-5),out key)) return Format("FieldEvidenceState",Present(canonical.Substring(0,canonical.Length-5)));
   string translated = PresentDynamic(canonical);
   return translated ?? canonical;
  }

  static string PresentDynamic(string value) {
   Match m;
   if ((m=Regex.Match(value,@"^Historical evidence: (\d+) fatal WHEA records were captured in the selected lookback\.$")).Success) return Format("FindingFatalWhea",m.Groups[1].Value);
   if ((m=Regex.Match(value,@"^Historical evidence: (\d+) processor internal parity records were captured in the selected lookback\. Most frequent APIC ID: (.+) \((\d+)\)\. APIC IDs are logical contexts, not physical core numbers\.$")).Success) return Format("FindingProcessorParity",m.Groups[1].Value,Present(m.Groups[2].Value),m.Groups[3].Value);
   if ((m=Regex.Match(value,@"^Historical evidence: (\d+) corrected WHEA records were captured in the selected lookback\.$")).Success) return Format("FindingCorrectedWhea",m.Groups[1].Value);
   if ((m=Regex.Match(value,@"^Historical evidence: (\d+) VIDEO_TDR_FAILURE bugcheck records; (\d+) graphics-timeout WER records \(may repeat\)\.$")).Success) return Format("FindingGraphics",m.Groups[1].Value,m.Groups[2].Value);
   if ((m=Regex.Match(value,@"^Historical evidence: (\d+) Kernel-Power 41 records were captured in the selected lookback\.$")).Success) return Format("FindingRestarts",m.Groups[1].Value);
   if ((m=Regex.Match(value,@"^Historical evidence: (\d+) bugcheck records were captured; dumps are not analyzed\.$")).Success) return Format("FindingBugchecks",m.Groups[1].Value);
   if ((m=Regex.Match(value,@"^(.+) dirty bit is set\.$")).Success) return Format("FindingDirtySet",m.Groups[1].Value);
   if ((m=Regex.Match(value,@"^(.+) dirty bit unavailable\.$")).Success) return Format("FindingDirtyUnavailable",m.Groups[1].Value);
   if ((m=Regex.Match(value,@"^(.+) reports (Healthy|Warning|Unhealthy|Unknown)$")).Success) return Format("FindingStorageHealth",m.Groups[1].Value,Present(m.Groups[2].Value));
   if ((m=Regex.Match(value,@"^(.+) temperature is unavailable from the Windows storage reliability provider\.$")).Success) return Format("FindingTemperatureUnavailable",m.Groups[1].Value);
   if ((m=Regex.Match(value,@"^(.+) reliability values unavailable or incomplete: (.+)\. Missing values are not zero\.$")).Success) return Format("FindingReliabilityMissing",m.Groups[1].Value,m.Groups[2].Value);
   if ((m=Regex.Match(value,@"^(.+) reports uncorrected I/O errors\.$")).Success) return Format("FindingUncorrectedIO",m.Groups[1].Value);
   if ((m=Regex.Match(value,@"^(.+) reports wear at or above 100%\.$")).Success) return Format("FindingWear",m.Groups[1].Value);
   if ((m=Regex.Match(value,@"^(.+) at (.+): (.+); bitmap correction=(.+); bad sector KB=(.+); bad records=(.+); orphan recovery=(.+)$")).Success) return Format("FindingChkdsk",m.Groups[1].Value,PresentTimestamp(m.Groups[2].Value),Present(m.Groups[3].Value),Present(m.Groups[4].Value),Present(m.Groups[5].Value),Present(m.Groups[6].Value),Present(m.Groups[7].Value));
   if ((m=Regex.Match(value,@"^Historical window: (.+) — (\d+) captured; latest (.+)$")).Success) return Format("FindingSystemEvent",m.Groups[1].Value,m.Groups[2].Value,PresentTimestamp(m.Groups[3].Value));
   if ((m=Regex.Match(value,@"^(.+) error code (.+)$")).Success) return Format("FindingDevice",m.Groups[1].Value,m.Groups[2].Value);
   if ((m=Regex.Match(value,@"^Historical window: (\d+) captured LiveKernelEvent or BlueScreen reports\.$")).Success) return Format("FindingWer",m.Groups[1].Value);
   if ((m=Regex.Match(value,@"^(.+) data unavailable\. (.+)$")).Success) return Format("FindingSectionUnavailable",Present(m.Groups[1].Value),Present(m.Groups[2].Value));
   if ((m=Regex.Match(value,@"^Windows management provider error: (.+)\.$")).Success) return Format("FindingWindowsProviderError",m.Groups[1].Value);
   if ((m=Regex.Match(value,@"^Diagnostic provider error \((.+)\)\.$")).Success) return Format("FindingProviderError",m.Groups[1].Value);
   if ((m=Regex.Match(value,@"^(\d+) minutes estimated$")).Success) return Format("BatteryRuntimeEstimated",m.Groups[1].Value);
   if ((m=Regex.Match(value,@"^Unrecognized status \((\d+)\)$")).Success) return Format("BatteryUnrecognized",m.Groups[1].Value);
   if ((m=Regex.Match(value,@"^(\d+) records; (\d+) without usable IDs(; no usable report IDs, so deduplication is unavailable)?$")).Success) return Format("NoteWerDetail",m.Groups[1].Value,m.Groups[2].Value)+(m.Groups[3].Success?Get("NoteWerNoIds"):string.Empty);
   return null;
  }

  public static string CultureForPreference(string preference, string systemCultureName) {
   string previous = Preference;
   var old = uiCulture;var oldUi=CultureInfo.CurrentUICulture;var oldCurrent=CultureInfo.CurrentCulture;
   try { Apply(preference, CultureInfo.GetCultureInfo(systemCultureName)); return uiCulture.Name; }
   finally { uiCulture = old; Preference = previous; CultureInfo.CurrentUICulture = oldUi; CultureInfo.CurrentCulture = oldCurrent; }
  }

  public static string[] RequiredKeys() { return Resources.GetResourceSet(CultureInfo.GetCultureInfo("en-US"), true, true).Cast<System.Collections.DictionaryEntry>().Select(x => Convert.ToString(x.Key, CultureInfo.InvariantCulture)).OrderBy(x => x, StringComparer.Ordinal).ToArray(); }
  public static string[] KeysFor(CultureInfo culture) { return Resources.GetResourceSet(culture, true, true).Cast<System.Collections.DictionaryEntry>().Select(x => Convert.ToString(x.Key, CultureInfo.InvariantCulture)).OrderBy(x => x, StringComparer.Ordinal).ToArray(); }
#if !STORE_BUILD
  public static string[] ProfessionalRequiredKeys() { return ProfessionalResources.GetResourceSet(CultureInfo.GetCultureInfo("en-US"),true,true).Cast<System.Collections.DictionaryEntry>().Select(x=>Convert.ToString(x.Key,CultureInfo.InvariantCulture)).OrderBy(x=>x,StringComparer.Ordinal).ToArray(); }
  public static string[] ProfessionalKeysFor(CultureInfo culture) { return ProfessionalResources.GetResourceSet(culture,true,true).Cast<System.Collections.DictionaryEntry>().Select(x=>Convert.ToString(x.Key,CultureInfo.InvariantCulture)).OrderBy(x=>x,StringComparer.Ordinal).ToArray(); }
#endif

  static Dictionary<string,string> CreateLabels() {
   var map = new Dictionary<string,string>(StringComparer.Ordinal) {
    {"High","SeverityHigh"},{"Warning","SeverityWarning"},{"Unknown","SeverityUnknown"},{"Info","SeverityInfo"},{"Standard user","PrivilegeStandard"},{"Elevated","PrivilegeElevated"},
    {"Overview","TabOverview"},{"Findings","TabFindings"},{"Evidence and modules","TabEvidence"},{"History","TabHistory"},{"Troubleshoot","TabTroubleshoot"},{"Monitor","TabMonitor"},{"Updates","TabUpdates"},{"Safety and limitations","TabSafety"},{"Guided troubleshooting","TroubleshootTitle"},{"Scan history and comparison","HistoryPanelTitle"},
    {"WHEA records","MetricWhea"},{"Unexpected restarts","MetricRestarts"},{"Bugcheck records","MetricBugchecks"},{"WER distinct report IDs","MetricWerIds"},{"Storage status","MetricStorage"},{"NTFS dirty bit","MetricDirtyBit"},{"RAM integrity","MetricRamIntegrity"},{"BIOS / SMBIOS version","MetricBios"},
    {"Hardware stability","AreaHardware"},{"Processor / firmware","AreaProcessor"},{"Graphics stability","AreaGraphics"},{"System restarts","AreaRestarts"},{"Crash investigation","AreaCrash"},{"Evidence coverage","AreaCoverage"},{"Storage","AreaStorage"},{"Storage telemetry","AreaTelemetry"},{"CHKDSK","AreaChkdsk"},{"File system","AreaFilesystem"},{"Devices","AreaDevices"},{"System events","AreaSystemEvents"},{"Crash reports","AreaCrashReports"},{"Permissions","AreaPermissions"},
    {"System inventory","FieldSystemInventory"},{"BIOS and firmware","FieldBios"},{"Battery and power","FieldBattery"},{"Volumes and dirty bit","FieldVolumes"},{"Physical disks and SSD counters","FieldPhysicalDisks"},{"CHKDSK reports","FieldChkdsk"},{"Hardware and system event timeline","FieldTimeline"},{"GPU and display","FieldGpu"},{"Problem devices","FieldProblemDevices"},{"Crash dump inventory","FieldCrashDumps"},{"Windows Error Reporting","FieldWer"},{"Code Integrity (app blocking)","FieldCodeIntegrity"},{"AppLocker script and MSI events","FieldAppLocker"},{"Building overall assessment","ScanBuildingAssessment"},
    {"Unknown / unavailable","ValueUnknownUnavailable"},{"Not tested","ValueNotTested"},{"Healthy","ValueHealthy"},{"Unhealthy","ValueUnhealthy"},{"Available","ValueAvailable"},{"Unavailable","ValueUnavailable"},{"Clean","ValueClean"},{"Dirty","ValueDirty"},{"Not applicable","ValueNotApplicable"},{"Read","ValueRead"},{"Partial or unavailable","ValuePartial"},{"Complete","ValueComplete"},{"Corrections reported","ValueCorrectionsReported"},{"No problems reported","ValueNoProblems"},{"Problems reported","ValueProblemsReported"},{"Confirmed","ValueConfirmed"},{"Incomplete","ValueIncomplete"},{"Ambiguous","ValueAmbiguous"},{"Unsupported","ValueUnsupported"},{"Malformed","ValueMalformed"},{"Structured","ValueStructured"},{"LocalizedMessageFallback","ValueLocalizedMessageFallback"},{"English","LanguageEnglish"},{"French","LanguageFrench"},{"Mixed","LanguageMixed"},{"UnexpectedRestart","DiagnosticUnexpectedRestart"},{"UnexpectedShutdown","DiagnosticUnexpectedShutdown"},{"FatalWhea","DiagnosticFatalWhea"},{"CorrectedWhea","DiagnosticCorrectedWhea"},{"WindowsErrorReport","DiagnosticWer"},{"DisplayDriverTimeout","DiagnosticDisplayTimeout"},{"NtfsFileSystemEvent","DiagnosticNtfs"},{"DiskEvent","DiagnosticDisk"},{"StorageControllerTimeout","DiagnosticStorageTimeout"},{"BugcheckReport","DiagnosticBugcheck"},{"Unknown / review raw report","ValueReviewRaw"},{"No matching records returned","ValueNoRecords"},
    {"System stability requires attention","AssessmentAttention"},{"Review recommended","AssessmentReview"},{"Assessment incomplete","AssessmentIncomplete"},{"No high-priority findings captured","AssessmentNoHigh"},{"Rule-based review of the selected historical event window and current inventory, not a diagnosis or health percentage. Two or more corrected hardware records trigger a high investigation priority (a conservative project rule, not a vendor threshold). Missing data and collection limits constrain conclusions. No automatic repairs.","AssessmentExplanation"},
    {"Captured records, not independent hardware incidents","NoteWhea"},{"Kernel-Power 41; not a cause diagnosis","NoteRestarts"},{"System event 1001","NoteBugcheck"},{"Inventory only; no memory test","NoteRam"},
    {"Read-only snapshot; no repair or file-content validation.","LimitReadOnly"},{"Missing counters are unknown, not zero. Storage provider support varies.","LimitMissing"},{"CHKDSK English and French summaries are parsed; unsupported or incomplete output remains unknown. Zero bad sectors is not a full SSD health test.","LimitChkdsk"},{"Events are selected and capped; structured fields are allowlisted and provider/version-specific. Raw messages may remain in the Windows display language. Absence is not proof of health; timestamps do not prove causation.","LimitEvents"},{"Crash dumps are inventoried, not analyzed. No stress or memory test is run.","LimitCrash"},
    {"Prioritize backup and investigate the drive/controller.","ActionDriveHigh"},{"Review reliability counters and vendor guidance; a warning does not confirm imminent drive failure.","ActionDriveWarning"},{"Reported status alone does not establish file integrity or complete SSD health.","ActionDriveHealthy"},{"Health status is unavailable; review provider support and vendor diagnostics. Unknown is not healthy.","ActionDriveUnknown"},{"Back up important data; preserve dumps and request vendor hardware evaluation.","ActionHardware"},{"Verify OEM BIOS version and factory-default voltage/power settings. Preserve WHEA evidence. If repeated at defaults, contact the manufacturer. Recurrence does not establish a defective CPU.","ActionProcessor"},{"Inspect WHEA component/error type and firmware settings; no failing component confirmed.","ActionWhea"},{"Inspect GPU driver history and dumps; test OEM graphics drivers and display/power settings one change at a time. GPU failure is not established.","ActionGraphics"},{"Correlate with bugchecks, power events and dumps. Event 41 alone does not identify cause.","ActionRestart"},{"Open corresponding dumps in Microsoft WinDbg and run !analyze -v. Review symbols and stack before drawing conclusions.","ActionCrash"},{"Review device status in Device Manager.","ActionDevice"},{"Historical result; verify current dirty bit and SSD health. Unknown fields require raw log review.","ActionChkdskReview"},{"Back up and examine full report; verify storage and file integrity.","ActionChkdskHigh"},{"Review event message and nearby timestamps; Event 41 and correlation alone do not identify cause.","ActionEvent"},{"Verify log access and retention; absence of evidence is not proof of health.","ActionEvidence"},{"Counts reflect captured records only, not complete log history.","ActionCollectionLimit"},
    {"One or more event collection limits reached.","FindingCollectionLimit"},{"System event evidence unavailable or no matching events returned.","FindingSystemUnavailable"},{"Running with standard user privileges.","FindingStandardUser"},{"Protected storage counters, logs or crash dumps may be unavailable. Unavailable results are not evidence of good health.","FindingProviderAccess"},{"No matching records returned.","FindingNoRecords"},{"Check provider support or retained log coverage as applicable.","FindingCheckProvider"},{"Review access or provider support. Other sections may still be available.","FindingReviewProvider"},{"Event collection limit reached.","FindingEventLimit"},{"Counts reflect captured events only; use Event Viewer for complete history.","FindingEventLimitAction"},{"Access denied by Windows or the diagnostic provider.","FindingAccessDenied"},{"The diagnostic provider timed out.","FindingProviderTimeout"},{"The diagnostic provider could not read the requested data.","FindingProviderReadError"},
    {"Discharging","BatteryDischarging"},{"Unknown (AC power; not discharging)","BatteryAcPower"},{"Fully charged","BatteryFullyCharged"},{"Low","BatteryLow"},{"Critical","BatteryCritical"},{"Charging","BatteryCharging"},{"Charging (high)","BatteryChargingHigh"},{"Charging (low)","BatteryChargingLow"},{"Charging (critical)","BatteryChargingCritical"},{"Undefined","BatteryUndefined"},{"Partially charged","BatteryPartiallyCharged"},{"No reliable runtime estimate available","BatteryNoRuntime"},{"True","ValueTrue"},{"False","ValueFalse"},
    {"Back up and review storage events before repair.","ActionDirtySet"},{"Verify using Windows diagnostics.","ActionDirtyUnknown"},{"No temperature reading is not 0 °C and does not establish overheating; use vendor-supported diagnostics if a temperature is required.","ActionTemperatureUnavailable"},{"Provider support varies by drive, controller and firmware. Review the optional counter error and vendor documentation.","ActionReliabilityMissing"},{"Back up and investigate drive/controller.","ActionUncorrectedIO"},{"Verify vendor endurance indicator and plan replacement.","ActionWear"},
    {"WER event data unavailable; count is unknown","NoteWerUnavailable"},{"Provider-reported; counters may be missing","NoteProviderStatus"},{"Current snapshot, not file integrity","NoteDirtySnapshot"},{"Manufacturer firmware version, not Windows build","NoteBiosVersion"}
   };
   foreach(var field in new[]{
    new[]{"Class","FieldClass"},new[]{"Manufacturer","FieldManufacturer"},new[]{"Model","FieldModel"},new[]{"TotalPhysicalMemory","FieldTotalPhysicalMemory"},new[]{"Caption","FieldCaption"},new[]{"Version","FieldVersion"},new[]{"BuildNumber","FieldBuildNumber"},new[]{"LastBootUpTime","FieldLastBoot"},new[]{"FreePhysicalMemory","FieldFreePhysicalMemory"},new[]{"TotalVisibleMemorySize","FieldTotalVisibleMemory"},new[]{"NumberOfCores","FieldCoreCount"},new[]{"NumberOfLogicalProcessors","FieldLogicalProcessorCount"},new[]{"MaxClockSpeed","FieldMaxClock"},new[]{"BankLabel","FieldBankLabel"},new[]{"Capacity","FieldCapacity"},new[]{"Speed","FieldSpeed"},new[]{"ConfiguredClockSpeed","FieldConfiguredSpeed"},new[]{"PartNumber","FieldPartNumber"},new[]{"SMBIOSBIOSVersion","FieldSmbiosVersion"},new[]{"ReleaseDate","FieldReleaseDate"},new[]{"Name","FieldName"},new[]{"BatteryStatus","FieldBatteryStatus"},new[]{"BatteryStatusCode","FieldBatteryStatusCode"},new[]{"EstimatedChargeRemaining","FieldCharge"},new[]{"EstimatedRunTime","FieldRuntime"},new[]{"EstimatedRunTimeNote","FieldRuntimeNote"},new[]{"Drive","FieldDrive"},new[]{"FileSystem","FieldFileSystemLabel"},new[]{"CapacityGiB","FieldCapacityGiB"},new[]{"FreeGiB","FieldFreeGiB"},new[]{"DirtyBit","FieldDirtyBitRow"},new[]{"FriendlyName","FieldFriendlyName"},new[]{"DeviceId","FieldDeviceId"},new[]{"MediaType","FieldMediaType"},new[]{"BusType","FieldBusType"},new[]{"HealthStatus","FieldHealthStatus"},new[]{"OperationalStatus","FieldOperationalStatus"},new[]{"Size","FieldSize"},new[]{"Health","FieldHealth"},new[]{"Temperature","FieldTemperature"},new[]{"TemperatureMax","FieldTemperatureMax"},new[]{"Wear","FieldWear"},new[]{"PowerOnHours","FieldPowerOnHours"},new[]{"ReadErrorsTotal","FieldReadErrors"},new[]{"WriteErrorsTotal","FieldWriteErrors"},new[]{"ReadErrorsUncorrected","FieldUncorrectedReadErrors"},new[]{"WriteErrorsUncorrected","FieldUncorrectedWriteErrors"},new[]{"CounterError","FieldCounterError"},new[]{"CounterStatus","FieldCounterStatus"},new[]{"TemperatureStatus","FieldTemperatureStatus"},new[]{"ReliabilityStatus","FieldReliabilityStatus"},new[]{"Parsed","FieldParsedResult"},new[]{"ParseState","FieldParseState"},new[]{"ParserLanguage","FieldParserLanguage"},new[]{"Volume","FieldVolume"},new[]{"Status","FieldStatus"},new[]{"BitmapCorrected","FieldBitmapCorrected"},new[]{"NoFurtherAction","FieldNoFurtherAction"},new[]{"SurfaceStagesReported","FieldSurfaceStages"},new[]{"SurfaceTestCompleted","FieldSurfaceCompleted"},new[]{"SurfaceTestState","FieldSurfaceState"},new[]{"FieldStates","FieldFieldStates"},new[]{"FileRecords","FieldFileRecords"},new[]{"BadFileRecords","FieldBadFileRecords"},new[]{"OrphansRecovered","FieldOrphans"},new[]{"BadSectorKB","FieldBadSectorKB"},new[]{"UnusedSecurityDescriptors","FieldUnusedDescriptors"},new[]{"TotalKB","FieldTotalKB"},new[]{"AvailableKB","FieldAvailableKB"},new[]{"Time","FieldTime"},new[]{"Modified","FieldModified"},new[]{"Log","FieldLog"},new[]{"Id","FieldId"},new[]{"Version","FieldVersion"},new[]{"Provider","FieldProvider"},new[]{"Level","FieldLevel"},new[]{"RecordId","FieldRecordId"},new[]{"Message","FieldMessage"},new[]{"AnalysisKey","FieldAnalysisKey"},new[]{"AnalysisState","FieldAnalysisState"},new[]{"AnalysisSource","FieldAnalysisSource"},new[]{"AssessmentClassificationSource","FieldAnalysisSource"},new[]{"AssessmentClassificationState","FieldAnalysisState"},new[]{"BugcheckCode","FieldBugcheckCode"},new[]{"ApicId","FieldApicId"},new[]{"ErrorSource","FieldErrorSource"},new[]{"WerEventName","FieldWerEventName"},new[]{"WerCode","FieldWerCode"},new[]{"ReportId","FieldReportId"},new[]{"PowerButtonSignal","FieldPowerButtonSignal"},new[]{"SleepInProgress","FieldSleepInProgress"},new[]{"Error","FieldError"},new[]{"Path","FieldPath"},new[]{"Bytes","FieldBytes"},new[]{"PNPClass","FieldPnPClass"},new[]{"ConfigManagerErrorCode","FieldConfigManagerCode"},new[]{"DriverVersion","FieldDriverVersion"},new[]{"DriverDate","FieldDriverDate"},new[]{"CurrentHorizontalResolution","FieldHorizontalResolution"},new[]{"CurrentVerticalResolution","FieldVerticalResolution"},new[]{"CurrentRefreshRate","FieldRefreshRate"}
   }) map[field[0]]=field[1];
   return map;
  }
 }
}
