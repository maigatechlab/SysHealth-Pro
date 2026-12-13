using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Automation;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;

namespace SysHealthPro {
 public sealed class DisplayValueConverter : IValueConverter {
  public object Convert(object value,Type targetType,object parameter,CultureInfo culture){return Localization.Present(value==null?string.Empty:System.Convert.ToString(value,CultureInfo.InvariantCulture));}
  public object ConvertBack(object value,Type targetType,object parameter,CultureInfo culture){throw new NotSupportedException();}
 }
 public static class App {
  [STAThread] public static int Main(string[] args) {
   if(args.Length>0 && args[0]=="--integration-test") return IntegrationTests.Run(args);
   if(args.Length>0 && args[0]=="--self-test") {
    try {
     if(args.Length<2) return 2;
     var p=Engine.ParseCheck(File.ReadAllText(args[1]));
     if(p.Volume!="C:"||p.Status!="Corrections reported"||p.BitmapCorrected!=true||p.NoFurtherAction!=true||p.FileRecords!=100000||p.BadFileRecords!=0||p.OrphansRecovered!=0||p.BadSectorKB!=0||p.UnusedSecurityDescriptors!=42||p.SurfaceStagesReported!=null||p.TotalKB!=100000000||p.AvailableKB!=50000000)throw new Exception("Synthetic fixture mismatch");
     var unknown=Engine.ParseCheck("unrecognized");if(unknown.BadSectorKB!=null||unknown.FileRecords!=null||unknown.Status.IndexOf("Unknown",StringComparison.Ordinal)!=0)throw new Exception("Missing values must remain unknown");
     if(Engine.ParseCheck("12 KB in bad sectors").BadSectorKB!=12)throw new Exception("Nonzero bad sector test failed");
     if(Engine.ParseCheck("Windows has scanned the file system and found no problems.").Status!="No problems reported")throw new Exception("Clean result test failed");
     if(Engine.ParseCheck("Stage 4: Looking for bad clusters in user file data ...\nStage 5: Looking for bad, free clusters ...").SurfaceStagesReported!=true)throw new Exception("Surface stage test failed");
     Assessment.SelfTest();
     Engine.SelfTest();
     Advanced.SelfTest();
     return 0;
    }catch(Exception ex){Console.Error.WriteLine(ex.Message);return 1;}
   }
   Localization.Initialize();return new Application().Run(new MainWindow());
  }
 }
 public sealed class MainWindow:Window {
#if PREVIEW_BUILD
  const string AppVersion = "3.2.0-preview.5";
#elif STORE_BUILD
  const string AppVersion = "3.1.2";
#else
  const string AppVersion = "3.2.0-preview.5";
#endif
#if STORE_BUILD
  string Edition {get{return Localization.Get("EditionCommunity");}}
  internal const int ExpectedTabCount = 10;
  string DeploymentNote {get{return Localization.Get("DeploymentCommunity");}}
#else
  string Edition {get{return Localization.Get("EditionProfessional");}}
  internal const int ExpectedTabCount = 11;
  string DeploymentNote {get{return Localization.Get("DeploymentProfessional");}}
#endif
  readonly ComboBox days=new ComboBox{Width=85,ItemsSource=new[]{7,30,90},SelectedIndex=1,Margin=new Thickness(6,0,10,0)};
  readonly Button scan=new Button(), cancel=new Button{IsEnabled=false}, export=new Button{IsEnabled=false};
  readonly ComboBox language=new ComboBox{Width=165,Margin=new Thickness(8,0,8,0)};
  readonly TextBlock status=new TextBlock{Foreground=Brushes.White,VerticalAlignment=VerticalAlignment.Center};
  readonly ProgressBar progress=new ProgressBar{Height=4,IsIndeterminate=false};
  readonly TabControl tabs=new TabControl(); readonly DataGrid findings=new DataGrid{AutoGenerateColumns=false,IsReadOnly=true,CanUserAddRows=false,HeadersVisibility=DataGridHeadersVisibility.Column};
  readonly ListBox sections=new ListBox{MinWidth=215}; readonly TextBox details=new TextBox{IsReadOnly=true,AcceptsReturn=true,TextWrapping=TextWrapping.Wrap,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Auto,FontFamily=new FontFamily("Consolas"),FontSize=13};
  readonly ComboBox history=new ComboBox{Width=205,Margin=new Thickness(8,0,4,0),IsEnabled=false}; readonly List<Report> reports=new List<Report>();
  readonly StackPanel overview=new StackPanel{Margin=new Thickness(14)};
  DockPanel layoutRoot; WrapPanel actionBar; TextBlock layoutFooter;
  Report report; CancellationTokenSource cts; AdvancedPanel advanced; FreezeGuardPanel freezeGuard; bool changingLanguage;
  static Brush Color(string s){return (Brush)new BrushConverter().ConvertFromString(s);}
  static JavaScriptSerializer Serializer(){return new JavaScriptSerializer{MaxJsonLength=int.MaxValue,RecursionLimit=100};}
  static ImageSource LoadWindowIcon(){var uri=new Uri("pack://application:,,,/Assets/SysHealthPro.ico",UriKind.Absolute);var decoder=new IconBitmapDecoder(uri,BitmapCreateOptions.PreservePixelFormat,BitmapCacheOption.OnLoad);var frame=decoder.Frames.OrderByDescending(x=>x.PixelWidth).FirstOrDefault();if(frame==null)throw new InvalidOperationException(Localization.Get("SectionIconUnavailable"));frame.Freeze();return frame;}
  public MainWindow():this(null,null){}
  internal MainWindow(Func<string,bool> freezeGuardConsent,Func<FreezeGuardRecorder> freezeGuardRecorderFactory){
   Title=Localization.Format("AppTitle",AppVersion,Edition);Icon=LoadWindowIcon();Width=1150;Height=760;MinWidth=800;MinHeight=540;WindowStartupLocation=WindowStartupLocation.CenterScreen;Background=Color("#F3F6FA");scan.Content=Localization.Get("RunDiagnostics");cancel.Content=Localization.Get("Cancel");export.Content=Localization.Get("ExportReport");status.Text=Localization.Get("ReadyNoScan");language.ItemsSource=new[]{Localization.Get("LanguageSystem"),Localization.Get("LanguageEnglish"),Localization.Get("LanguageFrench")};language.SelectedIndex=Localization.Preference=="en"?1:Localization.Preference=="fr"?2:0;AutomationProperties.SetName(language,Localization.Get("LanguageSelectName"));
   var root=new DockPanel();layoutRoot=root;Content=root;
   var header=new StackPanel{Background=Color("#14253A"),Margin=new Thickness(0)};DockPanel.SetDock(header,Dock.Top);root.Children.Add(header);
   header.Children.Add(new TextBlock{Text=Localization.Format("HeaderTitle",Edition),FontSize=23,FontWeight=FontWeights.Bold,Foreground=Brushes.White,Margin=new Thickness(18,16,18,3)});
   header.Children.Add(new TextBlock{Text=Localization.Get("HeaderDescription"),Foreground=Color("#C3D4E7"),Margin=new Thickness(18,0,18,12)});
   var bar=new WrapPanel{Margin=new Thickness(14,0,14,14),VerticalAlignment=VerticalAlignment.Center};actionBar=bar;header.Children.Add(bar);
   bar.Children.Add(new TextBlock{Text=Localization.Get("Lookback"),Foreground=Brushes.White,VerticalAlignment=VerticalAlignment.Center});bar.Children.Add(days);bar.Children.Add(new TextBlock{Text=Localization.Get("LanguageLabel"),Foreground=Brushes.White,VerticalAlignment=VerticalAlignment.Center});bar.Children.Add(language);
   foreach(var b in new[]{scan,cancel,export}){b.Padding=new Thickness(12,7,12,7);b.Margin=new Thickness(3,0,3,0);bar.Children.Add(b);}bar.Children.Add(history);bar.Children.Add(status);header.Children.Add(progress);
   var footer=new TextBlock{Text=Localization.Get("FooterWarning"),Margin=new Thickness(14,8,14,8),Foreground=Color("#42556B"),TextWrapping=TextWrapping.Wrap};layoutFooter=footer;DockPanel.SetDock(footer,Dock.Bottom);root.Children.Add(footer);
   tabs.Margin=new Thickness(12);root.Children.Add(tabs);
   overview.Children.Add(new TextBlock{Text=Localization.Get("InitialOverview"),FontSize=18,Margin=new Thickness(8)});
   tabs.Items.Add(new TabItem{Header=Localization.Get("TabOverview"),Content=new ScrollViewer{Content=overview,VerticalScrollBarVisibility=ScrollBarVisibility.Auto}});
   foreach(var col in new[]{new[]{"Severity","ColumnSeverity"},new[]{"Area","ColumnArea"},new[]{"Evidence","ColumnEvidence"},new[]{"Action","ColumnAction"}}){var style=new Style(typeof(TextBlock));style.Setters.Add(new Setter(TextBlock.TextWrappingProperty,TextWrapping.Wrap));style.Setters.Add(new Setter(FrameworkElement.MarginProperty,new Thickness(5)));findings.Columns.Add(new DataGridTextColumn{Header=Localization.Get(col[1]),Binding=new Binding(col[0]){Converter=new DisplayValueConverter()},Width=col[0]=="Severity"?new DataGridLength(85):col[0]=="Area"?new DataGridLength(145):new DataGridLength(1,DataGridLengthUnitType.Star),ElementStyle=style});}
   tabs.Items.Add(new TabItem{Header=Localization.Get("TabFindings"),Content=findings});var grid=new Grid();grid.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(265)});grid.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)});grid.Children.Add(sections);Grid.SetColumn(details,1);grid.Children.Add(details);tabs.Items.Add(new TabItem{Header=Localization.Get("TabEvidence"),Content=grid});
   advanced=new AdvancedPanel(this,tabs,()=>report);
   freezeGuard=new FreezeGuardPanel(this,tabs,freezeGuardConsent,freezeGuardRecorderFactory);
   var about=new TextBlock{Margin=new Thickness(20),TextWrapping=TextWrapping.Wrap,Text=Localization.Format("SafetyText",DeploymentNote)};tabs.Items.Add(new TabItem{Header=Localization.Get("TabSafety"),Content=about});
   language.SelectionChanged+=(s,e)=>SaveLanguageSelection(true);scan.Click+=async(s,e)=>await Scan();cancel.Click+=(s,e)=>cts?.Cancel();export.Click+=(s,e)=>Export();sections.SelectionChanged+=(s,e)=>ShowSection();history.SelectionChanged+=(s,e)=>{if(history.SelectedIndex>=0&&history.SelectedIndex<reports.Count)Display(reports[history.SelectedIndex]);};
   Closing+=OnClosing;
  }
  bool allowFreezeGuardClose,freezeGuardShutdownPending,closeAfterScan;
  async void OnClosing(object sender,System.ComponentModel.CancelEventArgs e){
   if(cts!=null){e.Cancel=true;closeAfterScan=true;cts.Cancel();status.Text=Localization.Get("CancelRequested");return;}
   if(allowFreezeGuardClose||freezeGuard==null||!freezeGuard.HasWork)return;
   e.Cancel=true;if(freezeGuardShutdownPending)return;freezeGuardShutdownPending=true;IsEnabled=false;
   try{await freezeGuard.ShutdownAsync();}
   finally{freezeGuardShutdownPending=false;allowFreezeGuardClose=true;IsEnabled=true;Close();}
  }
  void SaveLanguageSelection(bool showRestartPrompt){if(changingLanguage||language.SelectedIndex<0)return;string choice=language.SelectedIndex==1?"en":language.SelectedIndex==2?"fr":"system",previous=Advanced.LoadLanguagePreference();if(choice==previous)return;try{Advanced.SaveLanguagePreference(choice);if(showRestartPrompt)MessageBox.Show(this,Localization.Get("LanguageRestart"),Localization.Get("LanguageLabel"),MessageBoxButton.OK,MessageBoxImage.Information);}catch(Exception ex){changingLanguage=true;language.SelectedIndex=previous=="en"?1:previous=="fr"?2:0;changingLanguage=false;MessageBox.Show(this,Localization.Format("LanguageSaveError",ex.Message),Localization.Get("LanguageLabel"),MessageBoxButton.OK,MessageBoxImage.Error);}}
  async Task Scan(){if(cts!=null)return;cts=new CancellationTokenSource();scan.IsEnabled=false;cancel.IsEnabled=true;export.IsEnabled=false;history.IsEnabled=false;progress.IsIndeterminate=true;status.Text=Localization.Get("ScanPreparing");int d=(int)days.SelectedItem;
   try{var p=new Progress<string>(s=>status.Text=Localization.Format("ScanProgress",Localization.Present(s)));var result=await Task.Run(()=>Engine.Scan(d,p,cts.Token));reports.Add(result);advanced.OnNewScan(result);history.Items.Add(DateTimeOffset.Now.ToString("g",Localization.UiCulture)+" / "+d+" "+Localization.Get("Lookback"));history.SelectedIndex=reports.Count-1;Display(result,true);tabs.SelectedIndex=0;}
   catch(OperationCanceledException){status.Text=Localization.Get("ScanCancelled");}catch(Exception ex){status.Text=Localization.Get("ScanFailed");MessageBox.Show(this,ex.Message,Localization.Get("DiagnosticError"));}
   finally{cts.Dispose();cts=null;scan.IsEnabled=true;cancel.IsEnabled=false;export.IsEnabled=report!=null;history.IsEnabled=reports.Count>0;progress.IsIndeterminate=false;if(closeAfterScan)Dispatcher.BeginInvoke(new Action(()=>Close()));}
  }
  internal void TestDisplay(Report r,bool scanCompleted=false){Display(r,scanCompleted);if(tabs.Items.Count!=ExpectedTabCount||overview.Children.Count<5||findings.ItemsSource==null||sections.ItemsSource==null)throw new InvalidOperationException("Dashboard binding failed.");}
  internal string[] TestTabHeaders(){return tabs.Items.OfType<TabItem>().Select(x=>Convert.ToString(x.Header)).ToArray();}
  internal int TestLanguageSelectionIndex {get{return language.SelectedIndex;}}
  internal void TestSelectLanguage(int index){if(index<0||index>2)throw new ArgumentOutOfRangeException("index");changingLanguage=true;language.SelectedIndex=index;changingLanguage=false;SaveLanguageSelection(false);}
  internal string TestSafetyText(){var safety=tabs.Items.OfType<TabItem>().FirstOrDefault(x=>Convert.ToString(x.Header)==Localization.Get("TabSafety"));return (safety?.Content as TextBlock)?.Text??string.Empty;}
  internal string TestReportStatus {get{return status.Text;}}
  internal string TestLayoutAtScale(double scale){int percent=(int)Math.Round(scale*100);if(!new[]{100,125,150,200}.Contains(percent))throw new ArgumentOutOfRangeException("scale");const double deviceWidth=1600,deviceHeight=1080;Width=deviceWidth/scale;Height=deviceHeight/scale;UpdateLayout();layoutRoot.UpdateLayout();if(Math.Abs(Width-deviceWidth/scale)>1||Math.Abs(Height-deviceHeight/scale)>1)return "SKIP-SCALE: desktop work area clamped the simulated "+percent+"% viewport (requested "+(deviceWidth/scale).ToString("F0")+"x"+(deviceHeight/scale).ToString("F0")+" DIPs; actual "+Width.ToString("F0")+"x"+Height.ToString("F0")+").";if(tabs.Items.Count!=ExpectedTabCount)throw new InvalidOperationException("Unexpected edition tab count in layout test.");var client=new Rect(new Point(0,0),layoutRoot.RenderSize);if(client.Width<600||client.Height<300||!actionBar.IsVisible||actionBar.ActualWidth<500||layoutFooter.ActualWidth<500)throw new InvalidOperationException("Main window regions collapsed at simulated "+percent+"% scale.");foreach(var control in new FrameworkElement[]{language,scan,cancel,export,history,status}){var bounds=control.TransformToAncestor(actionBar).TransformBounds(new Rect(new Point(0,0),control.RenderSize));if(bounds.Left<-.5||bounds.Top<-.5||bounds.Right>actionBar.ActualWidth+.5||bounds.Bottom>actionBar.ActualHeight+.5)throw new InvalidOperationException("A primary action is outside the toolbar at simulated "+percent+"% scale.");}for(int index=0;index<tabs.Items.Count;index++){tabs.SelectedIndex=index;UpdateLayout();layoutRoot.UpdateLayout();var tabBounds=tabs.TransformToAncestor(layoutRoot).TransformBounds(new Rect(new Point(0,0),tabs.RenderSize));var content=(tabs.SelectedItem as TabItem)?.Content as FrameworkElement;if(content==null||!content.IsVisible||content.ActualWidth<300||content.ActualHeight<160||tabBounds.Left<-.5||tabBounds.Top<-.5||tabBounds.Right>client.Right+.5||tabBounds.Bottom>client.Bottom+.5)throw new InvalidOperationException("Tab "+index+" is clipped or collapsed at simulated "+percent+"% scale.");}return "SIMULATED WPF layout "+percent+"%: fixed 1600x1080 device-pixel viewport mapped to "+Width.ToString("F0")+"x"+Height.ToString("F0")+" DIPs; all edition tabs and primary actions remained within the client area. No desktop DPI setting changed; this does not measure actual OS DPI rendering.";}
  internal string TestHistoryStatus(){return advanced.HistoryStatusText;}
  internal bool TestAutoSaveEnabled(){return advanced.AutoSaveEnabled;}
  internal void TestSetAutoSave(bool enabled){advanced.SetAutoSaveEnabled(enabled);}
  internal void TestStartMonitoring(){advanced.TestStartMonitoring();}
  internal void TestStopMonitoring(){advanced.TestStopMonitoring();}
  internal bool TestMonitorActive(){return advanced.MonitorIsActive;}
  internal bool TestMonitorCancellationRequested(){return advanced.MonitorCancellationRequested;}
  internal Task TestStartFreezeGuardRecordingAsync(){return freezeGuard.TestStartRecordingAsync();}
  internal bool TestFreezeGuardHasRecorder{get{return freezeGuard.HasRecorder;}}
  internal void TestAutoSaveReport(Report r){advanced.OnNewScan(r);}
  void Display(Report r,bool scanCompleted=false){report=r;advanced?.Display(r);ShowOverview(r.OverallAssessment??Assessment.Build(r));findings.ItemsSource=r.Findings.OrderBy(f=>f.Severity=="High"?0:f.Severity=="Warning"?1:f.Severity=="Unknown"?2:3).ToList();sections.ItemsSource=r.Sections.Keys.Select(Localization.Present).ToList();sections.SelectedIndex=0;status.Text=Localization.Format("StatusSummary",Localization.Get(scanCompleted?"ScanComplete":"ReportLoaded"),Localization.Get(r.IsElevated?"PrivilegeElevated":"PrivilegeStandard"),r.Findings.Count(f=>f.Severity=="High"),r.Findings.Count(f=>f.Severity=="Warning"),r.Findings.Count(f=>f.Severity=="Unknown"));}
  static TextBlock Block(string text,double size=14,Brush brush=null,bool bold=false){return new TextBlock{Text=text,FontSize=size,Foreground=brush??Color("#14253A"),FontWeight=bold?FontWeights.Bold:FontWeights.Normal,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,3,0,3)};}
  static Border PanelCard(UIElement child){return new Border{Background=Brushes.White,BorderBrush=Color("#D6E0EB"),BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(7),Padding=new Thickness(12),Margin=new Thickness(4),Child=child};}
  static Brush SeverityColor(string severity){return Color(severity=="High"?"#B91C1C":severity=="Warning"?"#92400E":severity=="Unknown"?"#475569":"#166534");}
  void Bars(string title,List<CountRow> rows){overview.Children.Add(Block(title,18,null,true));if(rows.Count==0){overview.Children.Add(Block(Localization.Get("NoRecords")));return;}int max=rows.Max(x=>x.Count);foreach(var x in rows){var s=new StackPanel();s.Children.Add(Block(x.Label+" — "+x.Count,14,null,true));s.Children.Add(new ProgressBar{Minimum=0,Maximum=Math.Max(1,max),Value=x.Count,Height=9,Foreground=Color("#2563EB"),Margin=new Thickness(0,4,0,6)});overview.Children.Add(PanelCard(s));}}
  void ShowOverview(Assessment assessment){
   overview.Children.Clear();
   var heading=new StackPanel();heading.Children.Add(Block(Localization.Get("OverallAssessment"),12,Color("#475569"),true));heading.Children.Add(Block(Localization.Present(assessment.Status),24,SeverityColor(assessment.Priorities.Any(x=>x.Severity=="High")?"High":assessment.Priorities.Any(x=>x.Severity=="Warning")?"Warning":"Unknown"),true));heading.Children.Add(Block(Localization.Present(assessment.Explanation)));overview.Children.Add(PanelCard(heading));
   var tiles=new System.Windows.Controls.Primitives.UniformGrid{Columns=2};foreach(var m in assessment.Metrics){var s=new StackPanel();s.Children.Add(Block(Localization.Present(m.Label),13,Color("#475569")));s.Children.Add(Block(Localization.Present(m.Value),21,null,true));s.Children.Add(Block(Localization.Present(m.Note),12,Color("#475569")));tiles.Children.Add(PanelCard(s));}overview.Children.Add(tiles);
   overview.Children.Add(Block(Localization.Get("PrioritizedSteps"),18,null,true));
   foreach(var f in assessment.Priorities){var s=new StackPanel();s.Children.Add(Block(Localization.Get("SeverityCode"+f.Severity)+" | "+Localization.Present(f.Area),16,SeverityColor(f.Severity),true));s.Children.Add(Block(Localization.Present(f.Evidence)));s.Children.Add(Block(Localization.Format("NextStep",Localization.Present(f.Action)),13));overview.Children.Add(PanelCard(s));}
   Bars(Localization.Get("ProcessorParity"),assessment.ProcessorIds);
   Bars(Localization.Get("CapturedWhea"),assessment.DailyWhea);
   Bars(Localization.Get("BugcheckCodes"),assessment.CrashCodes);
   Bars(Localization.Get("WerCodes"),assessment.WerCodes);
   overview.Children.Add(Block(Localization.Get("CrashCoverage"),18,null,true));
   overview.Children.Add(PanelCard(Block(Localization.Format("CrashCoverageText",assessment.WerRecords,assessment.WerDistinctIds,assessment.WerMissingIds))));
  }
  static string AssessmentText(Assessment x){return Localization.Present(x.Status)+"\n"+Localization.Present(x.Explanation)+"\n\n"+Localization.Get("ReportMetrics")+"\n"+string.Join("\n",x.Metrics.Select(m=>Localization.Present(m.Label)+": "+Localization.Present(m.Value)+" — "+Localization.Present(m.Note)))+"\n\n"+Localization.Get("ReportPriorities")+"\n"+string.Join("\n",x.Priorities.Select(f=>Localization.Get("SeverityCode"+f.Severity)+" | "+Localization.Present(f.Area)+" | "+Localization.Present(f.Evidence)+" | "+Localization.Present(f.Action)))+"\n\n"+Localization.Get("ReportApic")+"\n"+string.Join("\n",x.ProcessorIds.Select(i=>i.Label+": "+i.Count))+"\n\n"+Localization.Get("ReportWheaDays")+"\n"+string.Join("\n",x.DailyWhea.Select(i=>i.Label+": "+i.Count))+"\n\n"+Localization.Get("ReportBugchecks")+"\n"+string.Join("\n",x.CrashCodes.Select(i=>i.Label+": "+i.Count))+"\n\n"+Localization.Get("ReportWerCodes")+"\n"+string.Join("\n",x.WerCodes.Select(i=>i.Label+": "+i.Count));}
  internal static string TextReport(Report r){var summary=string.Join(Environment.NewLine,r.Findings.Select(f=>Localization.Get("SeverityCode"+f.Severity)+" | "+Localization.Present(f.Area)+" | "+Localization.Present(f.Evidence)+" | "+Localization.Present(f.Action)));return Localization.Get("ReportOverall")+"\n"+AssessmentText(r.OverallAssessment??Assessment.Build(r))+"\n\nSysHealth Pro "+r.Version+"\n"+Localization.Get("ReportComputer")+": "+r.Computer+"\n"+Localization.Get("ReportScan")+": "+Localization.PresentTimestamp(r.ScanTime)+"\n"+Localization.Get("ReportLookback")+": "+r.Days+"\n\n"+Localization.Get("ReportLimitations")+"\n"+string.Join("\n",r.Limitations.Select(Localization.Present))+"\n\n"+Localization.Get("ReportFindings")+"\n"+summary+"\n\n"+string.Join("\n\n",r.Sections.Select(s=>Localization.Present(s.Key)+"\n"+RenderRows(s.Value)))+"\n\n"+Localization.Get("RawEventNote");}
  internal static string CsvReport(Report r){return Localization.Get("ColumnSeverity")+","+Localization.Get("ColumnArea")+","+Localization.Get("ColumnEvidence")+","+Localization.Get("ColumnAction")+"\r\n"+string.Join("\r\n",r.Findings.Select(f=>string.Join(",",new[]{Localization.Get("SeverityCode"+f.Severity),Localization.Present(f.Area),Localization.Present(f.Evidence),Localization.Present(f.Action)}.Select(Csv))));}
  internal static string JsonReport(Report r){return Serializer().Serialize(r);}
  static string RenderValue(object v){if(v==null)return Localization.Get("ValueUnknownUnavailable");if(v is Array)return string.Join(", ",((Array)v).Cast<object>().Select(RenderValue));var states=v as IDictionary<string,string>;if(states!=null)return string.Join(Environment.NewLine,states.Select(x=>"  "+Localization.Present(x.Key)+": "+Localization.Present(x.Value)));if(v is CheckResult){var p=(CheckResult)v;return string.Join(Environment.NewLine,typeof(CheckResult).GetProperties().Select(x=>"  "+Localization.Present(x.Name)+": "+Localization.Present(RenderValue(x.GetValue(p)))));}var formattable=v as IFormattable;return formattable==null?Convert.ToString(v,CultureInfo.InvariantCulture):formattable.ToString(null,Localization.UiCulture);}
  static string RenderRows(IEnumerable<Dictionary<string,object>> rows){return string.Join(Environment.NewLine+"----------------------------------------"+Environment.NewLine,rows.Select(r=>string.Join(Environment.NewLine,r.Select(p=>Localization.Present(p.Key)+": "+(p.Key=="Message"?RenderValue(p.Value):p.Key=="Time"||p.Key=="Modified"?Localization.PresentTimestamp(RenderValue(p.Value)):Localization.Present(RenderValue(p.Value)))))));}
  void ShowSection(){if(report==null||sections.SelectedIndex<0){details.Text="";return;}details.Text=RenderRows(report.Sections.Values.ElementAt(sections.SelectedIndex));}
  static string Enc(string s){return WebUtility.HtmlEncode(s??"");}
  internal static string Csv(string s){s=s??"";var t=s.TrimStart();if(t.Length>0&&"=+-@".Contains(t[0]))s="'"+s;return "\""+s.Replace("\"","\"\"")+"\"";}
  void Export(){if(report==null)return;var dlg=new SaveFileDialog{FileName=Localization.Format("ReportFileName",DateTime.Now.ToString("yyyyMMdd-HHmmss",CultureInfo.InvariantCulture)),Filter=Localization.Get("HtmlFilter")+"|"+Localization.Get("JsonFilter")+"|"+Localization.Get("TextFilter")+"|"+Localization.Get("CsvFilter"),AddExtension=true};if(dlg.ShowDialog(this)!=true)return;
   try{string output;string text=TextReport(report);
    if(dlg.FilterIndex==2)output=JsonReport(report);else if(dlg.FilterIndex==3)output=text;else if(dlg.FilterIndex==4)output=CsvReport(report);else output=Advanced.Html(report,text);
    File.WriteAllText(dlg.FileName,output,new UTF8Encoding(dlg.FilterIndex==4));MessageBox.Show(this,Localization.Get("ReportExported"),Localization.Get("ExportComplete"));
   }catch(Exception ex){MessageBox.Show(this,ex.Message,Localization.Get("ExportFailed"));}
  }
 }
}
