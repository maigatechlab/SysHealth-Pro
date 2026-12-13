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
  readonly CheckBox saveHistory=new CheckBox();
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
  Button Button(string title,Action action){var b=new Button{Content=title,Padding=new Thickness(10,6,10,6),Margin=new Thickness(0,4,6,4),HorizontalAlignment=HorizontalAlignment.Left};b.Click+=(s,e)=>{try{action();}catch(Exception ex){MessageBox.Show(owner,ex.Message,Localization.Get("DialogSysHealth"));}};return b;}
  Button AsyncButton(string title,Func<Task> action){var b=new Button{Content=title,Padding=new Thickness(10,6,10,6),Margin=new Thickness(0,4,6,4),HorizontalAlignment=HorizontalAlignment.Left};b.Click+=async(s,e)=>{b.IsEnabled=false;try{await action();}catch(Exception ex){MessageBox.Show(owner,ex.Message,Localization.Get("DialogSysHealth"));}finally{b.IsEnabled=true;}};return b;}
  void SaveAutoSavePreference(bool enabled){if(changingPreference)return;try{Advanced.SaveAutoSaveHistory(enabled);}catch(Exception ex){changingPreference=true;saveHistory.IsChecked=!enabled;changingPreference=false;MessageBox.Show(owner,Localization.Format("PreferenceHistorySaveError",ex.Message),Localization.Get("DialogSysHealth"));}}
  void StartMonitoring(){if(stopped){stopped=false;monitorSession++;samples.Clear();monitor.Clear();monitorCancellation=new CancellationTokenSource();timer.Start();}}
  void StopMonitoring(){stopped=true;monitorSession++;timer.Stop();if(monitorCancellation!=null){monitorCancellation.Cancel();monitorCancellation.Dispose();monitorCancellation=null;}}
  StackPanel Tab(string name,string title,string description){var p=new StackPanel{Margin=new Thickness(16)};p.Children.Add(Text(title,22));p.Children.Add(Text(description));tabs.Items.Add(new TabItem{Header=name,Content=new ScrollViewer{Content=p,VerticalScrollBarVisibility=ScrollBarVisibility.Auto}});return p;}
  bool Consent(string text){return MessageBox.Show(owner,text,Localization.Get("ConfirmTitle"),MessageBoxButton.YesNo,MessageBoxImage.Question)==MessageBoxResult.Yes;}
  Report Need(){return current()??throw new InvalidOperationException(Localization.Get("RunScanFirst"));}
  void Open(string url){Process.Start(new ProcessStartInfo(url){UseShellExecute=true});}
  void RefreshHistory(){history=Advanced.Load();baselines.ItemsSource=history.Select(x=>Localization.Format("HistoryEntry",Localization.PresentTimestamp(x.Time),x.Days,Localization.Present(x.Status))).ToList();if(history.Count>0)baselines.SelectedIndex=0;}
  public AdvancedPanel(Window owner,TabControl tabs,Func<Report> current){
   this.owner=owner;this.tabs=tabs;this.current=current;
   saveHistory.Content=Localization.Get("HistoryAutoSave");saveHistory.IsChecked=Advanced.LoadAutoSaveHistory();saveHistory.Checked+=(s,e)=>SaveAutoSavePreference(true);saveHistory.Unchecked+=(s,e)=>SaveAutoSavePreference(false);
   var h=Tab(Localization.Get("TabHistory"),Localization.Get("HistoryPanelTitle"),Localization.Get("HistoryDescription"));
   h.Children.Add(saveHistory);h.Children.Add(Button(Localization.Get("SaveSummary"),()=>{Advanced.Save(Advanced.Capture(Need()));RefreshHistory();}));h.Children.Add(Button(Localization.Get("ReloadSummaries"),RefreshHistory));h.Children.Add(baselines);h.Children.Add(Button(Localization.Get("CompareBaseline"),()=>{if(baselines.SelectedIndex<0)throw new InvalidOperationException(Localization.Get("SaveBaselineFirst"));comparison.Text=Advanced.Compare(history[baselines.SelectedIndex],Advanced.Capture(Need()));}));h.Children.Add(Button(Localization.Get("DeleteSummaries"),()=>{if(Consent(Localization.Get("ConfirmDeleteHistory"))){File.Delete(Advanced.HistoryPath);RefreshHistory();comparison.Clear();}}));h.Children.Add(comparison);
   try{RefreshHistory();}catch(Exception ex){comparison.Text=Localization.Format("HistoryUnavailable",ex.Message);}
   var g=Tab(Localization.Get("TabTroubleshoot"),Localization.Get("TroubleshootTitle"),Localization.Get("TroubleshootDescription"));g.Children.Add(guide);g.Children.Add(Button(Localization.Get("CopyPrivateSummary"),()=>Clipboard.SetText(Advanced.Share(Need()))));g.Children.Add(Button(Localization.Get("ExportPrivateSummary"),()=>{var d=new SaveFileDialog{FileName=Localization.Get("ShareFileName"),Filter=Localization.Get("TextFilter"),AddExtension=true};if(d.ShowDialog(owner)==true)File.WriteAllText(d.FileName,Advanced.Share(Need()));}));
   var m=Tab(Localization.Get("TabMonitor"),Localization.Get("MonitorPanelTitle"),Localization.Get("MonitorDescription"));m.Children.Add(Button(Localization.Get("StartMonitoring"),StartMonitoring));m.Children.Add(Button(Localization.Get("StopMonitoring"),StopMonitoring));m.Children.Add(monitor);timer.Tick+=async(s,e)=>{if(sampling||stopped)return;sampling=true;int generation=monitorSession;var token=monitorCancellation==null?CancellationToken.None:monitorCancellation.Token;try{var value=await Task.Run(()=>Advanced.Sample(token),token);if(!stopped&&generation==monitorSession){samples.Enqueue(value);while(samples.Count>20)samples.Dequeue();monitor.Text=string.Join("\n",samples.Reverse());}}catch(OperationCanceledException){}catch(Exception ex){if(!stopped)monitor.Text=ex.Message;}finally{sampling=false;}};
   var dtab=Tab(Localization.Get("TabWinDbg"),Localization.Get("WinDbgTitle"),Localization.Get("WinDbgDescription"));
   dtab.Children.Add(dumps);dtab.Children.Add(Button(Localization.Get("CopyDumpPath"),()=>{if(dumps.SelectedItem==null)throw new InvalidOperationException(Localization.Get("NoDumpSelected"));Clipboard.SetText(dumps.SelectedItem.ToString());}));dtab.Children.Add(Button(Localization.Get("OpenWinDbgInstructions"),()=>Open("https://learn.microsoft.com/en-us/windows-hardware/drivers/debugger/analyzing-a-kernel-mode-dump-file-with-windbg")));dtab.Children.Add(Button(Localization.Get("CopyDebuggerCommands"),()=>Clipboard.SetText(".symfix\n.reload\n!analyze -v")));dtab.Children.Add(Button(Localization.Get("ImportDebuggerOutput"),()=>{var d=new OpenFileDialog{Filter=Localization.Get("TextFilesFilter")};if(d.ShowDialog(owner)==true){if(new FileInfo(d.FileName).Length>2*1024*1024)throw new IOException(Localization.Get("TextLimit"));debugger.Text=Advanced.ParseDebugger(File.ReadAllText(d.FileName));}}));dtab.Children.Add(debugger);
   var u=Tab(Localization.Get("TabUpdates"),Localization.Get("UpdatesTitle"),Localization.Get("UpdatesDescription"));
   u.Children.Add(AsyncButton(Localization.Get("CheckUpdates"),async()=>{if(!Consent(Localization.Get("ConfirmUpdateSearch")))return;updates.Text=Localization.Get("SearchingUpdates");try{updates.Text=await Task.Run(()=>Advanced.ReadUpdates());}catch(Exception ex){updates.Text=Localization.Format("UpdateSearchUnavailable",ex.Message);}}));
   foreach(var vendor in new[]{new[]{Localization.Get("VendorAsusSupport"),"https://www.asus.com/support/"},new[]{Localization.Get("VendorIntelDrivers"),"https://www.intel.com/content/www/us/en/download-center/home.html"},new[]{Localization.Get("VendorNvidiaDrivers"),"https://www.nvidia.com/en-us/drivers/"},new[]{Localization.Get("VendorWdSupport"),"https://support-en.wd.com/"}}){var item=vendor;u.Children.Add(Button(item[0],()=>Open(item[1])));}u.Children.Add(updates);
#if !STORE_BUILD
   var l=Tab(Localization.Get("TabAI"),Localization.Get("AiTitle"),Localization.Get("AiDescription"));
   l.Children.Add(Text(Localization.Get("InstalledModel")));l.Children.Add(model);l.Children.Add(Button(Localization.Get("PreviewExactData"),()=>ai.Text=Advanced.Share(Need())));var cancelAI=Button(Localization.Get("CancelAI"),()=>aiCancellation?.Cancel());cancelAI.IsEnabled=false;l.Children.Add(AsyncButton(Localization.Get("GenerateAI"),async()=>{var summary=Advanced.Share(Need());if(!Consent(Localization.Get("ConfirmAI")))return;var request=new CancellationTokenSource();aiCancellation=request;cancelAI.IsEnabled=true;ai.Text=Localization.Get("GeneratingAI");try{ai.Text=Localization.Get("UnverifiedAI")+"\n\n"+await Advanced.LocalAI(model.Text.Trim(),summary,request.Token);}catch(OperationCanceledException){ai.Text=request.IsCancellationRequested?Localization.Get("AICancelled"):Localization.Get("AITimedOut");}catch(Exception ex){ai.Text=Advanced.LocalAIError(ex);}finally{cancelAI.IsEnabled=false;if(ReferenceEquals(aiCancellation,request)){aiCancellation=null;request.Dispose();}}}));l.Children.Add(cancelAI);l.Children.Add(ai);
#endif
   owner.Closed+=(s,e)=>{StopMonitoring();
#if !STORE_BUILD
    aiCancellation?.Cancel();
#endif
   };
  }
  public void OnNewScan(Report r){if(saveHistory.IsChecked==true){try{Advanced.Save(Advanced.Capture(r));RefreshHistory();}catch(Exception ex){comparison.Text=Localization.Format("HistorySaveError",ex.Message);}}}
  internal string HistoryStatusText {get{return comparison.Text;}}
  internal bool AutoSaveEnabled {get{return saveHistory.IsChecked==true;}}
  internal void SetAutoSaveEnabled(bool enabled){saveHistory.IsChecked=enabled;}
  internal bool MonitorIsActive {get{return !stopped&&timer.IsEnabled;}}
  internal bool MonitorCancellationRequested {get{return monitorCancellation==null||monitorCancellation.IsCancellationRequested;}}
  internal void TestStartMonitoring(){StartMonitoring();}
  internal void TestStopMonitoring(){StopMonitoring();}
  public void Display(Report r){guide.Children.Clear();guide.Children.Add(new CheckBox{Content=Localization.Get("BackupFiles"),Margin=new Thickness(0,4,0,4)});foreach(var f in (r.OverallAssessment??Assessment.Build(r)).Priorities.Where(x=>x.Severity=="High"||x.Severity=="Warning"))guide.Children.Add(new CheckBox{Content=Text(Localization.Present(f.Area)+" — "+Localization.Present(f.Action)),Margin=new Thickness(0,4,0,4)});guide.Children.Add(new CheckBox{Content=Localization.Get("RepeatScan"),Margin=new Thickness(0,4,0,4)});List<Dictionary<string,object>> rows;dumps.ItemsSource=r.Sections.TryGetValue("Crash dump inventory",out rows)?rows.Where(x=>x.ContainsKey("Path")).Select(x=>Convert.ToString(x["Path"])).ToList():new List<string>();if(dumps.Items.Count>0)dumps.SelectedIndex=0;debugger.Clear();
#if !STORE_BUILD
   ai.Clear();
#endif
  }
 }
}
