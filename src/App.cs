using System;
using System.Collections.Generic;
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
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;

namespace SysHealthPro {
 public static class App {
  [STAThread] public static int Main(string[] args) {
   if(args.Length>0 && args[0]=="--integration-test") return IntegrationTests.Run(args);
   if(args.Length>0 && args[0]=="--self-test") {
    try {
     if(args.Length<2) return 2;
     var p=Engine.ParseCheck(File.ReadAllText(args[1]));
     if(p.Volume!="C:"||p.Status!="Corrections reported"||!p.BitmapCorrected||!p.NoFurtherAction||p.FileRecords!=100000||p.BadFileRecords!=0||p.OrphansRecovered!=0||p.BadSectorKB!=0||p.UnusedSecurityDescriptors!=42||p.SurfaceStagesReported||p.TotalKB!=100000000||p.AvailableKB!=50000000)throw new Exception("Synthetic fixture mismatch");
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
   return new Application().Run(new MainWindow());
  }
 }
 public sealed class MainWindow:Window {
#if STORE_BUILD
  const string AppVersion = "3.1.2";
#else
  const string AppVersion = "3.1.0-beta";
#endif
#if STORE_BUILD
  const string Edition = "COMMUNITY / STANDARD USER";
  internal const int ExpectedTabCount = 9;
  const string DeploymentNote = "This edition does not request administrator elevation. Protected diagnostic providers may be unavailable.";
#else
  const string Edition = "PROFESSIONAL / ADMINISTRATOR";
  internal const int ExpectedTabCount = 10;
  const string DeploymentNote = "This is an unsigned development preview. Trusted signing and Smart App Control validation are pending.";
#endif
  readonly ComboBox days=new ComboBox{Width=85,ItemsSource=new[]{7,30,90},SelectedIndex=1,Margin=new Thickness(6,0,10,0)};
  readonly Button scan=new Button{Content="Run full diagnostics"}, cancel=new Button{Content="Cancel",IsEnabled=false}, export=new Button{Content="Export report",IsEnabled=false};
  readonly TextBlock status=new TextBlock{Text="Ready — no scan performed",Foreground=Brushes.White,VerticalAlignment=VerticalAlignment.Center};
  readonly ProgressBar progress=new ProgressBar{Height=4,IsIndeterminate=false};
  readonly TabControl tabs=new TabControl(); readonly DataGrid findings=new DataGrid{AutoGenerateColumns=false,IsReadOnly=true,CanUserAddRows=false,HeadersVisibility=DataGridHeadersVisibility.Column};
  readonly ListBox sections=new ListBox{MinWidth=215}; readonly TextBox details=new TextBox{IsReadOnly=true,AcceptsReturn=true,TextWrapping=TextWrapping.Wrap,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Auto,FontFamily=new FontFamily("Consolas"),FontSize=13};
  readonly ComboBox history=new ComboBox{Width=205,Margin=new Thickness(8,0,4,0),IsEnabled=false}; readonly List<Report> reports=new List<Report>();
  readonly StackPanel overview=new StackPanel{Margin=new Thickness(14)};
  DockPanel layoutRoot; WrapPanel actionBar; TextBlock layoutFooter;
  Report report; CancellationTokenSource cts; AdvancedPanel advanced;
  static Brush Color(string s){return (Brush)new BrushConverter().ConvertFromString(s);}
  static JavaScriptSerializer Serializer(){return new JavaScriptSerializer{MaxJsonLength=int.MaxValue,RecursionLimit=100};}
  static ImageSource LoadWindowIcon(){var uri=new Uri("pack://application:,,,/Assets/SysHealthPro.ico",UriKind.Absolute);var decoder=new IconBitmapDecoder(uri,BitmapCreateOptions.PreservePixelFormat,BitmapCacheOption.OnLoad);var frame=decoder.Frames.OrderByDescending(x=>x.PixelWidth).FirstOrDefault();if(frame==null)throw new InvalidOperationException("The embedded SysHealth Pro window icon is unavailable.");frame.Freeze();return frame;}
  public MainWindow(){
   Title="SysHealth Pro "+AppVersion+" | "+Edition;Icon=LoadWindowIcon();Width=1150;Height=760;MinWidth=800;MinHeight=540;WindowStartupLocation=WindowStartupLocation.CenterScreen;Background=Color("#F3F6FA");
   var root=new DockPanel();layoutRoot=root;Content=root;
   var header=new StackPanel{Background=Color("#14253A"),Margin=new Thickness(0)};DockPanel.SetDock(header,Dock.Top);root.Children.Add(header);
   header.Children.Add(new TextBlock{Text="SYSHEALTH PRO  /  "+Edition,FontSize=23,FontWeight=FontWeights.Bold,Foreground=Brushes.White,Margin=new Thickness(18,16,18,3)});
   header.Children.Add(new TextBlock{Text="Read-only Windows diagnostics  •  No repair operations  •  Local report exports",Foreground=Color("#C3D4E7"),Margin=new Thickness(18,0,18,12)});
   var bar=new WrapPanel{Margin=new Thickness(14,0,14,14),VerticalAlignment=VerticalAlignment.Center};actionBar=bar;header.Children.Add(bar);
   bar.Children.Add(new TextBlock{Text="Lookback (days)",Foreground=Brushes.White,VerticalAlignment=VerticalAlignment.Center});bar.Children.Add(days);
   foreach(var b in new[]{scan,cancel,export}){b.Padding=new Thickness(12,7,12,7);b.Margin=new Thickness(3,0,3,0);bar.Children.Add(b);}bar.Children.Add(history);bar.Children.Add(status);header.Children.Add(progress);
   var footer=new TextBlock{Text="Historical errors are not a root-cause diagnosis. Review reports for sensitive data before sharing.",Margin=new Thickness(14,8,14,8),Foreground=Color("#42556B"),TextWrapping=TextWrapping.Wrap};layoutFooter=footer;DockPanel.SetDock(footer,Dock.Bottom);root.Children.Add(footer);
   tabs.Margin=new Thickness(12);root.Children.Add(tabs);
   overview.Children.Add(new TextBlock{Text="Run full diagnostics to see the overall assessment.",FontSize=18,Margin=new Thickness(8)});
   tabs.Items.Add(new TabItem{Header="Overview",Content=new ScrollViewer{Content=overview,VerticalScrollBarVisibility=ScrollBarVisibility.Auto}});
   foreach(var col in new[]{"Severity","Area","Evidence","Action"}){var style=new Style(typeof(TextBlock));style.Setters.Add(new Setter(TextBlock.TextWrappingProperty,TextWrapping.Wrap));style.Setters.Add(new Setter(FrameworkElement.MarginProperty,new Thickness(5)));findings.Columns.Add(new DataGridTextColumn{Header=col,Binding=new Binding(col),Width=col=="Severity"?new DataGridLength(85):col=="Area"?new DataGridLength(145):new DataGridLength(1,DataGridLengthUnitType.Star),ElementStyle=style});}
   tabs.Items.Add(new TabItem{Header="Findings",Content=findings});var grid=new Grid();grid.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(265)});grid.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)});grid.Children.Add(sections);Grid.SetColumn(details,1);grid.Children.Add(details);tabs.Items.Add(new TabItem{Header="Evidence and modules",Content=grid});
   advanced=new AdvancedPanel(this,tabs,()=>report);
   var about=new TextBlock{Margin=new Thickness(20),TextWrapping=TextWrapping.Wrap,Text="The application uses direct WMI and Windows Event Log APIs. It does not run PowerShell, CMD or repair commands.\n\nA healthy storage status, zero bad sectors or no captured events cannot prove data integrity. CHKDSK parsing expects English output; missing fields remain unknown. No crash dump debugging or stress test is performed.\n\n"+" "+DeploymentNote};tabs.Items.Add(new TabItem{Header="Safety and limitations",Content=about});
   scan.Click+=async(s,e)=>await Scan();cancel.Click+=(s,e)=>cts?.Cancel();export.Click+=(s,e)=>Export();sections.SelectionChanged+=(s,e)=>ShowSection();history.SelectionChanged+=(s,e)=>{if(history.SelectedIndex>=0&&history.SelectedIndex<reports.Count)Display(reports[history.SelectedIndex]);};
   Closing+=(s,e)=>{if(cts!=null){e.Cancel=true;cts.Cancel();status.Text="Cancel requested; waiting for provider…";}};
  }
  async Task Scan(){if(cts!=null)return;cts=new CancellationTokenSource();scan.IsEnabled=false;cancel.IsEnabled=true;export.IsEnabled=false;history.IsEnabled=false;progress.IsIndeterminate=true;status.Text="Scanning: preparing read-only providers…";int d=(int)days.SelectedItem;
   try{var p=new Progress<string>(s=>status.Text="Scanning: "+s);var result=await Task.Run(()=>Engine.Scan(d,p,cts.Token));reports.Add(result);advanced.OnNewScan(result);history.Items.Add(DateTimeOffset.Now.ToString("g")+" / "+d+" days");history.SelectedIndex=reports.Count-1;Display(result,true);tabs.SelectedIndex=0;}
   catch(OperationCanceledException){status.Text="Scan cancelled; previous report retained";}catch(Exception ex){status.Text="Scan failed";MessageBox.Show(this,ex.Message,"Diagnostic error");}
   finally{cts.Dispose();cts=null;scan.IsEnabled=true;cancel.IsEnabled=false;export.IsEnabled=report!=null;history.IsEnabled=reports.Count>0;progress.IsIndeterminate=false;}
  }
  internal void TestDisplay(Report r,bool scanCompleted=false){Display(r,scanCompleted);if(tabs.Items.Count!=ExpectedTabCount||overview.Children.Count<5||findings.ItemsSource==null||sections.ItemsSource==null)throw new InvalidOperationException("Dashboard binding failed.");}
  internal string[] TestTabHeaders(){return tabs.Items.OfType<TabItem>().Select(x=>Convert.ToString(x.Header)).ToArray();}
  internal string TestSafetyText(){var safety=tabs.Items.OfType<TabItem>().FirstOrDefault(x=>Convert.ToString(x.Header)=="Safety and limitations");return (safety?.Content as TextBlock)?.Text??string.Empty;}
  internal string TestReportStatus {get{return status.Text;}}
  internal string TestLayoutAtScale(double scale){int percent=(int)Math.Round(scale*100);if(!new[]{100,125,150,200}.Contains(percent))throw new ArgumentOutOfRangeException("scale");const double deviceWidth=1600,deviceHeight=1080;Width=deviceWidth/scale;Height=deviceHeight/scale;UpdateLayout();layoutRoot.UpdateLayout();if(Math.Abs(Width-deviceWidth/scale)>1||Math.Abs(Height-deviceHeight/scale)>1)return "SKIP-SCALE: desktop work area clamped the simulated "+percent+"% viewport (requested "+(deviceWidth/scale).ToString("F0")+"x"+(deviceHeight/scale).ToString("F0")+" DIPs; actual "+Width.ToString("F0")+"x"+Height.ToString("F0")+").";if(tabs.Items.Count!=ExpectedTabCount)throw new InvalidOperationException("Unexpected edition tab count in layout test.");var client=new Rect(new Point(0,0),layoutRoot.RenderSize);if(client.Width<600||client.Height<300||!actionBar.IsVisible||actionBar.ActualWidth<500||layoutFooter.ActualWidth<500)throw new InvalidOperationException("Main window regions collapsed at simulated "+percent+"% scale.");foreach(var control in new FrameworkElement[]{scan,cancel,export,history,status}){var bounds=control.TransformToAncestor(actionBar).TransformBounds(new Rect(new Point(0,0),control.RenderSize));if(bounds.Left<-.5||bounds.Top<-.5||bounds.Right>actionBar.ActualWidth+.5||bounds.Bottom>actionBar.ActualHeight+.5)throw new InvalidOperationException("A primary action is outside the toolbar at simulated "+percent+"% scale.");}for(int index=0;index<tabs.Items.Count;index++){tabs.SelectedIndex=index;UpdateLayout();layoutRoot.UpdateLayout();var tabBounds=tabs.TransformToAncestor(layoutRoot).TransformBounds(new Rect(new Point(0,0),tabs.RenderSize));var content=(tabs.SelectedItem as TabItem)?.Content as FrameworkElement;if(content==null||!content.IsVisible||content.ActualWidth<300||content.ActualHeight<160||tabBounds.Left<-.5||tabBounds.Top<-.5||tabBounds.Right>client.Right+.5||tabBounds.Bottom>client.Bottom+.5)throw new InvalidOperationException("Tab "+index+" is clipped or collapsed at simulated "+percent+"% scale.");}return "SIMULATED WPF layout "+percent+"%: fixed 1600x1080 device-pixel viewport mapped to "+Width.ToString("F0")+"x"+Height.ToString("F0")+" DIPs; all edition tabs and primary actions remained within the client area. No desktop DPI setting changed; this does not measure actual OS DPI rendering.";}
  internal string TestHistoryStatus(){return advanced.HistoryStatusText;}
  internal bool TestAutoSaveEnabled(){return advanced.AutoSaveEnabled;}
  internal void TestSetAutoSave(bool enabled){advanced.SetAutoSaveEnabled(enabled);}
  internal void TestStartMonitoring(){advanced.TestStartMonitoring();}
  internal void TestStopMonitoring(){advanced.TestStopMonitoring();}
  internal bool TestMonitorActive(){return advanced.MonitorIsActive;}
  internal bool TestMonitorCancellationRequested(){return advanced.MonitorCancellationRequested;}
  internal void TestAutoSaveReport(Report r){advanced.OnNewScan(r);}
  void Display(Report r,bool scanCompleted=false){report=r;advanced?.Display(r);ShowOverview(r.OverallAssessment??Assessment.Build(r));findings.ItemsSource=r.Findings.OrderBy(f=>f.Severity=="High"?0:f.Severity=="Warning"?1:f.Severity=="Unknown"?2:3).ToList();sections.ItemsSource=r.Sections.Keys.ToList();sections.SelectedIndex=0;status.Text=string.Format("{0} — {1} — High {2}  |  Warning {3}  |  Unknown {4}",scanCompleted?"Scan complete":"Report loaded",r.IsElevated?"Elevated":"Standard user",r.Findings.Count(f=>f.Severity=="High"),r.Findings.Count(f=>f.Severity=="Warning"),r.Findings.Count(f=>f.Severity=="Unknown"));}
  static TextBlock Block(string text,double size=14,Brush brush=null,bool bold=false){return new TextBlock{Text=text,FontSize=size,Foreground=brush??Color("#14253A"),FontWeight=bold?FontWeights.Bold:FontWeights.Normal,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,3,0,3)};}
  static Border PanelCard(UIElement child){return new Border{Background=Brushes.White,BorderBrush=Color("#D6E0EB"),BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(7),Padding=new Thickness(12),Margin=new Thickness(4),Child=child};}
  static Brush SeverityColor(string severity){return Color(severity=="High"?"#B91C1C":severity=="Warning"?"#92400E":severity=="Unknown"?"#475569":"#166534");}
  void Bars(string title,List<CountRow> rows){overview.Children.Add(Block(title,18,null,true));if(rows.Count==0){overview.Children.Add(Block("No matching records captured; not proof of absence."));return;}int max=rows.Max(x=>x.Count);foreach(var x in rows){var s=new StackPanel();s.Children.Add(Block(x.Label+" — "+x.Count,14,null,true));s.Children.Add(new ProgressBar{Minimum=0,Maximum=Math.Max(1,max),Value=x.Count,Height=9,Foreground=Color("#2563EB"),Margin=new Thickness(0,4,0,6)});overview.Children.Add(PanelCard(s));}}
  void ShowOverview(Assessment assessment){
   overview.Children.Clear();
   var heading=new StackPanel();heading.Children.Add(Block("OVERALL SYSTEM ASSESSMENT",12,Color("#475569"),true));heading.Children.Add(Block(assessment.Status,24,SeverityColor(assessment.Priorities.Any(x=>x.Severity=="High")?"High":assessment.Priorities.Any(x=>x.Severity=="Warning")?"Warning":"Unknown"),true));heading.Children.Add(Block(assessment.Explanation));overview.Children.Add(PanelCard(heading));
   var tiles=new System.Windows.Controls.Primitives.UniformGrid{Columns=2};foreach(var m in assessment.Metrics){var s=new StackPanel();s.Children.Add(Block(m.Label,13,Color("#475569")));s.Children.Add(Block(m.Value,21,null,true));s.Children.Add(Block(m.Note,12,Color("#475569")));tiles.Children.Add(PanelCard(s));}overview.Children.Add(tiles);
   overview.Children.Add(Block("Prioritized findings and recommended next steps",18,null,true));
   foreach(var f in assessment.Priorities){var s=new StackPanel();s.Children.Add(Block(f.Severity.ToUpperInvariant()+" | "+f.Area,16,SeverityColor(f.Severity),true));s.Children.Add(Block(f.Evidence));s.Children.Add(Block("Next step: "+f.Action,13));overview.Children.Add(PanelCard(s));}
   Bars("Processor internal parity errors by APIC ID",assessment.ProcessorIds);
   Bars("Captured WHEA records by day",assessment.DailyWhea);
   Bars("Bugcheck codes (captured system records)",assessment.CrashCodes);
   Bars("WER codes (raw reporting records)",assessment.WerCodes);
   overview.Children.Add(Block("Crash reporting coverage",18,null,true));
   overview.Children.Add(PanelCard(Block(assessment.WerRecords+" captured WER records; "+assessment.WerDistinctIds+" distinct usable Report IDs; "+assessment.WerMissingIds+" records without usable IDs. Distinct IDs are not a guaranteed count of independent incidents.")));
  }
  static string AssessmentText(Assessment x){return x.Status+"\n"+x.Explanation+"\n\nMETRICS\n"+string.Join("\n",x.Metrics.Select(m=>m.Label+": "+m.Value+" — "+m.Note))+"\n\nPRIORITIES\n"+string.Join("\n",x.Priorities.Select(f=>f.Severity+" | "+f.Area+" | "+f.Evidence+" | "+f.Action))+"\n\nAPIC IDS\n"+string.Join("\n",x.ProcessorIds.Select(i=>i.Label+": "+i.Count))+"\n\nWHEA BY DAY\n"+string.Join("\n",x.DailyWhea.Select(i=>i.Label+": "+i.Count))+"\n\nBUGCHECK CODES\n"+string.Join("\n",x.CrashCodes.Select(i=>i.Label+": "+i.Count))+"\n\nWER CODES (RAW)\n"+string.Join("\n",x.WerCodes.Select(i=>i.Label+": "+i.Count));}
  static string RenderValue(object v){if(v==null)return "Unknown / unavailable";if(v is Array)return string.Join(", ",((Array)v).Cast<object>());if(v is CheckResult){var p=(CheckResult)v;return string.Join(Environment.NewLine,typeof(CheckResult).GetProperties().Select(x=>"  "+x.Name+": "+RenderValue(x.GetValue(p))));}return Convert.ToString(v,System.Globalization.CultureInfo.InvariantCulture);}
  static string RenderRows(IEnumerable<Dictionary<string,object>> rows){return string.Join(Environment.NewLine+"----------------------------------------"+Environment.NewLine,rows.Select(r=>string.Join(Environment.NewLine,r.Select(p=>p.Key+": "+RenderValue(p.Value)))));}
  void ShowSection(){if(report==null||sections.SelectedItem==null){details.Text="";return;}details.Text=RenderRows(report.Sections[(string)sections.SelectedItem]);}
  static string Enc(string s){return WebUtility.HtmlEncode(s??"");}
  internal static string Csv(string s){s=s??"";var t=s.TrimStart();if(t.Length>0&&"=+-@".Contains(t[0]))s="'"+s;return "\""+s.Replace("\"","\"\"")+"\"";}
  void Export(){if(report==null)return;var dlg=new SaveFileDialog{FileName="SysHealthPro-"+DateTime.Now.ToString("yyyyMMdd-HHmmss"),Filter="HTML report (*.html)|*.html|JSON report (*.json)|*.json|Text report (*.txt)|*.txt|Findings CSV (*.csv)|*.csv",AddExtension=true};if(dlg.ShowDialog(this)!=true)return;
   try{string output;var summary=string.Join(Environment.NewLine,report.Findings.Select(f=>f.Severity+" | "+f.Area+" | "+f.Evidence+" | "+f.Action));string text="OVERALL ASSESSMENT\n"+AssessmentText(report.OverallAssessment??Assessment.Build(report))+"\n\nSysHealth Pro "+report.Version+"\nComputer: "+report.Computer+"\nScan: "+report.ScanTime+"\nLookback: "+report.Days+" days\n\nLIMITATIONS\n"+string.Join("\n",report.Limitations)+"\n\nFINDINGS\n"+summary+"\n\n"+string.Join("\n\n",report.Sections.Select(s=>s.Key+"\n"+RenderRows(s.Value)));
    if(dlg.FilterIndex==2)output=Serializer().Serialize(report);else if(dlg.FilterIndex==3)output=text;else if(dlg.FilterIndex==4)output="Severity,Area,Evidence,Action\r\n"+string.Join("\r\n",report.Findings.Select(f=>string.Join(",",new[]{f.Severity,f.Area,f.Evidence,f.Action}.Select(Csv))));else output=Advanced.Html(report,text);
    File.WriteAllText(dlg.FileName,output,new UTF8Encoding(dlg.FilterIndex==4));MessageBox.Show(this,"Report exported. Review sensitive details before sharing.","Export complete");
   }catch(Exception ex){MessageBox.Show(this,ex.Message,"Export failed");}
  }
 }
}
