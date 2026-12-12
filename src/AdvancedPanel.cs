using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Microsoft.Win32;
namespace SysHealthPro {
 public sealed class AdvancedPanel {
  readonly Func<Report> current;readonly Window owner;readonly TabControl tabs;
  readonly ComboBox baselines=new ComboBox{MinWidth=330,Margin=new Thickness(0,6,0,6)};
  readonly TextBox comparison=Output(), monitor=Output(), debugger=Output(), updates=Output();
#if !STORE_BUILD
  readonly TextBox ai=Output();
#endif
  readonly StackPanel guide=new StackPanel();readonly ComboBox dumps=new ComboBox{MinWidth=300};
  readonly CheckBox saveHistory=new CheckBox{Content="Save summaries automatically on this device (opt-in)"};
#if !STORE_BUILD
  readonly TextBox model=new TextBox{Text="",MinWidth=200};
#endif
  readonly DispatcherTimer timer=new DispatcherTimer{Interval=TimeSpan.FromSeconds(5)};
  readonly Queue<string> samples=new Queue<string>();bool sampling;bool stopped=true;bool changingPreference;int monitorSession;CancellationTokenSource monitorCancellation;
#if !STORE_BUILD
  CancellationTokenSource aiCancellation;
#endif
  List<Snapshot> history=new List<Snapshot>();
  static TextBox Output(){return new TextBox{IsReadOnly=true,TextWrapping=TextWrapping.Wrap,AcceptsReturn=true,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,MinHeight=150,MaxHeight=460,Margin=new Thickness(0,8,0,8)};}
  static TextBlock Text(string text,int size=14){return new TextBlock{Text=text,FontSize=size,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,6,0,6)};}
  Button Button(string title,Action action){var b=new Button{Content=title,Padding=new Thickness(10,6,10,6),Margin=new Thickness(0,4,6,4),HorizontalAlignment=HorizontalAlignment.Left};b.Click+=(s,e)=>{try{action();}catch(Exception ex){MessageBox.Show(owner,ex.Message,"SysHealth Pro");}};return b;}
  Button AsyncButton(string title,Func<Task> action){var b=new Button{Content=title,Padding=new Thickness(10,6,10,6),Margin=new Thickness(0,4,6,4),HorizontalAlignment=HorizontalAlignment.Left};b.Click+=async(s,e)=>{b.IsEnabled=false;try{await action();}catch(Exception ex){MessageBox.Show(owner,ex.Message,"SysHealth Pro");}finally{b.IsEnabled=true;}};return b;}
  void SaveAutoSavePreference(bool enabled){if(changingPreference)return;try{Advanced.SaveAutoSaveHistory(enabled);}catch(Exception ex){changingPreference=true;saveHistory.IsChecked=!enabled;changingPreference=false;MessageBox.Show(owner,"Could not save the history preference: "+ex.Message,"SysHealth Pro");}}
  void StartMonitoring(){if(stopped){stopped=false;monitorSession++;samples.Clear();monitor.Clear();monitorCancellation=new CancellationTokenSource();timer.Start();}}
  void StopMonitoring(){stopped=true;monitorSession++;timer.Stop();if(monitorCancellation!=null){monitorCancellation.Cancel();monitorCancellation.Dispose();monitorCancellation=null;}}
  StackPanel Tab(string name,string title,string description){var p=new StackPanel{Margin=new Thickness(16)};p.Children.Add(Text(title,22));p.Children.Add(Text(description));tabs.Items.Add(new TabItem{Header=name,Content=new ScrollViewer{Content=p,VerticalScrollBarVisibility=ScrollBarVisibility.Auto}});return p;}
  bool Consent(string text){return MessageBox.Show(owner,text,"Confirm",MessageBoxButton.YesNo,MessageBoxImage.Question)==MessageBoxResult.Yes;}
  Report Need(){return current()??throw new InvalidOperationException("Run a diagnostic scan first.");}
  void Open(string url){Process.Start(new ProcessStartInfo(url){UseShellExecute=true});}
  void RefreshHistory(){history=Advanced.Load();baselines.ItemsSource=history.Select(x=>x.Time+" | "+x.Days+" days | "+x.Status).ToList();if(history.Count>0)baselines.SelectedIndex=0;}
  public AdvancedPanel(Window owner,TabControl tabs,Func<Report> current){
   this.owner=owner;this.tabs=tabs;this.current=current;
   saveHistory.IsChecked=Advanced.LoadAutoSaveHistory();saveHistory.Checked+=(s,e)=>SaveAutoSavePreference(true);saveHistory.Unchecked+=(s,e)=>SaveAutoSavePreference(false);
   var h=Tab("History","Scan history and comparison","Only summary data is persisted, up to 50 snapshots. Saving is opt-in; raw evidence stays in memory unless exported.");
   h.Children.Add(saveHistory);h.Children.Add(Button("Save current summary",()=>{Advanced.Save(Advanced.Capture(Need()));RefreshHistory();}));h.Children.Add(Button("Reload saved summaries",RefreshHistory));h.Children.Add(baselines);h.Children.Add(Button("Compare selected baseline with current scan",()=>{if(baselines.SelectedIndex<0)throw new InvalidOperationException("Save or select a baseline first.");comparison.Text=Advanced.Compare(history[baselines.SelectedIndex],Advanced.Capture(Need()));}));h.Children.Add(Button("Delete all saved summaries",()=>{if(Consent("Delete locally saved summary history?")){File.Delete(Advanced.HistoryPath);RefreshHistory();comparison.Clear();}}));h.Children.Add(comparison);
   try{RefreshHistory();}catch(Exception ex){comparison.Text="History unavailable: "+ex.Message;}
   var g=Tab("Troubleshoot","Guided troubleshooting","Follow the evidence-based checklist, one change at a time. Checkmarks are session-only; no commands or repairs run automatically.");g.Children.Add(guide);g.Children.Add(Button("Copy privacy-minimized summary",()=>Clipboard.SetText(Advanced.Share(Need()))));g.Children.Add(Button("Export privacy-minimized summary",()=>{var d=new SaveFileDialog{FileName="SysHealthPro-share",Filter="Text summary (*.txt)|*.txt",AddExtension=true};if(d.ShowDialog(owner)==true)File.WriteAllText(d.FileName,Advanced.Share(Need()));}));
   var m=Tab("Monitor","Live resource monitoring","Samples every five seconds while enabled; CPU load, RAM use and available SSD temperature counters. No background monitoring after window closes.");m.Children.Add(Button("Start monitoring",StartMonitoring));m.Children.Add(Button("Stop monitoring",StopMonitoring));m.Children.Add(monitor);timer.Tick+=async(s,e)=>{if(sampling||stopped)return;sampling=true;int generation=monitorSession;var token=monitorCancellation==null?CancellationToken.None:monitorCancellation.Token;try{var value=await Task.Run(()=>Advanced.Sample(token),token);if(!stopped&&generation==monitorSession){samples.Enqueue(value);while(samples.Count>20)samples.Dequeue();monitor.Text=string.Join("\n",samples.Reverse());}}catch(OperationCanceledException){}catch(Exception ex){if(!stopped)monitor.Text=ex.Message;}finally{sampling=false;}};
   var dtab=Tab("WinDbg (experimental)","EXPERIMENTAL — optional WinDbg workflow","WinDbg is not bundled. If it is unavailable, the rest of the app remains usable; dump analysis is not attempted. If installed, select a captured dump, copy its path, open it in WinDbg, run !analyze -v, then import saved debugger text. Dumps are not uploaded or automatically executed.");
   dtab.Children.Add(dumps);dtab.Children.Add(Button("Copy selected dump path",()=>{if(dumps.SelectedItem==null)throw new InvalidOperationException("No dump selected.");Clipboard.SetText(dumps.SelectedItem.ToString());}));dtab.Children.Add(Button("Open Microsoft WinDbg instructions",()=>Open("https://learn.microsoft.com/en-us/windows-hardware/drivers/debugger/analyzing-a-kernel-mode-dump-file-with-windbg")));dtab.Children.Add(Button("Copy debugger commands",()=>Clipboard.SetText(".symfix\n.reload\n!analyze -v")));dtab.Children.Add(Button("Import WinDbg text output",()=>{var d=new OpenFileDialog{Filter="Text files (*.txt;*.log)|*.txt;*.log"};if(d.ShowDialog(owner)==true){if(new FileInfo(d.FileName).Length>2*1024*1024)throw new IOException("Text exceeds 2 MB limit.");debugger.Text=Advanced.ParseDebugger(File.ReadAllText(d.FileName));}}));dtab.Children.Add(debugger);
   var u=Tab("Updates","Windows and manufacturer updates","Optional Windows Update catalog search contacts the configured update service. OEM BIOS, driver and SSD release versions require manual vendor verification. Nothing is installed.");
   u.Children.Add(AsyncButton("Check applicable Windows updates online",async()=>{if(!Consent("Contact the configured Windows Update service to search for applicable updates?"))return;updates.Text="Searching Windows Update…";try{updates.Text=await Task.Run(()=>Advanced.ReadUpdates());}catch(Exception ex){updates.Text="Update search unavailable: "+ex.Message;}}));
   foreach(var vendor in new[]{new[]{"ASUS support","https://www.asus.com/support/"},new[]{"Intel drivers","https://www.intel.com/content/www/us/en/download-center/home.html"},new[]{"NVIDIA drivers","https://www.nvidia.com/en-us/drivers/"},new[]{"Western Digital support","https://support-en.wd.com/"}}){var item=vendor;u.Children.Add(Button(item[0],()=>Open(item[1])));}u.Children.Add(updates);
#if !STORE_BUILD
   var l=Tab("Ollama (experimental)","EXPERIMENTAL — optional local AI assistant","Requires an already-installed Ollama service and local model. If either is unavailable, the app reports that clearly and continues without AI; no installer or model download is run. Only the privacy-minimized summary is sent to 127.0.0.1:11434 after confirmation. Model output is unverified advice, not a diagnosis; no actions are executed. Ollama must be configured to use a local model.");
   l.Children.Add(Text("Installed local model name"));l.Children.Add(model);l.Children.Add(Button("Preview exact data sent",()=>ai.Text=Advanced.Share(Need())));var cancelAI=Button("Cancel local AI request",()=>aiCancellation?.Cancel());cancelAI.IsEnabled=false;l.Children.Add(AsyncButton("Generate local interpretation",async()=>{var summary=Advanced.Share(Need());if(!Consent("Send this privacy-minimized summary to your local Ollama service? Confirm the selected model runs locally, not in the cloud."))return;var request=new CancellationTokenSource();aiCancellation=request;cancelAI.IsEnabled=true;ai.Text="Generating…";try{ai.Text="Unverified model output — cross-check with evidence.\n\n"+await Advanced.LocalAI(model.Text.Trim(),summary,request.Token);}catch(OperationCanceledException){ai.Text=request.IsCancellationRequested?"Local AI request canceled.":"Local AI request timed out.";}catch(Exception ex){ai.Text=Advanced.LocalAIError(ex);}finally{cancelAI.IsEnabled=false;if(ReferenceEquals(aiCancellation,request)){aiCancellation=null;request.Dispose();}}}));l.Children.Add(cancelAI);l.Children.Add(ai);
#endif
   owner.Closed+=(s,e)=>{StopMonitoring();
#if !STORE_BUILD
    aiCancellation?.Cancel();
#endif
   };
  }
  public void OnNewScan(Report r){if(saveHistory.IsChecked==true){try{Advanced.Save(Advanced.Capture(r));RefreshHistory();}catch(Exception ex){comparison.Text="Could not save history: "+ex.Message;}}}
  internal string HistoryStatusText {get{return comparison.Text;}}
  internal bool AutoSaveEnabled {get{return saveHistory.IsChecked==true;}}
  internal void SetAutoSaveEnabled(bool enabled){saveHistory.IsChecked=enabled;}
  internal bool MonitorIsActive {get{return !stopped&&timer.IsEnabled;}}
  internal bool MonitorCancellationRequested {get{return monitorCancellation==null||monitorCancellation.IsCancellationRequested;}}
  internal void TestStartMonitoring(){StartMonitoring();}
  internal void TestStopMonitoring(){StopMonitoring();}
  public void Display(Report r){guide.Children.Clear();guide.Children.Add(new CheckBox{Content="Back up important files before repairs or firmware changes",Margin=new Thickness(0,4,0,4)});foreach(var f in (r.OverallAssessment??Assessment.Build(r)).Priorities.Where(x=>x.Severity=="High"||x.Severity=="Warning"))guide.Children.Add(new CheckBox{Content=Text(f.Area+" — "+f.Action),Margin=new Thickness(0,4,0,4)});guide.Children.Add(new CheckBox{Content="Run another scan with comparable lookback and review changes",Margin=new Thickness(0,4,0,4)});List<Dictionary<string,object>> rows;dumps.ItemsSource=r.Sections.TryGetValue("Crash dump inventory",out rows)?rows.Where(x=>x.ContainsKey("Path")).Select(x=>Convert.ToString(x["Path"])).ToList():new List<string>();if(dumps.Items.Count>0)dumps.SelectedIndex=0;debugger.Clear();
#if !STORE_BUILD
   ai.Clear();
#endif
  }
 }
}
